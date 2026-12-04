using IczpNet.AbpCommons.Extensions;
using IczpNet.Chat.BaseAppServices;
using IczpNet.Chat.Enums;
using Microsoft.Extensions.Options;
using System;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Uow;

namespace IczpNet.Chat.MessageReports;

public class MessageReportAppService(
    IMessageReportFactRepository factRepository,
    IOptions<MessageReportOptions> options,
    IUnitOfWorkManager unitOfWorkManager) : ChatAppService, IMessageReportAppService
{
    public IOptions<MessageReportOptions> Options { get; } = options;

    protected IMessageReportManager MessageReportManager => LazyServiceProvider.LazyGetRequiredService<IMessageReportManager>();

    /// <summary>
    /// 统计落库
    /// </summary>
    /// <param name="type">
    /// /// 消息报表类型
    /// 20: Month 月,
    /// 30: Day 日,
    /// 40: Hour 时,
    /// </param>
    /// <param name="dateBucket"></param>
    /// <returns></returns>
    public Task<bool> FlushAsync([Required] MessageReportTypes type, long dateBucket)
    {
        return MessageReportManager.FlushAsync(type, dateBucket);
    }

    /// <summary>
    /// 配置信息
    /// </summary>
    /// <returns></returns>
    public Task<MessageReportOptions> GetOptionsAsync()
    {
        return Task.FromResult(Options.Value);
    }

    private IUnitOfWork BeginConsistentRead()
    {
        return Options.Value.DurableFactsEnabled
            ? unitOfWorkManager.Begin(requiresNew: true, isTransactional: true, isolationLevel: IsolationLevel.Serializable)
            : null;
    }

    protected async Task<PagedResultDto<MessageReportDto>> GetListInternalAsync(MessageReportGetListInput input)
    {
        using var read = BeginConsistentRead();
        var queryable = await factRepository.GetTotalsAsync(input.ReportType, Options.Value.DurableFactsEnabled);

        var query = queryable
           .WhereIf(input.SessionId.HasValue, x => x.SessionId == input.SessionId)
           .WhereIf(input.MessageTypes.IsAny(), x => input.MessageTypes.Contains(x.MessageType))
           .WhereIf(input.DateBucket.HasValue, x => x.DateBucket == input.DateBucket)
           .WhereIf(input.StartDateBucket.HasValue, x => x.DateBucket >= input.StartDateBucket)
           .WhereIf(input.EndDateBucket.HasValue, x => x.DateBucket < input.EndDateBucket)
           ;

        var page = await GetPagedListAsync(query.Select(x => new MessageReportDto
        {
            SessionId = x.SessionId,
            MessageType = x.MessageType,
            DateBucket = x.DateBucket,
            Count = x.Count
        }), input, x => x.OrderByDescending(x => x.DateBucket));
        if (read != null)
        {
            await read.CompleteAsync();
        }
        return page;
    }

    /// <summary>
    /// 报表
    /// </summary>
    /// <returns></returns>
    public Task<PagedResultDto<MessageReportDto>> GetListAsync(MessageReportGetListInput input)
    {
        return GetListInternalAsync(input);
    }

    protected async Task<PagedResultDto<MessageSummaryDto>> GetSummaryInternalAsync(MessageReportSummaryGetListInput input)
    {
        using var read = BeginConsistentRead();
        var queryable = await factRepository.GetTotalsAsync(input.ReportType, Options.Value.DurableFactsEnabled);

        var query = queryable
            .WhereIf(input.SessionId.HasValue, x => x.SessionId == input.SessionId)
            .WhereIf(input.MessageTypes.IsAny(), x => input.MessageTypes.Contains(x.MessageType))
            .WhereIf(input.DateBucket.HasValue, x => x.DateBucket == input.DateBucket)
            .WhereIf(input.StartDateBucket.HasValue, x => x.DateBucket >= input.StartDateBucket)
            .WhereIf(input.EndDateBucket.HasValue, x => x.DateBucket < input.EndDateBucket)
            .GroupBy(x => x.DateBucket)
            .Select(x => new MessageSummaryDto()
            {
                SessionId = x.FirstOrDefault().SessionId,
                DateBucket = x.Key,
                TotalCount = x.Sum(y => y.Count),
            });
        var page = await GetPagedListAsync(query, input, x => x.OrderByDescending(x => x.DateBucket));
        if (read != null)
        {
            await read.CompleteAsync();
        }
        return page;
    }

    /// <summary>
    /// 汇总
    /// </summary>
    public Task<PagedResultDto<MessageSummaryDto>> GetSummaryAsync( MessageReportSummaryGetListInput input)
    {
        return GetSummaryInternalAsync( input);

    }


}
