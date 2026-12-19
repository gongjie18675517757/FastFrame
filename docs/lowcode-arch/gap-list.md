# FastFrame 低代码能力缺口清单（P0 / P1 / P2）

> 与 `architecture-optimization.md` 配套。编号 `G-xx` 仅用于本文引用。
> 每条均给出**代码证据（文件:行号）**；证据来自补丁后基线（见架构文档 §0.1）。
> 「工作量」为**人日区间**（1 人，熟悉本仓库的前提下，含自测，不含联调与回归）。
> 「本版本可实施」= 能做成**独立补丁**、**可单独回退**、**不破坏现有 API**。
> 「需新增表/字段」只写**实体与映射改动点**，不写迁移脚本、不生成迁移文件。

---

## 0. 口径与分级定义

| 级别 | 定义 | 判定标准 |
| --- | --- | --- |
| **P0** | 不解决则「低代码后台平台」定位不成立，或阻塞后续全部能力 | 缺元数据「写」通路 / 缺契约扩展位 / 缺服务端强制点 / 缺隔离与留痕 |
| **P1** | 平台可用性明显受限，但可在不改内核的前提下补齐 | 补一条通路、补一类资源、补一个运维面 |
| **P2** | 增强型能力，依赖 P0/P1 落地 | 设计器、插件化、多语言、可观测性 |

统计：**P0 = 6，P1 = 9，P2 = 8**（合计 23）。

与上一轮评审的关系：评审 `review-output/fastframe-review.md` 的 P0/P1/P2 是**安全与质量缺陷**；本文是**平台能力缺口**。两者不重复、不冲突；交集只有两处，已在 §5 显式对齐。

---

## 1. 汇总表

| 编号 | 名称 | 级别 | 工作量(人日) | 本版本可实施 | 需新增表/字段 |
| --- | --- | --- | --- | --- | --- |
| G-01 | 元数据持久化与双源合并（Metadata Store） | P0 | 6–9 | 是 | 是（3 新实体） |
| G-02 | 元数据契约加固：版本 / ETag / 扩展位 | P0 | 2–3 | 是 | 否 |
| G-03 | 字段类型→控件注册表（前后端同名契约） | P0 | 3–5 | 是 | 否 |
| G-04 | 服务端校验规则执行（RuleEngine） | P0 | 3–4 | 是 | 否 |
| G-05 | 行级数据权限（数据范围 PolicyEngine） | P0 | 5–7 | 是 | 是（1 实体 + 1 字段） |
| G-06 | 业务数据变更审计（AuditWriter） | P0 | 4–6 | 是 | 是（1 实体） |
| G-07 | Excel 导入（含模板、校验、事务） | P1 | 6–9 | 是 | 否 |
| G-08 | 附件租户隔离与附件元数据增强 | P1 | 3–5 | 是 | 是（1 字段 + 1 实体可选） |
| G-09 | 数据字典能力补齐（缓存/启用/租户扩展/多语言预留） | P1 | 3–4 | 是 | 是（1 字段可选） |
| G-10 | 通知统一出站契约（Channel Dispatcher） | P1 | 5–7 | 是 | 是（1–2 实体） |
| G-11 | 代码生成器升级（差异生成 / 元数据驱动投影） | P1 | 6–10 | 是 | 否 |
| G-12 | 菜单 / 按钮 / 列配置元数据化（服务端下发） | P1 | 4–6 | 是 | 是（2 实体） |
| G-13 | 缓存 / 任务 / 文件的租户命名空间隔离 | P1 | 3–4 | 是 | 否 |
| G-14 | API 开放与集成基础（OpenAPI 发布 + API Key） | P1 | 5–8 | 是 | 是（1 实体） |
| G-15 | 定时任务可运维（任务定义 / 启停 / 历史） | P1 | 4–6 | 是 | 是（2 实体） |
| G-16 | 多语言（i18n 资源 + 元数据文案键） | P2 | 8–12 | 否（需 G-01/G-02） | 是（2 实体） |
| G-17 | 主题 / 品牌 / 布局配置 | P2 | 4–6 | 是 | 是（1 实体） |
| G-18 | 插件化 / 模块包装配 | P2 | 10–15 | 否 | 否 |
| G-19 | 可视化表单设计器 | P2 | 12–18 | 否（依赖 G-01/G-02/G-03） | 是（2 实体，见 designs） |
| G-20 | 列表 / 页面设计器 | P2 | 12–18 | 否（同上） | 是（2 实体，见 designs） |
| G-21 | 流程设计器重构（画布 / 并行 / 加签） | P2 | 15–22 | 否 | 是（3 字段/实体，见 designs） |
| G-22 | 可观测性（健康检查 / 指标 / 追踪） | P2 | 3–5 | 是 | 否 |
| G-23 | 部署形态（容器 / CI / 回滚） | P2 | 5–8 | 是 | 否 |

---

## 2. P0 明细

