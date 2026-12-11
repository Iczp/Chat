using IczpNet.Chat.Connections;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.Options;
using IczpNet.Chat.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.SettingManagement;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace IczpNet.Chat.Licenses;

public interface ILicenseStateProvider
{
    LicenseEvaluationSnapshot GetSnapshot();

    Task<LicenseEvaluationSnapshot> RefreshAsync(bool advanceHighWaterMark = false, CancellationToken cancellationToken = default);

    Task<LicenseEvaluationSnapshot> ActivateAsync(string rawLicenseToken, CancellationToken cancellationToken = default);

    Task<LicenseCsrInfo> GetRequestCodeAsync(CancellationToken cancellationToken = default);
}

public class LicenseStateProvider : ILicenseStateProvider, ISingletonDependency
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private const int SettingChunkMaxLen = 1800;
    private const string RedisHwmKey = "Chat:License:HighWaterMark";
    private const string RedisTokenCacheKey = "Chat:License:ActiveToken";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly INativeLicenseBridge _nativeBridge;
    private readonly IOptions<LicenseOptions> _options;
    private readonly IClock _clock;
    private readonly ILogger<LicenseStateProvider> _logger;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly ConcurrentDictionary<string, string> _inMemorySettingsFallback = new(StringComparer.Ordinal);

    private volatile LicenseEvaluationSnapshot _currentSnapshot;
    private int _redisSubscribed;

    public LicenseStateProvider(
        IServiceScopeFactory scopeFactory,
        INativeLicenseBridge nativeBridge,
        IOptions<LicenseOptions> options,
        IClock clock,
        ILogger<LicenseStateProvider> logger)
    {
        _scopeFactory = scopeFactory;
        _nativeBridge = nativeBridge;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    public LicenseEvaluationSnapshot GetSnapshot()
    {
        var snap = _currentSnapshot;
        if (snap != null)
        {
            return snap;
        }

        // First lazy access before background worker warms up
        return RefreshAsync(advanceHighWaterMark: false).GetAwaiter().GetResult();
    }

    public async Task<LicenseCsrInfo> GetRequestCodeAsync(CancellationToken cancellationToken = default)
    {
        var snap = _currentSnapshot ?? await RefreshAsync(advanceHighWaterMark: false, cancellationToken);
        return BuildCsrInfo(snap.InstallationId);
    }

    public async Task<LicenseEvaluationSnapshot> ActivateAsync(string rawLicenseToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawLicenseToken))
        {
            throw new UserFriendlyException("授权文件内容不能为空。", ChatErrorCodes.Licenses.InvalidSignature);
        }

        var cleaned = NativeLicenseBridge.StripArmor(rawLicenseToken);
        if (cleaned.Length > SettingChunkMaxLen * 2)
        {
            throw new UserFriendlyException("授权文件长度超出限制。", ChatErrorCodes.Licenses.InvalidSignature);
        }

        // 1. Verify NativeAOT & assembly integrity first
        if (!_nativeBridge.VerifyAssemblies(null, out var integrityError))
        {
            _logger.LogError("Assembly integrity check failed during activation: {Error}", integrityError);
            throw new BusinessException(ChatErrorCodes.Licenses.IntegrityTampered)
                .WithData("Reason", integrityError);
        }

        // 2. Cryptographic ECDSA P-256 signature verification
        if (!_nativeBridge.TryVerifyToken(cleaned, out var payloadJson, out var verifyError))
        {
            _logger.LogWarning("License signature verification failed: {Error}", verifyError);
            throw new BusinessException(ChatErrorCodes.Licenses.InvalidSignature);
        }

        var payload = JsonSerializer.Deserialize<LicensePayload>(payloadJson, JsonOptions)
            ?? throw new BusinessException(ChatErrorCodes.Licenses.InvalidSignature);

        if (string.IsNullOrWhiteSpace(payload.LicenseId))
        {
            throw new BusinessException(ChatErrorCodes.Licenses.InvalidSignature);
        }

        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var installationId = await GetOrCreateInstallationIdAsync(scope.ServiceProvider, cancellationToken);
            var csr = BuildCsrInfo(installationId);

            // 3. Binding fingerprint check
            if (!IsBindingMatched(payload.Binding, csr))
            {
                throw new BusinessException(ChatErrorCodes.Licenses.BindingMismatch);
            }

            // 4. Anti-replay monotonic sequence check
            var maxSeq = await GetStoredMaxSequenceAsync(scope.ServiceProvider, installationId);
            if (payload.Sequence < maxSeq)
            {
                throw new BusinessException(ChatErrorCodes.Licenses.SequenceRollback);
            }

            // 5. Clock tamper check before accepting activation
            var nowUtc = GetUtcNow();
            var tolerance = TimeSpan.FromMinutes(Math.Max(1, _options.Value.ClockSkewToleranceMinutes));
            if (nowUtc < payload.IssuedAt - tolerance)
            {
                throw new BusinessException(ChatErrorCodes.Licenses.ClockTampered);
            }

            var maxBusinessUtc = await GetMaxBusinessTimestampUtcAsync(scope.ServiceProvider, cancellationToken);
            if (maxBusinessUtc.HasValue && nowUtc < maxBusinessUtc.Value - tolerance)
            {
                throw new BusinessException(ChatErrorCodes.Licenses.ClockTampered);
            }

            var hwmCheck = await ValidateAndAdvanceHighWaterMarkAsync(
                scope.ServiceProvider,
                installationId,
                payload.LicenseId,
                nowUtc,
                tolerance,
                requireExistingIfActivated: maxSeq > 0,
                advance: true);
            if (!hwmCheck)
            {
                throw new BusinessException(ChatErrorCodes.Licenses.ClockTampered);
            }

            // 6. Persist token, sequence, and new HWM
            await SaveTokenAsync(scope.ServiceProvider, cleaned);
            await SaveMaxSequenceAsync(scope.ServiceProvider, installationId, payload.Sequence);

            var snapshot = EvaluatePayload(payload, csr, nowUtc, hwmTampered: false);
            _currentSnapshot = snapshot;

            // 7. Broadcast refresh across all chat-api replicas and chat-worker
            await BroadcastRefreshAsync(scope.ServiceProvider, payload);

            _logger.LogInformation(
                "Activated license {LicenseId} (Seq={Sequence}, Edition={Edition}, ExpiresAt={ExpiresAt:O}, MaxUsers={MaxUsers}, MaxOnlineUsers={MaxOnlineUsers})",
                payload.LicenseId,
                payload.Sequence,
                payload.Edition,
                payload.ExpiresAt,
                payload.Quotas?.MaxUsers,
                payload.Quotas?.MaxOnlineUsers);

            return snapshot;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public async Task<LicenseEvaluationSnapshot> RefreshAsync(bool advanceHighWaterMark = false, CancellationToken cancellationToken = default)
    {
        EnsureRedisSubscription();

        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var sp = scope.ServiceProvider;
            var installationId = await GetOrCreateInstallationIdAsync(sp, cancellationToken);
            var csr = BuildCsrInfo(installationId);
            var nowUtc = GetUtcNow();
            var isSealed = _nativeBridge.IsSealedBuild;
            var enforcementEnabled = isSealed || _options.Value.EnforcementEnabled;

            // 1. Check NativeAOT & assembly SHA-256 integrity
            if (!_nativeBridge.VerifyAssemblies(null, out var integrityError))
            {
                _logger.LogError("License assembly integrity verification failed: {Error}", integrityError);
                var tamperedSnap = CreateErrorSnapshot(
                    csr,
                    nowUtc,
                    enforcementEnabled,
                    isSealed,
                    LicenseStatus.IntegrityTampered,
                    ChatErrorCodes.Licenses.IntegrityTampered,
                    integrityError);
                _currentSnapshot = tamperedSnap;
                return tamperedSnap;
            }

            // 2. Load raw token (DB persisted -> Mounted file -> Env variable)
            var rawToken = await LoadEffectiveTokenAsync(sp, installationId);
            if (string.IsNullOrWhiteSpace(rawToken))
            {
                var unlicensedSnap = CreateErrorSnapshot(
                    csr,
                    nowUtc,
                    enforcementEnabled,
                    isSealed,
                    LicenseStatus.Unlicensed,
                    ChatErrorCodes.Licenses.Unlicensed,
                    "No license activated.");
                _currentSnapshot = unlicensedSnap;
                return unlicensedSnap;
            }

            // 3. Verify token cryptographic signature
            if (!_nativeBridge.TryVerifyToken(rawToken, out var payloadJson, out var verifyError))
            {
                var invalidSnap = CreateErrorSnapshot(
                    csr,
                    nowUtc,
                    enforcementEnabled,
                    isSealed,
                    LicenseStatus.InvalidSignature,
                    ChatErrorCodes.Licenses.InvalidSignature,
                    verifyError);
                _currentSnapshot = invalidSnap;
                return invalidSnap;
            }

            LicensePayload payload;
            try
            {
                payload = JsonSerializer.Deserialize<LicensePayload>(payloadJson, JsonOptions);
            }
            catch (Exception ex)
            {
                var parseErrSnap = CreateErrorSnapshot(
                    csr,
                    nowUtc,
                    enforcementEnabled,
                    isSealed,
                    LicenseStatus.InvalidSignature,
                    ChatErrorCodes.Licenses.InvalidSignature,
                    ex.Message);
                _currentSnapshot = parseErrSnap;
                return parseErrSnap;
            }

            if (payload == null || string.IsNullOrWhiteSpace(payload.LicenseId))
            {
                var nullPayloadSnap = CreateErrorSnapshot(
                    csr,
                    nowUtc,
                    enforcementEnabled,
                    isSealed,
                    LicenseStatus.InvalidSignature,
                    ChatErrorCodes.Licenses.InvalidSignature,
                    "Empty license payload.");
                _currentSnapshot = nullPayloadSnap;
                return nullPayloadSnap;
            }

            // 4. Binding fingerprint verification
            if (!IsBindingMatched(payload.Binding, csr))
            {
                var bindingSnap = CreateErrorSnapshot(
                    csr,
                    nowUtc,
                    enforcementEnabled,
                    isSealed,
                    LicenseStatus.BindingMismatch,
                    ChatErrorCodes.Licenses.BindingMismatch,
                    $"Expected binding mode {payload.Binding?.Mode} did not match current environment.",
                    payload);
                _currentSnapshot = bindingSnap;
                return bindingSnap;
            }

            // 5. Monotonic sequence verification
            var maxSeq = await GetStoredMaxSequenceAsync(sp, installationId);
            if (maxSeq > 0 && payload.Sequence < maxSeq)
            {
                var seqSnap = CreateErrorSnapshot(
                    csr,
                    nowUtc,
                    enforcementEnabled,
                    isSealed,
                    LicenseStatus.InvalidSignature,
                    ChatErrorCodes.Licenses.SequenceRollback,
                    $"License sequence {payload.Sequence} is older than activated sequence {maxSeq}.",
                    payload);
                _currentSnapshot = seqSnap;
                return seqSnap;
            }

            // 6. Triple clock-tamper verification (IssuedAt + Signed HWM + IM Business Message/Connection timestamps)
            var tolerance = TimeSpan.FromMinutes(Math.Max(1, _options.Value.ClockSkewToleranceMinutes));
            var clockTampered = false;

            if (nowUtc < payload.IssuedAt - tolerance)
            {
                clockTampered = true;
            }

            if (!clockTampered)
            {
                var maxBusinessUtc = await GetMaxBusinessTimestampUtcAsync(sp, cancellationToken);
                if (maxBusinessUtc.HasValue && nowUtc < maxBusinessUtc.Value - tolerance)
                {
                    _logger.LogError(
                        "Clock rollback detected via IM business data! SystemUtc={Now:O}, MaxBusinessUtc={MaxBiz:O}",
                        nowUtc, maxBusinessUtc.Value);
                    clockTampered = true;
                }
            }

            if (!clockTampered)
            {
                var hwmOk = await ValidateAndAdvanceHighWaterMarkAsync(
                    sp,
                    installationId,
                    payload.LicenseId,
                    nowUtc,
                    tolerance,
                    requireExistingIfActivated: maxSeq > 0,
                    advance: advanceHighWaterMark);
                if (!hwmOk)
                {
                    clockTampered = true;
                }
            }

            var evaluated = EvaluatePayload(payload, csr, nowUtc, clockTampered, enforcementEnabled, isSealed);
            _currentSnapshot = evaluated;
            return evaluated;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private LicenseEvaluationSnapshot EvaluatePayload(
        LicensePayload payload,
        LicenseCsrInfo csr,
        DateTimeOffset nowUtc,
        bool hwmTampered,
        bool? enforcementOverride = null,
        bool? sealedOverride = null)
    {
        var isSealed = sealedOverride ?? _nativeBridge.IsSealedBuild;
        var enforcement = enforcementOverride ?? (isSealed || _options.Value.EnforcementEnabled);

        if (hwmTampered)
        {
            return CreateErrorSnapshot(
                csr,
                nowUtc,
                enforcement,
                isSealed,
                LicenseStatus.ClockTampered,
                ChatErrorCodes.Licenses.ClockTampered,
                "System clock rollback or High-Water Mark tampering detected.",
                payload);
        }

        var graceDays = Math.Max(0, payload.GraceDays);
        var graceEndsAt = payload.ExpiresAt.AddDays(graceDays);
        var status = LicenseStatus.Valid;
        string errorCode = null;
        var daysLeft = (int)Math.Ceiling((payload.ExpiresAt - nowUtc).TotalDays);
        var graceDaysLeft = 0;

        if (nowUtc <= payload.ExpiresAt)
        {
            daysLeft = Math.Max(0, daysLeft);
            if (daysLeft <= Math.Max(1, _options.Value.ExpiringWarningDays))
            {
                status = LicenseStatus.ExpiringSoon;
            }
        }
        else if (graceDays > 0 && nowUtc <= graceEndsAt)
        {
            daysLeft = 0;
            graceDaysLeft = Math.Max(1, (int)Math.Ceiling((graceEndsAt - nowUtc).TotalDays));
            status = LicenseStatus.GraceReadOnly;
            errorCode = ChatErrorCodes.Licenses.GraceReadOnly;
        }
        else
        {
            daysLeft = 0;
            graceDaysLeft = 0;
            status = LicenseStatus.Expired;
            errorCode = ChatErrorCodes.Licenses.Expired;
        }

        return new LicenseEvaluationSnapshot
        {
            EnforcementEnabled = enforcement,
            IsNativeVerifierLoaded = _nativeBridge.IsNativeLoaded,
            IsSealedBuild = isSealed,
            Status = status,
            ErrorCode = errorCode,
            StatusDetail = status.ToString(),
            Payload = payload,
            EvaluatedAt = nowUtc,
            EffectiveGraceEndsAt = graceDays > 0 ? graceEndsAt : payload.ExpiresAt,
            DaysLeft = daysLeft,
            GraceDaysLeft = graceDaysLeft,
            InstallationId = csr.InstallationId,
            HasHostMachineId = csr.HasHostMachineId,
            DbOnlyFingerprint = csr.DbOnlyFingerprint,
            HostAndDbFingerprint = csr.HostAndDbFingerprint,
            RequestCode = csr.RequestCode
        };
    }

    private LicenseEvaluationSnapshot CreateErrorSnapshot(
        LicenseCsrInfo csr,
        DateTimeOffset nowUtc,
        bool enforcement,
        bool isSealed,
        LicenseStatus status,
        string errorCode,
        string detail,
        LicensePayload payload = null)
    {
        return new LicenseEvaluationSnapshot
        {
            EnforcementEnabled = enforcement,
            IsNativeVerifierLoaded = _nativeBridge.IsNativeLoaded,
            IsSealedBuild = isSealed,
            Status = status,
            ErrorCode = errorCode,
            StatusDetail = detail,
            Payload = payload,
            EvaluatedAt = nowUtc,
            InstallationId = csr.InstallationId,
            HasHostMachineId = csr.HasHostMachineId,
            DbOnlyFingerprint = csr.DbOnlyFingerprint,
            HostAndDbFingerprint = csr.HostAndDbFingerprint,
            RequestCode = csr.RequestCode
        };
    }

    private static bool IsBindingMatched(LicenseBinding binding, LicenseCsrInfo csr)
    {
        if (binding == null)
        {
            return true;
        }

        var mode = binding.GetParsedMode();
        if (mode == LicenseBindingMode.None)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(binding.Fingerprint))
        {
            return false;
        }

        return mode switch
        {
            LicenseBindingMode.DbOnly => string.Equals(binding.Fingerprint.Trim(), csr.DbOnlyFingerprint, StringComparison.OrdinalIgnoreCase),
            LicenseBindingMode.HostAndDb => !string.IsNullOrWhiteSpace(csr.HostAndDbFingerprint) &&
                                            string.Equals(binding.Fingerprint.Trim(), csr.HostAndDbFingerprint, StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    private LicenseCsrInfo BuildCsrInfo(string installationId)
    {
        var hostMachineId = TryReadHostMachineId();
        var hasHostId = !string.IsNullOrWhiteSpace(hostMachineId);
        var dbOnlyFp = ComputeFingerprint("DB1", installationId);
        var hostAndDbFp = hasHostId
            ? ComputeFingerprint("HD1", installationId, hostMachineId)
            : null;

        var csrObj = new
        {
            installationId,
            hasHostMachineId = hasHostId,
            dbOnlyFingerprint = dbOnlyFp,
            hostAndDbFingerprint = hostAndDbFp,
            hostName = Environment.MachineName,
            generatedAt = GetUtcNow()
        };

        var jsonBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(csrObj, JsonOptions));
        var requestCode = $"{LicenseConsts.CsrPrefix}{NativeLicenseBridge.ToBase64Url(jsonBytes)}";

        return new LicenseCsrInfo
        {
            RequestCode = requestCode,
            InstallationId = installationId,
            HasHostMachineId = hasHostId,
            DbOnlyFingerprint = dbOnlyFp,
            HostAndDbFingerprint = hostAndDbFp,
            HostName = Environment.MachineName,
            GeneratedAt = csrObj.generatedAt
        };
    }

    private string TryReadHostMachineId()
    {
        var path = _options.Value.HostMachineIdPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }
        try
        {
            var content = File.ReadAllText(path, Encoding.UTF8).Trim();
            return string.IsNullOrWhiteSpace(content) ? null : content;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read host machine-id from {Path}", path);
            return null;
        }
    }

    private static string ComputeFingerprint(params string[] parts)
    {
        var joined = string.Join("|", parts.Select(p => p?.Trim() ?? string.Empty));
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(joined));
        return Convert.ToHexString(hash)[..32].ToLowerInvariant();
    }

    private async Task<string> GetOrCreateInstallationIdAsync(IServiceProvider sp, CancellationToken cancellationToken)
    {
        var existing = await GetSettingRawAsync(sp, ChatSettings.LicenseInstallationId);
        if (!string.IsNullOrWhiteSpace(existing))
        {
            return existing;
        }

        var generated = $"inst_{Guid.NewGuid():N}";
        await SetSettingRawAsync(sp, ChatSettings.LicenseInstallationId, generated);
        return generated;
    }

    private async Task<string> LoadEffectiveTokenAsync(IServiceProvider sp, string installationId)
    {
        // 1. Check mounted license file if newer or if DB has no token
        string fileToken = null;
        var filePath = _options.Value.LicenseFilePath;
        if (!string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath))
        {
            try
            {
                fileToken = NativeLicenseBridge.StripArmor(await File.ReadAllTextAsync(filePath, Encoding.UTF8));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed reading license file at {Path}", filePath);
            }
        }

        // 2. Check persisted DB token
        var part1 = await GetSettingRawAsync(sp, ChatSettings.LicenseTokenPart1);
        var part2 = await GetSettingRawAsync(sp, ChatSettings.LicenseTokenPart2);
        var dbToken = string.IsNullOrWhiteSpace(part1) ? null : (part1 + (part2 ?? string.Empty));

        // If mounted file contains a valid token with a strictly higher sequence than DB, auto-import it
        if (!string.IsNullOrWhiteSpace(fileToken) && !string.Equals(fileToken, dbToken, StringComparison.Ordinal))
        {
            if (TryExtractVerifiedSequence(fileToken, out var fileSeq, out var fileLicId))
            {
                var dbMaxSeq = await GetStoredMaxSequenceAsync(sp, installationId);
                if (string.IsNullOrWhiteSpace(dbToken) || fileSeq > dbMaxSeq)
                {
                    await SaveTokenAsync(sp, fileToken);
                    if (fileSeq > dbMaxSeq)
                    {
                        await SaveMaxSequenceAsync(sp, installationId, fileSeq);
                        await ValidateAndAdvanceHighWaterMarkAsync(
                            sp, installationId, fileLicId, GetUtcNow(),
                            TimeSpan.FromMinutes(Math.Max(1, _options.Value.ClockSkewToleranceMinutes)),
                            requireExistingIfActivated: false, advance: true);
                    }
                    return fileToken;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(dbToken))
        {
            return dbToken;
        }

        if (!string.IsNullOrWhiteSpace(fileToken))
        {
            return fileToken;
        }

        var envToken = Environment.GetEnvironmentVariable("ICZP_LICENSE_KEY");
        return string.IsNullOrWhiteSpace(envToken) ? null : NativeLicenseBridge.StripArmor(envToken);
    }

    private bool TryExtractVerifiedSequence(string token, out long sequence, out string licenseId)
    {
        sequence = 0;
        licenseId = null;
        if (!_nativeBridge.TryVerifyToken(token, out var json, out _))
        {
            return false;
        }
        try
        {
            var payload = JsonSerializer.Deserialize<LicensePayload>(json, JsonOptions);
            if (payload == null)
            {
                return false;
            }
            sequence = payload.Sequence;
            licenseId = payload.LicenseId;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task SaveTokenAsync(IServiceProvider sp, string cleanedToken)
    {
        var part1 = cleanedToken.Length <= SettingChunkMaxLen
            ? cleanedToken
            : cleanedToken[..SettingChunkMaxLen];
        var part2 = cleanedToken.Length <= SettingChunkMaxLen
            ? string.Empty
            : cleanedToken[SettingChunkMaxLen..];

        await SetSettingRawAsync(sp, ChatSettings.LicenseTokenPart1, part1);
        await SetSettingRawAsync(sp, ChatSettings.LicenseTokenPart2, part2);

        var mux = sp.GetService<IConnectionMultiplexer>();
        if (mux != null)
        {
            await mux.GetDatabase().StringSetAsync(RedisTokenCacheKey, cleanedToken, TimeSpan.FromHours(24));
        }
    }

    private async Task<long> GetStoredMaxSequenceAsync(IServiceProvider sp, string installationId)
    {
        var raw = await GetSettingRawAsync(sp, ChatSettings.LicenseMaxSequence);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return 0;
        }

        var parts = raw.Split('|');
        if (parts.Length != 2 || !long.TryParse(parts[0], out var seq))
        {
            // Stored sequence record was manually corrupted in DB
            return long.MaxValue;
        }

        var expectedMac = _nativeBridge.ComputeHighWaterMarkMac(seq, installationId, "SEQ");
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(parts[1]),
                Encoding.ASCII.GetBytes(expectedMac)))
        {
            return long.MaxValue;
        }

        return seq;
    }

    private async Task SaveMaxSequenceAsync(IServiceProvider sp, string installationId, long sequence)
    {
        var mac = _nativeBridge.ComputeHighWaterMarkMac(sequence, installationId, "SEQ");
        await SetSettingRawAsync(sp, ChatSettings.LicenseMaxSequence, $"{sequence}|{mac}");
    }

    private async Task<bool> ValidateAndAdvanceHighWaterMarkAsync(
        IServiceProvider sp,
        string installationId,
        string licenseId,
        DateTimeOffset nowUtc,
        TimeSpan tolerance,
        bool requireExistingIfActivated,
        bool advance)
    {
        var dbRaw = await GetSettingRawAsync(sp, ChatSettings.LicenseHighWaterMark);
        string redisRaw = null;
        var mux = sp.GetService<IConnectionMultiplexer>();
        if (mux != null)
        {
            var rv = await mux.GetDatabase().StringGetAsync(RedisHwmKey);
            if (rv.HasValue)
            {
                redisRaw = rv.ToString();
            }
        }

        long maxRecordedTicks = 0;

        if (!string.IsNullOrWhiteSpace(dbRaw))
        {
            if (!TryVerifyHwmRecord(dbRaw, installationId, out var dbTicks))
            {
                _logger.LogError("Database High-Water Mark MAC verification failed (tampering detected).");
                return false;
            }
            maxRecordedTicks = Math.Max(maxRecordedTicks, dbTicks);
        }
        else if (requireExistingIfActivated && string.IsNullOrWhiteSpace(redisRaw))
        {
            // License was previously activated (sequence > 0), yet both DB and Redis HWM records were wiped!
            _logger.LogError("High-Water Mark record missing for already-activated installation (record deletion detected).");
            return false;
        }

        if (!string.IsNullOrWhiteSpace(redisRaw))
        {
            if (!TryVerifyHwmRecord(redisRaw, installationId, out var redisTicks))
            {
                _logger.LogError("Redis High-Water Mark MAC verification failed.");
                return false;
            }
            maxRecordedTicks = Math.Max(maxRecordedTicks, redisTicks);
        }

        if (maxRecordedTicks > 0)
        {
            var recordedUtc = new DateTimeOffset(maxRecordedTicks, TimeSpan.Zero);
            if (nowUtc < recordedUtc - tolerance)
            {
                _logger.LogError(
                    "System clock rollback detected via High-Water Mark! CurrentUtc={Now:O}, HighWaterMarkUtc={Hwm:O}",
                    nowUtc, recordedUtc);
                return false;
            }
        }

        if (advance || maxRecordedTicks == 0)
        {
            var nextTicks = Math.Max(maxRecordedTicks, nowUtc.UtcTicks);
            var mac = _nativeBridge.ComputeHighWaterMarkMac(nextTicks, installationId, "HWM");
            var record = $"{nextTicks}|{mac}";
            await SetSettingRawAsync(sp, ChatSettings.LicenseHighWaterMark, record);
            if (mux != null)
            {
                await mux.GetDatabase().StringSetAsync(RedisHwmKey, record);
            }
        }

        return true;
    }

    private bool TryVerifyHwmRecord(string raw, string installationId, out long ticks)
    {
        ticks = 0;
        var parts = raw.Split('|');
        if (parts.Length != 2 || !long.TryParse(parts[0], out ticks) || parts[1].Length != 64)
        {
            return false;
        }

        var expectedMac = _nativeBridge.ComputeHighWaterMarkMac(ticks, installationId, "HWM");
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(parts[1].ToLowerInvariant()),
            Encoding.ASCII.GetBytes(expectedMac));
    }

    private async Task<DateTimeOffset?> GetMaxBusinessTimestampUtcAsync(IServiceProvider sp, CancellationToken cancellationToken)
    {
        try
        {
            var uowManager = sp.GetService<IUnitOfWorkManager>();
            if (uowManager == null)
            {
                return null;
            }

            using var uow = uowManager.Begin(requiresNew: true, isTransactional: false);
            DateTime? maxTime = null;

            var messageRepo = sp.GetService<IMessageRepository>();
            if (messageRepo != null)
            {
                // Top-1 lookup on clustered primary key Id DESC avoids full table scan on large Message table
                var msgQuery = await messageRepo.GetQueryableAsync();
                var latestMsgTime = await msgQuery
                    .AsNoTracking()
                    .OrderByDescending(x => x.Id)
                    .Select(x => (DateTime?)x.CreationTime)
                    .FirstOrDefaultAsync(cancellationToken);

                if (latestMsgTime.HasValue)
                {
                    maxTime = latestMsgTime.Value;
                }
            }

            var connRepo = sp.GetService<IRepository<Connection, string>>();
            if (connRepo != null)
            {
                // Uses [Index(nameof(CreationTime), AllDescending = true)] on Connection
                var connQuery = await connRepo.GetQueryableAsync();
                var latestConnTime = await connQuery
                    .AsNoTracking()
                    .OrderByDescending(x => x.CreationTime)
                    .Select(x => (DateTime?)x.CreationTime)
                    .FirstOrDefaultAsync(cancellationToken);

                if (latestConnTime.HasValue && (!maxTime.HasValue || latestConnTime.Value > maxTime.Value))
                {
                    maxTime = latestConnTime.Value;
                }
            }

            await uow.CompleteAsync(cancellationToken);

            if (!maxTime.HasValue)
            {
                return null;
            }

            var dt = maxTime.Value;
            return dt.Kind == DateTimeKind.Local
                ? new DateTimeOffset(dt).ToUniversalTime()
                : new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Skipped business timestamp anchor query.");
            return null;
        }
    }

    private async Task<string> GetSettingRawAsync(IServiceProvider sp, string name)
    {
        var store = sp.GetService<ISettingManagementStore>();
        if (store != null && !store.GetType().Name.StartsWith("Null", StringComparison.Ordinal))
        {
            try
            {
                var val = await store.GetOrNullAsync(name, "G", null);
                if (!string.IsNullOrEmpty(val))
                {
                    _inMemorySettingsFallback[name] = val;
                    return val;
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Fallback to in-memory setting store for {Name}", name);
            }
        }

        return _inMemorySettingsFallback.TryGetValue(name, out var memVal) ? memVal : null;
    }

    private async Task SetSettingRawAsync(IServiceProvider sp, string name, string value)
    {
        _inMemorySettingsFallback[name] = value;

        var store = sp.GetService<ISettingManagementStore>();
        if (store != null && !store.GetType().Name.StartsWith("Null", StringComparison.Ordinal))
        {
            try
            {
                await store.SetAsync(name, value, "G", null);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed persisting global setting {Name} to database store.", name);
            }
        }
    }

    private async Task BroadcastRefreshAsync(IServiceProvider sp, LicensePayload payload)
    {
        try
        {
            var mux = sp.GetService<IConnectionMultiplexer>();
            if (mux != null)
            {
                await mux.GetSubscriber().PublishAsync(
                    RedisChannel.Literal(LicenseConsts.RedisRefreshChannel),
                    payload.LicenseId);
            }

            var eventBus = sp.GetService<IDistributedEventBus>();
            if (eventBus != null)
            {
                await eventBus.PublishAsync(new LicenseChangedEto
                {
                    LicenseId = payload.LicenseId,
                    Sequence = payload.Sequence,
                    ActivatedAt = GetUtcNow()
                }, onUnitOfWorkComplete: false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed broadcasting license refresh event.");
        }
    }

    private void EnsureRedisSubscription()
    {
        if (Interlocked.CompareExchange(ref _redisSubscribed, 1, 0) != 0)
        {
            return;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var mux = scope.ServiceProvider.GetService<IConnectionMultiplexer>();
            if (mux == null)
            {
                return;
            }

            mux.GetSubscriber().Subscribe(
                RedisChannel.Literal(LicenseConsts.RedisRefreshChannel),
                (_, _) =>
                {
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await RefreshAsync(advanceHighWaterMark: false);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Background Redis license refresh failed.");
                        }
                    });
                });
        }
        catch (Exception ex)
        {
            Interlocked.Exchange(ref _redisSubscribed, 0);
            _logger.LogDebug(ex, "Deferred Redis license channel subscription.");
        }
    }

    private DateTimeOffset GetUtcNow()
    {
        var now = _clock.Now;
        return now.Kind == DateTimeKind.Local
            ? new DateTimeOffset(now).ToUniversalTime()
            : new DateTimeOffset(DateTime.SpecifyKind(now, DateTimeKind.Utc));
    }
}
