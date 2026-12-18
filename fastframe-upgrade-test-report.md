# FastFrame 技术栈升级最终补丁（修复版）回归测试报告

- 补丁：`final-upgrade.patch`，**957,708 字节，121 个文件**
- SHA256：`cf1522e739b76cc20aa913292715b72a03690d579a1c95e7bea33d3b49cb0715`（已校验，与开发提供值一致）
- 基线：`acb2db2c3002035786a1fda123865bfdda7043fc`
- 测试日期：2026-12-18（Asia/Shanghai）
- 约束：未修改被验证代码、未 push、未建 PR、未运行 `dotnet ef`、未执行 DDL

## 0. 结论

**通过。**

上一轮阻断验收的三项缺陷均已修复并复现验证：

| 上轮缺陷 | 本轮复核结果 |
| --- | --- |
| 权限表格被裁剪 | **已修复**：`.v-tabs-window` 高度 450/482px，模块视图与菜单视图表格完整可见 |
| 带树列表页表格下移 | **已修复**：`/user/list` 表格 `y=141`（视口内），树列与表格并排 |
| `context is not defined` | **已修复**：无匹配输入组件时不再抛 `ReferenceError`，页面无异常 |

构建、lint、MSTest 全部通过，且 MSTest 与基线逐项一致（17 例 / 8 通过 / 9 失败，无新增失败）。残留仅为既有历史和性能类告警，不阻断验收。

---

## 1. 环境与版本

| 项目 | 版本 |
| --- | --- |
| OS | Debian GNU/Linux 13 (trixie), x86_64 |
| .NET SDK / Runtime | **11.0.101** / 11.0.1 |
| EF Core | Microsoft.EntityFrameworkCore **10.0.12** |
| MySQL Provider | **MySql.EntityFrameworkCore 10.0.12**（Oracle） |
| Node.js / npm | v22.23.4 / 10.9.9 |
| Vue / Vuetify | **3.5.47 / 4.4.1** |
| Vue Router / Vuex | 4.6.5 / 4.1.0 |
| Vite / plugin-vue | **8.4.4 / 6.1.1** |
| ESLint / eslint-plugin-vue | 8.57.1 / 9.33.0 |
| 浏览器 | Chrome headless / CDP，1440×900 |

---

## 2. 补丁应用与范围校验

| 检查 | 结果 |
| --- | --- |
| 干净基线 | 从 `acb2db2` 创建 `verify/final-recheck`，工作区干净 |
| SHA256 | **匹配** `cf1522e7...cb0715` |
| `git apply --check` | **成功（exit 0）** |
| `git apply` | **成功**，仅 43 行空白字符提示 |
| 变更规模 | 121 文件（112 修改 / 7 新增 / 3 删除） |
| `Migrations/**` | **无变更**（既有 3 个迁移文件未动） |
| `bin/obj/node_modules/dist` | **无变更** |
| `public/libs`、`wwwroot/lib` | **无变更** |
| 口令 / RSA 私钥复制 | **未发现**；`privateKey.key`、`publicKey.key`、`src/linux.txt` 未被补丁触及 |

新增 7 项：`global.json`、`.npmrc`、`index.html`、`vite.config.js`、`ScrollArea.vue`、`utils/render.js`、`styles/vuetify2-compat.css`。

---

## 3. 后端验证

| 步骤 | 结果 |
| --- | --- |
| `dotnet restore src/api/FastFrame.sln` | **成功** |
| `dotnet build -c Debug` | **成功，0 警告 / 0 错误** |
| `dotnet build -c Release` | **成功，0 警告 / 0 错误** |
| `dotnet test -c Debug --no-build` | **17 例 / 8 通过 / 9 失败 / 3.53 s** |

与基线对比（隔离复跑的 `acb2db2` 基线：17/8/9）：

| 用例 | 本轮 | 基线 |
| --- | --- | --- |
| 8 个通过用例（`Test`、`Test_NewId`×2、`Test_NewId2`、`Test_NewLongId2`、`Test_GetTypeName`、`Test_EachLoopChild`、`Test_SelectLoopChild`） | 通过 | 通过 |
| `TestCRUD`×4、`TestRegist`×2 | 失败 | 失败 |
| `Test_NewLongId` | 失败（实际 1000000） | 失败 |
| `Test_GetClassSummary` | 失败（实际空） | 失败 |
| `Test_VerificationPassword` | 失败（`TargetParameterCountException`） | 失败 |

- 失败用例名称、数量、结果与基线 **完全一致**，无新增失败。
- `TestCRUD`/`TestRegist` 的实际原因是测试宿主未注册 `IOptionsMonitor<IdentityConfig>`，与基线相同。

