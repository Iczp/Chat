using System;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace IczpNet.Chat.LicenseNative;

public static unsafe class NativeExports
{
    public const int Ok = 0;
    public const int ErrInvalidArgs = -1;
    public const int ErrMalformedToken = -2;
    public const int ErrInvalidSignature = -3;
    public const int ErrBufferTooSmall = -4;
    public const int ErrSealedManifestEmpty = -10;
    public const int ErrAssemblyMissing = -11;
    public const int ErrAssemblyTampered = -12;
    public const int ErrInternal = -99;

    private const string TokenPrefix = "ICZP1.";

    [UnmanagedCallersOnly(EntryPoint = "iczp_is_sealed_build")]
    public static int IsSealedBuild()
    {
        return IntegrityHashes.IsSealed ? 1 : 0;
    }

    /// <summary>
    /// Verifies SHA-256 hashes of business assemblies on disk against baked-in manifest.
    /// </summary>
    [UnmanagedCallersOnly(EntryPoint = "iczp_verify_assemblies")]
    public static int VerifyAssemblies(byte* baseDirUtf8, int baseDirLen, byte* errBuf, int errBufCap)
    {
        try
        {
            if (baseDirUtf8 == null || baseDirLen <= 0)
            {
                WriteUtf8("Invalid base directory.", errBuf, errBufCap);
                return ErrInvalidArgs;
            }

            if (IntegrityHashes.IsSealed && IntegrityHashes.Expected.Length == 0)
            {
                WriteUtf8("Sealed build requires non-empty integrity manifest.", errBuf, errBufCap);
                return ErrSealedManifestEmpty;
            }

            if (IntegrityHashes.Expected.Length == 0)
            {
                return Ok;
            }

            var baseDir = Encoding.UTF8.GetString(baseDirUtf8, baseDirLen);
            foreach (var (fileName, expectedHex) in IntegrityHashes.Expected)
            {
                var fullPath = Path.Combine(baseDir, fileName);
                if (!File.Exists(fullPath))
                {
                    WriteUtf8($"Protected assembly missing: {fileName}", errBuf, errBufCap);
                    return ErrAssemblyMissing;
                }

                byte[] actualHash;
                using (var stream = File.OpenRead(fullPath))
                {
                    actualHash = SHA256.HashData(stream);
                }

                var expectedBytes = Convert.FromHexString(expectedHex);
                if (!CryptographicOperations.FixedTimeEquals(actualHash, expectedBytes))
                {
                    WriteUtf8($"Protected assembly tampered: {fileName}", errBuf, errBufCap);
                    return ErrAssemblyTampered;
                }
            }

            return Ok;
        }
        catch (Exception ex)
        {
            WriteUtf8(ex.Message, errBuf, errBufCap);
            return ErrInternal;
        }
    }

    /// <summary>
    /// Verifies an ICZP1.&lt;payloadB64Url&gt;.&lt;sigB64Url&gt; license token using compiled-in ECDSA P-256 public key.
    /// Writes verified raw UTF-8 JSON payload into payloadOutBuf on success.
    /// </summary>
    [UnmanagedCallersOnly(EntryPoint = "iczp_verify_token")]
    public static int VerifyToken(
        byte* tokenUtf8,
        int tokenLen,
        byte* payloadOutBuf,
        int payloadOutCap,
        int* payloadOutLen)
    {
        try
        {
            if (tokenUtf8 == null || tokenLen <= 0 || payloadOutBuf == null || payloadOutCap <= 0 || payloadOutLen == null)
            {
                return ErrInvalidArgs;
            }

            *payloadOutLen = 0;
            var raw = Encoding.UTF8.GetString(tokenUtf8, tokenLen).Trim();
            raw = StripArmor(raw);

            if (!raw.StartsWith(TokenPrefix, StringComparison.Ordinal))
            {
                return ErrMalformedToken;
            }

            var firstDot = TokenPrefix.Length - 1;
            var secondDot = raw.IndexOf('.', firstDot + 1);
            if (secondDot <= firstDot + 1 || secondDot >= raw.Length - 1)
            {
                return ErrMalformedToken;
            }

            if (raw.IndexOf('.', secondDot + 1) >= 0)
            {
                return ErrMalformedToken;
            }

            var payloadB64 = raw.Substring(firstDot + 1, secondDot - firstDot - 1);
            var sigB64 = raw.Substring(secondDot + 1);

            if (!TryFromBase64Url(payloadB64, out var payloadBytes) ||
                !TryFromBase64Url(sigB64, out var sigBytes) ||
                sigBytes.Length != 64)
            {
                return ErrMalformedToken;
            }

            // Signed message is ASCII("ICZP1.<payloadB64Url>")
            var signedText = raw.Substring(0, secondDot);
            var signedBytes = Encoding.ASCII.GetBytes(signedText);

            if (!VerifyEcdsaP256(signedBytes, sigBytes))
            {
                return ErrInvalidSignature;
            }

            if (payloadBytes.Length > payloadOutCap)
            {
                *payloadOutLen = payloadBytes.Length;
                return ErrBufferTooSmall;
            }

            payloadBytes.CopyTo(new Span<byte>(payloadOutBuf, payloadOutCap));
            *payloadOutLen = payloadBytes.Length;
            return Ok;
        }
        catch
        {
            return ErrInternal;
        }
    }

