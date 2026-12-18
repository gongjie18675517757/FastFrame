# FastFrame 升级后低风险优化 —— 实施总结（B1–B8）

## 0. 交付基线

| 项 | 值 |
| --- | --- |
| 起点 | 团队仓库 `FastFrame`，`acb2db2c` + `final-upgrade.patch`（121 文件） |
| 升级后基线提交 | `5a2bc3e` `chore: apply final-upgrade.patch (upgrade baseline)` |
| 最终提交 | `4d2cea9` `fix(regression-1): P1-03 口令守卫在映射阶段被覆盖 [P1-03]`（含 B1–B8 与回归返工） |
| 本地分支 | `trae/lowrisk-impl`（未推送远端、未建 PR、无 detached HEAD） |
| 累积补丁 | `optimizations.patch`（`git diff 5a2bc3e..4d2cea9`，36 文件 / 1487 行） |
| 实施单元 | 21 条 + P1-20「导出行数上限」子项 = 22 个，全部落地 |
| 禁止项 | `Migrations/**` 零改动；未执行任何 EF 命令或 DDL；`bin/obj/node_modules/dist/public/libs/wwwroot/lib` 零改动；补丁内无私钥内容 |

门禁环境：.NET SDK `11.0.101`（`global.json` 对齐）、Node `22.23.4`、npm `10.9.9`、Linux；无 MySQL/Redis，因此标注【需环境】的运行期验证未执行。

---

## 1. 批次与提交（`git show --stat` 摘要）

### B1 `d9187ce` fix(batch-1): 组合根/响应头/配置面 [P1-01,P1-02,P1-06,P1-08,P0-04,P1-24,P0-02]

```
 src/api/FastFrame.Infrastructure/RSAOperate/RSAProvider.cs         | 14 ++++++-
 src/api/FastFrame.WebHost/FastFrame.WebHost.csproj                 |  2 +-
 src/api/FastFrame.WebHost/Middleware/ExceptionMiddleware.cs        | 12 ------
 src/api/FastFrame.WebHost/Middleware/HangfireDashboardAuthorizationFilter.cs | 19 +++++
 src/api/FastFrame.WebHost/Middleware/SecurityHeadersMiddleware.cs  | 29 +++++++++
 src/api/FastFrame.WebHost/Program.cs                               | 49 ++++++++++++++---
 src/api/FastFrame.WebHost/appsettings.Development.json             |  3 ++
 src/api/FastFrame.WebHost/appsettings.json                         |  9 +++-
 src/api/FastFrame.WebHost/log4net.config                           | 20 +++++---
 9 files changed, 129 insertions(+), 28 deletions(-)
```

### B2 `7beeaa0` fix(batch-2): 资源中间件鉴权与容量 [P0-02,P1-22]

```
 src/api/FastFrame.WebHost/Middleware/ResourceMiddleware.cs   | 128 ++++++++++++++++---
 src/api/FastFrame.WebHost/Privder/LocalResourceProvider.cs   |   8 +-
 2 files changed, 117 insertions(+), 19 deletions(-)
```

### B3 `8a45586` fix(batch-3): 会话票据与Hub信任面 [P1-05,P1-18,P1-04]

```
 src/api/FastFrame.WebHost/Hubs/MessageHub.cs            | 37 ++++++++++++----
 src/api/FastFrame.WebHost/Privder/AppSessionProvider.cs | 34 +++++++++++++---
 2 files changed, 56 insertions(+), 15 deletions(-)
```

### B4 `c5d04c6` fix(batch-4): 查询分页与导出边界 [P1-07,P1-19,P1-20]

```
 src/api/FastFrame.Application/Base/BaseService.cs             |  3 ++
 src/api/FastFrame.Application/ExcelExport/ExcelExportProvider.cs | 10 ++++-
 src/api/FastFrame.Application/ExpandMethod.cs                 | 50 +++++++++++++++---
 src/api/FastFrame.Infrastructure/PageList.cs                  |  8 +++-
 4 files changed, 64 insertions(+), 7 deletions(-)
```

### B5 `33e2d87` fix(batch-5): 启动流程/映射与并发语义 [P1-11,P1-14,P1-17,P1-21]

```
 src/api/FastFrame.Application/Aops/LockMethodAttribute.cs              | 8 +++-----
 src/api/FastFrame.Application/Base/AutoNumberService.cs                | 3 ++-
 src/api/FastFrame.Database/BaseEntityMapping.cs                        | 4 ++--
 src/api/FastFrame.WebHost/Privder/ApplicationInitialProvider.cs        | 11 ++++++---
 4 files changed, 15 insertions(+), 11 deletions(-)
```

### B6 `acae5a1` fix(batch-6): 口令暴露与匿名接口收口 [P1-03,P1-09]

```
 src/api/FastFrame.Application/Basis/User/UserService.cs        | 15 ++++++++++++-
 src/api/FastFrame.WebHost/Controllers/CommonController.cs      | 12 +-----------
 2 files changed, 15 insertions(+), 12 deletions(-)
```

### B7 `1f7ca7e` fix(batch-7): 前端存储型XSS清洗 [P1-25]

