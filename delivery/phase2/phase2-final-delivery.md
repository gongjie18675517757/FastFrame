# FastFrame 阶段二（M1–M6）最终交付与复盘

| 项 | 值 |
| --- | --- |
| 版本 | Phase 2：低代码支撑能力 6 项（M1–M6），范围 D 全量 |
| 上游基线 | `master` @ `acb2db2c` + `final-upgrade.patch` + `optimizations.patch` |
| PHASE2_BASE | 提交 `dfd870cadc1aa58b9d2472123e3897dcf45e564c`，tree `a9499edb2a6a345e888e0f2a5e2ba19196d6ed7a` |
| 最终提交 | `ce106a01c38505c96245e642c844fea6ba1d9cb4`（分支 `phase2-m1-m6-fix`，本地未推送） |
| **最终 tree** | **`14db08768e7d68974af14430712d18e2752f7091`** |
| 交付判定 | **通过，可交付**（附运行期未覆盖声明，见 §2、§4.3） |
| 环境限制 | 无 MySQL / 无 Redis / 未执行迁移 / 未启动 WebHost / 未开浏览器；所有 L5/L6 项均未覆盖 |
| 纪律 | 未改 `Migrations/**`、未生成迁移、未执行 EF/DDL、未交付裸 SQL、未推远端、未改仓库源码（除交付文档） |

---

## 1. 交付清单

| # | 交付物 | 路径 | 说明 |
| --- | --- | --- | --- |
| 1 | 架构优化方案 | `lowcode-arch/architecture-optimization.md` | 目标架构 L0–L5、6 个关键设计决策、兼容与回退策略 |
| 2 | 能力缺口清单 | `lowcode-arch/gap-list.md` | G-01…G-23（P0 6 / P1 9 / P2 8），含代码证据与工作量 |
| 3 | 本版本范围 | `lowcode-arch/phase2-scope.md` | M1–M6 范围、顺序、依赖、验证方式、开关与迁移命令 |
| 4 | 执行计划与门禁 | `lowcode-arch/phase2-execution-plan.md` | 6 批拆分、验收门禁、文件冲突矩阵、风险回退 |
| 5 | **6 项功能说明** | `lowcode-delivery/phase2-summary.md` | 每项"改动前→改动后"、开关、新增端点/字段、明确不做 |
| 6 | **验证报告（开发侧）** | `lowcode-delivery/phase2-verification.md` | 逐批门禁、trx 失败集合、补丁 tree、静态自检 |
| 7 | **验证报告（独立 v2）** | `lowcode-delivery/phase2-independent-regression-v2.md` | 独立复验：干净基线复现、P-01～P-08 复核、R-1～R-4 |
| 8 | **6 个独立补丁** | `lowcode-delivery/patches/phase2-m1.patch` … `phase2-m5.patch`、`phase2-m6.patch`（共 6 个，执行序 M1→M6→M2→M3→M4→M5） | 增量补丁，可在各自批次树 `-R` 回退 |
| 9 | **累积补丁** | `lowcode-delivery/patches/phase2-cumulative.patch` | `PHASE2_BASE → M5`，应用后 tree = `14db0876…` |
| 10 | 批次快照 | `lowcode-delivery/snapshots/phase2-after-mX.patch` | 各批累积差异，防中断 |
| 11 | EF 迁移命令 | `lowcode-delivery/phase2-migration-commands.md` | 只含命令与审核要点，**无迁移文件、无裸 SQL** |
| 12 | 待确认事项 | `lowcode-delivery/phase2-pending-confirmations.md` | 并发语义、覆盖表收敛、回填、审计口径等 |
| 13 | **四份大型模块设计** | `lowcode-arch/designs/form-designer.md`、`list-page-designer.md`、`flow-designer-refactor.md`、`plugin-marketplace.md` | 下一版本（S3/S4）输入，本版本未实施 |
| 14 | 本文件 | `lowcode-delivery/phase2-final-delivery.md` | 交付汇总 + 复盘 + 待确认清单 |

补丁完整性（SHA256，与两份验证报告逐字一致）：

