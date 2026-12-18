# FastFrame 升级后低风险优化实施计划（P0/P1 共 21 条 + P1-20 子项）

| 项目 | 内容 |
| --- | --- |
| 目标 | 将评审报告中用户已确认的 21 条低风险项（外加 P1-20「导出行数上限」子项），拆成可在**同一工作区逐批落地**的实施批次 |
| 代码基线 | `acb2db2c` + `/trae/shared/agv2_30d9d66d0ca2082176b9dca4deedfe496a1b24ce/fastframe-upgrade/final-upgrade.patch`（121 文件，未提交的工作区改动） |
| 当前工作区 | `/workspace/FastFrame-kpo827zw`，分支 `trae/agent-86c923fb0dc4bf10`，补丁已应用、未提交 |
| 评审依据 | `/trae/shared/agv2_30d9d66d0ca2082176b9dca4deedfe496a1b24ce/review-output/fastframe-review.md`（627 行） |
| 计划范围 | 只做代码级、可离线验证的局部加固；**不含**会话签名/租户来源收敛/事务边界/依赖大版本升级等方案级改造 |
| 未验证声明 | 本次计划编制环境**没有 .NET SDK**（`dotnet: command not found`），未执行任何构建、测试、EF 命令或数据库操作；文中所有「预期结果」均来自用户提供的基线，不是本次实测 |

---

## 0. 基线（用于判定「无新增失败」）

### 0.1 构建 / 测试基线（用户提供，本环境无法复跑）

| 门禁 | 基线结论 |
| --- | --- |
| 后端 `Debug` 构建 | 0 错误 0 警告 |
| 后端 `Release` 构建 | 0 错误 0 警告 |
| 前端 `npm install` / `build` / `lint` | 全部通过 |
| MSTest | 共 17 例：通过 8，失败 9（见下表，**必须逐批保持一致**） |

固定失败的 9 例（按用例全名比对，不允许新增、不允许"顺手修"）：

| # | 失败用例 | 既有原因（不要在本计划内修） |
| --- | --- | --- |
| 1 | `AccountTest.TestRegist`（DataRow `test1`） | 测试宿主未注册 `IOptionsMonitor<IdentityConfig>` |
| 2 | `AccountTest.TestRegist`（DataRow `test2`） | 同上 |
| 3-6 | `UserServiceTest.TestCRUD`（4 个 DataRow） | 同上 |
| 7 | `Test_IdGenerate.Test_NewLongId` | 百万并发取号存在重复 |
| 8 | `Test_T4Help.Test_GetClassSummary` | 硬编码 Windows 路径 |
| 9 | `Test_UserPassword.Test_VerificationPassword` | DataRow 参数不匹配 |

### 0.2 环境基线

- 无 MySQL、无 Docker → 任何依赖数据库/Redis 的接口级验证与运行时验证**在本环境不可执行**，本计划将其统一标注为【需环境】。
- 前端 `node_modules` 未安装，`dist` 不存在；npm 22.23.4 / 10.9.9 可用，registry 可达。
- 后端 SDK 缺失 → 后端门禁必须在具备 .NET 11 SDK 的开发环境执行。

### 0.3 本计划核对代码后发现的三个「必须先决」事实

1. `src/api/FastFrame.Entity/Basis/User.cs:38-39` 的 `EncryptionKey` **已经带 `[Exclude]`**，`UserDto` 里根本没有该字段；P1-03 的真实暴露面只有 `Password`。
2. `src/api/FastFrame.Test/AccountTest.cs` 使用 `new UserDto { Password = ... }` 构造入参 → **P1-03 不能删除 `UserDto.Password` 字段，也不能给实体 `Password` 加 `[Exclude]`**（一旦加就要重跑代码生成器，且 `UserService.OnBeforeUpdate` 依赖 `after.Password`，会直接编译失败）。只能做「出口置空」+ 必要的防回归守卫。
3. `src/admin/vue-admin/src/utils/render.js:147-171` 通过 `resolveComponent('v-xxx')` 解析**字符串组件名**，评审统计全仓 103 处 Vue2 风格 render 数据对象依赖它 → **P1-26 不能移除 `plugins/vuetify.js` 的全量组件注册**，否则大量页面会静默渲染失败。P1-26 必须缩范围。
4. `appsettings.json:16` 的 `ResourceOption:FileSizeLimit` 是**死配置**：`ResourceOption` 类（`ResourceMiddleware.cs:358-392`）根本没有该属性，全仓除 appsettings 外 0 处引用。P0-02 要"真正启用大小限制"，必须先在 B1 补上 `FileSizeLimit` / `MaxRequestBodySize` 两个属性，B2 才有东西可读。

---

## 1. 全局约束（所有批次共用）

### 1.1 明确禁止（违反任一项即打回）

1. **不改 `src/api/FastFrame.Database/Migrations/**`**：不新增、不修改、不删除任何迁移文件与 `DataBaseModelSnapshot.cs`。
2. **不执行 EF 命令**：`dotnet ef migrations add/database update/has-pending-model-changes/script` 一律不跑；**不执行任何 DDL/DML**。
3. **不动构建与依赖产物**：`bin/`、`obj/`、`node_modules/`、`dist/`、`public/libs/`、`wwwroot/lib/` 不手工修改、不纳入补丁。
4. **不推送远端、不建 PR**：只允许本地分支 + 本地提交；`git push`/`gh pr create` 禁止。
5. **不引入方案级重构**：会话签名/服务端会话、租户来源收敛、EF 全局过滤器、事务边界/`IUnitOfWork`、并发令牌/`rowversion`、ORM 提供程序与迁移基线重建、前端依赖大版本升级（axios 0.19→1.x、signalr 3.1→8.x）、AOP 容器替换 —— **全部不在本计划范围**。
6. **不修改 `*.template.cs` 生成逻辑，不重跑 `FastFrame.CodeGenerate`**（会引发大量非预期 diff，且会改变 P1-03 的边界）。
7. **不给被测服务新增构造依赖**：测试宿主 `src/api/FastFrame.Test/Base/BaseServiceTest.cs` 只注册 `DbContext / IApplicationSession(CurrentUserProvider) / IEventBus / AddServices / AddRepository`。给 `IdentityManagerService`、`UserService` 等已有测试覆盖的服务新增构造参数，会把「已有失败」变成「更多失败」，直接破坏基线。
8. **P1-08 只做方案边界说明**：不复制、不打印、不提交任何私钥内容；不把 `privateKey.key` / 测试类里的密钥常量写进计划、日志、补丁说明。
9. **不新增/不修改测试用例**（保持 17 例基线可对比）。若确实需要新增，必须先与项目经理确认，并把新增用例数单独记录。

### 1.2 允许的工程习惯

- 每批一个本地提交，提交信息格式：`fix(batch-N): <批次标题> [P1-xx,P1-xx]`。
- 每批结束必须让 `FastFrame.sln` 在 Debug 与 Release 下均可构建（批次内不允许留下编译失败状态）。
- 新增配置键一律"读取端有默认值 + `appsettings.json` 有键"；不允许只写读取端不留配置项。

---

## 2. 批次总览

| 批次 | 标题 | 包含条目 | 主要文件 | 批次内条目规模 | 依赖 |
| --- | --- | --- | --- | --- | --- |
| B1 | 组合根、响应头与配置面 | P1-01、P1-02、P1-06、P1-08、P0-04、P1-24、P0-02（仅 Program.cs + appsettings 部分） | `Program.cs`、`ExceptionMiddleware.cs`、`appsettings.json`、`appsettings.Development.json`、`log4net.config`、`FastFrame.WebHost.csproj`、`RSAProvider.cs`、新增 `HangfireDashboardAuthorizationFilter.cs` | 7 处改动，均为局部替换/新增 | 无（必须最先做） |
| B2 | 资源中间件鉴权与容量 | P0-02（中间件与路径部分）、P1-22 | `ResourceMiddleware.cs`、`LocalResourceProvider.cs` | 2 条，集中在 2 个文件 | **依赖 B1**（读取 B1 新增的 `ResourceOption:MaxRequestBodySize`，且 `Program.cs` 已改完避免同文件冲突） |
| B3 | 会话票据与 Hub 信任面 | P1-05、P1-18、P1-04 | `AppSessionProvider.cs`、`MessageHub.cs` | 3 条，2 个文件 | 可与 B2 并行（无文件重叠）；单人串行时按序 |
| B4 | 查询、分页与导出边界 | P1-07、P1-19、P1-20（导出行数上限子项） | `ExpandMethod.cs`、`PageList.cs`、`BaseService.cs`、`ExcelExportProvider.cs`、`BaseController.cs` | 3 条，5 个文件 | 独立 |
| B5 | 启动流程、映射与并发语义 | P1-11、P1-14、P1-17、P1-21 | `ApplicationInitialProvider.cs`、`BaseEntityMapping.cs`、`AutoNumberService.cs`、`LockMethodAttribute.cs` | 4 条，4 个文件，均为小改 | 独立；P1-17 需业务确认后才可合入生产 |
| B6 | 口令暴露与匿名接口收口 | P1-03、P1-09 | `UserService.cs`、`CommonController.cs` | 2 条，2 个文件 | 独立 |
| B7 | 前端存储型 XSS 清洗 | P1-25 | `package.json`、新增 `utils/sanitize.js`、`MessageList.vue`、`NotificationList.vue`、`NotifyCenter.js`、`RichInput.vue`、`Confirm.vue`、`Alert.vue` | 1 条，8 个文件 | 独立于后端；不依赖数据库 |
| B8 | 前端包体与图标方案 | P1-26（缩范围） | `vite.config.js`、`plugins/vuetify.js`（只读核对）、`main.js`、`package.json`、`Setting.vue` | 1 条，5 个文件 | **B7 之后**（`package.json` + `package-lock.json` 重叠） |