```
 src/admin/vue-admin/package-lock.json                    | 17 +++++++++
 src/admin/vue-admin/package.json                         |  1 +
 src/admin/vue-admin/src/components/Inputs/RichInput.vue  |  6 +++-
 src/admin/vue-admin/src/components/Message/Alert.vue     |  7 +++-
 src/admin/vue-admin/src/components/Message/Confirm.vue   |  7 +++-
 src/admin/vue-admin/src/utils/sanitize.js                | 24 ++++++++++++++
 src/admin/vue-admin/src/views/Index/MessageList.vue      | 11 +++++---
 src/admin/vue-admin/src/views/Index/NotificationList.vue |  9 +++++--
 src/admin/vue-admin/src/views/Index/NotifyCenter.js      |  3 +-
 9 files changed, 76 insertions(+), 9 deletions(-)
```

### B8 `4d1a665` fix(batch-8): 前端包体与图标方案 [P1-26]

```
 src/admin/vue-admin/package-lock.json            |  8 ------
 src/admin/vue-admin/package.json                 |  1 -
 src/admin/vue-admin/src/components/Setting.vue   |  2 +-
 src/admin/vue-admin/src/main.js                  |  1 -
 src/admin/vue-admin/vite.config.js               | 13 +++++++++++-
 5 files changed, 13 insertions(+), 12 deletions(-)
```

### 回归返工 `4d2cea9` fix(regression-1): P1-03 口令守卫在映射阶段被覆盖 [P1-03]

```
 src/api/FastFrame.Application/Account/AccountService.cs      |  3 ++-
 src/api/FastFrame.Application/Base/BaseService.cs            | 18 ++++++++++++++++++
 src/api/FastFrame.Application/Basis/User/UserService.cs      | 14 +++++++++++++-
 3 files changed, 33 insertions(+), 2 deletions(-)
```

详见第 8 节「回归返工」。

---

## 2. 逐条验收标准完成情况

图例：✅ 已达成（离线可验证）｜🟡 代码已改、验证项标注【需环境】｜⚠️ 有业务可见变更需确认

### B1

| 条目 | 改动 | 验收标准 | 结果 |
| --- | --- | --- | --- |
| P1-01 | 删除 `#if DEBUG/#else`，异常统一返回 `{Message:"出现了点小问题啦。。请联系管理员。。",Code:-1,log_id}`；`ex.Message/StackTrace` 只进日志 | `grep StackTrace` 仅日志语句；Debug/Release 构建通过；500 响应不含类名/路径/SQL | ✅ 代码内已无 `StackTrace` 输出；构建 0/0；🟡 响应体手测 |
| P1-02 | `EnableDetailedErrors/EnableSensitiveDataLogging` 改为仅 Development；`Logging:LogLevel:Default` `Debug`→`Warning`；`log4net.config` 5 个 appender 加 `maximumFileSize=20MB`、`maxSizeRollBackups=10`、`rollingStyle=Composite` | `Default` ≠ Debug；构建通过；Release 日志不含 EF 参数；log4net 可解析 | ✅ 配置已改；`log4net.config` XML 解析通过（5/5 appender 命中） |
| P1-06 | 新增 `SecurityHeadersMiddleware`（`X-Content-Type-Options: nosniff`、`X-Frame-Options` 取 `Security:FrameOptions` 默认 `DENY`、`Referrer-Policy: no-referrer`），注册在 `UseDefaultFiles` 之前；非 Development 启用 `UseHsts()`；`Security:EnforceHttps`（默认 `false`）才启用 `UseHttpsRedirection()` | 三类响应均带头；HTTP 下无重定向循环；构建通过 | ✅ 代码/配置已落地；🟡 `curl -I` 手测 |
| P1-08 | `privateKey.key` 的 `CopyToOutputDirectory` 改 `Never`；`appsettings.json` 的 `rsaConfig:privateKeyFileName` 置空字符串；`appsettings.Development.json` 增相对路径；`RSAProvider.Init` 空值/文件缺失给出含配置键与路径的异常 | publish 产物无 `privateKey.key`；公钥仍在；`git diff` 无密钥片段 | ✅ `find /tmp/ff-publish -name privateKey.key` = 0，`publicKey.key` 存在；补丁内 `BEGIN PRIVATE KEY` 命中 0 |
| P0-04 | 新增 `HangfireDashboardAuthorizationFilter`（`IApplicationSession.CurrUser.IsAdmin == true`），`MapHangfireDashboard("/hangfire", new DashboardOptions{Authorization=[...]})` | 匿名被拒、管理员可开、构建通过 | 🟡 代码已落地；运行期需 Redis + 登录账号 |
| P1-24 | `MapControllers()` 之后追加 `/api`、`/hub`、`/files` 前缀 404 回退 + `MapFallbackToFile("index.html")` | 深链刷新返回 SPA；`/api/not-exist` 仍 404；构建通过 | 🟡 代码已落地；浏览器手测 |
| P0-02（前半） | 请求体上限统一为 `ResourceOption:MaxRequestBodySize`（默认 40MB，`appsettings.json` 已写 41943040）；`/files` 静态响应加 `nosniff`，非内联白名单（`.png/.jpg/.jpeg/.gif/.webp/.bmp/.ico/.avif/.pdf`）强制 `Content-Disposition: attachment` | `grep long.MaxValue\|int.MaxValue` = 0；构建通过；`/files` 头正确 | ✅ `Program.cs` 中两个 `MaxValue` 命中数为 0；🟡 响应头手测 |

### B2