---

## 4. 前端验证

| 步骤 | 结果 |
| --- | --- |
| `npm install` | **成功**，264 packages |
| `npm run build` | **成功**，1529 modules，1.66 s |
| `npm run lint` | **成功**，exit 0，0 错误 |
| `npm run dev` | 成功，Vite 8.4.4，`:8081` |
| `GET /login` | **HTTP 200** |
| 登录页 1440×900 居中 | **通过**：卡片 `left=493.33, top=196, w=453.33, h=508`，中心偏差 `dx=0, dy=0` |

---

## 5. 三项修复重点复核

> 页面数据使用临时 mock 服务（`127.0.0.1:62431`，经 Vite 代理）提供身份、权限、模块与列表数据；仅用于让页面进入可渲染状态，不代表真实接口联调。角色权限组件使用真实 `RolePermission.vue` 挂载（VApp/VMain + 本地 store）验证。

### 5.1 角色权限表格不再裁剪 — 通过

修复方式：`v-tabs-window` 移出 `v-tabs`，并与 `v-tabs` 通过 `v-model="tab"` 联动（`RolePermission.vue`，`tab: 0`）。

实测（1440×900）：

| 项目 | 模块视图 | 菜单视图 |
| --- | --- | --- |
| `.v-tabs-window` 尺寸 | **1376×450** | **1376×482** |
| `.v-table__wrapper` 尺寸 | **1376×450** | **773×450** |
| `.v-data-table__wrapper` 数量 | 0 | 0 |
| 控制台告警 / 异常 | 无 | 无 |

截图确认“模块视图 / 菜单视图”下方表格完整显示，包含表头与权限复选框/权限文本，无裁剪。

### 5.2 带树列表页树表并排 — 通过

修复方式：`ListPage.vue` 移除 `v-divider vertical`，改为表格列 `tree-split` 的 `border-left`；`MenuView.vue` 同样改为 `border-left`。

`/user/list` 实测（1440×900）：

| 元素 | 位置/尺寸 | 结论 |
| --- | --- | --- |
| 树列（`v-col--cols-2`） | `x=228, y=141, w=177, h=768` | 左侧 |
| 表格列 | `x=429, y=141, w=983, h=768` | 右侧 |
| 表格（`.v-table__wrapper`） | `x=435, y=141, w=977, h=705` | **在首屏视口内** |
| `.v-row` 高度 / 换行 | `800px` / `wrap`（不再因分隔线换行） | 正常 |

截图确认树与表格左右并排，表格数据行首屏可见。`/notifyCenter` 表格同样位于 `y=141`，渲染正常。

### 5.3 无匹配输入组件不再抛 ReferenceError — 通过

修复方式：`Inputs/index.js` 已移除对 `context` 的引用（源码中 `context` 命中数为 0）。

复核方式：挂载真实输入组件工厂，`Name="WeirdField"`、`Type="UnknownType"`（无法匹配任何输入组件），渲染结果：

- 控制台异常：**0**
- Vue 告警：**0**
- 页面未崩溃，组件安全渲染为空

上一轮同一场景在 `Inputs/index.js:449` 抛 `ReferenceError: context is not defined`，本轮已消失，修复有效。

---

## 6. 控制台告警与未解析组件

- **未发现** `Failed to resolve component` / 未解析组件告警。
- 权限组件挂载、登录页：**0 告警 / 0 异常**。
- 列表页仍存在 Vue 3 性能类告警（非阻断）：
  - `Vue received a Component that was made a reactive object`
  - `Non-function value encountered for default slot`（表格操作按钮）
- 基线既有的 `未找到页面组件: TeeView.vue` 未在本轮修复范围内（`router/areas/basis.js` 引用了不存在的页面，基线同样缺失）。

---

## 7. 迁移完整性静态扫描

扫描范围：`src/admin/vue-admin/src`；代码生成器 `Add.vue`/`List.vue`；排除 `node_modules`、`dist`、`bin`、`obj`。

| 检查项 | 命中 | 判定 |
| --- | --- | --- |
| `v-list-item-action` | 0 | 通过 |
| `v-list-item-icon` | 0 | 通过 |
| `v-list-item-avatar` | 0 | 通过 |
| `v-list-item-content` | 0 | 通过 |
| `v-list-item-group` | 0 | 通过 |
| `v-data-table__wrapper` | 0 | 通过 |
| `theme--light` / `theme--dark`（非 `v-theme--`） | 0 | 通过 |
| `new Vue(` / `slot-scope` / `beforeDestroy` | 0 | 通过 |
| `require.context` / `process.env.VUE_APP` / `Vue.prototype` / `vuetify-loader` | 0 | 通过 |
| `align-center` / `justify-center` / `fill-height` | 10 / 13 / 2 | **合理保留**：由 `vuetify2-compat.css` 属性选择器兜底，登录页居中已验证 |
| `Pomelo` / `UseMySql(` / `ServerVersion.Parse` | 0 | 通过 |
| 新 Provider 使用点 | 3 | `Program.cs:157`、`BaseServiceTest.cs:30` 的 `UseMySQL(...)`，`FastFrame.Database.csproj:25` 的 `MySql.EntityFrameworkCore 10.0.12` |

