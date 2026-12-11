# IczpNet.Chat Docker 私有化授权与正式发版操作指引

本文档用于指导研发、发版与交付运维团队完成 **IczpNet.Chat 私有化 Docker 交付版本** 的密钥管理、生产镜像封印构建、客户试用/正式授权签发、免重启续期激活以及常见异常排查。

---

## 一、密钥存放与安全红线

1. **项目内默认发证私钥路径**：
   ```text
   tools/IczpNet.LicenseGenerator/keys/prod.private.json
   ```
   - `IczpNet.LicenseGenerator` 执行 `issue` 时若未传 `--private-key` 与环境变量 `ICZP_LICENSE_PRIVATE_KEY`，会**自动优先读取此文件**。
   - 对应的 ECDSA NIST P-256 公钥与高水位 HMAC 密钥（经 XOR 掩码混淆）编译在 `src/IczpNet.Chat.LicenseNative/VendorPublicKey.g.cs` 中，由 `IczpNet.Chat.LicenseNative`（NativeAOT 原生动态库）与 `IczpNet.Chat.Domain`（链接编译）共同作为**单点真相源**。

2. **安全隔离机制**：
   - `.gitignore` 已强制忽略 `**/*.private.json`、`*.lic`、`license/`，**私钥绝对不会提交进 Git 仓库**。
   - `.dockerignore` 已强制排除 `**/*.private.json`、`**/keys/`、`*.lic`、`license/`，**私钥绝对不会进入 Docker 镜像**。

> [!CAUTION]
> **必须异地离线备份 `prod.private.json`！**
> 请在生成或轮换后立即将 `tools/IczpNet.LicenseGenerator/keys/prod.private.json` 加密备份至公司安全密码库（如 Vault / 离线 U 盘）。如果本机硬盘损坏且丢失此私钥，你们将**无法为已交付到客户内网的旧版本镜像签发续期授权码**。

---

## 二、正式对外发版前准备清单（Checklist）

### 1. 首次发版或轮换生产密钥（仅需在轮换密钥时执行）

如需重新生成全新的生产签名密钥对，并同步写入 NativeAOT 公钥源码：

```powershell
dotnet run --project tools/IczpNet.LicenseGenerator -- keygen `
  --out-key tools/IczpNet.LicenseGenerator/keys/prod.private.json `
  --update-native src/IczpNet.Chat.LicenseNative/VendorPublicKey.g.cs
```

> 执行后请立即备份新的 `prod.private.json`，并将更新后的 `VendorPublicKey.g.cs` 提交到代码库。

### 2. 构建封印（Sealed）生产 Docker 镜像

`host/IczpNet.Chat.HttpApi.Host/Dockerfile` 与 `host/IczpNet.Chat.BackgroundWorker/Dockerfile` 在 `docker build` 时会自动执行以下加固步骤：
1. Release 发布并剥离全部 `.pdb` 调试符号；
2. 自动运行 `IczpNet.LicenseGenerator seal` 扫描 `/app/publish/IczpNet.Chat*.dll` 的 SHA-256 哈希，写入 `IntegrityHashes.g.cs`（`IsSealed = true`）；
3. 通过 `.NET 10 NativeAOT` 将验签与自检逻辑编译为原生机器码 `/app/publish/libiczp_license.so`。

> 在 `Sealed` 生产镜像中，授权校验强制开启，无法通过环境变量关闭；客户若修改或替换任意 `IczpNet.Chat*.dll`，容器启动或巡检时会立即触发 `Chat:License:0006 (IntegrityTampered)` 拒绝服务。

使用标准 Compose 构建正式镜像：

```powershell
docker compose build chat-api chat-worker
```

---

## 三、客户私有化部署配置规范

在交付给客户的 `docker-compose.yml` 中，确保 `chat-api` 与 `chat-worker` 挂载宿主机唯一标识与授权目录（仓库根目录 `docker-compose.yml` 已内置）：

```yaml
    environment:
      License__HostMachineIdPath: /host/machine-id
      License__LicenseFilePath: /etc/iczpchat/license/license.lic
    volumes:
      - /etc/machine-id:/host/machine-id:ro
      - ./license:/etc/iczpchat/license:ro
```

- `/etc/machine-id:/host/machine-id:ro`：Linux 宿主机装机时生成的固定指纹。容器升级重建不会变化，但客户整机快照克隆迁移到另一台服务器时会失效。
- `./license:/etc/iczpchat/license:ro`：可选离线文件激活目录；客户也可直接通过网页管理后台接口上传授权文本，无需登录服务器放文件。

---

## 四、签发试用授权与正式续期操作步骤

### 步骤 1：让客户获取环境申请码（CSR）

客户启动容器后，系统处于 `Unlicensed` 状态。客户可通过以下任意一种方式获取以 `ICZPCSR1.` 开头的环境申请码并发送给你们：
- 登录页 / 授权引导页调用：`GET /api/chat/license/public-status`（返回体中的 `requestCode` 字段）
- 管理后台调用：`GET /api/chat/admin/license/request-code`