合计：21 条 + P1-20 子项 = 22 个实施单元，全部覆盖，无遗漏。

### 2.1 关键顺序约束（必须遵守）

1. **B1 → B2**：`Program.cs` 只允许在 B1 修改一次（Kestrel/Form 请求体上限、Security 头、Hangfire、SPA 回退、EF 日志开关）；B2 只改中间件与路径层，并读取 B1 写入的配置键。
2. **B7 → B8**：两个前端批次都会动 `package.json` / `package-lock.json`；B7 新增 `dompurify`，B8 移除 `material-design-icons-iconfont` 并加 `vite` 侧配置。B8 收尾时统一执行一次 `npm install` 让 lock 收敛，避免锁文件反复抖动。
3. **B2 之前不得动 `ResourceMiddleware` 的管线位置**：`ResourceMiddleware` 注册在 `UseRouting`/授权中间件之前（`Program.cs:336` vs `352-358`），因此鉴权必须在中间件内部自行从 `RequestServices` 取 `IApplicationSession`（`AppSessionInitMiddleware` 已在 `Program.cs:323` 先执行，会话可用）。
4. **P1-17（B5）不得单独上线**：修正后编号序列键会变化（详见 B5 条目），必须先由业务方确认编号是否接受重置/重号，再决定合入时点。
5. **B3、B4、B5、B6 相互独立**，可任意顺序；建议保持表中顺序以便回归记录连续。
6. **前端 B7/B8 与后端批次无文件重叠**，可在后端任一批次之后插入执行；若同一人串行，按 B1→B8 顺序即可。

### 2.2 文件冲突矩阵（同一文件只在一个批次里改，或标明先后）

| 文件 | 涉及批次 | 约束 |
| --- | --- | --- |
| `src/api/FastFrame.WebHost/Program.cs` | B1 | 只改一次；B2–B8 不得再动 |
| `src/api/FastFrame.WebHost/appsettings.json` | B1 | 一次性写入全部新增键（`Security`、`ResourceOption:MaxRequestBodySize`、`rsaConfig` 占位、日志级别） |
| `src/api/FastFrame.WebHost/Middleware/ResourceMiddleware.cs` | B2 | 含文件底部 `ResourceOption` 类定义，新增配置属性也在此 |
| `src/api/FastFrame.WebHost/Privder/AppSessionProvider.cs` | B3 | P1-05 与 P1-18 同批，避免同文件二次改写 |
| `src/api/FastFrame.WebHost/Hubs/MessageHub.cs` | B3 | — |
| `src/api/FastFrame.Infrastructure/PageList.cs` | B4 | P1-19 |
| `src/api/FastFrame.Application/ExpandMethod.cs` | B4 | P1-07 |
| `src/api/FastFrame.Application/ExcelExport/ExcelExportProvider.cs` | B4 | P1-20 子项 |
| `src/api/FastFrame.WebHost/Controllers/BaseController.cs` | B4 | P1-20 子项（仅确认异常语义，可能零改动） |
| `src/api/FastFrame.Application/Base/AutoNumberService.cs` | B5 | P1-17 |
| `src/admin/vue-admin/package.json` | B7、B8 | 顺序 B7 → B8 |
| `src/admin/vue-admin/src/plugins/vuetify.js` | B8 | **只读核对，禁止改动**（见 0.3 第 3 点） |

---

## 3. 逐批实施计划

> 说明：下文行号均为「`acb2db2c` + `final-upgrade.patch`」后的实际行号，供开发直接定位；如行号漂移以内容为准。
> 每条固定给出：**改什么 / 允许与不允许 / 回归关注点 / 验收标准**。

### 批次 B1 —— 组合根、响应头与配置面

**目的**：把「响应暴露面 + 配置面」一次收口。这一批是唯一允许修改 `Program.cs` 与 `appsettings.json` 的批次。

涉及条目：P1-01、P1-02、P1-06、P1-08、P0-04、P1-24、P0-02（`Program.cs` 请求体上限 + `/files` 静态响应头）。

---

#### B1-1　P1-01 Release 构建把异常消息与堆栈返回给客户端

- **位置**：`src/api/FastFrame.WebHost/Middleware/ExceptionMiddleware.cs:58-79`
- **核对结论**：`#if DEBUG` 分支返回友好文案，`#else` 分支把 `ex.Message` 与 `ex.StackTrace` 直接写进响应体；`log_id` 两个分支都有。
- **改什么**：删除 `#if DEBUG/#else/#endif`，统一为一条响应体 `{ Message = "系统繁忙，请稍后重试", Code = -1, log_id }`；保留 `logger.LogError(ex, $"log_id:{log_id},{ex.Message}")`（日志里保留 `log_id` 便于对齐）。
- **允许**：统一文案可改为常量字段；保留 `log_id` 为 `null` 的兼容行为。
- **不允许**：把 `ex.Message`/`ex.StackTrace`/`ex.GetType().Name` 放进任何响应字段；改 400/404/`UniqueException` 三个已有分支；改 `UseDeveloperExceptionPage`（开发环境可见堆栈是另一种暴露面，另立）。
- **回归关注点**：前端 `httpClient/index.js:84-87` 对 500 不读 `Message`，无破坏；排障链路改为"响应 `log_id` ↔ `Logs/err.log`"，需在交付说明里写清。
- **验收标准**：`grep -n "StackTrace" src/api/FastFrame.WebHost/Middleware/ExceptionMiddleware.cs` 只出现在日志语句；Debug/Release 构建均通过；构造 500 的接口返回值中不含类名/路径/SQL 片段【需环境】。

#### B1-2　P1-02 生产环境启用敏感数据日志与详细错误

- **位置**：`Program.cs:152-163`（`EnableDetailedErrors()` / `EnableSensitiveDataLogging()` 无条件启用）；`appsettings.json:2-8`（`Default: Debug`）；`log4net.config`（每个 appender 仅按日期滚动）
- **改什么**：
  1. `Program.cs`：`o.EnableDetailedErrors(builder.Environment.IsDevelopment());`、`o.EnableSensitiveDataLogging(builder.Environment.IsDevelopment());`
  2. `appsettings.json`：`Logging:LogLevel:Default` 由 `Debug` 改为 `Warning`；`Microsoft`、`Hangfire` 保持 `Information`。
  3. `log4net.config`：5 个 `RollingFileAppender` 各加 `<maximumFileSize value="20MB"/>`、`<maxSizeRollBackups value="10"/>`，`rollingStyle` 由 `Date` 改 `Composite`（保留 `datePattern`）。
- **允许**：日志级别可用配置键覆盖（`Logging:LogLevel:Default` 已是配置驱动）。
- **不允许**：把 `appsettings.Development.json` 的 `Default: Debug` 改掉（开发要保留）；删除或合并 appender；改 `Logs/` 路径；改 `AddLog4Net()` 注册；改 `FmtCommandInterceptor`（P1-23 不在范围）。
- **回归关注点**：生产日志量下降属于**预期行为**，排障需临时提高级别；`perfAppender` 与 `Performance` logger 不受影响。
- **验收标准**：`appsettings.json` 中 `Default` ≠ `Debug`；Debug/Release 构建通过；Release 运行日志不含 EF 参数值【需环境】；`log4net.config` 可被解析（启动无 log4net 配置错误）【需环境】。

#### B1-3　P1-06 缺少 HTTPS 强制、HSTS 与安全响应头

- **位置**：`Program.cs:279-364`（整段无 `UseHsts`/`UseHttpsRedirection`/安全头）
- **改什么**：新增 `src/api/FastFrame.WebHost/Middleware/SecurityHeadersMiddleware.cs`，在 `Program.cs` 中于 `var app = builder.Build();` 之后、`UseDefaultFiles`（`Program.cs:309-311`）**之前**注册，使静态文件与 API 响应都带头：
  - `X-Content-Type-Options: nosniff`（固定值）
  - `X-Frame-Options: DENY`（值取自 `Security:FrameOptions`，默认 `DENY`）
  - `Referrer-Policy: no-referrer`
  - 非 Development 环境：`app.UseHsts();`（HSTS 只在 HTTPS 响应上生效，HTTP 环境无副作用）
  - HTTPS 强制：仅当 `Security:EnforceHttps == true` 时调用 `app.UseHttpsRedirection()`，`appsettings.json` 默认 `false`（TLS 常在上游网关终止，强推会打断部署）。