### G-01 元数据持久化与双源合并（Metadata Store）

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | 元数据只能由反射产生：`WebHost/Privder/ModuleExportProvider.cs:31-196` 遍历 `Type.GetProperties()`；结果存**进程内静态字典** `private static readonly Dictionary<string, ModuleStruct> cacheModuleKvs`（`:18`），`RegisterModule` 只 `Add` 不覆盖（`:242-248`）；无任何模块/字段定义实体（`Entity/Basis` 20 个实体中无一处）。契约字段仅 9 个（`Infrastructure/Module/ModuleStruct.cs:11-53`）。 |
| **目标** | 元数据可被设计器写入、可持久化、可按租户覆盖、可失效；反射成为「Base 源」而非唯一来源。 |
| **方案要点** | ① 新增 `IMetadataProvider`（Order 排序）与 `IMetadataResolver`（合并 + 缓存 + 失效 + 版本哈希）；② 反射源实现 `ReflectionMetadataProvider`（把现有 `ModuleExportProvider` 逻辑迁出 `WebHost`，去掉 `IApplicationSession` 依赖，默认值生成改为 `IModuleDefaultValueProvider` 独立扩展点）；③ 覆盖源实现 `DbMetadataProvider`（读新表，仅非空字段生效）；④ 合并顺序 `Base → 全局 Overlay → 租户 Overlay`；⑤ `IModuleExportProvider` 保持接口签名，实现切到 `IMetadataResolver`（**旧路径零改动**）；⑥ 保存后 `InvalidateAsync(module)`。 |
| **工作量** | 6–9 人日 |
| **依赖** | 无（G-02 可并行，建议先做 G-02 固化契约） |
| **风险** | 中：把元数据实现从 `WebHost` 迁到新项目会动注册（`Program.cs:166`）；`ModuleExportProvider.cs:165-192` 依赖当前用户生成默认表单值，迁移后需用扩展点补齐（否则新建表单默认值丢失）。 |
| **本版本可实施** | 是。独立新项目 + 新表；`Feature:MetaOverlay=false` 时完全等价现状。 |
| **需新增表/字段** | 新增实体：`ModuleMeta`（`ModuleName` 唯一、`Description`、`IsTree`、`Enabled`、`Version`、`Tenant_Id`）、`FieldMeta`（`ModuleMeta_Id`、`FieldName`、`DataType`、`Widget`、`PropsJson`、`Hide`、`Readonly`、`IsRequired`、`OrderVal`、`GroupNames`、`DictKey`、`RelateModule`、`Length`、`Tenant_Id`）、`FieldRuleMeta`（`FieldMeta_Id`、`RuleName`、`RuleParsJson`、`Message`）。映射：各自 `Mapping/Basis/...`（或新目录 `Mapping/Metadata/`）派生 `BaseEntityMapping<T>`；`ModuleMeta` 建议实现 `IHasTenant` 以复用租户过滤。**迁移命令交用户执行，不生成迁移文件。** |

### G-02 元数据契约加固：版本 / ETag / 扩展位

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | `ModuleStruct` 无版本、无扩展位（`ModuleStruct.cs:11-53`）；前端仅按 name 做内存缓存 `moduleStruts[name]`（`src/admin/vue-admin/src/generate.js:8,69`），无失效机制；`GET /api/common/moduleStruts/{typeName}` 返回裸对象（`WebHost/Controllers/CommonController.cs:39-43`），无 ETag/304；多实例各持独立静态缓存（`ModuleExportProvider.cs:18`）。 |
| **目标** | 前后端对「元数据版本」有共同认知；后端变更可让前端缓存精准失效；契约可向后兼容地长出新字段。 |
| **方案要点** | ① `ModuleStruct` 增加 `Version`、`Tenant_Id`、`SchemaRevision`，`ModuleFieldStrut` 增加 `DataType`、`Widget`、`Props`、`OrderVal`、`Permission`、`Ext`（`Dictionary<string,object>`）；② 端点增强：`GET /api/common/moduleStruts/{name}` 增加 `ETag` 响应头与 `If-None-Match` → 304（**返回体字段只增不改**）；③ 前端 `getModuleStrut` 缓存键改为 `name + version`，失败时回退旧行为；④ 新增 `GET /api/meta/modules/{name}/version` 轻量端点供轮询/长轮询。 |
| **工作量** | 2–3 人日 |
| **依赖** | 无（建议作为第一个补丁，为 G-01/G-19/G-20 打地基） |
| **风险** | 低。唯一风险是前端缓存逻辑改动引起的「元数据不刷新」回归，可用开关 `VITE_META_VERSIONING` 关闭。 |
| **本版本可实施** | 是。字段只增；旧前端忽略新字段。 |
| **需新增表/字段** | 无表变更。（`Version` 由内容哈希计算，不落库。） |

### G-03 字段类型→控件注册表（前后端同名契约）

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | 前端 `calcInputComponent` 是 8 段 if/else 硬编码（`src/admin/vue-admin/src/components/Inputs/index.js:32-122`），类型判断用 .NET 类型名字符串（`:102-116`）；后端类型名直接透出（`ModuleExportProvider.cs:88,127`）。第三方/业务控件只能改源码。 |
| **目标** | 新增控件 = 注册一项，不改渲染器；后端可指定 `Widget` 覆盖类型推断结果。 |
| **方案要点** | ① 前端新增 `widgetRegistry`（`register({key, dataTypes, match, component, props})` / `resolve(field)`），把现有 9 个 `Inputs/*` 平移为内置注册项，`calcInputComponent` 改为「优先 `field.Widget`，其次注册表匹配，最后回退 `TextInput`」；② 后端 `ModuleFieldStrut.Widget` 由 `WidgetAttribute` 或 `FieldMeta.Widget` 提供；③ 提供 `registerWidget` 全局扩展 API，供模块包在 `main.js` 装配；④ 输出与现状等价的映射表作为验收基线（同一批 18 个字段，渲染结果必须完全一致）。 |
| **工作量** | 3–5 人日 |
| **依赖** | G-02（需要 `Widget`/`DataType` 字段） |
| **风险** | 中：**渲染回归**是主要风险（`calcInputComponent` 被 `FormPageCore`、`DataTable`、`SearchInput` 多处复用）。缓解：保留旧函数与开关，逐页比对截图。 |
| **本版本可实施** | 是。旧分支保留，开关 `VITE_WIDGET_REGISTRY`。 |
| **需新增表/字段** | 无（仅契约字段，见 G-02）。 |

