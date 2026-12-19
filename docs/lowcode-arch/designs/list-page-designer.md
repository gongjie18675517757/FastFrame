# 详细设计：列表 / 页面设计器（List & Page Designer）

> 状态：设计稿，不实现。依赖 `gap-list.md` 的 G-01/G-02/G-12/G-20，与 `designs/form-designer.md` 共享版本与发布机制。
> 定位：把「列、查询项、按钮、视图形态」从「反射顺序 + 硬编码」变为「可配置 + 可持久化 + 可按角色/用户差异化」。

---

## 1. 目标与非目标

### 1.1 目标

| 编号 | 目标 | 可验收标准 |
| --- | --- | --- |
| O1 | 基于元数据自动生成初始列表（零配置可用） | 打开 `OaLeave` 列表，不做配置，列与当前 `generate.js:getColumns` 结果完全一致 |
| O2 | 配置列：显示/隐藏、顺序、宽度、固定、对齐、是否可排序 | 保存后刷新生效 |
| O3 | 配置查询项：哪些字段可作为条件、默认条件、比较符 | 查询面板项随之变化 |
| O4 | 配置行/工具条按钮：显示、权限键、图标、位置 | 按钮变化且受权限控制 |
| O5 | 视图切换：表格 / 卡片 / 树表（配置驱动，不写新页面） | 同一模块三种视图切换无需改代码 |
| O6 | 用户个人列偏好（不影响他人） | 用户 A 隐藏某列，用户 B 不受影响 |
| O7 | 完全兼容现状 | 无配置时走现有算法；`ListPageCore` 公开方法签名不变 |

### 1.2 非目标（本期不做）

- 不做自由布局仪表盘（拖拽卡片、跨模块聚合、图表编排）。
- 不做「页面 → 独立菜单」的自助建页（菜单仍走 G-12）。
- 不做移动端专用布局（沿用现有响应式）。

---

## 2. 数据模型

### 2.1 新增实体

```
ViewMeta
├─ Id                string(25) PK
├─ ModuleName        string(100)
├─ Name              string(100)  -- 视图名，如「默认列表」「待我审批」
├─ IsDefault         bool
├─ ViewType          int         -- 1=表格 2=卡片 3=树表
├─ PageSize          int         -- 默认 20
├─ Version           int
├─ Status            int         -- 0=草稿 1=已发布
├─ ToolbarJson       string(4000) -- 工具条按钮定义
├─ QueryJson         string(4000) -- 查询项定义（含默认值）
└─ (BaseEntity 审计 + Tenant_Id)

ViewFieldMeta
├─ Id                string(25) PK
├─ ViewMeta_Id       string(25)
├─ FieldName         string(100)
├─ OrderVal          int
├─ Visible           bool
├─ Width             int?        -- px，空=自适应
├─ Fixed             int         -- 0=无 1=左 2=右
├─ Align             int         -- 0=左 1=中 2=右
├─ Sortable          bool
├─ FormatJson        string(500) -- 显示格式（金额精度、日期格式、枚举映射）
└─ (Tenant_Id)

UserViewPref                        -- 个人偏好（轻量，不参与发布）
├─ Id                string(25) PK
├─ User_Id           string(25)
├─ ModuleName        string(100)
├─ ViewMeta_Id       string(25)
├─ ColumnsJson       string(4000)  -- 个人列顺序/可见性/宽度
├─ PageSize          int?
└─ (Tenant_Id)
```

### 2.2 与 `ColumnMeta`（G-12）的边界

G-12 里的 `ColumnMeta` 与本文的 `ViewFieldMeta` 语义重叠。**收敛方案**：只保留 `ViewFieldMeta`，G-12 的「列配置」并入本文；G-12 只保留「菜单」部分（`MenuMeta`）。这样避免两套列定义互相打架。
> 该收敛必须在实施 G-12 之前决定，否则会产生双写。

### 2.3 三层优先级（关键设计）

```
运行时列 = 反射列(generate.js)
          ├─ 被 ViewMeta.ViewFieldMeta 覆盖（可见/顺序/宽度/格式）
          ├─ 被 UserViewPref.ColumnsJson 覆盖（仅用户可见性/顺序/宽度）
          └─ 被页面代码 fmtColumns 覆盖（最高，因为它是显式代码）
```

页面代码覆写优先级最高 —— 与现有 `ListPageCore.fmtColumns`（`components/Page/ListPageCore.js:552-615`）的语义一致，保证 `OaLeave` 之类已定制页面不被设计器「意外改坏」。

### 2.4 迁移命令（交用户执行）

```
dotnet ef migrations add Add_ViewMeta --project src/api/FastFrame.Database --startup-project src/api/FastFrame.WebHost
```

---

## 3. 接口

### 3.1 运行态

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| GET | `/api/meta/views?module=oaLeave` | 可用视图列表 |
| GET | `/api/meta/views/{id}` | 视图定义（带 ETag） |
| GET | `/api/meta/views/resolve?module=oaLeave&name=` | **合并后的最终列/查询/按钮**，含当前用户偏好 |
| GET | `/api/meta/views/{id}/export?format=csv` | 导出当前视图的列定义（便于跨环境迁移） |

`resolve` 返回（只增不改）：

```json
{
  "module": "oaLeave", "viewId": "...", "version": 4, "viewType": 1, "pageSize": 20,
  "columns": [
    { "name": "Number", "title": "单号", "order": 10, "visible": true,
      "width": 140, "fixed": 1, "align": 0, "sortable": true, "format": null }
  ],
  "query": [ { "name": "FlowStatus", "compare": "in", "type": "Array", "defaultValue": [1] } ],
  "toolbar": [ { "key": "export", "title": "导出", "icon": "mdi-export", "permission": "OaLeave.List" } ]
}
```

