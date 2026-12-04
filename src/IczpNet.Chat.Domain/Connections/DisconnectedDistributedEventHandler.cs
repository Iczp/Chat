using IczpNet.Chat.ConnectionPools;
using Microsoft.Extensions.Logging;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus;
using Volo.Abp.Uow;

namespace IczpNet.Chat.Connections;

public class DisconnectedDistributedEventHandler(
    IUnitOfWorkManager unitOfWorkManager,
    IConnectionManager connectionManager) : DomainService, ILocalEventHandler<DisconnectedEto>, ITransientDependency
{
    public IUnitOfWorkManager UnitOfWorkManager { get; } = unitOfWorkManager;
    public IConnectionManager ConnectionManager { get; } = connectionManager;

    public async Task HandleEventAsync(DisconnectedEto eventData)
    {
        using var uow = UnitOfWorkManager.Begin();

        Logger.LogWarning($"{nameof(DisconnectedDistributedEventHandler)} 处理事件[{nameof(DisconnectedEto)}] Strat：{eventData.ConnectionId}");

        await ConnectionManager.RemoveAsync(eventData.ConnectionId);

        Logger.LogWarning($"{nameof(DisconnectedDistributedEventHandler)} 处理事件[{nameof(DisconnectedEto)}] End：{eventData.ConnectionId}");

        await uow.CompleteAsync();
    }
}