| 补丁 | SHA256 |
| --- | --- |
| phase2-m1.patch | `d8aa99067cec18cb2626bc43187dac70228d5a8f28ad48e1d8e12662bdfac900` |
| phase2-m6.patch | `fb539e0f8d013a27680dee836a52ea76d47f31bc261c2703a9738bffb30ed30c` |
| phase2-m2.patch | `c17edbd9dbe1572515fbdb0ed473f65a6860af0b8b76870b3392478bb9c7e966` |
| phase2-m3.patch | `01aa96795a00e08cf19e54453259d47a36e92dad6a79e46490222bc9e8d6b835` |
| phase2-m4.patch | `4f4cafe6bb94cd4ebe1ed6df2edb80acbecd543044567568b8ade930fb7b2a4f` |
| phase2-m5.patch | `f7f43a60515bca58074c2a825aaba8aa983532f2efc1a6891d7ae9bf224bfbcc` |
| phase2-cumulative.patch | `c6751f2269be0d8a006b3134fe1272c1bc63a6ad1a0fdc09792e6c026dc27bdf` |

批次提交：M1 `d31866f`、M6 `d153177`、M2 `2f33876`、M3 `b722939`、M4 `c3e4699`、M5 `ce106a0`。

---

## 2. 逐项状态（M1–M6）

图例：✅ 已实现（代码落地）｜✅ 已验证（L1 静态 / L2 构建 / L3 单测 / L4 前端）｜⛔ 运行期未覆盖（需 MySQL+Redis+迁移+双租户）

### M1 元数据契约加固与版本化（G-02）

| 项 | 内容 |
| --- | --- |
| 目标 | 元数据带版本/ETag/扩展位，前端缓存可精准失效 |
| 开关 | `Feature:MetaVersioning`，**默认 `true`**；关闭：不写 ETag、不处理 `If-None-Match` |
| 新增端点/字段 | 端点不变（`GET /api/Common/ModuleStruts/{typeName}` 增 `ETag`/304）；`ModuleStruct` +`Version`/`SchemaRevision`/`Tenant_Id`/`AllowImport`；`ModuleFieldStrut` +`DataType`/`Widget`/`Props`/`OrderVal`/`Permission`/`Ext`；`ModuleFieldRule` +`Message`；新增纯函数 `MetadataVersion`、`ETagMatcher` |
| 状态 | ✅ 已实现；✅ 已验证（契约字段全为新增、Debug/Release 0/0、`MetadataVersion_ChangesWhenRulesChange` 与 `ETagMatcher_MatchesMultiValueWeakTagAndStar` 两例通过、API 动作 66→70 无删除）；⛔ 运行期未覆盖（真实 304 协商、前端 `name@version` 缓存命中与回退） |

### M6 租户上下文与附件租户隔离（G-13、G-08）

| 项 | 内容 |
| --- | --- |
| 目标 | 租户成为一等上下文；缓存/附件有租户命名空间；附件按租户隔离且存量可访问 |
| 开关 | `Feature:TenantNamespace`，**默认 `false`**；关闭：缓存无租户段、附件写旧路径；**读取双探与跨租户校验仍生效** |
| 新增端点/字段 | 无新端点；`Resource.Tenant_Id`（可空，长度 25）+ 索引（手写 partial 映射，模板映射零改动）；新增 `ITenantContext`/`TenantContextMiddleware` |
| 状态 | ✅ 已实现；✅ 已验证（0/0 构建、映射与模板零 diff、P-01 null→404 落点确认）；⛔ 运行期未覆盖（跨租户 404、双探回退、同租户 MD5 去重、租户目录、存量老文件） |

### M2 元数据覆盖层与双源合并（G-01）

| 项 | 内容 |
| --- | --- |
| 目标 | 元数据可持久化/覆盖/按租户差异化/可失效，反射退化为 Base 源 |
| 开关 | `Feature:MetaOverlay`，**默认 `false`**；关闭：只走反射源（仍经解析器与缓存） |
| 新增端点/字段 | `PATCH /api/studio/metadata/{module}`（权限键 `StudioMetadata.Update`）；新表 `Metadata_ModuleMeta`、`Metadata_FieldMeta`、`Metadata_FieldRuleMeta`；新项目 `FastFrame.Metadata` |
| 状态 | ✅ 已实现（含 P-02：`DataBase.Set<T>()` 直连全局行、显式 `Tenant_Id=null`、一次提交）；✅ 已验证（21 文件 +1352/−274、依赖方向无 Application 引用、构建 0/0）；⛔ 运行期未覆盖（覆盖层读取、双源合并、连续 PATCH 不重复插入、ETag 变化、默认值不丢失） |

