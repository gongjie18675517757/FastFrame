# FastFrame 优化补丁独立回归报告

| 项目 | 内容 |
| --- | --- |
| 回归对象 | 基线 `acb2db2c` + `final-upgrade.patch`（121 文件）+ `optimizations.patch`（35 文件 / 1422 行） |
| 执行方式 | 独立克隆、独立应用补丁、独立复跑门禁与代码核对（不采信开发结论） |
| 执行日期 | 2026-12-18 |
| 回归结论 | **不通过（不可交付）**：门禁全绿、无基线外新增失败，但 **P1-03 存在 1 个确定性功能缺陷（阻塞）** |

---

## 0. 结论摘要

1. **门禁全部通过**：后端 Debug/Release 均 0 错误 0 警告；MSTest 17 例 / 8 通过 / 9 失败，失败集合与基线**逐例一致**；前端 `npm install`、`build`、`lint` 全通过；`dist` 总体积 8,997,943 B（较基线 −4.36%），入口 chunk 112,242 B（较基线 1,441,194 B −92.2%）；静态门禁（迁移/产物/密钥/文件数）全绿。
2. **可以明确判定：满足「无基线之外新增失败」**（构建、单测、前端、静态四类门禁均无新增失败，也无"少一例"）。
3. **但门禁绿不等于可交付**：按评审报告与实施计划逐条核对代码后，**P1-03「DTO 不回传口令盐与哈希且更新用户不会误重置口令」不通过**。清空 `UserDto.Password` 后，通用更新流程 `BaseService.UpdateAsync → input.MapSet(entity)` 会把实体口令覆盖为 `null`/空串（已用真实类型做可执行实证，见 §3.1），导致保存用户资料失败或口令被清空；用户中心保存还会走 `AccountService.UpdateUserInfo` 的口令重置分支。该缺陷测试未覆盖，构建/单测均发现不了。
4. 另有若干**非阻塞**问题（SPA 回退目标页、代理场景 Secure/HSTS、30 秒撤销窗口、编号语义变化等），见 §4。

---

## 1. 环境与被测物

### 1.1 执行环境

| 项 | 值 |
| --- | --- |
| OS / 时区 | Linux（容器）/ Asia/Shanghai |
| .NET SDK | 11.0.101（仓库根 `global.json` 固定，`rollForward: latestFeature`）；另装 8.0.428 |
| Node / npm | v22.23.4 / 10.9.9 |
| 数据库 / 缓存 | **无 MySQL、无 Redis、无 Docker**（数据库与 Redis 相关运行期一律未覆盖） |
| 网络 | nuget.org、registry.npmjs.org 可达 |
| 克隆来源 | `origin = https://github.com/gongjie18675517757/FastFrame.git`（本地克隆自团队工作区） |
| 回归工作树 | `/workspace/regression/work/FastFrame`（分支 `regression-check`，非 detached HEAD） |
| 原始工作区 | `/workspace/FastFrame-ur96lvk5` 保持基线 `acb2db2c`、工作树干净，未改动 |

### 1.2 基线核对

`git rev-parse HEAD` = `acb2db2c3002035786a1fda123865bfdda7043fc`，`git status --porcelain` 为空（干净基线）。随后 `git switch -c regression-check acb2db2c` 建本地分支，避免 detached HEAD。

### 1.3 补丁应用记录（先 `--check` 再应用）

命令：`git apply --check --whitespace=nowarn <patch>` → `git apply --whitespace=nowarn <patch>`

| 补丁 | `--check` 退出码 | `apply` 退出码 | 文件数 | 增/删行 | 说明 |
| --- | --- | --- | --- | --- | --- |
| `fastframe-upgrade/final-upgrade.patch` | **0** | **0** | 121 | +4986 / −14382 | 与描述「121 文件」一致 |
| `delivery/optimizations.patch` | **0** | **0** | 35 | +485 / −113（补丁文件共 **1422 行**） | 与描述「35 文件 / 1422 行」一致（1422 为补丁文件总行数，非变更行数） |

