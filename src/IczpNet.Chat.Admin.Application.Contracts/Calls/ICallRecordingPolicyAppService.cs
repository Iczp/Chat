using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace IczpNet.Chat.Admin.Calls;

public interface ICallRecordingPolicyAppService : IApplicationService
{
    Task<CallRecordingPolicyDto> GetAsync();
    Task SetAsync(CallRecordingPolicyInput input);
}

public class CallRecordingPolicyInput
{
    public Dictionary<string, string> Overrides { get; set; }
}

public record CallRecordingPolicyDto(bool? Enabled, string Mode, int? MaxDurationSeconds, int? RetentionDays,
    IReadOnlyDictionary<string, string> Sources, string Availability, string Trigger);
