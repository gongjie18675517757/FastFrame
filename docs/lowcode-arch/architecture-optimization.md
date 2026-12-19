# FastFrame 架构差距分析与目标架构（低代码后台管理平台视角）

> 阶段一交付物。只做分析与设计，不修改业务源码、不产生迁移文件、不执行业务代码生成。
> 所有结论标注「事实」（可由代码直接验证）或「推断」（基于结构推断，需实施前验证）。
> 路径均相对仓库根；行号基于下文「基线」一节所述代码状态。

---

## 0. 结论摘要

### 0.1 基线（事实）

| 项 | 内容 |
| --- | --- |
| 仓库 | `FastFrame`（GitHub `gongjie18675517757/FastFrame`），默认分支 `master` |
| 起点提交 | `acb2db2c`（提交说明「优化」） |
| 补丁 1 | `fastframe-upgrade/final-upgrade.patch`，`git apply --check` 通过，`git apply` 成功（122 个文件变更；仅空白警告，无冲突、无 fuzz） |
| 补丁 2 | `delivery/optimizations.patch`，`git apply --check` 通过，`git apply` 成功（累计 145 个文件变更；无冲突） |
| 补丁后目标框架 | `net11.0` + EF Core `10.0.12`（`src/api/*/*.csproj`），前端 Vue `3.5.47` / Vuetify `4.4.1` / Vite `8.4.4`（`src/admin/vue-admin/package.json`） |
| 本地分支 | `arch-baseline`（基于 `acb2db2`，补丁以本地提交固化，未推远端、未建 PR） |
| 迁移历史 | 仅 `src/api/FastFrame.Database/Migrations/20231129162205_db_init_231130.cs` 一个初始迁移 + 快照（7,530 行），此后实体已明显演进 |

代码规模（事实，`find`/`cat` 统计，排除 `obj`/`bin`）：

| 范围 | 文件 | 行数 |
| --- | --- | --- |
| 后端 C#（含 Migrations 7,530 行） | 402 | ≈31,400 |
| 后端 C#（不含 Migrations） | 356 | ≈23,900 |
| 其中 `*.template.cs`（生成物） | 68 | 2,594 |
| 其中手写 partial（非 template） | 288 | ≈21,300 |
| 前端 `.vue` | 90 | 10,804 |
| 前端 `.js` | 52 | 15,050 |

### 0.2 一句话判断

FastFrame 已经不是「零元数据」的传统三层脚手架，而是一个**以反射为唯一元数据来源、以泛型 CRUD 为运行时内核、以代码生成为落地手段**的「半低代码」框架：**运行时解释能力（列表/表单/查询/导出）已经具备，但元数据不可编辑、不可持久化、不可版本化，因此「设计器」这一层无从承载**。所以本阶段的核心差距不是「再多几个功能」，而是**元数据从「编译期反射」升级为「可持久化的双源元数据」**。

### 0.3 目标架构一句话

以 **「元数据内核（Kernel）+ 覆盖式元数据中心（Metadata Store）+ 双源合并的运行时解释器（Runtime）+ 独立设计器/Studio + 模块包（Module Package）」** 五段式替换当前的「反射直读 + 代码生成」两段式，保持现有 `/api/{controller}/{action}` 契约与 `BaseService`/`BaseCURDController` 不动，用「可回退的覆盖层 + 新增独立端点」承接演进。

### 0.4 分级统计（详见 `gap-list.md`）

| 级别 | 数量 | 含义 |
| --- | --- | --- |
| P0 | 6 | 低代码定位不成立或阻塞后续全部能力（元数据持久化、Schema 契约、控件注册表、服务端规则、数据权限、实体审计） |
| P1 | 9 | 可在不改内核的前提下补齐（导入、附件租户化、字典、通知、生成器、菜单/按钮元数据、缓存任务文件隔离、API 开放、任务运维） |
| P2 | 8 | 增强型（多语言、主题、插件化、表单设计器、列表设计器、流程设计器重构、可观测性、部署形态） |

---

## 1. 现状逐项评估（18 项）

判定口径：
- **有**：能力完整且可在生产直接使用；
- **部分**：机制存在但缺关键环节（不可配置 / 不完整 / 只覆盖一种路径）；
- **无**：代码中不存在对应实现（已用 grep 验证，不臆造）。

### 1.1 元数据 / 模型驱动内核 —— 部分

**事实**
- 元数据契约已存在但极薄：`ModuleStruct`（`src/api/FastFrame.Infrastructure/Module/ModuleStruct.cs:11-53`）只有 Name/Description/FieldInfoStruts/IsTree/HasManage/Form/HasFiles/HaveCheck/HaveNumber 九个字段；`ModuleFieldStrut`（同目录 `ModuleFieldStrut.cs:8-84`）描述字段名、类型名、隐藏/只读标记、校验规则、关联模块、枚举项、长度、表单分组、字典引用。
- 契约的「来源」只有反射：`ModuleExportProvider.GetModuleStruts`（`src/api/FastFrame.WebHost/Privder/ModuleExportProvider.cs:31-196`）遍历 `Type.GetProperties()`，读取 `ExcludeAttribute`/`HideAttribute`/`ReadOnlyAttribute`/`RelatedToAttribute`/`RequiredAttribute`/`StringLengthAttribute`/`FormGroupAttribute`/`EnumItemAttribute`/`IsPrimaryFieldAttribute`，并 `Activator.CreateInstance(type)` 生成默认表单值（`:165-192`）。
- 结果缓存在**进程内静态字典**：`private static readonly Dictionary<string, ModuleStruct> cacheModuleKvs = new();`（`:18`），无失效入口（`RegisterModule` 只增不改，`:242-248`）。
- 类型注册表：`TypeManger`（`src/api/FastFrame.Infrastructure/Module/TypeManger.cs:10-96`），在启动时由 `ApplicationInitialProvider.InitialAsync` 扫描 `IEntity`/`IDto` 注册（`src/api/FastFrame.WebHost/Privder/ApplicationInitialProvider.cs:37-45`）。
- **没有任何「模块/字段」元数据实体**：`FastFrame.Entity/Basis` 下 20 个实体中无 Module/Field/View/Form 定义表；`TableMap`（`Basis/TableMap.cs:6-24`）只是 `FKey_Id/KeyName/Value_Id` 的关联基类，被 `RoleMember`、`ResourceMap` 复用，不是元数据表。
- 字段的「业务语义」全靠特性表达，「展示语义」不存在（列宽、列顺序、控件、栅格、分组排序、按钮位置均无元数据）。

**判定**：反射即元数据 = 元数据**不可编辑、不可版本化、不可按租户差异化、不可热更新**。这是当前与「低代码平台」最本质的差距。

