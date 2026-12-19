# 本版本（Phase 2）建议实施清单

> 范围：从 `gap-list.md` 中挑选 **6 项支撑性能力**，全部满足「独立补丁 / 可独立回退 / 不破坏现有 API」。
> 原则：**先补元数据与隔离地基，再补强制点（校验/审计），最后补用户可感知功能（导入/附件）**。
> 不在本清单内的能力（设计器、插件化、多语言、流程重构）一律排到后续版本，避免本版本失控。

---

## 0. 总体约束（对全部 6 项生效）

| 约束 | 具体要求 |
| --- | --- |
| 不改现有 API | 现有 `/api/{controller}/{action}` 路径、请求体、返回字段**零变更**；新能力一律新增端点或新增可选字段 |
| 不生成迁移文件 | 只改实体、`DbContext`、映射；迁移命令以文本形式交付给用户执行（见 §7） |
| 不执行 DDL / EF 命令 | 实施过程中禁止 `dotnet ef database update`、禁止裸 SQL 脚本 |
| 不碰禁区 | `Migrations/**`、`bin/obj`、`node_modules`、`dist`、`public/libs`、`wwwroot/lib` |
| 可回退 | 每项配一个配置开关；关闭后代码路径回到当前实现；数据表保留（不删表、不改列语义） |
| 可独立 | 每项是一个独立补丁，可单独应用/回滚，不与其他项产生编译依赖（M3 例外：依赖 M2 的接口，但 M2 未应用时 M3 不启用） |
| 证据可追溯 | 每项的实施说明需给出「改动前行为 → 改动后行为」的对照与验证命令 |

**统一开关位置**：`src/api/FastFrame.WebHost/appsettings.json` 新增 `"Feature"` 节（新增节，不改既有键）。

---

## 1. M1 元数据契约加固与版本化

| 项 | 内容 |
| --- | --- |
| **对应缺口** | G-02（P0） |
| **实施顺序** | 第 1（无依赖，其他项的契约基础） |
| **依赖** | 无 |
| **目标** | 元数据带版本/ETag/扩展位；前端缓存可精准失效；为覆盖层与设计器预留字段 |
| **涉及文件/模块** | `src/api/FastFrame.Infrastructure/Module/ModuleStruct.cs`、`ModuleFieldStrut.cs`（新增字段）<br>`src/api/FastFrame.WebHost/Privder/ModuleExportProvider.cs`（计算版本哈希）<br>`src/api/FastFrame.WebHost/Controllers/CommonController.cs`（ETag / 304）<br>`src/admin/vue-admin/src/generate.js`（缓存键 + 版本协商）<br>新增：`FastFrame.Infrastructure/Module/MetadataVersion.cs`（哈希算法，纯函数） |
| **改动要点** | ① `ModuleStruct` 增 `Version`、`SchemaRevision`、`Tenant_Id`；`ModuleFieldStrut` 增 `DataType`、`Widget`、`Props`、`OrderVal`、`Permission`、`Ext`（全部可空/默认值，旧前端忽略）<br>② 版本 = 对「模块名 + 字段列表稳定序列化」做 SHA256 取前 16 位<br>③ `moduleStruts` 端点写 `ETag`，支持 `If-None-Match` → 304<br>④ 前端缓存键 `name@version`，首次仍按 name 请求，拿到 304 时复用旧对象 |
| **验证方式** | ① `curl -i /api/common/moduleStruts/oaleave` 两次：第二次带 `If-None-Match` 应返回 304<br>② 修改任一实体特性后重启，`ETag` 必须变化<br>③ 前端：打开列表页，Network 中元数据请求第二次为 304；把后端重启并改特性后，页面刷新能拿到新元数据<br>④ 回归：随机抽 5 个页面（User/Role/Dept/OaLeave/WorkFlow），表单与列表渲染与改动前一致 |
| **明确不做** | 不做元数据持久化（留给 M2）；不做租户差异化元数据；不改 `ModuleStruct` 已有字段语义 |
| **风险与对策** | 前端缓存逻辑改动是唯一风险点 → 开关 `Feature:MetaVersioning`（后端关闭时不发 ETag、前端退化为旧逻辑） |

