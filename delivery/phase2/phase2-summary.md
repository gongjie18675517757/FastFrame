# FastFrame 阶段二（M1–M6）交付说明（回归修复版）

## 1. 基线与分支

| 项 | 值 |
| --- | --- |
| 上游基线 | `master` @ `acb2db2c` |
| 基线补丁 | `fastframe-upgrade/final-upgrade.patch`、`delivery/optimizations.patch`（均 `git apply --check` 后应用） |
| PHASE2_BASE | `dfd870cadc1aa58b9d2472123e3897dcf45e564c` |
| 工作分支 | `phase2-m1-m6-fix`（本地分支，未推送远端、未建 PR） |
| 最终提交 | `ce106a0`（完整哈希见交付报告） |

实施顺序严格按执行计划：**M1 → M6 → M2 → M3 → M4 → M5**，每批通过门禁后才进入下一批。

| 批次 | 提交 | 增量补丁 |
| --- | --- | --- |
| M1 | `d31866f` | `patches/phase2-m1.patch`（BASE→M1） |
| M6 | `d153177` | `patches/phase2-m6.patch`（M1→M6） |
| M2 | `2f33876` | `patches/phase2-m2.patch`（M6→M2） |
| M3 | `b722939` | `patches/phase2-m3.patch`（M2→M3） |
| M4 | `c3e4699` | `patches/phase2-m4.patch`（M3→M4） |
| M5 | `ce106a0` | `patches/phase2-m5.patch`（M4→M5） |
| 汇总 | `ce106a0` | `patches/phase2-cumulative.patch`（BASE→M5） |

快照：`snapshots/phase2-after-mX.patch` 均为 `PHASE2_BASE → MX` 的累积差异。

## 2. 针对独立回归报告的修复

独立回归报告：`phase2-independent-regression.md`（有条件通过）。

| 编号 | 等级 | 修复内容 | 落点批次 |
| --- | --- | --- | --- |
| P-01 | 中 | 资源中间件在 `TryGetResourceReader` 返回 null（不存在或跨租户）时返回 404，不再空引用 500；覆盖下载/缩略图与分片上传两条链路 | M6 |
| P-02 | 中 | 元数据保存端点改用 `DataBase.Set<T>()` 直接访问，显式按 `Tenant_Id == null` 读写全局覆盖行，新增行显式 `Tenant_Id = null`；绕过仓储租户自动条件，顺序调用不再重复插入，全局行可更新；租户覆盖行不被该端点改写，仍由双源合并隔离读取 | M2 |
| P-03 | 中 | `GET /api/AuditLog/List` 增加当前租户过滤（根租户保持全量可见），非根租户仅能看到本租户审计 | M4 |
| P-04 | 低 | 文档权限键更正为实际生效的 `StudioMetadata.Update` | 文档 |
| P-05 | 低 | `MetadataVersion` 纳入 `Rules`（规则名/参数/提示，稳定排序），仅改规则或 `FieldRuleMeta` 也会改变 `Version`/ETag | M1 |
| P-08a | 低 | 新增 `ETagMatcher`：支持 `If-None-Match` 单头逗号多值、`W/` 弱标签、`*`、大小写与引号差异 | M1 |
| P-08b | 低 | `ModuleFieldRule` 新增 `Message`，`MetadataResolver` 从 `FieldRuleMeta.Message` 填充，`RuleEngine` 命中内置规则时优先使用自定义提示 | M1/M2/M3 |
| P-08c | 低 | Excel 导入遇到 `Relate=Resource` 的文件字段时给出明确提示“文件字段不支持导入” | M5 |
| P-07 | 低 | 迁移文档删除其他任务工作区的硬编码绝对路径，改为可移植占位符 | 文档 |
| P-06 | 低 | 保持 `ImportController : ControllerBase` 与现有 API 不变，不新增 `BaseImportController`；理由见 §4 | 不重构 |

同时补充 2 个可离线运行的单元测试（M1）：

- `Phase2MetadataTests.MetadataVersion_ChangesWhenRulesChange`（P-05）。
- `Phase2MetadataTests.ETagMatcher_MatchesMultiValueWeakTagAndStar`（P-08a）。

> 说明：测试用例总数由基线 17 变为 19，通过由 8 变为 10；9 个失败用例名集合与基线逐字一致、无新增失败。这是本次按要求补充离线测试带来的预期变化。

## 3. 各能力：改动前 → 改动后

### M1 元数据契约加固与版本化（G-02）