### 1.2 数据模型设计 —— 部分

**事实**
- 建模方式是「写实体类 + 约定映射」，无建模器、无动态实体、无运行期建表：
  - 实体零 EF 依赖：`FastFrame.Entity.csproj` 无任何 `PackageReference`；实体只实现 `IEntity`/`IQuery` 等接口。
  - 映射由约定集中生成：`BaseEntityMapping<T>.ModelEntityCreating`（`src/api/FastFrame.Database/BaseEntityMapping.cs:21-164`）自动建主键（`:41`）、按 `命名空间去前两段_类名` 命名表（`:45`）、软删除全局过滤器（`:60-65`）、字符串默认长度 200（`:128-133`）、`>=4000` 改 `longtext`（`:136-139`）、`*Id` 列统一 25（`:123-126`）、`decimal(10,2)`（`:144-146`）、枚举转 string(50)（`:149-152`）。
  - 映射注册靠反射扫描：`DataBase.OnModelCreating` 扫描 `IEntityMapping` 实现（`src/api/FastFrame.Database/DataBase.cs:26-35`）。
- 优点（应当保留）：实体纯净、映射集中、`Id` 用 Base36 时间戳（`Infrastructure/IdGenerate.cs`），天然避遍历。
- 缺口：`BaseEntityMapping.cs:67-72` 的租户列映射与索引**整段被注释**，租户列无长度约束、无索引；无 `rowversion`/并发令牌；无「字段级元数据表」。

### 1.3 表单设计器 —— 无

**事实**
- 前端没有表单设计器：`src/admin/vue-admin/src/views` 下只有流程设计器目录 `Flow/Design`，无 Form/Page Designer（`grep -rln "设计器|Designer" views` 仅命中 `Flow/Design/FlowDesign.vue` 与图标页）。
- 表单是「元数据驱动的通用渲染器 + 每页一个薄壳」：
  - 渲染引擎 `FormPageCore.js`（`src/admin/vue-admin/src/components/Page/FormPageCore.js`）：`init()`（`:383-418`）依次取模块结构、规则、默认模型、表单条目，`formGroups` 计算属性（`:773-809`）按 `GroupNames` 分组、按 `pageFormCols` 算栅格。
  - 每页薄壳：`src/admin/vue-admin/src/views/OA/OaLeave/Add.vue` 之类仅声明 `{area,name,direction}`，通过 `makeFormPageInheritedFromBaseFormPage` 混入（`components/Page/index.js:169-171`）。
  - 扩展方式为「重写方法」，通过 `mergeMethods` 把父方法作为第一个参数注入（`components/Page/index.js:14-73`）。
- 表单布局是**固定算法**，不是可配置结构：字段顺序 = 反射属性顺序，分组 = `FormGroupAttribute`，列数 = `pageFormCols`（默认 2，`FormPageCore.js:228`）。

**判定**：具备「元数据自动生成表单」的基本盘，但**布局/控件/联动不可由业务人员配置**，因此不是低代码表单设计器。

### 1.4 列表 / 页面设计器 —— 无

**事实**
- 列表同样有通用引擎 `ListPageCore.js`：`init()`（`components/Page/ListPageCore.js:488-535`）加载模块结构、列、查询项；`getColumns` 在 `generate.js:105-123` 用 `FieldInfoStruts` 过滤 `Hide != 'List'` 生成列；`getQueryOptions`（`generate.js:201-278`）按类型推导查询方式（枚举→`in`、数值/日期→`>=`/`<=`、字符串→`$` 模糊）。
- 列配置**不可持久化**：无「用户列设置」表，仅 `showMamageField` 本地开关（`ListPageCore.js:296-319`）；`localStorage` 仅保存主题/单页模式/地图模式（`src/store/index.js:64-74`）。
- 页面结构固定为「查询条 + 工具条 + 表格 + 分页」四段（`components/Page/ListPage.vue`，262 行），无「自由布局页面」概念，无门户/仪表盘编排（`views/Index/*` 为硬编码统计卡）。

### 1.5 流程引擎与审批 —— 部分（运行时较完整，设计器弱）

**事实**
- 数据模型覆盖较完整：`WorkFlow`（版本 `Version`、适用模块 `BeModule`、启用状态，`Entity/Flow/WorkFlow.cs:11-46`）、`FlowNode`（顺序 `OrderVal`、上级 `Super_Id`、分支权重 `Weight`、默认分支 `IsDefault`、多人审批方式 `CheckEnum`、投票比例 `VoteScale`，`Entity/Flow/FlowNode.cs:9-60`）、`FlowNodeCond`（条件组 `GroupIndex`、比较符、值类型、值，`Entity/Flow/FlowNodeCond.cs:8-53`）、`FlowNodeChecker`、`FlowStep`、`FlowStepChecker`、`FlowNextChecker`、`FlowInstance`、`FlowNodeEvent`（触发时机/通知方式/通知目标，`Entity/Flow/FlowNodeEvent.cs:8-39`）。
- 运行时：`WorkFlowCenterService`（1,132 行，`src/api/FastFrame.Application/Flow/WorkFlow/WorkFlowCenterService.cs`）：按 `bill_id` 加分布式锁（`:132-133`），每次流转**重算未完成步骤**（`:154-161`），支持批量（`:72-107`），通过 `IEventBus` 暴露「取审批人/取步骤」请求（`:20-25` 接口声明）。
- 设计器是**树形/纵向节点列表**，不是画布：`views/Flow/Design/FlowDesign.vue`（635 行）用 `v-for node in nodes` + 缩放/上移下移（`:48-80`），配套 `FlowNodeAttrs/FlowNodeChecker/FlowNodeCond/FlowNodeEvent` 四个属性面板；`@logicflow/core` 仅在演示页 `views/About.vue:31-43` 引用，**不是流程设计器实现**（事实，纠正常见误解）。

**判定**：串行/分支审批、多人会签、条件、事件通知都有；缺并行网关、加签/转办/委托、驳回至指定节点、版本切换时的实例迁移、流程模板市场。

### 1.6 权限与多租户 —— 部分

**事实（权限）**
- 声明式鉴权：`[Permission("List","列表")]` 标在 `BaseController`/`BaseCURDController` 的每个动作上（`WebHost/Controllers/BaseController.cs:32-66`、`BaseCURDController.cs:17-61`）。
- 权限定义在启动时从控制器反射注册：`ApplicationInitialProvider.cs:72-121`（组名取 `PermissionGroupAttribute` 或控制器名去 `Controller`）。
- 校验在中间件：`PermissionMiddleware.cs:19-68`，组合 `组名.动作` 后调用 `IPermissionChecker.CheckIsGrantedAsync`。
- 判定实现：`PermissionService.CheckIsGrantedAsync`（`Application/Basis/Permission/PermissionService.cs:35-56`）—— 先要求「权限已被定义」，管理员直通，再查 `RoleMember ⋈ RolePermission ⋈ Role`（`IsDefault` 角色对所有人生效）。
- 权限定义存放于**进程内静态字典**：`PermissionDefinitionContext`（`Infrastructure/Permission/PermissionDefinitionContext.cs:11`）。

