using Microsoft.Extensions.Diagnostics.HealthChecks;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace IczpNet.Chat.Calls;

public class EgressHealthProbe(IHttpClientFactory httpClientFactory) : ISingletonDependency, IDisposable
{
    public const string ClientName = "LiveKitEgressHealth";

    private readonly SemaphoreSlim _refresh = new(1, 1);
    private ProbeResult _cached;

    public async Task<string> GetStatusAsync(CallRecordingOptions options, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(options.HealthUrl, UriKind.Absolute, out var url)
            || url.Scheme is not ("http" or "https") || url.UserInfo.Length != 0)
        {
            return "EgressUnavailable";
        }

        var cache = Volatile.Read(ref _cached);
        if (cache?.Url == url && cache.ExpiresAtUtc > DateTime.UtcNow)
        {
            return cache.Code;
        }

        await _refresh.WaitAsync(cancellationToken);
        try
        {
            cache = _cached;
            if (cache?.Url == url && cache.ExpiresAtUtc > DateTime.UtcNow)
            {
                return cache.Code;
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.ProbeTimeoutSeconds, 1, 10)));
            var code = "EgressUnavailable";
            try
            {
                using var client = httpClientFactory.CreateClient(ClientName);
                using var response = await client.GetAsync(url, timeout.Token);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
                    using var document = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token);
                    if (document.RootElement.ValueKind == JsonValueKind.Object
                        && document.RootElement.TryGetProperty("CpuLoad", out var cpu)
                        && cpu.ValueKind == JsonValueKind.Number)
                    {
                        code = "EgressReachable";
                    }
                }
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested
                && ex is HttpRequestException or IOException or JsonException or OperationCanceledException)
            {
                // Keep an expired success from admitting another recording when the probe fails.
            }

            Volatile.Write(ref _cached, new(url, DateTime.UtcNow.AddSeconds(Math.Clamp(options.ProbeCacheSeconds, 1, 60)), code));
            return code;
        }
        finally
        {
            _refresh.Release();
        }
    }

    public void Dispose() => _refresh.Dispose();

    private sealed record ProbeResult(Uri Url, DateTime ExpiresAtUtc, string Code);
}

public class CallRecordingHealthCheck(CallRecordingPolicyProvider policies, EgressHealthProbe probe) : IHealthCheck
{
    public const string Name = "livekit-egress";
    public const string Tag = "recording";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var resolution = await policies.GetAsync(cancellationToken);
        var status = resolution.ErrorCode;
        if (status == null)
        {
            status = resolution.Policy.Enabled
                ? await probe.GetStatusAsync(resolution.Options, cancellationToken)
                : "Disabled";
        }

        var data = new Dictionary<string, object> { ["status"] = status };
        return status is "Disabled" or "EgressReachable"
            ? HealthCheckResult.Healthy(data: data)
            : HealthCheckResult.Unhealthy(data: data);
    }
}