| 条目 | 改动 | 验收标准 | 结果 |
| --- | --- | --- | --- |
| P0-02（后半） | `Invoke` 开头取 `IApplicationSession.CurrUser`，下载/缩略图/上传/分片四个分支未登录统一 401 `{Code:401,Message:"未登录"}` 且不调用 `next`；普通上传先整体校验 `file.Length <= ResourceOption.FileSizeLimit`（该属性本次补进 `ResourceOption`，默认 10MB）再落盘；分片元数据 `TotalChunkFiles` 限制 1–10000；`LocalResourceProvider.WriteAsync` 先 `Path.GetFileName`，并校验最终路径必须以 `BasePath` 绝对路径开头 | 未登录 401；>10MB 400；`../../x.txt` 无法写出基目录；正常上传/下载/分片成功；构建通过 | ✅ 代码已落地；🟡 全流程接口手测 |
| P1-22 | `TryExistsComplateAndMergeFiles` 增加 `CancellationToken`（`context.RequestAborted`），锁改为最多 30 次 × 200ms 有界重试，取不到锁返回 503 `{Code:503,Message:"文件正在合并，请稍后重试"}`，不再写元数据/合并 | `grep "while (true)"` = 0；锁占用 >6s 时约 6s 内返回 503；构建通过 | ✅ 命中数 0（分片读取循环改写为等价的 `read_bytes > 0` 循环，语义不变）；🟡 并发手测 |

### B3

| 条目 | 改动 | 验收标准 | 结果 |
| --- | --- | --- | --- |
| P1-05 | `GetIdentity` 删除 Query 兜底；登录 Cookie 增加 `SameSite=Lax` 与 `Secure = Request.IsHttps`；登出 `Cookies.Delete` 同步 `SameSite/Path/Secure` | Query 取 token 命中 0；HTTP 下 Cookie 存在且 `SameSite=Lax`；HTTPS 带 `Secure` | ✅ 命中 0；🟡 Cookie 属性手测 |
| P1-18 | `InitAsync` 用已注入的 `IMemoryCache` 缓存"校验通过"结果（键 `identity_ok:{ToKen}:{IP}`，绝对过期 30s），`LogOut` 立即移除；**不缓存失败** | 连续请求减少 `LoginLog` 查询；过期后回查；登出同进程立即失效；构建通过 | ✅ 代码已落地（未新增构造依赖，测试基线未动）；🟡 查询次数观测 |
| P1-04 | `OnConnectedAsync`：无 Cookie token 直接 `Context.Abort()`；反序列化结果先判空再取 `ToKen`，非法即断；`ClientResponse` 改为实例方法，`Items[Token_Name]` 非 `CurrUser` 即断开且不发布；长度 >64KB 丢弃并记 Warning | 匿名连接被断开；未认证不产生 `PublishAsync`；确认框流程仍可用 | ✅ 代码已落地；🟡 Hub 手测 |

### B4

| 条目 | 改动 | 验收标准 | 结果 |
| --- | --- | --- | --- |
| P1-07 | `DynamicSort`：按 `,` 拆段，`Name` 必须命中 `typeof(T)` 属性白名单（按类型静态缓存、忽略大小写），非法段静默忽略，全部非法回退 `Id desc`（无 `Id` 属性时不排序）；`FieldQueryFilter.MakePredicate`：`Compare` 白名单 `{$,in,!in,==,!=,>,>=,<,<=,like}`（忽略大小写），`Name` 每段（含 `A.B`、`;`/`,` 分隔）必须解析到属性，否则 `MsgException("查询条件不合法")` → 400 | `SortName=NotExist` 正常返回；`Compare=);DROP` 400 且无堆栈；筛选面板全部可用 | ✅ 代码已落地；🟡 接口手测 |
| P1-19 | `Pagination.MaxPageSize = 200`；`PageSize` getter `_pageSize<=0?10:Math.Min(_pageSize,200)`；`BaseService.ViewModelListAsync` 同样归一 `page_index/page_size` | `PageSize=100000` 返回 ≤200 且 `Total` 正确；`PageSize=0` 归一 10 | ✅ 代码已落地；🟡 接口手测 |
| P1-20（子项） | `GenerateExcelSteam` 累计已写行数，超过 `MaxExportRows = 50000` 抛 `MsgException($"导出数据超过 50000 行，请缩小筛选范围后重试")`，不返回半成品文件（`BaseController.ExportList` 无需改动，异常经 `ExceptionMiddleware` 转 400） | ≤5 万行成功；超限 400 且响应含上限提示 | ✅ 代码已落地；🟡 大数据导出手测 |

### B5

| 条目 | 改动 | 验收标准 | 结果 |
| --- | --- | --- | --- |
| P1-11 | 删除启动期 `Database.MigrateAsync()`，改为 `GetPendingMigrationsAsync()` 只读检查 + `LogWarning` 迁移名（不阻断启动） | `grep MigrateAsync src/api/FastFrame.WebHost` = 0；启动日志含 pending 提示且 `__EFMigrationsHistory` 不变 | ✅ 命中 0；🟡 启动日志手测 |
| P1-14 | `BaseEntityMapping`：`GetMaxLength() >= 4000` 时由 `HasColumnName("nvarchar(max)")` 改为 `HasColumnType("longtext")`（列名回归属性名） | `grep 'HasColumnName("nvarchar(max)")' src/api` = 0；Debug/Release 构建通过；禁止用 `dotnet ef` 验证 | ✅ 命中 0；当前无实体声明 ≥4000，模型无变化（无迁移需求） |
| P1-17 | `AutoNumberService` 条件由 `super_code.IsNullOrWhiteSpace()` 改为 `!super_code.IsNullOrWhiteSpace()`，父节点独立序列 | 条件表达式正确；构建与单测基线不变；输出新旧编号对照表供业务确认 | ✅ 代码已落地；⚠️ 编号序列键变化（见第 4 节）；🟡 对照表需测试库 |
| P1-21 | `LockMethodAttribute`：`lockHolder == null` 改为抛 `MsgException("操作正在进行中，请稍后重试")`；删除 `context.ReturnValue = Task.CompletedTask` | 并发第二请求 400 明确文案；`Task`/`Task<T>` 返回语义不再被覆盖 | ✅ 代码已落地；🟡 并发手测 |