- **允许**：把三个头做成配置驱动；把中间件写在 `Middleware/` 下。
- **不允许**：本批**不加 CSP**（页面存在内联样式与动态 `innerHTML`，会直接打断页面，需逐页评估）；不加 `AddAntiforgery`（属认证方案改造）；不改 `CookiePolicyOptions`（`Program.cs:74-78`，属 P2-08）；不改静态文件中间件位置。
- **回归关注点**：`X-Frame-Options: DENY` 会阻止被第三方门户 iframe 嵌入 —— 已核对仓库内无 iframe 使用，但**若客户有门户嵌入场景需把配置改为 `SAMEORIGIN`**，交付说明要写；`/files` 图片仍可内联显示。
- **验收标准**：`curl -I` 对 API、静态资源、SPA 首页均返回三个头【需环境】；HTTP 环境不出现重定向循环；Debug/Release 构建通过。

#### B1-4　P1-08 RSA 私钥随仓库与发布产物分发（只做"不入发布产物 + 外部配置占位"）

- **位置**：`FastFrame.WebHost.csproj:82-88`（`privateKey.key` `CopyToOutputDirectory=PreserveNewest`）；`appsettings.json:23-26`（`rsaConfig`）；`src/api/FastFrame.Infrastructure/RSAOperate/RSAProvider.cs`（`Init` 直接 `File.ReadAllText`）
- **改什么**：
  1. `csproj`：`privateKey.key` 的 `CopyToOutputDirectory` 改为 `Never`；`publicKey.key` 保持原样。
  2. `appsettings.json`：`rsaConfig:privateKeyFileName` 置为**空字符串占位**（保留键名，不写任何密钥或真实路径）。
  3. `appsettings.Development.json`：增加 `"rsaConfig": { "privateKeyFileName": "./privateKey.key" }`（只写相对路径，不含密钥，供本机联调）。
  4. `RSAProvider.Init`：路径为空 → 抛 `InvalidOperationException("rsaConfig:privateKeyFileName 未配置，请由部署侧注入私钥路径")`；文件不存在 → 抛出含**路径**的清晰异常（不含内容）。
- **允许**：把"缺失即失败"的检查放在 `Init` 里；异常信息只含配置键名与路径。
- **不允许**：复制/打印/摘录私钥内容；删除 `publicKey.key`；改动 `AccountController` 的解密流程；轮换密钥（需运维）；从 git 历史清除私钥（独立安全专项）；改动 `RsaTestClass` 里硬编码的密钥常量（会动测试基线）。
- **回归关注点**：**生产部署必须先注入私钥路径，否则应用启动即失败** —— 这是刻意的快速失败（避免"看似加密实则无钥"）；登录页 `GetPublicKey` 仍返回公钥，前端 `RSAEncrypt` 不受影响。
- **验收标准**：`dotnet publish -c Release -o /tmp/ff-publish` 后 `find /tmp/ff-publish -name privateKey.key` 结果为空；`git diff` 中不出现任何密钥片段；Debug 下配置了本机路径时可正常启动【需环境】。

#### B1-5　P0-04 Hangfire Dashboard 无授权暴露

- **位置**：`Program.cs:363`（`app.MapHangfireDashboard();`）
- **改什么**：新增 `src/api/FastFrame.WebHost/Middleware/HangfireDashboardAuthorizationFilter.cs`：
  ```csharp
  public class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
  {
      public bool Authorize(DashboardContext context)
      {
          var curr = context.GetHttpContext()?.RequestServices
                             .GetService<IApplicationSession>()?.CurrUser;
          return curr?.IsAdmin == true;
      }
  }
  ```
  `Program.cs` 改为 `app.MapHangfireDashboard("/hangfire", new DashboardOptions { Authorization = new[] { new HangfireDashboardAuthorizationFilter() } });`
- **允许**：过滤器中记录一条 Warning 日志（不含敏感参数）；路径保持 `/hangfire`。
- **不允许**：改 Hangfire 存储/前缀/`SetDataCompatibilityLevel`；改用 BasicAuth 或 IP 白名单（部署侧职责）；用 `#if DEBUG` 直接关掉面板（等于删除运维能力）。
- **回归关注点**：组件资源请求同样过过滤器，管理员必须能完整打开面板；非管理员应得到 401/403 而不是 500。
- **验收标准**：匿名访问 `/hangfire` 被拒【需环境，且需 Redis 启动】；管理员账号可打开面板【需环境】；构建通过。

#### B1-6　P1-24 缺少 SPA 回退路由，深链刷新 404

- **位置**：`Program.cs:308-312`（`UseDefaultFiles` + `UseStaticFiles`，无回退）；`src/admin/vue-admin/src/router/index.js:213-215`（`createWebHistory`）
- **改什么**：在 `app.MapControllers();`（`Program.cs:362`）之后追加：
  ```csharp
  app.MapFallback("/api/{**slug}", () => Results.StatusCode(404));
  app.MapFallback("/hub/{**slug}", () => Results.StatusCode(404));
  app.MapFallback("/files/{**slug}", () => Results.StatusCode(404));
  app.MapFallbackToFile("index.html");
  ```
- **允许**：`MapFallbackToFile` 用默认 `index.html`；`wwwroot/index.html` 已存在，无需额外配置。
- **不允许**：改 Vite `base`/router 的 history 模式；把回退放在 `MapControllers` 之前；改 `UseDefaultFiles` 的默认文件名列表。
- **回归关注点**：`/api/xxx` 不存在的路由仍返回 404（原来也是 404，仅响应体为空，语义不变）；Debug 下 `/swagger` 重写规则仍生效；上传/下载路径不会进回退（前缀已排除）。
- **验收标准**：浏览器直接访问 `/Basis/User` 并刷新得到 `index.html`（200）【需环境】；`/api/not-exist` 返回 404【需环境】；构建通过。

#### B1-7　P0-02（前半）请求体上限与 `/files` 静态响应头

- **位置**：`Program.cs:84-92`（`MaxRequestBodySize = long.MaxValue`、`ValueLengthLimit/MultipartBodyLengthLimit = int.MaxValue`）；`Program.cs:339-346`（`/files` 静态暴露，`ServeUnknownFileTypes = true`）
- **改什么**：
  1. `appsettings.json` 的 `ResourceOption` 段**追加** `"MaxRequestBodySize": 41943040`（40MB = 4×`FileSizeLimit`；现有 `FileSizeLimit: 10485760` 保留不动）。
  2. `Program.cs:84-92`：三个上限统一改为 `Configuration.GetValue<long?>("ResourceOption:MaxRequestBodySize") ?? 41943040`（B1 不依赖 `ResourceOption` 类，属性补在 B2，保证 `ResourceMiddleware.cs` 只在 B2 被改）。
  3. `Program.cs:339-346` 的 `StaticFileOptions` 增加 `OnPrepareResponse`：设置 `X-Content-Type-Options: nosniff`；当扩展名不在内联白名单（`.png/.jpg/.jpeg/.gif/.webp/.bmp/.ico/.avif/.pdf`）时追加 `Content-Disposition: attachment`。
- **允许**：内联白名单写成 `HashSet<string>` 常量；`Cache-Control` 复用现有 `public,max-age=31536000` 策略。
- **不允许**：把 `ServeUnknownFileTypes` 关掉（会让未知类型下载变 404，`ResourceMiddleware` 下载分支依赖 `/files` 转发）；改 `/files` 前缀或 `BasePath`；改 `DownLoadPathRegexText` 等正则键。
- **回归关注点**：前端分片上传单块 1MB（`file_splice.js:9`），40MB 请求体上限足够；多文件一次上传需 ≤ 40MB 总量（超出由中间件给 400，见 B2）；PDF 内联、图片内联、`docx/zip` 变附件下载均为预期。
- **验收标准**：Debug/Release 构建通过；`grep -n "long.MaxValue\|int.MaxValue" src/api/FastFrame.WebHost/Program.cs` 无结果；`/files` 响应含 `nosniff` 且非图片带 `Content-Disposition: attachment`【需环境】。

**B1 门禁**：见 4.1 后端通用门禁 + 4.2 发布产物检查。**B1 是本计划唯一修改 `Program.cs`/`appsettings.json` 的批次，完成后这两个文件冻结。**

---

### 批次 B2 —— 资源中间件鉴权与容量（P0-02 后半 + P1-22）

**目的**：把 `/resources/*` 的匿名可用性、无上限、路径穿越三个问题收掉；同时把分片合并的无限等待改掉。

#### B2-1　P0-02（后半）上传/下载无鉴权、无大小限制、文件名可穿越

- **位置**：`src/api/FastFrame.WebHost/Middleware/ResourceMiddleware.cs:45-127`（下载/缩略图）、`:130-144`（普通上传）、`:147-232`（分片上传）；`src/api/FastFrame.WebHost/Privder/LocalResourceProvider.cs:75-114`（`store_file_name = input_file_name` 后直接 `Path.Combine`）
- **核对结论**：三个分支都没有任何身份判断；上传分支对每个表单文件直接 `TrySaveResource`；`LocalResourceProvider.WriteAsync` 对传入文件名不做任何清洗（文件名来源是上传表单的**字段名** `file.Name`，客户端完全可控）。
- **改什么**：
  1. 在 `Invoke` 开头解析一次 `var curr = context.RequestServices.GetService<IApplicationSession>()?.CurrUser;`，三个分支命中且 `curr == null` 时统一返回 `401` + JSON `{ Code = 401, Message = "未登录" }` 并 `return`（**不调用 `next`**）。
  2. 普通上传分支：给 `ResourceOption` 类**补上 `public long FileSizeLimit { get; set; } = 10485760;`**（当前是死配置，类里没有该属性），然后对 `context.Request.Form.Files` 中每个文件校验 `file.Length <= options.Value.FileSizeLimit`，超限 `400` + 明确文案；累计大小由 B1 的 `MaxRequestBodySize` 在框架层兜底。
  3. 分片上传：`fileMetadata.TotalChunkFiles` 上限 10000，超限 `400`（防止元数据阶段创建海量空文件）。
  4. `LocalResourceProvider.WriteAsync`：`input_file_name` 先 `Path.GetFileName(...)`；拼出 `file_info.FullName` 后校验必须以 `new DirectoryInfo(baseAbsolute.FullName + Path.DirectorySeparatorChar)` 开头，否则抛 `MsgException("文件名不合法")`。