### M3 服务端校验规则执行（G-04）

| 项 | 内容 |
| --- | --- |
| 目标 | 校验成为服务端强制点，错误可定位到字段 |
| 开关 | `Feature:ServerValidation:Modules`，**默认 `[]`（全关）** |
| 新增端点/字段 | 无新端点；错误体扩展 `{Message, Code:-3, Errors:[{Field,Message}]}`，原 `MsgException` 体不变；`FieldRuleMeta.Message` 生效 |
| 状态 | ✅ 已实现（`AddAsync`/`UpdateAsync` 在 `MapTo/MapSet` **之前**校验；`IServiceProvider` 可选解析，未新增构造依赖）；✅ 已验证（7 文件 +337/−1、构建 0/0、未改前端校验）；⛔ 运行期未覆盖（400 状态与 `Errors` 字段、自定义提示文案、合法数据落库） |

### M4 业务数据变更审计（G-06）

| 项 | 内容 |
| --- | --- |
| 目标 | 关键模块增删改字段级留痕，可按单据追溯 |
| 开关 | `Feature:Audit:Modules`，**默认 `[]`（全关）** |
| 新增端点/字段 | `GET /api/AuditLog/List`（权限键 `AuditLog.List`）；新表 `Basis_AuditLog` |
| 状态 | ✅ 已实现（只读 `OriginalValues/CurrentValues` 做 diff，**未改 `State = Modified` 全列覆盖语义**；提交后事件写入、异常吞掉不影响业务；敏感字段脱敏；P-03 按租户过滤）；✅ 已验证（8 文件 +500/−1、构建 0/0、语义红线静态确认）；⛔ 运行期未覆盖（落库、diff、脱敏、`Batch_Id`、回滚无痕、100 次更新性能、并发） |

### M5 Excel 导入（G-07）

| 项 | 内容 |
| --- | --- |
| 目标 | 任意模块"下载模板 → 上传 → 校验报告 → 事务导入" |
| 开关 | `Feature:ExcelImport:Enabled` **默认 `false`** + `Feature:ExcelImport:Modules` **默认 `[]`**；前端按钮看 `ModuleStrut.AllowImport` |
| 新增端点/字段 | `GET /api/Import/Template`、`POST /api/Import/Upload`（权限键 `Import.Import`）；前端 `ListPageCore` 工具条按钮 + 结果弹窗（内容已转义） |
| 状态 | ✅ 已实现（模板复用导出列定义、严格表头、5000 行上限/500 行每批、默认整单事务、`skip_error_rows` 分批、错误上限 200、文件字段明确提示）；✅ 已验证（5 文件 +874/−0、lint 0/0、build 通过、`dist` 8,999,033 B）；⛔ 运行期未覆盖（实际导入、整单回滚、关联名解析、导入按钮显示） |

**汇总**：6 项全部 ✅ 已实现、✅ 通过 L1–L4 门禁；**全部 6 项均含运行期未覆盖项**（无数据库/缓存环境所致），不得据静态结论判"功能已验收"。

---

## 3. 门禁结论

### 3.1 构建、测试、前端

| 门禁 | 基线 | 最终 tree `14db0876…` | 判定 |
| --- | --- | --- | --- |
| Debug 构建 | 0 警告 / 0 错误 | 0 警告 / 0 错误 | 通过 |
| Release 构建 | 0 警告 / 0 错误 | 0 警告 / 0 错误 | 通过 |
| MSTest | 17 / 通过 8 / 失败 9 | **19 / 通过 10 / 失败 9** | 通过（失败集合逐字一致，新增 2 例全通过） |
| 前端 lint | 0 error / 0 warning | 0 error / 0 warning | 通过 |
| 前端 build | 成功，5 条既有 `INEFFECTIVE_DYNAMIC_IMPORT`，`dist` 8,997,943 B | 成功，同样 5 条，`dist` 8,999,033 B（+1,090 B） | 通过（无新增告警） |

- 9 个失败用例（`TestCRUD user1–user4`、`TestRegist test1/test2`、`Test_NewLongId`、`Test_GetClassSummary`、`Test_VerificationPassword`）**逐字不变**，仍为环境依赖（`IOptionsMonitor` 未注册）与既有断言差异；无新增失败、无"顺手修好"。
- 总数 17→19、通过 8→10 来源为新增 2 个离线用例（`Phase2MetadataTests`），属门禁口径的预期变化。