### G-04 服务端校验规则执行（RuleEngine）

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | 规则只「下发」不「执行」：`ModuleExportProvider.GetRules` 把 `[Required]`/`[StringLength]`/`[Unique]` 翻译成前端规则（`:265-280`），前端 `evalRules` 在提交前跑（`FormPageCore.js:553-558`）；服务端仅 `[ApiController]` 的模型校验 + 一次 `VerifyUnique`（`WebHost/Controllers/BaseCURDController.cs:55-61`、`Application/Base/BaseService.cs:425-444`）。绕过前端直接 POST 可写入不合规数据。 |
| **目标** | 校验成为**服务端强制点**，且规则可配置（不只在特性里），错误信息可本地化。 |
| **方案要点** | ① 新增 `IRuleEngine`：`ValidateAsync(module, values, phase)`，phase = `Create|Update|Delete|Submit`；② 内置规则提供者把特性规则（`Required/StringLength/Range/Unique/Regex`）与 `FieldRuleMeta` 合并；③ 在 `BaseService.AddAsync/UpdateAsync`（`BaseService.cs:261-293`、`:389-420`）插入校验调用（**在 `MapTo` 之前校验入参**，错误定向到字段）；④ 错误返回扩展 `{Message, Code, Errors:[{field, message}]}`，保持 `Message` 兼容；⑤ 提供 `IRuleHandler` 扩展点（业务自定义规则）。 |
| **工作量** | 3–4 人日 |
| **依赖** | G-01（可配置规则存 `FieldRuleMeta`）；最小可用版本可只依赖 G-02 |
| **风险** | 中高：现有 90 个页面的提交路径都会被新校验覆盖，**可能出现「以前能存现在不能存」的回归**。缓解：默认只启用 `Required/StringLength`（与数据库约束一致），其余规则按模块灰度。 |
| **本版本可实施** | 是（灰度开关 `Feature:ServerValidation:Modules` 白名单）。 |
| **需新增表/字段** | 无（规则表随 G-01）。 |

### G-05 行级数据权限（数据范围 PolicyEngine）

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | 只有功能权限：`IPermissionChecker.CheckIsGrantedAsync(string[])`（`Infrastructure/Permission/IPermissionChecker.cs`），实现只查角色-权限键（`Application/Basis/Permission/PermissionService.cs:48-55`）；`BaseQueryable.Queryable` 只注入租户条件（`Repository/BaseQueryable.cs:35-38`），无人员/部门条件；`Role` 无数据范围字段（`Entity/Basis/Role.cs:10-64`）；`BillBeDept`/`IHaveDept` 无消费方（`grep` 在 Application 层零引用）。 |
| **目标** | 支持「本人 / 本部门 / 本部门及下级 / 指定部门 / 全部」五种数据范围，且强制在查询侧生效。 |
| **方案要点** | ① `Role` 增加 `DataScope`（枚举字典）+ `DataScopeDeptIds`（部门集合）；② 新增 `IDataPolicy`：`IQueryable<T> Apply<T>(IQueryable<T>, DataPolicyContext)`，在 `BaseQueryable.Queryable` 构造后统一追加（**替换而不是叠加**现有租户条件逻辑，保证两个条件都在**唯一入口**）；③ `Dept` 树用 `TreeCode` 前缀匹配实现「含下级」（`Entity/Public/ITreeEntity.cs:10-20` 已有 `TreeCode`）；④ 需要「单据归属部门」语义的模块，启用 `IHaveDept` 并写 `BillBeDept`（复活现有死代码，而不是新增概念）；⑤ 与 G-01 结合，把「模块是否受数据权限约束」做成元数据标记。 |
| **工作量** | 5–7 人日 |
| **依赖** | 无（建议在 G-01 之后做，以便按模块开关） |
| **风险** | 高：**数据可见性变化是最高风险的变更**。可能的后果：管理员看不到数据、流程审批人看不到待办、报表统计口径变化。缓解：默认范围 `All`（等价现状）；按模块灰度；提供「管理员豁免」与「流程参与人豁免」显式规则；上线前用真实租户数据做对比脚本（只读）。 |
| **本版本可实施** | 是（默认关闭，逐模块开启）。 |
| **需新增表/字段** | `Role` 增 `DataScope(int?)`、`DataScopeDeptIds(string)`（序列化为逗号串，复用 `BaseEntityMapping.ConvertStringArray`，`Database/BaseEntityMapping.cs:185-198`）；迁移命令交用户执行。 |