### B6

| 条目 | 改动 | 验收标准 | 结果 |
| --- | --- | --- | --- |
| P1-03 | `OnGeting`/`OnGetListing` 出口统一 `ClearSensitive(dto)` 置 `Password = null`；`OnBeforeUpdate` 守卫改为 `!string.IsNullOrEmpty(after.Password) && before.Password != after.Password`；`UserDto.Password` 字段保留。**回归返工后追加**：`BaseService` 新增映射后钩子 `OnAfterUpdateMap(entity, prev, input)`（默认 no-op），`UserService` 覆写它，在 `input.MapSet(entity)` 之后用映射前快照 `prev` 回写口令；`AccountService.UpdateUserInfo` 的重置分支同样加 `!string.IsNullOrEmpty` 守卫 | 详情/列表 `Password` 为 null；编辑用户（不改密码）后原密码可登录；用户中心保存不改密码不重置口令；`AccountTest` 可编译 | ✅ 字段未删、构建通过、测试基线不变；✅ 仓库外验证程序实证 null/空串入参下口令保持原值（见 8.3）；🟡 编辑后登录/用户中心保存需联调手测 |
| P1-09 | 删除 `MakePassword`；`Get(int count)` 改 `Math.Clamp(count, 1, 100)`；`ModuleStruts` 保持原语义；`GetPublicKey` 保留 | `grep MakePassword src/api` = 0；`count=100000` 最多 100 条；`GetPublicKey` 仍 200 | ✅ 命中 0；🟡 接口手测 |

### B7

| 条目 | 改动 | 验收标准 | 结果 |
| --- | --- | --- | --- |
| P1-25 | 新增 `src/utils/sanitize.js`（`DOMPurify.sanitize`，默认白名单 + `FORBID_TAGS:[script,style]`、`FORBID_ATTR:[style]`）；6 个渲染点全部接入：`MessageList.vue`、`NotificationList.vue`、`NotifyCenter.js`（`domProps.innerHTML`）、`RichInput.vue`、`Confirm.vue`、`Alert.vue`；`package.json` 仅新增 `dompurify ^3.5.1` | `npm install/build/lint` 全通过；所有 `v-html` 均走 `sanitizeHtml`；`<img onerror>` 不再执行 | ✅ build/lint 通过，`v-html` 无未清洗残留（`utils/index.js:434` 的 `innerHTML` 属游离 div 取文本，按要求不改）；🟡 浏览器注入手测 |

### B8

| 条目 | 改动 | 验收标准 | 结果 |
| --- | --- | --- | --- |
| P1-26（缩范围） | `vite.config.js` 增函数式 `manualChunks`（`vue`/`vuetify`/`logicflow`/`vendor`），`chunkSizeWarningLimit` 4096→1000；移除 `material-design-icons-iconfont`（`package.json`、`main.js` 引入），`Setting.vue` 的 `material-icons check` 改 `mdi mdi-check`；**未改** `plugins/vuetify.js`（`render.js` 的 `resolveComponent` 依赖全量注册） | build/lint 通过；`dist` 无 material-design-icons 字体；主 chunk 下降 | ✅ 见第 3 节体积数据；🟡 页面/流程设计器手测 |

---

## 3. 门禁实测结果

### 3.1 后端构建（每批均跑，Debug + Release）

| 批次 | Debug | Release |
| --- | --- | --- |
| 升级后基线 `5a2bc3e` | 0 错误 0 警告 | 0 错误 0 警告 |
| B1–B8 每批 | 0 错误 0 警告 | 0 错误 0 警告 |
| 回归返工 `4d2cea9` 后（全量复跑） | 0 错误 0 警告 | 0 错误 0 警告 |
| 补丁验证树（干净克隆 + 两个补丁） | 0 错误 0 警告 | 0 错误 0 警告 |

### 3.2 MSTest（每批均跑，Debug，trx 逐批留档）

每批结果均为 **Total 17 / Passed 8 / Failed 9**（含回归返工后按原命令全量复跑，trx：`/tmp/ff-mstest-fix1.trx`），失败用例集合与基线完全一致（无新增、无不再失败）：

1. `TestCRUD (user1)`
2. `TestCRUD (user2)`
3. `TestCRUD (user3)`
4. `TestCRUD (user4)`
5. `TestRegist (test1,123456)`
6. `TestRegist (test2,123456)`
7. `Test_GetClassSummary`
8. `Test_NewLongId`
9. `Test_VerificationPassword (0756803045b3dd96ace39af25ab0d83a,77f688a672ed34adb885444b93ddc77e,)`