### 3.2 补丁应用与回退

| 项 | 结果 |
| --- | --- |
| 干净基线复现 | 两个基线补丁 `--check`/`apply` 均成功；PHASE2_BASE tree `a9499edb…` 与上一轮一致（未漂移） |
| 六补丁顺序应用 | M1→M6→M2→M3→M4→M5，每步 `--check`/`apply`/`-R --check` 全通过；最终 tree `14db0876…` 与交付声明逐字一致 |
| 累积补丁 | 干净基线上 `--check`/`apply` 通过，`git write-tree` = `14db0876…`（与顺序应用完全一致）；最终树 `-R --check` 通过 |
| 回退语义 | 增量为"上一批→本批"差异，`-R` 只在其当批树成立（六次全部通过）；最终树上仅 `m5` 可反向，属增量补丁正常语义，**不是缺陷** |
| 变更规模 | 54 文件（后端 52 + 前端 2）；M1 10 文件 +276/−7、M6 10 +226/−14、M2 21 +1352/−274、M3 7 +337/−1、M4 8 +500/−1、M5 5 +874/−0 |
| 未推送确认 | `git fetch origin ce106a01…` → `not our ref`，符合"不推远端"；以 tree 比对等价于内容一致 |

### 3.3 静态与 API 兼容

| 检查 | 结果 |
| --- | --- |
| `Migrations/**` diff | 0 文件 |
| 构建/依赖产物（`bin/obj/node_modules/dist/public/libs/wwwroot/lib`）diff | 0 文件 |
| `*.template.cs` diff | 0 文件（`ResourceMapping` 用手写 partial） |
| 裸 SQL（`*.sql`） | 0 文件 |
| `FastFrame.Metadata` 依赖方向 | 0 处引用 `FastFrame.Application` |
| 凭据/私钥扫描（7 个补丁） | 无新增凭据、无私钥；仅 `appsettings.json` 既有本机空口令连接串上下文行 |
| API 兼容 | 动作 66→70，仅新增 4 个（`AuditLog/List`、`Import/Template`、`Import/Upload`、`studio/metadata` PATCH），无删除/改名；`ModuleStruct`/`ModuleFieldStrut` 变更全为 `+` |
| 权限键（实际生效） | `StudioMetadata.Update`、`AuditLog.List`、`Import.Import` |

---

## 4. 遗留问题与风险

### 4.1 问题清单

| 编号 | 等级 | 位置 | 现象 | 影响与建议 |
| --- | --- | --- | --- | --- |
| **R-2** | **中（基线遗留，非本补丁引入）** | `FastFrame.Repository/BaseQueryable.cs:36` | 写成 `EF.Property<string>(v, "tenant_id")`，实体/模型属性名为 `Tenant_Id`；EF Core 10 离线探针实测：小写名在**查询翻译阶段直接抛** `InvalidOperationException` | 触发条件为 `AppSession.Tenant_Id` **非空**；M6 引入租户上下文后，**非根租户**下任何 `IHasTenant`（`BaseEntity` 派生）实体的仓储查询仍会走到该条件。M2 覆盖层（`DbContext.Set<T>()`）、`AuditLog`、`Resource` 不受影响。**若本版本要开启租户隔离/多租户使用，必须先修 R-2**（改为 `"Tenant_Id"`）并做双租户运行期回归；单独排期，不阻塞本次交付判定 |
| R-1 | 低 | `ResourceMiddleware.cs:220-221` | 分片上传"初始化"分支在 `TrySaveEmptyResource` 后直接解引用 `TryGetResourceReader`，未判空 | 正常流程不命中跨租户拒绝分支；仅在"缓存未按租户分段 + 同 ID 跨租户串号"理论组合下可能 500。建议下一版顺手加固 |
| R-3 | 低（文档口径） | `MetadataResolver.cs:161-182`、`DbMetadataProvider.cs:47-71` | 合并用 `??`（null 不覆盖），写成空字符串的覆盖值仍会生效 | 与文档"空值不覆盖"严格语义有细微差异；保存端点只有显式传值才写入，风险低 |
| R-4 | 低（工程整洁） | `phase2-m1.patch` 的 `generate.js` | 1 处既有行尾空格，`git apply` 打印 1 条 trailing whitespace 警告 | 不影响应用与 lint；基线 `final-upgrade.patch` 亦有同类既有告警 |
| R-5 | 低（文档勘误） | `phase2-summary.md` §3 | M5 Excel 导入标注为 `G-03`，缺口清单中应为 **G-07**（G-03 是控件注册表） | 仅文档口径，代码与补丁不受影响；本文件与后续文档统一用 G-07 |

