# FastFrame 全项目设计评审报告（升级后代码状态）

| 项目 | 内容 |
| --- | --- |
| 评审对象 | 团队仓库 `FastFrame`，干净基线 `acb2db2c` 上应用 `final-upgrade.patch` 后的工作区 |
| 补丁来源 | `/trae/shared/agv2_30d9d66d0ca2082176b9dca4deedfe496a1b24ce/fastframe-upgrade/final-upgrade.patch` |
| 补丁规模 | 121 个文件，+4986 / −14382（前端 65 个 `.vue`、33 个 `.js`；后端 8 个 `.cs`、8 个 `.csproj`） |
| 技术栈（升级后） | .NET 11（`net11.0`）+ EF Core 10 + Oracle `MySql.EntityFrameworkCore` 10；Vue 3.5 + Vuetify 4 + Vite 8 |
| 评审方式 | 静态代码阅读（未编译、未执行迁移、未运行测试/构建） |
| 仓库改动 | 仅应用补丁，未修改任何代码；未新增/修改 `Migrations/**`；未执行 EF 或 DDL 命令 |
| 敏感信息 | 仓库内存在部署口令记录与 RSA 私钥文件，本报告只引用路径，不摘录任何明文凭据 |

---

## 0. 结论摘要

### 0.1 总体判断

框架的**骨架是合理的**（依赖方向单向、`Entity` 零依赖、`template/partial` 双文件扩展点清晰、权限以特性声明式定义、统一异常类型），但**安全边界几乎全部建立在"客户端可信"的前提上**：会话身份、租户归属、静态资源访问、后台作业面板都没有服务端强校验。数据层则缺少并发控制、事务边界与租户查询下沉。升级补丁只解决了"能编译、能跑起来"的兼容性问题，**没有触及上述任何架构性缺陷**。

本次评审共记录 **P0 5 条、P1 29 条、P2 25 条**。其中 P0 全部可在代码中直接定位并复现路径，建议作为发布阻断项处理。

### 0.2 分级统计

| 级别 | 数量 | 其中「低风险可落地」 | 说明 |
| --- | --- | --- | --- |
| P0 | 5 | 2 | 认证/租户/上传/后台面板/口令存储 |
| P1 | 29 | 19 | 安全加固、数据一致性、性能容量、前端契约 |
| P2 | 25 | 20 | 可维护性、死代码、工程化 |

### 0.3 升级补丁评价（先给结论）

补丁做了四类事：

1. **目标框架与包版本机械升级**：`net11.0`、EF Core 10、`Microsoft.Extensions.*` 11、Swashbuckle 11、Vuetify 4/Vite 8/Vue 3.5。
2. **MySQL 提供程序切换**：`Pomelo UseMySql(ServerVersion.Parse(...))` → Oracle `UseMySQL(connStr)`（`Program.cs:154-162`、`FastFrame.Database.csproj:26-28`）。这是一次**语义级变更**，但迁移文件与模型快照没有同步（见 P1-10）。
3. **跨平台路径修复**：生成器与目标路径由 `$"{dir}\\..."` 改为 `Path.Combine(...)`（4 个 Builder + 3 个 csproj），这是本次补丁质量最高的部分。
4. **Vue 2 → Vue 3/Vuetify 4 兼容层**：新增 `src/utils/render.js` 把 Vue 2 `render` 数据对象（`props/on/domProps/scopedSlots/model`）翻译成 Vue 3 写法，并处理 `value→modelValue`、`text/outlined/dense→variant/density` 映射。这层设计是务实的，但当前仍有 **103 处** Vue 2 风格 render 数据对象依赖它（`grep -c "domProps\|props: {"`），属于长期维护负担。

**关键提示**：补丁把 ORM 提供程序从 Pomelo 换成 Oracle 后，`FastFrame.Database/Migrations/20231129162205_db_init_231130.cs` 仍是带 `MySql:CharSet` 等 Pomelo 注解的产物，且 `DataBaseModelSnapshot.cs` 未重建。**在完成 P1-10 的验证前，不要对任何已有环境执行 `dotnet ef database update`。**

### 0.4 建议的处置顺序

1. 立刻修 P0-01/02/03/04（认证、上传、租户、Hangfire），这四项互相独立，可并行。
2. P0-05 口令存储涉及列长度与存量数据，先定方案再排期（阻塞项：`User.Password` 目前 `StringLength(50)`，见 P2-05）。
3. 数据层（P1-10/11/12/13/15/16）必须**作为一个整体设计**，因为都落在 EF 映射与事务边界上，分散修会反复改迁移。
4. 前端（P1-24/25/26）与安全头、日志脱敏可独立推进。

---

## 1. 评审范围、方法与限制

### 1.1 代码规模（补丁后）

| 项目 | 文件数（.cs） | 行数 | 备注 |
| --- | --- | --- | --- |
| FastFrame.WebHost | 47 | 3,407 | 入口、中间件、控制器、Hub、Provider |
| FastFrame.Application | 99 | 8,352 | 业务服务 + DTO + AOP 特性 |
| FastFrame.Repository | 10 | 459 | 仓储、查询、事件监听 |
| FastFrame.Database | 49 | 8,562 | DbContext、映射、迁移（迁移占绝大部分行数） |
| FastFrame.Infrastructure | 87 | 5,880 | 缓存、锁、消息、权限、资源、身份 |
| FastFrame.Entity | 87 | 2,996 | 实体与特性 |
| FastFrame.CodeGenerate | 21 | 1,442 | 代码生成器 |
| FastFrame.Test | 10 | 497 | 13 个 `[TestMethod]` |
| 前端 `src/admin/vue-admin/src` | 90 `.vue` + 51 `.js` | 10,780 行（`.vue`） | 另有 `public/libs` 2.9MB 静态资源 |

### 1.2 覆盖范围与检查项

- 后端分层：项目引用方向、DI 生命周期、多租户、权限、工作流、AOP、异常与日志、缓存、异步、配置。
- 数据层：实体/映射、索引、软删除、审计、并发、DbContext 使用、迁移策略。
- API：路由与 DTO、返回约定、错误处理、鉴权、版本化、参数校验。
- 前端：目录与组件、复用、状态管理、路由与权限、请求封装、Vuetify 4 用法、构建体积。
- 代码生成器：模板与 partial 边界。
- 安全与性能：密钥配置、越权、注入、XSS/CSRF、上传、日志脱敏、N+1、分页、缓存、SignalR/Hangfire。

### 1.3 限制（重要）

- 环境无 .NET SDK（`dotnet` 不可用），**未能编译验证**，所有结论来自代码阅读；凡涉及"运行期行为"的判断均已标注推断依据。
- 环境有 Node 22 / npm 10，但未安装依赖，**未执行前端构建**，体积结论基于依赖清单与全量注册方式推断。
- 未执行任何 EF 命令、未生成/修改迁移、未连库。
- 未运行测试（测试项目依赖真实 MySQL，见 P1-28）。

---

## 2. 架构总览与分层评价

### 2.1 依赖方向

```
WebHost ──► Application ──► Repository ──► Database ──► Entity
   │             │              │             │            ▲
   │             └──► Infrastructure ◄────────┴────────────┘
   └──────────────────► Database / Repository / Entity / Infrastructure
```

- **无循环依赖**，`Entity` 零第三方依赖，`Infrastructure` 为叶子。这一点优于多数同规模框架。
- **问题**：`Application → Repository → Database`，导致应用层通过仓储传递性地依赖 EF Core；`IQueryRepository<T>.Queryable` 直接暴露 `IQueryable<T>`（`BaseQueryable.cs:28-44`），应用层写的是 LINQ-to-EF，而不是领域查询。这不是"错"，但意味着**无法替换持久化实现**，评审时不应把它当作可插拔分层。
- **问题**：`WebHost` 同时引用全部 5 个程序集，作为组合根可以接受；但 `ApplicationInitialProvider` 直接使用 `DataBase` 并调用 `Database.MigrateAsync()`（`Privder/ApplicationInitialProvider.cs:49`），把部署职责塞进了启动流程（见 P1-11）。
- `FastFrame.SourceGenerator`（netstandard2.0 / Roslyn 3.9）**未被任何项目引用**，是死项目（P2-17）。

### 2.2 分层职责偏差（按严重度）

| 位置 | 偏差 | 影响 |
| --- | --- | --- |
| `WebHost/Middleware/ResourceMiddleware.cs:130-144` | 在中间件里直接处理上传并写库，绕过 Controller/权限管线 | 鉴权、异常包装、日志全部失效（P0-02） |
| `Infrastructure/Resource/IResourceProvider.cs:64-74` | 接口里放 `static GetRuntimeDirectory` 平台路径逻辑 | 接口承担实现细节，无法按环境替换 |
| `Application/Base/BaseService.cs:26-47` | 服务基类用 `IServiceProvider` 服务定位器取依赖 | 依赖不可见、单测需构造容器 |
| `WebHost/Controllers/CommonController.cs:59-63` | `Request.HttpContext.RequestServices.GetService<T>()` 服务定位 | 同上 |
| `Application/Basis/Permission/PermissionService.cs:48-55` | 权限判定直接写 LINQ 连三张表 | 权限逻辑与数据模型强耦合，无法缓存/插件化 |

