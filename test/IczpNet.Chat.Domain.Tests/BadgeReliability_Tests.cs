using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.Developers;
using IczpNet.Chat.Enums;
using IczpNet.Chat.Follows;
using IczpNet.Chat.MessageReports;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.Options;
using IczpNet.Chat.RedisMapping;
using IczpNet.Chat.SessionUnits;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using StackExchange.Redis;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Guids;
using Volo.Abp.Json;
using Volo.Abp.ObjectMapping;
using Volo.Abp.Timing;
using Volo.Abp.Uow;
using Xunit;

namespace IczpNet.Chat;

public class BadgeReliability_Tests
{
    private static SessionUnitCacheManager CreateCacheManager(
        IDatabase database,
        ISessionUnitManager unitManager = null,
        IAbpDistributedLock distributedLock = null)
    {
        var manager = new SessionUnitCacheManager();
        var mux = Substitute.For<IConnectionMultiplexer>();
        mux.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(database);
        var lazy = Substitute.For<IAbpLazyServiceProvider>();
        lazy.LazyGetRequiredService<IConnectionMultiplexer>().Returns(mux);
        lazy.LazyGetRequiredService<IOptions<AbpDistributedCacheOptions>>()
            .Returns(Microsoft.Extensions.Options.Options.Create(new AbpDistributedCacheOptions()));
        lazy.LazyGetRequiredService<IOptions<SessionUnitOptions>>()
            .Returns(Microsoft.Extensions.Options.Options.Create(new SessionUnitOptions()));
        lazy.LazyGetRequiredService<IJsonSerializer>().Returns(Substitute.For<IJsonSerializer>());
        lazy.LazyGetRequiredService<ILoggerFactory>().Returns(NullLoggerFactory.Instance);
        lazy.LazyGetService<ISessionUnitManager>().Returns(unitManager);
        lazy.LazyGetService<IAbpDistributedLock>().Returns(distributedLock ?? new NullAbpDistributedLock());
        manager.LazyServiceProvider = lazy;
        return manager;
    }

    [Fact]
    public async Task BatchIncrementAsync_skips_message_already_marked_done()
    {
        var sessionId = Guid.NewGuid();
        var messageId = 90001L;
        var unitId = Guid.NewGuid();
        var db = Substitute.For<IDatabase>();
        var batch = Substitute.For<IBatch>();

        db.SortedSetLengthAsync(Arg.Any<RedisKey>(), Arg.Any<double>(), Arg.Any<double>(), Arg.Any<Exclude>(), Arg.Any<CommandFlags>())
            .Returns(1L);
        db.SortedSetRangeByScoreWithScoresAsync(
                Arg.Any<RedisKey>(), Arg.Any<double>(), Arg.Any<double>(), Arg.Any<Exclude>(), Arg.Any<Order>(), Arg.Any<long>(), Arg.Any<long>(), Arg.Any<CommandFlags>())
            .Returns([new SortedSetEntry(SessionUnitElement.Create(10, ChatObjectTypeEnums.Personal, 1, ChatObjectTypeEnums.Room, unitId, sessionId).ToString(), 100)]);
        db.StringGetAsync(Arg.Any<RedisKey[]>(), Arg.Any<CommandFlags>())
            .Returns([new RedisValue("1")]);
        db.CreateBatch(Arg.Any<object>()).Returns(batch);

        var manager = CreateCacheManager(db);
        var message = new MessageCacheItem
        {
            Id = messageId,
            SessionId = sessionId,
            SessionSeq = 10,
            SenderSessionUnitId = Guid.NewGuid(),
            CreationTime = DateTime.UtcNow
        };

        await manager.BatchIncrementAsync(message, [], []);

        await batch.DidNotReceiveWithAnyArgs().HashIncrementAsync(default, default, default(long), default);
    }