### G-06 业务数据变更审计（AuditWriter）

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | 只有请求级与登录级日志：`ApiRequestLog`（`Entity/Basis/ApiRequestLog.cs:9-57`）+ `InvodeTimeMiddleware` 入 Redis（`Application/Basis/ApiRequestLog/ApiRequestLogService.cs:37-56`）、`LoginLog`；**无字段级变更留痕**（`grep "Audit|ChangeLog|操作日志"` 仅命中 `BaseService.cs` 注释「写审计字段」）。`BaseService` 只有 `MapTo`/`MapSet` 全量覆盖（`:404`），不保留前像。 |
| **目标** | 任意模块可开启「变更留痕」：谁、何时、哪个单据、哪些字段、前值/后值、来源（接口/IP/流程节点）。 |
| **方案要点** | ① 新增 `IAuditWriter` + `AuditLog` 实体（单据Id、模块、动作、字段、前值、后值、操作人、时间、IP、TraceId、批次）；② 采集点放在**仓储层**而不是服务层：`BaseRepository.AddAsync/UpdateAsync/DeleteAsync`（`Repository/BaseRepository.cs:36-110`）能拿到 `EntityEntry` 的原值（`OriginalValues`），避免每业务服务改代码；③ `UpdateAsync` 目前是 `entityEntry.State = Modified` 全列覆盖（`:101-102`），需先 `Attach` + 逐列比对，才能得到真实 diff（**这一步同时修复全列覆盖问题**，见 §5）；④ 元数据开关 `ModuleMeta.AuditEnabled`；⑤ 查询入口：`/api/audit/list?module=&billId=`。 |
| **工作量** | 4–6 人日 |
| **依赖** | G-01（模块级开关）；可与 G-05 并行 |
| **风险** | 中：① 全列覆盖改逐列会改变 `UPDATE` 语义（并发/默认值场景），需回归；② 审计表增长快，需要归档策略（本期只做按月分区字段，不做归档作业）。 |
| **本版本可实施** | 是（按模块开启，默认全关）。 |
| **需新增表/字段** | 新增实体 `AuditLog`（`ModuleName`、`Bill_Id`、`Action`、`FieldName`、`BeforeValue`、`AfterValue`、`Operator_Id`、`OperateTime`、`IPAddress`、`TraceId`、`Batch_Id`；建议 `INotGenerateKey` 由雪花生成以避免热点，参考 `Entity/Basis/ApiRequestLog.cs:9` 的写法）。映射 `Mapping/Basis/AuditLog/AuditLogMapping.cs` 派生 `BaseEntityMapping<AuditLog>`；`AuditLog` **不**实现 `IHasTenant` 时需显式加 `Tenant_Id` 列以便按租户查询。迁移命令交用户执行。 |

---

## 3. P1 明细

### G-07 Excel 导入

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | 导出完整（`Application/ExcelExport/ExcelExportProvider.cs:22-145`，5 万行上限 `:15`）；导入**零实现**（`grep "Import"` 在 `FastFrame.WebHost`/`FastFrame.Application` 零命中）。 |
| **目标** | 任意模块可「下载模板 → 上传 → 校验报告 → 事务导入」，支持更新已存在记录。 |
| **方案要点** | ① `IImportProvider`（解析器可换：EPPlus/xlsx/csv）+ `ImportResult`（成功/失败行 + 逐字段错误）；② 列映射来自元数据（复用 `GenerateExcelColumns` 的列定义，反向生成模板）；③ 导入走 `IDataEngine`（G-04 的 RuleEngine 自动生效）以保证校验一致；④ 分批提交（默认 500 行/批）+ 单批事务 + 失败可回滚；⑤ 唯一键冲突策略：跳过/更新（元数据配置）；⑥ 前端：列表工具条增加「导入」按钮 + 结果对话框（只对 `ModuleStrut.AllowImport` 显示）。 |
| **工作量** | 6–9 人日 |
| **依赖** | G-04（复用校验）；G-01（列配置）可选 |
| **风险** | 中：大文件内存与超时；字典/关联字段的文本→ID 反查易错（需要明确「按名称匹配」的歧义处理）。 |
| **本版本可实施** | 是（新增端点 `/api/{controller}/Import`，不动现有端点）。 |
| **需新增表/字段** | 无（可选：`ColumnMeta` 随 G-12）。 |

### G-08 附件租户隔离与元数据增强

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | `Resource : IEntity`（`Entity/Basis/Resource.cs:10`）**未实现 `IHasTenant`**；存储路径 `年/月/日/长ID` 无租户段（`WebHost/Privder/LocalResourceProvider.cs:43-52`）；MD5 去重跨租户复用同一物理文件（`Application/Basis/Resource/ResourceService.cs:66-77`）。 |
| **目标** | 附件按租户隔离（逻辑 + 物理），且不破坏既有文件可访问性。 |
| **方案要点** | ① `Resource` 增加 `Tenant_Id`，加租户过滤（走 G-13 的统一过滤器）；② `LocalResourceProvider.MakeDirectoryAsRelativelyPath` 前置 `{tenant_id}` 段；③ 兼容策略：新建文件走新路径；**旧文件路径不入库修改**，读取时按「新路径不存在 → 回退旧路径」双探（避免一次性搬文件）；④ MD5 去重限定在同租户内（查询加租户条件即可）；⑤ 若需物理迁移，提供**只读校验脚本**给运维（不在本期执行）。 |
| **工作量** | 3–5 人日 |
| **依赖** | G-13（租户上下文/过滤器） |
| **风险** | 中高：存量文件访问路径变化会直接导致「附件 404」。缓解：双探回退 + 灰度租户。 |
| **本版本可实施** | 是（双探回退保证可回退）。 |
| **需新增表/字段** | `Resource` 增 `Tenant_Id(string, 25)`；映射 `Mapping/Basis/Resource/ResourceMapping.template.cs` 增加租户列与索引（注意 `BaseEntityMapping.cs:67-72` 的租户映射目前被注释，需先恢复或在该映射内显式配置）。迁移命令交用户执行。 |