### 2.3 关键机制评价

- **多租户**：有 `IHasTenant` 与 `BaseQueryable` 的手工 Where（`BaseQueryable.cs:35-38`），但租户来源是请求头（P0-03），且过滤未下沉到 EF 全局过滤器，`FindAsync` 直接绕过（P1-15）。**当前实现不构成隔离保证**。
- **权限**：`[Permission]` 声明 + `PermissionMiddleware` 组合键 + `IPermissionChecker` 查角色，这套设计是可复用、可扩展的。问题在于**身份本身可伪造**（P0-01），以及 `#if RELEASE` 分支永不生效（P2-01）。
- **工作流**：`WorkFlowCenterService` 在审批环节校验"当前节点可审批人包含当前用户"（`WorkFlowCenterService.cs:334-339`），这一点是对的；但 `submit` 只校验流程状态、不校验单据归属（`WorkFlowCenterService.cs:172-176`），且整个流转跨多次 `SaveChanges` 无事务（P1-13）。
- **AOP**：`LockMethodAttribute` 是唯一真实生效的拦截器；获锁失败时**静默跳过方法**（P1-21）。`AutoCacheInterceptor` 方法体已被整体注释，只剩 `await next(context)`（`Aops/AutoCacheInterceptor.cs:82-84`），但 `ResourceService.TryGetResourceReader` 仍标着该特性（`ResourceService.cs:46`），语义误导（P2-03）。
- **异常**：`UniqueException` / `MsgException` / `NotFoundException` 三类业务异常映射清晰，但兜底分支在 Release 下回传堆栈（P1-01）。
- **日志**：`InvodeTimeMiddleware` 把每个请求写入 Redis List（`InvodeTimeMiddleware.cs:53-56`），包含静态资源请求；消费端 `while(true)` 循环（`ApiRequestLogService.cs:38-55`）。生产日志级别为 `Debug`（`appsettings.json:3-7`）。
- **缓存**：`CacheProvider` 基于 Redis，`Get/Set` 均无异常兜底（`CacheProvider.cs:59-86`），Redis 抖动会直接冒泡为 500；`HGetAsync` 反而吞掉异常（72-76），策略不一致。
- **异步**：无 `async void`、无 `.Result/.Wait()`（grep 验证），这一项是健康的。
- **配置**：存在多处死配置：`ResourceOption.FileSizeLimit` 从未被读取、`CookiePolicyOptions` 配置了但从未 `UseCookiePolicy`、`ReverseProxy` 段存在但 YARP 包被注释、`rsaConfig` 指向仓库内私钥文件。

---

## 3. P0 问题（发布阻断）

### P0-01 会话身份完全由客户端可控的 Base64 JSON 决定，可伪造为任意用户/管理员

**位置**
- `src/api/FastFrame.WebHost/Privder/AppSessionProvider.cs:54-66`（登录时把 `CurrUser` JSON 直接 Base64 写入响应头与 Cookie）
- `src/api/FastFrame.WebHost/Privder/AppSessionProvider.cs:84-95`（依次从 Header / Cookie / Query 取值）
- `src/api/FastFrame.WebHost/Privder/AppSessionProvider.cs:106-115`（`identity.FromBase64().ToObject<CurrUser>()` 反序列化后仅校验 `ToKen`）
- `src/api/FastFrame.Application/Account/IdentityManagerService.cs:140-146`（`ExistsTokenAsync` 只校验 token + IP + 过期）
- `src/api/FastFrame.Application/Basis/Permission/PermissionService.cs:43-46`（`if (currUser.IsAdmin) return true;`）
- `src/api/FastFrame.Application/Basis/User/UserService.cs:35-46`（`ToogleAdminIdentity` 仅依据 `AppSession.CurrUser.IsAdmin`）
- `src/api/FastFrame.WebHost/Hubs/MessageHub.cs:37-43`（SignalR 同样信任该 payload）

**现状/证据**
签名不是票据，票据内容是明文 JSON：`{Id, Account, Name, IsAdmin, ToKen}`。服务端只验证 `ToKen` 在 `LoginLog` 中存在、启用、未过期、IP 一致；**没有任何逻辑校验 payload 中的 `Id`/`IsAdmin` 与 `ToKen` 所属行（`LoginLog.User_Id`）是否一致**。因此任一持有有效 token 的用户，自行构造请求头 `Token: base64({"Id":"<管理员用户Id>","IsAdmin":true,"ToKen":"<自己的token>"})` 即可通过 `AuthorizationMiddleware`（`Middleware/AuthorizationMiddleware.cs:21-30`）与 `ExistsTokenAsync`。

**影响**
- 完整身份伪造：以任意 `Id` 读写业务数据、写审计字段（`BaseService.cs:267-272` 的 `Create_User_Id`/`Modify_User_Id` 取自该 payload）。
- 权限提升：`IsAdmin=true` 直接短路权限检查；`ToogleAdminIdentity` 可把任意账号提为管理员。
- 审计失效：日志、审批人、消息投递对象都按伪造身份记录，事后无法追责。
- SignalR 侧同样可按他人身份接收/发送消息（`MessageHub.cs:53` 按 `user.Id` 维护连接字典）。

**建议**
1. 首选：改为服务端会话。`ToKen` → Redis `{UserId, IsAdmin, ExpireAt, Ip}`，每次请求按 token 读会话并**以会话中的 UserId 为准**；`RefreshToken` 同步续期。
2. 次选：对 payload 用服务端密钥做 HMAC（或 AES-GCM）封装，验签失败即 401；即便如此，`IsAdmin` 也应每次从库/缓存读取，不信任票据。
3. 长期：迁移到 ASP.NET Core Cookie/JwtBearer 认证 + 授权策略，`ICurrUser` 从 `ClaimsPrincipal` 投影，替换自研中间件。
4. 同步收敛 `GetIdentity` 的取值顺序，禁止 Query 传 token（P1-05）。

**工作量**：3–5 人日（登录、中间件、SignalR、前端联调、回归）。
**低风险可落地**：否。属于认证协议级改动，影响所有请求与客户端行为。

---

### P0-02 资源上传/下载中间件无鉴权、无大小与类型限制，上传文件名可路径穿越

**位置**
- `src/api/FastFrame.WebHost/Program.cs:84-92`（`MaxRequestBodySize = long.MaxValue`、`ValueLengthLimit = int.MaxValue`、`MultipartBodyLengthLimit = int.MaxValue`）
- `src/api/FastFrame.WebHost/Program.cs:339-346`（把上传根目录直接以 `/files` 静态暴露，`ServeUnknownFileTypes = true`）
- `src/api/FastFrame.WebHost/Middleware/ResourceMiddleware.cs:130-144`（普通上传，无任何身份/权限判断）
- `src/api/FastFrame.WebHost/Middleware/ResourceMiddleware.cs:45-127`（下载/缩略图，按 `resource_id` 直出，无归属校验）
- `src/api/FastFrame.WebHost/Middleware/ResourceMiddleware.cs:147-232`（分片上传，同样无鉴权）
- `src/api/FastFrame.WebHost/Privder/LocalResourceProvider.cs:75-98`（`store_file_name = input_file_name` 后直接 `Path.Combine`）
- `src/api/FastFrame.WebHost/appsettings.json:14-22`（`FileSizeLimit: 10485760` 存在但从未被读取）

**现状/证据**
`ResourceMiddleware` 注册在 `UseRouting`/`AuthorizationMiddleware`/`PermissionMiddleware` **之前**（`Program.cs:336-358`），因此 `/resources/upload`、`/resources/download/*` 经过它时身份/权限中间件还没执行，处理完直接 `return`，整条管线被短路。上传分支只做了 `foreach (var file in context.Request.Form.Files)`，不校验扩展名、不校验大小、不校验用户，写盘后返回 `Resource` JSON（含 `Path`、`Id`）。文件名保留策略：`Path.GetExtension` 命中 `UnwantedEncryptionFileNameRegex`（`txt|png|jpg|mp4`）时**保留原始文件名**，否则随机名；保留分支下 `Path.Combine(dir, "../../x.txt")` 可写出基础目录。

**影响**
- 匿名用户可上传任意体积/数量的文件，磁盘与带宽可被耗尽；`int.MaxValue` 的请求体上限让单请求即可打满内存/磁盘。
- 上传物通过 `/files` 公开可读，且 `ServeUnknownFileTypes` + 未设置 `X-Content-Type-Options: nosniff`，`image/svg+xml` 等类型可在同源执行脚本（存储型 XSS 的载具）。
- 路径穿越可覆盖基础目录之外的 `.txt/.png/.jpg/.mp4` 文件（例如覆盖静态资源），造成内容篡改或拒绝服务。
- 下载端点无 ACL：知道 `resourceId` 即可读取其他租户/其他用户的附件（结合 P0-03 更严重）。