**事实（多租户）**
- 租户解析：按请求 Host（`X-ORIGINAL-HOST`/`Origin`/`Referer`/`Request.Host`）匹配 `TenantHost`，回退 `Host == "*"`，再回退 `UrlMark == "*"`；启动时把 `Tenant`/`TenantHost` 全量读进 `IMemoryCache`（`WebHost/Privder/AppSessionProvider.cs:143-156`、`ApplicationInitialProvider.cs:61-70`）。
- 数据隔离：仅两处 —— 查询在 `BaseQueryable.Queryable` 拼 `Where(tenant_id == AppSession.Tenant_Id)`（`Repository/BaseQueryable.cs:35-38`），写入在 `BaseRepository.AddAsync` 回填 `Tenant_Id`（`Repository/BaseRepository.cs:42-45`）。
- **隔离覆盖矩阵（事实）**：

| 资源 | 是否按租户隔离 | 证据 |
| --- | --- | --- |
| 业务数据（`IHasTenant` 实体） | 部分（仅 `Queryable` 入口，`FindAsync` 绕过） | `BaseQueryable.cs:35-38`；`BaseRepository.GetAsync` 用 `FindAsync`（`BaseRepository.cs:118-122`） |
| 缓存 | 否（仅全局 `channelPrefix`） | `Infrastructure/Cache/CacheProvider.cs:41-51` |
| 后台任务 | 否（Redis 存储共用前缀） | `WebHost/Program.cs:102-114` |
| 文件 | 否（路径 = 年/月/日/随机ID） | `WebHost/Privder/LocalResourceProvider.cs:43-52`；`Entity/Basis/Resource.cs:10` 未实现 `IHasTenant` |
| 元数据 | 不适用（元数据本身是编译期常量） | `ModuleExportProvider.cs:18` |
| 系统配置 | 否（`Setting` 单例行，`SettingService.GetAsync` 取 `FirstOrDefault`） | `Application/Basis/Setting/SettingService.cs:136-145` |

> 安全视角的租户伪造风险已由上一轮评审 `P0-03` 记录，本文不重复，仅从架构侧指出：**隔离点分散在两个类里、且不覆盖 `FindAsync`/缓存/任务/文件，说明缺少「租户上下文 + 全局过滤器 + 资源命名空间」这三件基础设施**。

### 1.7 组织与数据权限 —— 组织 有 / 数据权限 无

**事实**
- 组织：`Dept`（树、编码唯一，`Basis/Dept.cs:8-45`）、`DeptMember`（人-部门多对多）、`User`、`Role`（树、`IsAdmin`/`IsDefault`，`Basis/Role.cs:10-64`）、`RoleMember`；人事/部门视图填充在 `Application/Basis/User/UserService.cs:80-92`、`DeptService.cs:16-25`。
- 数据权限（行级/部门范围）：**不存在**。`IPermissionChecker` 只有 `CheckIsGrantedAsync(string[])`（`Infrastructure/Permission/IPermissionChecker.cs`），无「数据范围」入参；`BaseQueryable` 无任何按人/部门的条件注入。
- `IHaveDept.GetBeDeptIds()`（`Entity/Public/IHaveDept.cs:6-12`）与 `BillBeDept`（`Basis/BillBeDept.cs:6-19`）是「单据归属部门」的遗留设计：`grep` 显示 `BillBeDept` 在 Application 层**无任何引用**，`IHaveDept` 也无实现者使用（事实：死代码）。

### 1.8 字典与选项 —— 部分

**事实**
- 有真正的数据字典：`EnumItem`（树、`KeyEnum` 类别、`IntKey` 数值、`TextValue` 文本、`SortVal`、`IsSystemEnum`，`Basis/EnumItem.cs:11-74`），映射在 `Database/Mapping/Basis/EnumItem/`。
- 字段引用：`EnumItemAttribute`（`Infrastructure/Module/ModuleFieldStrut.cs:78` `EnumItemInfo`）在元数据里带出「字典类别 id」；前端 `Inputs/index.js:52-57` 命中 `EnumItemInfo` 用 `EnumItemInput`；导出时 `ExcelExportProvider.cs:42-51` 按字典翻译。
- 字典取值接口：`IEnumItemProvider.EnumValues(int enum_key)`（`Infrastructure/Module/IEnumItemProvider.cs:6-10`）。
- 缺口：无多语言/多语言文本；字典项无「启用状态过滤缓存」（`Enabled` 字段存在但取值实现需核对）；无「同一字典按租户扩展项」；无字典项级权限。

### 1.9 通用 CRUD —— 有（本项目最强项）

**事实**
- 6 个动作 + 唯一性校验集中在一个抽象控制器：`BaseController<TDto>` 的 `Get/List/ExportList`（`WebHost/Controllers/BaseController.cs:22-77`）、`BaseCURDController<TDto>` 的 `Delete/Post/Put/VerififyUnique`（`BaseCURDController.cs:8-62`）。
- 服务端抽象：`BaseService<TDto>` 提供 `GetAsync/PageListAsync/ViewModelListAsync/TreeListAsync` 与 6 个生命周期钩子（`OnGeting/OnGetListing/OnAdding/OnUpdateing/OnDeleteing/OnAfterUpdateMap`，`Application/Base/BaseService.cs:37-199`、`:219-420`）。
- 查询协议统一为 JSON：`IPagination<T>` + `IQueryFilter<T>` 树，`Pagination<T>.FromJson` 反序列化（`Infrastructure/PageList.cs:124-175`），条件组合/嵌套见 `Infrastructure/IFilter.cs:10-399`；前端用 `queryBuild` 序列化（`ListPageCore.js:839`）并在生产态转十六进制（`:786-788`，规避 URL 特殊字符）。
- 一对多提交有通用服务：`HandleOne2ManyService<TDto,TEntity>`（`Application/Base/HandleOne2ManyService.cs:20-…`），差异计算复用 `ComparisonCollection`（`Infrastructure/ComparisonCollection.cs:18-82`）。
- 唯一性：`VerifyUnique(UniqueInput)` 动态拼条件（`BaseService.cs:425-444`），元数据把 `[Unique]` 翻译成前端规则（`ModuleExportProvider.cs:275-279`）。