**改动前**
- `ModuleStruct` 只有 `Name/Form/Description/FieldInfoStruts/IsTree/HasManage/HasFiles/HaveCheck/HaveNumber`。
- `ModuleFieldStrut` 只有类型、隐藏/只读、关联、长度、枚举、规则等展示字段。
- `GET /api/Common/ModuleStruts/{typeName}` 无版本、无缓存协商。
- 前端 `generate.js` 仅按模块名做进程内缓存。

**改动后**
- `ModuleStruct` 新增 `Version`、`SchemaRevision`、`Tenant_Id`、`AllowImport`。
- `ModuleFieldStrut` 新增 `DataType`、`Widget`、`Props`、`OrderVal`、`Permission`、`Ext`。
- `MetadataVersion.Compute`：对“模块名 + 字段稳定序列化”做 SHA256 取前 16 位小写十六进制；字段按名称排序，**规则按规则名/参数稳定排序后参与计算**，规则变化会触发版本变化。
- 新增 `ETagMatcher`（纯函数）：拆分逗号多值、去 `W/`、支持 `*`、忽略大小写与双引号。
- `CommonController.ModuleStruts` 写 ETag，`If-None-Match` 命中返回 304 空体；开关关闭时不写 ETag/不处理条件请求。
- 前端 `getModuleStrut` 缓存键改为 `name@version`；后端未返回 `Version` 或请求失败时回退旧逻辑（不白屏）。
- `ModuleFieldRule` 新增可选 `Message`（为空时用内置提示）。

**开关**
- `Feature:MetaVersioning`，默认 `true`。关闭：不写 ETag、不处理 `If-None-Match`。

**明确不做**
- 未引入版本持久化；`SchemaRevision` 固定为 `1`。

---

### M6 租户上下文与附件隔离（G-13、G-08）

**改动前**
- 租户仅存在于 `AppSessionProvider` 的请求字段，缓存层、附件目录无租户概念。
- `Resource` 无 `Tenant_Id`，附件读取只按单一相对路径。

**改动后**
- 新增 `ITenantContext`（`AsyncLocal`）、`TenantContextMiddleware`；`AppSessionProvider.Tenant_Id` 优先取上下文。
- `CacheProvider` 在开关开启时缓存键增加租户段（空租户 `global`）。
- `LocalResourceProvider`：写入按开关增加租户目录；读取始终先新路径、失败回退旧路径。
- `Resource.Tenant_Id` + 手写 partial 映射（列长度 25、固定索引名），模板映射零改动。
- `ResourceService` 保存写 `Tenant_Id`；同租户去重（开关开启）；跨租户读取返回 `null`。
- **回归修复（P-01）**：`ResourceMiddleware` 对 `TryGetResourceReader` 返回 null 统一走 404，覆盖下载/缩略图与分片上传链路，避免空引用 500。

**开关**
- `Feature:TenantNamespace`，默认 `false`。关闭：缓存无租户段、附件写旧路径；读取双探与跨租户校验仍生效。

**明确不做**
- 不物理迁移存量附件；不回填存量 `Tenant_Id`。

---

### M2 元数据覆盖层与双源合并（G-01）

**改动前**
- 元数据只来自反射；静态缓存；`RegisterModule` 重复注册抛异常；无覆盖层。

**改动后**
- 新增 `FastFrame.Metadata`，引用方向 `WebHost → Metadata → {Entity, Infrastructure, Database, Repository}`，不引用 Application。
- 新增 `ModuleMeta/FieldMeta/FieldRuleMeta` 实体与手写映射。
- 反射源迁移为 `ReflectionMetadataProvider`；`ModuleExportProvider` 变薄委派，接口不变。
- 双源合并：反射 → 全局（`Tenant_Id=null`）→ 租户；空值不覆盖；覆盖后重算 `Version`（含规则）。
- `RegisterModule` 改为覆盖语义并失效缓存；`Form` 每次请求生成。
- `PATCH /api/studio/metadata/{module}`：模块说明/IsTree/AllowImport、字段展示属性、规则新增或增量更新；同一 DbContext 一次提交；保存后失效缓存。
- **回归修复（P-02）**：保存端点直接使用 `DataBase.Set<T>()`，显式维护全局覆盖行：
  - 查询条件 `ModuleName == 模块 && Tenant_Id == null`，不受仓储租户自动条件影响；
  - 新增行显式 `Tenant_Id = null`，避免被自动写入当前租户；
  - 已存在的全局规则可更新参数与提示，不再跳过；
  - 租户覆盖行不被该端点改写，双源合并仍按租户隔离读取。
- **P-08b**：`FieldRuleMeta.Message` 通过解析器传入 `ModuleFieldRule.Message`。

**开关**
- `Feature:MetaOverlay`，默认 `false`。关闭：只走反射源（仍经解析器与缓存）。

**新增端点/字段**
- `PATCH /api/studio/metadata/{module}`；新增三张 Metadata 表。

