using IczpNet.Chat.Admin.Permissions;
using IczpNet.Chat.Calls;
using Microsoft.AspNetCore.Authorization;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Auditing;

namespace IczpNet.Chat.Admin.Calls;

[Authorize(ChatAdminPermissions.CallRecording.Read)]
public class CallRecordingPolicyAppService(CallRecordingPolicyProvider policies, EgressHealthProbe health)
    : ApplicationService, ICallRecordingPolicyAppService
{
    public async Task<CallRecordingPolicyDto> GetAsync()
    {
        policies.EnsureHostScope();
        var result = await policies.GetAsync();
        var policy = result.Policy;
        var availability = result.ErrorCode ?? (policy.Enabled ? await health.GetStatusAsync(result.Options, default) : "Disabled");
        return new(policy?.Enabled, policy?.Mode.ToString(), policy?.MaxDurationSeconds, policy?.RetentionDays, policy?.Sources, availability, policy?.Trigger.ToString());
    }

    [Authorize(ChatAdminPermissions.CallRecording.Update)]
    [Audited]
    public Task SetAsync(CallRecordingPolicyInput input) => policies.SetAsync(input.Overrides);
}