- **允许**：把 401 响应抽成本地静态方法（与现有 `NotFound`/`BidRequest` 同风格）；校验失败文案写清楚原因。
- **不允许**：把上传/下载迁到 Controller（方案级重构）；改资源路由与正则键；做 `Resource` 归属/租户 ACL（属 P0-03/P1-15，明确不在本批）；改 MD5 去重与"命中缓存返回 `HasUpload=false`"的语义；改 `UnwantedEncryptionFileNameRegex` 的行为（保留原名/随机名的规则不变）。
- **回归关注点**：浏览器 `<img>`/下载链接依赖 Cookie（`HttpOnly`，同源自动携带），加登录判断后仍可用；缩略图、附件下载、断点续传（1MB 分片）、多文件上传都要走一遍；未登录的分享链接会变 401（**属预期收紧**，需在交付说明中提示）。
- **验收标准**：未登录调用 `/resources/upload`、`/resources/download/*`、`/resources/big_upload` 均 401【需环境】；>10MB 单文件 400【需环境】；`file.Name = "../../x.txt"` 无法写出基目录【需环境】；正常图片/附件/分片上传全流程成功【需环境】；构建通过。

#### B2-2　P1-22 分片上传合并时的无限等待锁

- **位置**：`ResourceMiddleware.cs:251-263`（`while (true)` 循环取锁，无超时/取消）；`src/api/FastFrame.WebHost/Privder/LockFacatoryProvider.cs:17-23`
- **改什么**：`TryExistsComplateAndMergeFiles` 增加 `CancellationToken` 参数（从 `Invoke` 传入 `context.RequestAborted`）；取锁改为**有界重试**：最多 30 次 × 200ms（`TryCreateLockAsync(file_id, TimeSpan.FromMilliseconds(200))`），每次检查取消；仍拿不到锁 → 返回 503 + JSON `{ Code = 503, Message = "文件正在合并，请稍后重试" }`，**不再写元数据、不再进入合并**。
- **允许**：重试次数/间隔写成常量；失败响应复用现有 `BidRequest` 风格的 JSON 写法。
- **不允许**：改 `ILockFacatory` 接口签名（加租约参数会波及 `LockMethodAttribute` 等全部调用方，属方案级）；换 Medallion/Redis 锁实现；把合并改后台任务（Hangfire 方案另立）。
- **回归关注点**：并发上传同一文件（同 MD5）时，后到请求要么成功、要么得到明确的 503 提示，不再"卡住线程"；合并成功后 `metadata.json` 与 `.chunk` 的清理逻辑不变。
- **验收标准**：`grep -n "while (true)" src/api/FastFrame.WebHost/Middleware/ResourceMiddleware.cs` 无结果；构造锁占用时长 > 6s 时请求在 ~6s 内返回 503【需环境】；构建通过。

**B2 门禁**：4.1 后端通用门禁（Debug/Release 构建 + MSTest 基线一致）。

---

### 批次 B3 —— 会话票据与 Hub 信任面（P1-05、P1-18、P1-04）

**目的**：不改变认证协议（P0-01 不在本批），只做三处收敛：令牌不再从 URL 拿、Cookie 属性显式化、每请求 DB 校验加缓存、SignalR 不再允许匿名连接。

#### B3-1　P1-05 令牌可经 Query 传递，Cookie 未显式声明 Secure/SameSite

- **位置**：`src/api/FastFrame.WebHost/Privder/AppSessionProvider.cs:84-95`（Header → Cookie → **Query** 兜底）、`:54-67`（Cookie 只设 `Expires/HttpOnly/Path`）
- **核对结论**：前端全仓检索 `Token=` / `token=` 参数 **0 处**，仓库内没有依赖 URL 传 token 的调用。
- **改什么**：删除 Query 兜底（`:92-94` 三行）；`Login` 中的 `CookieOptions` 增加 `SameSite = SameSiteMode.Lax`，并按 `httpContextAccessor.HttpContext.Request.IsHttps` 设置 `Secure`（**不要在 HTTP 下无条件 `Secure = true`**，否则本地/内网 HTTP 部署会丢 Cookie 直接登录不上）；`LogOut` 的 `Cookies.Delete` 同步 `SameSite`。
- **允许**：Cookie 过期时间等现有属性保持不变；响应头 `Token` 继续返回（前端/集成依赖）。
- **不允许**：改 token 生成/有效期/`LoginLog` 结构；改 `CookiePolicyOptions`（`Program.cs:74-78`，属 P2-08）；改 SignalR 连接方式（`hubs/index.js` 用默认 Cookie，无需改）。
- **回归关注点**：HTTP 环境登录、刷新、登出、SignalR 连接；若有外部系统曾用 `?Token=` 传递，会失效（仓库内无，需在交付说明中提示）。
- **验收标准**：`grep -n "request.Query.TryGetValue(ConstValuePool.Token_Name" AppSessionProvider.cs` 无结果；HTTP 下登录后 Cookie 存在且 `SameSite=Lax`【需环境】；HTTPS 下 Cookie 带 `Secure`【需环境】。

#### B3-2　P1-18 每个请求都做一次数据库令牌校验

- **位置**：`Middleware/AppSessionInitMiddleware.cs:18-22` → `AppSessionProvider.InitAsync`（`:106-115`）→ `IdentityManagerService.ExistsTokenAsync`（`:140-146`，每个请求一次 `AnyAsync`）
- **改什么**：在 `AppSessionProvider.InitAsync` 内用**已注入的 `IMemoryCache`**（构造参数已有，无需改 DI）缓存"校验通过"结果：键 `identity_ok:{ToKen}:{ip}`，绝对过期 30 秒；命中则直接 `CurrUser = curr`；`LogOut()` 中 `memoryCache.Remove(...)`。
- **允许**：TTL 写成常量并注释来源；键包含 IP（保持现有 IP 绑定语义）。
- **不允许**：给 `IdentityManagerService` 增加 `ICacheProvider` 构造依赖（测试宿主未注册该服务，会新增失败、破坏基线）；缓存**失败**结果；改 `ExistsTokenAsync` 的判定条件；把会话改到 Redis（属 P0-01 方案）。
- **回归关注点**：这是**进程内**缓存，已知限制：多实例部署 + 主动踢人场景下，被踢 token 最长 30 秒仍可能通过校验；该限制必须在交付说明与下一版本输入中显式记录（根治要等 P0-01）。
- **验收标准**：连续请求同一 token，`LoginLog` 查询次数下降（日志/DB 计数观察）【需环境】；缓存过期后重新查库；`LogOut` 后同进程内立即失效【需环境】；构建通过。

#### B3-3　P1-04 SignalR 匿名连接可向内部消息总线发布伪造结果

- **位置**：`src/api/FastFrame.WebHost/Hubs/MessageHub.cs:22-25`（`ClientResponse` 无校验直接 `PublishAsync`）、`:28-55`（无 token 时直接 `return`，连接保持匿名；且 `user` 判空在 `user.ToKen` 之后，非法 payload 会 NRE）
- **改什么**：
  1. `OnConnectedAsync`：Cookie 无 token → `Context.Abort()` 并返回；`FromBase64().ToObject<CurrUser>()` 结果**先判空**再取 `ToKen`；校验失败 `Abort`。
  2. `ClientResponse` 改为实例方法：先取 `Context.GetHttpContext()?.Items[ConstValuePool.Token_Name]`，不是 `CurrUser` 就 `Context.Abort()` 并返回；`msg` 长度 > 64KB 直接拒绝并记录日志。
- **允许**：把长度上限写成常量；复用 `ConstValuePool.Token_Name` 作为 Items 键。
- **不允许**：改前端 hub 事件名/参数（`hubs/index.js` 的 `client.onConnected`、`client.identity.expiration`、`client.confirm` 等必须保持）；改 `ClientMamager` 消费端（"按 Id 校验发起用户一致"属协议契约改造，另立）；给 Hub 加 `[Authorize]`（前提是换成标准认证，不在本批）。
- **回归关注点**：已登录用户的确认框/选择框（`client.confirm`/`client.select`）仍正常；断线重连（`onclose` → `start()`）不再出现"匿名连接成功"的假状态。
- **验收标准**：无 Cookie 连接 `/hub/message` 被立即断开【需环境】；未认证连接调用 `ClientResponse` 不产生 `PublishAsync`【需环境】；正常确认流程仍工作【需环境】；构建通过。

