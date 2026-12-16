using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.CommandPayloads;
using IczpNet.Chat.ConnectionPools;
using IczpNet.Chat.Friends;
using IczpNet.Chat.Hosting;
using IczpNet.Chat.SessionUnits;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Services;
using Volo.Abp.Json;

namespace IczpNet.Chat.ChatHubs;

public abstract class ChatHubService : DomainService
{
    public IHubContext<ChatHub, IChatClient> HubContext => LazyServiceProvider.LazyGetRequiredService<IHubContext<ChatHub, IChatClient>>();
    public IConnectionPoolManager ConnectionPoolManager => LazyServiceProvider.LazyGetRequiredService<IConnectionPoolManager>();
    public ISessionUnitManager SessionUnitManager => LazyServiceProvider.LazyGetRequiredService<ISessionUnitManager>();
    public IFriendsManager FriendManager => LazyServiceProvider.LazyGetRequiredService<IFriendsManager>();
    public IChatObjectManager ChatObjectManager => LazyServiceProvider.LazyGetRequiredService<IChatObjectManager>();
    public IOnlineManager OnlineManager => LazyServiceProvider.LazyGetRequiredService<IOnlineManager>();
    public IRedisOverloadGuard RedisOverloadGuard => LazyServiceProvider.LazyGetRequiredService<IRedisOverloadGuard>();
    public ICurrentHosted CurrentHosted => LazyServiceProvider.LazyGetRequiredService<ICurrentHosted>();
    public IJsonSerializer JsonSerializer => LazyServiceProvider.LazyGetRequiredService<IJsonSerializer>();

    /// <summary>
    /// 我的朋友
    /// </summary>
    /// <param name="userId"></param>
    /// <returns></returns>
    protected virtual async Task<List<ConnectionPoolCacheItem>> GetFriendsConnectionIdsAsync(Guid userId)
    {
        var ownerIds = await ChatObjectManager.GetIdListByUserIdAsync(userId);

        var connIdMap = await OnlineManager.GetOnlineFriendsConnectionIdsAsync(ownerIds);

        //var connIdMap = new Dictionary<long, IEnumerable<string>>(ownerIds.Count);
        //foreach (var ownerId in ownerIds)
        //{
        //    connIdMap[ownerId] = await OnlineManager.GetOnlineFriendsConnectionIdsAsync(ownerId);
        //}

        var connIdList = connIdMap.SelectMany(x => x.Value).Distinct().ToList();

        var conns = await OnlineManager.GetManyAsync(connIdList);

        return conns.Where(x => x.Value != null).Select(x => x.Value).ToList();
    }
    protected virtual async Task<List<ConnectionPoolCacheItem>> GetFriendsConnectionIdsOldAsync(Guid userId)
    {
        var sessionUnitList = await FriendManager.GetFriendsAsync(userId);

        // 注意朋友是： DestinationId 不是 OwnerId
        var friendChatObjectIdList = sessionUnitList.Select(x => x.DestinationId);

        // 我的朋友 
        var firendConnectionIdList = (await ConnectionPoolManager.CreateQueryableAsync())
            .Where(x => x.Host == CurrentHosted.Name)
            .Where(x => x.ChatObjectIdList.Any(d => friendChatObjectIdList.Contains(d)))
            //.Select(x => x.ConnectionId)
            .ToList();
        ;

        return firendConnectionIdList;
    }

    /// <summary>
    /// 我的朋友
    /// </summary>
    /// <param name="userId"></param>
    /// <returns></returns>
    protected virtual async Task<List<string>> GetUserConnectionIdsAsync(Guid userId)
    {
        return await ConnectionPoolManager.GetConnectionIdsByUserAsync(userId);

        //var userConnectionIds = (await ConnectionPoolManager.CreateQueryableAsync())
        //.Where(x => x.Host == CurrentHosted.Name)
        //.Where(x => x.UserId == userId)
        //.Select(x => x.ConnectionId)
        //.ToList();
        //;

        //return userConnectionIds;
    }

    /// <summary>
    /// 发送给朋友
    /// </summary>
    /// <param name="userId"></param>
    /// <param name="command"></param>
    /// <param name="connectionPool"></param>
    /// <returns></returns>
    protected virtual async Task SendToFriendsAsync(Guid userId, string command, ConnectionPoolCacheItem connectionPool)
    {
        var firendConnectionList = await GetFriendsConnectionIdsAsync(userId);

        var firendConnectionIdList = firendConnectionList.Select(x => x.ConnectionId).ToList();

        Logger.LogInformation($"SendToFriendsAsync [{nameof(IChatClient.ReceivedMessage)}] firendConnectionId Count:{firendConnectionIdList.Count},command={command}");

        var friendPayload = new FriendStatus()
        {
            UserId = connectionPool.UserId,
            ChatObjectIdList = connectionPool.ChatObjectIdList,
            DeviceTypes = [connectionPool.DeviceType],
            LastActiveTime = connectionPool.ActiveTime ?? connectionPool.CreationTime,
        };

        var userGroups = firendConnectionList
            .Where(x => !string.IsNullOrEmpty(x.ConnectionId))
            .GroupBy(x => x.UserId)
            .ToList();

        await Parallel.ForEachAsync(
            userGroups,
            new ParallelOptions { MaxDegreeOfParallelism = 4 },
            async (group, _) =>
            {
                var connIds = group.Select(x => x.ConnectionId).Distinct().ToList();
                if (connIds.Count == 0) return;
                var commandPayload = new CommandPayload
                {
                    AppUserId = group.Key,
                    Scopes = [],
                    Command = command,
                    Payload = friendPayload,
                };
                await HubContext.Clients.Clients(connIds).ReceivedMessage(commandPayload);
            });
    }

    /// <summary>
    /// 发送给用户
    /// </summary>
    /// <param name="userId"></param>
    /// <param name="commandPayload"></param>
    /// <returns></returns>
    protected virtual async Task SendToUserAsync(Guid userId, CommandPayload commandPayload)
    {
        var userConnectionIds = await GetUserConnectionIdsAsync(userId);

        Logger.LogInformation($"SendToUserAsync [{nameof(IChatClient.ReceivedMessage)}] userConnectionIds Count:{userConnectionIds.Count},commandPayload={JsonSerializer.Serialize(commandPayload)}");

        await HubContext.Clients.Clients(userConnectionIds).ReceivedMessage(commandPayload);
    }
}