`Test_NewLongId`（并发取号重复）与本次 B5 的 P1-17 **不是同一问题**：P1-17 只修正树形编号的序列键拼装条件，未改发号算法/事务边界，因此该用例**仍然失败**，基线未被"顺手修"。

### 3.3 前端

| 项 | 基线（`5a2bc3e`） | B7 后 | B8 后（最终） |
| --- | --- | --- | --- |
| `npm install` | 通过（264 包） | 通过（+dompurify） | 通过（−material-design-icons） |
| `npm run build` | 通过 | 通过 | 通过 |
| `npm run lint` | 0 error / 0 warning | 0 error / 0 warning | 0 error / 0 warning |
| `dist` 总体积 | 9,408,336 B（9.5M） | 9,439,816 B | **8,997,943 B**（−410,393 B，−4.4%） |
| 主入口 chunk | `index` 1,441.19 kB | — | **`index` 112.24 kB** |
| 拆分 chunk | 无（单包） | — | `vuetify` 864.55 / `logicflow` 582.37 / `vendor` 456.42 / `vue` 37.83 / `Icons` 113.71 kB |
| 图标字体 | mdi 4 个文件 + material-icons 4 个文件 | 同基线 | **仅 mdi 4 个文件**（`material-design-icons` 命中 0） |
| `dist/static` 文件数 | 101 | 101 | 107（分包新增 4 个 + 重命名） |

`index` 从 1441.19 kB 降到 112.24 kB，是分包把 vuetify/logicflow/vendor 拆出所致，单请求首屏依赖体积并未在本批做 tree-shaking（明确不在范围）。构建仅保留改造前即存在的 5 条 `INEFFECTIVE_DYNAMIC_IMPORT` 提示，无新增 warning。

### 3.4 静态自检

| 检查 | 结果 |
| --- | --- |
| `git status --porcelain` | 空（每批提交后；构建产生的 3 个 `*.xml` 文档文件已还原，未进补丁） |
| `git diff acb2db2c..HEAD -- src/api/FastFrame.Database/Migrations` | 0 |
| `git status` 中 `bin/obj/node_modules/dist/public/libs/wwwroot/lib` | 0 |
| `grep StackTrace ExceptionMiddleware.cs` | 0（改为统一文案，堆栈只进日志） |
| `grep "long.MaxValue\|int.MaxValue" Program.cs` | 0 |
| `grep MigrateAsync FastFrame.WebHost` | 0 |
| `grep 'HasColumnName("nvarchar(max)")' src/api` | 0 |
| `grep "while (true)" ResourceMiddleware.cs` | 0 |
| `grep request.Query.TryGetValue(ConstValuePool.Token_Name` | 0 |
| `grep MakePassword src/api` | 0 |
| `grep MapHangfireDashboard()` | 1 —— 仅命中 `Program.cs` 末尾**改造前既有**的注释块 `//    endpoints.MapHangfireDashboard();`，生效调用已改为带授权的 `app.MapHangfireDashboard("/hangfire", ...)` |
| 补丁内容 | 36 文件；`Migrations` 0；`public/libs`、`wwwroot/lib` 0；`bin/obj/dist` 0（唯一 "dist" 命中是 `main.js` 里被删除的 `material-design-icons-iconfont/dist/...` 引入行）；`BEGIN PRIVATE KEY` 0 |

### 3.5 补丁可应用性验证

```text
干净克隆 → git checkout acb2db2c → git apply final-upgrade.patch        → UPGRADE_OK
                                   → git apply optimizations.patch      → OPT_OK
提交后与最终提交树比对：git diff --stat 4d2cea9 HEAD                    → 空（完全一致）
Migrations 差异：0
验证树内 Debug/Release 构建 → 0 错误 0 警告；MSTest → 17/8/9，失败集合一致
```

---

## 4. 行为可见变化与风险（发版需知会）

1. **P1-01 排障链路改变**：500 响应只剩通用文案 + `log_id`，堆栈与消息在 `Logs/err.log`，需按 `log_id` 检索；不再直接看到异常类名/路径/SQL。
2. **P1-02 生产日志变少**：`Logging:LogLevel:Default` 由 `Debug` 降为 `Warning`（开发环境仍是 `Debug`），排障时需临时提高级别；`Logs/*.log` 改为按 20MB×10 份滚动（Composite）。
3. **P1-06 `X-Frame-Options: DENY`**：若有第三方门户用 iframe 嵌入本系统，需把 `Security:FrameOptions` 改为 `SAMEORIGIN`；`Security:EnforceHttps` 默认 `false`（TLS 常在上游网关终止），启用前确认网关不会造成重定向循环；HSTS 仅在非 Development 生效。
4. **P1-08 部署强约束（会快速失败）**：`privateKey.key` 不再进发布产物，`rsaConfig:privateKeyFileName` 在 `appsettings.json` 中为空字符串。**生产未注入私钥路径时应用启动即失败**（刻意设计，避免"看似加密实则无钥"）；开发环境已配 `./privateKey.key` 相对路径，需自行把私钥放到运行目录。
5. **P0-04 `/hangfire` 仅管理员**：非管理员被拒；面板静态资源请求同样过过滤器，需用管理员账号访问。
6. **P1-24 SPA 回退**：`/api|/hub|/files` 前缀未命中仍 404，其余路径回退 `index.html`。
7. **P0-02 上传/下载收紧（对外可见）**：
   - `/resources/upload`、`/resources/download/*`、`/resources/thumbnail/*`、`/resources/big_upload` **必须登录**，未登录一律 401（原先匿名可用的分享链接会失效）；
   - 单文件上限 10MB（`ResourceOption:FileSizeLimit`，超限 400），请求体总上限 40MB（`ResourceOption:MaxRequestBodySize`，超限由框架 400）；
   - 单次分片数上限 10000；
   - `/files` 响应加 `nosniff`，非图片/PDF 一律 `Content-Disposition: attachment`（`docx/zip` 变成下载而不是内联）；
   - 上传文件名只取 `Path.GetFileName`，最终路径必须落在 `BasePath` 内，否则 `文件名不合法`。
