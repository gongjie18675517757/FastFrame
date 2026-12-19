# 详细设计：插件市场 / 模块化（Plugin Marketplace）

> 状态：设计稿，不实现。对应 `gap-list.md` 的 G-18（插件化）与 G-16/G-17 的模块化前置。
> 定位：把当前「单宿主 + 编译期全量引用」改为「宿主 + 模块包（可独立打包、按租户启用、可卸载）」，并为其配套一个可运营的模块目录（市场）。

---

## 1. 现状与约束（事实）

| 事实 | 证据 | 含义 |
| --- | --- | --- |
| 单宿主、编译期引用 5 个项目 | `src/api/FastFrame.WebHost/FastFrame.WebHost.csproj` 的 `ProjectReference` | 任何业务模块新增都要重新发布整个站点 |
| 无插件基础设施 | `grep "Plugin|AddApplicationPart|AssemblyLoadContext|EnableDynamicLoading"` 零命中 | 需从零建立装配点 |
| 无模块清单/元数据 | `router/areas/index.js:5-12` 前端区域硬编码；后端无模块表 | 模块的「边界」只存在于目录约定 |
| 模块化现状 = 命名空间约定 | `Database/BaseEntityMapping.cs:32,45`（命名空间去前两段做表前缀） | 表名天然带模块前缀，这是**可复用的隔离基础** |
| 扩展点已具备 | `IService` 反射注册（`Application/ServiceCollectionExtensions.cs:11-28`）、`IEventHandle<T>`、`IModuleDefinitionProvider`、`IPermissionDefinitionProvider`、`IResourceProvider` | 插件只需「注册进这些插座」，不必改内核 |
| 死项目 | `FastFrame.SourceGenerator`（`Class2.cs:15-29` 生成 `HelloGenerator11`，无引用） | 应清理，避免误判为「已有源生成能力」 |
| 迁移策略 | 仅一个 2023 初始迁移（`Database/Migrations/20231129162205_db_init_231130.cs`） | 插件带迁移会加剧「迁移历史与模型不一致」，必须谨慎处理 |

---

## 2. 目标与非目标

### 2.1 目标

| 编号 | 目标 | 可验收标准 |
| --- | --- | --- |
| O1 | 模块可独立打包为 `.zip`（程序集 + `module.json` + 前端资源 + 迁移描述） | 打包产物可离线分发 |
| O2 | 租户级启用/停用（同一宿主多租户可装不同模块） | 租户 A 启用、租户 B 未见其菜单与接口 |
| O3 | 装配点稳定：模块只依赖 `FastFrame.Kernel` 契约，不依赖 `WebHost` | 模块项目不引用 WebHost |
| O4 | 卸载不留垃圾（菜单/权限/元数据/表可选择性保留） | 停用后菜单与权限消失，数据保留 |
| O5 | 市场可运营：版本、依赖、兼容性、签名校验 | 安装时校验版本区间与哈希 |
| O6 | 失败可回退：装配失败不拖垮宿主 | 任一模块装配异常 → 记录并跳过，宿主正常启动 |

### 2.2 非目标

- 不做「在线支付/计费」的市场交易能力。
- 不做跨进程/跨语言插件（不引入 gRPC 插件宿主）。
- 不做热卸载（`AssemblyLoadContext.Unload` 在 ASP.NET Core 中长期不可靠）——**只做「停用」**，进程重启后不再加载。
- 不做插件沙箱安全隔离（同进程内无法真正隔离；安全边界靠「模块来源可信 + 签名」）。

---

## 3. 架构设计

### 3.1 分层与边界

```
┌──────────────────────── Host (FastFrame.WebHost) ────────────────────────┐
│ 组合根：内核注册 → 模块发现 → 模块装配 → 中间件 → 路由                     │
│ 插件装配器：PluginLoader（目录扫描 / ALC 加载 / 依赖顺序 / 失败隔离）        │
├──────────────────────────────────────────────────────────────────────────┤
│  Kernel（新增项目 FastFrame.Kernel，零 EF、零 HTTP、可被插件引用）          │
│  IPluginModule · IMetadataProvider · IWidgetDescriptor(后端侧)            │
│  IModuleManifestReader · 权限/事件/资源 契约（现有接口迁入或转引用）         │
├──────────────────────────────────────────────────────────────────────────┤
│  Shared（现有 Entity / Infrastructure / Repository / Application）        │
├──────────────────────────────────────────────────────────────────────────┤
│  Modules（业务模块，编译为独立 dll）                                       │
│  FastFrame.Modules.Basis · .Flow · .Chat · .OA · .Custom.*                │
└──────────────────────────────────────────────────────────────────────────┘
```