### G-09 数据字典能力补齐

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | `EnumItem` 有树、类别、数值/文本、排序、系统内置标记（`Entity/Basis/EnumItem.cs:11-74`）；`IEnumItemProvider.EnumValues(int)`（`Infrastructure/Module/IEnumItemProvider.cs:6-10`）；前端 `EnumItemInput` 按 `EnumItemInfo` 命中（`components/Inputs/index.js:52-57`）。缺：启用状态过滤、租户扩展项、多语言文本、缓存失效、字典项权限。 |
| **目标** | 字典成为「可运维的主数据」，支持租户追加项与停用。 |
| **方案要点** | ① `IEnumItemProvider` 加缓存（含租户维度）与 `InvalidateAsync(dictKey)`；② 取值统一过滤 `Enabled == enabled`（字段已存在，`:22-23`）；③ 租户扩展：`EnumItem` 增加 `Tenant_Id`（基类已有，`BaseEntity.cs:49-50`），查询时 `Tenant_Id is null OR Tenant_Id == 当前租户`；④ 多语言预留：`TextValue` 旁增 `TextValueEn`（本期不做界面，只留字段，避免二次迁移）；⑤ 校验：引用字典的字段，服务端校验值存在于该字典（并入 G-04 规则）。 |
| **工作量** | 3–4 人日 |
| **依赖** | G-13（租户）；G-04（校验） |
| **风险** | 低—中：`EnumItem` 是全局基础数据，误加过滤会导致「字典突然变空」。缓解：先用 `Tenant_Id is null` 历史数据做默认可见。 |
| **本版本可实施** | 是。 |
| **需新增表/字段** | `EnumItem` 增 `TextValueEn(string,150,可空)`（仅预留）。迁移命令交用户执行。 |

### G-10 通知统一出站契约

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | 站内 `Notify`（`Entity/Basis/Notify.cs:10-43`）、SignalR `MapHub<MessageHub>("/hub/message")`（`WebHost/Program.cs:389`）、邮件/IM 表（`Entity/Chat/Email*`、`Message/Group*`）、流程通知配置 `FlowNodeEvent`（`Entity/Flow/FlowNodeEvent.cs:22-39`）彼此独立；`IEventBus` 纯进程内（`Infrastructure/EventBus/EventBus.cs:8-31`）；`MessageQueue` 为 Redis List 自实现（无重试/死信）。 |
| **目标** | 一个「发送意图」入口，多渠道分发，有模板、有重试、有投递状态。 |
| **方案要点** | ① `INotificationDispatcher` + `INotificationChannel`（站内/邮件/短信/WebHook 四个实现，本期只实现站内+邮件）；② 模板表（键 + 渠道 + 标题/正文模板 + 变量）；③ 出站队列复用 `MessageQueue`，加「重试次数/下次重试时间/最后错误」；④ 订阅偏好（用户 × 消息类型 × 渠道）；⑤ 流程通知改调 Dispatcher（保留 `FlowNodeEvent` 配置语义，不改表）。 |
| **工作量** | 5–7 人日 |
| **依赖** | 无（建议在 G-11 之后，避免与生成器改动冲突） |
| **风险** | 中：现有 `Notify` 写入路径（`NotifyService`）与流程通知需并行一段时间，双写风险。缓解：先只做「新增入口」，旧入口不动。 |
| **本版本可实施** | 是。 |
| **需新增表/字段** | `NotificationTemplate`（`Key`、`Channel`、`TitleTemplate`、`BodyTemplate`、`Enabled`）、`NotificationMessage`（`TemplateKey`、`Channel`、`Target_Id`、`PayloadJson`、`Status`、`RetryCount`、`NextRetryTime`、`LastError`、`Tenant_Id`）。映射派生 `BaseEntityMapping<T>`。迁移命令交用户执行。 |

### G-11 代码生成器升级

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | 控制台交互式生成（`FastFrame.CodeGenerate/Program.cs:12-81`）；目标存在即跳过（`:88-91`）；`DefaultQueryable` 把实体→DTO 投影写死为 join（`OaLeaveService.template.cs:23-64`），加字段必须重新生成或手写；无差异检测、无 `--dry-run`、无生成物哈希。 |
| **目标** | 生成器可「增量安全地」重生成；关联投影可由元数据推导，减少手写 join。 |
| **方案要点** | ① 引入「生成清单」`codegen.manifest.json`（目标路径 + 模板版本 + 内容哈希），支持 `--dry-run`/`--diff`/`--force`；② `DefaultQueryable` 模板改为按 `[RelatedTo]` 元数据循环生成 join（模板内数据驱动，而非硬编码字段列表）；③ 增加 `--module` 参数支持只生成指定模块；④ 生成物与手写部分的边界加注释标记（`// <generated>` 区段），未来可做「区段内覆盖」。 |
| **工作量** | 6–10 人日 |
| **依赖** | G-02（`DataType`/`Relate` 元数据） |
| **风险** | 中：模板改动会影响所有后续生成（不影响已有文件，因为跳过）。主要风险是新模板产物编译不过，需以 OA 模块为唯一验收样本。 |
| **本版本可实施** | 是（生成器是独立控制台，不影响运行时）。 |
| **需新增表/字段** | 无。 |