**B3 门禁**：4.1 后端通用门禁。

---

### 批次 B4 —— 查询、分页与导出边界（P1-07、P1-19、P1-20 子项）

**目的**：把客户端可控的排序/过滤表达式收进白名单，把分页与导出的容量上限显式化。

#### B4-1　P1-07 动态 LINQ 的排序与过滤条件未做白名单校验

- **位置**：`src/api/FastFrame.Application/ExpandMethod.cs:39-52`（`OrderBy($"{name} {mode}")`，`name` 来自 `SortName`）、`:149-226`（`DynamicExpressionParser.ParseLambda` 直接拼接 `Name`/`Compare`）；`src/api/FastFrame.Infrastructure/PageList.cs:62`（`SortName` 默认 `Id`）；`ExpandMethod.cs:90-100`（算出来的 `fields` 白名单从未使用）
- **核对结论**：`SortMode` 是枚举（`pageInfo.SortMode.ToString()`，安全），风险在 `SortName`；前端 `ListPageCore.js:858` 会发送**逗号分隔**的排序键（`sortBy.join(',')`）；筛选的 `Compare` 来自前端，实际取值包含 `$`、`in`、`==`、`!=`、`>=`。
- **改什么**：
  1. `DynamicSort`：按 `,` 拆分，每段允许 `"Name"` 或 `"Name asc|desc"`；`Name` 必须命中 `typeof(T).GetProperties()`（首次反射结果按类型缓存）；非法段**忽略**（不抛错），全部非法则回退 `Id desc`。
  2. `FieldQueryFilter.MakePredicate`：`Compare` 白名单 `{ "$", "in", "!in", "==", "!=", ">", ">=", "<", "<=", "like" }`（大小写不敏感，保留现有 `EndsWith("in")` 分支与 `"!"` 前缀语义）；`Name` 用已有 `GetPropertyInfoByNames` 校验（含 `A.B` 路径；`;`/`,` 分隔的每段都要校验），非法 → 抛 `MsgException("查询条件不合法")`（由 `ExceptionMiddleware` 转 400）；顺带把 `ExistsIsEnabled` 里算出的 `fields` 用上（或按类型缓存属性名集合）。
- **允许**：属性白名单按泛型类型静态缓存；非法排序"静默忽略 + Debug 日志"。
- **不允许**：删 `KeyWord` 模糊查询；改 `IQueryFilter`/`FieldQueryFilterJSONConvert` 的 JSON 契约；改前端查询构造；引入别的表达式引擎或重写 `ExpandMethod`。
- **回归关注点**：列表排序、列头排序（多列）、"包含/等于/不等于/大于等于/下拉多选(in)" 全部可用；非法字段不再抛 500（排序被忽略、过滤得 400）。
- **验收标准**：`curl` 发送 `SortName=NotExist` → 列表正常返回（按 Id）；发送 `Compare=);DROP` → 400 且无堆栈【需环境】；前端各筛选面板逐一点测【需环境】；构建通过。

#### B4-2　P1-19 分页参数无上限

- **位置**：`src/api/FastFrame.Infrastructure/PageList.cs:52`（`_pageSize < 0 ? 10 : _pageSize`，允许 0 与超大值）；`src/api/FastFrame.Application/Base/BaseService.cs:153-165`（`ViewModelListAsync` 同样无上限）；`ExpandMethod.cs:22-37`（`Skip/Take` 直接用）
- **核对结论**：前端默认 `itemsPerPage: 20`（`DataTable.vue:111`），没有页面依赖 >200 的分页。
- **改什么**：`PageSize` getter → `_pageSize <= 0 ? 10 : Math.Min(_pageSize, 200)`；`ViewModelListAsync` → `page_size <= 0 ? 10 : Math.Min(page_size, 200)`、`page_index <= 0 ? 1 : page_index`。
- **允许**：上限写成 `public const int MaxPageSize = 200`，供导出/其它服务复用。
- **不允许**：改 `IPagination` 接口；改前端默认值；删深分页（游标优化另立）。
- **回归关注点**：用户/部门/角色的下拉选择器（`ViewModelListAsync`）默认 10–20 正常；导出循环按页拉取仍完整（受 B4-3 上限保护）。
- **验收标准**：`PageSize=100000` 返回 ≤200 条且 `Total` 正确【需环境】；`PageSize=0` 归一为 10【需环境】；构建通过。

#### B4-3　P1-20 子项：Excel 导出增加行数上限

- **位置**：`src/api/FastFrame.Application/ExcelExport/ExcelExportProvider.cs:92-137`（循环取页直到取空 + EPPlus 全量 `GetAsByteArray()`）；`src/api/FastFrame.WebHost/Controllers/BaseController.cs:55-66`（导出复用列表分页，未限总量）
- **改什么**：`GenerateExcelSteam` 中维护已写入行数，超过 `const int MaxExportRows = 50000` 时 `throw new MsgException($"导出数据超过 {MaxExportRows} 行，请缩小筛选范围后重试")`（由 `ExceptionMiddleware` 转 400），**不返回半成品文件**。
- **允许**：上限写成常量；错误文案带上限值。
- **不允许**：改流式写入/后台任务/下载链接方案（P1-20 的另一半，属方案级）；静默截断到 5 万行；改导出列、文件名、`SetUsedRangeStyles`。
- **回归关注点**：万行级导出仍正常；超限时前端收到 400 与明确文案（`httpClient` 400 分支会弹 `error.response.data.Message`，文案可直接展示）。
- **验收标准**：5 万行以内导出成功【需环境】；超限返回 400 且响应体含上限提示【需环境】；构建通过。

**B4 门禁**：4.1 后端通用门禁。

---

### 批次 B5 —— 启动流程、映射与并发语义（P1-11、P1-14、P1-17、P1-21）

**目的**：移除启动期自动迁移、修正映射层潜伏缺陷、修正编号分支写反、把"未获锁静默成功"改为明确失败。本批 4 条都是单点小改，但**其中两条有业务可见行为变化**，必须按验收标准复核。

#### B5-1　P1-11 应用启动时自动执行数据库迁移，且异常被吞掉

- **位置**：`src/api/FastFrame.WebHost/Privder/ApplicationInitialProvider.cs:46-54`（`Database.MigrateAsync()` 包在 try/catch 里只记日志）
- **改什么**：删除 `MigrateAsync()`；改为**只读**检查并记 Warning：`var pending = await db.Database.GetPendingMigrationsAsync();`，非空时 `logger.LogWarning("检测到 {Count} 个未应用迁移，需由部署流程执行：{List}", ...)`；保持 try/catch 只记日志，**不阻断启动**。
- **允许**：把 pending 列表写进日志（仅迁移名，不含连接串）。
- **不允许**：启动时再执行 `Migrate()`/`EnsureCreated()`；改成"迁移不匹配即 fail-fast"（无库/首启环境会直接起不来，属另一项决策）；动其它初始化块（类型注册/租户缓存/权限/模块）。
- **回归关注点**：全新环境首次启动不会建表 —— **部署文档必须写清"迁移由用户执行"**；启动日志会出现 pending 提示；其它初始化顺序不变。
- **验收标准**：`grep -rn "MigrateAsync" src/api/FastFrame.WebHost` 无结果；启动日志含 pending 提示且 `__EFMigrationsHistory` 未被修改【需环境】；构建通过。

#### B5-2　P1-14 长文本列名被误设为 `nvarchar(max)`

- **位置**：`src/api/FastFrame.Database/BaseEntityMapping.cs:135-140`
- **核对结论**：`if (propertyBuilder.Metadata.GetMaxLength() >= 4000) propertyBuilder.HasColumnName("nvarchar(max)");` —— 把**列名**改成了 `nvarchar(max)`，一旦有实体声明 `[StringLength(4000)]` 及以上就会产生字面量列名；当前实体没有触发（`Content` 结尾字段走"不限长"，`GetMaxLength()` 为 null），属潜伏缺陷。
- **改什么**：`propertyBuilder.HasColumnName(...)` → `propertyBuilder.HasColumnType("longtext")`（保留 `IsUnicode()`；不写列名，列名仍取属性名）。
- **允许**：按提供程序判断类型（当前只有 Oracle MySQL 提供程序，直接 `longtext` 即可）。
- **不允许**：改"默认 200 / `Content` 结尾不限长"的规则；改其它索引或类型映射；**生成迁移或执行 DDL**；修存量库（如果已有表被写成 `nvarchar(max)` 列名，需用户自行执行 DDL，另立）。
- **回归关注点**：当前无实体命中 → 模型应无变化；若后续新增 ≥4000 长文本字段，列类型应为 `longtext`。
- **验收标准**：`grep -rn 'HasColumnName("nvarchar(max)")' src/api` 无结果；Debug/Release 构建通过；**禁止**用 `dotnet ef` 验证（改用代码审查）。

#### B5-3　P1-17 自动编号在并发下重复，树形编号分支条件写反

