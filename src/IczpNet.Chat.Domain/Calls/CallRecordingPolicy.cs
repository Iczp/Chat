using IczpNet.Chat.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Settings;
using Volo.Abp.SettingManagement;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.MultiTenancy;

namespace IczpNet.Chat.Calls;

public sealed record CallRecordingPolicy(
    bool Enabled,
    CallRecordingMode Mode,
    CallRecordingTrigger Trigger,
    int MaxDurationSeconds,
    int RetentionDays,
    IReadOnlyDictionary<string, string> Sources);

public sealed record CallRecordingPolicyResult(CallRecordingPolicy Policy, CallRecordingOptions Options, string ErrorCode);

public class CallRecordingPolicyProvider(
    ISettingStore settings,
    IOptionsMonitor<CallRecordingOptions> options,
    ISettingManager settingManager,
    ICurrentTenant tenant,
    ILogger<CallRecordingPolicyProvider> logger) : ITransientDependency
{
    private static readonly string[] Names =
    [
        ChatSettings.CallRecordingEnabled, ChatSettings.CallRecordingMode, ChatSettings.CallRecordingTrigger,
        ChatSettings.CallRecordingMaxDurationSeconds, ChatSettings.CallRecordingRetentionDays
    ];

    public async Task<CallRecordingPolicyResult> GetAsync(CancellationToken cancellationToken = default)
    {
        CallRecordingOptions defaults;
        try
        {
            defaults = options.CurrentValue;
        }
        catch (Exception ex) when (ex is InvalidOperationException or OptionsValidationException)
        {
            logger.LogWarning("Call recording options cannot be bound ({ErrorType})", ex.GetType().Name);
            return new(null, null, "InvalidConfiguration");
        }

        Dictionary<string, string> values;
        try
        {
            values = (await settings.GetAllAsync(Names, GlobalSettingValueProvider.ProviderName, null)
                .WaitAsync(cancellationToken))
                .ToDictionary(item => item.Name, item => item.Value);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Call recording policy could not be read ({ErrorType})", ex.GetType().Name);
            return new(null, defaults, "PolicyUnavailable");
        }

        var sources = new Dictionary<string, string>();
        string Select(string name, string fallback)
        {
            var value = values.GetValueOrDefault(name);
            sources.Add(name, value == null ? "Options" : "Setting");
            return value ?? fallback;
        }

        var enabledValue = Select(ChatSettings.CallRecordingEnabled, defaults.Enabled);
        var modeValue = Select(ChatSettings.CallRecordingMode, defaults.Mode);
        var triggerValue = Select(ChatSettings.CallRecordingTrigger, defaults.Trigger);
        var durationValue = Select(ChatSettings.CallRecordingMaxDurationSeconds, defaults.MaxDurationSeconds);
        var retentionValue = Select(ChatSettings.CallRecordingRetentionDays, defaults.RetentionDays);
        if (!bool.TryParse(enabledValue, out var enabled)
            || !TryParseMode(modeValue, out var mode)
            || !TryParseTrigger(triggerValue, out var trigger)
            || !TryParseRange(durationValue, 60, 3600, out var maxDuration)
            || !TryParseRange(retentionValue, 1, 365, out var retentionDays))
        {
            logger.LogWarning("Call recording policy has an invalid value");
            return new(null, defaults, "InvalidConfiguration");
        }

        return new(new(enabled, mode, trigger, maxDuration, retentionDays, sources), defaults, null);
    }

    public void EnsureHostScope()
    {
        if (tenant.Id.HasValue)
            throw new AbpAuthorizationException();
    }

    public async Task SetAsync(IReadOnlyDictionary<string, string> overrides)
    {
        EnsureHostScope();
        if (overrides == null || overrides.Count == 0 || overrides.Count > Names.Length)
            throw new BusinessException("Chat:CallRecordingPolicyInvalid");
        foreach (var pair in overrides)
        {
            if (!Names.Contains(pair.Key, StringComparer.Ordinal) || (pair.Value != null && !IsValid(pair.Key, pair.Value)))
                throw new BusinessException("Chat:CallRecordingPolicyInvalid");
        }

        foreach (var pair in overrides)
            await settingManager.SetGlobalAsync(pair.Key, pair.Value);
    }

    private static bool IsValid(string key, string value) => key switch
    {
        ChatSettings.CallRecordingEnabled => bool.TryParse(value, out _),
        ChatSettings.CallRecordingMode => TryParseMode(value, out _),
        ChatSettings.CallRecordingTrigger => TryParseTrigger(value, out _),
        ChatSettings.CallRecordingMaxDurationSeconds => TryParseRange(value, 60, 3600, out _),
        ChatSettings.CallRecordingRetentionDays => TryParseRange(value, 1, 365, out _),
        _ => false
    };

    public static bool TryParseMode(string value, out CallRecordingMode mode)
    {
        if (string.Equals(value, nameof(CallRecordingMode.CompositeVideo), StringComparison.OrdinalIgnoreCase))
        {
            mode = CallRecordingMode.CompositeVideo;
            return true;
        }

        mode = CallRecordingMode.AudioOnly;
        return string.Equals(value, nameof(CallRecordingMode.AudioOnly), StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryParseTrigger(string value, out CallRecordingTrigger trigger)
    {
        if (string.Equals(value, nameof(CallRecordingTrigger.Automatic), StringComparison.OrdinalIgnoreCase))
        {
            trigger = CallRecordingTrigger.Automatic;
            return true;
        }
        trigger = CallRecordingTrigger.Consent;
        return string.Equals(value, nameof(CallRecordingTrigger.Consent), StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryParseRange(string value, int minimum, int maximum, out int result)
        => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result)
            && result >= minimum && result <= maximum;
}