**判定**：这是可复用的通用 CRUD 内核，**不需要重写**，目标架构应把它包在「运行时引擎」层并补上「元数据覆盖 + 服务端规则 + 数据权限」。

### 1.10 导入 / 导出 —— 导出 有 / 导入 无

**事实**
- 导出完整：`ExcelExportProvider` 按元数据生成列类型（枚举/字典/数组/日期/布尔/原始），分页拉取流式写盘，`MaxExportRows = 50000` 上限（`Application/ExcelExport/ExcelExportProvider.cs:15`、`:96-145`），控制器入口 `BaseController.ExportList`（`:55-66`），前端 `ListPageCore.exportList`（`:910-931`）。
- **导入不存在**：全仓 `grep "Import"` 在 `FastFrame.WebHost`/`FastFrame.Application` 下**零命中**；无模板下载、无校验报告、无导入事务。

### 1.11 文件附件 —— 部分（上传下载强，模型弱）

**事实**
- 上传：不是 Controller，而是中间件按正则拦截（`WebHost/Middleware/ResourceMiddleware.cs:51-290`），支持普通上传（`:160-185`）与分片上传（`:188-282`，`MaxChunkFiles=10000`、有界重试取锁 `:305-316`）、缩略图（`:130-156`）。
- 存储：`LocalResourceProvider` 按 `年/月/日/长ID` 建目录、文件名随机化、强制路径在 BasePath 内（`Privder/LocalResourceProvider.cs:43-120`，穿越校验 `:104-106`）。
- 元数据：`Resource`（Name/Size/Path/ContentType/MD5/Uploader/UploadTime，`Basis/Resource.cs:10-51`），MD5 去重（`Application/Basis/Resource/ResourceService.cs:66-77`）。
- 业务挂接：`IHaveMultiFile`/`IHaveMultiFileDto` 由事件总线批量回填（`BaseService.cs:37-47`、`:68-80`）。
- 缺口：`Resource` 未实现 `IHasTenant`（文件跨租户共用同一物理目录，且 MD5 去重会跨租户命中同一文件）；无附件分类/版本/水印/秒传治理/OSS 适配（`IResourceProvider` 可替换，但只有本地实现）。

### 1.12 消息通知 —— 部分

**事实**
- 站内通知：`Notify`（标题/类型字典/发布人/附件/内容，`Basis/Notify.cs:10-43`）+ `NotifyController`/`NotifyService`；前端通知中心 `views/Index/NotifyCenter.js`、`Notification.vue`。
- 实时：SignalR `MessageHub`（`WebHost/Program.cs:389` 映射 `/hub/message`），客户端抽象 `IClientManage`/`IClientConnection`（`Infrastructure/Client/*`）。
- 邮件：`Entity/Chat/Email*` 四张表 + `Chat` 应用目录；聊天 `Message/Group/GroupMessage/FriendMessage`。
- 流程通知：`FlowNodeEvent` 配「触发时机/通知方式/通知目标」（`Entity/Flow/FlowNodeEvent.cs:22-39`）。
- 缺口：**没有统一「消息中心」契约**（站内/邮件/IM/WebHook 各自为政，无模板、无重试、无投递状态、无订阅偏好）；`IEventBus` 是纯进程内（`Infrastructure/EventBus/EventBus.cs:8-31`），多实例广播靠 SignalR 无线程安全保障，且无出站队列（`MessageQueue` 是 Redis List 自实现）。

### 1.13 审计日志 —— 部分（有访问日志，无实体审计）

**事实**
- 请求级：`InvodeTimeMiddleware` 把每次请求写入 Redis List（`WebHost/Middleware/InvodeTimeMiddleware.cs`），`ApiRequestLogService.BackgroundInsert` 定时落库（`Application/Basis/ApiRequestLog/ApiRequestLogService.cs:37-56`），实体 `ApiRequestLog`（IP/用户/路径/耗时/状态码/请求大小，`Basis/ApiRequestLog.cs:9-57`）。
- 登录级：`LoginLog` + `LoginLogController`。
- **业务数据审计（谁把哪个字段从 A 改成 B）：不存在**。`grep "Audit|ChangeLog|操作日志"` 仅命中 `BaseService.cs` 的注释「写审计字段」；无 `AuditLog` 实体、无 EF `SaveChanges` 拦截器对比变更。
- 需要澄清（与评审衔接）：上一轮评审的 P1-11「启动自动迁移」已在补丁中改为只读检查（`ApplicationInitialProvider.cs:47-59`），本报告不再作为缺口。

### 1.14 定时任务 —— 部分

**事实**
- 调度底座是 Hangfire + Redis（`WebHost/Program.cs:102-114`），Dashboard 挂 `/hangfire`（`:391-394`，已加授权过滤器）。
- 任务声明用特性 + 启动反射注册：`IntervalWorkAttribute(jobId, cron)`（`Infrastructure/IntervalWork/IntervalWorkAttribute.cs:11-28`），`IntervalWorkServiceInit` 启动时 `SetIntervalByMethod` 注册（`IntervalWork/IntervalWorkServiceInit.cs:16-34`）。
- 实例：`ApiRequestLogService.BackgroundInsert`（`"0 * * * * ?"`，`ApiRequestLogService.cs:37`）。
- 缺口：任务**只能在代码里加**（无任务定义表、无参数、无启停、无手动执行、无执行历史查询、无失败告警）；cron 与 jobId 硬编码在特性里，改周期要发版。

### 1.15 API 开放与集成 —— 无（仅内部 API）

**事实**
- OpenAPI 仅在 `#if DEBUG` 编译（`WebHost/Program.cs:217-278`），Release 不产出 `/swagger`；无 API Key / OAuth2 / Scope；无版本化路由（所有控制器 `[Route("api/[controller]/[action]")]`，`BaseController.cs:16`）；无出站 WebHook；无「集成流」。
- 唯一「对外」能力是 RSA 公钥接口 `CommonController.GetPublicKey`（`:65-70`）与令牌机制。

### 1.16 代码生成与扩展点 —— 部分（生成器是脚手架，不是元数据管线）

**事实**
- 生成器形态：控制台程序，扫描 `IEntity` 实现，交互式选择类型后按 `IBaseCodeBuilder` 全量产出（`src/api/FastFrame.CodeGenerate/Program.cs:12-81`）。
- 覆盖策略：**目标文件已存在则跳过**（`Program.cs:88-91` `if (!target.Forcibly) if (File.Exists(target.TargetPath)) continue;`），因此 `*.template.cs` 一旦生成就不再更新，定制写进同名非 template partial。
- 模板/partial 边界（事实，且是本项目的重要资产）：
  - `OaLeaveController.template.cs:10-21` 只放「基类继承 + 树查询」，`OaLeaveController.cs:13-25` 放自定义的 `UserList/DeptList`；
  - `OaLeaveService.template.cs:16-66` 放 `DefaultQueryable` 的 join 投影，`OaLeaveService.cs:5-11` 放 `AddAsync` 覆写；
  - 生成物被运行时消费的方式 = **编译**，没有运行期读取（推断：`BuildTarget`/`TargetInfo` 只在生成器内使用，`FastFrame.CodeGenerate.csproj` 仅引用 Entity/Infrastructure，未被 WebHost 引用）。
