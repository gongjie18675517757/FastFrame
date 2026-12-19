# FastFrame 阶段二（M1–M6）交付说明

## 1. 基线与分支

| 项 | 值 |
| --- | --- |
| 上游基线 | `master` @ `acb2db2c` |
| 基线补丁 | `fastframe-upgrade/final-upgrade.patch`、`delivery/optimizations.patch`（均 `git apply --check` 后应用） |
| PHASE2_BASE | `dfd870cadc1aa58b9d2472123e3897dcf45e564c` |
| 工作分支 | `phase2-m1-m6`（本地分支，未推送远端、未建 PR） |
| 最终提交 | `d9a45769865b9dd653f08c8ef4b6eaa78bb76ed2` |

实施顺序严格按执行计划：**M1 → M6 → M2 → M3 → M4 → M5**，每批通过门禁后才进入下一批。

| 批次 | 提交 | 增量补丁 |
| --- | --- | --- |
| M1 | `1494534` | `patches/phase2-m1.patch`（BASE→M1） |
| M6 | `62ae330` | `patches/phase2-m6.patch`（M1→M6） |
| M2 | `af8fb6a` | `patches/phase2-m2.patch`（M6→M2） |
| M3 | `19e22df` | `patches/phase2-m3.patch`（M2→M3） |
| M4 | `67d63c7` | `patches/phase2-m4.patch`（M3→M4） |
| M5 | `d9a4576` | `patches/phase2-m5.patch`（M4→M5） |
| 汇总 | `d9a4576` | `patches/phase2-cumulative.patch`（BASE→M5） |

快照：`snapshots/phase2-after-mX.patch` 均为 `PHASE2_BASE → MX` 的累积差异，便于单独回放某一批次树。

---

## 2. 各能力：改动前 → 改动后

### M1 元数据契约加固与版本化（G-02）

**改动前**
- `ModuleStruct` 只有 `Name/Form/Description/FieldInfoStruts/IsTree/HasManage/HasFiles/HaveCheck/HaveNumber`。
- `ModuleFieldStrut` 只有类型、隐藏/只读、关联、长度、枚举、规则等展示字段。
- `GET /api/Common/ModuleStruts/{typeName}` 直接返回对象，无版本、无缓存协商。
- 前端 `generate.js` 仅按模块名做进程内缓存。

**改动后**
- `ModuleStruct` 新增 `Version`、`SchemaRevision`、`Tenant_Id`、`AllowImport`。
- `ModuleFieldStrut` 新增 `DataType`、`Widget`、`Props`、`OrderVal`、`Permission`、`Ext`。
- 新增 `MetadataVersion.Compute`：对“模块名 + 字段稳定序列化”做 SHA256，取前 16 位小写十六进制；纯函数、无 IO/DI。字段按名称排序，保证同一定义版本稳定。
- `CommonController.ModuleStruts` 返回 `ETag: "<version>"`；支持 `If-None-Match`（大小写不敏感、兼容 `W/` 弱标签与 `*`）命中时返回 **304**，响应体为空。
- 前端 `getModuleStrut` 缓存键改为 `name@version`；后端未返回 `Version` 或请求失败时回退旧逻辑（按 `name` 缓存，必要时抛错，不白屏）。
- `appsettings.json` 一次性写入全部 6 组开关（后续批次只读不改）。

**开关**
- `Feature:MetaVersioning`，默认 `true`。关闭：不写 ETag、不处理 `If-None-Match`，行为与基线一致。

**新增端点/字段**
- 无新增端点；`GET /api/Common/ModuleStruts/{typeName}` 增加 ETag/304 能力。
- 响应新增 `Version/SchemaRevision/Tenant_Id/AllowImport` 与字段级 `DataType/Widget/Props/OrderVal/Permission/Ext`。

**明确不做**
- 未引入版本持久化或灰度；`SchemaRevision` 固定为 `1`。
- 未做前端主动轮询/条件请求（304 能力由调用方按需使用）。

---

### M6 租户上下文与附件隔离（G-13、G-08）

**改动前**
- 租户仅存在于 `AppSessionProvider` 的请求字段，缓存层、附件目录无租户概念。
- `Resource` 无 `Tenant_Id`，附件读取只按单一相对路径。

**改动后**
- 新增 `ITenantContext` / `TenantContext`（`AsyncLocal`，支持 `Set` 与 `Push/Pop`）。
- `AppSessionProvider.Tenant_Id` 优先从租户上下文读取；`InitAsync` 解析出租户后写入上下文。
- 新增 `TenantContextMiddleware`，在 `AppSessionInitMiddleware` 之后按请求压入/释放租户。
- `CacheProvider.ConvertKey` 在 `Feature:TenantNamespace=true` 时增加租户段：空租户统一使用 `global`。
- `LocalResourceProvider`：
  - 写入目录在开关开启时增加租户段 `{tenant}/{yyyy}/{MM}/{dd}/{id}`。
  - 读取始终双探：租户非空且路径未带租户段时，先试 `{tenant}/旧路径`，不存在再回退旧路径；存量文件无需物理迁移。