**关键取舍**：不追求「插件零依赖共享程序集」。务实做法是：**插件与宿主共享 `FastFrame.Entity/Infrastructure/Repository/Application` 的同一份 dll**（由宿主提供，插件 `Private=false`），只为「插件自身的第三方依赖」做隔离。这样避免类型标识冲突（`Type` 身份跨 ALC 不一致会导致 DI/EF 全乱）。

### 3.2 模块清单 `module.json`

```json
{
  "key": "oa",
  "name": "OA 办公",
  "version": "1.2.0",
  "hostRange": "[1.0.0,2.0.0)",
  "assembly": "FastFrame.Modules.OA.dll",
  "entryType": "FastFrame.Modules.OA.OaModule",
  "dependencies": [ { "key": "flow", "range": "[1.1.0,)" } ],
  "dbPrefix": "OA",
  "migrations": { "assembly": "FastFrame.Modules.OA.dll", "context": "OaDbContext" },
  "menus": "menus.json",
  "permissions": "permissions.json",
  "frontend": { "chunk": "oa.js", "routes": "routes.json" },
  "checksum": "sha256:...",
  "signature": "base64:..."
}
```

字段约束：
- `key` 全局唯一且**不可变**（用于目录、表前缀、权限前缀、元数据归属）。
- `dbPrefix` 必须与 `BaseEntityMapping` 的「命名空间去前两段」规则一致（`Database/BaseEntityMapping.cs:32,45`），否则表名冲突。
- `hostRange` 用 NuGet 版本区间语法；不满足则拒绝加载并给明确错误。

### 3.3 装配契约

```csharp
// FastFrame.Kernel
public interface IPluginModule
{
    string Key { get; }
    /// 注册服务（DI）。禁止在此访问数据库。
    void ConfigureServices(IServiceCollection services, IPluginContext ctx);
    /// 注册元数据覆盖（模块可声明自己的模块/字段/视图定义）
    Task RegisterMetadataAsync(IMetadataRegistry registry, CancellationToken ct);
    /// 注册菜单与权限（写入 MenuMeta / 权限定义）
    Task RegisterNavigationAsync(INavigationRegistry registry, CancellationToken ct);
}

public interface IPluginContext
{
    string TenantId { get; }              // 装配时为 null（全局），运行期由 ITenantContext 提供
    IReadOnlyDictionary<string, string> Settings { get; }
    ILogger Logger { get; }
}
```

装配顺序（必须固定）：
```
1 读清单 → 2 校验（版本/依赖/签名/checksum）→ 3 拓扑排序
→ 4 加载程序集（共享程序集走宿主 ALC）→ 5 ConfigureServices
→ 6 注册 Controller（AddApplicationPart）→ 7 RegisterMetadata / Navigation
→ 8 记录 PluginInstall 状态
```

**失败隔离**：第 4–7 步任一步异常 → 捕获、记录 `PluginInstall.LastError`、标记 `Status=Failed`、继续下一个模块。宿主启动**不因插件失败而失败**（与现有 `ApplicationInitialProvider` 每段 try/catch 的风格一致，`Privder/ApplicationInitialProvider.cs:37-140`）。

### 3.4 数据模型

```
PluginPackage（市场目录中的包，宿主机也可本地存）
├─ Id            string(25) PK
├─ Key           string(50)   -- 稳定键
├─ Name          string(100)
├─ Version       string(20)
├─ HostRange     string(50)
├─ DependenciesJson string(2000)
├─ Checksum      string(100)
├─ Signature     string(1000)
├─ PackagePath   string(300)  -- 服务器上的 zip 路径
├─ PublishedTime DateTime
└─ Enabled       bool

PluginInstall（每租户每模块的安装状态）
├─ Id            string(25) PK
├─ Tenant_Id     string(25)
├─ PluginKey     string(50)
├─ Version       string(20)
├─ Status        int          -- 0=已安装 1=已启用 2=已停用 3=失败
├─ LastError     string(1000)
├─ InstallTime   DateTime
├─ EnableTime    DateTime?
└─ (BaseEntity 审计)
-- 唯一索引 (Tenant_Id, PluginKey)

PluginMenu（模块贡献的菜单，与 G-12 MenuMeta 合并展示）
├─ Id / Tenant_Id / PluginKey / MenuKey / ParentKey / Title / Icon / Path
├─ PermissionKey string(100)
└─ OrderVal int
```