**树状态与补丁描述一致性**：两段补丁全部应用后 `git status --porcelain -uall` 共 **144** 条 = 131 修改 + 3 删除 + 10 新增。两段补丁共 156 个文件条目，其中 13 个文件重复修改、1 处重命名（`src/admin/vue-admin/public/index.html` → `src/admin/vue-admin/index.html`），去重后恰为 144 条，**无多余改动、无冲突、无 fuzz**。第二段未出现冲突，树状态与描述相符。

新增（10）：`global.json`、`vue-admin/.npmrc`、`vue-admin/index.html`、`ScrollArea.vue`、`styles/vuetify2-compat.css`、`utils/render.js`、`utils/sanitize.js`、`vite.config.js`、`HangfireDashboardAuthorizationFilter.cs`、`SecurityHeadersMiddleware.cs`。
删除（3）：`babel.config.js`、`public/index.html`、`vue.config.js`（均为 Vue CLI 遗留，由 Vite 方案替代）。

---

## 2. 门禁实测数据

### 2.1 后端构建（`src/api`）

| 门禁 | 命令 | 结果 | 退出码 |
| --- | --- | --- | --- |
| Debug 构建 | `dotnet build FastFrame.sln -c Debug` | **0 个警告 / 0 个错误**（31.71s） | 0 |
| Release 构建 | `dotnet build FastFrame.sln -c Release` | **0 个警告 / 0 个错误**（19.58s） | 0 |

### 2.2 MSTest 全量

命令：`dotnet test FastFrame.Test/FastFrame.Test.csproj -c Debug --logger "trx;LogFileName=ff-mstest-regression.trx" --results-directory /tmp/ff-test-results`

结果：**总计 17 / 通过 8 / 失败 9 / 跳过 0**，退出码 1（仅因存在失败用例）。逐例解析 trx：

| # | 失败用例（类.方法 + DataRow） | 基线要求 | 一致 |
| --- | --- | --- | --- |
| 1 | `FastFrame.Test.AccountTest.TestRegist (test1,123456)` | TestRegist×2 | 是 |
| 2 | `FastFrame.Test.AccountTest.TestRegist (test2,123456)` | 同上 | 是 |
| 3 | `FastFrame.Test.Basis.UserServiceTest.TestCRUD (user1)` | TestCRUD×4 | 是 |
| 4 | `FastFrame.Test.Basis.UserServiceTest.TestCRUD (user2)` | 同上 | 是 |
| 5 | `FastFrame.Test.Basis.UserServiceTest.TestCRUD (user3)` | 同上 | 是 |
| 6 | `FastFrame.Test.Basis.UserServiceTest.TestCRUD (user4)` | 同上 | 是 |
| 7 | `FastFrame.UnitTest.Test_IdGenerate.Test_NewLongId` | Test_NewLongId | 是 |
| 8 | `FastFrame.UnitTest.Test_T4Help.Test_GetClassSummary` | Test_GetClassSummary | 是 |
| 9 | `FastFrame.UnitTest.Test_UserPassword.Test_VerificationPassword (...)` | Test_VerificationPassword | 是 |

**判定**：失败集合与基线**逐例（含 DataRow）一致，无新增、无减少**，不属于回归问题。失败原因与基线同源（测试宿主未注册 `IOptionsMonitor<IdentityConfig>`、百万并发取号重复、硬编码 Windows 路径、DataRow 参数不匹配）。

### 2.3 前端（`src/admin/vue-admin`）

| 门禁 | 结果 | 退出码 | 备注 |
| --- | --- | --- | --- |
| `npm install` | 通过，`added 265 packages in 5s` | 0 | 无 ERESOLVE；未使用 `--legacy-peer-deps` |
| `npm run build` | 通过，`✓ built in 1.41s` | 0 | 仅有 5 条 `INEFFECTIVE_DYNAMIC_IMPORT` 提示（基线同有） |
| `npm run lint` | 通过，**0 error / 0 warning**（无输出） | 0 | — |

**体积对比**（基线由我在「`acb2db2c` + `final-upgrade.patch`」独立重建，实测值与你给的基线完全吻合）：

