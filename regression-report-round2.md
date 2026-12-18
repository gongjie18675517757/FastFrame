# FastFrame 优化补丁 第二轮独立回归报告（P1-03 修复复验）

| 项目 | 内容 |
| --- | --- |
| 复验对象 | 基线 `acb2db2c` + `final-upgrade.patch`（121 文件）+ **新** `optimizations.patch`（36 文件 / 1487 行 / +517 −114） |
| 补丁来源 | `/trae/shared/.../delivery/optimizations.patch`；`snapshots/fix-regression-1.patch` 与其**逐字节相同**（`cmp` = IDENTICAL） |
| 执行方式 | 重新克隆、重新应用、重新跑门禁；P1-03 用**我方自建**可执行 harness 验证（未复用开发 harness） |
| 执行日期 | 2026-12-18 |
| **第二轮结论** | **通过 / 可交付（附条件）**：P1-03 阻塞缺陷已真正消除；全量门禁与 21 条验收复核无新增问题 |

---

## 0. 结论摘要

1. **P1-03 已修复且修法正确**：`BaseService` 新增映射后钩子 `OnAfterUpdateMap`（默认 no-op），`UserService` 覆写为"入参口令为空时用 `prev.Password` 回写"；`AccountService.UpdateUserInfo` 增加空口令守卫。`MapSet` 实现**零改动**，全局语义不变；钩子虽在通用 `UpdateAsync` 中调用，但**仅 `UserService` 覆写**，实际影响面只限用户更新。
2. **自建实证全部通过**：null / 空串两种输入保持原哈希与原盐、旧密码仍可登录；新密码正常重置且旧密码失效；响应出口仍置空口令；直接调用 `MapSet` 仍按原语义覆盖（证明未改全局行为）。
3. **全量门禁与第一轮一致且全绿**：补丁两段 `--check`/`apply` 均退出 0；Debug/Release 0 错 0 警；MSTest **17/8/9** 失败集合逐例一致；前端 install/build/lint 通过；`dist` 8,997,943 B、入口 112,242 B；静态门禁全绿；发布产物无私钥。
4. **遗留**：仍需联调环境验证真实落库/接口行为（本机无 MySQL/Redis）；P1-17 编号语义变化仍需业务确认（既有发布前置，非本轮回归失败）；第一轮的 10 项非阻塞建议仍在。

---

## 1. 被测物与补丁应用

### 1.1 环境（与第一轮相同）

.NET SDK 11.0.101（`global.json` 固定）、Node v22.23.4 / npm 10.9.9、Linux；**无 MySQL / Redis / Docker**。回归工作树 `/workspace/regression/work2/FastFrame`（分支 `regression-r2`，非 detached HEAD）；原工作区 `/workspace/FastFrame-ur96lvk5` 未改动。

### 1.2 补丁应用（先 `--check` 再应用）

| 补丁 | `--check` | `apply` | 文件数 | 行数 | 变更 |
| --- | --- | --- | --- | --- | --- |
| `final-upgrade.patch` | **0** | **0** | 121 | 23996 | +4986 / −14382 |
| 新 `optimizations.patch` | **0** | **0** | **36** | **1487** | +517 / −114 |

- 与描述「36 文件 / 1487 行」**完全一致**；无冲突、无 fuzz。
- **树状态**：应用后（构建前）`git status --porcelain -uall` 共 **145** 条（第一轮 144 + 新增 `AccountService.cs` 1 条），与两段补丁路径集合（含 1 处重命名）**逐条对应，无多余文件**。
- 构建后多出 3 个被跟踪的 XML 文档（`FastFrame.Application.xml` 等，`DocumentationFile` 就地生成），属仓库既有习惯，**不在补丁内**。
- 说明：描述中的提交区间 `5a2bc3e..4d2cea9` 在本仓库不存在（`git cat-file` 报 not a valid object），无法独立核验；但补丁内容、文件数、行数与应用结果均符合描述，不影响门禁。
- **与第一轮差异**：对两轮工作树做 `diff -rq`（排除 bin/obj/node_modules/dist），仅 `BaseService.cs`、`UserService.cs`、`AccountService.cs` 三个文件不同，其余补丁内容与第一轮完全一致。

---

## 2. P1-03 修复复核

### 2.1 修法结构（代码级）

| 位置 | 改动 |
| --- | --- |
| `BaseService.cs:372-384` | 新增 `protected virtual void OnAfterUpdateMap(TEntity entity, TEntity prev, TDto input) { }` —— **默认 no-op** |
| `BaseService.cs:391-407` | `prev` 在 `OnBeforeUpdate` **之前**快照；`input.MapSet(entity)` **之后**调用 `OnAfterUpdateMap`，再 `OnUpdateing` |
| `UserService.cs:125-135` | 覆写：`string.IsNullOrEmpty(input.Password)` 时 `entity.Password = prev.Password; input.Password = null;` |
| `AccountService.cs:75-82` | 用户中心保存：`!string.IsNullOrEmpty(input.Password) && input.Password != user.Password` 才进入重置/踢 token 分支 |

