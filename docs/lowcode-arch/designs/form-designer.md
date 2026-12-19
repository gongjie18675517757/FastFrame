# 详细设计：可视化表单设计器（Form Designer）

> 状态：设计稿，不实现。依赖 `architecture-optimization.md` 的 D1/D2/D3 与 `gap-list.md` 的 G-01/G-02/G-03。
> 定位：让业务实施人员在不改代码的前提下，调整「字段可见性 / 顺序 / 分组 / 栅格 / 控件 / 联动 / 校验」，并立即在运行态生效。

---

## 1. 目标与非目标

### 1.1 目标

| 编号 | 目标 | 可验收标准 |
| --- | --- | --- |
| O1 | 设计器能基于「反射元数据」自动生成初始表单（零配置可用） | 打开任一现有模块（如 `OaLeave`），不做任何修改，预览结果与当前 `FormPageCore` 渲染结果像素级一致 |
| O2 | 支持拖拽调整字段顺序、分组、跨列 | 保存后刷新页面即生效，无需发版 |
| O3 | 支持为字段指定控件与属性（如「金额」用 `money` 控件、保留 2 位小数） | 控件由 `widgetRegistry` 解析，未注册时回退文本 |
| O4 | 支持字段联动（显示/隐藏、只读、必填）与简单赋值 | 规则以 JSON 表达式存储，由前后端同名规则引擎执行 |
| O5 | 保存即发布，带版本与回滚 | 每次保存产生 `FormMeta.Version`，可回滚到上一版本 |
| O6 | 与现有页面完全兼容 | 未设计过的模块走「自动布局」分支，行为不变；已有 90 个 `.vue` 页面零改动 |

### 1.2 非目标（本期明确不做）

- 不做自由画布（绝对定位）表单；只做**栅格 + 分组**的结构化设计。
- 不做公式计算引擎（只做「取值→条件→动作」的简单联动）。
- 不做多步向导表单、子表单（一对多内嵌）—— 放到二期。
- 不做「设计器产物 → 生成 `.vue` 文件」（产物是元数据，不是代码）。

---

## 2. 数据模型

### 2.1 新增实体

```
FormMeta
├─ Id                string(25) PK
├─ ModuleName        string(100)   -- 对应 ModuleStruct.Name（小写）
├─ Name              string(100)   -- 表单名，允许一个模块多表单（如「新增精简版」）
├─ IsDefault         bool          -- 默认表单
├─ LayoutMode        int           -- 1=栅格(默认) 2=单列 3=分组页签
├─ Cols              int           -- 每行列数 1/2/3/4/6/12
├─ Version           int           -- 自增，每次保存 +1
├─ Status            int           -- 0=草稿 1=已发布 2=已归档
├─ ExtJson           string(4000)  -- 预留：主题、间距、自定义 props
└─ (BaseEntity 审计 + Tenant_Id)

FormFieldMeta
├─ Id                string(25) PK
├─ FormMeta_Id       string(25)
├─ FieldName         string(100)   -- 对应 ModuleFieldStrut.Name
├─ GroupName         string(50)    -- 分组标题（默认「基础信息」）
├─ GroupOrder        int
├─ OrderVal          int
├─ ColSpan           int           -- 1..12
├─ Widget            string(50)    -- 控件键，空=按类型推断
├─ WidgetPropsJson   string(2000)  -- 控件属性（精度、占位符、最大长度…）
├─ Visible           bool          -- 静态可见（动态条件见 FormRuleMeta）
├─ Readonly          bool
├─ IsRequired        bool
└─ (Tenant_Id)

FormRuleMeta
├─ Id                string(25) PK
├─ FormMeta_Id       string(25)
├─ TargetField       string(100)
├─ Trigger           int           -- 0=初始化 1=字段变化 2=提交前
├─ SourceField       string(100)   -- 触发字段（Trigger=1 时必填）
├─ ConditionJson     string(2000)  -- {"op":"and","items":[{"field":"Days","cmp":">","value":3}]}
├─ ActionType        int           -- 0=显示 1=隐藏 2=只读 3=可编辑 4=必填 5=赋值
├─ ActionValue       string(500)
└─ (Tenant_Id)
```

### 2.2 与现有契约的关系

- `FormMeta` **不替代** `ModuleStruct`：`ModuleStruct` 仍是「字段事实」（有哪些字段、类型、关联），`FormMeta` 只是「展示覆盖」。渲染时 `FieldStruct ⊕ FormFieldMeta`，后者非空字段覆盖前者。
- 没有 `FormMeta` 记录时，`FormPageCore` 走现有算法（`FormPageCore.js:773-809`），**行为完全不变**。
- `FormMeta` 的字段必须校验存在于 `ModuleStruct.FieldInfoStruts` 中；设计器保存时做一致性校验，缺失字段自动丢弃并告警。