---

## 8. 代码生成器抽样（OaLeave）

在 `/tmp/cg3` 完整临时副本中执行（未覆盖仓库文件，已删除副本内私钥/口令文件）：

1. 删除既有 OaLeave 生成物后运行生成器，成功生成 6 个文件（Dto、Service、Controller、Mapping、List.vue、Add.vue）。
2. 后端生成物：临时副本 `dotnet restore + build Debug` **成功，0 警告 / 0 错误**。
3. 前端生成物：`eslint` **exit 0**；`npm run build` **成功**（1529 modules）。

生成器为交互式程序，生成完成后回到输入循环，本次用 `timeout` 结束，属预期行为。

---

## 9. 未覆盖项

1. **无 MySQL / Redis**：`TestCRUD`/`TestRegist` 在 DI 阶段失败，未验证 Oracle MySQL Provider 的连接、SQL 翻译、事务、分页、JSON、DateTime 等运行期行为。
2. **无真实后端联调**：页面渲染使用临时 mock 接口；真实登录、CRUD、工作流、OA 业务未验证。
3. **未执行 EF 迁移**：未运行 `dotnet ef`、未执行 DDL、未交付 SQL。
4. **未逐页视觉验收**：覆盖登录、菜单、用户列表、通知页、权限组件；其他页面未做截图比对。
5. **权限组件验证方式**：使用真实组件挂载而非完整角色弹窗（完整表单依赖真实后端数据），缺陷结构一致，但仍建议真实环境做一次弹窗验收。
6. **未跑 Release 测试**：MSTest 仅 Debug（Debug/Release 构建均通过）。
7. **未验证浏览器兼容性**：仅本机 Chrome。

---

## 10. 遗留问题与风险

| 级别 | 问题 | 影响 / 建议 |
| --- | --- | --- |
| 低 | Vue 3 性能类告警（reactive component / non-function slot） | 建议用 `markRaw`、函数插槽优化，非阻断 |
| 低 | `TeeView.vue` 缺失（基线既有） | 该路由回退 405，补页面或删除路由项 |
| 低 | `axios@0.19.2` 等旧依赖弃用/安全告警 | 建议后续单独升级 |
| 低 | 仓库仍跟踪 `privateKey.key`、`publicKey.key`、`src/linux.txt` | 安全风险；建议移除并轮换（本次未复制、未外传） |
| 中 | Oracle Provider 与 Pomelo 行为差异未做真实数据库验证 | 上线前需在真实 MySQL 上跑核心业务回归 |

---

## 11. 判定

- 补丁可在干净基线 `acb2db2` 无冲突应用，范围符合约束。
- 后端 Debug/Release 0 警告 0 错误；MSTest 17/8/9，与基线完全一致，无新增失败。
- 前端 install/build/lint 通过；`/login` 200 且 1440×900 精确居中。
- 三项缺陷均修复并通过量化复验：权限表格完整可见、树表并排且表格在视口内、无 `context` ReferenceError。
- 静态残留清零，代码生成器产物可编译/构建。

**最终结论：通过。** 剩余为低风险告警与无数据库环境的未覆盖项，建议上线前补真实 MySQL/Redis 业务回归。

---

## 附录：关键命令

```bash
sha256sum final-upgrade.patch
git apply --check final-upgrade.patch && git apply final-upgrade.patch

dotnet restore src/api/FastFrame.sln
dotnet build src/api/FastFrame.sln -c Debug --no-restore
dotnet build src/api/FastFrame.sln -c Release --no-restore
dotnet test src/api/FastFrame.Test/FastFrame.Test.csproj -c Debug --no-build

cd src/admin/vue-admin
npm install --no-audit --no-fund
npm run build
npm run lint
npm run dev            # http://localhost:8081

# CDP 几何测量（1440×900）
# 登录卡片 dx=0, dy=0
# /user/list 表格 y=141；树列 x=228 w=177；表格列 x=429 w=983
# .v-tabs-window 高 450（模块视图）/ 482（菜单视图）

# 代码生成器（临时副本）
printf 'OaLeave\n' | timeout 20 dotnet FastFrame.CodeGenerate.dll
```