### G-12 菜单 / 按钮 / 列配置元数据化

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | 前端路由与菜单**全静态**：`router/index.js:38-65` 由 `router/areas/*.js` 生成，`areas/basis.js:3-52` 硬编码区域/模块/页面清单，权限键硬写 `permission: "${key}.${page.permission}"`（`router/index.js:52`）；列来自反射顺序（`generate.js:105-123`），用户列配置不持久化（`ListPageCore.js:296-319`）。 |
| **目标** | 菜单/按钮/列顺序由服务端下发，支持按角色与租户差异化，支持用户个人列设置。 |
| **方案要点** | ① 新增 `MenuMeta`（区域/分组/菜单/路由/权限键/排序/图标/可见性）与 `ColumnMeta`（模块 + 字段 + 顺序 + 宽度 + 是否默认显示 + 是否冻结）；② 端点 `/api/meta/menus`（按当前用户权限裁剪）、`/api/meta/columns/{module}`；③ 前端 `loadAreas` 改为「服务端优先 + 静态兜底」（静态清单作为 fallback，保证离线/失败可用）；④ 用户个人列设置存 `ColumnMeta` 的 `User_Id` 变体（或独立 `UserColumnPref`），先做后者更简单。 |
| **工作量** | 4–6 人日 |
| **依赖** | G-01/G-02（元数据持久化与版本）；G-05（按权限裁剪更完整） |
| **风险** | 中高：路由是首屏关键路径，服务端菜单失败会导致「整站空白」。必须有静态兜底与超时（建议 800ms）。 |
| **本版本可实施** | 是（开关 `VITE_REMOTE_MENU`）。 |
| **需新增表/字段** | `MenuMeta`（`Area`、`Group`、`Module`、`PageKey`、`Path`、`Title`、`Icon`、`PermissionKey`、`OrderVal`、`Enabled`、`Tenant_Id`）、`UserColumnPref`（`User_Id`、`ModuleName`、`ColumnsJson`）。映射派生 `BaseEntityMapping<T>`。迁移命令交用户执行。 |

### G-13 缓存 / 任务 / 文件的租户命名空间隔离

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | 缓存 key 只加全局 `channelPrefix`（`Infrastructure/Cache/CacheProvider.cs:41-51`）；Hangfire 使用单一 Redis 前缀（`WebHost/Program.cs:102-114`）；文件路径无租户段（`WebHost/Privder/LocalResourceProvider.cs:43-52`）；租户上下文只在 `AppSessionProvider`（`WebHost/Privder/AppSessionProvider.cs:24,143-156`），非 HTTP 场景（任务）取不到。 |
| **目标** | 所有「有状态资源」默认带租户命名空间；后台任务能显式携带租户。 |
| **方案要点** | ① 新增 `ITenantContext`（Scope 单例，可手动 `Push(tenantId)`），`IApplicationSession` 从它取租户（保持现有属性不变）；② `CacheProvider` 统一 `ConvertKey` 加租户段（`CacheProvider.cs:33-44` 是唯一改造点）；③ `IBackgroundJob` 增加租户参数重载，任务体内部 `Push` 上下文；④ 文件路径见 G-08；⑤ 全局过滤器见 G-08/G-05（统一到 `DataBase.OnModelCreating`）。 |
| **工作量** | 3–4 人日 |
| **依赖** | 无（建议最早做，作为 G-05/G-08 的前置） |
| **风险** | 中：缓存 key 变更会导致上线后缓存「全冷」（可接受）；若租户上下文为空时行为不一致（例如后台任务写无租户缓存），需明确「空租户 = 全局命名空间」规则。 |
| **本版本可实施** | 是。 |
| **需新增表/字段** | 无。 |

### G-14 API 开放与集成基础

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | Swagger 仅 `#if DEBUG`（`WebHost/Program.cs:217-278`）；无 API Key/OAuth；路由无版本段（`BaseController.cs:16`）；无出站 WebHook/事件订阅。 |
| **目标** | 能对外提供稳定 API：文档可发布、可鉴权、可限流、可版本化。 |
| **方案要点** | ① OpenAPI 在 Release 也可生成（受配置开关控制，且**仅内网/授权可访问**）；② `ApiClient` 实体（名称、Key 哈希、Scope 列表、租户、启用、过期）+ 鉴权中间件（Header `X-Api-Key`）与现有会话鉴权并存；③ 路由版本：新增 `api/v1/{controller}/{action}` 映射到现有控制器（**不改现有路由**）；④ 简单限流（按 Client + 路径，Redis 计数）；⑤ 出站 WebHook 预留接口（不实现投递）。 |
| **工作量** | 5–8 人日 |
| **依赖** | G-13（租户上下文）；建议在 G-06 之后（审计能记录 API 调用） |
| **风险** | 中：对外开放面扩大是安全风险（上一轮评审 P0-01/02 的前提修复必须先完成）。**本条应在评审 P0 项修复后才实施。** |
| **本版本可实施** | 可实施但不建议本版本（依赖安全前置）。 |
| **需新增表/字段** | `ApiClient`（`Name`、`KeyHash`、`Scopes`、`Tenant_Id`、`Enabled`、`ExpireTime`、`LastUsedTime`）。映射派生 `BaseEntityMapping<T>`。迁移命令交用户执行。 |

