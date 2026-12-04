using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using IczpNet.Chat.Calls;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.Users;

namespace IczpNet.Chat.Controllers;

[Authorize]
[Route("api/chat/call/recording-share")]
public class CallRecordingShareContentController(CallRecordingManager recordings, ICallRecordingStorage storage,
    ICurrentUser currentUser) : AbpControllerBase
{
    private static readonly HttpClient StorageClient = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    [HttpGet("{shareId:guid}/content")]
    public async Task GetAsync(Guid shareId, [FromQuery] Guid sessionUnitId, CancellationToken cancellationToken)
    {
        var row = await recordings.AuthorizeSharedContentAsync(shareId, sessionUnitId, currentUser.Id, cancellationToken);
        var signed = await storage.SignAsync(row.Bucket, row.ObjectKey, 30, cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, signed);
        if (Request.Headers.TryGetValue("Range", out var range))
        {
            if (!RangeHeaderValue.TryParse(range.ToString(), out var parsed) || parsed.Ranges.Count != 1)
            {
                Response.StatusCode = 416;
                return;
            }
            request.Headers.Range = parsed;
        }
        using var result = await StorageClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (result.StatusCode != System.Net.HttpStatusCode.OK && result.StatusCode != System.Net.HttpStatusCode.PartialContent)
        {
            Response.StatusCode = (int)result.StatusCode;
            return;
        }
        Response.StatusCode = (int)result.StatusCode;
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.AcceptRanges = "bytes";
        if (result.Content.Headers.ContentRange != null) Response.Headers.ContentRange = result.Content.Headers.ContentRange.ToString();
        if (result.Content.Headers.ContentLength.HasValue) Response.ContentLength = result.Content.Headers.ContentLength.Value;
        Response.ContentType = row.ContentType ?? "application/octet-stream";
        await result.Content.CopyToAsync(Response.Body, cancellationToken);
    }
}