---

## 2. M2 元数据覆盖层与双源合并

| 项 | 内容 |
| --- | --- |
| **对应缺口** | G-01（P0） |
| **实施顺序** | 第 2（依赖 M1 的契约字段） |
| **依赖** | M1 |
| **目标** | 元数据可持久化、可覆盖、可按租户差异化、可失效；反射退化为 Base 源 |
| **涉及文件/模块** | 新增项目 `src/api/FastFrame.Metadata`（`IMetadataProvider`、`IMetadataResolver`、`ReflectionMetadataProvider`、`DbMetadataProvider`、`MetadataCache`）<br>新增实体 `src/api/FastFrame.Entity/Metadata/ModuleMeta.cs`、`FieldMeta.cs`、`FieldRuleMeta.cs`<br>新增映射 `src/api/FastFrame.Database/Mapping/Metadata/*.cs`<br>改造 `src/api/FastFrame.WebHost/Privder/ModuleExportProvider.cs`（委派给 Resolver，签名不变）<br>改造 `src/api/FastFrame.WebHost/Program.cs`（注册新服务，`:166` 附近）<br>改造 `src/api/FastFrame.Application/FastFrame.Application.csproj` 或 `WebHost.csproj`（项目引用） |
| **改动要点** | ① 反射源：把现有 166 行反射逻辑迁出 `WebHost`，去掉 `IApplicationSession` 依赖；默认表单值改由 `IModuleDefaultValueProvider` 扩展点提供（默认实现保留现有「当前用户+当前时间」逻辑）<br>② 覆盖源：读三张新表，**只覆盖非空字段**<br>③ 合并顺序 `Base → 全局 → 租户`；结果进 `IMemoryCache`，键含版本与租户<br>④ `RegisterModule` 语义从「Add」改为「覆盖 + 失效」（修正 `ModuleExportProvider.cs:242-248` 的 `Add` 抛异常问题）<br>⑤ 提供 `/api/studio/metadata/{module}` 的最小保存端点（PATCH 字段覆盖），本期不做 UI |
| **验证方式** | ① `Feature:MetaOverlay=false`：所有页面元数据与 M1 后完全一致（diff JSON）<br>② 开启后手工插一条 `FieldMeta`（把 `OaLeave.Reasons` 的 `Hide` 设为 `Form`）：表单中该字段消失，列表仍在<br>③ 清除缓存端点或重启后生效；`ETag` 变化<br>④ 多实例（若可模拟）：两实例读到同一覆盖结果<br>⑤ 回归：`HaveCheckModuleList`/`HaveNumberModuleList`（`ModuleExportProvider.cs:202-236`）仍正确 |
| **明确不做** | 不做设计器 UI；不做「新增字段」（只覆盖已有字段的展示属性）；不做动态实体/运行期建表；不删表不删列 |
| **需新增表** | `ModuleMeta`、`FieldMeta`、`FieldRuleMeta`（字段定义见 `gap-list.md` G-01） |
| **风险与对策** | ① 迁移风险：三张表与现有表无外键，可独立上线；缺省空表 = 现有行为<br>② 默认值生成迁移遗漏 → 用「新建 OaLeave 表单，`Create_User_Id`/`CreateTime` 必须有值」作为门禁<br>③ 循环依赖（Metadata 项目被 WebHost 与 Application 同时引用）→ 只允许 `WebHost → Metadata → Application`，Metadata 不反向引用 Application |

---

## 3. M3 服务端校验规则执行