经 `grep -rn "OnAfterUpdateMap" src/api` 确认：定义 1 处、调用 1 处（`BaseService.UpdateAsync`）、覆写**仅** `UserService`，无其他服务受影响；`ExpresstionExtended.cs`（`MapSet` 实现）`git diff` = **0 改动**；`UpdateAsync` 无任何子类覆写。

### 2.2 自建可执行实证（引用真实构建产物，非开发 harness）

harness 复刻 `BaseService.UpdateAsync` 的映射段：`prev = entity.MapTo<User,User>()` → `OnBeforeUpdate` → `dto.MapSet(user)` → `OnAfterUpdateMap`，通过反射调用真实 `UserService` 的受保护方法。

| 输入 `Password` | 哈希 | 盐（EncryptionKey） | 旧密码校验 | 新密码校验 | `dto.Password` 输出 |
| --- | --- | --- | --- | --- | --- |
| `null` | **保持** | 保持 | **通过** | — | `null` |
| `""`（空串） | **保持** | 保持 | **通过** | — | `null` |
| `"NewPwd456"` | **已变化** | 变化 | **失败（预期）** | **通过** | 哈希（PUT 无响应体，不外泄） |

补充断言：

- 直接 `new UserDto{Password=null}.MapSet(user)` 仍把 `user.Password` 置为 `null` → **证明 `MapSet` 全局语义未被修改**，修复是"映射后回写"而非篡改通用映射。
- `ClearSensitive(dto)` 后 `dto.Password == null` → 出口不回传哈希（列表/详情/用户中心返回值均走该路径）。
- 全部 11 项断言 `PASS`，`SUMMARY fails=0`。

### 2.3 三条修法是否真正消除覆盖路径

| 路径 | 第一轮问题 | 本轮结论 |
| --- | --- | --- |
| `PUT /api/User`（管理员编辑） | `MapSet` 把 null/空写入口令 | **已消除**：`OnAfterUpdateMap` 在 `MapSet` 后用快照回写；入参空前后的哈希、盐、可登录性均已实证保持 |
| 用户中心 `UpdateUserInfo` | 空口令恒进入重置分支 | **已消除**：守卫要求非空；且 `SetUserAllTokenFailure` 在 if 内，**未改密码不会误踢 token** |
| 新密码场景 | 需正常重置 | **保持**：`OnBeforeUpdate` 生成新哈希，钩子不干预；新密码可登录、旧密码失效 |
| 响应回传哈希 | 出口泄露 | **未回退**：`ClearSensitive` 仍在 `OnGeting`/`OnGetListing` 生效；管理端 PUT 无响应体，用户中心返回 `GetCurrentAsync()` 已置空 |

> 说明：钩子位于通用 `UpdateAsync`，理论上是所有实体的扩展点；因默认空实现且仅 `UserService` 覆写，**实际行为变化只发生在用户更新路径**。后续若有其它实体需要"空值不覆盖"，可在各自服务覆写该钩子，语义清晰。

---

## 3. 全量门禁实测

### 3.1 后端构建

| 门禁 | 结果 | 退出码 |
| --- | --- | --- |
| Debug 构建 | **0 警告 / 0 错误**（28.09s） | 0 |
| Release 构建 | **0 警告 / 0 错误**（14.11s） | 0 |

### 3.2 MSTest 全量

`dotnet test FastFrame.Test/FastFrame.Test.csproj -c Debug` → **总计 17 / 通过 8 / 失败 9 / 跳过 0**（2s）。

失败用例（trx 逐例解析）与基线完全一致：

1. `FastFrame.Test.AccountTest.TestRegist (test1,123456)`
2. `FastFrame.Test.AccountTest.TestRegist (test2,123456)`
3. `FastFrame.Test.Basis.UserServiceTest.TestCRUD (user1)`
4. `FastFrame.Test.Basis.UserServiceTest.TestCRUD (user2)`
5. `FastFrame.Test.Basis.UserServiceTest.TestCRUD (user3)`
6. `FastFrame.Test.Basis.UserServiceTest.TestCRUD (user4)`
7. `FastFrame.UnitTest.Test_IdGenerate.Test_NewLongId`
8. `FastFrame.UnitTest.Test_T4Help.Test_GetClassSummary`
9. `FastFrame.UnitTest.Test_UserPassword.Test_VerificationPassword (...)`

**无新增、无减少**，不构成回归。