| 指标 | 基线（升级后、优化前） | 本补丁后 | 变化 |
| --- | --- | --- | --- |
| `dist` 总体积 | **9,408,336 B** | **8,997,943 B** | **−410,393 B（−4.36%）** |
| 入口主 chunk | `index-DDAnLW1k.js` **1,441,194 B（1441.19 kB）** | `index-czEXNpvg.js` **112,242 B（112.24 kB）** | **−1,328,952 B（−92.2%）** |
| 最大 chunk | 1,441,194 B | `vuetify-*.js` 864,554 B | −576,640 B |
| 其余 chunk | 无分包 | `logicflow` 582,374 / `vendor` 456,428 / `Icons` 113,714 / `vue` 37,839（B） | 新增分包 |
| 全部 JS 合计 | 3,808,500 B | 3,845,017 B | **+36,517 B（+0.96%）** |
| 图标字体 | font-awesome×3 + mdi×3 + MaterialIcons-Regular×3 | font-awesome×3 + mdi×3 | 移除 314,500 B（3 个 MaterialIcons-Regular 文件） |

说明：入口 chunk 的大幅下降主要来自 `manualChunks` 重新分包（`vuetify`/`vendor`/`logicflow` 独立），**JS 总量并未下降（略增 0.96%）**，总体积下降主要来自移除 `material-design-icons-iconfont`（314,500 B）与 CSS 变化。这是对"主 chunk 变小"的如实解读。

### 2.4 静态门禁

| 检查项 | 命令/方法 | 结果 |
| --- | --- | --- |
| `Migrations/**` 零改动 | `git status --porcelain -- .../Migrations` + 补丁内路径检索 | **0 / 0** ✅ |
| `bin/obj/node_modules/dist/public/libs/wwwroot/lib` 零改动 | `git status --porcelain` 过滤 | **0** ✅（均为 gitignore 目录） |
| 补丁不含明文口令/私钥/令牌 | 两段补丁新增行正则扫描（`BEGIN PRIVATE KEY`/`MIIC`/`password=`/`secret`/`token=`） | **0 命中** ✅（唯一匹配为 `dto.Password = null`） |
| 补丁文件数 | `git apply --numstat \| wc -l` | 121 / 35 ✅ |
| 补丁行数 | `wc -l optimizations.patch` | **1422** ✅ |
| 禁止路径（bin/obj/node_modules/dist/libs） | 补丁 `diff --git` 路径过滤 | **0** ✅ |
| 代码落点自检 | `StackTrace`/`long.MaxValue`/`MapHangfireDashboard()`/`MigrateAsync`/`nvarchar(max)`/`while (true)`/Query token/`MakePassword`/`class="material-icons"` | 分别为 0/0/0（仅注释行）/0/0/0/0/0（.cs）/0 ✅ |

补充说明：**构建会改写 3 个被仓库跟踪的 XML 文档**（`FastFrame.Application.xml`、`FastFrame.Infrastructure.xml`、`FastFrame.WebHost.xml`，`DocumentationFile` 就地生成）。这是仓库既有习惯，**补丁本身未包含这 3 个文件**；不影响上述门禁结论，但会让"跑完构建后的工作树"多出 3 个修改，已在 §4 作为建议项记录。

### 2.5 发布产物（P1-08 专项）

`dotnet publish FastFrame.WebHost/FastFrame.WebHost.csproj -c Release -o /tmp/ff-publish` 退出码 0：

- `find /tmp/ff-publish -name 'privateKey.key'` → **0 个** ✅
- `publicKey.key` 存在 ✅
- `appsettings.json` 中 `rsaConfig:privateKeyFileName` 为空字符串占位 ✅

---

## 3. 逐条独立验收

> 状态说明：
> - **通过**：结论可由代码/产物离线闭环确证；
> - **不通过**：代码级可确证未满足验收标准；
> - **未覆盖（代码级通过）**：代码核对符合要求，但验收标准含需 MySQL/Redis/登录/浏览器的运行期行为，本机不可执行，按环境限制如实标注**未覆盖**，不据此判通过。

