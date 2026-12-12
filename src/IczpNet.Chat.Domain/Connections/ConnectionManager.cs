using Microsoft.Extensions.Options;
using System.Linq.Expressions;
using System.Threading.Tasks;
using System;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Microsoft.Extensions.Logging;
using IczpNet.Chat.ServerHosts;
using Volo.Abp.Uow;
using System.Threading;

namespace IczpNet.Chat.Connections;

/// <inheritdoc />
public class ConnectionManager(
    IRepository<Connection, string> repository,
    IOptions<ConnectionOptions> options,
    IUnitOfWorkManager unitOfWorkManager,
    IRepository<ServerHost, string> serverHostRepository) : DomainService, IConnectionManager
{
    protected IRepository<Connection, string> Repository { get; } = repository;
    public IUnitOfWorkManager UnitOfWorkManager { get; } = unitOfWorkManager;
    protected IRepository<ServerHost, string> ServerHostRepository { get; } = serverHostRepository;
    protected ConnectionOptions Config { get; } = options.Value;

    /// <inheritdoc />
    public virtual async Task<ConnectionOptions> GetConfigAsync()
    {
        await Task.Yield();
        return Config;
    }

    /// <inheritdoc />
    //[UnitOfWork]
    public virtual async Task<Connection> CreateAsync(Connection connection, CancellationToken token = default)
    {
        //using var uow = UnitOfWorkManager.Begin();

        if (!connection.ServerHostId.IsNullOrWhiteSpace())
        {
            var hostId = connection.ServerHostId;
            if (await ServerHostRepository.FindAsync(hostId, cancellationToken: token) == null)
            {
                // Concurrent reconnects race to register a freshly started host.
                // Commit the registration before releasing the distributed lock.
                var locks = LazyServiceProvider.LazyGetRequiredService<Volo.Abp.DistributedLocking.IAbpDistributedLock>();
                await using var handle = await locks.TryAcquireAsync($"Chat:ServerHost:{hostId}", TimeSpan.FromSeconds(10), token);
                using var registration = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
                if (await ServerHostRepository.FindAsync(hostId, cancellationToken: token) == null)
                {
                    if (handle == null) throw new TimeoutException("Server host registration timed out.");
                    await ServerHostRepository.InsertAsync(new ServerHost(hostId), cancellationToken: token);
                }
                await registration.CompleteAsync(token);
            }
        }

        var entity = await Repository.FindAsync(connection.Id, cancellationToken: token);

        connection.SetActiveTime(Clock.Now);
        entity ??= await Repository.InsertAsync(connection, autoSave: true, cancellationToken: token);

        //await UnitOfWorkManager.Current.SaveChangesAsync(token);
        // 
        return entity;
    }

    /// <inheritdoc />
    public Task<int> GetOnlineCountAsync(DateTime currentTime, CancellationToken token = default)
    {
        return Repository.CountAsync(x => x.ActiveTime > currentTime.AddSeconds(-Config.InactiveSeconds), cancellationToken: token);
    }

    /// <inheritdoc />
    public Task<Connection> GetAsync(string connectionId, CancellationToken token = default)
    {
        return Repository.GetAsync(connectionId, cancellationToken: token);
    }

    /// <inheritdoc />
    [UnitOfWork]
    public virtual async Task<Connection> UpdateActiveTimeAsync(string connectionId, CancellationToken token = default)
    {
        //using var uow = UnitOfWorkManager.Begin();

        var entity = await Repository.FindAsync(connectionId, cancellationToken: token);

        if (entity == null)
        {
            Logger.LogWarning($"No such connectionId:{connectionId}");
            return entity;
        }
        entity.SetActiveTime(Clock.Now);

        return await Repository.UpdateAsync(entity, true, token);
    }

    /// <inheritdoc />
    public virtual Task RemoveAsync(string connectionId, CancellationToken token = default)
    {
        return Repository.DeleteAsync(connectionId, autoSave: true, cancellationToken: token);
    }

    /// <inheritdoc />
    public virtual async Task<int> ClearUnactiveAsync(CancellationToken token = default)
    {
        Expression<Func<Connection, bool>> predicate = x => x.ActiveTime < Clock.Now.AddSeconds(-Config.InactiveSeconds);

        var count = await Repository.CountAsync(predicate, cancellationToken: token);

        if (count == 0)
        {
            return 0;
        }
        await Repository.DeleteAsync(predicate, cancellationToken: token);

        return count;
    }

}