> 收敛提示：`PluginMenu` 与 G-12 的 `MenuMeta` 语义重叠。建议 **`MenuMeta` 增加 `Source`（0=内置 1=插件）与 `PluginKey`**，不新建 `PluginMenu`，减少一张表与一套 CRUD。

### 3.5 前端模块化

- 模块的 `routes.json` 描述「区域/模块/页面」，宿主启动时由 `GET /api/meta/plugins/routes` 合并到 `router/areas`（现有 `router/index.js:38-65` 的 `loadAreas` 已是「数据 → 路由」结构，天然可承接）。
- 组件加载：模块的 `.vue` 编译为独立 chunk，通过 `menus.json` 的 `component` 字段动态 `import()`；`router/index.js:13-30` 的 `loadView` 已用 `import.meta.glob` 做静态映射，需扩展为「内置 glob + 远端 chunk 清单」双源。
- **约束**：模块前端必须预编译成 ES module chunk，宿主不做运行期编译（避免引入构建服务）。

### 3.6 数据库与迁移（最高风险项）

| 方案 | 做法 | 取舍 |
| --- | --- | --- |
| A（推荐，本期） | 模块**不自带迁移**，其表由宿主统一迁移管理（模块实体在宿主 `DbContext` 中通过 `IEntityMapping` 反射注册，`DataBase.cs:26-35` 已支持） | 简单、可控；代价是「装模块要重启 + 跑一次宿主迁移」 |
| B（远期） | 模块自带 `DbContext` 与迁移，安装时生成 `dotnet ef migrations bundle` 由运维执行 | 真正独立；代价是多上下文模型合并、迁移顺序、回滚复杂度极高 |

**本期明确选 A**：模块只提供实体 + 映射（派生 `BaseEntityMapping<T>`），由宿主 `DataBase.OnModelCreating` 自动发现（现有机制已支持，无需改动）。模块的「安装」= 拷贝 dll + 写 `PluginInstall` 记录 + 重启进程 + 执行一次宿主迁移（**迁移命令交用户执行，不自动执行**）。

---

## 4. 接口

### 4.1 市场/管理（宿主侧）

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| GET | `/api/plugins/market?kw=&page=` | 市场目录（可分页、按关键字） |
| POST | `/api/plugins/packages/upload` | 上传 zip（管理员），服务端校验 checksum/签名/清单 |
| POST | `/api/plugins/install` | 装到当前租户（`{key, version}`） |
| POST | `/api/plugins/{key}/enable` \| `/disable` | 启停（停用只删菜单/权限映射，不动数据） |
| POST | `/api/plugins/{key}/upgrade` | 升级（校验 `hostRange` 与依赖） |
| POST | `/api/plugins/{key}/uninstall?dropData=false` | 卸载（默认保留数据） |
| GET | `/api/plugins/installed` | 当前租户已装模块及状态 |
| GET | `/api/plugins/{key}/health` | 模块自检（可选实现） |

权限：`Plugin.View` / `Plugin.Install` / `Plugin.Manage`（仅平台管理员，非租户管理员）。

### 4.2 运行期元数据

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| GET | `/api/meta/plugins/routes` | 当前租户可见的前端路由（含内置 + 插件） |
| GET | `/api/meta/plugins/permissions` | 插件贡献的权限键（并入现有权限定义） |

---

## 5. 前后端交互

### 5.1 启动装配时序

```
Program.cs
 ├─ 注册内核（现有 AddServices/AddRepository）
 ├─ PluginLoader.Scan(modulesDir)                     ← 新增
 │    ├─ 读 module.json → 校验 → 拓扑排序
 │    └─ 逐个：ALC 加载 → ConfigureServices → AddApplicationPart
 ├─ app.Build()
 └─ ApplicationStarted
      ├─ 现有 ApplicationInitialProvider（类型/权限/元数据注册）
      └─ PluginLoader.ActivateAsync()                 ← 新增：RegisterMetadata / Navigation
```

### 5.2 前端装配时序

```
main.js
 ├─ 现有插件注册（vuetify/store/router）
 ├─ router 初始化：loadAreas(内置 areas)
 └─ 异步补丁：GET /api/meta/plugins/routes → router.addRoute()（动态追加插件路由）
```

约束：插件路由必须懒加载（`component: () => import(/* @vite-ignore */ url)`），避免首屏体积膨胀。

