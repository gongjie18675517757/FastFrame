# 详细设计：流程设计器重构与流程运行时增强

> 状态：设计稿，不实现。依赖 `gap-list.md` 的 G-21，复用 `designs/form-designer.md` 的版本/发布机制。
> 定位：把当前「树形节点列表 + 属性面板」升级为「画布式设计 + 显式连线 + 网关语义」，并在**不破坏在途实例**的前提下补齐并行、加签/转办、驳回到指定节点。

---

## 1. 现状基线（必须保留的资产）

| 组件 | 位置 | 现状 |
| --- | --- | --- |
| 流程定义 | `src/api/FastFrame.Entity/Flow/WorkFlow.cs:11-46` | 有 `Version`、`BeModule`、`Enabled`、`Remarks` |
| 节点 | `Entity/Flow/FlowNode.cs:9-60` | 树结构（`Super_Id`）、`OrderVal`、`Weight`、`IsDefault`、`CheckEnum`（多人审批方式）、`VoteScale`（投票比例） |
| 条件 | `Entity/Flow/FlowNodeCond.cs:8-53` | `GroupIndex` 条件组、`CompareEnum`、`ValueEnum`、`Value_Id`/`ValueText` |
| 审批人 | `FlowNodeChecker` / `FlowStepChecker` / `FlowNextChecker` | 节点配置审批人 → 实例化为步骤审批人 |
| 实例与步骤 | `FlowInstance` / `FlowStep` | `CurrNode_Id`、`IsFinished`、`Operater_Id` |
| 事件 | `Entity/Flow/FlowNodeEvent.cs:8-39` | 触发时机 / 通知方式 / 通知目标 |
| 运行时 | `Application/Flow/WorkFlow/WorkFlowCenterService.cs:112-…` | 加分布式锁（`:132`）、每次流转重算未完成步骤（`:154-161`）、批量（`:72-107`） |
| 设计器 | `src/admin/vue-admin/src/views/Flow/Design/FlowDesign.vue`（635 行） | 纵向节点列表、缩放、上移/下移、增删节点；四个属性面板（Attrs/Checker/Cond/Event） |
| 前端按钮 | `components/Page/handleFlow.js` + `makeButtons` | 按 `HaveCheck` 在表单/列表/单元格三处渲染审批按钮 |

**结论**：运行时（锁、重算步骤、批量、事件）和数据模型**大部分可复用**；缺的是「显式连线 + 网关 + 操作语义」。因此重构策略是**增量 + 双读**，不是重写。

---

## 2. 目标与非目标

### 2.1 目标

| 编号 | 目标 | 可验收标准 |
| --- | --- | --- |
| O1 | 画布式设计：节点拖拽定位、连线、分支可视化 | 现有 `OaLeave` 流程在画布上正确渲染，保存后运行结果不变 |
| O2 | 显式网关：并行分支（split/join）、排他分支（条件） | 可设计「部门经理 + 财务并行会签，全部通过才继续」 |
| O3 | 驳回到指定节点（而非只回退到上一节点） | 审批人可选目标节点并填写意见 |
| O4 | 加签 / 转办 / 委托 | 审批人可临时增加审批人或转交 |
| O5 | 版本演进不影响在途实例 | 发布 v2 后，v1 的在途实例仍按 v1 定义流转完毕 |
| O6 | 设计器与运行时共享同一份定义 | 设计器保存 = 运行时读取，无双写 |

### 2.2 非目标

- 不做 BPMN 2.0 兼容（不引入 BPMN 建模器与 XML 交换）。
- 不做「子流程调用」「定时边界事件」「补偿事务」。
- 不做可视化流程仿真（只做静态校验 + 单实例试跑）。

---

## 3. 数据模型

### 3.1 兼容策略（核心）

`FlowNode` 现有树结构（`Super_Id`）继续保留并**继续维护**，因为：
1. 旧版本流程定义（已发布）只有树结构；
2. 在途实例只认节点 Id，不认连线；
3. 迁移期允许「同一流程既有树又有连线」，运行时按 `WorkFlow.SchemaVersion` 选择解释方式。

```
WorkFlow
+ SchemaVersion  int   -- 1=树结构(旧) 2=连线图(新)
+ LayoutJson     string(4000) -- 画布节点坐标/缩放（仅设计态）
```

### 3.2 新增/扩展字段

```
FlowNode
+ NodeType        int      -- 1=开始 2=审批 3=条件分支 4=并行分支 5=并行汇聚 6=结束
+ GatewayConfigJson string(1000) -- 并行策略（全通过/任一通过/按比例）
+ RejectStrategy  int      -- 0=回上一节点 1=回开始 2=可指定
（保留 Super_Id / OrderVal / Weight / IsDefault / CheckEnum / VoteScale 全部不变）

FlowNodeLink（新）
├─ Id           string(25) PK
├─ WorkFlow_Id  string(25)
├─ FromNode_Id  string(25)
├─ ToNode_Id    string(25)
├─ CondJson     string(2000) -- 连线级条件（替代/补充 FlowNodeCond）
├─ OrderVal     int
└─ (Tenant_Id)

FlowTaskOperation（新，加签/转办/委托留痕）
├─ Id            string(25) PK
├─ FlowInstance_Id string(25)
├─ FlowStep_Id   string(25)
├─ OpType        int   -- 1=加签 2=转办 3=委托 4=驳回指定 5=撤回
├─ From_User_Id  string(25)
├─ To_User_Id    string(25)
├─ Reason        string(500)
├─ OperateTime   DateTime
└─ (Tenant_Id)
```

