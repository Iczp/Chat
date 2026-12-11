using IczpNet.Chat.Licenses;
using IczpNet.Chat.Localization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Localization;
using System;
using System.Net;
using System.Threading.Tasks;

namespace IczpNet.Chat.Middlewares;

public class LicenseEnforcementMiddleware(
    RequestDelegate next,
    ILicenseStateProvider stateProvider)
{
    private static readonly string[] AlwaysAllowedPathPrefixes =
    [
        "/api/chat/license",
        "/api/chat/admin/license",
        "/api/abp/",
        "/connect/",
        "/api/account",
        "/account/",
        "/api/openiddict",
        "/api/internal/chat-auth",
        "/health",
        "/swagger",
        "/favicon.ico",
        "/signalr-hubs",
        "/chat-hub"
    ];

    public async Task InvokeAsync(
        HttpContext context,
        ILicenseQuotaManager quotaManager,
        IStringLocalizer<ChatResource> localizer)
    {
        var snap = stateProvider.GetSnapshot();

        if (snap.EnforcementEnabled)
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers[LicenseConsts.HttpHeaderStatus] = snap.Status.ToString();
                if (snap.Status is LicenseStatus.ExpiringSoon or LicenseStatus.Valid)
                {
                    context.Response.Headers[LicenseConsts.HttpHeaderDaysLeft] = snap.DaysLeft.ToString();
                }
                if (snap.IsReadOnlyGrace)
                {
                    context.Response.Headers[LicenseConsts.HttpHeaderReadOnly] = "true";
                    context.Response.Headers[LicenseConsts.HttpHeaderDaysLeft] = snap.GraceDaysLeft.ToString();
                }
                return Task.CompletedTask;
            });
        }

        if (!snap.EnforcementEnabled || snap.IsOperational || HttpMethods.IsOptions(context.Request.Method))
        {
            await next(context);
            return;
        }

        var path = context.Request.Path.Value ?? string.Empty;
        if (IsWhitelistedPath(path))
        {
            await next(context);
            return;
        }

        // Allow super-admin escape channel to inspect system / online endpoints while expired
        if (quotaManager.IsAdminBypass(context.User) &&
            (HttpMethods.IsGet(context.Request.Method) || path.StartsWith("/api/chat/admin/", StringComparison.OrdinalIgnoreCase)))
        {
            await next(context);
            return;
        }

        var errorCode = snap.ErrorCode ?? ChatErrorCodes.Licenses.Expired;
        var localizedMsg = localizer[errorCode];
        var message = localizedMsg.ResourceNotFound
            ? "系统试用或商业授权已到期或无效，请联系管理员重新导入授权码。"
            : localizedMsg.Value;

        context.Response.StatusCode = snap.Status is LicenseStatus.Expired or LicenseStatus.Unlicensed
            ? (int)HttpStatusCode.PaymentRequired
            : (int)HttpStatusCode.Forbidden;
        context.Response.ContentType = "application/json; charset=utf-8";

        await context.Response.WriteAsJsonAsync(new
        {
            error = new
            {
                code = errorCode,
                message,
                details = snap.Status.ToString(),
                data = new
                {
                    status = snap.Status.ToString(),
                    expiresAt = snap.Payload?.ExpiresAt
                }
            }
        }, context.RequestAborted);
    }

    private static bool IsWhitelistedPath(string path)
    {
        if (string.IsNullOrEmpty(path) || path == "/")
        {
            return true;
        }

        foreach (var prefix in AlwaysAllowedPathPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}

public static class LicenseEnforcementMiddlewareExtensions
{
    public static IApplicationBuilder UseChatLicenseEnforcement(this IApplicationBuilder app)
    {
        return app.UseMiddleware<LicenseEnforcementMiddleware>();
    }
}
