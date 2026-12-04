using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.SessionUnits;
using IczpNet.Chat.Enums;
using System.Linq;
using Microsoft.Extensions.Logging;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Domain.Entities.Events.Distributed;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Json;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace IczpNet.Chat.IdentityUsers;

/// <summary>
/// 创建用户时,创建聊天对象
/// </summary>
/// <param name="sessionUnitManager"></param>
/// <param name="abpDistributedLock"></param>
/// <param name="jsonSerializer"></param>
/// <param name="unitOfWorkManager"></param>
/// <param name="chatObjectManager"></param>
public class SeedDataByUserCreatedDistributedEventHandler(
    ISessionUnitManager sessionUnitManager,
    IAbpDistributedLock abpDistributedLock,
    IJsonSerializer jsonSerializer,
    IUnitOfWorkManager unitOfWorkManager,
    IChatObjectManager chatObjectManager) : DomainService,
    IDistributedEventHandler<EntityCreatedEto<UserEto>>, 
    ITransientDependency
{
    public ISessionUnitManager SessionUnitManager { get; } = sessionUnitManager;
    public IAbpDistributedLock AbpDistributedLock { get; } = abpDistributedLock;
    public IJsonSerializer JsonSerializer { get; } = jsonSerializer;
    public IUnitOfWorkManager UnitOfWorkManager { get; } = unitOfWorkManager;
    public IChatObjectManager ChatObjectManager { get; } = chatObjectManager;

    public IUnitOfWork Begin(AbpUnitOfWorkOptions options, bool requiresNew = false)
    {
        throw new System.NotImplementedException();
    }

    public void BeginReserved(string reservationName, AbpUnitOfWorkOptions options)
    {
        throw new System.NotImplementedException();
    }

    public async Task HandleEventAsync(EntityCreatedEto<UserEto> eventData)
    {
        var userInfo = eventData.Entity;

        using var tenant = CurrentTenant.Change(userInfo.TenantId);

        await using var handle = await AbpDistributedLock.TryAcquireAsync(
            nameof(SeedDataByUserCreatedDistributedEventHandler), System.TimeSpan.FromSeconds(5));

        if (handle == null)
        {
            throw new System.InvalidOperationException("Chat user initialization lock is busy.");
        }

        // 分布式事件要开启工作单元
        using var uow = UnitOfWorkManager.Begin(isTransactional: true);

        //...
        //create chat object
        var userChatObject = (await ChatObjectManager.GetListByUserIdAsync(userInfo.Id))
            .Where(chatObject => chatObject.ObjectType == ChatObjectTypeEnums.Personal)
            .OrderByDescending(chatObject => chatObject.IsDefault)
            .ThenBy(chatObject => chatObject.Id)
            .FirstOrDefault() ?? await ChatObjectManager.GenerateByUserAsync(userInfo);
        if (userChatObject.AppUserId != userInfo.Id)
        {
            throw new System.InvalidOperationException("The chat identity is already assigned to another account.");
        }

        //create session unit
        await SessionUnitManager.GenerateDefaultSessionByChatObjectAsync(userChatObject);

        await uow.CompleteAsync();
    }
}