### 3.3 前端与体积

| 门禁 | 结果 | 退出码 |
| --- | --- | --- |
| `npm install` | 通过（265 packages） | 0 |
| `npm run build` | 通过（1.42s，仅 5 条基线已有的 `INEFFECTIVE_DYNAMIC_IMPORT` 提示） | 0 |
| `npm run lint` | 通过，0 error / 0 warning | 0 |

| 指标 | 基线（独立重建） | 本轮 | 变化 |
| --- | --- | --- | --- |
| `dist` 总体积 | 9,408,336 B | **8,997,943 B** | −410,393 B（−4.36%） |
| 入口 chunk | 1,441,194 B（1441.19 kB） | **112,242 B（112.24 kB）** | −92.2% |
| 全部 JS 合计 | 3,808,500 B | 3,845,017 B | +0.96% |
| `MaterialIcons-Regular-*` | 3 个（314,500 B） | **0** | 已移除 |

与第一轮数值**完全一致**（本轮 P1-03 修复只涉及后端 Application 层，预期前端产物不变）。

### 3.4 静态门禁与发布产物

| 检查项 | 结果 |
| --- | --- |
| `Migrations/**` 改动 | **0** ✅ |
| `bin/obj/node_modules/dist/public/libs/wwwroot/lib` 改动 | **0**（均为 gitignore） ✅ |
| 补丁内明文口令/私钥/令牌 | **0**（唯一命中为 `dto.Password`/`entity.Password` 等代码标识） ✅ |
| 补丁文件数 / 行数 | **36 / 1487**，与描述一致 ✅ |
| 补丁含禁止路径 | **0** ✅ |
| 文件落点自检 | `StackTrace` 0、`long/int.MaxValue` 0、`MigrateAsync` 0、`nvarchar(max)` 0、`while(true)` 0、Query token 0、`MakePassword`(.cs) 0、`class="material-icons"` 0、`v-html` 6 处全部经 `sanitize` ✅ |
| `dotnet publish -c Release` | 退出 0；`privateKey.key` **0 个**；`publicKey.key` 存在 ✅ |

---

## 4. 21 条验收复核（第二轮）

除 P1-03 外，其余 20 项对应代码与第一轮**逐字一致**（见 §1.2 的两树 diff），本轮重新执行了落点 grep 与产物检查，结论维持第一轮；受环境限制的运行期行为仍标注未覆盖。

| # | 条目 | 本轮结论 | 复核要点 |
| --- | --- | --- | --- |
| 1 | P0-02 上传下载鉴权/大小/穿越/file 直出 | 未覆盖（代码级通过） | 鉴权先于一切文件读写；`FileSizeLimit`(10MB)、`MaxRequestBodySize`(40MB)、分片≤10000；`Path.GetFileName`+基目录前缀校验；`/files` nosniff+附件下载 |
| 2 | P0-04 `/hangfire` 授权 | 未覆盖（代码级通过，需 Redis） | 仅 `IsAdmin` 放行，`/hangfire` 注入 Authorization |
| 3 | P1-01 Release 不回传堆栈 | 未覆盖（代码级通过） | 统一文案+`log_id`，`StackTrace` 仅日志 |
| 4 | P1-02 生产敏感日志关闭 | 未覆盖（代码级通过） | `Default=Warning`；EF 详细错误/敏感日志仅 Development；log4net 5 appender 滚动 |
| 5 | **P1-03 口令出口与更新** | **通过（代码级 + 离线实证）** | 见 §2；三种输入实证全通过 |
| 6 | P1-04 Hub 鉴权 | 未覆盖（代码级通过） | 匿名连接 Abort、未认证不发布、64KB 限长 |
| 7 | P1-05 token 仅 Header + Cookie Secure/SameSite | 未覆盖（代码级通过，有前提） | Query 兜底 0；`SameSite=Lax`；`Secure=IsHttps`（代理场景限制见 §5） |
| 8 | P1-07 动态 LINQ 白名单 | 未覆盖（代码级通过） | 排序属性白名单、比较符白名单、字段名校验 |
| 9 | P1-08 私钥不入产物 | **通过** | publish 实测 0 私钥、公钥存在 |
| 10 | P1-09 匿名 MakePassword 收口 | 未覆盖（代码级通过） | `.cs` 0 引用；`count` 1..100 |
| 11 | P1-11 启动迁移受控 | 未覆盖（代码级通过，需 DB） | 仅 `GetPendingMigrationsAsync` 只读 + Warning |
| 12 | P1-14 列名修正 | **通过** | `HasColumnType("longtext")`，grep 0 |
| 13 | P1-17 编号条件修正 | 未覆盖（代码级通过，需业务数据） | 条件取反；编号语义变化仍需业务确认 |
| 14 | P1-18 会话校验 | 未覆盖（代码级通过，需 Redis/DB） | 30s 成功缓存、登出移除 |
| 15 | P1-19 分页上限 | 未覆盖（代码级通过） | `MaxPageSize=200`，0→10 |
| 16 | P1-20 导出行数上限 | 未覆盖（代码级通过，需 DB） | 50000 行抛 400 |
| 17 | P1-21 锁未获时报错 | 未覆盖（代码级通过） | 抛 `MsgException`，删除静默 ReturnValue |
| 18 | P1-22 分片合并锁超时 | 未覆盖（代码级通过，需 Redis） | 30×200ms 有界重试，超时 503，`while(true)` 0 |
| 19 | P1-24 SPA 回退不误拦 | 未覆盖（代码级通过，无法启动） | 三条前缀 404 + `MapFallbackToFile`；`index.html` 非 SPA 问题仍在 |
| 20 | P1-25 `v-html` 清洗覆盖 | 未覆盖（代码级通过） | 6/6 经 `sanitize`，`NotifyCenter` innerHTML 已清洗 |
| 21 | P1-26 分包与图标字体 | **通过** | 体积/字体实测达标 |