### 4.2 结构性遗留（需产品/架构决策，不在本版本）

| 事项 | 现状 | 风险 |
| --- | --- | --- |
| **M4 并发语义（P1-12）** | 未改现有 UPDATE 语义：已跟踪实体按变更列更新，未跟踪实体仍整行覆盖；无并发令牌/409 | 并发丢失更新仍存在；未跟踪实体无 `OriginalValues`，该路径不产生 `Update` 审计 |
| **`ColumnMeta`/`ViewFieldMeta` 收敛** | 本版只做 `ModuleMeta`/`FieldMeta`，未与既有列配置表合并 | 未来两套"列定义"来源可能冲突，需先定"谁拥有列"再做数据迁移与优先级 |
| **权限键授权** | `StudioMetadata.Update`、`AuditLog.List`、`Import.Import` 为新增键 | Release 下非管理员需在角色中显式授权；管理员默认可访问。上线前需把三个键加入运维授权清单，否则功能对普通角色不可见（表现为 403 而非报错） |
| **存量 `Resource.Tenant_Id` 回填** | 存量为 `NULL`，按"历史数据可读"处理 | 回填前跨租户历史附件仍可被读到（隔离不完整）；回填规则（按上传人租户/业务归属）需业务确认，由用户执行 |
| **元数据多实例失效** | 覆盖保存后失效为进程内 | 多实例部署时其他实例需等缓存过期/重启才能拿到新版本（已知限制，本期不做广播） |
| **`HaveCheck`/`HaveNumber` 共享缓存** | 基线实现共用一份进程内缓存 | 先调用审核列表可能污染编码列表；为满足"关闭后等价"未修，建议下一版单独修 |

### 4.3 运行期未覆盖清单（不得判为通过）

1. **R-2**：非根租户会话下仓储查询是否抛异常（需 MySQL + 双租户可登录，**最高优先**）。
2. P-01：真实跨租户下载/缩略图/分片上传返回 404。
3. P-02：非根租户连续两次 `PATCH /api/studio/metadata/{module}` 只更新同一全局行、不重复插入；租户覆盖行不被改写。
4. P-03：双租户审计互不可见、根租户全量可见。
5. P-05/P-08a：真实 ETag 变化、304 协商（多值头、弱标签、`*`）。
6. P-08b/P-08c：自定义校验提示文案、Excel 文件字段错误行提示。
7. M1 前端 `name@version` 缓存命中与 304；M5 导入按钮显示与结果弹窗。
8. M2 覆盖层读取、双源合并、PATCH 落库与新版本计算、默认值不丢失。
9. M4 审计落库、字段级 diff、脱敏、`Batch_Id`、回滚无痕、100 次更新性能、并发。
10. M5 实际导入、整单回滚、`skip_error_rows` 分批、关联字段按显示名解析、重名歧义。
11. M6 附件租户目录、同租户 MD5 去重、跨租户读取拒绝、双探回退、存量老文件。
12. 性能与并发（M5 500+ 行、M4 100 次更新、多实例元数据失效）。

---

## 5. 发布顺序与 EF 迁移命令

### 5.1 发布顺序（硬约束）

```
① 备份数据库
② 在副本库验证迁移产物（无 DROP/重建现有表）
③ 执行迁移（必须先于代码发布，尤其 M6）
④ 发布代码（开关全部保持默认关闭/默认值）
⑤ 冒烟：登录、User/Role/Dept/OaLeave 列表与表单、附件上传下载
⑥ 按模块灰度开启：ServerValidation → Audit → ExcelImport → MetaOverlay → TenantNamespace（最后）
⑦ 每次开启后回归：元数据刷新、附件、审计查询、导入
```