**建议**
1. 把上传/下载迁出中间件，改为 Controller + `[Permission]`，或在中间件内先解析 `IApplicationSession` 并强制登录。
2. `Path.GetFileName(input_file_name)` 后拼接，校验最终 `FullName` 必须以 `BasePath` 全路径开头，否则 400。
3. 真正启用 `ResourceOption.FileSizeLimit` 与扩展名白名单；`Program.cs` 中的 `int.MaxValue` 改为按配置设定（含分片上限）。
4. 静态文件响应增加 `X-Content-Type-Options: nosniff`；非图片类型强制 `Content-Disposition: attachment`。
5. `Resource` 增加归属/租户校验（可与 P0-03 一起做）。

**工作量**：2–3 人日。
**低风险可落地**：是。均为局部校验与管线调整，不改表结构、不改已有 API 路由与返回结构。

---

### P0-03 多租户上下文由客户端可伪造的请求头决定，未命中时退化为"不过滤"

**位置**
- `src/api/FastFrame.WebHost/Privder/AppSessionProvider.cs:30-52`（`X-ORIGINAL-HOST` → `Origin` → `Referer` → `Host` 依次取值）
- `src/api/FastFrame.WebHost/Privder/AppSessionProvider.cs:117-129`（按 Host 匹配 `TenantHost`；未命中则 `new Tenant()`）
- `src/api/FastFrame.Repository/BaseQueryable.cs:32-40`（仅当 `Tenant_Id` 非空才追加租户过滤）
- `src/api/FastFrame.Repository/BaseRepository.cs:118-122`（`GetAsync` 用 `context.Set<T>().FindAsync(id)`，绕过租户与软删除过滤）
- `src/api/FastFrame.Application/Base/BaseService.cs:372-399`（`UpdateAsync` 先用 `repository.GetAsync` 取实体）

**现状/证据**
租户归属完全来自请求头，`Origin`/`Referer`/`X-ORIGINAL-HOST` 对非浏览器客户端可任意设置。若没有任何 `TenantHost` 命中且没有 `UrlMark == "*"` 的兜底租户，`tenant = new Tenant()`，`Tenant_Id` 为 `null`，`BaseQueryable` 的过滤条件整体失效 → **返回全部租户数据**（根租户设计上 `Tenant_Id` 为 null，因此"无租户"与"根租户"在代码里不可区分）。

**影响**
- 跨租户读取：伪造 Host 头即可让查询落在目标租户（或落到不过滤分支）。
- 跨租户写入/更新：`BaseService.UpdateAsync` 通过 `FindAsync` 取实体，未校验租户，知道主键即可改他人租户数据。
- 工作流同样受影响：`WorkFlowCenterService.cs:115` 以 `GetAsync(bill_id)` 取单据，`submit` 分支不校验归属（`WorkFlowCenterService.cs:172-176`），可对他人单据发起/重置流程。

**建议**
1. 租户只能来自**服务端可信来源**：会话（token → user → tenant）或经白名单校验的 `Host`；禁止用 `Origin`/`Referer`/自定义头决定租户。
2. 未匹配到租户时**拒绝请求**（400/403），不要退化为空租户。
3. 把租户过滤下沉为 EF 全局查询过滤器，与软删除过滤器组合（`HasQueryFilter`），彻底消除 `FindAsync`/原生 SQL 的旁路。
4. 查询单条一律走带过滤的 `IQueryable`，禁用 `FindAsync` 取业务实体。

**工作量**：3–5 人日（含 SQL 与索引验证）。
**低风险可落地**：否。涉及租户模型与全局过滤器改造，可能影响既有数据分布与查询计划。

---

### P0-04 Hangfire Dashboard 无授权暴露

**位置**：`src/api/FastFrame.WebHost/Program.cs:363`（`app.MapHangfireDashboard();` 未传 `DashboardOptions.Authorization`）

**影响**：`/hangfire` 匿名可访问，可查看作业列表与参数（可能含业务数据）、手动触发/重排/删除作业、查看重试异常。既是被动信息泄漏，也是主动拒绝服务入口。

**建议**：`app.MapHangfireDashboard("/hangfire", new DashboardOptions { Authorization = new[] { new HangfireDashboardAuthorizationFilter() } })`，过滤器基于 `IApplicationSession.CurrUser.IsAdmin`（或在 P0-01 修复后基于会话校验）；生产环境建议再叠加内网访问限制。若短期无法实现过滤器，至少 `#if DEBUG` 才 `MapHangfireDashboard`。

**工作量**：0.5 人日。
**低风险可落地**：是。仅新增授权过滤器/路由条件，无 API 与表结构影响。

---

### P0-05 口令存储使用单轮 MD5，叠加"匿名哈希接口 + DTO 回传哈希"形成可离线还原链路

**位置**
- `src/api/FastFrame.Entity/Basis/User.cs:80-104`（`GeneratePassword` / `VerificationPassword` / `ToMD5`）
- `src/api/FastFrame.Entity/Basis/User.cs:33`（`Password` 列 `StringLength(50)`）
- `src/api/FastFrame.WebHost/Controllers/CommonController.cs:18`、`36-42`（类级 `[AllowAnonymous]` 的 `MakePassword` 返回 `EncryptionKey` 与 `Password`）
- `src/api/FastFrame.Application/Basis/User/Dto/UserDto.template.cs:36`（DTO 含 `Password`），`UserService` 未在 `OnGeting/OnGetListing` 清空（`UserService.cs:74-91`）

**现状/证据**：`Password = MD5(EncryptionKey + password)`，`EncryptionKey` 是随机 GUID 但随用户行一起存储；MD5 单轮无迭代、无内存硬度。`GET /api/Common/MakePassword/{pwd}` 允许任何人获得任意明文对应的盐+哈希，构成稳定的哈希预言机。同时 `UserDto` 携带 `Password`，`GET /api/User/{id}` 与列表接口会把哈希回传给前端（详见 P1-03）。

**影响**：一旦数据库或任一接口响应泄漏，口令可以在低成本硬件上高速爆破；不满足等保与 OWASP 凭据存储基线。由于 `MakePassword` 匿名可用，攻击者可对常见口令预先批量求值。

**建议**
1. 切换到 `Microsoft.AspNetCore.Identity.PasswordHasher<T>`（PBKDF2-SHA256，10 万次以上迭代）或 Argon2id；`Password` 列长度扩到 ≥100（**需要迁移，由用户执行**）。
2. 登录成功时按需"惰性升级"旧哈希，避免强制所有用户立即改密。
3. 删除 `CommonController.MakePassword`（前端不应参与哈希），保留 `GetPublicKey` 即可。
4. 从 `UserDto` 移除 `Password`（见 P1-03），导出逻辑不要依赖字段名 contains "password" 的字符串判断（`ExcelExportProvider.cs:31-33`）。

**工作量**：3–4 人日（含迁移方案评审、命令交付、回归与旧数据兼容）。
**低风险可落地**：否。涉及列长度变更、存量数据迁移与登录链路改造。

---

## 4. P1 问题

### 4.1 传输与信息暴露

#### P1-01 Release 构建把异常消息与堆栈直接返回给客户端
- **位置**：`src/api/FastFrame.WebHost/Middleware/ExceptionMiddleware.cs:58-79`（`#if DEBUG` 友好文案 / `#else` 返回 `ex.Message` + `ex.StackTrace`）；`src/api/FastFrame.WebHost/publish.ps1:26`（`dotnet publish -c release`）。
- **影响**：任何未捕获异常都会把内部类名、方法名、文件路径、SQL/EF 异常文本回传，为攻击者提供结构情报；Release 才是发布配置，因此这是默认线上行为。
- **建议**：两个分支都只回传统一错误体（`Message` 用通用文案 + `log_id`），详细异常只进日志；`log_id` 与日志中的 `log_id` 对齐便于排障。
- **工作量**：0.5 人日。**低风险可落地：是**。

#### P1-02 生产环境启用敏感数据日志与详细错误
- **位置**：`src/api/FastFrame.WebHost/Program.cs:152-163`（`EnableDetailedErrors()`、`EnableSensitiveDataLogging()` 无条件启用）；`appsettings.json:2-8`（`Default: Debug`）。
- **影响**：EF 会把参数值（含口令哈希、手机号、身份证类字段）写入日志；`Logs/` 落盘无大小上限（`log4net.config` 仅按日期滚动）。日志成为新的敏感数据泄漏面，同时 Debug 级别显著增加 IO。
- **建议**：按环境开关（`o.EnableSensitiveDataLogging(app.Environment.IsDevelopment())`）；生产 `Default: Warning`；log4net 增加 `maximumFileSize` 与 `maxSizeRollBackups`。
- **工作量**：0.5 人日。**低风险可落地：是**。