    /// <summary>
    /// Computes 64-char hex HMAC-SHA256 for clock rollback High-Water Mark verification using compiled-in pepper.
    /// </summary>
    [UnmanagedCallersOnly(EntryPoint = "iczp_compute_hwm_mac")]
    public static int ComputeHighWaterMarkMac(
        long utcTicks,
        byte* installIdUtf8,
        int installIdLen,
        byte* licenseIdUtf8,
        int licenseIdLen,
        byte* macOutBuf,
        int macOutCap)
    {
        byte[]? pepper = null;
        try
        {
            if (installIdUtf8 == null || installIdLen < 0 || licenseIdUtf8 == null || licenseIdLen < 0 || macOutBuf == null || macOutCap < 64)
            {
                return ErrInvalidArgs;
            }

            pepper = Unmask(VendorPublicKey.PepperMasked, VendorPublicKey.Mask);
            using var hmac = new HMACSHA256(pepper);

            Span<byte> tickBytes = stackalloc byte[8];
            BinaryPrimitives.WriteInt64LittleEndian(tickBytes, utcTicks);

            var dataLen = 8 + 1 + installIdLen + 1 + licenseIdLen;
            var data = new byte[dataLen];
            tickBytes.CopyTo(data.AsSpan(0, 8));
            data[8] = (byte)'|';
            if (installIdLen > 0)
            {
                new ReadOnlySpan<byte>(installIdUtf8, installIdLen).CopyTo(data.AsSpan(9, installIdLen));
            }
            data[9 + installIdLen] = (byte)'|';
            if (licenseIdLen > 0)
            {
                new ReadOnlySpan<byte>(licenseIdUtf8, licenseIdLen).CopyTo(data.AsSpan(10 + installIdLen, licenseIdLen));
            }

            var hash = hmac.ComputeHash(data);
            var hex = Convert.ToHexStringLower(hash);
            var hexBytes = Encoding.ASCII.GetBytes(hex);
            hexBytes.CopyTo(new Span<byte>(macOutBuf, macOutCap));
            return 64;
        }
        catch
        {
            return ErrInternal;
        }
        finally
        {
            if (pepper != null)
            {
                CryptographicOperations.ZeroMemory(pepper);
            }
        }
    }

    private static bool VerifyEcdsaP256(byte[] data, byte[] signature)
    {
        var qx = Unmask(VendorPublicKey.QxMasked, VendorPublicKey.Mask);
        var qy = Unmask(VendorPublicKey.QyMasked, VendorPublicKey.Mask);
        try
        {
            var ecParams = new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint { X = qx, Y = qy }
            };
            using var ecdsa = ECDsa.Create(ecParams);
            return ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(qx);
            CryptographicOperations.ZeroMemory(qy);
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

    private static string StripArmor(string text)
    {
        const string beginHeader = "-----BEGIN ICZP LICENSE-----";
        const string endFooter = "-----END ICZP LICENSE-----";
        var idx = text.IndexOf(beginHeader, StringComparison.Ordinal);
        if (idx >= 0)
        {
            text = text.Substring(idx + beginHeader.Length);
        }
        var endIdx = text.IndexOf(endFooter, StringComparison.Ordinal);
        if (endIdx >= 0)
        {
            text = text.Substring(0, endIdx);
        }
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

    private static bool TryFromBase64Url(string input, out byte[] bytes)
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

    private static void WriteUtf8(string message, byte* buf, int cap)
    {
        if (buf == null || cap <= 0 || string.IsNullOrEmpty(message))
        {
            return;
        }
        var bytes = Encoding.UTF8.GetBytes(message);
        var len = Math.Min(bytes.Length, cap - 1);
        bytes.AsSpan(0, len).CopyTo(new Span<byte>(buf, cap));
        buf[len] = 0;
    }
}