- **位置**：`src/api/FastFrame.Application/Base/AutoNumberService.cs:59-61`（`if (super_code.IsNullOrWhiteSpace()) typeName = $"{typeName}:{super_code}";`）、`:25`（`Dictionary` 缓存在 Scoped 服务上）、`:106-156`（读 `Serial` → 自增 → 写回）
- **改什么**：**仅修正条件取反** → `if (!super_code.IsNullOrWhiteSpace()) typeName = $"{typeName}:{super_code}";`
- **允许**：加一行注释说明序列键语义（父节点独立序列）。
- **不允许**：改发号算法（Redis `INCR` / DB 原子自增）、加 `NumberRecord` 唯一约束或迁移、改 `recordDic` 生命周期、改 `NumberOption`/`NumberRecord` 模型；**本批不解决并发重号**（那是"原子发号 + 事务边界"方案，明确不在范围，`Test_NewLongId` 仍会失败）。
- **回归关注点（重要）**：修正后树形实体的序列键由 `"<模块>:"`（根节点）/`"<模块>"`（子节点共享）变为 `"<模块>"`（根）/`"<模块>:<父编码>"`（每个父独立）→ **新序列从 0 起，可能与历史单据编号重号**；这是业务可见变更，必须在有数据副本的测试库做新旧编号对照。
- **验收标准**：条件表达式正确；构建与单测基线不变；输出一份"父节点/旧编号/新编号"对照表供业务确认【需环境】；**未获业务确认前不得合入生产**。

#### B5-4　P1-21 `LockMethod` 未获锁时静默跳过方法体，返回"成功"

- **位置**：`src/api/FastFrame.Application/Aops/LockMethodAttribute.cs:52-88`（`lockHolder == null` 只写日志；随后无条件 `context.ReturnValue = Task.CompletedTask`）
- **核对结论**：`[LockMethod]` 现有 3 处使用（`LockMethodAttribute.cs:105` 的测试服务、`TreeHandleService.cs:32` 的 `CalcTreeCodeAsync`、`TreeHandleService.cs:151` 的 `ReCalcTreeCodeAsync`），返回类型都是 `Task`（当前不会因 `Task.CompletedTask` 抛类型转换，但真实返回值被丢弃）。
- **改什么**：`lockHolder == null` 分支改为 `throw new MsgException("操作正在进行中，请稍后重试");`；删除 `:80-83` 的 `context.ReturnValue = Task.CompletedTask;` 赋值。
- **允许**：保留 Debug 日志；`MsgException` 由 `ExceptionMiddleware` 转 400。
- **不允许**：改 `ILockFacatory` 接口；改锁 key 构成（`类名.方法名.参数`）；动 AspectCore 注册（`Program.cs:191-195` 空配置，属 P2-04）。
- **回归关注点**：树编码重算（`CalcTreeCodeAsync`/`ReCalcTreeCodeAsync`）并发时会**从静默无操作变成 400 提示**，批量导入/树维护脚本需确认能接受；同步方法（非 async）走 `context.IsAsync()==false` 分支，行为不变。
- **验收标准**：并发调用同一树重算，第二个请求得到 400 与明确文案【需环境】；`Task`/`Task<T>` 方法返回语义不再被覆盖；构建通过。

**B5 门禁**：4.1 后端通用门禁。

---

### 批次 B6 —— 口令暴露与匿名接口收口（P1-03、P1-09）

**目的**：用户接口不再回传口令哈希；删除哈希预言机接口并给匿名 `Get(count)` 加上限。**不改口令算法**（P0-05 不在本批）。

#### B6-1　P1-03 用户列表/详情接口回传口令哈希

- **位置**：`src/api/FastFrame.Application/Basis/User/Dto/UserDto.template.cs:32-36`（`Password` 在 DTO 中）；`src/api/FastFrame.Application/Basis/User/UserService.cs:74-82`（`OnGeting`）、`:84-97`（`OnGetListing`）均未清空
- **核对结论**：`EncryptionKey` 已 `[Exclude]`，DTO 无该字段；暴露面只有 `Password`。**`UserDto.Password` 不能删**（`AccountTest` 构造入参依赖它，且 `OnBeforeUpdate` 依赖 `after.Password`）。
- **改什么**：
  1. `OnGeting` 末尾：`dto.Password = null;`
  2. `OnGetListing` 循环内：`item.Password = null;`
  3. `OnBeforeUpdate`（`:99-110`）**必须加防回归守卫**：把 `if (before.Password != after.Password)` 改为 `if (!string.IsNullOrEmpty(after.Password) && before.Password != after.Password)` —— 否则出口置空后，"编辑用户但不改密码"会命中该分支，把密码重置成非法哈希，用户直接登录不上。
- **允许**：把"清空敏感字段"抽成本地私有方法复用。
- **不允许**：删除 `UserDto.Password`；给实体 `Password` 加 `[Exclude]`；改 `DtoBuilder`/生成器模板/重跑代码生成；改 `AccountService.RegistAsync/LoginAsync` 的口令处理；修 P2-14 的"明文与哈希比较"根因（不在本批）。
- **回归关注点**：`GET /api/User/{id}` 与 `List` 不再返回哈希；**用户编辑保存后原密码仍能登录**（这是本批最容易回归的点）；新增用户仍走 `OnAdding → GeneratePassword()`；导出列本来按字段名过滤 `password`（`ExcelExportProvider`），不受影响。
- **验收标准**：详情与列表响应中 `Password` 为 `null`【需环境】；编辑用户（不改密码）后原密码仍可登录【需环境】；`AccountTest` 仍能编译（说明字段未删）；构建通过。

#### B6-2　P1-09 匿名接口 `MakePassword` / `Get(count)` 可被滥用

- **位置**：`src/api/FastFrame.WebHost/Controllers/CommonController.cs:18`（类级 `[AllowAnonymous]`）、`:27-31`（`Enumerable.Range(1, count)` 无上限）、`:36-42`（`MakePassword` 返回盐与哈希）
- **核对结论**：前端全仓检索 `MakePassword` **0 处引用**；`ModuleStruts` 对未知类型已返回 `null`（`ModuleExportProvider.GetModuleStruts` 先 `TypeManger.TryGetType`，未命中直接 `return null`），白名单项已实质满足。
- **改什么**：
  1. 删除 `MakePassword` 方法（`:33-42` 含 XML 注释）。
  2. `Get(int count)`：`count = Math.Clamp(count, 1, 100);`
  3. `ModuleStruts` 保持现状（不改返回语义）。
- **允许**：删除后可保留 `GetPublicKey`（前端 `RSAEncrypt` 依赖 `/api/common/getPublicKey`）。
- **不允许**：删 `GetPublicKey`；改类级 `[AllowAnonymous]`（其余匿名接口需逐个评估，收敛属后续）；引入限流中间件（方案级）；改 `ModuleStruts` 返回结构。
- **回归关注点**：`MakePassword` 是**公开 API 删除**，若存在仓库外集成会 404 —— 交付说明需提示；ID 生成接口返回 1–100 条；`GetPublicKey` 与模块结构接口正常。
- **验收标准**：`grep -rn "MakePassword" src/api` 无结果；`/api/Common/Get?count=100000` 最多返回 100 条【需环境】；`/api/Common/GetPublicKey` 仍 200【需环境】；构建通过。

**B6 门禁**：4.1 后端通用门禁。

---

### 批次 B7 —— 前端存储型 XSS 清洗（P1-25）

**目的**：所有把服务端数据当 HTML 渲染的位置统一走 DOMPurify。**只做前端渲染侧清洗**，不做后端入库清洗（需历史数据治理，另立）。

#### B7-1　P1-25 通知/消息/富文本存储型 XSS

- **位置**：`src/admin/vue-admin/src/views/Index/MessageList.vue:21-22`、`views/Index/NotificationList.vue:21`、`views/Index/NotifyCenter.js:14`（`domProps.innerHTML`）、`components/Inputs/RichInput.vue:10`、`components/Message/Confirm.vue:10`、`components/Message/Alert.vue:12`
- **改什么**：
  1. `package.json` 的 `dependencies` 新增 `dompurify`（固定版本，安装时以实际锁定为准）。**只新增这一个依赖**。
  2. 新增 `src/admin/vue-admin/src/utils/sanitize.js`：导出 `sanitizeHtml(html)`，内部 `DOMPurify.sanitize(html, { ... })`，白名单在默认基础上放开富文本需要的标签（表格、图片、标题、列表），**禁止** `script`、`style`、`on*` 事件属性、`javascript:` 协议。
  3. 6 个使用点改为渲染 `sanitizeHtml(...)` 的结果（`NotifyCenter.js` 的 `domProps.innerHTML` 也先过 `sanitizeHtml`；或改用 `render.js` 的 `h('div', { innerHTML })` 时传入已清洗内容）。
- **允许**：把清洗封装成单函数复用；对 `Confirm/Alert` 保留 `v-html`（业务会传 `<b>` 之类的简单标记）。
- **不允许**：删 `v-html` 改纯文本（会破坏富文本/通知展示）；改后端清洗或入库逻辑；改 `utils/index.js:430-437` 的 `convertHtmlToText`（只在游离 div 上取 `textContent`，不插入文档）；顺带升级 axios/signalr（P1-27 明确禁止）。
- **回归关注点**：通知中心、消息下拉、富文本只读展示、确认框（含换行/加粗/链接/表格/图片）显示正常；富文本编辑态（`canEdit` 为 true 时）不受影响。
- **验收标准**：`npm install && npm run build && npm run lint` 全通过；`grep -rn "v-html" src` 的所有结果都由 `sanitizeHtml` 包裹（或经 `NotifyCenter` 的清洗路径）；注入 `<img src=x onerror=alert(1)>` 的通知不再执行脚本【需环境/浏览器手测】。

