using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace IczpNet.Chat.Admin.Calls;

public interface ICallRecordingAdminAppService : IApplicationService
{
    Task<PagedResultDto<CallRecordingAdminDto>> GetListAsync(CallRecordingListInput input, CancellationToken cancellationToken = default);
    Task<CallRecordingAdminPageDto> GetByCallAsync(Guid callId, int? afterEpoch, CancellationToken cancellationToken = default);
    Task<CallRecordingAdminPageDto> GetPendingAsync(CallRecordingPendingInput input, CancellationToken cancellationToken = default);
    Task<CallRecordingAdminDto> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CallRecordingAdminPlaybackDto> GetPlaybackAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CallRecordingShareDto> SendAsync(Guid id, CallRecordingShareInput input, CancellationToken cancellationToken = default);
    Task RevokeShareAsync(Guid id, CancellationToken cancellationToken = default);
    Task RetryShareAsync(Guid id, CancellationToken cancellationToken = default);
    Task<CallRecordingSharePageDto> GetSharesAsync(Guid id, CallRecordingShareListInput input, CancellationToken cancellationToken = default);
    Task ManageAsync(Guid id, CallRecordingAdminActionInput input, CancellationToken cancellationToken = default);
}

public class CallRecordingAdminActionInput
{
    public string Action { get; set; }
}

public class CallRecordingPendingInput
{
    public DateTime? AfterTime { get; set; }
    public Guid? AfterId { get; set; }
}

public class CallRecordingListInput : PagedResultRequestDto
{
    public Guid? CallId { get; set; }
    public int? Trigger { get; set; }
    public int? Status { get; set; }
    public int? Mode { get; set; }
}

public class CallRecordingShareInput
{
    public Guid SenderSessionUnitId { get; set; }
    public Guid RecipientSessionUnitId { get; set; }
    public Guid RecipientUserId { get; set; }
    public string RequestId { get; set; }
}

public class CallRecordingShareListInput
{
    public DateTime? AfterTime { get; set; }
    public Guid? AfterId { get; set; }
}

public record CallRecordingSharePageDto(List<CallRecordingShareDto> Items, bool HasMore);

public record CallRecordingShareDto(Guid Id, Guid RecordingId, Guid RecipientSessionUnitId, Guid RecipientUserId, DateTime CreatedAtUtc, long? MessageId,
    DateTime? RevokedAtUtc, int DeliveryAttempts, string DeliveryError, DateTime? NextAttemptAtUtc);

public record CallRecordingAdminPageDto(List<CallRecordingAdminDto> Items, bool HasMore);

public record CallRecordingAdminDto(Guid Id, Guid CallId, int RoomEpoch, int Mode, int Status,
    string EgressId, DateTime? StartedAtUtc, DateTime? EndedAtUtc, DateTime? ExpiresAtUtc,
    long? DurationMilliseconds, long? FileSizeBytes, string FailureCode, DateTime? NextAttemptAtUtc,
    DateTime? StopRequestedAtUtc, DateTime? DeletedAtUtc, int Trigger);

public record CallRecordingAdminPlaybackDto(string Url, DateTime ExpiresAtUtc);