### 3.2 设计器

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| POST | `/api/studio/views` | 从模块生成初始视图 |
| PUT | `/api/studio/views/{id}` | 保存（`If-Match` 乐观锁） |
| POST | `/api/studio/views/{id}/publish` | 发布 |
| POST | `/api/studio/views/{id}/preview` | 返回 resolve + 前 20 行样例数据 |
| PUT | `/api/meta/views/{id}/pref` | 保存当前用户的个人列偏好 |

---

## 4. 前后端交互

### 4.1 运行态接入点（改动面极小）

`ListPageCore` 现有流程（`src/admin/vue-admin/src/components/Page/ListPageCore.js`）：

```
init()
 ├─ getModuleStrut()  → ModuleStrut
 ├─ getColumns()      → generate.js:getColumns（反射顺序）
 ├─ getQueryOptions() → generate.js:getQueryOptions（类型推导）
 └─ getToolItems()    → makeToolItems（硬编码三项 + 流程按钮）
```

改为：

```
init()
 ├─ getModuleStrut()
 ├─ getViewStruct()   → /api/meta/views/resolve（失败 null）
 ├─ getColumns()      → 有 viewStruct：按 viewStruct.columns 排序/裁剪；无：沿用 generate.js
 ├─ getQueryOptions() → 有 viewStruct：按 viewStruct.query；无：沿用类型推导
 └─ getToolItems()    → 有 viewStruct：合并 viewStruct.toolbar；无：沿用 makeToolItems
```

**只新增一个方法 `getViewStruct` 与三处「有/无」分支**，其余逻辑不动。`fmtColumns`/`fmtModuleStrut`/`getRowOperateItems` 等公开方法保留，子类覆写仍然有效。

### 4.2 个人偏好

- 表格头部提供「列设置」入口（现有只有「显示管理字段」开关，`ListPage.vue`）。
- 变更后 `PUT /api/meta/views/{id}/pref`（防抖 500ms）；失败时静默（不阻塞使用）。
- 与现有 `showMamageField`（localStorage 级，`ListPageCore.js:296-319`）共存：管理字段开关仍走本地，暂不迁移。

### 4.3 设计器界面

```
/studio/view/:module
┌──────────────┬────────────────────────────────┬──────────────┐
│ 可用字段      │ 列预览（表格骨架）               │ 列属性        │
│ (勾选加入)    │ 可拖拽排序、拖拽调宽             │ 宽度/对齐/格式 │
├──────────────┴────────────────────────────────┴──────────────┤
│ 页签：列 | 查询项 | 按钮 | 视图类型 | 预览                        │
└───────────────────────────────────────────────────────────────┘
```

「预览」直接调用 `resolve` + 真实列表接口（只读），确保所见即所得。

---

## 5. 分阶段实施计划

| 阶段 | 内容 | 交付 | 预估 | 依赖 |
| --- | --- | --- | --- | --- |
| L1 | `ViewMeta/ViewFieldMeta` 实体 + 映射 + `resolve` 端点 + 版本/ETag | 后端可返回合并列定义 | 2–3 人日 | G-01/G-02 |
| L2 | 运行态接入：`getViewStruct` + 列/查询/工具条三分支 + 失败回退 | 手工造数据即可验证；现有页面不变 | 3–4 人日 | L1 |
| L3 | 设计器骨架：字段勾选 + 列排序/调宽 + 保存发布 | 可配置列并生效 | 3–5 人日 | L2 |
| L4 | 查询项与按钮配置 | 可配置默认条件与按钮可见性 | 2–3 人日 | L3 |
| L5 | 个人列偏好（`UserViewPref`） | 用户级列设置持久化 | 2–3 人日 | L2 |
| L6 | 视图类型（卡片/树表） | 同模块多视图切换 | 3–4 人日 | L3 |
| 合计 | | | 15–22 人日 | |

---

## 6. 风险与对策

| 风险 | 等级 | 影响 | 对策 |
| --- | --- | --- | --- |
| 列定义三处来源冲突（反射/视图/用户偏好/页面代码） | 高 | 「配了不生效」难以排查 | 固化优先级并在设计器内显示「当前生效来源」；`resolve` 返回 `source` 字段标注每列来源 |
| 与 G-12 `ColumnMeta` 重复建模 | 高 | 双写、数据不一致 | 实施前收敛：列配置统一到 `ViewFieldMeta`（见 §2.2） |
| 大宽表（50+ 列）性能 | 中 | 首屏卡顿 | 列配置只影响渲染，不增加请求；`resolve` 结果缓存 ETag |
| 用户偏好写入频繁 | 低 | 接口压力 | 防抖 + 失败静默 + 本地兜底（localStorage 暂存） |
| 默认视图被误改 | 中 | 影响所有用户 | 发布需 `Publish` 权限；支持回滚到上一版本；支持「恢复为自动生成」 |
| 树表/卡片视图与现有 `TreeList`/`treeComponent` 语义冲突 | 中 | 树表行为异常 | 树表视图只复用现有 `getTreeKey`/`getRequestParsBySelectedTreeItem`（`ListPageCore.js:793-805`），不自造一套 |

---

## 7. 验收清单

1. 无 `ViewMeta` 时，`OaLeave` 列表列与顺序和改动前完全一致。
2. 配置「隐藏 2 列 + 调整 3 列顺序 + 固定单号列」，刷新后生效。
3. 用户 A 隐藏一列，退出重登后仍隐藏；用户 B 仍可见。
4. 删除 `ViewMeta` 或关闭开关后，恢复自动列。
5. 已定制 `fmtColumns` 的页面（如带自定义操作列的页面）在设计器改动后，自定义列仍在正确位置（优先级验证）。