- 扩展点现状：
  - 后端：`IService` 反射注册（`Application/ServiceCollectionExtensions.cs:11-28`）、`IModuleDefinitionProvider`（`Infrastructure/Module/IModuleDefinitionProvider.cs:8-15`）、`IApplicationInitialLifetime`、`IEventHandle<T>`（事件订阅）、`IRequestHandle<TResult,TRequest>`、`IPermissionDefinitionProvider`、`IResourceProvider`/`IResourceStoreProvider`、`IBackgroundJob`、`IExcelExportProvider`、`IModuleDesProvider`。**这些是真实可用的扩展点，应作为目标架构的地基。**
  - 前端：`makeListPageInheritedFromBaseListPage` / `makeFormPageInheritedFromBaseFormPage`（`components/Page/index.js:160-171`）+ `mergeMethods` 注入父方法（`:29-52`）。
- 缺的关键扩展点：**字段类型→控件映射是 if/else 硬编码**（`components/Inputs/index.js:32-122`），无注册表，第三方控件只能改源码；`ModuleStruct` 无扩展位（无 `Widget`/`Props`/`Layout` 字段），无法承载设计器产物。

### 1.17 插件化与模块化 —— 无

**事实**
- 单一可执行宿主，单解决方案、5 个程序集，编译期全量引用（`FastFrame.WebHost.csproj` 引用其余 5 个项目）。
- 无插件基础设施：`grep "Plugin|AddApplicationPart|AssemblyLoadContext|EnableDynamicLoading"` **零命中**。
- 模块化只到「命名空间/目录约定 + 命名空间去前两段做表前缀」（`Database/BaseEntityMapping.cs:32,45`）+ 前端 `router/areas/*.js` 的静态区域清单（`router/areas/index.js:5-12`）。
- `FastFrame.SourceGenerator` 是**死项目**：`Class2.cs:15-29` 生成的 `HelloGenerator11` 只有 `Console.WriteLine`，且无任何项目引用它（`grep ProjectReference` 无引用）。

### 1.18 多语言 / 主题 / 部署运维

**多语言 —— 无（事实）**
- 前端仅设置 Vuetify 内置中文包（`plugins/vuetify.js:4,12-13`），无 `vue-i18n`，业务文案全是硬编码中文（如 `FormPageCore.js:30-62`、`ListPageCore.js:20-82` 的按钮标题）。
- 后端描述文案来自 XML 注释（`XmlModuleDesProvider`，`Infrastructure/Module/XmlModuleDesProvider.cs`），单一语言，无资源键。

**主题 —— 部分（事实）**
- 仅 `themeColor` 存 localStorage 并切 Vuetify 主色（`src/store/index.js:74,192`）、`dialogMode`/`singlePageMode` 两个交互开关（`:64-74`）；无布局主题、无 Logo/品牌元数据、无暗色模式治理。

**部署运维 —— 部分（事实）**
- 手工发布：`publish.ps1`（PowerShell，`dotnet publish -c release`）+ IIS `web.config` + nginx 反代模板 `src/fast.conf`。
- 无容器化、无 CI/CD 配置（`find -iname Dockerfile -o -iname *.yml` 零命中）、无健康检查（`grep HealthCheck` 零命中）、无指标/追踪、无备份/回滚脚本。
- 配置只有 `appsettings.json`/`appsettings.Development.json` 两份，连接串名硬编码 `Local_Mysql`（`Program.cs:71`）。

---

## 2. 分层与模块边界评估

### 2.1 实际依赖方向（事实）

```
FastFrame.Entity            (零第三方依赖)
      ▲
FastFrame.Infrastructure ───┘
      ▲
FastFrame.Database ─────────┘
      ▲
FastFrame.Repository ───────┘
      ▲
FastFrame.Application ──────┘
      ▲
FastFrame.WebHost  (引用以上全部)

FastFrame.CodeGenerate → Entity + Infrastructure（独立控制台，不被宿主引用）
FastFrame.SourceGenerator → netstandard2.0，无引用、无被引用（死项目）
```

- **无项目级循环依赖**（`grep ProjectReference` 全量核对）。这一点比多数同规模框架好，应保留。
- 但存在「语义循环」：`Infrastructure/Module/IModuleExportProvider.cs` 定义元数据契约，**实现却放在 `WebHost/Privder/ModuleExportProvider.cs`**（因为需要 `IApplicationSession` 取当前用户来生成默认表单值，`ModuleExportProvider.cs:165-192`）。后果：任何非 HTTP 场景（定时任务、控制台、测试）都拿不到元数据；`FastFrame.Test` 无法复用。
- 另一处倒置：`Application/Flow/WorkFlowCenterService.cs:48` 用 `Infrastructure.Module.TypeManger` 反查 `Type` 再从 `loader.GetService<IRepository<>>` 取仓储 —— 应用层通过服务定位器拼装领域逻辑，静态可分析性差。

### 2.2 分层职责偏差（按影响排序）

| 位置 | 偏差 | 架构后果 |
| --- | --- | --- |
| `WebHost/Privder/ModuleExportProvider.cs:31-196` | 元数据核心实现在宿主层，依赖 HTTP 会话 | 元数据无法被非 HTTP 宿主使用，无法做设计器预览/离线校验 |
| `WebHost/Middleware/ResourceMiddleware.cs:160-282` | 文件上传/分片合并在中间件里直接处理，绕过 MVC 管线 | 权限/审计/异常包装对上传无效；无法复用为 API |
| `Application/Base/BaseService.cs:26-32` | 服务基类用 `IServiceProvider` 服务定位器 | 依赖不可见；`OnAdding` 里 `GetService<IAutoNumberService>()` 等均为运行时解析 |
| `Application/Basis/Permission/PermissionService.cs:48-55` | 权限判定直接写三表 join | 权限与数据模型强耦合，无法缓存/插件化，无法加数据范围 |
| `Repository/BaseRepository.cs:118-122` | `GetAsync` 用 `FindAsync`，绕过 `Queryable` 的租户过滤 | 单条读取无租户校验（与评审 P1-15 一致，此处给架构归因） |
| `Database/BaseEntityMapping.cs:67-72` | 租户列映射被注释 | 租户列无索引/无长度约束，隔离在数据库层无保障 |
| `WebHost/Controllers/BaseController.cs:44-47` | 列表条件以 `?qs={JSON}` 走 Query | 契约无 schema、无校验、易超长；是「动态 schema」缺失的表征 |