### 5.3 租户启用与可见性

```
请求 → ITenantContext.TenantId → PluginVisibilityService
        ├─ 该租户已启用模块集合（缓存，随 PluginInstall 变更失效）
        ├─ 菜单：过滤 MenuMeta.Source=1 且 PluginKey ∉ 启用集合
        └─ 接口：控制器级特性 [PluginRequired("oa")] + 中间件判定，未启用 → 404（而非 403，避免信息泄露）
```

**注意**：不能用「未启用就 403」，因为 403 暴露了模块存在；用 404 更安全，与现有 `NotFoundException` 语义一致。

---

## 6. 分阶段实施计划

| 阶段 | 内容 | 交付 | 预估 | 依赖 |
| --- | --- | --- | --- | --- |
| P1 | Kernel 项目 + `IPluginModule`/`IPluginContext` + 清单模型 + 目录扫描 + 失败隔离 | 空模块可加载/跳过，宿主稳定 | 3–4 人日 | G-01（元数据注册契约） |
| P2 | `PluginPackage`/`PluginInstall` 实体 + 上传/安装/启停/卸载 API + 校验（checksum/版本/依赖） | 可管理模块生命周期 | 3–4 人日 | P1 |
| P3 | 把 Basis/Flow/Chat/OA 拆为 `FastFrame.Modules.*`（先只拆 OA 做样板） | 证明拆分可行且表前缀不变 | 4–6 人日 | P2 |
| P4 | 前端：`routes.json` 合并 + 插件 chunk 懒加载 + 菜单来源标记 | 插件菜单/页面可见 | 3–4 人日 | P2, G-12 |
| P5 | 市场目录（浏览/详情/版本列表）+ 签名与来源管理 | 可运营的最小市场 | 2–3 人日 | P2 |
| P6 | 清理死项目 `FastFrame.SourceGenerator`，补齐模块开发文档与脚手架模板 | 开发者可自助建模块 | 1–2 人日 | P3 |
| 合计 | | | 16–23 人日 | |

> 与 `gap-list.md` G-18（10–15 人日）差异：此处含「样板模块拆分」与「市场目录 UI」。

---

## 7. 风险与对策

| 风险 | 等级 | 影响 | 对策 |
| --- | --- | --- | --- |
| **程序集身份冲突**（同类型在不同 ALC 中 `Type` 不相等） | 极高 | DI 解析失败、EF 模型报错、反射元数据找不到 | 共享程序集（Entity/Infrastructure/Repository/Application）**强制走宿主默认 ALC**，插件只隔离自有第三方依赖；启动时校验 `Assembly.Location` 一致性 |
| 无法真正热卸载 | 高 | 卸载后内存/端口/路由残留 | 明确「停用 ≠ 卸载」，只做逻辑停用；物理卸载需重启。文档写清 |
| 迁移与模型不一致（现状只有 1 个初始迁移） | 高 | 装模块后表不存在 | 本期模块不带迁移（方案 A），由宿主统一迁移；上线流程中加入「模型快照 vs 库结构」只读比对脚本 |
| 插件质量导致宿主崩溃 | 高 | 全站不可用 | 每步 try/catch + `Status=Failed` 隔离；禁止插件注册中间件（只允许 Controller/服务/元数据）；启动超时保护 |
| 表前缀冲突 | 中 | 建表失败/数据串表 | `dbPrefix` 与命名空间强校验；安装前扫描 `Model` 中已有表名，冲突即拒绝 |
| 前端 chunk 与宿主版本不兼容 | 中 | 白屏 | 清单声明 `hostRange`；宿主在 `main.js` 校验并拒绝加载不兼容 chunk；路由加载失败回退 405 页 |
| 市场安全（恶意包） | 高 | RCE | 只允许管理员上传；checksum + 签名；禁止自动联网拉包（本期只支持离线上传） |

---

## 8. 验收清单

1. 空模块（只有 `module.json` 与一个空 `IPluginModule`）能被扫描并成功装配，日志有记录。
2. 一个故意抛异常的模块被隔离，宿主其余功能正常启动。
3. 安装 OA 样板模块后，菜单出现、接口可访问、表前缀为 `OA_*` 且与拆分前一致。
4. 停用 OA 模块后菜单消失、接口返回 404、数据仍在；重新启用后恢复。
5. 版本区间不满足的模块被拒绝，提示明确。
6. 卸载模块后重启，进程不加载其 dll。
7. `FastFrame.SourceGenerator` 已移除，解决方案构建通过。