| # | 条目 | 代码级核对 | 运行期 | 结论 | 关键证据 |
| --- | --- | --- | --- | --- | --- |
| 1 | **P0-02** 上传下载鉴权顺序/大小上限/路径穿越/file 直出 | 符合 | 未覆盖 | 未覆盖（代码级通过） | 鉴权在 `Invoke` 最前、任何文件读写在鉴权之后（`ResourceMiddleware.cs:66-72`，401 见 `:403`）；单文件 10MB（`:165-172`，`ResourceOption.FileSizeLimit` 于 `:483`）；请求体 40MB（`Program.cs:85-93`）；分片数 ≤10000（`:197-201`）；`Path.GetFileName` + 基目录前缀校验（`LocalResourceProvider.cs:77-106`，`TrySaveEmptyResource` 同样走该路径）；`/files` 加 `nosniff` 且非内联白名单强制 `attachment`（`Program.cs:356-374`） |
| 2 | **P0-04** `/hangfire` 授权 | 符合 | 未覆盖（无 Redis/管理员） | 未覆盖（代码级通过） | 新增 `HangfireDashboardAuthorizationFilter`，仅 `CurrUser.IsAdmin` 放行（`:11-18`）；`Program.cs:391-394` 挂 `/hangfire` 并注入 Authorization |
| 3 | **P1-01** Release 不回传堆栈 | 符合 | 未覆盖（无 500 实拍） | 未覆盖（代码级通过） | `#if DEBUG/#else` 已删除，统一 `{Message,Code,log_id}`，`StackTrace` 仅存在于日志语句（`ExceptionMiddleware.cs:58-68`）；`grep StackTrace` = 0 |
| 4 | **P1-02** 生产敏感日志与详细错误关闭 | 符合 | 未覆盖（无运行日志） | 未覆盖（代码级通过） | `appsettings.json:4` `Default=Warning`；`EnableDetailedErrors/SensitiveDataLogging` 仅 Development（`Program.cs:156-157`）；log4net 5 个 appender 均加 `20MB/10 份/Composite`（5/5/5 计数） |
| 5 | **P1-03** DTO 不回传口令盐与哈希 + 更新用户不误重置口令 | **不符合** | 不需要（代码路径可确证） | **不通过（阻塞）** | 出口置空已做（`UserService.cs:74-109`），但"不误重置"未成立：`BaseService.cs:390` 的 `input.MapSet(entity)` 在 `OnBeforeUpdate` 之后执行，把 null/空口令写回实体；用户中心 `AccountService.cs:75` 在输入为空时仍进入重置分支。详见 §3.1 |
| 6 | **P1-04** Hub 鉴权 | 符合 | 未覆盖（无 SignalR 连接） | 未覆盖（代码级通过） | `ClientResponse` 非认证连接 `Abort` 且不发布（`MessageHub.cs:27-43`）；`OnConnectedAsync` 无 Cookie 直接 Abort、先判空再取 ToKen、校验失败 Abort（`:46-70`）；64KB 上限 |
| 7 | **P1-05** token 仅 Header + Cookie Secure/SameSite | 符合（有前提） | 未覆盖（无 HTTPS/登录） | 未覆盖（代码级通过） | Query 兜底三行已删除（`AppSessionProvider.cs:93-102`，grep = 0）；Cookie `SameSite=Lax` 恒设、`Secure=Request.IsHttps`（`:60-69`、`:76-81`）；注意：仓库未配置 `ForwardedHeaders`，TLS 在上游终止时 `IsHttps=false`，`Secure`/HSTS 不生效（见 §4 建议）。"仅 Header"严格讲仍保留 Header→Cookie 兜底，这是 SignalR 与 `<img>` 下载所必需，符合实施计划 B3-1 口径 |
| 8 | **P1-07** 动态 LINQ 属性与操作符白名单 | 符合 | 未覆盖（无接口实测） | 未覆盖（代码级通过） | 排序按 `,` 拆分并对 `typeof(T).GetProperties()` 白名单校验，非法段忽略、全非法回退 `Id desc`（`ExpandMethod.cs:42-77`）；比较符白名单 10 项（`:152-156`、`:188-189`）；字段名（含 `A.B`、`;`/`,` 分段）必须命中属性，否则 400（`:195-198`）。前端实际使用的 `in/==/>=/<=/$` 均在白名单内 |
| 9 | **P1-08** 私钥不入产物 | 符合 | 已覆盖（publish） | **通过** | csproj `CopyToOutputDirectory=Never`；`appsettings.json:29` 置空；`RSAProvider.cs:26-34` 缺失即抛清晰异常；发布产物 0 个私钥、公钥存在 |
| 10 | **P1-09** 匿名 `MakePassword` 收口 | 符合 | 未覆盖（接口未实跑） | 未覆盖（代码级通过） | `CommonController.MakePassword` 已删除（`.cs` 检索 0；仅遗留旧生成 XML 文档一处，见 §4）；`Get(int count)` → `Math.Clamp(count,1,100)`（`:28-32`）；`GetPublicKey` 保留 |
| 11 | **P1-11** 启动迁移受控 | 符合 | 未覆盖（无 MySQL） | 未覆盖（代码级通过） | `MigrateAsync` 已移除（源码 grep 0）；改为 `GetPendingMigrationsAsync` 只读检查 + Warning，异常仅记日志不阻断（`ApplicationInitialProvider.cs:47-59`） |
| 12 | **P1-14** 列名修正 | 符合 | 不需运行期 | **通过** | `HasColumnName("nvarchar(max)")` → `HasColumnType("longtext")`，未改列名（`BaseEntityMapping.cs:135-139`）；全仓 grep 0；当前实体无 ≥4000 触发项，模型应无变化 |
| 13 | **P1-17** 编号条件修正 | 符合（代码） | 未覆盖（需业务数据） | 未覆盖（代码级通过） | 条件取反为 `if (!super_code.IsNullOrWhiteSpace())`（`AutoNumberService.cs:59-61`）。**注意**：修正后序列键语义变化（根 `<模块>`、子 `<模块>:<父编码>`），新序列可能从 0 起与历史编号重号，属业务可见变更，上线前必须业务确认（§4） |
| 14 | **P1-18** 会话校验 | 符合 | 未覆盖（无 Redis/DB） | 未覆盖（代码级通过） | 令牌校验结果按 `token+IP` 缓存 30s，仅缓存成功结果，`LogOut` 主动移除（`AppSessionProvider.cs:107-140`、`:82`）；已知限制：踢人后最长 30 秒、多实例窗口更大（计划已记录） |
| 15 | **P1-19** 分页上限 | 符合 | 未覆盖（接口未实跑） | 未覆盖（代码级通过） | `Pagination.MaxPageSize=200`，`PageSize<=0→10`、`>200→200`（`PageList.cs:45,58`）；`ViewModelListAsync` 同样收敛（`BaseService.cs:157-158`） |
| 16 | **P1-20** 导出行数上限 | 符合 | 未覆盖（无 DB） | 未覆盖（代码级通过） | `MaxExportRows=50000`，超限抛 `MsgException`（400），不产出半成品（`ExcelExportProvider.cs:15,110-124`） |
| 17 | **P1-21** 锁未获时报错 | 符合 | 未覆盖（并发未实跑） | 未覆盖（代码级通过） | 未获锁改为 `throw new MsgException("操作正在进行中，请稍后重试")`，删除 `ReturnValue=Task.CompletedTask`（`LockMethodAttribute.cs:74-81`） |
| 18 | **P1-22** 分片合并锁超时 | 符合 | 未覆盖（无 Redis/并发） | 未覆盖（代码级通过） | `while(true)` 已移除（grep 0）；改为 30 次 ×200ms 有界重试并检查 `RequestAborted`，仍未获锁返回 **503** 且不写元数据（`ResourceMiddleware.cs:44-49,297-315,273-277,421`）；`TryCreateLockAsync` 第二参数为"获取等待时长"而非租约，锁仍持有到 Dispose，互斥语义不变 |
| 19 | **P1-24** SPA 回退不误拦 `/api` `/hub` `/files` | 符合 | 未覆盖（无法启动服务） | 未覆盖（代码级通过） | 三条前缀 404 回退 + `MapFallbackToFile("index.html")`（`Program.cs:396-400`），注册在 `MapControllers` 之后、回退顺序为最低优先级。**负向要求满足**；但 `wwwroot/index.html` 目前是 RapiDoc/Swagger 页而非 SPA，见 §4 |
| 20 | **P1-25** `v-html` 清洗覆盖 | 符合 | 未覆盖（无浏览器注入实测） | 未覆盖（代码级通过） | 全仓 6 处 `v-html` 全部经 `sanitize()` → `sanitizeHtml`（`Confirm.vue:10`、`Alert.vue:12`、`RichInput.vue:10`、`MessageList.vue:21-22`、`NotificationList.vue:21`）；`NotifyCenter.js:15` 的 `domProps.innerHTML` 已清洗；`utils/index.js` 的游离 div 只取 `textContent`；新增 `sanitize.js` 禁 `script/style/style 属性`，DOMPurify 默认移除 `on*` 与 `javascript:`；build/lint 通过 |
| 21 | **P1-26** 分包与图标字体 | 符合 | 已覆盖（构建产物） | **通过**（视觉未覆盖） | `vite.config.js:40-51` 增加 `manualChunks`（vue/vuetify/logicflow/vendor）并把阈值降为 1000；移除 `material-design-icons-iconfont`（package.json/lock/main.js/Setting.vue 改 `mdi mdi-check`）；实测 `dist` 无 `MaterialIcons-Regular-*` 字体、`npm ls` 已无该包 |