8. **P1-22 分片合并**：并发同一文件时后到请求最多等约 6s，仍拿不到锁返回 503（原先无限等待）。
9. **P1-05**：`?Token=` 传参兜底已删除（仓库内 0 处依赖，仓库外若有集成会失效）；Cookie 增加 `SameSite=Lax`，HTTPS 下自动带 `Secure`。
10. **P1-18 撤销窗口（已知限制）**：token 校验结果进程内缓存 30s，管理员踢人/禁用后**最长约 30s 内仍可能通过校验**；多实例部署更明显，彻底根治需 P0-01 会话方案。
11. **P1-04 SignalR**：无 Cookie 的连接直接被断开（不再"匿名连接成功"）；`ClientResponse` 未认证不发布；单条上行消息 >64KB 丢弃并记 Warning。
12. **P1-07 查询收紧**：非法排序列被静默忽略（回退 `Id desc`）；非法 `Compare`/字段名返回 400 `查询条件不合法`（原先可能 500）。若有前端自定义筛选使用白名单外的比较符，需补白名单。
13. **P1-19 分页上限**：`PageSize > 200` 一律按 200 返回；`PageSize<=0` 归一 10。导出循环同步受此约束，仍按页取全。
14. **P1-20 导出上限**：单次导出超过 50000 行返回 400 且**不产出文件**（原先无上限，可能拖垮进程）。大数据导出仍需后续流式/异步方案。
15. **P1-11 启动不再迁移数据库**：全新环境首次启动不会自动建表，**必须由部署流程执行迁移**；启动日志会打印 pending 迁移名。
16. **P1-14 长文本列类型**：≥4000 长度属性改为 `longtext`（原先错误地改列名为 `nvarchar(max)`）。当前无实体命中，**模型无变化，本次不需要新迁移**；若历史库中已被写成 `nvarchar(max)` 列名，需业务方另行评估 DDL。
17. **P1-17 自动编号（关键，业务可见）**：树形实体序列键由"根=`<模块>:`、子=`<模块>`"改为"根=`<模块>`、子=`<模块>:<父编码>`"，**新序列从 0 起，可能与历史单据编号重号**。`⚠️ 未获业务确认不得上生产`，上线前需在有数据副本的测试库输出「父节点/旧编号/新编号」对照表。
18. **P1-21 未获锁改为报错**：树编码重算（`CalcTreeCodeAsync`/`ReCalcTreeCodeAsync`）并发时由"静默无操作"变为 400 `操作正在进行中，请稍后重试`，批量导入/树维护脚本需回归。
19. **P1-03 口令出口置空（回归返工后已补全）**：用户详情/列表不再返回 `Password`；编辑用户不改密码时，`OnBeforeUpdate` 不会重置口令，且 `BaseService.UpdateAsync` 在 `input.MapSet(entity)` 之后调用 `OnAfterUpdateMap` 用库中原值回写口令，**null/空串入参都不会清空口令**；用户中心保存（`AccountService.UpdateUserInfo`）同样不再因空密码进入重置分支。原实现只加了 `OnBeforeUpdate` 守卫，未覆盖映射阶段覆盖问题，已在第 8 节说明。
20. **P1-09 公开 API 删除**：`GET /api/Common/MakePassword/{pwd}` 不存在（404），仓库外集成需提前通知；`/api/Common/Get?count=` 最多返回 100 条。
21. **P1-25 XSS 清洗**：通知/消息/富文本/确认框统一走 DOMPurify，`script`、`style` 标签与内联 `style` 属性被剥离；纯展示不受影响，若业务依赖内联样式排版会丢样式。
22. **P1-26 前端分包**：`dist/static` 由 1 个大包拆成 `vue/vuetify/logicflow/vendor`，需确认部署侧未按固定文件名缓存；仅保留 mdi 一套图标字体（`Setting.vue` 的勾选图标已改 `mdi-check`）。

---

## 5. 需要用户执行的命令

### 5.1 数据库结构

本次**没有模型变更**（P1-14 只是把潜伏错误的分支改对，当前无实体触发；未新增/修改任何实体或映射的字段），因此**不需要生成迁移**。若后续新增 ≥4000 长度的字符串字段导致模型变化，请在具备 SDK 的环境自行执行（我方未执行、也不会执行任何 EF 命令）：

```bash
dotnet ef migrations add <迁移名称> --project src/api/FastFrame.Database --startup-project src/api/FastFrame.WebHost --context DataBase --output-dir Migrations
```

部署侧应用迁移（由用户执行）：

```bash
dotnet ef database update --project src/api/FastFrame.Database --startup-project src/api/FastFrame.WebHost --context DataBase
```