    [Fact]
    public async Task BatchIncrementAsync_resumes_only_uncompleted_chunks_after_partial_failure()
    {
        var sessionId = Guid.NewGuid();
        var messageId = 90002L;
        var db = Substitute.For<IDatabase>();
        var incrementedKeys = new List<RedisKey>();

        // 600 members => chunk 0 (512) and chunk 1 (88)
        var entries = Enumerable.Range(1, 600)
            .Select(i => new SortedSetEntry(
                SessionUnitElement.Create(1000 + i, ChatObjectTypeEnums.Personal, 1, ChatObjectTypeEnums.Room, Guid.NewGuid(), sessionId).ToString(), i))
            .ToArray();

        db.SortedSetLengthAsync(Arg.Any<RedisKey>(), Arg.Any<double>(), Arg.Any<double>(), Arg.Any<Exclude>(), Arg.Any<CommandFlags>())
            .Returns(600L);
        db.SortedSetRangeByScoreWithScoresAsync(
                Arg.Any<RedisKey>(), Arg.Any<double>(), Arg.Any<double>(), Arg.Any<Exclude>(), Arg.Any<Order>(), Arg.Any<long>(), Arg.Any<long>(), Arg.Any<CommandFlags>())
            .Returns(entries);
        db.StringGetAsync(Arg.Any<RedisKey[]>(), Arg.Any<CommandFlags>())
            .Returns([RedisValue.Null]);

        // Mock transactions for chunk commits + batch for chunk check & member maps:
        // 1) Batch: Chunk check (HashGetAll BadgeChunk => chunk 0 already completed)
        // 2) Batch: BatchGetMembersMapAsync (4 HashGetAll => empty)
        // 3) Transaction: Chunk 1 writes (88 members)
        // 4) Batch: MarkBadgeDoneAsync
        var batchCounter = 0;
        db.CreateBatch(Arg.Any<object>()).Returns(_ =>
        {
            batchCounter++;
            var b = Substitute.For<IBatch>();
            if (batchCounter == 1)
            {
                b.HashGetAllAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
                    .Returns(Task.FromResult(new[] { new HashEntry("0", "1") }));
            }
            else if (batchCounter == 2)
            {
                b.HashGetAllAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
                    .Returns(Task.FromResult(Array.Empty<HashEntry>()));
            }
            else
            {
                b.StringSetAsync(Arg.Any<RedisKey>(), Arg.Any<RedisValue>(), Arg.Any<TimeSpan?>(), Arg.Any<bool>(), Arg.Any<When>(), Arg.Any<CommandFlags>())
                    .Returns(Task.FromResult(true));
                b.KeyDeleteAsync(Arg.Any<RedisKey>(), Arg.Any<CommandFlags>())
                    .Returns(Task.FromResult(true));
            }
            return b;
        });
        db.CreateTransaction(Arg.Any<object>()).Returns(_ =>
        {
            var t = Substitute.For<ITransaction>();
            t.HashIncrementAsync(Arg.Do<RedisKey>(k => incrementedKeys.Add(k)), Arg.Any<RedisValue>(), Arg.Any<long>(), Arg.Any<CommandFlags>())
                .Returns(Task.FromResult(1L));
            t.ExecuteAsync(Arg.Any<CommandFlags>()).Returns(Task.FromResult(true));
            return t;
        });

        var manager = CreateCacheManager(db);
        var message = new MessageCacheItem
        {
            Id = messageId,
            SessionId = sessionId,
            SessionSeq = 11,
            SenderSessionUnitId = Guid.NewGuid(),
            CreationTime = DateTime.UtcNow
        };

        await manager.BatchIncrementAsync(message, [], []);

        // 512 members in chunk 0 were skipped; only the remaining 88 members in chunk 1 were incremented.
        Assert.Equal(88, incrementedKeys.Count);
    }