> 附：补丁还包含未在本次验收清单中的 **P1-06 安全响应头**（`SecurityHeadersMiddleware.cs` 设置 `nosniff`/`X-Frame-Options`/`Referrer-Policy`，非开发环境 HSTS，`EnforceHttps` 默认关闭），代码核对符合计划，未做运行期验证。

### 3.1 阻塞项详证：P1-03 更新用户会覆盖口令

**调用链**（管理员编辑用户）：

```
PUT /api/User  →  BaseCURDController.Put  →  BaseService.UpdateAsync
BaseService.cs:381   await OnBeforeUpdate(entity, input)      // 守卫：after.Password 为空则跳过
BaseService.cs:390   input.MapSet(entity)                    // 全字段赋值，含 Password = null
BaseService.cs:393   repository.UpdateAsync(entity)          // 落库
```

- `OnBeforeUpdate` 的新守卫只阻止"重新生成哈希"，**没有把 `after.Password` 还原为旧值**（`UserService.cs:111-123`）。
- `MapSet` 对同名同类型属性直接 `Assign`，**不做 null 判断**（`ExpresstionExtended.cs:38-42`）。
- 因此 `UserDto.Password` 被置空后（`UserService.cs:74-109`），保存时会写入 `null`（若表单传空串则写入 `""`）。`User.Password` 标注 `[Required]`，实际表现为**更新失败（500）**；若库列可空，则**口令被清空、该用户无法登录**。