#### P1-03 用户列表/详情接口回传口令哈希
- **位置**：`src/api/FastFrame.Application/Basis/User/Dto/UserDto.template.cs:36`；`src/api/FastFrame.Application/Basis/User/UserService.cs:74-91`（`OnGeting/OnGetListing` 未清空）。
- **影响**：任何有 `User.List`/`User.Get` 权限的人都能拿到全部用户的盐与哈希，结合 P0-05 可直接离线爆破；导出接口仅以防字段名含 "password" 的方式规避（`ExcelExportProvider.cs:31-33`）。
- **建议**：给 `Password`/`EncryptionKey` 加 `[Exclude]`（生成器已支持该特性，`DtoBuilder.cs:91-92`），并在 `UserService` 出口做防御性置空；生成器模板与产物需同步重生成。
- **工作量**：0.5 人日。**低风险可落地：是**（仅字段裁剪，注意前端不能依赖该字段）。

#### P1-04 SignalR 匿名连接可向内部消息总线发布伪造的"确认/选择"结果
- **位置**：`src/api/FastFrame.WebHost/Hubs/MessageHub.cs:22-25`（`ClientResponse` 无任何校验直接 `PublishAsync`）；`src/api/FastFrame.WebHost/Hubs/MessageHub.cs:28-36`（无 token 时直接 `return`，连接保持匿名）；`src/api/FastFrame.Infrastructure/Client/ClientMamager.cs:71-93`（消费端只按 `MsgType`/`Id` 回填 `TaskCompletionSource`，不校验发送者）。
- **影响**：任意人可连接 `/hub/message`，发送 `{"MsgType":"client.confirm","MsgContent":"{\"Id\":\"<已知Id>\",\"Result\":true}"}`，伪造服务端等待的客户端确认/选择结果，影响依赖该机制的审批/确认业务。
- **建议**：`OnConnectedAsync` 未通过身份校验即 `Context.Abort()`；`ClientResponse` 改为实例方法并校验 `Context.Items` 中的会话；消费端校验 `Id` 对应的发起用户与连接用户一致；给消息体加长度上限。
- **工作量**：1–2 人日。**低风险可落地：是**（不动业务表结构，不改 HTTP API）。

#### P1-05 令牌可经 Query 传递，Cookie 未显式声明 Secure/SameSite
- **位置**：`AppSessionProvider.cs:90-94`（Query 兜底）；`AppSessionProvider.cs:60-66`（Cookie 仅设 `HttpOnly`、`Path`）。
- **影响**：token 进入 URL 意味着会落入浏览器历史、代理与访问日志、Referer；`SameSite` 依赖框架默认值（Lax），行为随版本变化；无 `Secure`，若部署未强制 HTTPS 则明文传输。
- **建议**：移除 Query 取值；Cookie 显式 `Secure = true; SameSite = SameSiteMode.Lax;`；长期改为标准认证方案（与 P0-01 合并）。
- **工作量**：0.5 人日。**低风险可落地：是**（需确认前端不再用 URL 传 token）。

#### P1-06 缺少 HTTPS 强制、HSTS、安全响应头与 CSRF 防护
- **位置**：`Program.cs:279-364` 全段无 `UseHttpsRedirection`/`UseHsts`；无 `X-Content-Type-Options`/`X-Frame-Options`/`Content-Security-Policy`；无 `AddAntiforgery`。
- **影响**：降级攻击、点击劫持、MIME 混淆、以及基于 Cookie 的跨站请求（`SameSite` 默认值之外的场景）均无防护层。
- **建议**：增加安全头中间件（nosniff、DENY、referrer-policy、最小 CSP）；启用 HSTS（仅在 HTTPS 终止于本机时）；如保留 Cookie 认证，补 Antiforgery 或确保所有写操作只接受非简单请求。
- **工作量**：1 人日。**低风险可落地：是**（需与部署/证书确认）。

#### P1-07 动态 LINQ 的排序与过滤条件未做白名单校验
- **位置**：`src/api/FastFrame.Application/ExpandMethod.cs:39-52`（`OrderBy($"{name} {mode}")`，`name` 直接来自 `SortName`）；`src/api/FastFrame.Application/ExpandMethod.cs:149-225`（`DynamicExpressionParser.ParseLambda` 拼接 `Name`/`Compare`）；`PageList.cs:62`（`SortName` 默认 `Id`，无校验）；`ExpandMethod.cs:90-100`（`ExistsIsEnabled` 里算出的 `fields` 白名单**从未被使用**）。
- **影响**：客户端可提交任意属性名/表达式片段，至少造成可枚举字段探测与 500 错误（结合 P1-01 泄露堆栈）；对 `IQueryable` 的动态表达式在 EF 翻译层还有导航属性/方法调用等未预期访问面。虽非传统 SQL 注入（EF 参数化），但属于**表达式注入**。
- **建议**：用实体/DTO 的属性白名单校验 `SortName`，`Compare` 限制为固定枚举（`==`/`!=`/`like`/`in`），`Name` 必须是已知属性（复用已存在但未启用的 `fields`）；非法输入返回 400 而非 500。
- **工作量**：1 人日。**低风险可落地：是**（对合法前端请求无影响）。

#### P1-08 RSA 私钥随仓库与发布产物分发
- **位置**：`src/api/FastFrame.WebHost/privateKey.key`（git 跟踪）；`FastFrame.WebHost.csproj:96-101`（`CopyToOutputDirectory=PreserveNewest`）；`appsettings.json:23-26`。
- **影响**：任何能读仓库或发布包的人都能解密登录请求中的账号口令（`AccountController.cs:46-47`），登录加密形同虚设；私钥扩散后无法通过"删除文件"补救。
- **建议**：立即轮换密钥；私钥移出仓库（部署侧注入或密钥管理服务），`csproj` 不再复制；`rsaConfig` 改从安全配置读取。注意：仅移除文件不等于修复，必须轮换。
- **工作量**：1 人日（含部署改造）。**低风险可落地：是**（代码侧改动小，但需要运维配合）。

#### P1-09 匿名接口 `MakePassword` / `Get(count)` 可被滥用
- **位置**：`CommonController.cs:18`（类级匿名）、`27-31`（`Enumerable.Range(1, count)` 无上限）、`36-42`（哈希预言机）。
- **影响**：`count` 极大时单请求占用大量内存；`MakePassword` 提供无限次哈希计算，配合 P0-05 放大爆破效率，也可作为 CPU 消耗点。
- **建议**：移除 `MakePassword`（与 P0-05 一起）；`Get(count)` 限制 `1..100`；`ModuleStruts(typeName)` 校验类型必须在允许的模块清单内。
- **工作量**：0.5 人日。**低风险可落地：是**（前端若使用需同步调整）。

### 4.2 数据层与一致性

#### P1-10 ORM 提供程序切换（Pomelo → Oracle MySql.EntityFrameworkCore）但未重建迁移与快照
- **位置**：`src/api/FastFrame.Database/FastFrame.Database.csproj:26-28`；`src/api/FastFrame.WebHost/Program.cs:154-162`；`src/api/FastFrame.Database/Migrations/20231129162205_db_init_231130.cs`（全文 `MySql:*` 注解，为 Pomelo 产物）；`Migrations/DataBaseModelSnapshot.cs` 未变。
- **影响**：两个提供程序的类型映射、字符集/排序规则、`ServerVersion` 能力探测、迁移注解命名空间均不同。现有迁移在 Oracle 提供程序下可能无法正确应用或产生不同的 DDL；模型快照与实际模型可能漂移，后续任何 `migrations add` 都会生成巨大的、难以审阅的差异脚本。
- **建议**：先执行只读校验 `dotnet ef migrations has-pending-model-changes`；若报告漂移，需要一次**受控的基线重建**（在测试库验证 → 生成脚本 → 人工审阅 → 由用户在生产执行）。**本报告不生成迁移、不执行命令**，命令见第 7 节。
- **工作量**：2–3 人日（含测试库验证）。**低风险可落地：否**。

#### P1-11 应用启动时自动执行数据库迁移，且异常被吞掉
- **位置**：`src/api/FastFrame.WebHost/Privder/ApplicationInitialProvider.cs:45-52`（`Database.MigrateAsync()` 包在 try/catch 中只记录日志）。
- **影响**：违反"迁移由用户执行、需人工审阅"的团队约束；多实例滚动发布时并发迁移；迁移失败后应用继续启动，带着旧结构对外服务，产生难以定位的数据错误。
- **建议**：移除自动迁移，改为部署流水线步骤；启动时只做只读校验（如查询 schema 版本表并在不匹配时**快速失败**）。
- **工作量**：1 人日。**低风险可落地：是**（删除启动期行为，改为显式失败提示）。

#### P1-12 无并发控制，更新为全列覆盖（丢失更新）
- **位置**：`src/api/FastFrame.Entity/Public/IHaveConcurrencyCheck.cs:6`（注释写明"未实现"）；`src/api/FastFrame.Repository/BaseRepository.cs:93-110`（`entityEntry.State = Modified`）。
- **影响**：两人同时编辑同一单据，后提交者覆盖前者全部字段；工作流状态、审批结果也存在类似竞争。`IHaveConcurrencyCheck` 的存在会让人误以为有保护。
- **建议**：为需要并发的实体引入 `rowversion`/`ModifyTime` 并发令牌（`Property(...).IsConcurrencyToken()`），`UpdateAsync` 捕获 `DbUpdateConcurrencyException` 并返回 409；前端提示"数据已被他人修改"。
- **工作量**：3 人日（含迁移与前端提示）。**低风险可落地：否**（需要表结构变更）。

