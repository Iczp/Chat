using IczpNet.Chat.Calls;
using IczpNet.Chat.Settings;
using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.SessionUnits;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.MultiTenancy;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.DependencyInjection;
using Volo.Abp.SettingManagement;
using Volo.Abp.Settings;
using Volo.Abp.Uow;
using Xunit;

namespace IczpNet.Chat.Domain.Tests.Calls;

public class CallRecording_Tests
{
    [Fact]
    public async Task Admin_reconciliation_preserves_ambiguous_start_and_requests_stop()
    {
        var id = Guid.NewGuid();
        var row = new CallRecording(id)
        {
            Status = CallRecordingStatus.Failed,
            FailureCode = "EgressReconciliationExpired"
        };
        var repository = Substitute.For<IRepository<CallRecording, Guid>>();
        repository.GetAsync(id, Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(row);
        var manager = RecordingManager(repository);

        await manager.ManageAdminAsync(id, "reconcile");

        Assert.Equal(CallRecordingStatus.Failed, row.Status);
        Assert.NotNull(row.StopRequestedAtUtc);
        Assert.NotNull(row.NextAttemptAtUtc);
    }

    [Fact]
    public async Task Admin_deletion_immediately_revokes_playback_and_queues_cleanup()
    {
        var id = Guid.NewGuid();
        var row = new CallRecording(id) { Status = CallRecordingStatus.Completed, ExpiresAtUtc = DateTime.UtcNow.AddDays(1) };
        var repository = Substitute.For<IRepository<CallRecording, Guid>>();
        repository.GetAsync(id, Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(row);
        var manager = RecordingManager(repository);

        await manager.ManageAdminAsync(id, "delete");

        Assert.Equal(CallRecordingStatus.Expired, row.Status);
        Assert.True(row.ExpiresAtUtc <= DateTime.UtcNow);
        Assert.NotNull(row.NextAttemptAtUtc);
        await Assert.ThrowsAsync<BusinessException>(() => manager.ManageAdminAsync(id, "stop"));
    }

    [Fact]
    public async Task Global_false_overrides_enabled_options_and_missing_fields_fall_back()
    {
        var source = Policy(new() { Enabled = "true", RetentionDays = "14" }, new SettingValue(ChatSettings.CallRecordingEnabled, "false"));
        var result = await source.GetAsync();

        Assert.False(result.Policy.Enabled);
        Assert.Equal(14, result.Policy.RetentionDays);
        Assert.Equal("Setting", result.Policy.Sources[ChatSettings.CallRecordingEnabled]);
        Assert.Equal("Options", result.Policy.Sources[ChatSettings.CallRecordingRetentionDays]);
    }

    [Fact]
    public async Task An_explicit_empty_setting_disables_new_recordings()
    {
        var source = Policy(new() { Enabled = "true" }, new SettingValue(ChatSettings.CallRecordingEnabled, ""));
        var result = await source.GetAsync();

        Assert.Equal("InvalidConfiguration", result.ErrorCode);
        Assert.Null(result.Policy);
    }

    [Fact]
    public async Task Trigger_uses_options_until_a_global_override_is_set()
    {
        var defaults = await Policy(new() { Trigger = "Automatic" }).GetAsync();
        Assert.Equal(CallRecordingTrigger.Automatic, defaults.Policy.Trigger);
        Assert.Equal("Options", defaults.Policy.Sources[ChatSettings.CallRecordingTrigger]);

        var overridden = await Policy(new() { Trigger = "Automatic" },
            new SettingValue(ChatSettings.CallRecordingTrigger, "Consent")).GetAsync();
        Assert.Equal(CallRecordingTrigger.Consent, overridden.Policy.Trigger);
        Assert.Equal("Setting", overridden.Policy.Sources[ChatSettings.CallRecordingTrigger]);
        Assert.Null((await Policy(new() { Trigger = "unexpected" }).GetAsync()).Policy);
    }

    [Fact]
    public async Task Admin_playback_requires_an_authenticated_actor_and_automatic_recording()
    {
        var id = Guid.NewGuid();
        var repository = Substitute.For<IRepository<CallRecording, Guid>>();
        repository.FindAsync(id, Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(new CallRecording(id)
        {
            Trigger = CallRecordingTrigger.Consent,
            Status = CallRecordingStatus.Completed,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(1)
        });
        var manager = RecordingManager(repository);

        await Assert.ThrowsAsync<AbpAuthorizationException>(() => manager.GetAdminPlaybackAsync(id, null));
        await Assert.ThrowsAsync<BusinessException>(() => manager.GetAdminPlaybackAsync(id, Guid.NewGuid()));
    }

    [Fact]
    public async Task Shared_recording_rejects_another_account_and_a_revoked_grant()
    {
        var shareId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var share = new CallRecordingShare(shareId)
        {
            RecipientSessionUnitId = unitId,
            RecipientUserId = recipientId,
            MessageId = 1
        };
        var unitManager = Substitute.For<ISessionUnitManager>();
        unitManager.GetCacheAsync(unitId).Returns(new SessionUnitCacheItem { OwnerId = 42, IsEnabled = true });
        var objects = Substitute.For<IChatObjectManager>();
        objects.GetIdListByUserIdAsync(Arg.Any<Guid>()).Returns(new List<long> { 42 });
        var shares = Substitute.For<IRepository<CallRecordingShare, Guid>>();
        shares.FindAsync(shareId, Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(share);
        var lazy = Substitute.For<IAbpLazyServiceProvider>();
        lazy.LazyGetRequiredService<ISessionUnitManager>().Returns(unitManager);
        lazy.LazyGetRequiredService<IChatObjectManager>().Returns(objects);
        lazy.LazyGetRequiredService<IRepository<CallRecordingShare, Guid>>().Returns(shares);
        var manager = RecordingManager(Substitute.For<IRepository<CallRecording, Guid>>());
        manager.LazyServiceProvider = lazy;

        await Assert.ThrowsAsync<AbpAuthorizationException>(() => manager.AuthorizeSharedContentAsync(shareId, unitId, otherId));
        share.RevokedAtUtc = DateTime.UtcNow;
        await Assert.ThrowsAsync<AbpAuthorizationException>(() => manager.AuthorizeSharedContentAsync(shareId, unitId, recipientId));
    }

    [Fact]
    public async Task Disabled_feature_skips_egress_probe()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        using var probe = new EgressHealthProbe(factory);
        var check = new CallRecordingHealthCheck(Policy(new()), probe);

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.Equal("Disabled", result.Data["status"]);
        factory.DidNotReceive().CreateClient(Arg.Any<string>());
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "{\"CpuLoad\":4}", HealthStatus.Healthy, "EgressReachable")]
    [InlineData(HttpStatusCode.OK, "{\"status\":\"healthy\"}", HealthStatus.Unhealthy, "EgressUnavailable")]
    [InlineData(HttpStatusCode.BadGateway, "{}", HealthStatus.Unhealthy, "EgressUnavailable")]
    public async Task Enabled_health_validates_the_actual_egress_response(HttpStatusCode code, string body, HealthStatus health, string status)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(EgressHealthProbe.ClientName).Returns(_ => new HttpClient(new Handler(code, body)));
        using var probe = new EgressHealthProbe(factory);
        var check = new CallRecordingHealthCheck(Policy(new() { Enabled = "true", HealthUrl = "http://egress:8081/" }), probe);

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(health, result.Status);
        Assert.Equal(status, result.Data["status"]);
    }

    [Fact]
    public void Unified_egress_parser_preserves_required_file_result_fields()
    {
        using var document = JsonDocument.Parse("""
            {"egressId":"EG_1","roomName":"r","roomId":"RM_1","status":"EGRESS_COMPLETE",
             "updatedAt":"1760000000000000000","egress":{"outputs":[{"file":{"filepath":"calls/1.mp4"}}]},
             "fileResults":[{"filename":"other-name.mp4","size":"1200","duration":"2000000000"}]}
            """);
        var result = LiveKitEgressInfo.Read(document.RootElement);

        Assert.Equal(LiveKitEgressStatus.Complete, result.Status);
        Assert.Equal("calls/1.mp4", result.ObjectKey);
        Assert.Equal(1200L, result.Size);
        Assert.Equal(2000000000L, result.DurationNs);
    }

    [Fact]
    public void Recording_status_stays_numeric_with_the_api_hosts_enum_converter()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        var snapshot = new CallHeartbeatResultDto { RecordingStatus = (int)CallRecordingStatus.Recording };
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(snapshot, options));