### 2.3 索引与约束

- `FormMeta(ModuleName, Name)` 唯一；`FormMeta(ModuleName, IsDefault)` 需应用层保证唯一（MySQL 部分索引不便表达）。
- `FormFieldMeta(FormMeta_Id, FieldName)` 唯一；`(FormMeta_Id, GroupOrder, OrderVal)` 普通索引用于取序。
- 映射：`Mapping/Metadata/FormMetaMapping.cs` 等派生 `BaseEntityMapping<T>`（`Database/BaseEntityMapping.cs:14`），字符串长度用 `[StringLength]` 显式声明，避免落成 `longtext`（`:136-139` 的规则）。
- 迁移命令（交用户执行，不生成文件）：
  ```
  dotnet ef migrations add Add_FormMeta --project src/api/FastFrame.Database --startup-project src/api/FastFrame.WebHost
  ```

---

## 3. 接口

### 3.1 元数据（运行态，所有登录用户可读）

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| GET | `/api/meta/forms?module=oaLeave` | 返回该模块已发布的表单列表（Id/Name/IsDefault/Version） |
| GET | `/api/meta/forms/{id}` | 返回完整 `FormMeta`（含字段与规则），带 `ETag` |
| GET | `/api/meta/forms/resolve?module=oaLeave&name=` | **运行态推荐**：返回「已合并的最终表单结构」，前端不再自己合并 |

`resolve` 返回结构（只增不改，可被旧前端忽略）：

```json
{
  "module": "oaLeave",
  "formId": "...",
  "version": 7,
  "layoutMode": 1,
  "cols": 2,
  "fields": [
    {
      "name": "Days", "dataType": "number", "widget": "money",
      "group": "请假信息", "order": 30, "colSpan": 6,
      "visible": true, "readonly": false, "required": true,
      "props": { "precision": 1, "min": 0 },
      "rules": [ { "trigger": 1, "sourceField": "LeaveCategory",
                   "condition": {"op":"eq","value":"sick"}, "action":"required" } ]
    }
  ]
}
```

### 3.2 设计器（需 `Design` 权限）

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| POST | `/api/studio/forms` | 新建表单（从模块自动生成初始字段） |
| PUT | `/api/studio/forms/{id}` | 保存（整体替换字段与规则，带 `If-Match: version` 乐观锁） |
| POST | `/api/studio/forms/{id}/publish` | 发布（Status=1，旧版本归档） |
| POST | `/api/studio/forms/{id}/rollback?to=6` | 回滚到指定版本 |
| POST | `/api/studio/forms/{id}/preview` | 返回 resolve 结果 + 生成的默认模型（不落库） |
| GET | `/api/studio/forms/{id}/diff?from=6&to=7` | 版本差异（用于确认发布） |

**乐观锁**：`FormMeta.Version` 参与 `If-Match`；不匹配返回 409，避免两人同时编辑互相覆盖。

**权限**：`FormMeta.Design` / `FormMeta.Publish`，通过现有 `[Permission]` + `PermissionGroup` 注册（`ApplicationInitialProvider.cs:72-121` 会自动发现）。

---

## 4. 前后端交互

### 4.1 运行态（现有页面零改动）

```
FormPageCore.init()
   │
   ├─1 getModuleStrut(name)                → 现有 /api/common/moduleStruts/{name}（保留）
   ├─2 getFormStruct(name)                 → 新增 /api/meta/forms/resolve（失败则 null）
   ├─3 fmtModelObjectItems(form_items)     → 若 formStruct 存在，按 formStruct.fields 覆盖顺序/跨度/控件
   └─4 渲染 FormPage.vue                    → 计算 formGroups 时优先用 formStruct.group
```

关键点：
- 第 2 步失败（404/超时/未发布）→ `formStruct = null`，走现有算法。**这是兼容与回退的开关**。
- `FormPageCore` 的公开方法名（`getModuleStrut`/`fmtModelObjectItems`/`formGroups` 等）**全部保留**，新增 `getFormStruct`/`applyFormStruct` 两个方法，子类可覆写。
- 字段合并交由后端做（`resolve` 端点），前端不实现合并逻辑，避免两端规则不一致。

### 4.2 设计器（独立页面）