#### P1-13 多步写操作没有事务边界
- **位置**：`src/api/FastFrame.Application/Base/BaseService.cs:275`、`315`、`377`（`BeginTransactionAsync` 全部被注释）；`BaseService.cs:309-335`（删除循环内多次事件与仓储操作，最后一次提交）；`WorkFlowCenterService.cs:161-166`、`235-280`（先删未完成步骤再写新步骤/实例）。
- **影响**：任一步骤抛错或进程中断，会留下"流程实例已更新但步骤未写""部分单据已删除"的半完成状态；事件处理器在提交后抛错还会让调用方收到 500 但数据已落库（`BaseRepository.cs:124-133`）。
- **建议**：引入显式 `IUnitOfWork`（`BeginTransaction/Commit/Rollback`），把"一次业务动作 = 一个事务"作为服务层约定；`CommmitAsync` 的提交后事件改为异常隔离（记录日志不冒泡）。
- **工作量**：4–5 人日。**低风险可落地：否**（跨服务改造）。

#### P1-14 长文本列名被误设为 `nvarchar(max)`
- **位置**：`src/api/FastFrame.Database/BaseEntityMapping.cs:135-139`
```csharp
if (propertyBuilder.Metadata.GetMaxLength() >= 4000)
    propertyBuilder.HasColumnName("nvarchar(max)");   // 应为 HasColumnType
```
- **影响**：一旦有实体声明 `[StringLength(4000)]` 及以上，列名会变成字面量 `nvarchar(max)`；同一张表出现两个长文本列时列名冲突，模型构建直接失败。当前实体尚未触发（`Content` 属性未设上限），属于**潜伏缺陷**，未来新增富文本字段即爆。
- **建议**：改为 `propertyBuilder.HasColumnType("longtext")`（MySQL）或按提供程序选择类型；同时补一个单测覆盖该分支。
- **工作量**：0.5 人日 + 迁移（若已有表受影响）。**低风险可落地：是**（映射层修正，现有库不受影响）。

#### P1-15 软删除/租户过滤未下沉，`FindAsync` 形成旁路
- **位置**：`BaseEntityMapping.cs:60-65`（仅软删除用全局过滤器）；`BaseQueryable.cs:35-38`（租户过滤写在仓储里）；`BaseRepository.cs:118-122`（`FindAsync`）。
- **影响**：任何直接使用 `context.Set<T>()`/`FindAsync` 的代码都绕过软删除与租户约束；`repository.GetAsync` 还可能在变更跟踪器命中已删除实体。当前至少 `BaseService.UpdateAsync`、`WorkFlowCenterService` 两处受影响。
- **建议**：将租户过滤与软删除一起放进 `HasQueryFilter`（用 `IApplicationSession` 作用域参数），并禁止在业务代码中使用 `FindAsync`。
- **工作量**：2 人日（与 P0-03 合并实施更经济）。**低风险可落地：否**。

#### P1-16 索引策略：租户列无索引，低选择性列反而全量建索引
- **位置**：`BaseEntityMapping.cs:67-72`（`tenant_id` 索引整段被注释）；`BaseEntityMapping.cs:110-115`（所有 `*Id`、枚举、`bool` 自动建索引）；`BaseEntityMapping.cs:64`（`isdeleted` 单列索引）。
- **影响**：多租户查询在数据量上来后全表扫描；`bool`/枚举列索引选择性极低，写放大明显且优化器经常不选。
- **建议**：恢复 `tenant_id` 索引并考虑与常用过滤列组成联合索引；`bool`/`enum` 默认不建索引（改为显式声明）；为高频列表查询设计 `(tenant_id, isdeleted, create_time)` 类复合索引。**需要迁移，由用户执行**。
- **工作量**：1–2 人日（含执行计划验证）。**低风险可落地：否**（索引变更属数据库结构变更）。

#### P1-17 自动编号在并发下重复，树形编号分支条件写反
- **位置**：`src/api/FastFrame.Application/Base/AutoNumberService.cs:25`（`Dictionary` 缓存在 **Scoped** 服务上）；`AutoNumberService.cs:108-152`（读 `NumberRecord.Serial` 后自增并写回）；`AutoNumberService.cs:59-60`（`if (super_code.IsNullOrWhiteSpace()) typeName = $"{typeName}:{super_code}";`）。
- **影响**：`IService` 通过 `AddScoped` 注册（`Application/ServiceCollectionExtensions.cs:25-27`），每请求重新读库、并发请求读到同一 `Serial` → **单号重复**；`super_code` 判断写反，导致树形编号的独立序列永远不生效（`typeName` 变成 `X:`），不同父节点共用序列或串号。
- **建议**：条件改为 `if (!super_code.IsNullOrWhiteSpace())`；序列发号改为数据库原子自增（`UPDATE ... SET Serial=LAST_INSERT_ID(Serial+1)` + 查询）或 Redis `INCR` + 分布式锁；`NumberRecord` 加唯一约束（迁移）。
- **工作量**：2 人日。**低风险可落地：是**（不改表结构的前提下可用 Redis 锁 + 原子 INCR 落地；唯一约束需迁移）。

### 4.3 性能、容量与可靠性

#### P1-18 每个请求都做一次数据库令牌校验
- **位置**：`AppSessionInitMiddleware.cs:18-22`（每个请求调用 `InitAsync`）→ `AppSessionProvider.cs:113` → `IdentityManagerService.cs:140-146`（`AnyAsync` 查 `LoginLog`）。
- **影响**：所有 API 请求（含静态资源前的管线）都多一次 DB 往返；登录日志表随时间膨胀后成为热点。
- **建议**：token 校验结果放 Redis（含 `ExpireAt`），续期时同步刷新；仅在缓存未命中时查库。
- **工作量**：1 人日。**低风险可落地：是**。

#### P1-19 分页参数无上限
- **位置**：`PageList.cs:52`（`_pageSize < 0 ? 10 : _pageSize`，允许 0 与超大值）；`ExpandMethod.cs:22-37`（`Skip/Take` 直接使用）；`BaseService.cs:153-165`（`ViewModelListAsync` 同样无上限）。
- **影响**：`PageSize=100000` 可让单请求拉取整表，叠加导出接口形成内存放大；`Skip` 深翻页在大表上代价高。
- **建议**：`PageSize` 上限 200（可配置），`<=0` 归一为 10；深分页改用游标（`Id > lastId`）或限制最大页码。
- **工作量**：0.5 人日。**低风险可落地：是**（前端默认值均在 10–50，无破坏）。

#### P1-20 Excel 导出把整表读进内存
- **位置**：`FastFrame.Application/ExcelExport/ExcelExportProvider.cs:92-137`（循环分页直到取空 + EPPlus 全量 `GetAsByteArray()`）；`BaseController.cs:55-66`（导出复用列表分页，未限制总量）。
- **影响**：大数据量导出触发 OOM，且导出是同步阻塞请求，容易拖垮进程。
- **建议**：设置最大导出行数（如 5 万）并给出提示；或改为后台任务 + 生成文件 + 下载链接（复用现有 Hangfire 与资源服务）。
- **工作量**：2–3 人日（流式/异步方案）；仅加上限约 0.5 人日。**低风险可落地：部分**（加行数上限是低风险，流式改造不是）。

#### P1-21 `LockMethod` 未获锁时静默跳过方法体，返回"成功"
- **位置**：`FastFrame.Application/Aops/LockMethodAttribute.cs:52-88`（`lockHolder == null` 分支只写日志；随后 `context.ReturnValue = Task.CompletedTask`）。
- **影响**：并发场景下第二个请求会"什么都没做但拿到成功响应"；若方法返回 `Task<T>`，赋值 `Task.CompletedTask` 还会造成类型不匹配异常。属于静默数据丢失。
- **建议**：未获锁时抛出 `MsgException("操作进行中，请稍后重试")`；不要重写 `ReturnValue`，除非能构造正确类型。
- **工作量**：0.5 人日。**低风险可落地：是**。

#### P1-22 分片上传合并时的无限等待锁
- **位置**：`ResourceMiddleware.cs:257-263`（`while (true)` 循环获取锁，无超时/取消）；`FastFrame.WebHost/Privder/LockFacatoryProvider.cs:17-23`（未指定租约/过期）。
- **影响**：锁被长时间占用时请求线程无限自旋；进程崩溃后若锁无过期策略可能长期残留。
- **建议**：改为有界重试（例如 30 次 × 200ms）+ `CancellationToken`；显式设置锁租约（如 30s），并在合并完成后释放。
- **工作量**：0.5 人日。**低风险可落地：是**。

