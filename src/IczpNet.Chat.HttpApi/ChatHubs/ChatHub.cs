using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.CommandPayloads;
using IczpNet.Chat.Commands;
using IczpNet.Chat.ConnectionPools;
using IczpNet.Chat.Connections;
using IczpNet.Chat.Hosting;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.SessionUnits;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.EventBus.Local;
using Volo.Abp.ObjectMapping;


namespace IczpNet.Chat.ChatHubs;

[Authorize]
public class ChatHub(
    IOnlineManager onlineManager,
    IConnectionManager connectionManager,
    IChatObjectManager chatObjectManager,
    IObjectMapper objectMapper,
    IDistributedEventBus distributedEventBus,
    ICallerContextManager hubCallerContextManager,
    IConnectionPoolManager connectionPoolManager) : HubBase<IChatClient, ConnectedEto>
{

    /// <summary>
    /// ConnectionId HubCallerContext
    /// </summary>
    private static readonly ConcurrentDictionary<string, HubCallerContext> ConnectionIdToContextMap = new();
    /// <summary>
    ///  DeviceId HubCallerContext[]
    /// </summary>
    private static readonly ConcurrentDictionary<string, List<HubCallerContext>> DeviceIdToContextMap = new();

    public IOnlineManager OnlineManager { get; } = onlineManager;
    public IConnectionManager ConnectionManager { get; } = connectionManager;
    public IChatObjectManager ChatObjectManager { get; } = chatObjectManager;
    public IObjectMapper ObjectMapper { get; } = objectMapper;
    public IDistributedEventBus DistributedEventBus { get; } = distributedEventBus;
    public ICallerContextManager HubCallerContextManager { get; } = hubCallerContextManager;
    public IConnectionPoolManager ConnectionPoolManager { get; } = connectionPoolManager;
    protected ILocalEventBus LocalEventBus => LazyServiceProvider.LazyGetRequiredService<ILocalEventBus>();
    protected Licenses.ILicenseStateProvider LicenseStateProvider => LazyServiceProvider.LazyGetRequiredService<Licenses.ILicenseStateProvider>();
    protected Licenses.ILicenseQuotaManager LicenseQuotaManager => LazyServiceProvider.LazyGetRequiredService<Licenses.ILicenseQuotaManager>();


    protected override async Task<ConnectedEto> BuildInfoAsync()
    {
        var connectedEto = await base.BuildInfoAsync();

        var chatObjectIdList = await ChatObjectManager.GetIdListByUserIdAsync(CurrentUser.Id.Value);

        Logger.LogWarning($"chatObjectIdList:[{chatObjectIdList.JoinAsString(",")}]");

        connectedEto.ChatObjectIdList = chatObjectIdList;

        return connectedEto;

    }
    //[UnitOfWork]
    public override async Task OnConnectedAsync()
    {
        try
        {
            if (!CurrentUser.Id.HasValue)
            {
                Logger.LogWarning($"User is null");
                Context.Abort();
                return;
            }

            var isAdmin = LicenseQuotaManager.IsAdminBypass(CurrentUser);
            var admission = await LicenseQuotaManager.TryAcquireOnlineSlotAsync(
                CurrentUser.Id.Value,
                Context.ConnectionId,
                isAdmin,
                Context.ConnectionAborted);

            if (!admission.Allowed)
            {
                Logger.LogWarning(
                    "[OnConnectedAsync] Rejected by license/quota: UserId={UserId}, ConnId={ConnId}, Reason={Reason}, ErrorCode={ErrorCode}",
                    CurrentUser.Id,
                    Context.ConnectionId,
                    admission.Reason,
                    admission.ErrorCode);

                await Clients.Caller.ReceivedMessage(new CommandPayload
                {
                    AppUserId = CurrentUser.Id,
                    Command = CommandConsts.LicenseRejected,
                    Payload = new
                    {
                        reason = admission.Reason.ToString(),
                        errorCode = admission.ErrorCode,
                        message = admission.Message,
                        currentOnlineUsers = admission.CurrentOnlineUsers,
                        maxOnlineUsers = admission.MaxOnlineUsers,
                        maxDevicesPerUser = admission.MaxDevicesPerUser,
                        stopAutoReconnect = true
                    }
                });

                Context.Abort();
                return;
            }

            var connectedEto = await BuildInfoAsync();

            Logger.LogInformation($"[OnConnectedAsync] connectedEto= {connectedEto}");

            await Groups.AddToGroupAsync(Context.ConnectionId, CurrentUser.Id.ToString());

            await ConnectionPoolManager.ConnectedAsync(connectedEto);

            await HubCallerContextManager.ConnectedAsync(Context, connectedEto);

            await OnlineManager.ConnectedAsync(connectedEto);

            await Clients.Caller.ReceivedMessage(new CommandPayload()
            {
                AppUserId = CurrentUser.Id,
                Command = CommandConsts.Welcome,
                Payload = connectedEto,
            });

            var licenseSnap = LicenseStateProvider.GetSnapshot();
            if (licenseSnap.EnforcementEnabled &&
                licenseSnap.Status is Licenses.LicenseStatus.ExpiringSoon or Licenses.LicenseStatus.GraceReadOnly)
            {
                await Clients.Caller.ReceivedMessage(new CommandPayload
                {
                    AppUserId = CurrentUser.Id,
                    Command = CommandConsts.LicenseWarning,
                    Payload = new
                    {
                        status = licenseSnap.Status.ToString(),
                        isReadOnly = licenseSnap.IsReadOnlyGrace,
                        daysLeft = licenseSnap.DaysLeft,
                        graceDaysLeft = licenseSnap.GraceDaysLeft,
                        expiresAt = licenseSnap.Payload?.ExpiresAt
                    }
                });
            }

            // 发布事件
            try
            {
                await LocalEventBus.PublishAsync(connectedEto, onUnitOfWorkComplete: false);
            }
            catch (Volo.Abp.Data.AbpDbConcurrencyException ex)
            {
                Logger.LogWarning(ex, "[OnConnectedAsync] LocalEventBus concurrency conflict ignored for ConnectionId={ConnectionId}", Context.ConnectionId);
            }
            await DistributedEventBus.PublishAsync(connectedEto, onUnitOfWorkComplete: false);
        }
        catch (TaskCanceledException ex)
        {
            Logger.LogWarning(ex, $"[OnConnectedAsync] TaskCanceledException 任务取消");
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "[OnConnectedAsync]: 连接失败");
        }
        await base.OnConnectedAsync();
    }

    //[UnitOfWork]
    public override async Task OnDisconnectedAsync(Exception exception)
    {
        var connectionId = Context.ConnectionId;

        var userName = CurrentUser.UserName;

        Logger.LogInformation(exception, $"[OnDisconnected],Exception:{exception?.Message}");

        Logger.LogInformation($"[OnDisconnected],UserId:{connectionId}.UserName: {userName}");

        if (CurrentUser.Id.HasValue)
        {
            await Groups.RemoveFromGroupAsync(connectionId, CurrentUser.Id.Value.ToString());
        }

        try
        {
            var cancellationToken = new CancellationTokenSource().Token;

            // 注：这里的删除操作可能会被取消，所以需要捕获TaskCanceledException异常
            await HubCallerContextManager.DisconnectedAsyncAsync(connectionId);

            // 删除前获取连接
            var connection = await ConnectionPoolManager.GetAsync(connectionId, cancellationToken);

            var disconnectedEto = connection != null
                ? ObjectMapper.Map<ConnectionPoolCacheItem, DisconnectedEto>(connection)
                : new DisconnectedEto(connectionId);

            try
            {
                await DistributedEventBus.PublishAsync(disconnectedEto, onUnitOfWorkComplete: false);
            }
            finally
            {
                var releaseUserId = CurrentUser.Id ?? connection?.UserId;
                if (releaseUserId.HasValue)
                {
                    await LicenseQuotaManager.ReleaseOnlineSlotAsync(releaseUserId.Value, connectionId);
                }
                await ConnectionPoolManager.DisconnectedAsync(connectionId, cancellationToken);
                await OnlineManager.DisconnectedAsync(connectionId);
                await LocalEventBus.PublishAsync(disconnectedEto, onUnitOfWorkComplete: false);
            }
        }
        catch (TaskCanceledException ex)
        {
            Logger.LogWarning(ex, $"[OnDisconnectedAsync] TaskCanceledException while deleting connection {connectionId}. UserName: {userName}");
            // 使用同步方法删除连接池
            await ConnectionPoolManager.DisconnectedAsync(connectionId);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, $"[OnDisconnectedAsync] Error while deleting connection {connectionId}. UserName: {userName}");
            // 处理其他异常
        }
        await base.OnDisconnectedAsync(exception);
    }

    // Retained for old clients, but client calls cannot issue server commands.
    public Task SendMessageAsync(string targetUserName, string message)
        => throw new HubException("Client command broadcasting is disabled.");

    public async Task<long> Heartbeat(long ticks)
    {
        Logger.LogInformation($"Heartbeat:{ticks}");

        var licenseSnap = LicenseStateProvider.GetSnapshot();
        if (licenseSnap.EnforcementEnabled && !licenseSnap.IsOperational && !LicenseQuotaManager.IsAdminBypass(CurrentUser))
        {
            await Clients.Caller.ReceivedMessage(new CommandPayload
            {
                AppUserId = CurrentUser.Id,
                Command = CommandConsts.LicenseRejected,
                Payload = new
                {
                    reason = licenseSnap.Status.ToString(),
                    errorCode = licenseSnap.ErrorCode ?? ChatErrorCodes.Licenses.Expired,
                    message = "系统授权已到期，连接已断开，请联系管理员续期。",
                    stopAutoReconnect = true
                }
            });
            Context.Abort();
            return ticks;
        }

        var connection = await ConnectionPoolManager.UpdateActiveTimeAsync(Context.ConnectionId);

        if (connection != null)
        {
            var activedEto = ObjectMapper.Map<ConnectionPoolCacheItem, ActivedEto>(connection);
            await DistributedEventBus.PublishAsync(activedEto, onUnitOfWorkComplete: false);
        }

        await OnlineManager.UpdateActiveTimeAsync(Context.ConnectionId);
        if (CurrentUser.Id.HasValue)
        {
            await LicenseQuotaManager.RenewOnlineSlotAsync(CurrentUser.Id.Value, Context.ConnectionId);
        }

        return ticks;
    }

    public async Task SendTypingAsync(Guid sessionId, Guid senderSessionUnitId, string senderName, bool isTyping)
    {
        if (!CurrentUser.Id.HasValue || senderSessionUnitId == Guid.Empty)
        {
            return;
        }

        if (!LicenseStateProvider.GetSnapshot().IsWritable)
        {
            return;
        }

        var sessionUnitManager = LazyServiceProvider.LazyGetRequiredService<ISessionUnitManager>();
        var unit = await sessionUnitManager.GetCacheAsync(senderSessionUnitId);
        if (unit?.SessionId == null)
        {
            return;
        }

        if (sessionId != Guid.Empty && unit.SessionId.Value != sessionId)
        {
            return;
        }

        var ownerIds = await ChatObjectManager.GetIdListByUserIdAsync(CurrentUser.Id.Value);
        if (!ownerIds.Contains(unit.OwnerId))
        {
            return;
        }

        var currentHosted = LazyServiceProvider.LazyGetRequiredService<ICurrentHosted>();
        var resolvedSessionId = unit.SessionId.Value;

        await DistributedEventBus.PublishAsync(
            new SendMessageToClientDistributedEto
            {
                Command = CommandConsts.SessionTyping,
                HostName = currentHosted.Name,
                SessionId = resolvedSessionId,
                SenderSessionUnitId = unit.Id,
                SenderName = senderName,
                IsTyping = isTyping,
                Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                Message = null,
            },
            onUnitOfWorkComplete: false,
            useOutbox: false);
    }
}