        Assert.Equal(3, document.RootElement.GetProperty("recordingStatus").GetInt32());
    }

    private static CallRecordingPolicyProvider Policy(CallRecordingOptions options, params SettingValue[] settings)
    {
        var source = Substitute.For<ISettingStore>();
        source.GetAllAsync(Arg.Any<string[]>(), GlobalSettingValueProvider.ProviderName, null)
            .Returns(Task.FromResult(new List<SettingValue>(settings)));
        var monitor = Substitute.For<IOptionsMonitor<CallRecordingOptions>>();
        monitor.CurrentValue.Returns(options);
        return new(source, monitor, Substitute.For<ISettingManager>(), Substitute.For<ICurrentTenant>(),
            NullLogger<CallRecordingPolicyProvider>.Instance);
    }

    private static CallRecordingManager RecordingManager(IRepository<CallRecording, Guid> repository)
        => new(repository, Substitute.For<IRepository<CallRecordingConsent, Guid>>(),
            Substitute.For<IRepository<CallRecordingPlaybackGrant, Guid>>(), Substitute.For<IRepository<CallRecord, Guid>>(),
            Substitute.For<IRepository<CallParticipant, Guid>>(), Policy(new()),
            Substitute.For<IOptionsMonitor<CallRecordingOptions>>(), Substitute.For<ICallRecordingStorage>(),
            Substitute.For<IUnitOfWorkManager>());

    private sealed class Handler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
    }
}
