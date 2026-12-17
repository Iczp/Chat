# OverloadProtection 通用限流与过载保护配置指南

`OverloadProtection` 节点位于 `host/IczpNet.Chat.HttpApi.Host/appsettings.json`，支持通过修改配置文件或环境变量直接增删限流规则与熔断路径，**无需修改后端 C# 代码或重新编译业务路由**。

---

## 1. 顶层参数说明

| 配置项 | 类型 | 默认值 | 说明 |
| --- | --- | --- | --- |
| `EnableRateLimiting` | `bool` | `true` | 是否启用接口限流中间件 |
| `RejectionStatusCode` | `int` | `429` | 限流或熔断拒绝时返回的 HTTP 状态码 |
| `RetryAfterSeconds` | `int` | `2` | 响应头 `Retry-After` 秒数 |
| `RejectionMessage` | `string` | `"请求过于频繁，请稍后再试"` | 429 JSON 响应中的 `message` 字段 |
| `RateLimitRules` | `Array` | `[]` | 有序限流规则列表（**按数组顺序从上到下匹配，命中第一条即生效**） |
| `EnableLoadShedding` | `bool` | `true` | 是否启用 Redis 过载熔断降级 |
| `LoadSheddingPathPatterns` | `string[]` | `["/api/chat/**"]` | Redis 熔断开启时直接快速返回 429 的路径模式 |
| `LoadSheddingExcludePatterns` | `string[]` | `[]` | 熔断排除路径模式（优先级高于 `LoadSheddingPathPatterns`） |
| `RedisCircuitBreakThreshold` | `int` | `3` | 连续 Redis 超时/连接异常触发熔断的次数阈值 |
| `RedisCircuitBreakSeconds` | `int` | `15` | Redis 熔断窗口持续秒数 |
| `LargeGroupFrameBatchEnabled` | `bool` | `true` | 是否启用大群 50ms 窗口消息帧合批（`created@message.batch`） |
| `LargeGroupFrameBatchMinRecipients` | `int` | `50` | 触发合批的最小在线接收连接数 |
| `LargeGroupFrameBatchWindowMs` | `int` | `50` | 合批等待窗口（毫秒） |
| `LargeGroupFrameBatchMaxItems` | `int` | `32` | 单帧最多合并的消息条数 |

---

## 2. 通配符与匹配规则语法

`PathPatterns`、`ExcludePathPatterns`、`LoadSheddingPathPatterns`、`LoadSheddingExcludePatterns` 均使用统一的通配符匹配器（大小写不敏感）：

| 模式写法 | 含义 | 示例 |
| --- | --- | --- |
| `**` | 匹配任意字符（可跨多级 `/` 路径） | `/api/chat/**` 匹配 `/api/chat/a`、`/api/chat/a/b/c` |
| `*` | 匹配单级路径内任意字符（不跨 `/`） | `/api/chat/*/history` 匹配 `/api/chat/message/history`，不匹配 `/api/chat/a/b/history` |
| `?` | 匹配单个非 `/` 字符 | `/api/v?/chat` 匹配 `/api/v1/chat` |
| 以 `/` 结尾（无通配符） | 自动按前缀匹配 | `/api/chat/` 等价于 `/api/chat/**` |
| 精确路径 | 完全相等匹配 | `/api/chat/message-sender/send-text` |
| `ExcludePathPatterns` | 排除优先 | `PathPatterns: ["/api/chat/**"]` 且 `ExcludePathPatterns: ["/api/chat/health*"]` 时，健康检查放行 |

> **顺序原则**：`RateLimitRules` 按从上到下顺序匹配第一条命中的规则，请将**更具体的规则（如 `/api/chat/message-sender/**`）写在前面**，兜底规则（如 `/api/chat/**`）写在最后。

---

## 3. 单条限流规则（`RateLimitRules`）字段说明

| 字段 | 类型 | 默认值 | 说明 |
| --- | --- | --- | --- |
| `Name` | `string` | 必填 | 规则/分区名称（同时也是日志与限流器标识） |
| `Enabled` | `bool` | `true` | 是否启用本条规则 |
| `Algorithm` | `string` | `"Concurrency"` | 限流算法：`Concurrency`（并发数）/ `FixedWindow`（固定窗口）/ `SlidingWindow`（滑动窗口）/ `TokenBucket`（令牌桶） |
| `PartitionBy` | `string` | `"Global"` | 分区维度：`Global`（全实例该规则共享额度）/ `UserOrIp`（优先按登录用户名，否则按客户端 IP）/ `User`（按用户名）/ `Ip`（按客户端 IP） |
| `Methods` | `string[]` | `[]` | 限定 HTTP 方法（如 `["POST", "PUT"]`），为空表示匹配全部方法 |
| `PathPatterns` | `string[]` | `[]` | 命中的路径通配符列表 |
| `ExcludePathPatterns` | `string[]` | `[]` | 排除的路径通配符列表 |
| `PermitLimit` | `int` | `128` | `Concurrency` 最大并发数；`FixedWindow` / `SlidingWindow` 窗口内最大请求数 |
| `QueueLimit` | `int` | `32` | 排队队列长度（`0` 表示不排队，超限立即返回 429） |
| `WindowSeconds` | `int` | `60` | `FixedWindow` / `SlidingWindow` 统计窗口秒数 |
| `SegmentsPerWindow` | `int` | `4` | `SlidingWindow` 窗口分段数 |
| `TokenLimit` | `int` | `100` | `TokenBucket` 桶最大令牌数 |
| `TokensPerPeriod` | `int` | `20` | `TokenBucket` 每次补充令牌数 |
| `ReplenishmentPeriodSeconds` | `int` | `10` | `TokenBucket` 补充周期（秒） |
| `AutoReplenishment` | `bool` | `true` | 是否自动补充配额/令牌 |

---

## 4. 常见扩展配置示例（无需改代码）

### 示例 A：新增单用户发送频率限制（滑动窗口）
在 `RateLimitRules` 最前面插入：

```json
{
  "Name": "per-user-send-rate",
  "Enabled": true,
  "Algorithm": "SlidingWindow",
  "PartitionBy": "UserOrIp",
  "Methods": [ "POST" ],
  "PathPatterns": [ "/api/chat/message-sender/**" ],
  "PermitLimit": 30,
  "WindowSeconds": 10,
  "SegmentsPerWindow": 5,
  "QueueLimit": 0
}
```

### 示例 B：对上传接口做按 IP 令牌桶限流
```json
{
  "Name": "upload-token-bucket",
  "Enabled": true,
  "Algorithm": "TokenBucket",
  "PartitionBy": "Ip",
  "Methods": [ "POST" ],
  "PathPatterns": [ "/api/chat/**/upload*", "/api/app/file/**" ],
  "TokenLimit": 20,
  "TokensPerPeriod": 5,
  "ReplenishmentPeriodSeconds": 5,
  "QueueLimit": 2
}
```

### 示例 C：通过 Docker 环境变量覆盖
```yaml
environment:
  OverloadProtection__RateLimitRules__0__PermitLimit: "256"
  OverloadProtection__RateLimitRules__0__QueueLimit: "128"
```