### 5.2 部署配置（P1-08，必须）

```bash
export rsaConfig__privateKeyFileName=/etc/fastframe/privateKey.key   # 指向部署侧注入的私钥，未设置会导致启动失败
```

可选（P1-06 / P1-02）：`Security__FrameOptions=SAMEORIGIN`（需被 iframe 嵌入时）、`Security__EnforceHttps=true`（确认上游网关后）、`Logging__LogLevel__Default=Information`（排障临时提级）。

可选（P0-02）：`ResourceOption__FileSizeLimit`（单文件字节数）、`ResourceOption__MaxRequestBodySize`（请求体字节数）。

### 5.3 补丁应用

```bash
git checkout acb2db2c
git apply --whitespace=nowarn /trae/shared/agv2_30d9d66d0ca2082176b9dca4deedfe496a1b24ce/fastframe-upgrade/final-upgrade.patch
git apply --whitespace=nowarn /trae/shared/agv2_30d9d66d0ca2082176b9dca4deedfe496a1b24ce/delivery/optimizations.patch
cd src/admin/vue-admin && npm install    # 让 lock 与本补丁一致
```

### 5.4 联调环境待复核清单（本地无 MySQL/Redis，均未执行）

| 批次 | 手测点 |
| --- | --- |
| B1 | `curl -I` API/静态/首页三处响应头；匿名与管理员访问 `/hangfire`；浏览器深链刷新 `/Basis/User`；构造 500 看响应仅剩文案 + `log_id`；`Logs/err.log` 按 `log_id` 可检索 |
| B2 | 未登录上传/下载/分片 401；11MB 单文件 400；`file.Name=../../x.txt` 400；图片/附件/分片全流程；`/files` 非图片为附件下载 |
| B3 | 登录→刷新→登出→再访问受保护接口；HTTP 下 Cookie `SameSite=Lax`、HTTPS 下 `Secure`；未登录 Hub 连接被断开；确认框/选择框仍工作 |
| B4 | 多列排序、各筛选面板；`SortName=NotExist`；`Compare=);DROP` → 400；`PageSize=100000` → ≤200 |
| B5 | 启动无迁移、日志有 pending；树形单据新旧编号对照表（**上生产前必须**）；并发树重算第二个请求 400 |
| B6 | 用户详情/列表无 `Password`；管理员编辑用户（不改密码，且请求体 `Password` 为 `null` 与空串两种）后原密码仍可登录；用户中心保存（不改密码）不重置口令、不误踢 token |
| B7 | 通知/消息写入 `<img src=x onerror=alert(1)>` 不弹窗；富文本含表格/图片显示正常 |
| B8 | 登录页、列表页、流程设计器、富文本、通知中心渲染与图标；Network 只请求 mdi 字体 |

---

## 6. 未实施项及原因

| 项 | 原因 |
| --- | --- |
| P0-01 会话身份可伪造、P0-03/P1-15 租户来源与过滤下沉、P0-05 口令存储 | 认证协议/租户模型/口令算法属方案级改造，本批明确不做；P1-05/P1-18/P1-03 只是收敛，不是根治 |
| P1-10 ORM 提供程序切换验证、P1-16 索引策略 | 需测试库 + 迁移基线重建，且本轮禁止执行 EF 命令 |
| P1-12/P1-13 并发控制与事务边界 | 需表结构 + 跨服务改造；P1-17 只修条件，并发重号未解决 |
| P1-20 流式/异步导出（另一半） | 方案级（Hangfire + 资源服务），本批只做 5 万行上限 |
| P1-23 全局正则改写 SQL | 影响全部查询语义，需与 EF Core 10 翻译验证一起做 |
| P1-26 tree-shaking / 移除 Vuetify 全量注册 | `utils/render.js` 依赖 `resolveComponent('v-xxx')` 字符串解析（全仓 103 处），改按需引入会导致页面静默渲染失败，需先重构 `render.js`；本批只做分包、单图标字体与体积告警 |
| P1-27/P1-29 依赖大版本升级（axios 0.19→1.x、signalr 3.1→8.x、AspectCore 2.4、EPPlus 许可） | 存在不兼容变更，明确禁止 |
| P1-28 测试覆盖 | 新增工程能力（CI 专项），且本批不允许新增/修改用例以保持 17 例基线可比 |
| P2 全部条目 | 不在本批范围 |
| 仓库内 RSA 私钥与部署口令的历史清理 | 安全专项（需轮换密钥 + 清历史），本批只保证"不进发布产物 + 补丁不含明文" |

---

## 7. 产物清单

| 文件 | 说明 |
| --- | --- |
| `optimizations.patch` | 升级后基线 `5a2bc3e` → 最终 `4d2cea9` 的累积 diff（36 文件），可叠加在 `acb2db2c + final-upgrade.patch` 之上 |
| `snapshots/batch-1..8.patch` | 每批完成时的累积补丁快照（防止会话中断丢进度），内容为 `5a2bc3e..该批 HEAD` |
| `snapshots/fix-regression-1.patch` | 回归返工完成时的累积补丁快照，内容为 `5a2bc3e..4d2cea9`（与 `optimizations.patch` 一致） |
| `implementation-summary.md` | 本文档 |

---

## 8. 回归返工（fix-regression-1）

### 8.1 缺陷（独立回归判定阻塞项）

