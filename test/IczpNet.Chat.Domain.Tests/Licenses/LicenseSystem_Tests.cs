using IczpNet.Chat.ChatObjects;
using IczpNet.Chat.Connections;
using IczpNet.Chat.Enums;
using IczpNet.Chat.MessageSections.Messages;
using IczpNet.Chat.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Claims;
using Volo.Abp.Timing;
using Volo.Abp.Users;
using Xunit;

namespace IczpNet.Chat.Licenses;

public class LicenseSystem_Tests
{
    private static readonly JsonSerializerOptions CamelJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static string GetRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "IczpNet.Chat.sln")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new DirectoryNotFoundException("Could not locate IczpNet.Chat.sln root.");
    }

    private const string PreSignedCiFixtureToken =
        "ICZP1.eyJsaWNlbnNlSWQiOiJMSUMtQ0ktRklYVFVSRSIsInNlcXVlbmNlIjoxLCJjdXN0b21lciI6IkNJIEZpeHR1cmUgQ29ycCIsImVkaXRpb24iOiJUcmlhbCIsImlzc3VlZEF0IjoiMjAyNi0wMS0wMVQwMDowMDowMCswMDowMCIsImV4cGlyZXNBdCI6IjIwOTktMDEtMDFUMDA6MDA6MDArMDA6MDAiLCJncmFjZURheXMiOjMsImJpbmRpbmciOnsibW9kZSI6Ik5vbmUifSwicXVvdGFzIjp7Im1heFVzZXJzIjo1MCwibWF4U2hvcFdhaXRlcnMiOjEwLCJtYXhPbmxpbmVVc2VycyI6MjAsIm1heERldmljZXNQZXJVc2VyIjozLCJtYXhPbmxpbmVDb25uZWN0aW9ucyI6NjAsIm1heFJvYm90cyI6NSwiYWxsb3dBbm9ueW1vdXNDdXN0b21lciI6ZmFsc2V9LCJmZWF0dXJlcyI6WyJDaGF0LkNvcmUiLCJDaGF0LkFpIiwiQ2hhdC5TaG9wIiwiQ2hhdC5DYWxsIiwiQ2hhdC5XYWxsZXQiXX0.06M0v_GiKPEEJxgbzcEqXlZanikHQVflkdOs2UiIlSknTrZL5xrGGhp-FNPx-RyvELZmgd3BJsrUzSmtMuu4Dg";

    private static string ResolveTestPrivateKeyPath()
    {
        var keysDir = Path.Combine(GetRepoRoot(), "tools", "IczpNet.LicenseGenerator", "keys");
        var prodKey = Path.Combine(keysDir, "prod.private.json");
        return File.Exists(prodKey) ? prodKey : Path.Combine(keysDir, "dev-vendor.private.json");
    }

    private static string GetCompiledNativeDllPath()
    {
        return Path.Combine(GetRepoRoot(), "src", "IczpNet.Chat.LicenseNative", "bin", "native", "win-x64", "iczp_license.dll");
    }

    private static string IssueTestToken(LicensePayload payload)
    {
        var keyPath = ResolveTestPrivateKeyPath();
        using var keyDoc = JsonDocument.Parse(File.ReadAllText(keyPath, Encoding.UTF8));
        var root = keyDoc.RootElement;
        var qx = Convert.FromBase64String(root.GetProperty("qx").GetString()!);
        var qy = Convert.FromBase64String(root.GetProperty("qy").GetString()!);
        var d = Convert.FromBase64String(root.GetProperty("d").GetString()!);

        var payloadBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, CamelJson));
        var payloadB64 = NativeLicenseBridge.ToBase64Url(payloadBytes);
        var signingInput = $"ICZP1.{payloadB64}";

        using var ecdsa = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = qx, Y = qy },
            D = d
        });

        var sig = ecdsa.SignData(
            Encoding.ASCII.GetBytes(signingInput),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);

        return $"-----BEGIN ICZP LICENSE-----\n{signingInput}.{NativeLicenseBridge.ToBase64Url(sig)}\n-----END ICZP LICENSE-----";
    }

    [Fact]
    public void NativeAOT_Verifier_Loads_Real_Binary_Verifies_Valid_Token_And_Rejects_Tampering()
    {
        var nativeDll = GetCompiledNativeDllPath();
        var hasNativeDll = File.Exists(nativeDll);
        var keyPath = ResolveTestPrivateKeyPath();
        var hasDevPrivateKey = File.Exists(keyPath);

        var opts = Microsoft.Extensions.Options.Options.Create(new LicenseOptions
        {
            RequireNativeVerifier = hasNativeDll,
            NativeLibraryPath = hasNativeDll ? nativeDll : null
        });

        var bridge = new NativeLicenseBridge(opts);
        if (hasNativeDll)
        {
            Assert.True(bridge.IsNativeLoaded);
        }
        Assert.True(bridge.VerifyAssemblies(AppContext.BaseDirectory, out var integrityErr), integrityErr);

        var now = DateTimeOffset.UtcNow;
        var token = hasDevPrivateKey
            ? IssueTestToken(new LicensePayload
            {
                LicenseId = "LIC-NATIVE-001",
                Sequence = 1,
                Customer = "NativeAOT Test Corp",
                Edition = "Trial",
                IssuedAt = now.AddMinutes(-5),
                ExpiresAt = now.AddDays(30),
                GraceDays = 3,
                Quotas = new LicenseQuotas { MaxUsers = 50, MaxOnlineUsers = 20, MaxDevicesPerUser = 3 },
                Features = [LicenseConsts.Features.Core, LicenseConsts.Features.Ai]
            })
            : PreSignedCiFixtureToken;

        Assert.True(bridge.TryVerifyToken(token, out var verifiedJson, out var err), err);
        Assert.Contains(hasDevPrivateKey ? "NativeAOT Test Corp" : "CI Fixture Corp", verifiedJson);

        // Tamper with payload Base64Url (attempt to change MaxUsers without private key)
        var stripped = NativeLicenseBridge.StripArmor(token);
        var parts = stripped.Split('.');
        var tamperedJson = verifiedJson.Replace("\"maxUsers\":50", "\"maxUsers\":9999");
        var tamperedToken = $"ICZP1.{NativeLicenseBridge.ToBase64Url(Encoding.UTF8.GetBytes(tamperedJson))}.{parts[2]}";

        Assert.False(bridge.TryVerifyToken(tamperedToken, out _, out _));

        // Verify deterministic native High-Water Mark HMAC
        var mac1 = bridge.ComputeHighWaterMarkMac(now.UtcTicks, "inst_123", "HWM");
        var mac2 = bridge.ComputeHighWaterMarkMac(now.UtcTicks, "inst_123", "HWM");
        var macDiff = bridge.ComputeHighWaterMarkMac(now.UtcTicks + 1, "inst_123", "HWM");
        Assert.Equal(64, mac1.Length);
        Assert.Equal(mac1, mac2);
        Assert.NotEqual(mac1, macDiff);
    }

    [Fact]
    public async Task Csr_HostAndDb_Binding_Sequence_AntiReplay_Expiration_GraceReadOnly_And_ClockRollback()
    {
        var keyPath = ResolveTestPrivateKeyPath();
        if (!File.Exists(keyPath))
        {
            return;
        }

        var nativeDll = GetCompiledNativeDllPath();
        var hasNativeDll = File.Exists(nativeDll);
        var tempDir = Path.Combine(Path.GetTempPath(), $"iczp_lic_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var machineIdFile = Path.Combine(tempDir, "machine-id");
        await File.WriteAllTextAsync(machineIdFile, "linux-host-machine-uuid-001");

        try
        {
            var baseTime = new DateTime(2026, 12, 11, 10, 0, 0, DateTimeKind.Utc);
            var clock = new ControllableClock(baseTime);
            var licenseOptions = new LicenseOptions
            {
                EnforcementEnabled = true,
                RequireNativeVerifier = hasNativeDll,
                NativeLibraryPath = hasNativeDll ? nativeDll : null,
                HostMachineIdPath = machineIdFile,
                LicenseFilePath = Path.Combine(tempDir, "nonexistent.lic"),
                ExpiringWarningDays = 7,
                ClockSkewToleranceMinutes = 10
            };

            var services = new ServiceCollection();
            var sp = services.BuildServiceProvider();
            var optsWrapper = Microsoft.Extensions.Options.Options.Create(licenseOptions);
            var bridge = new NativeLicenseBridge(optsWrapper);
            var stateProvider = new LicenseStateProvider(
                sp.GetRequiredService<IServiceScopeFactory>(),
                bridge,
                optsWrapper,
                clock,
                NullLogger<LicenseStateProvider>.Instance);

            // 1. Initial state is Unlicensed and exposes CSR RequestCode with HostAndDb fingerprint
            var initial = await stateProvider.RefreshAsync();
            Assert.Equal(LicenseStatus.Unlicensed, initial.Status);
            Assert.False(initial.IsOperational);
            var csr = await stateProvider.GetRequestCodeAsync();
            Assert.True(csr.HasHostMachineId);
            Assert.StartsWith(LicenseConsts.CsrPrefix, csr.RequestCode);

            // 2. Activate Sequence=2 Trial license bound to HostAndDb (Expires in 5 days -> ExpiringSoon, GraceDays=3)
            var licSeq2 = IssueTestToken(new LicensePayload
            {
                LicenseId = "LIC-TRIAL-SEQ2",
                Sequence = 2,
                Customer = "Docker Customer A",
                Edition = "Trial",
                IssuedAt = new DateTimeOffset(baseTime),
                ExpiresAt = new DateTimeOffset(baseTime).AddDays(5),
                GraceDays = 3,
                Binding = new LicenseBinding
                {
                    Mode = nameof(LicenseBindingMode.HostAndDb),
                    Fingerprint = csr.HostAndDbFingerprint
                },
                Quotas = new LicenseQuotas { MaxUsers = 20, MaxOnlineUsers = 10, MaxDevicesPerUser = 3 },
                Features = [LicenseConsts.Features.Core]
            });

            var activeSnap = await stateProvider.ActivateAsync(licSeq2);
            Assert.Equal(LicenseStatus.ExpiringSoon, activeSnap.Status);
            Assert.Equal(5, activeSnap.DaysLeft);
            Assert.True(activeSnap.IsOperational);
            Assert.True(activeSnap.IsWritable);

            // 3. Anti-replay: attempting to downgrade to Sequence=1 must fail
            var licSeq1 = IssueTestToken(new LicensePayload
            {
                LicenseId = "LIC-OLD-SEQ1",
                Sequence = 1,
                Customer = "Docker Customer A",
                IssuedAt = new DateTimeOffset(baseTime),
                ExpiresAt = new DateTimeOffset(baseTime).AddDays(60),
                Binding = new LicenseBinding { Mode = nameof(LicenseBindingMode.HostAndDb), Fingerprint = csr.HostAndDbFingerprint }
            });
            var seqEx = await Assert.ThrowsAsync<BusinessException>(() => stateProvider.ActivateAsync(licSeq1));
            Assert.Equal(ChatErrorCodes.Licenses.SequenceRollback, seqEx.Code);

            // 4. Advance clock +6 days (1 day past expiry, inside 3-day GraceReadOnly window)
            clock.Now = baseTime.AddDays(6);
            var graceSnap = await stateProvider.RefreshAsync(advanceHighWaterMark: true);
            Assert.Equal(LicenseStatus.GraceReadOnly, graceSnap.Status);
            Assert.True(graceSnap.IsOperational);
            Assert.False(graceSnap.IsWritable);
            Assert.True(graceSnap.IsReadOnlyGrace);
            Assert.Equal(2, graceSnap.GraceDaysLeft);

            // 5. Advance clock to +9 days (past 3-day grace window -> completely Expired)
            clock.Now = baseTime.AddDays(9);
            var expiredSnap = await stateProvider.RefreshAsync(advanceHighWaterMark: true);
            Assert.Equal(LicenseStatus.Expired, expiredSnap.Status);
            Assert.False(expiredSnap.IsOperational);
            Assert.False(expiredSnap.IsWritable);

            // 6. Simulate system clock rollback (-3 days backwards from HWM at +9 days) -> ClockTampered!
            clock.Now = baseTime.AddDays(6);
            var rollbackSnap = await stateProvider.RefreshAsync(advanceHighWaterMark: false);
            Assert.Equal(LicenseStatus.ClockTampered, rollbackSnap.Status);
            Assert.Equal(ChatErrorCodes.Licenses.ClockTampered, rollbackSnap.ErrorCode);
            Assert.False(rollbackSnap.IsOperational);

            // 7. Restore accurate clock (+9 days), renew with Sequence=3 license, then simulate VM clone (host machine-id changes)
            clock.Now = baseTime.AddDays(9);
            var licSeq3 = IssueTestToken(new LicensePayload
            {
                LicenseId = "LIC-RENEW-SEQ3",
                Sequence = 3,
                Customer = "Docker Customer A",
                Edition = "Standard",
                IssuedAt = new DateTimeOffset(clock.Now),
                ExpiresAt = new DateTimeOffset(clock.Now).AddDays(365),
                GraceDays = 0,
                Binding = new LicenseBinding { Mode = nameof(LicenseBindingMode.HostAndDb), Fingerprint = csr.HostAndDbFingerprint }
            });
            var renewed = await stateProvider.ActivateAsync(licSeq3);
            Assert.Equal(LicenseStatus.Valid, renewed.Status);

            await File.WriteAllTextAsync(machineIdFile, "cloned-another-server-uuid-999");
            var clonedSnap = await stateProvider.RefreshAsync();
            Assert.Equal(LicenseStatus.BindingMismatch, clonedSnap.Status);
            Assert.Equal(ChatErrorCodes.Licenses.BindingMismatch, clonedSnap.ErrorCode);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task QuotaManager_Enforces_MaxUsers_ShopWaiters_Robots_Anonymous_Cooldown_And_MultiDevice_Online_Limits()
    {
        var now = DateTimeOffset.UtcNow;
        var stateProvider = Substitute.For<ILicenseStateProvider>();
        var activeSnap = new LicenseEvaluationSnapshot
        {
            EnforcementEnabled = true,
            Status = LicenseStatus.Valid,
            EvaluatedAt = now,
            Payload = new LicensePayload
            {
                LicenseId = "LIC-QUOTA-001",
                Sequence = 1,
                IssuedAt = now.AddDays(-1),
                ExpiresAt = now.AddDays(30),
                GraceDays = 3,
                Quotas = new LicenseQuotas
                {
                    MaxUsers = 2,
                    MaxShopWaiters = 1,
                    MaxRobots = 1,
                    AllowAnonymousCustomer = false,
                    MaxOnlineUsers = 2,
                    MaxDevicesPerUser = 3,
                    MaxOnlineConnections = 10
                },
                Features = [LicenseConsts.Features.Core, LicenseConsts.Features.Shop]
            }
        };
        stateProvider.GetSnapshot().Returns(activeSnap);

        // Set up in-memory ChatObject list backing IChatObjectRepository.GetQueryableAsync()
        var objects = new List<ChatObject>();
        var repo = Substitute.For<IChatObjectRepository>();
        repo.GetQueryableAsync().Returns(_ => Task.FromResult(new AsyncTestEnumerable<ChatObject>(objects).AsQueryable()));

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.UserName.Returns("employee1");
        currentUser.Roles.Returns(["user"]);

        var quotaMgr = new LicenseQuotaManager(
            stateProvider,
            repo,
            currentUser,
            Microsoft.Extensions.Options.Options.Create(new LicenseOptions { SeatCooldownHours = 24, OnlineLeaseSeconds = 120 }),
            Microsoft.Extensions.Options.Options.Create(new AbpDistributedCacheOptions { KeyPrefix = "TestChat:" }))
        {
            LazyServiceProvider = Substitute.For<IAbpLazyServiceProvider>()
        };

        // 1. Anonymous guest is blocked when AllowAnonymousCustomer == false
        var anonEx = await Assert.ThrowsAsync<BusinessException>(() =>
            quotaMgr.EnsureChatObjectQuotaAsync(ChatObjectTypeEnums.Anonymous, null, isStatic: false));
        Assert.Equal(ChatErrorCodes.Licenses.AnonymousNotAllowed, anonEx.Code);

        // 2. Built-in static objects and Room groups do NOT consume user seats
        await quotaMgr.EnsureChatObjectQuotaAsync(ChatObjectTypeEnums.Robot, null, isStatic: true);
        await quotaMgr.EnsureChatObjectQuotaAsync(ChatObjectTypeEnums.Room, null, isStatic: false);

        // 3. Add 2 Personal users (reaches MaxUsers = 2)
        var u1 = Guid.NewGuid();
        var u2 = Guid.NewGuid();
        await quotaMgr.EnsureChatObjectQuotaAsync(ChatObjectTypeEnums.Personal, u1, isStatic: false);
        objects.Add(CreateTestChatObject(101, "Emp1", ChatObjectTypeEnums.Personal, u1));

        await quotaMgr.EnsureChatObjectQuotaAsync(ChatObjectTypeEnums.Personal, u2, isStatic: false);
        objects.Add(CreateTestChatObject(102, "Emp2", ChatObjectTypeEnums.Personal, u2));

        // 3rd Personal user must be rejected with MaxUsersExceeded
        var u3 = Guid.NewGuid();
        var userQuotaEx = await Assert.ThrowsAsync<BusinessException>(() =>
            quotaMgr.EnsureChatObjectQuotaAsync(ChatObjectTypeEnums.Personal, u3, isStatic: false));
        Assert.Equal(ChatErrorCodes.Licenses.MaxUsersExceeded, userQuotaEx.Code);

        // 4. Disable Emp2 -> 24h cooldown blocks immediate rotation to Emp3, while re-enabling Emp2 itself is allowed!
        objects[1].SetIsEnabled(false);
        await quotaMgr.RecordSeatDisabledAsync(102, ChatObjectTypeEnums.Personal, isStatic: false);

        var cooldownEx = await Assert.ThrowsAsync<BusinessException>(() =>
            quotaMgr.EnsureChatObjectQuotaAsync(ChatObjectTypeEnums.Personal, u3, isStatic: false));
        Assert.Equal(ChatErrorCodes.Licenses.MaxUsersExceeded, cooldownEx.Code);

        // Re-enabling Emp2 (id=102) succeeds!
        await quotaMgr.EnsureChatObjectQuotaAsync(ChatObjectTypeEnums.Personal, u2, isStatic: false, updatingEntityId: 102);
        objects[1].SetIsEnabled(true);

        // 5. ShopWaiter quota (MaxShopWaiters = 1)
        await quotaMgr.EnsureChatObjectQuotaAsync(ChatObjectTypeEnums.ShopWaiter, u1, isStatic: false);
        objects.Add(CreateTestChatObject(201, "Waiter1", ChatObjectTypeEnums.ShopWaiter, u1));
        var shopEx = await Assert.ThrowsAsync<BusinessException>(() =>
            quotaMgr.EnsureChatObjectQuotaAsync(ChatObjectTypeEnums.ShopWaiter, u2, isStatic: false));
        Assert.Equal(ChatErrorCodes.Licenses.MaxShopWaitersExceeded, shopEx.Code);

        // 6. Online Users (MaxOnlineUsers = 2) + Multi-Device (MaxDevicesPerUser = 3) + Admin Escape
        Assert.True((await quotaMgr.TryAcquireOnlineSlotAsync(u1, "conn-u1-pc", isAdmin: false)).Allowed);
        Assert.True((await quotaMgr.TryAcquireOnlineSlotAsync(u1, "conn-u1-mobile", isAdmin: false)).Allowed);
        var thirdDev = await quotaMgr.TryAcquireOnlineSlotAsync(u1, "conn-u1-web", isAdmin: false);
        Assert.True(thirdDev.Allowed);
        Assert.Equal(1, thirdDev.CurrentOnlineUsers); // 3 devices of u1 count as 1 online user!

        // 4th device of u1 is rejected (MaxDevicesPerUser = 3)
        var fourthDev = await quotaMgr.TryAcquireOnlineSlotAsync(u1, "conn-u1-tablet", isAdmin: false);
        Assert.False(fourthDev.Allowed);
        Assert.Equal(LicenseRejectReason.MaxDevicesPerUserExceeded, fourthDev.Reason);
        Assert.Equal(ChatErrorCodes.Licenses.MaxDevicesPerUserExceeded, fourthDev.ErrorCode);

        // u2 connects -> reaches MaxOnlineUsers = 2
        var u2Admit = await quotaMgr.TryAcquireOnlineSlotAsync(u2, "conn-u2-pc", isAdmin: false);
        Assert.True(u2Admit.Allowed);
        Assert.Equal(2, u2Admit.CurrentOnlineUsers);

        // Another user (even if within DB or pre-existing) is rejected when 2/2 online slots are full
        var uExtra = Guid.NewGuid();
        var fullReject = await quotaMgr.TryAcquireOnlineSlotAsync(uExtra, "conn-u3-pc", isAdmin: false);
        Assert.False(fullReject.Allowed);
        Assert.Equal(LicenseRejectReason.MaxOnlineUsersExceeded, fullReject.Reason);
        Assert.Equal(ChatErrorCodes.Licenses.MaxOnlineUsersExceeded, fullReject.ErrorCode);

        // Admin escape channel STILL succeeds even at 2/2 full capacity!
        var adminUser = Guid.NewGuid();
        var adminAdmit = await quotaMgr.TryAcquireOnlineSlotAsync(adminUser, "conn-admin", isAdmin: true);
        Assert.True(adminAdmit.Allowed);

        // Disconnect u2 -> immediately frees slot for u1/others!
        await quotaMgr.ReleaseOnlineSlotAsync(u2, "conn-u2-pc");
        await quotaMgr.ReleaseOnlineSlotAsync(u1, "conn-u1-pc");
        await quotaMgr.ReleaseOnlineSlotAsync(u1, "conn-u1-mobile");
        await quotaMgr.ReleaseOnlineSlotAsync(u1, "conn-u1-web");

        // 7. GraceReadOnly blocks writes while keeping operational read access
        activeSnap.Status = LicenseStatus.GraceReadOnly;
        activeSnap.ErrorCode = ChatErrorCodes.Licenses.GraceReadOnly;
        await quotaMgr.EnsureOperationalAsync();
        var graceWriteEx = await Assert.ThrowsAsync<BusinessException>(() => quotaMgr.EnsureWritableAsync());
        Assert.Equal(ChatErrorCodes.Licenses.GraceReadOnly, graceWriteEx.Code);

        // 8. Admin principal detection
        var adminPrincipal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(AbpClaimTypes.UserName, "corp_ops"),
            new Claim(AbpClaimTypes.Role, "admin")
        ], "Bearer"));
        Assert.True(quotaMgr.IsAdminBypass(adminPrincipal));
    }

    [Fact]
    public async Task Seal_Manifest_Generator_Embeds_Exact_Business_Dll_Sha256_Hashes()
    {
        var tempPublishDir = Path.Combine(Path.GetTempPath(), $"iczp_seal_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempPublishDir);
        try
        {
            var fakeDomainDll = Path.Combine(tempPublishDir, "IczpNet.Chat.Domain.dll");
            var fakeHttpApiDll = Path.Combine(tempPublishDir, "IczpNet.Chat.HttpApi.dll");
            await File.WriteAllBytesAsync(fakeDomainDll, Encoding.UTF8.GetBytes("domain-il-bytes-v1"));
            await File.WriteAllBytesAsync(fakeHttpApiDll, Encoding.UTF8.GetBytes("httpapi-il-bytes-v1"));

            var expectedDomainHash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(fakeDomainDll)));
            var expectedHttpApiHash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(fakeHttpApiDll)));

            var outManifest = Path.Combine(tempPublishDir, "IntegrityHashes.g.cs");
            var repoRoot = GetRepoRoot();
            var generatorDll = Path.Combine(repoRoot, "tools", "IczpNet.LicenseGenerator", "bin", "Release", "net10.0", "IczpNet.LicenseGenerator.dll");
            var generatorCsproj = Path.Combine(repoRoot, "tools", "IczpNet.LicenseGenerator", "IczpNet.LicenseGenerator.csproj");
            var dotnetArgs = File.Exists(generatorDll)
                ? $"\"{generatorDll}\" seal --publish-dir \"{tempPublishDir}\" --out-file \"{outManifest}\""
                : $"run --project \"{generatorCsproj}\" -- seal --publish-dir \"{tempPublishDir}\" --out-file \"{outManifest}\"";

            var psi = new System.Diagnostics.ProcessStartInfo("dotnet", dotnetArgs)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            using var proc = System.Diagnostics.Process.Start(psi)!;
            await proc.WaitForExitAsync();
            Assert.Equal(0, proc.ExitCode);

            var generatedCode = await File.ReadAllTextAsync(outManifest, Encoding.UTF8);
            Assert.Contains("internal const bool IsSealed = true;", generatedCode);
            Assert.Contains($"(\"IczpNet.Chat.Domain.dll\", \"{expectedDomainHash}\")", generatedCode);
            Assert.Contains($"(\"IczpNet.Chat.HttpApi.dll\", \"{expectedHttpApiHash}\")", generatedCode);
        }
        finally
        {
            if (Directory.Exists(tempPublishDir))
            {
                Directory.Delete(tempPublishDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task QuotaManager_Delegates_Online_Operations_And_Stats_To_IOnlineManager_When_Redis_Connected()
    {
        var now = DateTimeOffset.UtcNow;
        var stateProvider = Substitute.For<ILicenseStateProvider>();
        stateProvider.GetSnapshot().Returns(new LicenseEvaluationSnapshot
        {
            EnforcementEnabled = true,
            Status = LicenseStatus.Valid,
            EvaluatedAt = now,
            Payload = new LicensePayload
            {
                LicenseId = "LIC-DELEGATE-001",
                Sequence = 1,
                IssuedAt = now.AddDays(-1),
                ExpiresAt = now.AddDays(30),
                Quotas = new LicenseQuotas { MaxUsers = 50, MaxOnlineUsers = 20, MaxDevicesPerUser = 3, MaxOnlineConnections = 60 },
                Features = [LicenseConsts.Features.Core]
            }
        });

        var repo = Substitute.For<IChatObjectRepository>();
        repo.GetQueryableAsync().Returns(_ => Task.FromResult(new AsyncTestEnumerable<ChatObject>([]).AsQueryable()));

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.UserName.Returns("user1");

        var mux = Substitute.For<StackExchange.Redis.IConnectionMultiplexer>();
        mux.IsConnected.Returns(true);
        var redisDb = Substitute.For<StackExchange.Redis.IDatabase>();
        mux.GetDatabase(Arg.Any<int>(), Arg.Any<object>()).Returns(redisDb);

        var onlineMgr = Substitute.For<IczpNet.Chat.ConnectionPools.IOnlineManager>();
        var userId = Guid.NewGuid();
        onlineMgr.TryAcquireOnlineSlotAsync(userId, "conn-1", 20, 3, 60, 120, false, Arg.Any<CancellationToken>())
            .Returns(new IczpNet.Chat.ConnectionPools.OnlineSlotAdmissionResult { Allowed = true, CurrentOnlineUsers = 7, CodeTag = "OK" });
        onlineMgr.GetOnlineCountsAsync(Arg.Any<CancellationToken>()).Returns((7L, 11L));

        var lazy = Substitute.For<IAbpLazyServiceProvider>();
        lazy.LazyGetService<StackExchange.Redis.IConnectionMultiplexer>().Returns(mux);
        lazy.LazyGetService<IczpNet.Chat.ConnectionPools.IOnlineManager>().Returns(onlineMgr);

        var quotaMgr = new LicenseQuotaManager(
            stateProvider,
            repo,
            currentUser,
            Microsoft.Extensions.Options.Options.Create(new LicenseOptions { OnlineLeaseSeconds = 120 }),
            Microsoft.Extensions.Options.Options.Create(new AbpDistributedCacheOptions { KeyPrefix = "TestChat:" }))
        {
            LazyServiceProvider = lazy
        };

        var admit = await quotaMgr.TryAcquireOnlineSlotAsync(userId, "conn-1", isAdmin: false);
        Assert.True(admit.Allowed);
        Assert.Equal(7, admit.CurrentOnlineUsers);

        await quotaMgr.RenewOnlineSlotAsync(userId, "conn-1");
        await onlineMgr.Received(1).RenewOnlineSlotAsync(userId, "conn-1", 120, Arg.Any<CancellationToken>());

        await quotaMgr.ReleaseOnlineSlotAsync(userId, "conn-1");
        await onlineMgr.Received(1).ReleaseOnlineSlotAsync(userId, "conn-1", Arg.Any<CancellationToken>());

        var usage = await quotaMgr.GetUsageSnapshotAsync();
        Assert.Equal(7, usage.CurrentOnlineUsers);
        Assert.Equal(11, usage.CurrentOnlineConnections);
    }

    private static ChatObject CreateTestChatObject(long id, string name, ChatObjectTypeEnums type, Guid? userId)
    {
        var entity = (ChatObject)Activator.CreateInstance(typeof(ChatObject), nonPublic: true)!;
        typeof(ChatObject).GetProperty(nameof(ChatObject.Id))!.SetValue(entity, id);
        entity.SetName(name);
        typeof(ChatObject).GetProperty(nameof(ChatObject.ObjectType))!.SetValue(entity, (ChatObjectTypeEnums?)type);
        typeof(ChatObject).GetProperty(nameof(ChatObject.AppUserId))!.SetValue(entity, userId);
        entity.SetIsEnabled(true);
        return entity;
    }

    private sealed class ControllableClock : IClock
    {
        public ControllableClock(DateTime initialUtc) => Now = initialUtc;
        public DateTime Now { get; set; }
        public DateTimeKind Kind => DateTimeKind.Utc;
        public bool SupportsMultipleTimezone => true;
        public DateTime Normalize(DateTime dateTime) => DateTime.SpecifyKind(dateTime, DateTimeKind.Utc);
        public DateTime ConvertToUserTime(DateTime utcDateTime) => utcDateTime;
        public DateTimeOffset ConvertToUserTime(DateTimeOffset dateTimeOffset) => dateTimeOffset;
        public DateTime ConvertToUtc(DateTime userDateTime) => DateTime.SpecifyKind(userDateTime, DateTimeKind.Utc);
    }

    private sealed class AsyncTestEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
    {
        public AsyncTestEnumerable(IEnumerable<T> enumerable) : base(enumerable) { }
        public AsyncTestEnumerable(System.Linq.Expressions.Expression expression) : base(expression) { }
        IQueryProvider IQueryable.Provider => new AsyncTestQueryProvider<T>(this);
        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
            new AsyncTestEnumerator<T>(this.AsEnumerable().GetEnumerator());
    }

    private sealed class AsyncTestQueryProvider<TEntity>(IQueryProvider inner) : Microsoft.EntityFrameworkCore.Query.IAsyncQueryProvider
    {
        public IQueryable CreateQuery(System.Linq.Expressions.Expression expression) => new AsyncTestEnumerable<TEntity>(expression);
        public IQueryable<TElement> CreateQuery<TElement>(System.Linq.Expressions.Expression expression) => new AsyncTestEnumerable<TElement>(expression);
        public object Execute(System.Linq.Expressions.Expression expression) => inner.Execute(expression);
        public TResult Execute<TResult>(System.Linq.Expressions.Expression expression) => inner.Execute<TResult>(expression);
        public TResult ExecuteAsync<TResult>(System.Linq.Expressions.Expression expression, CancellationToken cancellationToken = default)
        {
            var resultType = typeof(TResult).GetGenericArguments()[0];
            var execMethod = typeof(IQueryProvider).GetMethods()
                .Single(m => m.Name == nameof(IQueryProvider.Execute) && m.IsGenericMethod)
                .MakeGenericMethod(resultType);
            var result = execMethod.Invoke(inner, [expression]);
            return (TResult)typeof(Task).GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(resultType)
                .Invoke(null, [result])!;
        }
    }

    private sealed class AsyncTestEnumerator<T>(IEnumerator<T> inner) : IAsyncEnumerator<T>
    {
        public T Current => inner.Current;
        public ValueTask<bool> MoveNextAsync() => new(inner.MoveNext());
        public ValueTask DisposeAsync()
        {
            inner.Dispose();
            return default;
        }
    }
}