- **M6 是唯一"未迁移即不可用"的项**：`Resource` 映射已含 `Tenant_Id`，先发代码会导致所有 `Resource` 查询因缺列失败，附件上传/下载/列表全部受影响。
- M2/M4 的表在开关关闭时不被访问，但建议与代码同批迁移，避免开启后首次请求报错。
- 回滚顺序：先关闭开关（`MetaOverlay`/`Audit:Modules`/`ExcelImport:Enabled`/`TenantNamespace`），再回退代码；表/列保留不删。
- 存量 `Resource.Tenant_Id` 回填由用户按业务执行，实施方**不提供、不执行 SQL**。

### 5.2 迁移命令（完整一行，Release）

```bash
cd "$(git rev-parse --show-toplevel)/src/api" && dotnet ef migrations add Phase2_Metadata_Audit_TenantResource --project FastFrame.Database --startup-project FastFrame.WebHost --context DataBase --configuration Release
```

```bash
cd "$(git rev-parse --show-toplevel)/src/api" && dotnet ef database update --project FastFrame.Database --startup-project FastFrame.WebHost --context DataBase --configuration Release
```

本次迁移包含：新表 `Metadata_ModuleMeta`、`Metadata_FieldMeta`、`Metadata_FieldRuleMeta`、`Basis_AuditLog`；`Basis_Resource` 新增 `Tenant_Id` 列 + 索引。实际表名/列名以 EF 生成的迁移文件为准。

### 5.3 不交付内容

- 不交付迁移文件、不交付 `.sql` 脚本、不交付任何 DDL/DML；`Migrations/**` 零改动。
- 不交付针对某一环境硬编码的绝对路径（命令用 `git rev-parse --show-toplevel` 定位）。

---

## 6. 复盘结论与下一版本建议

### 6.1 复盘结论（做对了什么 / 该改什么）

**有效做法（保持）**
1. **增量补丁 + tree 对齐**：6 个增量补丁 + 1 个累积补丁，两次独立回归都以 `git write-tree` 一比一复现 `14db0876…`，交付可核验性高；`-R --check` 在当批树全部通过，"可独立回退"不是口头承诺。
2. **默认关闭 + 只增契约**：6 项开关默认除 M1 外全部关闭，API 动作只增不删（66→70），既有 90 个页面零改动，把回归面压到可控范围。
3. **纯函数抽取提升可测性**：`MetadataVersion`、`ETagMatcher` 抽成纯函数后，两个修复得以用离线单测固化（新增 2 例），不再依赖运行期环境。
4. **安全红线前置**：M4 明确"不改 `State = Modified` 全列覆盖"，避免审计需求顺手改掉 UPDATE 语义；并发修复单列待确认，范围没有失控。

**暴露的问题（需改进）**
1. **文档口径反复成为低危问题来源**：权限键（P-04）、迁移命令硬编码路径（P-07）、缺口编号笔误（R-5，M5 应为 G-07）——都是"文档与代码/清单不一致"。建议把"权限键、缺口编号、命令路径"纳入交付前自动校验（从代码/清单生成，而非手写）。
2. **基线遗留缺陷在新能力下才暴露**：R-2 一行属性名错误在基线中即存在，直到引入租户上下文后才具备触发条件。建议下版本对"即将被新能力覆盖的旧路径"先做一次基线审计（本次即 `BaseQueryable` 租户条件）。
3. **运行期验证缺口集中**：全部 6 项都有 L5/L6 未覆盖，原因是环境无 MySQL/Redis。应在版本启动时就并行准备联调环境，而不是拖到收尾。

### 6.2 下一版本建议（按优先级）

| 优先级 | 事项 | 理由 | 前置 |
| --- | --- | --- | --- |
| **P0** | 修复 **R-2**（`BaseQueryable.cs:36` → `"Tenant_Id"`）+ 双租户运行期回归 | 非根租户下 `IHasTenant` 实体查询会抛异常，直接阻塞多租户使用与 `Feature:TenantNamespace` 验收 | 需 MySQL + 双租户账号 |
| **P0** | 建立**运行期验收包**：执行迁移 + 覆盖 §4.3 的 12 项 + 性能/并发基线 | 本版本只能给"构建/静态/单测"结论，上线前必须有运行期证据 | 联调环境（MySQL/Redis/双租户） |
| **P1** | 统一**并发语义**（P1-12：乐观并发/409 或明确整行覆盖口径）+ 审计告警/重试 + `TraceId` 落库 | M4 已有审计写入点，是收敛并发与可观测性的最佳时机 | 产品确认并发策略 |
| **P1** | `ColumnMeta`/`ViewFieldMeta` 与 `FieldMeta` **收敛**；补 `MetaVersioning` 多实例失效广播 | 避免两套列定义冲突；解决多实例元数据不一致 | 架构定"谁拥有列定义" |
| **P1/P2** | 大型模块：**表单设计器** → **列表/页面设计器** → **流程设计器重构**（画布/并行/加签） → **插件市场/模块包** | 四份设计已就绪，均依赖 M1/M2 稳定契约；建议按此顺序（设计器先于流程、插件最后） | M1/M2 契约冻结（已完成） |