#### P1-23 全局用正则重写所有 SQL
- **位置**：`FastFrame.Database/FmtCommandInterceptor.cs:42-51`（对每条命令执行 `regex.Replace`），正则定义在 `53-58`。
- **影响**：所有查询（含 `ExecuteSqlRaw`）都被改写，规则一旦与 EF 生成形态不一致就会静默产出错误 SQL；正则无超时；参数化形式被替换为 `CONCAT` 后，`%`/`_` 未转义（通配符注入，影响结果集而非执行任意 SQL）。
- **建议**：升级到 EF Core 10 后先确认该 workaround 是否仍必要（Oracle 提供程序的 `Contains` 翻译已变化）；如必要，改为 `IQueryExpressionInterceptor` 或在仓储层用 `EF.Functions.Like` 显式表达；为正则加 `matchTimeout`。
- **工作量**：1–2 人日（含回归）。**低风险可落地：否**（影响全部查询语义）。

### 4.4 前端

#### P1-24 缺少 SPA 回退路由，深链刷新 404
- **位置**：`Program.cs:308-312`（`UseDefaultFiles` + `UseStaticFiles`，无 `MapFallbackToFile("index.html")`）；`src/admin/vue-admin/src/router/index.js:213-215`（`createWebHistory`）。
- **影响**：用户刷新 `/Basis/User` 或直接打开分享链接会命中后端 404，而不是前端路由；这是升级到 History 模式后最常见的线上问题。
- **建议**：在 `MapControllers` 之后加 `app.MapFallbackToFile("index.html")`（并排除 `/api`、`/hub`、`/files` 前缀）。
- **工作量**：0.5 人日。**低风险可落地：是**。

#### P1-25 通知/消息/富文本存在存储型 XSS
- **位置**：`src/admin/vue-admin/src/views/Index/MessageList.vue:21-22`（`v-html` 渲染 `item.title/subtitle`）；`src/admin/vue-admin/src/views/Index/NotificationList.vue:21`；`src/admin/vue-admin/src/views/Index/NotifyCenter.js:14`（`innerHTML: this.content`）；`src/admin/vue-admin/src/components/Inputs/RichInput.vue:10`；`src/admin/vue-admin/src/components/Message/Confirm.vue:10`、`Alert.vue:12`。
- **影响**：通知标题/内容、聊天消息、富文本均由用户或外部流程写入，后端未见任何 HTML 清洗（未发现 sanitize 相关代码）。攻击者可投递含 `<img onerror>` 的通知，在他人会话中执行脚本，进而调用同源 API（Cookie 认证，脚本可直接发请求）。
- **建议**：渲染前统一走 DOMPurify（白名单标签/属性）；或后端入库时清洗（更稳妥，需兼顾历史数据）；`Confirm/Alert` 若只需文本，改为文本插值。
- **工作量**：1–2 人日。**低风险可落地：是**（引入清洗库，不改接口）。

#### P1-26 前端包体：全量注册组件 + 双图标字体 + 无分包
- **位置**：`src/admin/vue-admin/src/plugins/vuetify.js:2-3`（`import * as components from 'vuetify/components'` 并全量注册）；`src/admin/vue-admin/src/main.js:12-14`（同时引入 `@mdi/font` 与 `material-design-icons-iconfont`）；`vite.config.js:38-40`（仅设 `outDir`/`assetsDir`/`chunkSizeWarningLimit: 4096`，无 `manualChunks`）；`public/libs` 2.9MB；`index.html:8`（额外的 Font Awesome 4.7）。
- **影响**：全量注册使 Vuetify 无法 tree-shaking，首屏 JS/CSS 与三类图标字体叠加，移动端首屏显著变慢；`chunkSizeWarningLimit` 把告警阈值抬到 4MB，等于屏蔽了体积问题。
- **建议**：改为按需引入（`vite-plugin-vuetify` 的 `autoImport`）或显式导入使用到的组件；只保留一套图标方案；`build.rollupOptions.output.manualChunks` 拆分 vendor（vue/vuetify/logicflow）；恢复默认告警阈值并把预算写进 CI。
- **工作量**：2 人日（含回归各页面组件）。**低风险可落地：是**（不改业务逻辑，但需逐页回归）。

#### P1-27 关键前端依赖过旧
- **位置**：`package.json:16-17`（`@microsoft/signalr ^3.1.28`、`axios ^0.19.2`）。
- **影响**：axios 0.19 已停止维护，存在已知安全问题与 XHR 适配缺陷；SignalR 3.1 客户端与 .NET 11 服务端虽通常协议兼容，但缺少自动重连/更好的错误语义，且不再接收修复。
- **建议**：axios 升到 1.x（注意 `transformRequest`/错误对象差异），SignalR 升到 8/9.x 并使用 `withAutomaticReconnect()`。
- **工作量**：1–2 人日（需回归请求封装与 Hub 逻辑）。**低风险可落地：否**（存在不兼容变更）。

### 4.5 工程质量

#### P1-28 测试覆盖极低且不可在 CI 运行
- **位置**：`src/api/FastFrame.Test`（10 个文件、13 个 `[TestMethod]`）；`FastFrame.Test.csproj` 引用真实 MySQL 连接配置。
- **影响**：认证、权限、租户、工作流这些高风险区域零回归保护；本次升级（框架大版本 + 提供程序切换）没有测试兜底。
- **建议**：至少补齐"登录/权限判定/租户过滤/工作流流转/自动编号并发"五组集成测试；用 Testcontainers 或 SQLite/内存提供程序隔离环境；接入 CI。
- **工作量**：5 人日（首版）。**低风险可落地：否**（新增工程能力）。

#### P1-29 预览版平台与陈旧/受限关键依赖
- **位置**：全部 `*.csproj`（`net11.0` + `LangVersion preview` + `EnablePreviewFeatures`）；`FastFrame.Infrastructure.csproj:24-25`（`AspectCore` 2.4.0）；`FastFrame.WebHost.csproj:46`（`HangFire.Redis.StackExchange 1.9.4-beta`）；`FastFrame.Infrastructure.csproj:30`（`EPPlus 7.0.1`）。
- **影响**：预览语言特性与预览运行时不适合作为商业交付基线；AspectCore 长期未更新，动态代理在 .NET 11 上的兼容性缺乏保证（AOP 一旦失效，锁与缓存语义静默丢失）；Hangfire Redis 集成使用 beta 版；EPPlus 5+ 为 Polyform 非商业许可，商业分发需购买授权。
- **建议**：确认 .NET 11 是否为已发布稳定版并去掉 `preview` 语言版本；评估用 `DispatchProxy`/`Castle.Core` 或源生成器替换 AspectCore；Hangfire Redis 换稳定版；就 EPPlus 许可与法务确认，或换 ClosedXML/OpenXML SDK。
- **工作量**：3–5 人日（评估 + 替换 + 回归）。**低风险可落地：否**。

---

## 5. P2 问题