    [Fact]
    public async Task BatchIncrementAsync_reloads_members_when_member_cache_expired()
    {
        var sessionId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        var db = Substitute.For<IDatabase>();
        var unitManager = Substitute.For<ISessionUnitManager>();

        var lengthCalls = 0;
        db.SortedSetLengthAsync(Arg.Any<RedisKey>(), Arg.Any<double>(), Arg.Any<double>(), Arg.Any<Exclude>(), Arg.Any<CommandFlags>())
            .Returns(_ => ++lengthCalls == 1 ? 0L : 1L);
        db.SortedSetRangeByScoreWithScoresAsync(
                Arg.Any<RedisKey>(), Arg.Any<double>(), Arg.Any<double>(), Arg.Any<Exclude>(), Arg.Any<Order>(), Arg.Any<long>(), Arg.Any<long>(), Arg.Any<CommandFlags>())
            .Returns([new SortedSetEntry(SessionUnitElement.Create(10, ChatObjectTypeEnums.Personal, 1, ChatObjectTypeEnums.Room, unitId, sessionId).ToString(), 100)]);
        db.StringGetAsync(Arg.Any<RedisKey[]>(), Arg.Any<CommandFlags>())
            .Returns([new RedisValue("1")]);

        var manager = CreateCacheManager(db, unitManager: unitManager);
        await manager.BatchIncrementAsync(new MessageCacheItem
        {
            Id = 90003L,
            SessionId = sessionId,
            SenderSessionUnitId = Guid.NewGuid(),
            CreationTime = DateTime.UtcNow
        }, [], []);

        await unitManager.Received(1).LoadMembersIfNotExistsAsync(sessionId);
    }

    [Fact]
    public async Task RecoverStaleBadgesIfRedisResetAsync_restores_from_sql_and_sets_sentinel()
    {
        var staleId = Guid.NewGuid();
        var repo = Substitute.For<ISessionUnitRepository>();
        var cacheManager = Substitute.For<ISessionUnitCacheManager>();
        var uowManager = Substitute.For<IUnitOfWorkManager>();
        var uow = Substitute.For<IUnitOfWork>();
        uowManager.Begin(Arg.Any<AbpUnitOfWorkOptions>(), Arg.Any<bool>()).Returns(uow);

        var hasSentinel = false;
        cacheManager.HasDirtyRecoverySentinelAsync().Returns(_ => hasSentinel);
        cacheManager.When(x => x.SetDirtyRecoverySentinelAsync()).Do(_ => hasSentinel = true);
        repo.FindStaleBadgeUnitIdsAsync(500, Arg.Any<CancellationToken>()).Returns([staleId]);
        repo.RestoreBadgeProjectionsAsync(Arg.Is<List<Guid>>(l => l.SequenceEqual(new[] { staleId }))).Returns(1);

        var constructor = typeof(SessionUnitManager).GetConstructors().Single();
        var args = constructor.GetParameters().Select(p =>
        {
            if (p.ParameterType == typeof(ISessionUnitRepository)) return (object)repo;
            if (p.ParameterType == typeof(ISessionUnitCacheManager)) return cacheManager;
            return Substitute.For([p.ParameterType], []);
        }).ToArray();
        var manager = (SessionUnitManager)constructor.Invoke(args);
        var lazy = Substitute.For<IAbpLazyServiceProvider>();
        lazy.LazyGetRequiredService<IUnitOfWorkManager>().Returns(uowManager);
        lazy.LazyGetRequiredService<ILoggerFactory>().Returns(NullLoggerFactory.Instance);
        lazy.LazyGetService<IAbpDistributedLock>().Returns(new NullAbpDistributedLock());
        manager.LazyServiceProvider = lazy;

        var restored = await manager.RecoverStaleBadgesIfRedisResetAsync(500);
        Assert.Equal(1, restored);
        await cacheManager.Received(1).SetDirtyRecoverySentinelAsync();

        var secondPass = await manager.RecoverStaleBadgesIfRedisResetAsync(500);
        Assert.Equal(0, secondPass);
    }