```
/studio/form/:module          设计器宿主（新路由，仅 Studio 开启时注册）
┌────────────┬──────────────────────────┬──────────────┐
│ 字段面板    │ 画布（栅格预览）           │ 属性面板      │
│ 未放置字段  │ 分组卡片 + 字段占位       │ 控件/属性/规则 │
│ (拖拽源)    │ (放置目标，可排序)         │              │
└────────────┴──────────────────────────┴──────────────┘
底部工具条：预览 / 保存草稿 / 发布 / 版本历史 / 关闭
```

- 拖拽实现：不引入重型库，使用 HTML5 `draggable` + `dragover` 计算插入位置（现有项目已有 Vue 3 + Vuetify 4，避免新增依赖）。
- 画布渲染复用**同一个** `widgetRegistry`，保证「设计态所见 = 运行态所得」。
- 保存前做本地校验：字段必填性冲突、规则引用不存在的字段、`colSpan` 超出 `cols`。
- 版本历史对话框：展示 `Version`/操作人/时间/差异摘要，可回滚。

### 4.3 与控件注册表的关系

设计器的「控件下拉」直接读 `widgetRegistry.list()`（G-03）。因此 **G-03 必须先于本设计器落地**，否则控件清单无处可取。

---

## 5. 分阶段实施计划

| 阶段 | 内容 | 交付 | 预估 | 依赖 |
| --- | --- | --- | --- | --- |
| F1 | 元数据与接口：`FormMeta/FormFieldMeta/FormRuleMeta` 实体 + 映射 + `resolve` 端点 + 版本与 ETag | 后端可返回合并结构；前端未接入 | 3–4 人日 | G-01/G-02 |
| F2 | 运行态接入：`FormPageCore.getFormStruct` + 合并渲染 + 失败回退 | 用「手工造数据」验证一条表单生效；现有页面不变 | 3–4 人日 | F1, G-03 |
| F3 | 设计器骨架：字段面板 + 栅格画布 + 顺序/分组/跨度编辑 + 保存 | 可完成「调整顺序与分组」并发布 | 4–6 人日 | F2 |
| F4 | 控件与属性：控件选择、`WidgetProps` 编辑、预览 | 可指定 `money`/`rich`/`dict` 等控件 | 2–3 人日 | F3 |
| F5 | 联动规则：规则编辑器（条件构建器）+ 前后端执行 | 支持「选择某类别 → 某字段必填」 | 3–4 人日 | F3, G-04 |
| F6 | 版本与回滚、差异对比、多表单（默认表单切换） | 可回滚 | 2–3 人日 | F3 |
| 合计 | | | 17–24 人日 | |

> 与 `gap-list.md` G-19 的 12–18 人日差异：G-19 只计「设计器本体」，此处含运行态接入与规则引擎联动。

---

## 6. 风险与对策

| 风险 | 等级 | 影响 | 对策 |
| --- | --- | --- | --- |
| 设计态与运行态渲染不一致 | 高 | 「设计器不可信」，用户弃用 | 强制复用同一 `widgetRegistry` 与同一 `formGroups` 计算函数；F2 阶段用截图对比做基线 |
| 字段被删除/改名的元数据悬空 | 中 | 渲染报错或字段丢失 | 保存时校验 + 运行态 `resolve` 时丢弃未知字段并返回 `warnings`；不抛异常 |
| 老页面覆写了 `fmtModelObjectItems` | 中 | 设计器配置被页面代码覆盖 | 明确优先级：**页面代码覆写 > 设计器配置 > 自动布局**；在设计器 UI 上提示「该页面有代码覆写」 |
| 规则执行顺序不确定 | 中 | 联动结果抖动 | 规则按 `(Trigger, OrderVal)` 稳定排序；同一字段同类型动作「后者覆盖前者」并给冲突提示 |
| 版本膨胀 | 低 | 表增长 | 只保留最近 20 个版本，更早归档（Status=2）；不做物理删除 |
| 迁移风险 | 中 | 新表上线 | 新表与现有表无外键耦合，可独立迁移；回退只需停用 Studio 开关（不删表） |

---

## 7. 验收清单

1. 未发布任何 `FormMeta` 时，`OaLeave` 表单渲染结果与改动前逐字段一致（截图对比）。
2. 发布一个「调换两个字段顺序 + 改一个控件为 `money`」的表单，刷新后生效，`ETag` 变化。
3. 删除该 `FormMeta`（或关闭开关）后，页面恢复自动布局。
4. 两人同时编辑同一表单，第二次保存返回 409 且不覆盖。
5. 规则「`LeaveCategory == sick` 时 `Days` 必填」在前端生效，且直接 POST 绕过前端时**服务端也拦截**（依赖 G-04）。