| 项 | 内容 |
| --- | --- |
| **对应缺口** | G-04（P0） |
| **实施顺序** | 第 3 |
| **依赖** | M1（契约字段）；与 M2 可解耦（M2 未应用时规则只来自特性） |
| **目标** | 校验成为服务端强制点；错误可定位到字段；规则可配置 |
| **涉及文件/模块** | 新增 `src/api/FastFrame.Application/Validation/IRuleEngine.cs`、`RuleEngine.cs`、`IRuleHandler.cs`、`BuiltInRuleHandlers.cs`<br>改造 `src/api/FastFrame.Application/Base/BaseService.cs`（`AddAsync` `:261-293`、`UpdateAsync` `:389-420` 插入校验）<br>改造 `src/api/FastFrame.WebHost/Middleware/ExceptionMiddleware.cs`（错误体增加 `Errors`）<br>改造 `src/api/FastFrame.WebHost/Program.cs`（注册） |
| **改动要点** | ① `ValidateAsync(module, values, phase)`：合并「特性规则」与 `FieldRuleMeta`<br>② 校验位置：`MapTo` **之前**（拿 DTO 入参，字段名可直接对应），错误聚合后一次性抛出<br>③ 默认启用规则：`Required`、`StringLength`、`Range`（与数据库约束一致）；`Unique` 走现有 `VerifyUnique` 不重复<br>④ 错误体：`{ Message, Code, Errors:[{field,message}] }`，`Message` 保持兼容（拼接摘要）<br>⑤ 白名单开关：`Feature:ServerValidation:Modules = ["oaLeave"]`，空 = 全关 |
| **验证方式** | ① 白名单关闭：现有 90 个页面读写正常（抽 5 个模块回归）<br>② 白名单开启 `oaLeave`：直接用 `curl` 提交缺失必填字段 → 400 且 `Errors` 指明字段<br>③ 长度超限 → 400；合法数据 → 200 且落库<br>④ 前端表单：错误提示仍正常（前端规则未删除） |
| **明确不做** | 不做业务自定义规则的 UI；不做跨字段规则（依赖/条件必填）—— 留给表单设计器的规则引擎；不改前端校验逻辑 |
| **风险与对策** | 「以前能存现在不能存」是最大风险 → 默认全关 + 按模块灰度；上线前对每个开设模块做「存量数据扫描」（只读），确认存量数据本身满足规则 |

---

## 4. M4 业务数据变更审计

| 项 | 内容 |
| --- | --- |
| **对应缺口** | G-06（P0） |
| **实施顺序** | 第 4 |
| **依赖** | M2（模块级开关）；可独立先做「全模块开关」版本 |
| **目标** | 关键模块的增删改有字段级留痕，可查询、可按单据追溯 |
| **涉及文件/模块** | 新增实体 `src/api/FastFrame.Entity/Basis/AuditLog.cs`（`INotGenerateKey`）<br>新增映射 `src/api/FastFrame.Database/Mapping/Basis/AuditLog/AuditLogMapping.cs`<br>新增 `src/api/FastFrame.Application/Audit/IAuditWriter.cs`、`AuditWriter.cs`、`AuditOptions.cs`<br>改造 `src/api/FastFrame.Repository/BaseRepository.cs`（`AddAsync :36-53`、`UpdateAsync :93-110`、`DeleteAsync :58-76`）<br>改造 `src/api/FastFrame.Repository/BaseRepository.cs` 的 `UpdateAsync` 为「逐列比对」（顺带修正全列覆盖）<br>新增 `src/api/FastFrame.WebHost/Controllers/Basis/AuditLog/AuditLogController.cs` |
| **改动要点** | ① 在仓储层采集：`UpdateAsync` 先取 `OriginalValues` 再 `SetValues`，diff 出变化列<br>② 审计写入走**提交后事件**（`AddCommitEventListen`，`BaseRepository.cs:28-31`），保证「事务成功才记审计」<br>③ 批量场景用同一 `Batch_Id`（雪花）串联<br>④ 开关：`Feature:Audit:Modules = ["oaLeave","user"]`<br>⑤ 查询端点 `/api/AuditLog/List?module=&billId=`，复用 `BaseCURDController` 的只读部分 |
| **验证方式** | ① 开关关闭：无审计记录，业务行为不变<br>② 开启 `oaLeave`：改一条单据的 2 个字段 → `AuditLog` 有 2 条（或 1 条含 2 个字段，取决于表设计），前值/后值正确，操作人/IP 正确<br>③ 事务失败时（人为制造异常）→ 审计表无记录<br>④ 并发修改同一单据 → 两条审计，`Batch_Id` 不同<br>⑤ 性能：列表页 100 条更新，耗时不显著增加（对比基线） |
| **明确不做** | 不做审计归档作业；不做「审计回放/还原」；不审计查询操作；不审计系统内置实体（`User` 口令等敏感字段需显式排除） |
| **风险与对策** | ① `UpdateAsync` 逐列比对改变 UPDATE 语义（并发/默认值）→ 需要完整回归；并发问题见评审 P1-12，建议同批修复<br>② 敏感字段泄露 → 审计写入前按字段名黑名单（`Password`/`EncryptionKey`）脱敏<br>③ 表增长 → 本期只加索引 `(ModuleName, Bill_Id)` 与 `OperateTime`，归档下期 |