### 2.3 扩展性评估

**可用（应保留为地基）**
1. `IModuleDefinitionProvider` —— 已允许「非反射来源」的模块定义注入（`ApplicationInitialProvider.cs:127-140` 已实现调用链），这是元数据双源化的现成插座。
2. `IEventHandle<T>` / `IRequestHandle<TResult,TRequest>` —— 横切逻辑（编号、附件、流程）全靠它解耦，`BaseService` 只发事件不关心实现（`BaseService.cs:237-253`）。
3. `IPermissionDefinitionProvider` / `IPermissionChecker` —— 权限来源与判定可替换。
4. `IResourceProvider` / `IResourceStoreProvider` —— 存储可换（本地→OSS）。
5. 前端 `make*InheritedFromBase*` + `mergeMethods` —— 页面级覆写成本极低（一个 `.vue` 就 11 行）。
6. `IService` 反射注册 —— 新增服务零注册代码。

**缺失（阻塞低代码）**
1. 元数据「写」通路：没有任何接口能「注册/覆盖某模块某字段的展示属性」。`RegisterModule` 只能整体覆盖模块（`:242-248`），且 `Add` 语义（重复键会抛异常）。
2. 字段类型 → 控件的注册表（前端硬编码 `calcInputComponent`）。
3. 服务端校验规则执行器（规则只下发到前端，`ModuleExportProvider.cs:265-280`）。
4. 数据范围（行级权限）注入点。
5. 审计写入点。
6. 插件清单/装配点。

### 2.4 代码生成器与运行时的关系（事实 + 推断）

```
实体类(手写) ──反射──► CodeGenerate(控制台) ──生成──► *.template.cs(68个/2594行)
                                                        │
                                              (编译期合并 partial)
                                                        ▼
                                              DTO/Service/Controller/Mapping
                                                        │
运行时元数据(反射) ─────────────────────────────────────► 前端通用渲染器
```

- **生成物只被编译器消费，不被运行时读取**（事实：无运行时读取 template 的代码）。
- **生成器是「一次性脚手架」而非「模型驱动管线」**：目标存在即跳过（`Program.cs:88-91`），没有 `--force` 之外的策略，没有生成物版本/哈希/差异检测。
- **重大结构限制**：`DefaultQueryable` 把「实体 → DTO」的投影写死成 join 代码（`OaLeaveService.template.cs:23-64`）。这意味着**新增一个关联字段，必须重新生成或手写 join**，无法由元数据推导。这是「动态模型」能力的硬约束。
- **推断**：若要做「运行期动态实体」，现有 `IRepository<T>`/`BaseService<TEntity,TDto>` 的泛型闭包是障碍（`T` 必须在编译期确定）。目标架构需引入「非泛型运行时实体通道」（见 §3.3）。

### 2.5 前后端契约评估

**现有契约（事实）**

| 维度 | 现状 | 位置 |
| --- | --- | --- |
| 风格 | REST-ish，`api/{controller}/{action}` + 动词混用（`Get/List` GET，`Post` POST，`Put` PUT，`Delete` DELETE） | `BaseController.cs:16`、`BaseCURDController.cs:17-61` |
| 元数据 | `GET /api/common/moduleStruts/{typeName}` 返回 `ModuleStruct` 裸对象，无版本、无 ETag、无租户差异 | `CommonController.cs:39-43`；`generate.js:65-77` 前端仅按 name 做内存缓存 |
| 列表查询 | `?qs={Pagination JSON}`，生产态十六进制编码 | `BaseController.cs:44-47`；`ListPageCore.js:781-791` |
| 分页返回 | `{Total, Data[]}` 裸对象 | `Infrastructure/PageList.cs:30-35` |
| 错误 | `{Message, Code, log_id}`（ExceptionMiddleware）；模型校验走 `ProblemDetails`（不一致，见评审 P2-21） | — |
| 类型信息 | 字段类型以 .NET 类型名（`"String"/"Int32"/"DateTime"/"Array"/"File"`）直接传给前端，前端再 `if` 判断 | `ModuleExportProvider.cs:88,127`；`Inputs/index.js:102-116` |
| 权限元数据 | **不下发**。前端路由里硬写 `permission: "${key}.${page.permission}"`，按钮权限靠 `name` 拼 `${permissionName}.${name}` | `router/index.js:52`；`ListPageCore.js:632-647` |

**契约层的四个结构性问题（推断 + 事实）**
1. **元数据无版本**：`moduleStruts` 只有 name 键（`generate.js:8,69`），后端改了特性，前端缓存不会失效，只能刷新页面。多实例部署时各实例缓存独立（`ModuleExportProvider.cs:18` 静态字典），**集群下元数据可能不一致**（如不同实例启动时间不同、反射顺序不同）。
2. **元数据与租户无关**：`ModuleStruct` 无租户维度（`ModuleStruct.cs:11-53`），定制字段/隐藏字段无法按租户差异化 —— 这是 SaaS 化的硬阻塞。
3. **类型信息用字符串枚举**：`Type = "String"` 等，前端 `switch` 判断；一旦要支持 `Money`/`RichText`/`Geo`/`Attachment[]` 等业务类型，只能改前端源码。
4. **权限不在契约内**：谁能看哪个字段、哪个按钮，前端靠约定拼 key，后端靠中间件拦截，**两侧没有共同的数据源**，因此无法做「按权限裁剪元数据」。

---

## 3. 架构不足与目标架构

### 3.1 架构不足（按「不解决就无法低代码化」排序）

| 编号 | 不足 | 类型 | 直接后果 |
| --- | --- | --- | --- |
| A1 | 元数据只读（反射）且只存进程内 | 元数据能力缺失 | 无法设计、无法版本化、无法租户化、集群不一致 |
| A2 | 元数据契约无扩展位、无版本 | 契约问题 | 设计器产物无处安放；前端缓存无法失效 |
| A3 | 字段→控件映射硬编码 | 扩展点缺失 | 第三方控件/业务控件必须改源码 |
| A4 | 校验规则只在前端执行 | 能力缺失 | 绕过前端即可写脏数据；服务端无统一校验管线 |
| A5 | 无数据范围（行级权限） | 能力缺失 | 只能做「能不能进这个菜单」，不能做「能看哪些行」 |
| A6 | 无实体变更审计 | 能力缺失 | 合规场景不可用；流程审批无留痕对比 |
| A7 | 实体→DTO 投影写死在 template | 耦合点 | 加字段要改代码；动态实体无法实现 |
| A8 | 上传走中间件、绕过 MVC | 耦合点 | 无法做权限/审计/API 化；与 A6 叠加形成盲区 |
| A9 | 租户隔离分散且覆盖不全 | 隔离缺陷 | 缓存/任务/文件/元数据无租户边界 |
| A10 | 消息/通知无统一出站契约 | 扩展点缺失 | 无法接短信/企微/WebHook，无重试与投递状态 |
| A11 | 任务不可运维 | 能力缺失 | 改 cron 要发版 |
| A12 | 无插件装配点 | 扩展点缺失 | 每个客户定制都要改主干代码 |