    [Fact]
    public async Task MessageSentDistributedEventHandler_propagates_critical_enqueue_failure()
    {
        var lockProvider = Substitute.For<IAbpDistributedLock>();
        lockProvider.TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Substitute.For<IAbpDistributedLockHandle>());
        var uowManager = Substitute.For<IUnitOfWorkManager>();
        uowManager.Begin(Arg.Any<AbpUnitOfWorkOptions>(), Arg.Any<bool>())
            .Returns(Substitute.For<IUnitOfWork>());
        var messageManager = Substitute.For<IMessageManager>();
        var sessionId = Guid.NewGuid();
        messageManager.GetCacheAsync(1001L).Returns(new MessageCacheItem
        {
            Id = 1001L,
            SessionId = sessionId,
            CreationTime = DateTime.UtcNow
        });
        var badgeQueue = Substitute.For<IBadgeIncrementQueue>();
        badgeQueue.EnqueueAsync(Arg.Any<MessageCacheItem>(), Arg.Any<List<Guid>>(), Arg.Any<List<Guid>>())
            .Returns<Task>(_ => throw new InvalidOperationException("RabbitMQ down"));

        var ctorArgs = typeof(MessageSentDistributedEventHandler).GetConstructors().Single().GetParameters()
            .Select(p =>
            {
                if (p.ParameterType == typeof(IAbpDistributedLock)) return (object)lockProvider;
                if (p.ParameterType == typeof(IUnitOfWorkManager)) return uowManager;
                if (p.ParameterType == typeof(IMessageManager)) return messageManager;
                if (p.ParameterType.IsGenericType && p.ParameterType.GetGenericTypeDefinition() == typeof(IOptions<>))
                {
                    var inner = p.ParameterType.GetGenericArguments()[0];
                    return typeof(Microsoft.Extensions.Options.Options)
                        .GetMethod(nameof(Microsoft.Extensions.Options.Options.Create))!
                        .MakeGenericMethod(inner)
                        .Invoke(null, [Activator.CreateInstance(inner)!])!;
                }
                return Substitute.For([p.ParameterType], []);
            }).ToArray();
        var handler = (MessageSentDistributedEventHandler)typeof(MessageSentDistributedEventHandler).GetConstructors().Single().Invoke(ctorArgs);
        var lazy = Substitute.For<IAbpLazyServiceProvider>();
        lazy.LazyGetRequiredService<IClock>().Returns(Substitute.For<IClock>());
        lazy.LazyGetRequiredService<ILoggerFactory>().Returns(NullLoggerFactory.Instance);
        lazy.LazyGetService<IBadgeIncrementQueue>().Returns(badgeQueue);
        handler.LazyServiceProvider = lazy;

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.HandleEventAsync(new MessageSentEto
        {
            Id = 1001L,
            RealtimeDispatched = true,
            ReportDispatched = true,
            DeveloperDispatched = true,
            AiDispatched = true
        }));
    }

    [Fact]
    public async Task BatchIncrementAsync_throws_when_members_empty_in_redis_but_active_in_db()
    {
        var sessionId = Guid.NewGuid();
        var db = Substitute.For<IDatabase>();
        db.SortedSetLengthAsync(Arg.Any<RedisKey>(), Arg.Any<double>(), Arg.Any<double>(), Arg.Any<Exclude>(), Arg.Any<CommandFlags>())
            .Returns(0L);
        db.SortedSetRangeByScoreWithScoresAsync(
                Arg.Any<RedisKey>(), Arg.Any<double>(), Arg.Any<double>(), Arg.Any<Exclude>(), Arg.Any<Order>(), Arg.Any<long>(), Arg.Any<long>(), Arg.Any<CommandFlags>())
            .Returns(Array.Empty<SortedSetEntry>());

        var unitManager = Substitute.For<ISessionUnitManager>();
        var repo = Substitute.For<ISessionUnitRepository>();
        repo.AnyAsync(Arg.Any<System.Linq.Expressions.Expression<Func<SessionUnit, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var manager = CreateCacheManager(db, unitManager: unitManager);
        var lazy = (IAbpLazyServiceProvider)manager.LazyServiceProvider;
        lazy.LazyGetService<ISessionUnitRepository>().Returns(repo);
        lazy.LazyGetRequiredService<ISessionUnitRepository>().Returns(repo);

        var message = new MessageCacheItem
        {
            Id = 90005L,
            SessionId = sessionId,
            SenderSessionUnitId = Guid.NewGuid(),
            IsPrivate = false,
            CreationTime = DateTime.UtcNow
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            manager.BatchIncrementAsync(message, [], []));
    }
}