如需在签发前查看申请码内的环境信息（含 `hasHostMachineId`、`dbOnlyFingerprint`、`hostAndDbFingerprint`）：

```powershell
dotnet run --project tools/IczpNet.LicenseGenerator -- inspect --text "ICZPCSR1.xxxx"
```

### 步骤 2：签发 30 天试用授权（`.lic`）

根据客户发来的 CSR 签发试用码（默认读取 `tools/IczpNet.LicenseGenerator/keys/prod.private.json`）：

```powershell
dotnet run --project tools/IczpNet.LicenseGenerator -- issue `
  --customer "XX科技有限公司试用" `
  --edition Trial `
  --csr "ICZPCSR1.xxxx" `
  --days 30 `
  --grace-days 3 `
  --sequence 1 `
  --max-users 100 `
  --max-online-users 50 `
  --max-devices-per-user 3 `
  --max-shop-waiters 10 `
  --max-robots 5 `
  --allow-anonymous false `
  --features Chat.Core,Chat.Ai,Chat.Shop,Chat.Call,Chat.Wallet `
  --out "./customer-trial.lic"
```

> 若客户在特殊 Windows Docker Desktop / 无 `/etc/machine-id` 环境中试用，可追加 `--binding-mode DbOnly`（仅绑定数据库 `InstallationId`）。

### 步骤 3：到期续期 / 正式商用转正

**关键约束：`--sequence` 必须严格大于客户当前正在使用的序列号（例如从 `1` 升为 `2`）**，防止客户用旧试用码重放降级：

```powershell
dotnet run --project tools/IczpNet.LicenseGenerator -- issue `
  --customer "XX科技有限公司" `
  --edition Enterprise `
  --csr "ICZPCSR1.xxxx" `
  --days 365 `
  --grace-days 0 `
  --sequence 2 `
  --max-users 500 `
  --max-online-users 200 `
  --max-devices-per-user 3 `
  --max-shop-waiters 30 `
  --out "./customer-prod-seq2.lic"