**B7 门禁**：4.3 前端门禁。

---

### 批次 B8 —— 前端包体与图标方案（P1-26，缩范围）

**目的**：在**不触碰 Vuetify 全量注册**的前提下，降低首屏体积、去掉重复图标字体、恢复体积可观测性。

#### B8-1　P1-26 前端包体：全量注册组件 + 双图标字体 + 无分包（缩范围版）

- **位置**：`vite.config.js:37-41`（仅 `outDir/assetsDir/chunkSizeWarningLimit: 4096`）、`src/main.js:12-15`（同时引 `@mdi/font` 与 `material-design-icons-iconfont`）、`package.json:32`（`material-design-icons-iconfont`）、`src/components/Setting.vue:65`（唯一一处 `class="material-icons"`）、`src/plugins/vuetify.js:2-3`（`import * as components` 全量注册）
- **改什么（仅这三项）**：
  1. `vite.config.js`：新增 `build.rollupOptions.output.manualChunks`，至少拆 `vue`（vue/vue-router/vuex）、`vuetify`、`logicflow`（`@logicflow/core`）、其余归 `vendor`；`chunkSizeWarningLimit` 由 `4096` 下调为 `1000`。
  2. 移除 `material-design-icons-iconfont`：删 `package.json` 依赖、`main.js:13` 的 `import 'material-design-icons-iconfont/...'`，把 `Setting.vue:65` 的 `<span class="material-icons">check</span>` 改为 mdi 写法（沿用现有 `@mdi/font`，如 `class="mdi mdi-check"`）。只保留一套图标字体。
  3. 不改 `plugins/vuetify.js`。
- **允许**：`manualChunks` 用函数式写法；`chunkSizeWarningLimit` 取值可微调。
- **不允许（关键）**：**禁止**把 `plugins/vuetify.js` 改成按需引入 / `vite-plugin-vuetify autoImport` / 显式组件表 —— `src/utils/render.js:147-171` 的 `resolveComponent('v-xxx')` 依赖全局注册，全仓 103 处 render 数据对象会静默渲染失败；要做得先重构 `render.js`，属方案级改动，另立批次。也不允许改业务组件、主题、`index.html` 里的 Font Awesome 4.7（先测量再议）、新增其它构建插件。
- **回归关注点**：登录页、列表页（含分页/排序）、流程设计器（logicflow 分包后需确认懒加载路径）、富文本编辑、通知中心；浏览器 Network 中不再请求 material-design-icons 字体；各 chunk 体积记录进交付说明。
- **验收标准**：`npm install && npm run build && npm run lint` 全通过；`dist` 中不出现 `material-design-icons` 字体文件；主 chunk 体积较基线下降（记录 before/after 数值）；上述页面手测无渲染/图标异常【需环境/浏览器手测】。

**B8 门禁**：4.3 前端门禁。

---

## 4. 每批门禁命令与预期结果

> 所有命令在 `/workspace/FastFrame-kpo827zw` 下执行。**B1 之后的每一批都必须完整跑完对应门禁才能进入下一批。**

### 4.1 后端通用门禁（B1–B6，每批必跑）

```bash
cd /workspace/FastFrame-kpo827zw/src/api

# 1) Debug 构建（基线：0 错误 0 警告）
dotnet build FastFrame.sln -c Debug

# 2) Release 构建（基线：0 错误 0 警告）
dotnet build FastFrame.sln -c Release

# 3) MSTest（基线：Total 17 / Passed 8 / Failed 9，失败用例名与 0.1 节完全一致）
dotnet test FastFrame.Test/FastFrame.Test.csproj -c Debug \
  --logger "trx;LogFileName=/tmp/ff-mstest-batch.trx"
```

**预期 / 判定**：
- 两个构建：`0 Error(s)`、`0 Warning(s)`。
- 测试：`Total: 17, Passed: 8, Failed: 9`；失败集合必须**恰好**是 0.1 节的 9 例（用 trx 或控制台名比对）。任一用例由"通过→失败"、或失败用例数量增加 → **打回本批**。
- 允许：失败原因文案因环境（无 MySQL）略有差异；不允许：新增失败用例、构建警告。
- 注意：无 MySQL 时测试会走连接失败路径，可能较慢（连接超时），不要修改连接串、不要加 `--filter` 跳过用例。

### 4.2 发布产物检查（仅 B1，验证 P1-08）

```bash
cd /workspace/FastFrame-kpo827zw/src/api
dotnet publish FastFrame.WebHost/FastFrame.WebHost.csproj -c Release -o /tmp/ff-publish
find /tmp/ff-publish -name 'privateKey.key' | wc -l     # 预期：0
ls /tmp/ff-publish/publicKey.key                        # 预期：存在
cd /workspace/FastFrame-kpo827zw
grep -rn "PRIVATE KEY" --include='*.patch' --include='*.md' plan deliverables 2>/dev/null | wc -l   # 预期：0
```

### 4.3 前端门禁（B7、B8）

```bash
cd /workspace/FastFrame-kpo827zw/src/admin/vue-admin

npm install        # 新增/删除依赖后必须用 install 更新 package-lock.json；不要用 npm ci 覆盖
npm run build      # 预期：构建成功，产出 dist/
npm run lint       # 预期：0 error；记录 warning 数并与基线对比，不得新增
```

**预期 / 判定**：
- `npm install` 无 `ERESOLVE` 阻断（基线可通过，不加 `--legacy-peer-deps`）。
- `build` 成功；记录 `dist` 体积与 chunk 列表（B8 需要 before/after 对比）。
- `lint` 0 error；warning 数不得高于基线（基线值需在第一轮跑出后记录在验证记录里）。
- B8 额外：`ls dist/static | grep -i material-design-icons` 为空。

### 4.4 静态自检（每批结束都跑，离线可执行）

```bash
cd /workspace/FastFrame-kpo827zw

# 禁止项自检：迁移与产物零改动
git status --porcelain -- 'src/api/FastFrame.Database/Migrations' | wc -l          # 预期 0
git diff --stat acb2db2c -- 'src/api/FastFrame.Database/Migrations' | wc -l        # 预期 0
git status --porcelain | grep -E '(^|/)(bin|obj|node_modules|dist)/|public/libs|wwwroot/lib' | wc -l   # 预期 0

# 条目落点自检（各批完成后对应项应为 0 处命中）
grep -rn "StackTrace" src/api/FastFrame.WebHost/Middleware/ExceptionMiddleware.cs        # 只应出现在日志语句
grep -rn "long.MaxValue\|int.MaxValue" src/api/FastFrame.WebHost/Program.cs              # 预期 0
grep -rn "MapHangfireDashboard()" src/api/FastFrame.WebHost/Program.cs                   # 预期 0
grep -rn "MigrateAsync" src/api/FastFrame.WebHost                                        # 预期 0
grep -rn 'HasColumnName("nvarchar(max)")' src/api                                        # 预期 0
grep -rn "while (true)" src/api/FastFrame.WebHost/Middleware/ResourceMiddleware.cs       # 预期 0
grep -rn "request.Query.TryGetValue(ConstValuePool.Token_Name" src/api                   # 预期 0
grep -rn "MakePassword" src/api                                                          # 预期 0
grep -rn "v-html" src/admin/vue-admin/src | wc -l                                        # 逐处确认已接 sanitizeHtml
```

### 4.5 接口级手测点（需 MySQL + Redis + 可登录账号；本环境不可执行）

| 批次 | 手测点 | 预期 |
| --- | --- | --- |
| B1 | `curl -I /api/Common/GetPublicKey`、`curl -I /`、`curl -I /files/...` | 响应含 `X-Content-Type-Options/X-Frame-Options/Referrer-Policy` |
| B1 | 匿名 `GET /hangfire`；管理员登录后 `GET /hangfire` | 前者 401/403；后者 200 |
| B1 | 浏览器直接打开 `/Basis/User` 并刷新 | 返回 SPA 页面（非后端 404） |
| B1 | 已登录后 `POST /api/Common/TestLock`（Debug）构造 500 | 响应只有通用文案 + `log_id`；`Logs/err.log` 可用 `log_id` 检索 |
| B2 | 未登录上传/下载/分片 | 401 |
| B2 | 上传 11MB 文件；上传文件名 `../../x.txt` | 400 / 400 |
| B2 | 正常图片、docx、分片大文件上传与下载 | 全部成功，`/files` 非图片为附件下载 |
| B3 | 登录 → 刷新 → 登出 → 再访问受保护接口 | 401 |
| B3 | 未登录打开任意页面（触发 Hub 连接） | 连接被立即断开，控制台无"匿名连接成功" |
| B4 | 列表页排序/筛选；`SortName=NotExist`；`PageSize=100000` | 正常/忽略非法列/≤200 条 |
| B4 | 导出 1 万行与超 5 万行 | 成功 / 400 + 上限提示 |
| B5 | 启动应用 | 不执行迁移；日志出现 pending 提示；`__EFMigrationsHistory` 不变 |
| B5 | 新建树形单据（部门/菜单） | 编号按父节点独立；输出新旧编号对照表 |
| B6 | `GET /api/User/{id}`、`GET /api/User` | 无 `Password` 字段值 |
| B6 | 编辑用户（不改密码）后重新登录 | 原密码可登录 |
| B7 | 往通知/消息写入 `<img src=x onerror=alert(1)>` 后打开页面 | 不弹窗，标签被清洗 |
| B8 | 登录页、列表页、流程设计器、富文本 | 渲染/图标正常；仅一套图标字体请求 |