### 3.3 为什么连线条件不直接改 `FlowNodeCond`

`FlowNodeCond` 挂在**节点**上（`FlowNode_Id`），语义是「进入该节点需要满足的条件」。并行场景下，条件应挂在**边**上（从 A 到 B 与从 A 到 C 的条件不同）。若强行复用，会导致「一个节点多入边时条件混淆」。

方案：**边条件优先，节点条件降级兼容**。
- `FlowNodeLink.CondJson` 非空 → 用边条件；
- 为空 → 回退读该 `ToNode_Id` 的 `FlowNodeCond`（旧行为）；
- 旧流程（`SchemaVersion=1`）完全走旧路径。

### 3.4 迁移命令（交用户执行）

```
dotnet ef migrations add Add_FlowLink_And_NodeType --project src/api/FastFrame.Database --startup-project src/api/FastFrame.WebHost
```
`SchemaVersion` 默认 `1`，所有存量流程不受影响；只有在新设计器里「升级为连线图」并发布后，才置 `2`。

---

## 4. 接口

### 4.1 定义（设计器）

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| GET | `/api/studio/workflows/{id}` | 返回节点 + 连线 + 布局 + `SchemaVersion` |
| PUT | `/api/studio/workflows/{id}` | 保存（整体替换节点/连线/布局，`If-Match: version`） |
| POST | `/api/studio/workflows/{id}/validate` | 静态校验：连通性、孤立节点、无出口、并行 split 无 join、条件覆盖不全 |
| POST | `/api/studio/workflows/{id}/publish` | 发布新版本（旧版本留存，在途实例继续用旧版本） |
| POST | `/api/studio/workflows/{id}/upgrade-schema` | 树结构 → 连线图迁移（生成默认连线，人工确认后保存） |

静态校验规则（必须）：
1. 恰好一个开始节点、至少一个结束节点；
2. 所有节点从开始可达；
3. 并行 split 必须有对应 join（同一 `GatewayPairId` 语义用 `GatewayConfigJson` 表达）；
4. 审批节点必须有审批人（`FlowNodeChecker` 非空）；
5. 条件分支的默认分支唯一（复用 `IsDefault`）。

### 4.2 运行时（新增操作）

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| POST | `/api/workflow/operate` | **现有**：通过/驳回（`FlowOperateInput`），保持兼容 |
| POST | `/api/workflow/reject-to` | 驳回到指定节点（`{ billId, targetNodeId, reason }`） |
| POST | `/api/workflow/add-sign` | 加签（前加签/后加签） |
| POST | `/api/workflow/transfer` | 转办 |
| POST | `/api/workflow/revoke` | 撤回（发起人在首节点未处理前） |
| GET | `/api/workflow/instance/{billId}/graph` | 返回实例走过的路径（节点状态 + 连线状态），供前端画布高亮 |

### 4.3 与现有契约的关系

- `FlowOperateInput`（`Application/Flow/Dto/FlowOperateInput.cs`）不变；新操作是**新增端点**，不是改签名。
- `IHaveCheckModel`（`CheckerIds`/`StepList`）回填逻辑（`BaseService.cs:42-47`、`:83-98`）不变。
- 前端 `makeButtons`（`components/Page/handleFlow.js`）保留；新操作以「更多」菜单项追加。

---

## 5. 前后端交互

### 5.1 设计器画布

```
┌───────────────────────────────────────────────────────────────┐
│ 工具条：开始 / 审批 / 条件 / 并行 / 结束 | 缩放 | 校验 | 保存 | 发布 │
├──────────────┬────────────────────────────────────────────────┤
│ 节点面板(可选)│  画布（SVG 连线层 + DOM 节点层）                 │
│              │  ┌────┐    ┌────┐    ┌────┐                    │
│              │  │开始│───►│审批│───►│条件│──┬──►┌────┐         │
│              │  └────┘    └────┘    └────┘  └──►┌────┐         │
├──────────────┴────────────────────────────────────────────────┤
│ 属性面板（选中节点/连线时切换）：审批人 | 条件 | 事件 | 网关策略   │
└───────────────────────────────────────────────────────────────┘
```

技术选择（**明确**）：
- **不用** `@logicflow/core`。理由：当前它只在演示页 `views/About.vue:31-43` 使用，未参与流程设计；引入它会带来节点/边模型与现有 `FlowNode` 的双向映射成本，且 `SchemaVersion=1` 的树结构无法表达。
- 采用 **SVG 连线 + 绝对定位 DOM 节点**自绘：连线用 `<path>` + 贝塞尔曲线，节点用现有 `FlowNode.vue` 的卡片样式改造为可拖拽。这与现有 `FlowDesign.vue:44-60` 的 transform 缩放机制兼容。
- 坐标存 `WorkFlow.LayoutJson`（`{nodeId: {x,y}}`），与业务模型解耦，避免污染 `FlowNode`。