| 编号 | 位置 | 问题 | 建议 | 工作量 |
| --- | --- | --- | --- | --- |
| P2-01 | `WebHost/Middleware/PermissionMiddleware.cs:26-29` | `#if RELEASE` 常量在项目中从未定义（`grep` 仅此一处），该分支永不编译；管理员豁免实际不生效，与代码意图相反 | 删除条件编译，改为显式 `if (currUser?.IsAdmin == true) return next();` 并写清策略 | 0.25d |
| P2-02 | `Program.cs:330-333` | 调试端点 `MapGet("/a/b/{c}")` 保留在生产；`c` 过大时 `Enumerable.Range` 放大内存 | 删除 | 0.1d |
| P2-03 | `Application/Aops/AutoCacheInterceptor.cs:82-84` + `Application/Basis/Resource/ResourceService.cs:46` | 特性名为"自动缓存"，实现只有 `await next()`，属误导 | 删除特性标注与空实现，或在拦截器内实现缓存 | 0.5d |
| P2-04 | `Program.cs:191-195` | `ConfigureDynamicProxy` 配置块为空（拦截器注册被注释），AOP 依赖隐式特性发现 | 显式声明拦截器来源，避免"以为注册了其实没注册" | 0.25d |
| P2-05 | `Entity/Basis/User.cs:33` | `Password` 长度 50，无法容纳 PBKDF2/Argon2 哈希 | 与 P0-05 一并扩到 ≥100（迁移） | 0.1d |
| P2-06 | `Repository/BaseRepository.cs:81-88` | `DeleteAsync(string id)` 未判空，实体不存在时 `context.Entry(null)` 抛异常 | 判空后返回/抛 `NotFoundException` | 0.1d |
| P2-07 | `Repository/BaseRepository.cs:124-133` | 提交后事件异常会冒泡到调用方，造成"报错但已落库" | 事件异常记录日志不冒泡 | 0.5d |
| P2-08 | `Program.cs:74-78` | `CookiePolicyOptions`（`SameSite=None`、`CheckConsentNeeded=true`）配置后从未 `UseCookiePolicy`，属危险死配置 | 删除，或启用并重新评估（启用后会导致未同意 Cookie 的用户无法登录） | 0.25d |
| P2-09 | `Program.cs:66` + `Program.cs:71` | 启动时重复 `AddJsonFile("appsettings.json")`；连接串名 `Local_Mysql` 硬编码，多环境只能靠同名覆盖 | 用 `IConfiguration.GetConnectionString("Default")`，环境差异交给 `appsettings.{Env}.json` | 0.25d |
| P2-10 | `appsettings.json:32-50` | `ReverseProxy` 段存在但 YARP 包被注释，配置无消费者 | 删除或恢复 YARP | 0.1d |
| P2-11 | `FastFrame.Application/Basis/Permission/PermissionService.cs:43-45` | `currUser` 可能为 null 时直接取 `.IsAdmin`，NRE | 判空后返回 false | 0.1d |
| P2-12 | `FastFrame.WebHost/Controllers/CommonController.cs:83-98` | `#if DEBUG` 下的 `TestLock`/`TestPaginationFromJson` 均标 `[AllowAnonymous]`，Debug 部署即暴露 | 移除或加环境判断 | 0.2d |
| P2-13 | `FastFrame.Application/Account/AccountService.cs:22-27` | 账号不存在时 `user` 为 null，仍调用 `user.VerificationPassword` → NRE；`TryGenerateIdentity` 在 `userId=null` 时返回失败记录但流程继续 | 显式返回"账号或密码错误"，不区分账号是否存在 | 0.25d |
| P2-14 | `FastFrame.Application/Account/AccountService.cs:75-81` | `input.Password != user.Password` 比较的是明文与哈希，条件恒真，等于每次保存都重置口令并踢下线 | 区分"是否修改密码"的显式入参或独立接口 | 0.5d |
| P2-15 | `FastFrame.WebHost/Controllers/AccountController.cs:104-146` | 滑动验证码的 `width/height` 来自查询参数且无上限，可被用于图片生成型 DoS | 限制 100–600 并做整数范围校验 | 0.2d |
| P2-16 | `Program.cs:147-148`、`320` | Session 使用进程内存储；多实例部署时验证码校验随机失败 | 启用 Redis 分布式缓存作为 Session 存储 | 0.5d |
| P2-17 | `src/api/FastFrame.SourceGenerator`（未被引用） | netstandard2.0 + Roslyn 3.9 的死项目，与新 SDK 不匹配 | 删除或纳入构建并升级 Roslyn | 0.25d |
| P2-18 | `FastFrame.Application/Basis/ApiRequestLog/ApiRequestLogService.cs:38-55` | `while(true)` 消费循环在持续写入时可能长期不退出；空队列时 `continue` 造成无谓往返 | 改为批量出队 + 单次处理上限 + 空即退出 | 0.5d |
| P2-19 | `FastFrame.WebHost/Middleware/InvodeTimeMiddleware.cs:53-56` | 每个请求（含静态资源）都写一条 Redis 记录，写放大明显 | 仅记录 `/api` 前缀，或采样 | 0.25d |
| P2-20 | `src/admin/vue-admin/src/httpClient/index.js:31-43` | 所有 GET 追加 `v=timestamp`，彻底禁用缓存，日志与带宽翻倍 | 仅对需要强刷新的接口使用，或改为 `Cache-Control` 协商 | 0.25d |
| P2-21 | `src/admin/vue-admin/src/httpClient/index.js:7`、`79-86` | 全局 POST `Content-Type` 设为 form-urlencoded，与 `[FromBody]` JSON 契约不一致；400 时读取 `data.Message`，而 `[ApiController]` 默认返回 `ProblemDetails`，前端会显示 undefined | 统一为 JSON；为 `InvalidModelStateResponseFactory` 配置项目统一错误体 | 0.5d |
| P2-22 | `src/admin/vue-admin/src/store/index.js:360-372`、`378-383` | 权限加载用 20×100ms 轮询，站点名 getter 在未就绪时 `sleep(1000)`，路由守卫因此最多阻塞 1s，且权限未就绪会误跳 405 | 用 Promise 单例等待权限加载完成；站点信息随首屏接口一次返回 | 0.5d |
| P2-23 | `src/admin/vue-admin/src/components/Table/DataTable.vue:171-179`、`198-205` | `update:options` 回调内修改 `page`（自身是 `v-model:page`）可能引发重复请求/循环；`handleRowClick` 写入未声明的 `currentRow` | 用 `nextTick` + 守卫避免回写；删除无效方法或在 `data` 中声明 | 0.5d |
| P2-24 | `src/admin/vue-admin/src/components/Inputs/SearchInput copy.vue`；`src/admin/vue-admin/src/router/index.js:74-102`；`index.html:6`；`vetur.config.js` | 仓库内提交了 "copy" 副本文件；`/about`、`/icons`、`/map` 演示页进入生产路由；标题仍是"xxx企业模块化开发模板"；Vetur 配置残留（Vue 3 应用 Volar） | 删除副本与演示路由；替换标题；删除 Vetur 配置 | 0.5d |
| P2-25 | `global.json`（补丁新增） | 固定 `sdk.version = 11.0.101` + `rollForward = latestFeature`，开发机/CI 必须是 11.0.1xx 特性带，否则还原失败且报错信息不直观 | 在 README 与流水线镜像中固定同一 SDK；或放宽 `rollForward` 并在 CI 显式安装 | 0.1d |

---

## 6. 专项深评

### 6.1 数据层与迁移策略

**做得好的地方**
- 映射集中在 `BaseEntityMapping<T>`，实体零 EF 依赖，`Entity` 项目纯净。
- `Id` 使用 Base36（时间戳 + 服务器 + 随机）而非自增，天然避免遍历；`IdGenerate.cs:9-17`。
- 软删除用全局查询过滤器（`BaseEntityMapping.cs:60-65`），方向正确。

**必须解决的问题**
1. 提供程序切换未验证（P1-10）——这是当前**最高技术风险**项，且会阻塞所有后续迁移。
2. `HasColumnName("nvarchar(max)")` 误用（P1-14）。
3. 租户过滤不在一处（P0-03 / P1-15），导致"有的入口过滤、有的入口不过滤"，这是最危险的一类不一致。
4. 索引策略与查询模式不匹配（P1-16）。
5. 无并发令牌（P1-12）。
6. 迁移历史只有一个 2023 年的初始迁移，模型已明显演进（`Column("tenant_id")`、`Discriminator` 等），说明历史上依赖 `MigrateAsync` + 手改库；重建基线时需特别小心。

**迁移纪律（与团队规则一致）**
- 只改实体、`DbContext`、映射；不生成/修改迁移文件；不执行 EF 命令；交付可复制的命令给用户执行（见第 7 节）。

### 6.2 API 设计

**优点**：`[ApiController]` + 特性路由 `api/[controller]/[action]` 一致；HTTP 状态码语义基本正确（401/403/404/400/500）；错误体结构统一为 `{Message, Code, log_id}`；Swagger 按命名空间分组（`Program.cs:201-275`）。

**问题**
1. 成功返回裸 DTO、失败返回 `{Message, Code}` 信封，没有统一 envelope；前端只能按状态码分支（可接受，但需在文档中固化）。
2. `[ApiController]` 的自动模型校验返回 `ValidationProblemDetails`，与自家错误体不一致（P2-21）。
3. 列表参数通过 `?qs={JSON}` 传递（`BaseController.cs:44-47`），筛选条件进 URL：长度受限、进访问日志、难以做服务端校验（与 P1-07 相关）。
4. 无 API 版本化（`/api/v1/...`）；`DefaultController`、`CommonController` 这类"工具接口"与业务接口混在同一命名空间。
5. 权限标注覆盖不均：22 个控制器中 7 个没有 `[Permission]`（`AccountController`、`CommonController`、`ChatController`、`FriendController`、`WorkFlowCenterController`、`ApiRequestLogController`、`DefaultController`）。其中工作流中心的授权依赖服务内部判断，尚可；`Chat/Friend` 则完全没有模块级权限（P1 级隐患，建议补 `[Permission]`）。
6. 缺少请求大小/频率限制（与 P0-02 同源）。

### 6.3 前端（Vue 3 / Vuetify 4 / Vite）

**升级质量**：兼容层 `utils/render.js` 设计合理（含 `value→modelValue`、`text→variant`、`dense→compact` 映射），使 65 个 `.vue` 能在 Vue 3 下运行；`router` 用 `import.meta.glob` 替代模板字符串动态 import，是正确的 Vite 写法。

**遗留问题**
1. 103 处 Vue 2 风格 render 数据对象仍依赖兼容层（`domProps`/`props:`/`on:`），长期是维护负担；建议逐步改为 SFC 模板或原生 `h()` 写法。
2. `Utils` 里的 `lock()` 用 `sleep(100)` 忙等（`utils/index.js:84-94`），与后端 `while(true)` 锁形成同构问题。
3. 状态管理仍是 Vuex 4 + Options API，`store` 与 `router`、`httpClient` 形成循环依赖（`store/index.js:3-8` ↔ `router/index.js:4`）。
4. Vuetify 4 使用不规范处：全量注册（P1-26）、`vuetify2-compat.css` 与 `.v-data-footer__select` 等 Vuetify 2 选择器残留（`DataTable.vue:211-233`）、`plugins/vuetify.js` 只定义 `light` 主题但 `main.js:33-40` 尝试改 `dark` 主题。
5. 页面级重复：`views/Flow/Design/FlowDesign.vue` 635 行、`FlowNode.vue` 576 行、`FlowNodeAttrs.vue` 497 行，流程设计器三个大组件没有拆分组合式逻辑；`views/About.vue` 561 行属演示页。
6. `views/Basis/Meidia/List.vue` 496 行，媒体列表的分片上传/预览逻辑与通用 `ListPageCore` 重复。
7. 前端权限只做"菜单与路由级"提示，真正的数据权限完全靠后端；当前后端存在 P0-01/P0-03，所以前端权限判断不具备安全意义（这一点需在团队内明确）。