---

## 5. 「无新增失败」的判定方法

1. **构建**：Debug/Release 都必须 `0 Error(s), 0 Warning(s)`。任何新增警告（含 nullable、`ASP00xx`）都算失败。
2. **测试**：以用例全名集合比对，而不是只看数量。每批保存 trx（`/tmp/ff-mstest-batch.trx`），最终交付时附上各批的 `Failed` 名称清单；集合必须与 0.1 节 9 例完全一致。
3. **前端**：`build` 成功 + `lint` 0 error + warning 数不超过首轮基线。
4. **禁止项**：4.4 的静态自检必须全绿（尤其 `Migrations/**` 与 `bin/obj/node_modules/dist/public/libs/wwwroot/lib` 零改动）。
5. **不可验证项**：凡标注【需环境】的条目，在交付时列为"待联调环境复核"，**不得**以"构建通过"替代运行验证；也不得为了"看起来通过"而弱化断言。

---

## 6. 交付方式

### 6.1 分支与提交策略（本地，不推送）

```bash
cd /workspace/FastFrame-kpo827zw
git checkout -b trae/lowrisk-impl acb2db2c
git apply --whitespace=nowarn /trae/shared/agv2_30d9d66d0ca2082176b9dca4deedfe496a1b24ce/fastframe-upgrade/final-upgrade.patch
git add -A
git commit -m "chore: apply final-upgrade.patch (upgrade baseline)"
UPGRADE_BASE=$(git rev-parse HEAD)      # 记录升级基线提交，用于生成"仅增量"补丁
# 之后每批一个提交，例如：
#   git commit -m "fix(batch-1): 组合根/响应头/配置面 [P0-04,P1-01,P1-02,P1-06,P1-08,P1-24,P0-02]"
```

要求：
- 每批一个提交，提交信息带批次号与条目号；批内不要夹带无关格式化。
- 全程在**本地分支**，不 `git push`、不建 PR。
- 不产生 detached HEAD（结束前 `git symbolic-ref -q HEAD` 必须有输出）。

### 6.2 两个补丁产物（都放在工作区内，例如 `deliverables/`）

| 产物 | 生成命令 | 用途 |
| --- | --- | --- |
| `deliverables/fastframe-cumulative.patch` | `git diff acb2db2c..HEAD > deliverables/fastframe-cumulative.patch` | **基于 `acb2db2c` 的累积补丁**：含 `final-upgrade.patch` 的既有改动 + 本次全部增量 |
| `deliverables/fastframe-lowrisk-increments.patch` | `git diff $UPGRADE_BASE..HEAD > deliverables/fastframe-lowrisk-increments.patch` | 仅本次 8 批增量，便于代码评审（评审人不必再读 121 文件升级 diff） |

### 6.3 补丁验证流程（必须做完再报告完成）

```bash
# 1) 全新克隆，回到基线
rm -rf /tmp/ff-verify
git clone /workspace/FastFrame-kpo827zw /tmp/ff-verify
cd /tmp/ff-verify && git checkout acb2db2c

# 2) 累积补丁：先 --check 再应用
git apply --check --whitespace=nowarn /workspace/FastFrame-kpo827zw/deliverables/fastframe-cumulative.patch
git apply --whitespace=nowarn /workspace/FastFrame-kpo827zw/deliverables/fastframe-cumulative.patch

# 3) 禁止项复核
git status --porcelain -- src/api/FastFrame.Database/Migrations | wc -l      # 0

# 4) 完整门禁复跑（4.1 + 4.3）
```
- 另需验证"仅增量"补丁能应用在「`acb2db2c` + `final-upgrade.patch`」的树上：`git apply --check --3way deliverables/fastframe-lowrisk-increments.patch`。
- 补丁里**不得**出现：任何私钥内容、`bin/obj/node_modules/dist` 路径、`Migrations/**` 变更、测试用例改动。

### 6.4 交付说明需包含的内容

1. 8 个批次各自的 `git show --stat` 摘要。
2. 各批门禁输出摘要（构建错误/警告数、测试 Total/Passed/Failed 与失败用例名、前端 build/lint 结果、B8 前后 chunk 体积）。
3. 【需环境】清单（4.5 表）与"待联调复核"标记。
4. 已知限制与残余风险（见第 7 节），特别是 P1-17 的编号重号风险、B3-2 的 30 秒撤销窗口、P1-09 的公开 API 删除、P0-02 未做资源 ACL。

---

## 7. 未覆盖项与残余风险（必须在版本收口时明确）

| 项 | 为什么不在本批 | 残余风险 | 建议去向 |
| --- | --- | --- | --- |
| P0-01 会话身份可伪造 | 认证协议级改造（3–5 人日） | 伪造 token payload 仍可提权；本批的 P1-05/P1-18 只是收敛，不是根治 | 下一版本首个方案项 |
| P0-03 / P1-15 租户来源与过滤下沉 | 需改租户模型 + 全局过滤器 + 索引验证 | `ResourceMiddleware`/`FindAsync` 旁路仍在；本批 P0-02 只加登录判断，没做归属/租户 ACL | 与 P1-16 合并设计 |
| P0-05 / P2-05 口令存储与列长度 | 需迁移与存量数据方案 | `MakePassword` 已删（B6），但 MD5 单轮与 `Password=50` 仍存在 | 需用户执行迁移后单独排期 |
| P1-12 / P1-13 并发控制与事务边界 | 表结构 + 跨服务改造 | `IHaveConcurrencyCheck` 仍为空实现；多步写仍无事务；P1-17 只修条件，**并发重号未解决** | 数据层整体设计 |
| P1-10 ORM 提供程序切换未验证 | 需测试库 + 迁移基线重建 | 迁移与快照可能漂移；**本批禁止执行 `dotnet ef database update`** | 独立验证任务 |
| P1-16 索引策略 | 需迁移与执行计划验证 | 租户列无索引、低选择性列全量建索引 | 同上 |
| P1-20 流式/异步导出 | 方案级（Hangfire + 资源服务） | 本批只加 5 万行上限，超限直接报错，大数据导出仍不可用 | 容量专项 |
| P1-23 全局正则改写 SQL | 影响全部查询语义 | 通配符转义、正则无超时仍在 | 与 EF Core 10 翻译验证一起做 |
| P1-26 移除 Vuetify 全量注册 | `render.js` 依赖 `resolveComponent` 字符串解析 | 本批只做分包 + 单图标 + 阈值，tree-shaking 收益未拿到 | 先重构 `render.js`，再按需引入 |
| P1-27 / P1-29 依赖升级 | 有不兼容变更 / 预览版平台 | axios 0.19、signalr 3.1、AspectCore 2.4、EPPlus 许可问题仍在 | 独立升级任务 |
| P1-28 测试覆盖 | 新增工程能力 | 认证/权限/租户/工作流仍无回归保护 | CI 专项 |
| P2 全部条目 | 不在本批范围 | 见评审报告第 5 节 | 下版本 |

### 7.2 本批自身引入/放大的风险（要盯）

1. **P1-17 编号重号**：序列键语义变化会让新单据编号从 0 起，可能撞历史编号。**未做业务确认前不合入生产**。
2. **P1-21 行为变严**：树编码重算、树维护在并发下从"静默成功"变"400 提示"，导入类脚本需回归。
3. **P1-03 出口置空**：必须同时加 `OnBeforeUpdate` 守卫，否则"编辑用户"会把密码重置成非法值（本计划已将其列为强制项）。
4. **B3-2 进程内缓存**：踢人后最长 30 秒仍可能通过（多实例更明显），需在发布说明中告知运维。
5. **P1-09 公开 API 删除**：`/api/Common/MakePassword/{pwd}` 消失，仓库外集成会 404，需提前通知。
6. **P0-04 / P1-06**：`/hangfire` 与非管理员全部拒绝、`X-Frame-Options: DENY` 可能影响第三方门户嵌入，部署侧需确认。
7. **P1-08 快速失败**：生产未注入私钥路径时应用**起不来**，这是刻意行为，需在部署手册写清。

---

## 8. 执行顺序速查

```
B1（Program.cs + appsettings.json 冻结）
 └─> B2（ResourceMiddleware / LocalResourceProvider）
      └─> B3 ─┐
              ├─> B4 ─> B5 ─> B6   （B3–B6 相互独立，可调序）
              └─> B7 ─> B8         （前端，B7 必须在 B8 前）
```

每批收尾动作固定为：`git commit` → 4.1/4.3 门禁 → 4.4 静态自检 → 更新验证记录 → 进入下一批。
任一门禁不达标：**停批**，先修复或回退本批提交，不允许"带着失败进入下一批"。