### 5.2 运行时与前端

```
表单页/列表页 → makeButtons(selection, mode, moduleName)
                     │
                     ├─ 现有：通过/驳回 → POST /api/workflow/operate
                     └─ 新增：更多 → 驳回指定/加签/转办/撤回 → 对应端点
审批中心（WorkFlowCenter）→ 实例详情 → GET /api/workflow/instance/{billId}/graph
                                        → 画布只读渲染 + 状态高亮
```

`graph` 返回结构：

```json
{
  "instanceId": "...", "status": 1, "currNodeId": "n3",
  "nodes": [ { "id": "n1", "title": "开始", "type": 1, "state": "done" },
             { "id": "n3", "title": "部门经理", "type": 2, "state": "running" } ],
  "links": [ { "from": "n1", "to": "n2", "state": "done" } ],
  "steps": [ { "nodeId": "n3", "checkers": ["u1","u2"], "finished": false } ]
}
```

---

## 6. 分阶段实施计划

| 阶段 | 内容 | 交付 | 预估 | 依赖 |
| --- | --- | --- | --- | --- |
| W1 | 数据模型：`SchemaVersion`/`NodeType`/`LayoutJson`/`FlowNodeLink`/`FlowTaskOperation`（实体+映射），运行时保持旧路径 | 无行为变化，仅结构就绪 | 2–3 人日 | 无 |
| W2 | 画布设计器（读旧树 → 渲染 → 编辑坐标/连线 → 保存），`SchemaVersion` 仍为 1 | 可视化编辑但不改变执行语义 | 5–7 人日 | W1 |
| W3 | 连线图运行时：`SchemaVersion=2` 的解释器（条件走边、并行 split/join） | 新流程可用并行 | 4–6 人日 | W2 |
| W4 | 操作增强：驳回到指定 / 加签 / 转办 / 撤回 + `FlowTaskOperation` 留痕 | 审批操作完备 | 3–4 人日 | W2 |
| W5 | 静态校验 + 版本发布/升级向导（树→图） | 可安全发布 | 2–3 人日 | W3 |
| W6 | 实例路径图（只读画布 + 状态高亮） | 审批可追溯 | 2–3 人日 | W3 |
| 合计 | | | 18–26 人日 | |

> 与 `gap-list.md` G-21 的 15–22 人日差异：此处含实例路径图与升级向导。

---

## 7. 风险与对策

| 风险 | 等级 | 影响 | 对策 |
| --- | --- | --- | --- |
| **在途实例被新定义影响** | 高 | 审批卡死或走错分支 | `FlowInstance` 必须绑定**发布版本号**；运行时按实例版本取定义（当前实现需核对是否已存版本，若未存则本阶段必须补 `FlowInstance.WorkFlowVersion`） |
| 两套解释器（树 / 图）长期并存 | 高 | 维护成本翻倍、行为不一致 | 设定退出条件：所有生产流程升级为 `SchemaVersion=2` 后，W7 阶段移除树解释器；迁移期用同一批单元测试覆盖两条路径的关键分支 |
| 并行汇聚的死锁（部分分支永不完成） | 高 | 单据永久卡住 | 汇聚策略显式配置（全通过/任一通过/按比例）；提供「管理员工单强制推进」运维端点；`FlowStep` 增加超时提醒（复用 `FlowNodeEvent` 通知） |
| 加签后审批人集合变化导致重复审批 | 中 | 重复通过 | `FlowStepChecker` 加唯一约束（`FlowStep_Id + User_Id`）；加签写入 `FlowTaskOperation` 并重算未完成 checkers |
| 画布自绘的交互成本 | 中 | 拖拽/连线体验差 | 先做「坐标 + 直线/折线」最小交互，连线端点吸附节点边框；不做自动布局算法 |
| 与评审 P1-13（流转无事务）叠加 | 高 | 驳回中途失败导致状态不一致 | 本重构必须同时把「实例+步骤+单据状态」放进同一事务（评审已列为 P1），否则并行场景放大问题 |
| 前端 `makeButtons` 与权限键 | 低 | 新按钮无权限控制 | 新端点全部加 `[Permission]`，并在 `ApplicationInitialProvider` 的权限注册中自动发现 |

---

## 8. 验收清单

1. 存量 `OaLeave` 流程（`SchemaVersion=1`）在重构后行为完全一致（同一单据走完通过/驳回全流程）。
2. 用画布新建「审批 → 并行(财务,法务) → 汇聚 → 结束」流程，两个并行节点都通过后进入汇聚。
3. 并行节点之一驳回，单据状态正确回退，另一分支步骤被正确清理。
4. 发布 v2 后，v1 的在途实例仍按 v1 走完（版本绑定验证）。
5. 加签一人后，原审批人与加签人各审一次即通过，`FlowTaskOperation` 有留痕。
6. 实例路径图正确高亮已走/当前/未走节点。