---

## 5. M5 Excel 导入

| 项 | 内容 |
| --- | --- |
| **对应缺口** | G-07（P1） |
| **实施顺序** | 第 5 |
| **依赖** | M3（复用校验，保证「导入与手工录入规则一致」）；M1（列定义来自元数据） |
| **目标** | 任意模块可「下载模板 → 上传 → 校验报告 → 事务导入」 |
| **涉及文件/模块** | 新增 `src/api/FastFrame.Application/ExcelImport/IImportProvider.cs`、`ExcelImportProvider.cs`、`ImportResult.cs`<br>新增 `src/api/FastFrame.WebHost/Controllers/BaseImportController.cs`（或直接在 `BaseController` 增两个 action，**推荐独立基类以免影响现有控制器**）<br>改造 `src/admin/vue-admin/src/components/Page/ListPageCore.js`（工具条增「导入」）+ `src/admin/vue-admin/src/components/Dialog/`（导入结果对话框）<br>复用 `src/api/FastFrame.Application/ExcelExport/ExcelExportProvider.cs:22-94` 的列生成逻辑 |
| **改动要点** | ① 模板 = 导出列定义（表头 + 一行示例 + 必填标记 + 字典说明页签）<br>② 导入解析：EPPlus 读第一个 sheet，表头与元数据列名映射（容忍顺序变化，不容忍改标题）<br>③ 逐行校验：类型转换 → 字典/关联解析（按 `TextValue`/`Name` 反查 Id）→ 调 `IRuleEngine`<br>④ 分批 500 行，单批事务；任一批失败 → 整单回滚（可配置「跳过错误行」模式）<br>⑤ 结果返回 `{ total, success, failed, errors:[{row, field, message}] }`，前端展示并可导出错误行 |
| **验证方式** | ① 下载 `OaLeave` 模板 → 填 3 行合法数据 → 导入成功，列表可见<br>② 填 1 行缺必填 + 1 行字典值不存在 → 失败行定位到行号与字段，合法行不入库（回滚模式）<br>③ 切换「跳过错误行」模式 → 合法行入库，错误行报告<br>④ 关联字段（`Dept_Value`）按名称正确解析为 Id<br>⑤ 500+ 行导入耗时与内存可接受（建议 <10s） |
| **明确不做** | 不做导入模板自定义（列映射编辑器）；不做异步大文件导入（后台任务版）；不做 CSV；不做更新已存在记录的复杂策略（本期只做「新增」，可选「按主键更新」） |
| **风险与对策** | ① 关联字段按名称反查可能重名 → 重名时该行报错并要求改用编码<br>② 大文件内存 → 限制单次 5000 行，超出提示分批<br>③ 与导出列定义耦合 → 抽出共享的 `IExcelColumnSpecProvider`，避免复制粘贴 |

---

## 6. M6 租户上下文与附件租户隔离

