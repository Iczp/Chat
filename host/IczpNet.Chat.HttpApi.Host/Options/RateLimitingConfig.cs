using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Http;

namespace IczpNet.Chat.HttpApi.Host.Options;

/// <summary>
/// 统一限流配置（绑定 appsettings.json 的 RateLimiting 节点）。
/// </summary>
public class RateLimitingConfig
{
    public const string SectionName = "RateLimiting";

    /// <summary>
    /// 触发限流时返回的 HTTP 状态码，默认 429。
    /// </summary>
    public int RejectionStatusCode { get; set; } = StatusCodes.Status429TooManyRequests;

    /// <summary>
    /// 全局按用户或 IP 限流配置。
    /// </summary>
    public GlobalRateLimitConfig Global { get; set; } = new();

    /// <summary>
    /// 具名策略字典，支持 FixedWindow / SlidingWindow / TokenBucket / Concurrency。
    /// </summary>
    public Dictionary<string, PolicyConfig> Policies { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// 全局限流配置。
/// </summary>
public class GlobalRateLimitConfig
{
    public bool Enabled { get; set; } = true;

    public int PermitLimit { get; set; } = 100;

    public int WindowSeconds { get; set; } = 60;

    public int QueueLimit { get; set; } = 0;
}

/// <summary>
/// 具名限流策略配置。
/// </summary>
public class PolicyConfig
{
    /// <summary>
    /// 算法类型：FixedWindow | SlidingWindow | TokenBucket | Concurrency。
    /// </summary>
    public string Type { get; set; } = "FixedWindow";

    public int PermitLimit { get; set; } = 60;

    public int WindowSeconds { get; set; } = 60;

    public int SegmentsPerWindow { get; set; } = 4;

    public int TokenLimit { get; set; } = 60;

    public int TokensPerPeriod { get; set; } = 20;

    public int ReplenishmentPeriodSeconds { get; set; } = 10;

    public int QueueLimit { get; set; } = 0;

    public bool AutoReplenishment { get; set; } = true;
}