### 6.4 代码生成器（模板与 partial 边界）

**边界评价：清晰，符合预期**

- 后端：`*.template.cs` 由生成器全量覆盖（`Build/Base/BaseCShapeCodeBuilder.cs:15` `Forcibly => true`），手工逻辑放同目录同名 `partial` 文件（如 `OaLeaveService.cs` 覆盖 `AddAsync`），`partial class` 拆分正确。
- 前端：生成的 `.vue` 页面 `Forcibly => false`（`Build/Base/BaseJsCodeBuilder.cs:7`），不会覆盖用户改过的页面，这个取舍是对的。
- 本次补丁同时修正了生成器与生成产物：`DtoBuilder.cs` 新增"区间属性与实体属性重名时跳过"的逻辑，并删除 `OaLeaveDto.template.cs` 中重复的 `Days` 成员（17 行）。这属于**正确的双向修复**；但要注意 `.template.cs` 是生成物，应以重新运行生成器为准，避免"手改产物 + 改了生成器"两条路走偏。
- 路径拼接改为 `Path.Combine` 后，Linux 下可运行，这是本次补丁最有价值的改动之一。

**问题**
1. `Program.cs:13` `rootPath = new DirectoryInfo("../../../../").FullName` 依赖当前工作目录；`dotnet run --project` 与直接运行产物会写到不同位置（P2 级，但会造成"生成了但没在预期目录"的困惑）。
2. `Main` 是交互式 `Console.ReadLine()` 菜单，无法在 CI/批量场景使用；建议支持命令行参数 `--type=`。
3. 生成 DTO 时只排除 `[Exclude]`（`DtoBuilder.cs:91-92`），`Password` 未标 `[Exclude]` 因此进入 DTO（P1-03 的根因在实体标注，而非生成器）。
4. 生成的 `DefaultQueryable` 对每个 `*_Id` 字段做一次 `LEFT JOIN` 取显示名（`OaLeaveService.template.cs:20-50`）。字段多的实体列表查询会变成多表连接，随字段增长线性恶化；建议改为"主表分页后再批量补显示名"（两次查询）。
5. 生成器没有为"自定义查询/校验"生成扩展点注释或 partial 钩子清单，新人容易直接改 `.template.cs`。

### 6.5 安全与性能清单（对照任务要求逐项）

| 检查项 | 结论 | 关键位置 |
| --- | --- | --- |
| 密钥与配置 | 私钥入库、连接串明文模板、无环境隔离 | P1-08、P2-09 |
| 越权（水平/垂直） | 身份可伪造、租户可伪造、按 ID 更新绕过租户 | P0-01、P0-03 |
| 注入 | 无传统 SQL 拼接注入；存在动态 LINQ 表达式注入面 | P1-07、P1-23 |
| XSS | 前端多处 `v-html`/`innerHTML`，后端无清洗 | P1-25 |
| CSRF | 无 Antiforgery，依赖 SameSite 默认值；token 可走 Query | P1-05、P1-06 |
| 上传 | 无鉴权、无限制、可路径穿越、公开可读 | P0-02 |
| 日志脱敏 | 开启敏感数据日志、堆栈回传、日志含请求参数 | P1-01、P1-02 |
| N+1 | 列表出口已批量（`OnGetListing` 批量取文件/流程信息）；但工作流逐条循环查库 | `BaseService.cs:68-99` 良好；`WorkFlowCenterService.cs:78-107` 逐单查询 |
| 分页 | 无上限 | P1-19 |
| 缓存 | 有 Redis，但无异常兜底、`AutoCache` 空实现、租户配置永不过期 | P2-03、`ApplicationInitialProvider.cs:59-60` |
| SignalR | 匿名连接 + 可伪造消息 | P1-04 |
| Hangfire | Dashboard 无授权 + 作业面板暴露 | P0-04 |
| 异步 | 无 sync-over-async，无 `async void` | 健康 |

---

## 7. 需要由用户执行的 EF 迁移命令（本报告未执行）

> 按团队约束：不生成/修改 `Migrations/**`，不执行迁移命令，不交付裸 SQL。以下命令供在完成代码修改后由用户执行。

```bash
# 0) 前置：确认工具版本与项目路径
dotnet ef --version

# 1) 只读校验：当前模型与快照是否存在漂移（升级提供程序后必做）
dotnet ef migrations has-pending-model-changes \
  --project src/api/FastFrame.Database \
  --startup-project src/api/FastFrame.WebHost \
  --context FastFrame.Database.DataBase

# 2) 在完成 P0-05 / P1-12 / P1-16 等实体与映射修改后，新增迁移（命名自定）
dotnet ef migrations add ReviewFixes_Concurrency_Index_Password \
  --project src/api/FastFrame.Database \
  --startup-project src/api/FastFrame.WebHost \
  --context FastFrame.Database.DataBase \
  --output-dir Migrations

# 3) 生成可人工审阅的幂等脚本（先审阅，再决定是否在目标库执行）
dotnet ef migrations script --idempotent \
  --project src/api/FastFrame.Database \
  --startup-project src/api/FastFrame.WebHost \
  --context FastFrame.Database.DataBase \
  -o ./artifacts/review-fixes.sql
```

注意事项：
- 第 1 步若报"存在未纳入迁移的模型变更"，说明提供程序切换后快照已漂移，**不要直接 `database update`**；需在测试库验证一次受控基线重建。
- 第 2/3 步涉及口令列长度、并发令牌、索引，均属结构变更，必须在测试库验证执行计划与回滚方案。
- 生成后请人工检查 `Up()` 中是否出现列名 `nvarchar(max)`（P1-14 的残留影响）。

---

## 8. 建议的落地分批（按依赖关系，不含日历工期）

| 批次 | 内容 | 关联条目 | 累计工作量 |
| --- | --- | --- | --- |
| A 发布阻断 | 会话签名/服务端会话、上传下载鉴权与限制、租户来源收敛、Hangfire 授权、口令哈希方案 | P0-01 ~ P0-05 | 12–18 人日 |
| B 安全加固 | 异常与日志脱敏、DTO 字段裁剪、SignalR 鉴权、Cookie/HTTPS/安全头、动态 LINQ 白名单、私钥外移 | P1-01 ~ P1-09 | 6–9 人日 |
| C 数据一致性 | 提供程序与迁移验证、事务边界、并发令牌、过滤下沉、索引 | P1-10 ~ P1-17 | 12–16 人日 |
| D 性能与容量 | 令牌缓存、分页上限、导出上限、锁与 SQL 重写治理 | P1-18 ~ P1-23 | 5–8 人日 |
| E 前端 | SPA 回退、XSS 清洗、包体与分包、依赖升级、交互细节 | P1-24 ~ P1-27、P2-20 ~ P2-24 | 6–9 人日 |
| F 工程化 | 测试体系与 CI、平台版本与许可评估、死代码清理 | P1-28、P1-29、P2-* | 8–12 人日 |

依赖关系：**C 必须晚于 A 中的 P0-03**（租户模型统一后再做过滤下沉与索引，否则要改两次迁移）；**B 中的 P1-03 与 A 中的 P0-05 一起做**（DTO 裁剪要先于哈希迁移，避免迁移期间继续泄漏）。

---

## 9. 附录

### 9.1 本次评审确认的"健康项"（避免团队重复排查）

- 无循环项目依赖；`Entity` 零第三方依赖。
- 无 `async void`、无 `.Result`/`.Wait()` 阻塞调用。
- 工作流审批环节校验了当前节点可审批人（`WorkFlowCenterService.cs:334-339`）。
- 列表出口的附件/流程信息为批量查询，未出现明显 N+1（`BaseService.cs:68-99`）。
- 登录失败次数锁定有效（`IdentityManagerService.cs:30-45`），滑动验证码每个验证值一次性使用（`AccountController.cs:153-176`）。
- 生成器 `template/partial` 边界清晰，前端生成物不被覆盖。
- `Path.Combine` 改造后跨平台路径正确。

### 9.2 未覆盖 / 建议后续补充

- 未做运行时验证：建议在可编译环境执行 `dotnet build`、`npm run build`、`dotnet test`，并对 P0 项编写可复现的验证脚本。
- 未评估数据库端实际执行计划与慢查询（需连接测试库）。
- 未审计 `public/libs` 第三方脚本版本与许可证。
- 未对消息队列/事件总线的投递可靠性（至少一次/至多一次）做深入验证。
- 未逐一审阅 `Chat`/`Notify`/`Meidia` 等业务服务的细粒度数据权限。