**可执行实证**（不依赖数据库，引用构建出的真实程序集）：

```
Password after MapSet(null): [<null>]
Password after MapSet(empty): []
```

**第二条受影响路径**（用户中心保存资料）：`AccountService.UpdateUserInfo`（`AccountService.cs:64-83`）在 `input.Password` 为 null 时，`input.Password != user.Password` 恒为真，进入 `user.Password = input.Password; GeneratePassword();` 分支，**把口令静默重置为空口令的哈希**，原密码随即失效。

**结论**：P1-03 的"出口置空"已完成，但"更新用户不会误重置口令"未完成，且这是实施计划 §7.2 第 3 条明确要求消除的风险点。属于**阻塞级功能缺陷**。

**建议修复方向**（仅建议，未改代码）：在 `OnBeforeUpdate` 中当 `after.Password` 为空时执行 `after.Password = before.Password;`（而不是仅跳过）；`AccountService.UpdateUserInfo` 增加 `!string.IsNullOrEmpty(input.Password)` 守卫；并为"编辑用户后原密码仍可登录""用户中心保存后原密码仍可登录"补 2 条自动化用例。

---

## 4. 问题清单

### 4.1 阻塞（必须修复/决策后才能交付）

| # | 问题 | 影响 | 证据 |
| --- | --- | --- | --- |
| B1 | **P1-03 保存用户会覆盖口令**（管理员编辑 + 用户中心两条路径） | 编辑用户 500 或口令被清空/重置，用户无法登录；现有 17 例单测覆盖不到 | §3.1；`UserService.cs:111-123`、`BaseService.cs:390`、`ExpresstionExtended.cs:38-42`、`AccountService.cs:75` |
| B2 | **P1-17 编号序列语义变化未获业务确认** | 树形实体新编号从 0 起，可能与历史单据重号；补丁自身也标注"未获业务确认前不得合入生产" | `AutoNumberService.cs:59-61`；实施计划 §2.1-4、§7.2-1 |

> B2 属于发布决策前置条件（非代码缺陷）；B1 属于代码缺陷。二者任一未闭环，本次补丁都不应进入发布。