- `Resource` 新增 `Tenant_Id`；新增非模板 partial 映射 `Database/Mapping/Basis/Resource/ResourceMapping.cs`，显式列映射、长度 25、固定索引名；`ResourceMapping.template.cs` 与 `BaseEntityMapping` 零改动。
- `ResourceService`：
  - 保存时写入 `Tenant_Id`。
  - 开关开启时 MD5 去重限定同租户；关闭时保持原有跨租户复用行为。
  - 读取时校验跨租户：当前租户非空且资源租户非空且不一致 → 视为不存在（404 语义）；历史 `Tenant_Id=null` 行保持可读。

**开关**
- `Feature:TenantNamespace`，默认 `false`。关闭：缓存键不加租户段、新文件落旧路径；读取双探与跨租户校验始终生效（用于回滚期兼容）。

**新增端点/字段**
- 无新增端点。
- `Resource` 新增列 `Tenant_Id`（nullable，索引 `Index_Resource_Tenant_Id`）。

**明确不做**
- 不物理迁移存量附件。
- 不实现存量 `Resource.Tenant_Id` 回填（由用户执行，见迁移说明）。
- 未让 `Resource` 实现 `IHasTenant`（避免全局查询过滤器改变现有行为）。

---

### M2 元数据覆盖层与双源合并（G-01）

**改动前**
- 元数据只来自反射，逻辑内嵌在 `WebHost/Privder/ModuleExportProvider.cs`；静态缓存；`RegisterModule` 使用 `Add`，重复注册抛异常。
- 无元数据持久化，无设计器/覆盖能力。

**改动后**
- 新增项目 `FastFrame.Metadata`，引用方向严格为
  `WebHost → Metadata → {Entity, Infrastructure, Database, Repository}`，**不引用 Application**（已静态校验 0 处引用）。
- 新增实体与映射：
  - `FastFrame.Entity.Metadata.ModuleMeta`（ModuleName/Description/IsTree/Enabled/AllowImport/Version）。
  - `FastFrame.Entity.Metadata.FieldMeta`（DataType/Widget/PropsJson/Hide/Readonly/IsRequired/OrderVal/Description/Permission/ExtJson）。
  - `FastFrame.Entity.Metadata.FieldRuleMeta`（FieldMeta_Id/ModuleName/FieldName/RuleName/RuleParsJson/Message）。
  - 三张表均为手写映射，含模块/字段/租户组合索引。
- 反射源迁移为 `ReflectionMetadataProvider`；`ModuleExportProvider` 改为薄委派，接口签名不变。
- `DbMetadataProvider` 读取覆盖层：全局（`Tenant_Id=null`）→ 租户，同字段后者覆盖前者；所有属性空值不覆盖。
- `MetadataResolver`：
  - 基础反射 → 覆盖层合并 → 覆盖后重算 `Version`（ETag 随覆盖变化）。
  - 缓存键含模块、租户、开关；`RegisterModule` 改为覆盖语义并失效缓存。
  - `Form` 默认值每次请求由 `IModuleDefaultValueProvider` 生成，避免请求级数据写入共享缓存。
- 新增最小保存端点 `PATCH /api/studio/metadata/{module}`：模块说明/IsTree/AllowImport 与字段展示属性、规则的新增或增量覆盖；同一 DbContext 一次提交；保存后失效缓存并返回新版本。

**开关**
- `Feature:MetaOverlay`，默认 `false`。关闭：只走反射源（仍经解析器与缓存），行为与基线一致。

**新增端点/字段**
- 新增 `PATCH /api/studio/metadata/{module}`。
- 新增三张表（迁移由用户执行）。

**明确不做**
- 不做设计器 UI。
- 不支持新增/删除实体字段（只覆盖已有字段的展示属性）。
- 不合并 `ColumnMeta/ViewFieldMeta`（列入待确认）。

---

### M3 服务端校验（G-04）

**改动前**
- 只有控制器上的唯一性校验动作；服务端没有统一的规则执行，前端校验为主。

**改动后**
- 新增 `IRuleEngine` / `RuleEngine`：
  - 内置规则：`required`、`stringLength`、`range`（默认启用集合）。
  - 反射规则源新增 `RangeAttribute → range` 规则。
  - 支持通过 `IRuleHandler` 扩展自定义规则；未识别规则跳过。
  - 规则来自反射特性，`MetaOverlay` 开启时自动合并 `FieldRuleMeta` 追加规则。
- `BaseService.AddAsync/UpdateAsync` 在 `MapTo`/`MapSet` **之前**调用校验；校验器通过 `IServiceProvider.GetService` 可选解析，**未给被测服务新增构造依赖**。
- 新增 `ValidationException`；`ExceptionMiddleware` 新增分支，返回 400：
  `{ Message, Code: -3, Errors: [{ Field, Message }] }`；原 `MsgException` 错误体保持不变。
- 按模块白名单开启，默认全关。

**开关**
- `Feature:ServerValidation:Modules`，默认 `[]`（全关）。加入模块名（不区分大小写）后该模块生效。

**新增端点/字段**
- 无新增端点；仅在错误体新增 `Errors`（仅校验失败分支）。