B6 的 P1-03 修复只加了 `OnBeforeUpdate` 守卫，**未覆盖映射阶段**：

- `BaseService.UpdateAsync`（`BaseService.cs:390`）在 `OnBeforeUpdate` **之后**执行 `input.MapSet(entity)`；
- `MapSet`（`ExpressionExtended<TSource,TTarget>` → `Extension.cs:469`）对同类型属性**无条件赋值、不判空**；
- 因此 `UserDto.Password` 出口置空后，`PUT /api/User` 会把实体口令写成 `null`（或空串），绕过 `OnBeforeUpdate` 的 `!string.IsNullOrEmpty` 守卫；
- `AccountService.UpdateUserInfo`（`AccountService.cs:75`）的 `if (input.Password != user.Password)` 在"未改密码"时恒为真，会把口令静默重置为空口令哈希并踢掉全部 token。

仓库外验证程序已实证根因：`MapSet(null)` 后 `Password` 为 `null`，`MapSet("")` 后为空串。

### 8.2 修法（窄作用域，未改 `MapSet` 语义）

1. `BaseService<TDto>` 新增默认 no-op 的映射后钩子，并在 `input.MapSet(entity)` 之后、`OnUpdateing` 之前调用：

```csharp
protected virtual void OnAfterUpdateMap(TEntity entity, TEntity prev, TDto input)
{
}
...
input.MapSet(entity);

/*入参的空值会把库中原值覆盖掉，子类可在此恢复不允许被覆盖的字段*/
OnAfterUpdateMap(entity, prev, input);
```

`prev` 复用方法内**已有**的映射前快照 `var prev = entity.MapTo<TEntity, TEntity>();`（原先未被使用），不新增查询、不新增字段。

2. `UserService` 覆写该钩子，仅处理本实体的口令字段：

```csharp
protected override void OnAfterUpdateMap(User entity, User prev, UserDto input)
{
    base.OnAfterUpdateMap(entity, prev, input);

    /*映射会无条件覆盖同类型属性：未传密码( null/空串 )时用库中原值回写，避免口令被清空*/
    if (string.IsNullOrEmpty(input.Password))
    {
        entity.Password = prev.Password;
        input.Password = null;
    }
}
```

`input.Password = null` 保证响应体仍不返回哈希（P1-03 出口置空语义不变）；传入新密码时走原分支，不受影响。

3. `AccountService.UpdateUserInfo` 的重置条件加同一守卫：`if (!string.IsNullOrEmpty(input.Password) && input.Password != user.Password)`，用户中心保存未改密码时不再进入重置分支（也不会误踢 token）。

**未做**：没有把 `MapSet` 改成"跳过空值"，避免改变全部实体的更新语义；没有改 `UserDto.Password` 字段、没有加 `[Exclude]`、没有改生成器模板、没有新增测试用例。

### 8.3 验证证据（仓库外临时程序，未进测试项目）

临时工程 `/tmp/ff-p103-harness`（`net11.0` 控制台，ProjectReference 引用 `FastFrame.Application/Repository/Database`，用 DI 解析**真实** `UserService`，通过反射调用 `OnBeforeUpdate` / `OnAfterUpdateMap`，并按 `UpdateAsync` 的顺序执行 `prev 快照 → OnBeforeUpdate → dto.MapSet(entity) → OnAfterUpdateMap`）：

```text
PASS | 根因复现 MapSet(null) | MapSet(null) 后 Password=<null>
PASS | 根因复现 MapSet("") | MapSet("") 后 Password=<空串>
PASS | 入参 null 保持原值 | entity.Password=OLD_HASH_ABCDEF0123456789, dto.Password=<null>
PASS | 入参 空串 保持原值 | entity.Password=OLD_HASH_ABCDEF0123456789, dto.Password=<null>
PASS | 入参 新密码 正常重置 | entity.Password 已变为哈希(32字符), dto.Password 同步
PASS | AccountService 用户中心守卫 | 存在 !string.IsNullOrEmpty(input.Password) && input.Password != user.Password
PASS | BaseService 映射后钩子存在 | OnAfterUpdateMap 为 virtual 默认实现，UserService 重写生效

RESULT: ALL PASS
```

说明：`AccountService` 路径涉及 `userRepository.GetAsync` 需要真实数据库，本环境无 MySQL，故对用户中心只做「守卫条件存在性 + 与 `UserService` 同一快照回写机制」的代码级验证，实际保存行为仍列入【需环境】手测。

MSTest 未新增/修改任何用例，仍为 **17 例 / 8 通过 / 9 失败**，失败集合与基线逐条一致。

### 8.4 返工后全量门禁复跑

| 门禁 | 结果 |
| --- | --- |
| 后端 Debug 构建 | 0 错误 0 警告 |
| 后端 Release 构建 | 0 错误 0 警告 |
| MSTest | 17 / 8 通过 / 9 失败，失败集合与基线一致 |
| 前端 `npm install` / `build` / `lint` | 通过 / 通过 / 0 error 0 warning；`dist` 仍为 8,997,943 B |
| 静态自检 | `Migrations/**` 0；`bin/obj/node_modules/dist/public/libs/wwwroot/lib` 0；`git status` 干净；补丁无密钥明文 |
| 补丁可应用性 | 干净克隆 `acb2db2c` + `final-upgrade.patch` + 本补丁 = 最终提交树（`git diff` 为空） |