### 4.2 建议（不阻塞本次回归判定，但应在发版前处理或知会）

| # | 问题 | 说明/影响 | 证据 |
| --- | --- | --- | --- |
| S1 | **SPA 回退目标页不是 SPA** | `wwwroot/index.html` 当前是 RapiDoc/Swagger 页面（引用 `/lib/dist/rapidoc-min.js`），仓库内也没有把 `vue-admin/dist` 复制到 `wwwroot` 的构建目标；因此深链刷新会返回 200 但内容是接口文档页。需要部署流程显式拷贝 `dist/*` 到 `wwwroot`，否则 P1-24 只解决了"不误拦后端路径"，没解决"深链返回 SPA" | `src/api/FastFrame.WebHost/wwwroot/index.html`；`Program.cs:400` |
| S2 | **代理场景下 Cookie `Secure` 与 HSTS 不生效** | `Secure = Request.IsHttps`，而仓库未配置 `ForwardedHeaders`；TLS 若在上游网关终止，Kestrel 看到的是 HTTP，`Secure` 不会加、HSTS 头也不会输出。需补 `UseForwardedHeaders` 或在网关侧强制 | `AppSessionProvider.cs:65`；`grep ForwardedHeaders` = 0 |
| S3 | **P1-18 撤销窗口 30 秒** | 令牌校验结果进程内缓存 30s；踢人/登出后最长 30 秒仍可能通过，多实例更明显。需在发布说明告知运维，根治依赖 P0-01 方案 | `AppSessionProvider.cs:107-140` |
| S4 | **并发行为变严** | P1-21 未获锁由"静默成功"变 400；P1-22 合并争锁改 503；涉及树编码重算/批量导入/并发上传的脚本需回归。P1-22 的 30×200ms≈6s 等待也会让慢合并请求更早返回 503 | `LockMethodAttribute.cs:80`；`ResourceMiddleware.cs:309-315` |
| S5 | **下拉/选择器最多 200 条** | `ViewModelListAsync` 与 `Pagination` 统一 200 上限；超过 200 的部门/用户下拉会被截断，需确认无页面依赖更大值 | `PageList.cs:45,58`；`BaseService.cs:158` |
| S6 | **锁文件与 npm 源不一致** | `optimizations.patch` 为 `dompurify`/`@types/trusted-types` 写入的是 `registry.npmmirror.com` 的 `resolved`，而新增的 `.npmrc` 指向 `registry.npmjs.org`；跨环境安装的可复现性与供应链一致性存疑 | `package-lock.json`、`vue-admin/.npmrc` |
| S7 | **构建改写被跟踪的 XML 文档** | `DocumentationFile` 就地生成，跑一次构建就会修改 `FastFrame.Application.xml` 等 3 个被跟踪文件（本次为 +135/−17），容易误入提交。属仓库既有习惯，非本补丁引入 | `git diff --stat -- '*.xml'` |
| S8 | **`/files` 仍可匿名直出** | P0-02 只加登录校验于 `/resources/*`；`/files/{随机名}` 仍匿名可读（随机名/原文件名）。本次只加了 `nosniff` 与非图片 `attachment`，未做资源归属/租户 ACL（计划明确不在范围） | `Program.cs:356-374` |
| S9 | **遗留文档仍含已删除接口** | `FastFrame.Application.xml` 仍有 `CommonController.MakePassword` 说明（构建后会被重新生成清掉）；不影响运行与安全 | `grep MakePassword src/api` = 1（XML） |
| S10 | **P1-08 "启动即失败"描述不准确** | `RSAProvider` 为 `AddSingleton` 懒加载，未配私钥时应用能启动，失败发生在首次解析（登录页 `getPublicKey`/登录解密）。部署手册应写"登录不可用"而非"应用起不来" | `RSAServiceCollectionExtensions.cs:11`；`RSAProvider.cs:18-27` |

---

## 5. 「无基线之外新增失败」的明确判定

