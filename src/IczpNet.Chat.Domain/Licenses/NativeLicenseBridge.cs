using IczpNet.Chat.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Volo.Abp.DependencyInjection;

namespace IczpNet.Chat.Licenses;

public interface INativeLicenseBridge
{
    bool IsNativeLoaded { get; }

    bool IsSealedBuild { get; }

    bool IsNativeRequired { get; }

    bool VerifyAssemblies(string baseDirectory, out string errorDetail);

    bool TryVerifyToken(string rawToken, out string verifiedPayloadJson, out string errorDetail);

    string ComputeHighWaterMarkMac(long utcTicks, string installationId, string licenseId);

    void Reload();
}

public class NativeLicenseBridge : INativeLicenseBridge, ISingletonDependency
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int FnIsSealedBuild();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int FnVerifyAssemblies(byte[] baseDirUtf8, int baseDirLen, [Out] byte[] errBuf, int errBufCap);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int FnVerifyToken(byte[] tokenUtf8, int tokenLen, [Out] byte[] payloadOutBuf, int payloadOutCap, out int payloadOutLen);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int FnComputeHwmMac(long utcTicks, byte[] installIdUtf8, int installIdLen, byte[] licenseIdUtf8, int licenseIdLen, [Out] byte[] macOutBuf, int macOutCap);

    private readonly IOptions<LicenseOptions> _options;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly ILogger<NativeLicenseBridge> _logger;
    private readonly object _syncRoot = new();

    private IntPtr _libHandle;
    private FnIsSealedBuild _fnIsSealedBuild;
    private FnVerifyAssemblies _fnVerifyAssemblies;
    private FnVerifyToken _fnVerifyToken;
    private FnComputeHwmMac _fnComputeHwmMac;
    private bool _initialized;

    // Matching fallback public key & pepper used ONLY in unsealed non-container local dev/test when RequireNativeVerifier is false.
    private static ReadOnlySpan<byte> FallbackMask =>
    [
        0xCD, 0xC5, 0x0E, 0x21, 0xDC, 0x13, 0x99, 0xC4,
        0xA0, 0x83, 0xC9, 0xC7, 0x01, 0xE7, 0x55, 0x03,
        0xED, 0x8D, 0x76, 0xEA, 0x0E, 0x1B, 0x1F, 0x01,
        0x9C, 0x31, 0xA1, 0x45, 0xD2, 0xC8, 0x12, 0x90
    ];

    private static ReadOnlySpan<byte> FallbackQxMasked =>
    [
        0x60, 0x03, 0x91, 0xA7, 0xB3, 0x83, 0x33, 0x28,
        0x9E, 0x6B, 0xF1, 0x94, 0xC2, 0xD3, 0xC7, 0xD2,
        0xC7, 0x01, 0xD5, 0xEE, 0xE8, 0xA7, 0x72, 0x76,
        0xC7, 0x33, 0xF5, 0x29, 0x92, 0x06, 0xD9, 0xD4
    ];

    private static ReadOnlySpan<byte> FallbackQyMasked =>
    [
        0xF7, 0xDA, 0x8E, 0x2B, 0xA2, 0x1B, 0x04, 0xFF,
        0x69, 0xCB, 0x90, 0x23, 0x8F, 0x9E, 0x38, 0xDB,
        0x51, 0x0F, 0x67, 0x81, 0xA0, 0xD2, 0x97, 0xE3,
        0xCD, 0x11, 0x08, 0x41, 0xDC, 0x1B, 0x42, 0x57
    ];

    private static ReadOnlySpan<byte> FallbackPepperMasked =>
    [
        0xC3, 0x78, 0x84, 0x90, 0x99, 0x7F, 0x8D, 0x09,
        0x4E, 0x24, 0xDE, 0xDF, 0x70, 0x11, 0xD9, 0x6B,
        0x22, 0x9F, 0x24, 0x9E, 0x54, 0x18, 0x05, 0xC3,
        0x11, 0x4D, 0x36, 0xEB, 0x3E, 0xB4, 0xF3, 0x41
    ];

    public NativeLicenseBridge(
        IOptions<LicenseOptions> options,
        IHostEnvironment hostEnvironment = null,
        ILogger<NativeLicenseBridge> logger = null)
    {
        _options = options;
        _hostEnvironment = hostEnvironment;
        _logger = logger;
    }

    public bool IsNativeLoaded
    {
        get
        {
            EnsureInitialized();
            return _libHandle != IntPtr.Zero;
        }
    }

    public bool IsSealedBuild
    {
        get
        {
            EnsureInitialized();
            if (_libHandle == IntPtr.Zero || _fnIsSealedBuild == null)
            {
                return false;
            }
            return _fnIsSealedBuild() == 1;
        }
    }

    public bool IsNativeRequired
    {
        get
        {
            if (IsSealedBuild)
            {
                return true;
            }
            if (_options.Value.RequireNativeVerifier.HasValue)
            {
                return _options.Value.RequireNativeVerifier.Value;
            }
            var inContainer = string.Equals(
                Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"),
                "true",
                StringComparison.OrdinalIgnoreCase);
            if (inContainer)
            {
                return true;
            }
            return _hostEnvironment != null && _hostEnvironment.IsProduction();
        }
    }

    public void Reload()
    {
        lock (_syncRoot)
        {
            _initialized = false;
            _libHandle = IntPtr.Zero;
            _fnIsSealedBuild = null;
            _fnVerifyAssemblies = null;
            _fnVerifyToken = null;
            _fnComputeHwmMac = null;
            EnsureInitialized();
        }
    }

    public bool VerifyAssemblies(string baseDirectory, out string errorDetail)
    {
        EnsureInitialized();
        errorDetail = null;

        if (_libHandle == IntPtr.Zero)
        {
            if (IsNativeRequired)
            {
                errorDetail = "NativeAOT license verifier library (iczp_license) is missing in production/container.";
                return false;
            }
            return true;
        }

        var targetDir = string.IsNullOrWhiteSpace(baseDirectory)
            ? (_options.Value.ProtectedAssembliesDirectory ?? AppContext.BaseDirectory)
            : baseDirectory;

        var dirBytes = Encoding.UTF8.GetBytes(targetDir);
        var errBytes = new byte[512];

        var rc = _fnVerifyAssemblies(dirBytes, dirBytes.Length, errBytes, errBytes.Length);
        if (rc == 0)
        {
            return true;
        }

        var nulIdx = Array.IndexOf(errBytes, (byte)0);
        var len = nulIdx >= 0 ? nulIdx : errBytes.Length;
        errorDetail = len > 0
            ? Encoding.UTF8.GetString(errBytes, 0, len)
            : $"Assembly integrity verification failed (code {rc}).";
        return false;
    }

    public bool TryVerifyToken(string rawToken, out string verifiedPayloadJson, out string errorDetail)
    {
        EnsureInitialized();
        verifiedPayloadJson = null;
        errorDetail = null;

        if (string.IsNullOrWhiteSpace(rawToken))
        {
            errorDetail = "License token is empty.";
            return false;
        }

        if (_libHandle != IntPtr.Zero)
        {
            var tokenBytes = Encoding.UTF8.GetBytes(rawToken);
            var outBuf = new byte[32 * 1024];

            var rc = _fnVerifyToken(tokenBytes, tokenBytes.Length, outBuf, outBuf.Length, out var outLen);
            if (rc == -4 && outLen > outBuf.Length && outLen <= 256 * 1024)
            {
                outBuf = new byte[outLen];
                rc = _fnVerifyToken(tokenBytes, tokenBytes.Length, outBuf, outBuf.Length, out outLen);
            }

            if (rc != 0)
            {
                errorDetail = $"Native license signature verification failed (code {rc}).";
                return false;
            }

            verifiedPayloadJson = Encoding.UTF8.GetString(outBuf, 0, outLen);
            return true;
        }

        if (IsNativeRequired)
        {
            errorDetail = "NativeAOT license verifier library is required but not loaded.";
            return false;
        }

        return TryVerifyTokenManagedFallback(rawToken, out verifiedPayloadJson, out errorDetail);
    }

    public string ComputeHighWaterMarkMac(long utcTicks, string installationId, string licenseId)
    {
        EnsureInitialized();
        installationId ??= string.Empty;
        licenseId ??= string.Empty;

        if (_libHandle != IntPtr.Zero)
        {
            var instBytes = Encoding.UTF8.GetBytes(installationId);
            var licBytes = Encoding.UTF8.GetBytes(licenseId);
            var safeInst = instBytes.Length > 0 ? instBytes : [0];
            var safeLic = licBytes.Length > 0 ? licBytes : [0];
            var macBuf = new byte[64];

            var rc = _fnComputeHwmMac(utcTicks, safeInst, instBytes.Length, safeLic, licBytes.Length, macBuf, macBuf.Length);
            if (rc == 64)
            {
                return Encoding.ASCII.GetString(macBuf, 0, 64);
            }
        }

        if (IsNativeRequired)
        {
            throw new InvalidOperationException("NativeAOT license verifier library is required for High-Water Mark MAC computation.");
        }

        var pepper = Unmask(FallbackPepperMasked, FallbackMask);
        try
        {
            using var hmac = new HMACSHA256(pepper);
            Span<byte> tickBytes = stackalloc byte[8];
            BinaryPrimitives.WriteInt64LittleEndian(tickBytes, utcTicks);
            var instBytes = Encoding.UTF8.GetBytes(installationId);
            var licBytes = Encoding.UTF8.GetBytes(licenseId);
            var data = new byte[8 + 1 + instBytes.Length + 1 + licBytes.Length];
            tickBytes.CopyTo(data.AsSpan(0, 8));
            data[8] = (byte)'|';
            instBytes.CopyTo(data.AsSpan(9));
            data[9 + instBytes.Length] = (byte)'|';
            licBytes.CopyTo(data.AsSpan(10 + instBytes.Length));
            return Convert.ToHexString(hmac.ComputeHash(data)).ToLowerInvariant();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pepper);
        }
    }

    private void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        lock (_syncRoot)
        {
            if (_initialized)
            {
                return;
            }

            foreach (var candidate in GetCandidatePaths())
            {
                if (NativeLibrary.TryLoad(candidate, out var handle))
                {
                    if (TryBindExports(handle))
                    {
                        _libHandle = handle;
                        _logger?.LogInformation("Loaded NativeAOT license verifier from {Candidate} (Sealed={IsSealed})",
                            candidate, _fnIsSealedBuild() == 1);
                        break;
                    }
                    NativeLibrary.Free(handle);
                }
            }

            _initialized = true;
        }
    }

    private IEnumerable<string> GetCandidatePaths()
    {
        var explicitPath = _options.Value.NativeLibraryPath;
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            yield return explicitPath;
            yield break;
        }

        var baseDir = AppContext.BaseDirectory;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            yield return Path.Combine(baseDir, "iczp_license.dll");
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            yield return Path.Combine(baseDir, "libiczp_license.dylib");
            yield return Path.Combine(baseDir, "iczp_license.dylib");
        }
        else
        {
            yield return Path.Combine(baseDir, "libiczp_license.so");
            yield return Path.Combine(baseDir, "iczp_license.so");
        }
        yield return "iczp_license";
    }

    private bool TryBindExports(IntPtr handle)
    {
        if (!NativeLibrary.TryGetExport(handle, "iczp_is_sealed_build", out var pSealed) ||
            !NativeLibrary.TryGetExport(handle, "iczp_verify_assemblies", out var pAssemblies) ||
            !NativeLibrary.TryGetExport(handle, "iczp_verify_token", out var pToken) ||
            !NativeLibrary.TryGetExport(handle, "iczp_compute_hwm_mac", out var pHwm))
        {
            return false;
        }

        _fnIsSealedBuild = Marshal.GetDelegateForFunctionPointer<FnIsSealedBuild>(pSealed);
        _fnVerifyAssemblies = Marshal.GetDelegateForFunctionPointer<FnVerifyAssemblies>(pAssemblies);
        _fnVerifyToken = Marshal.GetDelegateForFunctionPointer<FnVerifyToken>(pToken);
        _fnComputeHwmMac = Marshal.GetDelegateForFunctionPointer<FnComputeHwmMac>(pHwm);
        return true;
    }

    private static bool TryVerifyTokenManagedFallback(string rawToken, out string payloadJson, out string errorDetail)
    {
        payloadJson = null;
        errorDetail = null;

        var cleaned = StripArmor(rawToken);
        if (!cleaned.StartsWith(LicenseConsts.TokenPrefix, StringComparison.Ordinal))
        {
            errorDetail = "Invalid token prefix.";
            return false;
        }

        var firstDot = LicenseConsts.TokenPrefix.Length - 1;
        var secondDot = cleaned.IndexOf('.', firstDot + 1);
        if (secondDot <= firstDot + 1 || secondDot >= cleaned.Length - 1 || cleaned.IndexOf('.', secondDot + 1) >= 0)
        {
            errorDetail = "Malformed token segments.";
            return false;
        }

        var payloadB64 = cleaned.Substring(firstDot + 1, secondDot - firstDot - 1);
        var sigB64 = cleaned.Substring(secondDot + 1);
        if (!TryFromBase64Url(payloadB64, out var payloadBytes) ||
            !TryFromBase64Url(sigB64, out var sigBytes) ||
            sigBytes.Length != 64)
        {
            errorDetail = "Malformed Base64Url encoding.";
            return false;
        }

        var signedBytes = Encoding.ASCII.GetBytes(cleaned.Substring(0, secondDot));
        var qx = Unmask(FallbackQxMasked, FallbackMask);
        var qy = Unmask(FallbackQyMasked, FallbackMask);
        try
        {
            using var ecdsa = ECDsa.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint { X = qx, Y = qy }
            });
            if (!ecdsa.VerifyData(signedBytes, sigBytes, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            {
                errorDetail = "Signature verification failed.";
                return false;
            }

            payloadJson = Encoding.UTF8.GetString(payloadBytes);
            return true;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(qx);
            CryptographicOperations.ZeroMemory(qy);
        }
    }

    public static string StripArmor(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }
        const string begin = "-----BEGIN ICZP LICENSE-----";
        const string end = "-----END ICZP LICENSE-----";
        var idx = text.IndexOf(begin, StringComparison.Ordinal);
        if (idx >= 0) text = text.Substring(idx + begin.Length);
        var endIdx = text.IndexOf(end, StringComparison.Ordinal);
        if (endIdx >= 0) text = text.Substring(0, endIdx);
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (!char.IsWhiteSpace(ch))
            {
                sb.Append(ch);
            }
        }
        return sb.ToString();
    }

    public static string ToBase64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static bool TryFromBase64Url(string input, out byte[] bytes)
    {
        bytes = [];
        if (string.IsNullOrEmpty(input))
        {
            return false;
        }
        var padded = input.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2:
                padded += "==";
                break;
            case 3:
                padded += "=";
                break;
            case 0:
                break;
            default:
                return false;
        }
        try
        {
            bytes = Convert.FromBase64String(padded);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static byte[] Unmask(ReadOnlySpan<byte> masked, ReadOnlySpan<byte> mask)
    {
        var output = new byte[masked.Length];
        for (var i = 0; i < masked.Length; i++)
        {
            output[i] = (byte)(masked[i] ^ mask[i % mask.Length]);
        }
        return output;
    }
}