汇总：**代码级符合 21/21**；**P1-03 由第一轮"不通过"转为"通过"**；完全离线闭环 4 项（P1-03、P1-08、P1-14、P1-26）；其余 17 项运行期未覆盖。

---

## 5. 遗留问题与未覆盖项

### 5.1 既有发布前置（非本轮回归失败）

- **P1-17 编号序列语义变化**：修正后树形编号按父节点独立、新序列可能从 0 起与历史编号重号，补丁自身也标注"未获业务确认前不得合入生产"。需业务侧确认编号策略后才能发布。

### 5.2 非阻塞建议（与第一轮一致，未变化）

| # | 问题 | 影响 |
| --- | --- | --- |
| S1 | `wwwroot/index.html` 是 RapiDoc 而非 SPA，仓库无把 `dist` 复制到 `wwwroot` 的构建目标 | 深链刷新返回接口文档页；需部署流程拷贝 `dist/*` |
| S2 | 未配置 `ForwardedHeaders` | TLS 在上游终止时 Cookie `Secure` 与 HSTS 不生效 |
| S3 | P1-18 令牌缓存 30s | 踢人后最长 30 秒仍可通过（多实例更明显） |
| S4 | P1-21/P1-22 行为变严 | 树重算并发变 400、合并争锁变 503，导入/上传脚本需回归 |
| S5 | 下拉/选择器最多 200 条 | 超过 200 的部门/用户下拉会被截断 |
| S6 | 锁文件 `resolved` 指向 npmmirror，而 `.npmrc` 指向 npmjs | 跨环境安装的供应链一致性 |
| S7 | 构建改写 3 个被跟踪 XML 文档 | 容易误提交，属仓库既有习惯 |
| S8 | `/files` 仍可匿名直出 | 仅加 nosniff/attachment，未做资源 ACL（计划明确不在范围） |
| S9 | 旧 XML 文档仍含已删除 `MakePassword` 说明 | 构建后消失，不影响运行 |
| S10 | P1-08 实际是"首次解析 RSAProvider 失败"而非"启动即失败" | 部署手册应写明"登录不可用" |

### 5.3 未覆盖（环境限制）

1. 真实数据库落库后的"编辑用户不丢口令"与用户中心保存（本轮用映射层实证替代，**未执行真实 UPDATE**）。
2. 所有接口级响应（401/400/503、导出上限、分页上限、Hangfire、SPA 深链）。
3. 登录/登出/Cookie 属性实拍、SignalR 匿名断开、30 秒撤销窗口。
4. 启动期迁移只读检查与 pending 日志。
5. 浏览器 XSS 注入实测与页面渲染/图标视觉检查。

---

## 6. 最终判定

**第二轮回归通过，可交付。**

- 第一轮唯一的阻塞代码缺陷 **P1-03 已真正修复**：修法没有改 `MapSet` 全局语义、钩子默认 no-op 且仅用户服务覆写，null/空串/新密码三种输入由我方独立实证全部符合预期，出口不回传哈希，用户中心未改密码不重置、不误踢 token。
- 全量门禁与第一轮完全一致且全绿：**无基线之外新增失败**。
- 交付前仍需：① P1-17 编号策略业务确认（既有前置）；② 在具备 MySQL/Redis 的联调环境补做 §5.3 的运行期验证；③ 处理 §5.2 的非阻塞建议（至少 S1、S2、S6 建议在本版本知会或修复）。

> 第一轮报告保留在 `regression-report.md` 作为过程记录；本文件为第二轮结论，二者冲突时以本文件为准。
