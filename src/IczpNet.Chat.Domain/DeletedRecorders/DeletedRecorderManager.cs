using IczpNet.Chat.Bases;
using IczpNet.Chat.MessageSections.Counters;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.SessionUnits;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Caching;
using Volo.Abp.Domain.Repositories;

namespace IczpNet.Chat.DeletedRecorders;

public class DeletedRecorderManager(
    IDistributedCache<HashSet<long>, DeletedRecorderCacheKey> deletedRecorderDistributedCache,
    IRepository<DeletedRecorder> repository) : RecorderManager<DeletedRecorder>(repository), IDeletedRecorderManager
{
    public IDistributedCache<HashSet<long>, DeletedRecorderCacheKey> DeletedRecorderDistributedCache { get; } = deletedRecorderDistributedCache;

    protected override DeletedRecorder CreateEntity(SessionUnit entity, Message message, string deviceId)
    {
        return new DeletedRecorder(entity, message.Id, deviceId);
    }

    protected override DeletedRecorder CreateEntity(Guid sessionUnitId, long messageId)
    {
        return new DeletedRecorder(sessionUnitId, messageId);
    }

    protected override async Task ChangeMessageIfNotContainsAsync(SessionUnit sessionUnit, Message message)
    {
        sessionUnit.Setting?.InvalidateBadgeProjection();
        //message.DeletedCount++;
        message.DeletedCounter ??= new DeletedCounter();

        message.DeletedCounter.Count++;

        await Task.Yield();

        //await MessageReadOnlyRepository.IncrementDeletedCountAsync(new List<long>() { message.Id});
    }

    protected override async Task ChangeMessagesIfNotContainsAsync(SessionUnit sessionUnit, List<Message> changeMessages)
    {
        if (changeMessages.Count > 0)
        {
            sessionUnit.Setting?.InvalidateBadgeProjection();
        }
        //foreach (Message message in changeMessages)
        //{
        //    //message.DeletedCount++;

        //    message.DeletedCounter.Count++;
        //}
        //await Task.Yield();

        //await MessageReadOnlyRepository.IncrementDeletedCountAsync(changeMessages.Select(x => x.Id).ToList());

        await BackgroundJobManager.EnqueueAsync(new DeletedCounterArgs()
        {
            MessageIdList = changeMessages.Select(x => x.Id).ToList()
        });
    }

    public virtual async Task<HashSet<long>> GetDeletedMessageIdListAsync(Guid sessionUnitId)
    {
        return await DeletedRecorderDistributedCache.GetOrAddAsync(new DeletedRecorderCacheKey(sessionUnitId), async () =>
        {
            var queryable = await Repository.GetQueryableAsync();
            var deletedIds = await queryable
                .Where(x => x.SessionUnitId == sessionUnitId)
                .Select(x => x.MessageId)
                .ToListAsync();
            return deletedIds.ToHashSet();
        });
    }

    public override async Task<List<long>> GetRecorderMessageIdListAsync(Guid sessionUnitId, List<long> messageIdList)
    {
        if (messageIdList == null || messageIdList.Count == 0) return [];
        var token = LazyServiceProvider.LazyGetRequiredService<Volo.Abp.Threading.ICancellationTokenProvider>().Token;
        var query = (await Repository.GetQueryableAsync()).Where(x => x.SessionUnitId == sessionUnitId &&
            messageIdList.Contains(x.MessageId)).Select(x => x.MessageId);
        return await AsyncExecuter.ToListAsync(query, token);
    }

    public virtual async Task RemoveCacheAsync(Guid sessionUnitId)
    {
         await DeletedRecorderDistributedCache.RemoveAsync(new DeletedRecorderCacheKey(sessionUnitId));
    }
}