**明确不做**
- 前端校验逻辑不改。
- `Delete/Submit` 阶段已定义枚举但未接入业务动作。
- 唯一性仍沿用现有 `VerifyUnique`，不重复实现。

---

### M4 业务数据变更审计（G-06）

**改动前**
- 无字段级业务审计。

**改动后**
- 新增 `AuditLog` 实体与手写映射（模块、单据、动作、字段、前后值、操作人、时间、IP、TraceId、批次、租户），含模块+单据、操作时间索引。
- 仓储层审计：
  - 新增：提交成功后按非空字段逐条记录 `Add`（`AfterValue`）。
  - 删除：删除前取快照，提交成功后逐条记录 `Delete`（`BeforeValue`）。
  - 修改：仅读取 `OriginalValues/CurrentValues` 计算字段级 diff，逐字段记录 `Update`；**未改变现有 UPDATE 全列覆盖语义**（未使用 `IsModified` 逐列标记）。
  - `Batch_Id` 在同一仓储实例（请求范围）内共享，批量操作同一批次；不同请求不同批次。
- 审计写入在 `TranCommitSuccess` 事件中执行，使用独立 `DbContext.SaveChangesAsync`，不经过仓储提交，避免事件递归；写入异常被捕获，不影响业务响应。
- 敏感字段（`password/encryptionKey/secret/token/privateKey`）前后值统一写 `***`。
- 新增只读查询端点 `GET /api/AuditLog/List`。

**开关**
- `Feature:Audit:Modules`，默认 `[]`（全关）。关闭时无任何审计写入与额外查询。

**新增端点/字段**
- 新增 `GET /api/AuditLog/List?module=&billId=&page_index=&page_size=`。
- 新增 `AuditLog` 表。

**明确不做**
- P1-12 并发更新语义未修改（列入待确认）。
- 未跟踪实体的更新没有原值快照，无法计算 diff（该路径不产生 Update 审计；已知限制）。
- 查询类操作不审计。
- TraceId 预留列，当前不写入（避免给仓储新增 HTTP 依赖）。

---

### M5 Excel 导入（G-03）

**改动前**
- 只有 Excel 导出，没有导入。

**改动后**
- 新增 `IImportProvider` / `ExcelImportProvider`：
  - 模板复用 `IExcelExportProvider.GenerateExcelColumns<TDto>` 的列定义，生成“数据/示例/说明”三个页签；必填列表头标红。
  - 导入严格校验表头：缺列/多列/重复列直接拒绝。
  - 逐行解析：字符串、数值、布尔（是/否）、日期/时间、日期、时间、数组（逗号/分号分隔）、程序枚举、数据字典、关联字段显示名 → Id。
  - 关联字段通过实体的 `GetBuildExpression()` 投影 `IViewModel` 解析显示名；重名视为歧义并报错。
  - 复用 M3 `IRuleEngine`（因此受 M3 模块白名单影响）。
  - 单次最多 5000 行，每 500 行一批；默认整单一个事务，任一批失败整单回滚；`skip_error_rows=true` 时按批提交、失败批次回滚且不影响已成功批次。
  - 返回 `{ Total, Success, Failed, Errors:[{Row,Field,Message}] }`，错误最多返回 200 条。
- 新增 `ImportController`：
  - `GET /api/Import/Template?module=`
  - `POST /api/Import/Upload?module=&skip_error_rows=`
- 前端 `ListPageCore` 工具栏新增“导入”按钮，仅当 `ModuleStrut.AllowImport === true` 显示；选择 `.xlsx` 后上传并以弹窗展示结果（HTML 已转义）。

**开关**
- `Feature:ExcelImport:Enabled`（默认 `false`）+ `Feature:ExcelImport:Modules`（默认 `[]`）。两者同时满足才允许模板下载与导入。

**新增端点/字段**
- 上述两个端点；无实体字段变化。

**明确不做**
- 不支持 CSV。
- 不做异步后台导入。
- 不做“更新已有数据/按主键 upsert”策略（只新增）。
- 文件/多文件字段不可导入（给出明确错误）。

---

## 3. 开关汇总

| 开关 | 默认 | 关闭时行为 |
| --- | --- | --- |
| `Feature:MetaVersioning` | `true` | 不写 ETag、不处理 304 |
| `Feature:MetaOverlay` | `false` | 仅反射源 |
| `Feature:ServerValidation:Modules` | `[]` | 不做服务端规则校验 |
| `Feature:Audit:Modules` | `[]` | 不写审计 |
| `Feature:ExcelImport:Enabled` + `Modules` | `false` / `[]` | 模板与导入均拒绝 |
| `Feature:TenantNamespace` | `false` | 缓存无租户段、附件写旧路径；读取双探与跨租户校验仍生效 |

## 4. 明确不做（整体）

- 不实现大型可视化设计器、流程引擎重构、插件市场。
- 不生成/修改 `Migrations/**`，不执行任何 EF 命令或 DDL，不交付裸 SQL 脚本。
- 不推远端、不建 PR。
- 不修改已应用的历史迁移；所有结构变更只改实体、`DbContext` 与映射。