| 项 | 内容 |
| --- | --- |
| **对应缺口** | G-13（P1）+ G-08（P1） |
| **实施顺序** | 与 M1 并行（无依赖），**建议紧随 M1**；是 M2 按租户覆盖、M4 审计按租户查询的前置 |
| **依赖** | 无（与 M1–M5 均不冲突） |
| **目标** | 租户成为一等上下文；缓存/文件/后台任务有租户命名空间；附件按租户隔离且存量可访问 |
| **涉及文件/模块** | 新增 `src/api/FastFrame.Infrastructure/Identity/ITenantContext.cs` + `TenantContext.cs`（AsyncLocal）<br>改造 `src/api/FastFrame.WebHost/Privder/AppSessionProvider.cs`（`:24` `Tenant_Id` 改为从上下文取）<br>改造 `src/api/FastFrame.Infrastructure/Cache/CacheProvider.cs`（`ConvertKey :33-44` 加租户段）<br>改造 `src/api/FastFrame.WebHost/Privder/LocalResourceProvider.cs`（`:43-52` 目录加租户段 + 读取双探）<br>改造实体 `src/api/FastFrame.Entity/Basis/Resource.cs:10`（实现 `IHasTenant`）<br>改造映射 `src/api/FastFrame.Database/Mapping/Basis/Resource/ResourceMapping.cs`（租户列 + 索引）<br>改造 `src/api/FastFrame.Application/Basis/Resource/ResourceService.cs`（MD5 去重加租户条件）<br>改造 `src/api/FastFrame.WebHost/Program.cs`（注册） |
| **改动要点** | ① `ITenantContext`：`TenantId` 可读、`Push/Pop` 供非 HTTP 场景使用；`TenantContextMiddleware` 在 `AppSessionInitMiddleware` 之后填充<br>② `CacheProvider.ConvertKey` 统一加 `{tenantId}:` 前缀（空租户走 `global:`）<br>③ 文件目录：`{tenantId}/{yyyy}/{MM}/{dd}/{longId}`；**读取时先新路径、失败回退旧路径**（保证存量文件不 404）<br>④ `Resource.Tenant_Id` 回填与查询过滤<br>⑤ MD5 去重查询限定同租户 |
| **验证方式** | ① 单租户场景：上传/下载/缩略图/分片上传全部正常（含存量老文件）<br>② 造两个租户（不同 Host 或 `UrlMark`）：租户 A 上传的文件，租户 B 通过 `resource_id` 直接访问 → 404<br>③ 缓存 key 含租户段（`redis-cli KEYS` 验证，勿在生产执行）<br>④ 后台任务（`ApiRequestLogService.BackgroundInsert`）仍能正常写入<br>⑤ 回归：所有涉及附件的页面（`Meidia`、`Notify` 附件、`OaLeave` 无附件但需回归） |
| **明确不做** | 不做存量文件物理迁移（只做双探兼容）；不做「跨租户共享文件」白名单；不做 OSS 适配；不改 `Tenant`/`TenantHost` 解析逻辑（评审 P0-03 的修复不在本项范围） |
| **风险与对策** | ① 存量附件 404 → 双探回退 + 灰度一个租户<br>② 缓存全冷 → 可接受，提前告知<br>③ 后台任务无租户上下文 → 明确「空租户 = global 命名空间」，任务写全局缓存时行为与当前一致 |

---

## 7. 依赖顺序、交付与迁移命令

### 7.1 建议实施顺序

```
并行起跑：M1（契约）  ||  M6（租户上下文/附件）
                │
                ▼
            M2（元数据覆盖层）
                │
                ├──► M3（服务端校验）
                │         │
                │         ▼
                │     M5（Excel 导入）
                └──► M4（变更审计）
```

关键路径：M1 → M2 → M3 → M5。M4 与 M6 可并行插入。

### 7.2 需新增表/字段汇总（只列实体与映射改动点）

| 项 | 实体 | 映射 |
| --- | --- | --- |
| M2 | `Entity/Metadata/ModuleMeta.cs`、`FieldMeta.cs`、`FieldRuleMeta.cs` | `Database/Mapping/Metadata/{Module,Field,FieldRule}MetaMapping.cs`（手写、非 `.template.cs`）→ 派生 `BaseEntityMapping<T>` |
| M4 | `Entity/Basis/AuditLog.cs`（`INotGenerateKey`） | `Database/Mapping/Basis/AuditLog/AuditLogMapping.cs`（**手写、非 `.template.cs`**，避免被代码生成器覆盖） |
| M6 | `Entity/Basis/Resource.cs` 增 `Tenant_Id`（实现 `IHasTenant`） | `Mapping/Basis/Resource/ResourceMapping.template.cs` 增租户列 + 索引 |

### 7.3 迁移命令（交用户执行，实施方不执行）