### G-15 定时任务可运维

| 项 | 内容 |
| --- | --- |
| **现状（证据）** | 任务只在代码里声明：`IntervalWorkAttribute(jobId, cron)`（`Infrastructure/IntervalWork/IntervalWorkAttribute.cs:11-28`）+ 启动反射注册（`IntervalWork/IntervalWorkServiceInit.cs:16-34`）；唯一实例 `ApiRequestLogService.BackgroundInsert`（`Application/Basis/ApiRequestLog/ApiRequestLogService.cs:37`）。无任务列表/启停/手动执行/历史。 |
| **目标** | 任务定义可配置（周期、参数、启用），可手动触发，可查执行历史。 |
| **方案要点** | ① `JobDefinition` 实体（`JobKey`、`Cron`、`ParamsJson`、`Enabled`、`Tenant_Id`、`LastRunTime`、`LastStatus`）；② 启动时「代码特性 + DB 定义」合并（DB 覆盖 cron/enabled）；③ `JobRunLog`（`JobKey`、开始/结束、耗时、状态、错误摘要）；④ 管理页（复用通用 CRUD）；⑤ 手动执行端点（需权限）。 |
| **工作量** | 4–6 人日 |
| **依赖** | G-13（租户）、G-06（可选，记录操作人） |
| **风险** | 中：任务与租户的关系需要明确（是「每租户一条」还是「全局一条、内部迭代租户」）；选错会导致任务重复执行。建议本期只支持全局任务 + 显式租户参数。 |
| **本版本可实施** | 是。 |
| **需新增表/字段** | `JobDefinition`、`JobRunLog`。映射派生 `BaseEntityMapping<T>`。迁移命令交用户执行。 |

---

## 4. P2 明细

| 编号 | 名称 | 现状（证据） | 目标 | 方案要点 | 工作量 | 依赖 | 风险 | 本版本 | 新增表/字段 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| G-16 | 多语言 | 仅 Vuetify 中文包（`plugins/vuetify.js:4,12-13`），业务文案硬编码中文（`FormPageCore.js:30-62`、`ListPageCore.js:20-82`）；后端文案来自 XML 注释单语言（`Infrastructure/Module/XmlModuleDesProvider.cs`） | 中英双语可切换，元数据文案可翻译 | ① 前端引入 `vue-i18n`，把 `ListPageCore/FormPageCore/Inputs` 中的字面量抽为 key；② 后端 `IModuleDesProvider` 支持「资源键」而非直出文本；③ `FieldMeta` 增 `DescriptionEn`；④ 字典 `TextValueEn`（G-09 已预留） | 8–12 | G-01/G-02 | 中：字面量散落在 90 个 `.vue` 与 3 个核心 js，漏翻会中英混杂 | 否 | `FieldMeta.DescriptionEn`；`ModuleMeta.DescriptionEn` |
| G-17 | 主题/品牌/布局 | 仅 `themeColor` 存 localStorage（`src/store/index.js:74,192`）；无 Logo/品牌/布局元数据 | 租户级品牌（Logo、主色、登录页、菜单布局） | ① `Tenant` 增 `ThemeJson`/`Logo_Id`（`Entity/Basis/Tenant.cs:11-71` 已有 `HandIcon_Id`）；② 首屏接口下发主题；③ Vuetify theme 动态构建 | 4–6 | G-13 | 低 | 是 | `Tenant` 增 `ThemeJson(string,500)` |
| G-18 | 插件化/模块包 | 单宿主全量引用（`FastFrame.WebHost.csproj` 引用 5 项目）；`grep Plugin/AssemblyLoadContext` 零命中；`FastFrame.SourceGenerator` 为死项目（`Class2.cs:15-29`） | 业务模块可独立打包、按租户启用、热装配 | ① `module.json` 清单（模块名、程序集、依赖、迁移、菜单、权限定义）；② `AssemblyLoadContext` 加载 + `AddApplicationPart` 注册控制器；③ `IPluginModule` 装配接口；④ 清理死项目 SourceGenerator | 10–15 | G-01/G-12/G-19 | 高：程序集隔离、DI 生命周期、EF 模型合并都会踩坑；建议先做「单模块拆出」PoC | 否 | 无（用清单文件，不建表） |
| G-19 | 可视化表单设计器 | 无设计器（`views` 下仅 `Flow/Design`）；表单由 `FormPageCore` 按元数据自动生成，布局不可配（`FormPageCore.js:773-809`） | 拖拽设计表单布局/控件/联动/分组，产出 `FormMeta` | 详见 `designs/form-designer.md` | 12–18 | G-01/G-02/G-03 | 中高：设计器产物与现有自动布局的「双模式」共存复杂 | 否 | `FormMeta`、`FormFieldMeta` |
| G-20 | 列表/页面设计器 | 列由反射顺序决定（`generate.js:105-123`），无持久化列配置（`ListPageCore.js:296-319`）；页面固定四段（`ListPage.vue`） | 配置列、查询项、按钮、视图（表格/卡片/树表），产出 `ViewMeta` | 详见 `designs/list-page-designer.md` | 12–18 | G-01/G-02/G-12 | 中高：与 G-12 列配置有重叠，需先定「谁拥有列定义」 | 否 | `ViewMeta`、`ViewFieldMeta` |
| G-21 | 流程设计器重构 | 树形节点列表 + 四个属性面板（`FlowDesign.vue` 635 行、`FlowNode.vue` 576 行）；无并行/加签/转办/驳回指定 | 画布式设计（节点拖拽、连线、条件分支可视化），运行时补齐并行网关与加签 | 详见 `designs/flow-designer-refactor.md` | 15–22 | G-19（复用画布组件） | 高：流程运行时改动风险最高（在途实例兼容） | 否 | `FlowNode` 增 `NodeType/GatewayConfig`；新增 `FlowNodeLink`、`FlowTaskOperation` |
| G-22 | 可观测性 | `grep HealthCheck` 零命中；无指标/追踪；日志 log4net 文件 + Redis 请求日志 | 健康检查、关键指标、慢请求追踪 | ① `/health`（DB/Redis/Hangfire 三项）；② `Microsoft.Extensions.Diagnostics.HealthChecks`；③ 关键路径 `Activity` + TraceId 透传到审计（G-06 已留 `TraceId`） | 3–5 | G-06（可选） | 低 | 是 | 无 |
| G-23 | 部署形态 | 手工 `publish.ps1` + IIS `web.config` + nginx `src/fast.conf`；无容器/CI（`find Dockerfile/*.yml` 零命中） | 容器镜像 + CI 流水线 + 回滚 | ① Dockerfile（多阶段，SDK 11）；② compose（MySQL/Redis）；③ CI：还原→构建→测试→打包；④ 回滚：镜像 tag + 迁移前备份 | 5–8 | 无 | 中：`global.json` 固定 SDK `11.0.101`（评审 P2-25），镜像必须对齐 | 是 | 无 |

