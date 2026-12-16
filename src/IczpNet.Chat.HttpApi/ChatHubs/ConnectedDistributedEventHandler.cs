using IczpNet.Chat.CommandPayloads;
using IczpNet.Chat.Commands;
using IczpNet.Chat.ConnectionPools;
using Microsoft.Extensions.Logging;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Uow;

namespace IczpNet.Chat.ChatHubs;

public class ConnectedDistributedEventHandler(IUnitOfWorkManager unitOfWorkManager) : ChatHubService, IDistributedEventHandler<ConnectedEto>//, ILocalEventHandler<OnConnectedEto>
{
    public IUnitOfWorkManager UnitOfWorkManager { get; } = unitOfWorkManager;

    //[UnitOfWork]
    public async Task HandleEventAsync(ConnectedEto eventData)
    {
        Logger.LogInformation($"{nameof(ConnectedDistributedEventHandler)} received eventData[{nameof(ConnectedEto)}]:{eventData}");

        // 分布式事件要开启工作单元
        using var uow = UnitOfWorkManager.Begin();

        if (eventData.UserId == null)
        {
            Logger.LogWarning($"{nameof(ConnectedDistributedEventHandler)} received eventData[{nameof(ConnectedEto)}] UserId is null");
            return;
        }

        //// 当前用户的所有连接
        //var userConnList = (await OnlineManager.GetConnectionsByUserAsync(eventData.UserId.Value)).ToList();

        //var deviceTypes = userConnList.Select(x => x.DeviceType).Distinct().ToList();

        try
        {
            // 发送到其他客户端
            await SendToUserAsync(eventData.UserId.Value, new CommandPayload()
            {
                AppUserId = eventData.UserId,
                Scopes = [],
                Command = CommandConsts.MeOnline,
                Payload = eventData,
            });

            // 发送到我的朋友（过载降级期间自动跳过）
            if (!RedisOverloadGuard.IsSheddingActive)
            {
                await SendToFriendsAsync(eventData.UserId.Value, CommandConsts.FriendOnline, eventData);
            }
            RedisOverloadGuard.RecordSuccess();
        }
        catch (System.Exception ex)
        {
            RedisOverloadGuard.TryRecordFailure(ex);
            // 上线状态属于瞬态通知，异常时记录日志并 ACK，避免 RabbitMQ 无限重投引发风暴
            Logger.LogWarning(ex, "[ConnectedDistributedEventHandler] Presence push failed for UserId={UserId}, ConnId={ConnectionId}", eventData.UserId, eventData.ConnectionId);
        }

        await uow.CompleteAsync();
    }
}