**明确不做**
- 不做设计器 UI；不支持新增/删除实体字段；不合并 `ColumnMeta/ViewFieldMeta`。
- 保存端点本期只维护全局覆盖行；租户级覆盖暂无写入端点（读取合并已支持），如需开放需确认租户级编辑权限模型。

---

### M3 服务端校验（G-04）

**改动前**
- 服务端没有统一规则执行，前端校验为主。

**改动后**
- `IRuleEngine/RuleEngine`：内置 `required/stringLength/range`，`RangeAttribute` 反射规则，支持 `IRuleHandler` 扩展；开启覆盖层时合并 `FieldRuleMeta`。
- `BaseService.AddAsync/UpdateAsync` 在 `MapTo/MapSet` 之前校验；通过 `IServiceProvider.GetService` 可选解析，未给被测服务新增构造依赖。
- `ValidationException` → `ExceptionMiddleware` 返回 400：`{ Message, Code: -3, Errors: [{ Field, Message }] }`；原 `MsgException` 错误体不变。
- **回归修复（P-08b）**：内置规则命中且规则配置了 `Message` 时，优先返回自定义提示。

**开关**
- `Feature:ServerValidation:Modules`，默认 `[]`（全关）。

**明确不做**
- 前端校验不改；`Delete/Submit` 阶段未接入。

---

### M4 业务数据变更审计（G-06）

**改动前**
- 无字段级业务审计。

**改动后**
- `AuditLog` 实体与手写映射；新增/删除按非空字段逐条记录，修改只读 `OriginalValues/CurrentValues` 做字段级 diff；**未改变现有 UPDATE 全列覆盖语义**。
- 审计在提交成功事件中通过独立 SaveChanges 写入；异常被捕获，不影响业务。
- 敏感字段（password/encryptionKey/secret/token/privateKey）脱敏为 `***`。
- `GET /api/AuditLog/List` 查询端点。
- **回归修复（P-03）**：查询时按当前租户过滤（`Tenant_Id == 当前租户`）；根租户（空租户）保持全量可见。

**开关**
- `Feature:Audit:Modules`，默认 `[]`（全关）。

**明确不做**
- P1-12 并发语义未修改；未跟踪实体无原值快照不产生 Update 审计；查询不审计；TraceId 预留不写。

---

### M5 Excel 导入（G-03）

**改动前**
- 只有 Excel 导出。

**改动后**
- `IImportProvider/ExcelImportProvider`：复用导出列定义生成“数据/示例/说明”模板；严格表头校验；逐行解析字符串/数值/布尔/日期时间/日期/时间/数组/程序枚举/数据字典/关联显示名；复用 M3 规则引擎；最多 5000 行、每批 500；默认整单事务，`skip_error_rows=true` 按批提交；错误最多返回 200 条。
- `ImportController`：`GET /api/Import/Template`、`POST /api/Import/Upload`。
- 前端 `ListPageCore` 工具栏新增“导入”，仅 `AllowImport === true` 显示；结果弹窗内容已转义。
- **回归修复（P-08c）**：文件字段（`Relate=Resource`）明确提示“文件字段不支持导入”。

**开关**
- `Feature:ExcelImport:Enabled`（默认 `false`）+ `Feature:ExcelImport:Modules`（默认 `[]`）。

**明确不做**
- 不支持 CSV、异步导入、按主键更新/upsert。
- **P-06 结构说明**：未新增 `BaseImportController` 基类，保持 `ImportController : ControllerBase`。原因是导入只有两个端点、无列表/CRUD 共性，抽基类不会复用任何现有 `BaseController/BaseCURDController` 逻辑；为满足“现有 API 不变、不强行重构”，保留当前结构，路由与契约与计划一致。

## 4. 开关汇总

| 开关 | 默认 | 关闭时行为 |
| --- | --- | --- |
| `Feature:MetaVersioning` | `true` | 不写 ETag、不处理 304 |
| `Feature:MetaOverlay` | `false` | 仅反射源 |
| `Feature:ServerValidation:Modules` | `[]` | 不做服务端规则校验 |
| `Feature:Audit:Modules` | `[]` | 不写审计 |
| `Feature:ExcelImport:Enabled` + `Modules` | `false` / `[]` | 模板与导入均拒绝 |
| `Feature:TenantNamespace` | `false` | 缓存无租户段、附件写旧路径；双探与跨租户校验仍生效 |

## 5. 明确不做（整体）

- 大型可视化设计器、流程引擎重构、插件市场。
- 不生成/修改 `Migrations/**`，不执行任何 EF 命令或 DDL，不交付裸 SQL 脚本。
- 不推远端、不建 PR；不修改历史迁移。