补充建议：`HaveCheck`/`HaveNumber` 共享缓存、R-1 空引用加固、R-3 合并语义文档化、R-4 补丁空白清理，合并为下一版本"清理项"，不单独排期。

---

## 7. 待用户确认事项清单

| # | 事项 | 本版处理 | 需确认 | 不确认的影响 |
| --- | --- | --- | --- | --- |
| 1 | **发布顺序**：先迁移后发布（尤其 M6） | 已按此设计并在文档中列为硬约束 | 运维/发布负责人确认可执行窗口 | 先发代码 → 附件功能整体不可用 |
| 2 | **迁移窗口与 `Resource` 索引耗时** | 只交命令，未执行 | DBA 评估大表加列/索引耗时，确定停机或在线变更方案 | 迁移超时或锁表 |
| 3 | **存量 `Resource.Tenant_Id` 回填规则** | 存量 `NULL` 按历史可读；回填由用户执行 | 业务确认按上传人租户还是业务归属回填；回填前是否允许跨租户读历史附件 | 隔离不完整或回填后误伤访问 |
| 4 | **权限键授权** | 新增 `StudioMetadata.Update`、`AuditLog.List`、`Import.Import` | 运维/权限管理员把三个键加入角色授权清单 | 非管理员访问 403，功能"看起来没上线" |
| 5 | **M4 并发语义（P1-12）** | 未改 UPDATE 语义；未跟踪实体不产生 Update 审计 | 产品确认：统一乐观并发，还是明确整行覆盖 | 并发丢失更新与审计缺口长期存在 |
| 6 | **`ColumnMeta`/`ViewFieldMeta` 收敛** | 本版不合并 | 架构确认是否纳入下一版本、优先级与迁移方案 | 两套列定义冲突风险 |
| 7 | **是否本版本开启 `Feature:TenantNamespace`** | 默认 `false`；跨租户校验在关闭时仍生效 | 业务确认：若开启，须先修 R-2 并做双租户回归 | 开启即可能触发 R-2 查询异常 |
| 8 | **审计口径** | `Add/Delete` 逐非空字段记录；`Update` 仅变化字段；根租户全量可见；写入失败忽略 | 业务/审计确认记录粒度、根租户可见性、失败是否需告警 | 审计量或可见性不符合合规预期 |
| 9 | **导入产品口径** | 仅新增、无 upsert；默认整单事务；`skip_error_rows` 前端未暴露；5000 行上限 | 业务确认是否需要 upsert、是否暴露跳过错误行 | 导入策略与业务预期不符 |
| 10 | **两套开关（后端 `ExcelImport:*` + 元数据 `AllowImport`）** | 保持两者同时配置 | 产品确认是否合并为单一入口 | 配了后端未开元数据 → 有接口无按钮 |
| 11 | **M1 默认开启 `MetaVersioning`** | 默认 `true`（只增响应头；前端失败回退） | 确认可接受该默认值（否则改为 `false` 灰度） | 前端缓存行为变化范围扩大 |
| 12 | **M2 保存端点仅维护全局覆盖行** | 租户级覆盖只读不写 | 是否需要租户级编辑端点与租户管理员权限模型 | 租户定制需手工改库 |

---

## 附录 A · 文档勘误

| 位置 | 原文 | 更正 |
| --- | --- | --- |
| `phase2-summary.md` §3 M5 标题 | `Excel 导入（G-03）` | 应为 **G-07**（G-03 为控件注册表） |
| 本版本测试数口径 | 基线 17/8/9 | 最终 **19/10/9**（新增 2 个离线用例，失败集合不变） |
| `phase2-verification.md` §1 基线提交 | `dfd870c` | 其 tree 为 `a9499edb…`，与独立回归报告一致，无漂移 |