---

## 5. 与上一轮评审的衔接

| 本文项 | 关联评审项 | 关系 |
| --- | --- | --- |
| G-05 行级数据权限 | 评审 P0-03（租户上下文可伪造）、P1-15（过滤未下沉） | **构建筑在同一处**：`BaseQueryable.cs:35-38` 是租户过滤唯一入口，也是数据权限要注入的位置。建议与评审 P1-15 一并改造（统一到 EF 全局过滤器），否则会出现「两套 Where 叠在一起」。本文不重复漏洞描述。 |
| G-06 业务数据审计 | 评审 P1-12（无并发控制、全列覆盖） | G-06 需要在 `BaseRepository.UpdateAsync`（`:93-110`）取原值 diff，这**顺带**要求改成「逐列变更」，与评审 P1-12 的修复方向一致。实施时合并为一次改动更省成本。 |
| G-08 附件租户隔离 | 评审 P0-02（上传无鉴权/穿越）、P1-15 | 上传鉴权已在补丁中加入（`ResourceMiddleware.cs:66-72` 要求登录）；G-08 只做**租户维度**，不与评审的安全修复冲突。 |
| G-01 元数据持久化 | 评审 P2-x（无直接对应） | 纯能力补齐，无安全影响。 |
| G-14 API 开放 | 评审 P0-01/P0-05（身份可伪造、口令弱哈希） | **硬前置**：身份与口令问题未修前，不应对外开放 API。已在 G-14 风险中标注。 |
| G-23 部署形态 | 评审 P2-25（`global.json` 固定 SDK）、P1-10（提供程序切换未验证） | 容器镜像的 SDK 版本必须与 `global.json` 一致；CI 中应加入「模型快照与数据库一致性」检查（但**不自动执行迁移**）。 |

---

## 6. 依赖顺序与工作量汇总

```
第一梯队（无依赖，可并行）
  G-02 契约加固 ──┐
  G-13 租户上下文 ─┼──► 第二梯队
  G-22 健康检查    │
                  ▼
第二梯队（依赖第一梯队）
  G-01 元数据持久化（依赖 G-02）
  G-05 数据权限（依赖 G-13）
  G-08 附件隔离（依赖 G-13）
  G-09 字典（依赖 G-13）
  G-11 生成器（依赖 G-02）
  G-23 部署（独立）
                  ▼
第三梯队（依赖 G-01）
  G-03 控件注册表（依赖 G-02）
  G-04 服务端校验（依赖 G-01/02）
  G-06 审计（依赖 G-01）
  G-07 导入（依赖 G-04）
  G-10 通知（依赖 G-01 可选）
  G-12 菜单/列（依赖 G-01/02）
  G-15 任务（依赖 G-13）
                  ▼
第四梯队（设计器与平台化）
  G-19 表单设计器 → G-20 列表设计器 → G-21 流程设计器
  G-16 多语言 / G-17 主题 / G-18 插件化
  G-14 API 开放（需安全前置）
```

| 级别 | 人日合计 | 说明 |
| --- | --- | --- |
| P0（6 项） | 23–34 | 本版本主体 |
| P1（9 项） | 39–57 | 分批落地 |
| P2（8 项） | 69–104 | 跨版本 |
| 合计 | 131–195 | 不含联调、回归、安全修复（评审项另计） |

> 工作量口径提示：以上为「一人天」，未含评审 P0/P1 修复（那部分按评审报告口径另计），也未含迁移执行与数据校验的运维成本。