```

### 步骤 4：查验已签发 `.lic` 与 CLI 参数速查

```powershell
dotnet run --project tools/IczpNet.LicenseGenerator -- inspect --file "./customer-prod-seq2.lic"
```

| 参数 | 说明 | 默认值 |
| --- | --- | --- |
| `--customer` | 客户名称（必填） | - |
| `--edition` | 版本标识：`Trial` / `Standard` / `Enterprise` | `Trial` |
| `--csr` | 客户环境申请码，自动提取绑定模式与指纹 | 可选 |
| `--binding-mode` | 显式指定绑定模式：`None` / `DbOnly` / `HostAndDb` | 随 CSR 自动判定 |
| `--days` / `--expires-at` | 有效天数或显式 UTC 过期时间（ISO-8601） | `30` 天 |
| `--grace-days` | 到期后只读宽限天数（`0` 表示到期立即硬熔断） | `3` |
| `--sequence` | 单调递增授权序列号（续期必须递增） | `1` |
| `--max-users` | 最大有效个人用户席位数（不含群/公众号/内置机器人） | `50` |
| `--max-shop-waiters` | 最大客服坐席数（`ShopKeeper` + `ShopWaiter`） | `10` |
| `--max-online-users` | 最大同时在线用户数（按 `AppUserId` 去重） | `20` |
| `--max-devices-per-user` | 单账号最大同时在线设备数（超出拒绝新设备） | `3` |
| `--max-online-connections` | 全局 SignalR 连接数硬顶 | `maxOnlineUsers * maxDevicesPerUser` |
| `--max-robots` | 最大自定义机器人数量 | `5` |
| `--allow-anonymous` | 是否允许匿名/外部客户（`Anonymous` / `Customer`）接入 | `false` |
| `--features` | 启用模块列表 | `Chat.Core,Chat.Ai,Chat.Shop,Chat.Call,Chat.Wallet` |
| `--private-key` | 显式指定私钥路径（未传则优先用 `keys/prod.private.json`） | `keys/prod.private.json` |

---

## 五、客户侧导入与免重启热激活方式

客户收到 `.lic` 文件或文本后，可通过以下任意一种方式**免重启全集群生效**（激活后通过 Redis Pub/Sub 秒级同步所有 `chat-api` 副本与 `chat-worker`）：

1. **管理后台激活（正常期 / 临期 / 宽限期）**：
   `POST /api/chat/admin/license/activate`
   请求体：`{ "licenseToken": "<.lic 完整内容>" }`
   （权限：`ChatAdmin.Licenses.Activate`）
2. **完全过期熔断后的超级管理员应急激活（逃生通道）**：
   `POST /api/chat/license/activate-emergency`
   请求体：`{ "licenseToken": "<.lic 完整内容>" }`
   （仅 `License:AdminUserNames` / `License:AdminRoles` 定义的超级管理员可调用，过期或满员时不被拦截）
3. **运维文件挂载激活**：
   将文件放入宿主机 `./license/license.lic`，等待最多 5 分钟（或重启一次容器），若文件序列号高于数据库当前序列号会自动导入并激活。

---

## 六、前端与客户端对接协议

### 1. HTTP 响应头与拦截状态码

所有经过 API 网关的 HTTP 响应均会附带以下 Header（已加入 CORS `ExposedHeaders`）：
- `X-License-Status`：`Unlicensed` / `Valid` / `ExpiringSoon` / `GraceReadOnly` / `Expired` / `InvalidSignature` / `BindingMismatch` / `ClockTampered` / `IntegrityTampered`
- `X-License-Days-Left`：正常/临期时为正式剩余天数；宽限期时为宽限剩余天数
- `X-License-ReadOnly`：处于只读宽限期时固定为 `"true"`

熔断与超限 HTTP 状态码：
- `402 Payment Required`：未授权、已过期、处于只读宽限期禁写操作
- `403 Forbidden`：签名无效、环境指纹不匹配、时钟回拨锁定、程序集被篡改、功能未授权
- `429 Too Many Requests`：超出最大用户数、最大客服坐席数、最大在线人数或单账号设备数

### 2. SignalR `ChatHub` 控制信令

- **临期/只读预警（`warning@license`）**：
  连接成功后，若处于 `ExpiringSoon` 或 `GraceReadOnly`，服务端主动向 Caller 推送 `Command = "warning@license"`，前端可展示顶部预警横幅。
- **准入拒绝 / 到期踢出（`rejected@license`）**：
  当在线人数已满、单账号超 3 台设备或授权过期时，服务端发送 `Command = "rejected@license"` 并携带 `"stopAutoReconnect": true` 后断开连接。**Electron / Flutter / Web 客户端收到 `stopAutoReconnect: true` 时必须立即停止 SignalR 自动重连并弹窗提示原因**，防止重连风暴。

### 3. 错误码对照表

| 错误码 | 含义 |
| --- | --- |
| `Chat:License:0001` | 系统尚未激活授权 |
| `Chat:License:0002` | 授权文件签名无效或格式损坏 |
| `Chat:License:0003` | 服务器/数据库环境指纹不匹配 |
| `Chat:License:0004` | 序列号回退（不允许导入旧序号） |
| `Chat:License:0005` | 检测到系统时间回拨或水位记录被篡改 |
| `Chat:License:0006` | NativeAOT 验签库缺失或程序集 SHA-256 自检失败 |
| `Chat:License:0007` | 授权已过期 |
| `Chat:License:0008` | 处于到期只读宽限期（禁发消息/禁传文件/禁建对象） |
| `Chat:License:0009` | 达到最大用户席位数上限（或数据库被直插超额） |
| `Chat:License:0010` | 达到最大客服坐席（掌柜/店小二）上限 |
| `Chat:License:0011` | 达到最大自定义机器人数量上限 |
| `Chat:License:0012` | 未开启匿名外部访客接入权限 |
| `Chat:License:0013` | 达到最大同时在线用户数上限 |
| `Chat:License:0014` | 当前账号同时在线设备数已达上限 |
| `Chat:License:0015` | 达到系统总并发连接数上限 |
| `Chat:License:0016` | 当前授权版本未包含该功能模块 |

---

## 七、常见运维问题排查（FAQ）

1. **客户误调服务器时间导致 `Chat:License:0005` 锁定怎么办？**
   让客户将服务器 UTC 时间校准恢复为真实当前时间（不得低于最近一条聊天记录时间及高水位时间），然后由你们签发一个**新序列号（`--sequence` +1）**的新 `.lic`，管理员通过 `activate-emergency` 导入即可解锁。
2. **客户更换了物理服务器 / 迁移虚拟机导致 `Chat:License:0003` 指纹不匹配怎么办？**
   新服务器的 `/etc/machine-id` 发生了变化。让客户在新环境调用 `/api/chat/license/public-status` 获取新的 `ICZPCSR1...` 申请码发给你们，重新签发递增序列号的 `.lic` 激活即可（老服务器同时失效，防止一码多机）。
3. **为什么客户禁用了一个离职员工，马上建新员工还是提示 `Chat:License:0009`？**
   系统内置 **24 小时席位释放冷却期**（`License:SeatCooldownHours`），防止客户通过脚本“启用A发消息→禁用A→启用B”无限轮换白嫖席位。重新启用原员工账号不受冷却限制；如需立即替换新员工，可等 24 小时后创建或联系商务增购席位。
4. **在线人数 100% 满员或过期时，管理员自己也登不进怎么办？**
   配置在 `License:AdminUserNames`（默认 `admin`）或 `License:AdminRoles`（默认 `admin`）的超级管理员拥有**独立逃生通道**：SignalR 不占普通业务在线名额，且 HTTP 过期拦截对管理员放行授权激活接口。