### 3.2 目标架构（分层）

```
┌──────────────────────────────────────────────────────────────────────┐
│ L5  Host / WebHost                                                   │
│     Program.cs(组合根) · 中间件(鉴权/权限/异常/安全头) · Hubs · 静态资源   │
├──────────────────────────────────────────────────────────────────────┤
│ L4  Studio（设计器与管理端，独立模块，可按需启用）                        │
│     表单设计器 · 列表/页面设计器 · 流程设计器 · 字典管理 · 审计中心         │
│     集成中心 · 任务中心 · 模块/插件管理                                  │
├──────────────────────────────────────────────────────────────────────┤
│ L3  Runtime（运行时解释器）                                            │
│     MetaResolver(双源合并) · DataEngine(通用查询/写入)                  │
│     RuleEngine(服务端校验) · PolicyEngine(数据范围) · ViewRenderer(视图)  │
│     WorkflowRuntime · NotificationDispatcher · AuditWriter · JobRunner │
├──────────────────────────────────────────────────────────────────────┤
│ L2  Metadata Store（覆盖式元数据中心）                                  │
│     ModuleMeta / FieldMeta / ViewMeta / FormMeta / RuleMeta            │
│     DictMeta / WorkflowMeta / TenantOverride   （EF 实体 + 缓存 + 版本） │
├──────────────────────────────────────────────────────────────────────┤
│ L1  Kernel（元数据内核，零 EF、零 HTTP）                                │
│     ModuleStruct/FieldStruct 契约 · IMetadataProvider 链               │
│     IWidgetRegistry(前后端同名) · 扩展点接口 · 事件/请求总线             │
├──────────────────────────────────────────────────────────────────────┤
│ L0  Foundation（现有资产，保留）                                       │
│     Entity(纯净) · Repository · Database(约定映射) · Infrastructure     │
└──────────────────────────────────────────────────────────────────────┘
```

**关键设计决策**

**D1｜元数据双源合并（解决 A1/A2，且不破坏现状）**
- 保留反射作为 **Base 源**（`IModuleDefinitionProvider` 已有插座）。
- 新增 **Overlay 源**（数据库表）作为覆盖层：只存差异（`null` = 继承 Base）。
- 合并顺序：`Base(反射) → Module Overlay(租户级，可选) → 全局 Overlay`；后者覆盖前者，仅非空字段生效。
- 元数据带 `Version`（内容哈希）与 `ETag`，前端缓存以 `(module, version, tenant)` 为键。
- **兼容**：`GET /api/common/moduleStruts/{name}` 签名与返回结构保持不变（只增字段），现有 90 个 `.vue` 页面零改动。

**D2｜字段类型与控件解耦（解决 A3）**
- 后端 `ModuleFieldStrut` 增加 `DataType`（语义类型：`text/number/date/datetime/bool/enum/dict/ref/file/rich/money/rate/geo`）与 `Widget`（控件键）与 `Props`（控件属性字典）。
- 前端把 `calcInputComponent` 的 if/else 改为 **注册表** `widgetRegistry.register(key, component, matcher)`，内置控件全部按注册表实现，行为保持等价（用现有 `Inputs/*` 作为首批注册项）。
- 保证：未注册控件 → 回退 `text`，不抛错。

**D3｜运行时引擎取代「每页生成代码」（解决 A7，分阶段）**
- 第一阶段（不改生成器）：`DataEngine` 只接管「单表 + 关联展示」的项目，用元数据里 `Relate` 生成投影，取代 `DefaultQueryable` 的手写 join。
- 第二阶段：动态实体（`EntityDef`）走「非泛型通道」——以 `Dictionary<string,object>`/`ExpandoObject` 承载，SQL 由 `DataEngine` 拼装（**注意：这需要 `EF Core` 的 `ToSqlQuery`/原生 SQL 或 `Dictionary` 映射能力，属高风险项，必须在 design 里先做 PoC**）。
- 兼容：`BaseService<TEntity,TDto>` 与生成物继续可用，`DataEngine` 作为**新增可选通路**，由元数据标记 `Engine = "dynamic" | "codefirst"` 决定。

**D4｜租户上下文下沉（解决 A9）**
- 引入 `ITenantContext`（Scope 级），由中间件/会话填充；`DataBase` 在 `OnModelCreating` 用**全局查询过滤器**统一注入租户条件（替换 `BaseQueryable` 的手工 Where），并从 `FindAsync` 旁路中恢复隔离。
- 资源命名空间化：缓存 key 前缀、Hangfire 队列前缀、文件目录前缀统一用 `tenant_id`。
- 元数据按租户覆盖（`TenantOverride`）。

**D5｜契约演进策略（贯穿）**
- **只增不改**：所有既有端点、字段、DTO 保持；新能力走 `/api/meta/**`、`/api/studio/**`、`/api/data/**`。
- **特性开关**：新增能力以配置项（如 `Feature:Studio:Enabled`）控制，默认关闭，关闭时行为与当前完全一致。
- **可回退**：每个能力一个独立补丁；补丁内不含 DDL 脚本，表结构变更以实体+映射形式交付，迁移命令交用户执行。

### 3.3 模块划分（目标）

| 模块 | 职责 | 依赖 |
| --- | --- | --- |
| `FastFrame.Entity` | 实体 + 元数据契约常量（保持零依赖） | — |
| `FastFrame.Infrastructure` | 内核能力（缓存/锁/事件/队列/资源/权限抽象/元数据内核契约） | Entity |
| `FastFrame.Metadata`（新） | 元数据实体、双源合并、缓存、版本 | Entity, Infrastructure, Database |
| `FastFrame.Database` | DbContext + 约定映射 | Entity, Infrastructure |
| `FastFrame.Repository` | 仓储 + 查询协议 | Database |
| `FastFrame.Application` | 业务服务（现有 Basis/Flow/Chat/OA） | Repository |
| `FastFrame.Runtime`（新） | DataEngine/RuleEngine/PolicyEngine/WorkflowRuntime/NotificationDispatcher/AuditWriter | Application, Metadata |
| `FastFrame.Studio`（新） | 设计器后端 API（元数据 CRUD、发布、预览、导入导出定义） | Runtime, Metadata |
| `FastFrame.Modules.*`（新，可选） | 可独立装配的业务模块包（Basis/Flow/Chat/OA 逐步下沉） | Runtime |
| `FastFrame.WebHost` | 组合根 + 中间件 + API 控制器 | 全部 |

