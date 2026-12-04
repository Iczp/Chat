using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace IczpNet.Chat.Calls;

public class LiveKitHttpClient(
    IHttpClientFactory httpClientFactory,
    IOptions<LiveKitOptions> options) : ILiveKitClient, ITransientDependency
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private LiveKitOptions Options => options.Value;

    public async Task<LiveKitRoomInfo> CreateRoomAsync(string roomName, int emptyTimeoutSeconds, int maxParticipants, CancellationToken cancellationToken = default)
    {
        var payload = new { name = roomName, emptyTimeout = emptyTimeoutSeconds, maxParticipants };
        using var resp = await PostTwirpAsync("CreateRoom", payload, new { roomAdmin = true, roomCreate = true, room = roomName }, cancellationToken);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync(cancellationToken);
        return JsonSerializer.Deserialize<LiveKitRoomInfo>(json, JsonOptions);
    }

    public async Task DeleteRoomAsync(string roomName, CancellationToken cancellationToken = default)
    {
        var payload = new { room = roomName };
        using var resp = await PostTwirpAsync("DeleteRoom", payload, new { roomCreate = true }, cancellationToken);
        if (resp.StatusCode == HttpStatusCode.NotFound) return;
        resp.EnsureSuccessStatusCode();
    }

    public async Task RemoveParticipantAsync(string roomName, string identity, CancellationToken cancellationToken = default)
    {
        var payload = new { room = roomName, identity };
        using var resp = await PostTwirpAsync("RemoveParticipant", payload, new { roomAdmin = true, room = roomName }, cancellationToken);
        if (resp.StatusCode == HttpStatusCode.NotFound) return;
        resp.EnsureSuccessStatusCode();
    }

    public async Task<List<LiveKitRoomInfo>> ListRoomsAsync(IEnumerable<string> names, CancellationToken cancellationToken = default)
    {
        var payload = new { names };
        using var resp = await PostTwirpAsync("ListRooms", payload, new { roomList = true }, cancellationToken);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("rooms", out var roomsEl))
            return JsonSerializer.Deserialize<List<LiveKitRoomInfo>>(roomsEl.GetRawText(), JsonOptions) ?? [];
        return [];
    }

    public async Task<List<LiveKitParticipantInfo>> ListParticipantsAsync(string roomName, CancellationToken cancellationToken = default)
    {
        var payload = new { room = roomName };
        using var resp = await PostTwirpAsync("ListParticipants", payload, new { roomAdmin = true, room = roomName }, cancellationToken);
        if (resp.StatusCode == HttpStatusCode.NotFound) return [];
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("participants", out var pEl))
            return JsonSerializer.Deserialize<List<LiveKitParticipantInfo>>(pEl.GetRawText(), JsonOptions) ?? [];
        return [];
    }

    public async Task<LiveKitEgressInfo> StartEgressAsync(string roomName, CallRecordingMode mode, string objectKey, CancellationToken cancellationToken = default)
    {
        var template = mode == CallRecordingMode.AudioOnly ? new { audioOnly = true, layout = "" }
            : new { audioOnly = false, layout = "grid" };
        var payload = new
        {
            roomName,
            template,
            outputs = new[] { new { file = new { filepath = objectKey, fileType = mode == CallRecordingMode.AudioOnly ? 3 : 1, disableManifest = true } } }
        };
        using var response = await PostTwirpAsync("StartEgress", payload, new { roomRecord = true }, cancellationToken, "Egress");
        var code = await ReadRejectionCodeAsync(response, cancellationToken);
        if (code != null)
            throw new LiveKitEgressStartRejectedException(code);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return LiveKitEgressInfo.Read(document.RootElement);
    }

    public async Task<LiveKitEgressInfo> StopEgressAsync(string egressId, CancellationToken cancellationToken = default)
    {
        using var response = await PostTwirpAsync("StopEgress", new { egressId }, new { roomRecord = true }, cancellationToken, "Egress");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return LiveKitEgressInfo.Read(document.RootElement);
    }

    public async Task<List<LiveKitEgressInfo>> ListEgressAsync(string roomName, string egressId, CancellationToken cancellationToken = default)
    {
        using var response = await PostTwirpAsync("ListEgress", new { roomName = roomName ?? "", egressId = egressId ?? "" },
            new { roomRecord = true }, cancellationToken, "Egress");
        if (response.StatusCode == HttpStatusCode.NotFound)
            return [];
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.TryGetProperty("items", out var items)
            ? items.EnumerateArray().Select(LiveKitEgressInfo.Read).ToList() : [];
    }

    public async Task SetParticipantCanPublishAsync(string roomName, string identity, bool canPublish, CancellationToken cancellationToken = default)
    {
        var permission = new { canPublish, canSubscribe = true, canPublishData = true };
        using var response = await PostTwirpAsync("UpdateParticipant", new { room = roomName, identity, permission },
            new { roomAdmin = true, room = roomName }, cancellationToken);
        if (response.StatusCode != HttpStatusCode.NotFound)
            response.EnsureSuccessStatusCode();
    }

    private static async Task<string> ReadRejectionCodeAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if ((int)response.StatusCode is < 400 or >= 500)
            return null;
        try
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            if (document.RootElement.TryGetProperty("code", out var code))
            {
                var value = code.GetString();
                return value is "invalid_argument" or "not_found" or "unauthenticated" or "permission_denied" or "resource_exhausted"
                    ? value : null;
            }
        }
        catch (JsonException)
        {
            // A proxy's response cannot confirm whether the upstream accepted the request.
        }
        return null;
    }

    public string GenerateParticipantToken(string roomName, string identity, string metadataJson, int ttlSeconds = CallConsts.DefaultTokenTtlSeconds, bool canPublish = true)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var claims = new Dictionary<string, object>
        {
            ["iss"] = Options.ApiKey,
            ["sub"] = identity,
            ["nbf"] = now - 5,
            ["exp"] = now + ttlSeconds,
            ["metadata"] = metadataJson,
            ["video"] = new
            {
                roomJoin = true,
                room = roomName,
                canPublish,
                canSubscribe = true,
                canPublishData = true,
            }
        };
        return SignJwt(claims);
    }

    public bool ValidateWebhookSignature(string authorizationHeader, string rawBody)
    {
        if (string.IsNullOrWhiteSpace(authorizationHeader) || string.IsNullOrWhiteSpace(Options.ApiSecret))
            return false;
        var token = authorizationHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? authorizationHeader[7..].Trim()
            : authorizationHeader.Trim();
        var parts = token.Split('.');
        if (parts.Length != 3) return false;

        var signingInput = $"{parts[0]}.{parts[1]}";
        var expectedSig = Base64UrlEncode(ComputeHmacSha256(signingInput, Options.ApiSecret));
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expectedSig), Encoding.UTF8.GetBytes(parts[2])))
            return false;

        var payloadJson = Encoding.UTF8.GetString(Base64UrlDecode(parts[1]));
        using var doc = JsonDocument.Parse(payloadJson);
        var root = doc.RootElement;
        if (!string.IsNullOrWhiteSpace(Options.ApiKey) &&
            (!root.TryGetProperty("iss", out var issEl) || !string.Equals(issEl.GetString(), Options.ApiKey, StringComparison.Ordinal)))
            return false;

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (root.TryGetProperty("exp", out var expEl) && expEl.TryGetInt64(out var exp) && exp < now - 5)
            return false;
        if (root.TryGetProperty("nbf", out var nbfEl) && nbfEl.TryGetInt64(out var nbf) && nbf > now + 5)
            return false;

        if (root.TryGetProperty("sha256", out var shaEl))
        {
            var bodyHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawBody ?? string.Empty)));
            return string.Equals(shaEl.GetString(), bodyHash, StringComparison.Ordinal);
        }
        return false;
    }

    private async Task<HttpResponseMessage> PostTwirpAsync(string method, object body, object videoGrant, CancellationToken cancellationToken, string service = "RoomService")
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var adminJwt = SignJwt(new Dictionary<string, object>
        {
            ["iss"] = Options.ApiKey,
            ["nbf"] = now - 5,
            ["exp"] = now + 60,
            ["video"] = videoGrant
        });
        var baseUrl = Options.InternalUrl.TrimEnd('/');
        using var client = httpClientFactory.CreateClient(nameof(LiveKitHttpClient));
        using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/twirp/livekit.{service}/{method}")
        {
            Content = new StringContent(JsonSerializer.Serialize(body, JsonOptions), Encoding.UTF8, "application/json")
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminJwt);
        return await client.SendAsync(req, cancellationToken);
    }

    private string SignJwt(Dictionary<string, object> payload)
    {
        var headerJson = JsonSerializer.Serialize(new { alg = "HS256", typ = "JWT" }, JsonOptions);
        var payloadJson = JsonSerializer.Serialize(payload, JsonOptions);
        var headerB64 = Base64UrlEncode(Encoding.UTF8.GetBytes(headerJson));
        var payloadB64 = Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));
        var sig = Base64UrlEncode(ComputeHmacSha256($"{headerB64}.{payloadB64}", Options.ApiSecret));
        return $"{headerB64}.{payloadB64}.{sig}";
    }

    private static byte[] ComputeHmacSha256(string data, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
    }

    private static string Base64UrlEncode(byte[] input)
        => Convert.ToBase64String(input).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string input)
    {
        var s = input.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4)
        {
            case 2: s += "=="; break;
            case 3: s += "="; break;
        }
        return Convert.FromBase64String(s);
    }
}