```bash
# 安装/更新 EF 工具（若环境已有可跳过）
dotnet tool update --global dotnet-ef

# 生成本版本迁移（一个迁移覆盖 M2/M4/M6 的表与列，避免多次基线漂移）
dotnet ef migrations add Phase2_Metadata_Audit_TenantResource \
  --project src/api/FastFrame.Database \
  --startup-project src/api/FastFrame.WebHost \
  --context DataBase

# 审核迁移内容（重点核对：新表、Resource.Tenant_Id、索引）
# 生成幂等脚本（交由 DBA/发布流程执行）
dotnet ef migrations script --idempotent \
  --project src/api/FastFrame.Database \
  --startup-project src/api/FastFrame.WebHost \
  --context DataBase \
  --output ./phase2.sql
```

> 注意：`DataBase` 使用反射注册全部 `IEntityMapping`（`src/api/FastFrame.Database/DataBase.cs:26-35`），新增映射无需改 `DbContext`，但**必须保证映射类能被扫描到**（同程序集、非抽象、有无参构造）。
> 迁移基线风险：当前只有 2023 初始迁移（`Migrations/20231129162205_db_init_231130.cs`），模型已明显演进。**上线前必须先在副本库验证 `migrations script` 的产物能正确对齐现有库**，否则会出现「迁移要重建整库」的情况。

### 7.4 每项的补丁边界（便于独立回退）

| 项 | 补丁涉及项目 | 回退动作 |
| --- | --- | --- |
| M1 | Entity? 无 · Infrastructure · WebHost · 前端 `generate.js` | 关 `Feature:MetaVersioning`；回滚前端文件 |
| M2 | 新增 `FastFrame.Metadata` · Entity · Database · WebHost · sln | 关 `Feature:MetaOverlay`；移除项目引用；表保留不删 |
| M3 | Application · WebHost · （前端不改） | 关 `Feature:ServerValidation:Modules`（置空） |
| M4 | Entity · Database · Repository · Application · WebHost | 关 `Feature:Audit:Modules`；表保留 |
| M5 | Application · WebHost · 前端 `ListPageCore` + Dialog | 移除工具条按钮 + 不注册控制器 |
| M6 | Infrastructure · Entity · Database · Application · WebHost | 关 `Feature:TenantNamespace`；文件双探保留（不影响旧路径） |

---

## 8. 本版本验收门禁（全部通过才算完成）

1. **零 API 破坏**：用改动前的接口清单（Swagger 导出或路由表）与改动后逐条比对，路径/动词/参数无删除、无类型变更。
2. **页面回归**：`User`、`Role`、`Dept`、`EnumItem`、`Notify`、`OaLeave`、`WorkFlow` 七个页面「增删改查导出」全通过（手工 + 截图）。
3. **开关验证**：每个 M 项的开关关闭后，行为与改动前一致（抽样对比 JSON/截图）。
4. **迁移安全**：`phase2.sql` 在副本库执行成功，且 `migrations script` 未包含「删除/重建现有表」。
5. **审计与隔离**：M4 能定位到字段前后值；M6 跨租户访问附件返回 404。
6. **构建与启动**：`dotnet build` 零错误（警告数不高于基线），应用可启动，启动日志无新增 Error。

---

## 9. 本版本明确不做（防止范围蔓延）

| 不做项 | 原因 | 排期建议 |
| --- | --- | --- |
| 可视化表单设计器 / 列表设计器 | 依赖 M1/M2 落地后的稳定契约，且前端改动面大 | 下一版本（见 `designs/`） |
| 流程设计器重构 / 并行网关 | 运行时改动风险最高，需版本绑定与事务保障 | 下一版本 |
| 插件市场 / 模块包 | 需要 Kernel 项目与装配契约先行 | 再下一版本 |
| 多语言 / 主题 | 影响面横跨全部页面，收益低于本版本目标 | 后续 |
| 菜单/列配置元数据化（G-12） | 与 M2 有耦合，且需要前端路由改造 | 下一版本 |
| API 对外开放（G-14） | **安全前置未完成**（评审 P0-01/P0-05） | 安全修复完成后 |
| 数据权限（G-05） | 数据可见性变更风险最高，需单独设计与灰度 | 下一版本（单独补丁） |
| 通知统一契约 / 任务运维 | 本版本已满负荷 | 下一版本 |