> 迁移建议：**不要一次拆 9 个项目**。先新增 `FastFrame.Metadata`（P0-1）与 `FastFrame.Runtime`（P0-4）两个，其余维持现状；`Modules.*` 只在做插件化（P2）时才拆。

### 3.4 关键接口与扩展点（目标）

```csharp
// L1 Kernel：元数据来源（链式，按 Order 合并）
public interface IMetadataProvider
{
    int Order { get; }                                  // 0=反射(Base)，100=全局覆盖，200=租户覆盖
    Task<ModuleStruct?> GetModuleAsync(string moduleName, CancellationToken ct);
}

// L1 Kernel：合并与缓存（运行时唯一入口）
public interface IMetadataResolver
{
    Task<ModuleStruct> ResolveAsync(string moduleName, CancellationToken ct);
    Task<string> GetVersionAsync(string moduleName, CancellationToken ct);   // 内容哈希 → ETag
    Task InvalidateAsync(string moduleName);                                 // 设计器保存后调用
}

// L3 Runtime：通用写入（服务端规则 + 数据权限 + 审计统一在一条管线）
public interface IDataEngine
{
    Task<IPageList<object>> QueryAsync(string moduleName, IPagination pagination, CancellationToken ct);
    Task<object?> GetAsync(string moduleName, string id, CancellationToken ct);
    Task<string> CreateAsync(string moduleName, IDictionary<string, object?> values, CancellationToken ct);
    Task UpdateAsync(string moduleName, string id, IDictionary<string, object?> values, CancellationToken ct);
    Task DeleteAsync(string moduleName, string[] ids, CancellationToken ct);
}

public interface IRuleEngine   { Task<ValidationResult> ValidateAsync(string module, IDictionary<string,object?> values, RulePhase phase); }
public interface IDataPolicy    { IQueryable<T> Apply<T>(IQueryable<T> query, DataPolicyContext ctx) where T : class; }
public interface IAuditWriter   { Task WriteAsync(AuditRecord record); }

// L1 Kernel：控件注册表（前端同名契约）
public interface IWidgetDescriptor { string Key { get; } string DataType { get; } object? DefaultProps { get; } }
```

**扩展点清单（目标架构需保证可插拔的点）**

| 扩展点 | 用途 | 现状 |
| --- | --- | --- |
| `IMetadataProvider` | 元数据来源（反射/DB/插件/租户） | 需新增（`IModuleDefinitionProvider` 作为 Base 实现） |
| `IMetadataResolver` | 合并/缓存/版本/失效 | 需新增 |
| `IWidgetRegistry`（前后端） | 字段→控件 | 前端硬编码 |
| `IRuleEngine` | 服务端校验 | 无 |
| `IDataPolicy` | 行级数据权限 | 无 |
| `IAuditWriter` | 变更审计 | 无 |
| `IImportProvider` / `IExportProvider` | 导入导出格式扩展 | 仅导出且写死 EPPlus |
| `INotificationChannel` | 站内/邮件/短信/WebHook | 无统一契约 |
| `IJobDefinitionProvider` | 任务定义（可运维） | 仅代码特性 |
| `IPluginModule` | 模块包装配 | 无 |

### 3.5 演进路径（4 步，与 `phase2-scope.md` 对齐）

| 步骤 | 内容 | 风险 | 可回退 |
| --- | --- | --- | --- |
| S1（本版本） | 元数据契约加固（版本/ETag/扩展字段）+ 覆盖层表 + 服务端规则 + 审计 + 导入 + 附件租户化 | 低（只增不改） | 是（逐项独立补丁） |
| S2 | 控件注册表 + 列表列配置持久化 + 字典增强 + 通知统一契约 | 中（前端渲染路径改动） | 是（保留旧 if/else 分支开关） |
| S3 | 表单设计器（产出 `FormMeta`）+ 列表/页面设计器（产出 `ViewMeta`） | 中高（读路径切到 Resolver） | 是（设计器产物为空时行为等价于现状） |
| S4 | 流程设计器重构（画布/并行/加签）+ 插件化模块包 + 动态实体 PoC | 高（动态实体触及持久化核心） | 部分（动态实体建议先做旁路实验） |

### 3.6 兼容策略（硬约束）

1. **API 兼容**：`/api/{controller}/{action}` 全部保留；`moduleStruts` 返回结构只增字段；`?qs=` 协议不变。
2. **数据兼容**：新增表以「覆盖层」形式存在，缺省数据 = 空表 = 现有行为；不修改已有列语义。
3. **前端兼容**：现有 90 个 `.vue` 与 `ListPageCore/FormPageCore` 的公开方法签名不变；新能力以「新增可选属性」注入。
4. **迁移纪律**：只改实体/`DbContext`/映射，不生成迁移文件，交付可复制的 `dotnet ef migrations add` 命令给用户执行（见 `gap-list.md` 的「需新增表/字段」列）。
5. **回退**：每项能力对应一个独立补丁 + 一个配置开关；关闭开关后代码路径回到当前实现（`MetadataResolver` 在无 Overlay 且 `Feature:MetaOverlay=false` 时直接委派反射）。

---

## 4. 事实与推断的边界（诚实声明）

**事实**：本文所有「有/部分/无」判定、依赖方向、行号、代码规模、补丁应用结果。
**推断（需实施前验证）**：
1. 「集群下元数据可能不一致」——依据是进程内静态缓存（`ModuleExportProvider.cs:18`）与各实例独立启动；未做多实例实测。
2. 「动态实体需要非泛型通道」——依据是 `BaseService<TEntity,TDto>` 泛型闭包与 `DefaultQueryable` 的编译期投影；EF Core 10 对动态映射的具体能力未做 PoC。
3. 「`BillBeDept`/`IHaveDept` 为死代码」——依据是 `grep` 在 `FastFrame.Application` 无引用；未排除反射/外部调用的可能。
4. 「前端 90 个 `.vue` 零改动可兼容」——依据是契约只增字段；未逐一评审页面覆写点。

**未覆盖**：未做性能压测、未做安全复测（安全结论以 `review-output/fastframe-review.md` 为准，本文不重复且不冲突：其 P0/P1 均为「安全与质量」缺陷，本文 P0/P1/P2 为「平台能力」缺口；两者交集仅在 A8/A9 与 P0-02/P0-03，本文从架构归因而非漏洞利用角度描述）。