| 维度 | 是否新增失败 | 依据 |
| --- | --- | --- |
| 后端 Debug/Release 构建 | **否** | 均 0 错误 0 警告，退出码 0 |
| MSTest 全量 | **否** | 17/8/9，失败用例集合（含 DataRow）与基线逐例一致，无新增、无减少 |
| 前端 install/build/lint | **否** | 三项退出码均为 0，lint 0 error/0 warning |
| 静态门禁 | **否** | 迁移 0 改动、产物目录 0 改动、补丁无密钥、文件数/行数一致 |
| 功能回归（代码审查补充） | **是（1 项）** | P1-03 引入"保存用户覆盖口令"缺陷，属测试未覆盖的新增功能问题 |

**判定：满足「无基线之外新增失败」的门禁口径；但整体回归仍为不通过**，因为 P1-03 的验收项不通过。换言之：本次补丁"没有把基线里已经失败的测试变得更多"，但"引入了基线测试覆盖不到的新缺陷"。

---

## 6. 未覆盖项（环境限制，如实标注）

以下均因本机无 MySQL / Redis / 可登录账号，或需要真实浏览器交互而**未执行**，不以代码核对替代运行验证：

1. 所有接口级行为：上传/下载/分片上传、401/400/503 响应、Hangfire 面板匿名/管理员访问、SPA 深链刷新、`/api` 不存在路由 404。
2. 登录/登出/刷新与 Cookie 属性实拍（HTTP/HTTPS 两种拓扑）、SignalR 匿名连接被断开、踢人后 30 秒窗口。
3. 动态排序/筛选的真实 SQL 与前端各筛选面板点测；分页 200 上限、导出 5 万行上限。
4. 启动期迁移只读检查（`__EFMigrationsHistory` 不变）、pending 迁移日志。
5. 用户列表/详情不返回口令、编辑用户后原密码仍可登录（若环境可用，本条按当前代码预期会**失败**，见 §3.1）。
6. 浏览器注入 `<img src=x onerror=alert(1)>` 的 XSS 实测；登录页/列表页/流程设计器/富文本的渲染与图标视觉检查。
7. 生产日志级别、EF 敏感数据日志、log4net 滚动策略的运行期效果。

---

## 7. 复现命令（本次实际执行）

```bash
# 1) 基线
git clone -q /workspace/FastFrame-ur96lvk5 FastFrame
cd FastFrame && git switch -c regression-check acb2db2c
git rev-parse HEAD   # acb2db2c3002035786a1fda123865bfdda7043fc

# 2) 补丁（先 check 再 apply，记录退出码）
git apply --check --whitespace=nowarn .../fastframe-upgrade/final-upgrade.patch   # 0
git apply --whitespace=nowarn .../fastframe-upgrade/final-upgrade.patch           # 0
git apply --check --whitespace=nowarn .../delivery/optimizations.patch            # 0
git apply --whitespace=nowarn .../delivery/optimizations.patch                    # 0
git status --porcelain -uall | wc -l                                             # 144

# 3) 后端门禁
cd src/api
dotnet build FastFrame.sln -c Debug
dotnet build FastFrame.sln -c Release
dotnet test FastFrame.Test/FastFrame.Test.csproj -c Debug \
  --logger "trx;LogFileName=ff-mstest-regression.trx" --results-directory /tmp/ff-test-results
dotnet publish FastFrame.WebHost/FastFrame.WebHost.csproj -c Release -o /tmp/ff-publish

# 4) 前端门禁
cd src/admin/vue-admin
npm install && npm run build && npm run lint
du -sb dist

# 5) 基线体积复测（独立克隆 + 仅第一段补丁）
git clone -q FastFrame baseline && cd baseline && git checkout -q acb2db2c
git apply .../fastframe-upgrade/final-upgrade.patch
cd src/admin/vue-admin && npm install && npm run build && du -sb dist   # 9,408,336
```

---

## 8. 最终判定

- **回归结论：不通过（不可交付）**。阻塞项 B1（P1-03 口令覆盖）必须修复并补回归用例；B2（P1-17 编号语义）必须完成业务确认后才能进入发布。
- 门禁侧：**无基线之外新增失败**，构建/单测/前端/静态四类门禁全部达标，MSTest 失败集合与基线完全一致。
- 修复 B1 后建议仅复跑：MSTest 全量 + 用户保存/登录相关新增用例 + 前端 build/lint（B1 改动集中在后端 Application 层，不涉及前端产物），无需重做补丁可应用性以外的全量体积测量。
