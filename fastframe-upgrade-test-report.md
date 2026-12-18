# FastFrame 技术栈升级最终补丁（更新版）回归测试报告

- 补丁：`final-upgrade.patch`，**956,194 字节，121 个文件**
- SHA256：`db1ce98fc317f1743918f5c5b06b2f3582b7cf16c9abf5ddc49e2d13c0707daa`（已校验，与开发提供值一致）
- 基线：`acb2db2c3002035786a1fda123865bfdda7043fc`
- 测试日期：2026-12-18（Asia/Shanghai）
- 测试类型：独立回归验证（未修改被验证代码、未 push、未建 PR、未运行 `dotnet ef`、未执行 DDL）

## 0. 结论

**不通过。**

构建、lint、MSTest 均与基线一致且无新增失败；但本轮要求重点验收的“列表、消息、权限表格页面布局正常”**未满足**，存在两项可复现的布局缺陷：

1. **权限表格内容被裁剪**：`RolePermission.vue` 把 `v-tabs-window` 嵌在固定高度 `35px` 的 `v-tabs` 内，权限表格实际高度仅 35px，页面视觉上为空白。
2. **带树列表页表格被挤到树下方**：`ListPage.vue` 在 `v-row` 中放置 `v-divider vertical`，Vuetify 4 的 `v-row` 为 `flex-wrap: wrap`，2+10 栏加分隔线超过 100% 导致换行；1440×900 下表格起始 y=900（视口外），树区域留下大块空白。

另发现 1 个代码级缺陷：`src/components/Inputs/index.js:449` 在移除 `render(h, context)` 后仍引用未定义的 `context`，当字段无法匹配输入组件时会抛 `ReferenceError`。

---

## 1. 环境与版本

| 项目 | 版本 |
| --- | --- |
| 操作系统 | Debian GNU/Linux 13 (trixie), x86_64 |
| .NET SDK | **11.0.101**（dotnet-install `--channel 11.0`） |
| .NET Runtime | 11.0.1（NETCore / AspNetCore） |
| EF Core | Microsoft.EntityFrameworkCore **10.0.12** |
| MySQL Provider | **MySql.EntityFrameworkCore 10.0.12**（Oracle） |
| Node.js / npm | v22.23.4 / 10.9.9 |
| Vue / Vuetify | **3.5.47 / 4.4.1** |
| Vue Router / Vuex | 4.6.5 / 4.1.0 |
| Vite / plugin-vue | **8.4.4 / 6.1.1** |
| ESLint / eslint-plugin-vue | 8.57.1 / 9.33.0 |
| 浏览器 | Chrome（headless / CDP，1440×900） |

---

## 2. 补丁应用与范围校验

| 检查 | 结果 |
| --- | --- |
| 干净基线 | `verify/upgrade-recheck` 从 `acb2db2` 创建，工作区干净 |
| SHA256 | **匹配** `db1ce98f...707daa` |
| `git apply --check` | **成功（exit 0）**，无冲突 |
| `git apply` | **成功**，仅 43 行空白字符提示 |
| 变更规模 | 121 文件，112 修改 / 7 新增 / 3 删除 |
| `Migrations/**` | **无变更**，既有 3 个迁移文件状态未变 |
| `bin/obj/node_modules/dist` | **无变更** |
| `public/libs`、`wwwroot/lib` | **无变更** |
| 口令 / RSA 私钥复制 | **未发现**；`privateKey.key`、`publicKey.key`、`src/linux.txt` 未被补丁触及 |

新增 7 项：`global.json`、`.npmrc`、`index.html`、`vite.config.js`、`ScrollArea.vue`、`utils/render.js`、`styles/vuetify2-compat.css`。

---

## 3. 后端验证

| 步骤 | 结果 |
| --- | --- |
| `dotnet restore src/api/FastFrame.sln` | **成功**（8 个项目） |
| `dotnet build -c Debug` | **成功，0 警告 / 0 错误** |
| `dotnet build -c Release` | **成功，0 警告 / 0 错误** |
| `dotnet test -c Debug --no-build` | **17 例 / 8 通过 / 9 失败 / 2.83 s** |

与基线逐项对比（含上一版补丁与 `acb2db2` 隔离复跑结果）：

| 用例 | 本次结果 | 基线 | 判定 |
| --- | --- | --- | --- |
| `Test`(test1)、`Test_EachLoopChild`、`Test_GetTypeName`、`Test_NewId`×2、`Test_NewId2`、`Test_NewLongId2`、`Test_SelectLoopChild` | 通过（8） | 通过 | 一致 |
| `TestCRUD`（4 例） | 失败 | 失败 | 一致 |
| `TestRegist`（2 例） | 失败 | 失败 | 一致 |
| `Test_NewLongId` | 失败（期望随机值，实际 1000000） | 失败 | 一致 |
| `Test_GetClassSummary` | 失败（期望“表外键信息”，实际空） | 失败 | 一致 |
| `Test_VerificationPassword` | 失败（`TargetParameterCountException`） | 失败 | 一致 |

失败原因：`TestCRUD`/`TestRegist` 均为测试宿主未注册 `IOptionsMonitor<IdentityConfig>`（在数据库连接前失败），与基线完全相同；`Test_NewLongId`、`Test_GetClassSummary`、`Test_VerificationPassword` 为历史缺陷。

**结论：无基线之外的新失败。**

---

## 4. 前端验证

| 步骤 | 结果 |
| --- | --- |
| `npm install` | **成功**，264 packages |
| `npm run build` | **成功**，1528 modules，1.44 s |
| `npm run lint` | **成功**，exit 0，0 错误 |
| `npm run dev` | 成功，Vite 8.4.4，`http://localhost:8081` |
| `GET /login` | **HTTP 200** |
| 登录页 1440×900 居中 | **通过**：卡片 `left=493.33, top=196, w=453.33, h=508`，中心偏差 `dx=0, dy=0` |

登录页居中由新增的 `src/styles/vuetify2-compat.css` 通过 `[align-center]` / `[justify-center]` / `[fill-height]` 兼容选择器实现，修复有效。

---

## 5. 浏览器页面渲染验证

> 环境无后端，使用临时 mock 服务（`127.0.0.1:62431`，经 Vite 代理）提供登录身份、权限、模块结构与列表数据，仅用于让页面进入可渲染状态；**不代表真实接口联调**。权限表格因完整角色表单依赖真实数据，使用真实 `RolePermission.vue` 组件挂载（VApp/VMain + 组件 + 本地 store）验证。

| 页面 | 结果 | DOM 检查 |
| --- | --- | --- |
| 左侧菜单（所有页面共用） | 正常 | 19 个 `v-list-item`；`.v-list-item-action` **0**；`.v-list-item-content/avatar` **0**；`.v-data-table__wrapper` **0** |
| 列表页 `/user/list` | **布局异常** | 3 个 `.v-table__wrapper`；`.v-data-table__wrapper` **0**；表格 `y=900`（视口外），移除 `v-divider` 后 `y=141` |
| 消息/通知页 `/notifyCenter` | 正常 | 表格可见、数据行正常；`.v-list-item-action` **0**；`.v-data-table__wrapper` **0** |
| 权限表格（模块视图 + 菜单视图） | **布局异常** | 2 个 `.v-table__wrapper`、2 个 `<table>`；`.v-data-table__wrapper` **0**；`.v-tabs-window` 高度仅 **35px**，表格内容被裁剪 |

### 5.1 缺陷 A：权限表格被裁剪（高）

`src/views/Basis/Role/RolePermission.vue:9-34`：

```html
<v-tabs height="35px">
  <v-tab>模块视图</v-tab>
  <v-tab>菜单视图</v-tab>
  <v-tabs-window>
    <v-tabs-window-item>...</v-tabs-window-item>
    <v-tabs-window-item>...</v-tabs-window-item>
  </v-tabs-window>
</v-tabs>
```

Vuetify 4 的 `.v-tabs { height: var(--v-tabs-height) }` 将根节点固定为 35px，嵌套的 `v-tabs-window` 随之为 35px，表格主体被 `overflow: hidden` 裁剪。实测：

- `.v-tabs-window` 尺寸：`790×35`
- `.v-table__wrapper` 内容尺寸：`408×450`（在裁剪区域外）
- 页面截图中标签页下方为空白

建议：将 `v-tabs-window` 移出 `v-tabs`（与 `v-tabs` 同级），或去除固定 `height` 并给窗口设置自适应高度。

### 5.2 缺陷 B：带树列表页表格下移（高）

`src/components/Page/ListPage.vue:99-105`：

```html
<v-row class="pa-4" justify="space-between">
  <v-col cols="2" v-if="treeComponent">...树...</v-col>
  <v-divider vertical v-if="treeComponent"></v-divider>
  <v-col :cols="treeComponent ? 10 : null">...表格...</v-col>
</v-row>
```

Vuetify 4 的 `v-row` 为 `flex-wrap: wrap`，`2 栏 + 1px 分隔线 + 10 栏` 超过 100% 触发换行。实测：

- 换行前：`.v-row` 高 **1559px**，表格 `y=900`（恰好视口底部）
- 移除该分隔线后：表格 `y=141`，`.v-row` 高 800px，恢复左右布局

影响 `/user/list`、`/role/list`、`/dept/list` 等所有带树列表页；页面首屏只看到树区域和大片空白，需滚动才能看到表格。

### 5.3 缺陷 C：`context is not defined`（中）

`src/components/Inputs/index.js:449`：

```js
if (props.Name && !props.Name.endsWith("Id")) {
  window.console.error(context);
}
```

该行位于 `switch` 的 `case null: break;` 之后。补丁将原来的 `render(h, context)` 改为 `render()`，但仍保留对 `context` 的引用；当字段无法匹配输入组件（`component === null`）且字段名不以 `Id` 结尾时，渲染抛出 `ReferenceError: context is not defined`，表单项无法渲染。已通过构造无 `Type` 字段的模块结构复现。

建议删除该调试残留或改为 `console.error(props.Name)`。

### 5.4 控制台告警

- **未发现** `Failed to resolve component` / 未解析组件告警（`v-list-item-action`、`v-data-table__wrapper` 等已清零）。
- 存在 1 条基线既有告警：`未找到页面组件: @/views/Basis/EnumItem/TeeView.vue`（`router/areas/basis.js` 引用了不存在的页面，基线 `acb2db2` 同样缺失）。
- 存在 Vue 3 性能类告警：`Vue received a Component that was made a reactive object`、`Non-function value encountered for default slot`（列表操作按钮/动态组件），不阻断渲染。

---

## 6. 迁移完整性静态扫描

扫描范围：`src/admin/vue-admin/src`、代码生成器 `Add.vue`/`List.vue`；排除 `node_modules`、`dist`、`bin`、`obj`。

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
| `align-center` / `justify-center` / `fill-height` | 16 / 14 / 2 | **合理保留**：由 `vuetify2-compat.css` 属性选择器兜底，登录页居中已验证 |
| `Pomelo` / `UseMySql(` / `ServerVersion.Parse` | 0 | 通过 |
| 新 Provider 使用点 | 3 | `Program.cs:157`、`BaseServiceTest.cs:30` 的 `UseMySQL(...)`，`FastFrame.Database.csproj:25` 的 `MySql.EntityFrameworkCore 10.0.12` |

补丁层面：删除 `v-list-item-action` 相关行 27 行、新增 `#prepend` 插槽 16 处、删除 `v-list-item-avatar` 9 行、删除旧 `theme--light/dark` 10 行、删除 `v-data-table__wrapper` 3 行，与“17 处迁移”的修复说明吻合。

---

## 7. 代码生成器抽样（OaLeave）

在 `/tmp/cg2` 完整临时副本中执行（未覆盖仓库文件，已删除副本内私钥/口令文件）：

1. 删除既有 OaLeave 生成物后，以 `OaLeave` 运行生成器，成功生成 6 个文件：
   - `Controllers/OA/OaLeave/OaLeaveController.template.cs`
   - `Application/OA/OaLeave/Dto/OaLeaveDto.template.cs`
   - `Application/OA/OaLeave/OaLeaveService.template.cs`
   - `Database/Mapping/OA/OaLeave/OaLeaveMapping.template.cs`
   - `vue-admin/src/views/OA/OaLeave/List.vue`
   - `vue-admin/src/views/OA/OaLeave/Add.vue`
2. 后端生成物：临时副本 `dotnet restore + build Debug` **成功，0 警告 / 0 错误**。
3. 前端生成物：`eslint` **exit 0**；`npm run build` **成功**（1528 modules）。

生成器为交互式程序，生成完成后仍回到输入循环，本次用 `timeout` 结束，属预期行为。

---

## 8. 未覆盖项

1. **无 MySQL / Redis**：`TestCRUD`/`TestRegist` 在 DI 阶段失败，未验证 Oracle MySQL Provider 的连接、SQL 翻译、事务、分页、JSON、DateTime 等运行期行为。
2. **无真实后端联调**：本轮页面渲染使用临时 mock 接口，登录、权限、列表数据均为模拟数据；未验证真实登录、CRUD、工作流、OA 业务。
3. **未执行 EF 迁移**：未运行 `dotnet ef`、未执行 DDL、未交付 SQL；迁移仅做静态范围检查。
4. **未逐页视觉验收**：仅覆盖登录、菜单、一个列表页、通知页和权限组件；其他页面未做截图比对。
5. **权限表格未在完整角色表单中验收**：因真实表单依赖后端数据，采用组件挂载验证，缺陷结构本身与页面一致。
6. **未跑 Release 测试**：MSTest 仅 Debug（Debug/Release 构建均通过）。
7. **未验证浏览器兼容性**：仅本机 Chrome。

---

## 9. 遗留问题与风险

| 级别 | 问题 | 影响 / 建议 |
| --- | --- | --- |
| 高 | `RolePermission.vue` 权限表格被 `v-tabs` 固定高度裁剪（35px） | 权限配置不可用；将 `v-tabs-window` 移出 `v-tabs` 或改为自适应高度 |
| 高 | `ListPage.vue` 中 `v-divider vertical` 导致 `v-row` 换行，树与表格上下堆叠 | 带树列表页首屏看不到表格；移除分隔线或改绝对定位/边框 |
| 中 | `Inputs/index.js:449` 引用未定义 `context` | 特定字段类型下表单渲染抛异常；删除调试残留 |
| 中 | `TestCRUD`/`TestRegist` 因测试 DI 缺失而未进入数据库逻辑 | 数据库路径零覆盖；建议补测试 DI 注册或真实集成环境 |
| 中 | Oracle Provider 与 Pomelo 行为差异未验证 | 上线前需在真实 MySQL 上做核心业务回归 |
| 低 | `未找到页面组件 TeeView.vue`（基线既有） | 该路由回退到 405；补页面或删除路由项 |
| 低 | Vue 3 “reactive component / non-function slot” 性能告警 | 建议用 `markRaw`/函数插槽优化，非阻断 |
| 低 | `axios@0.19.2` 等旧依赖弃用/安全告警 | 建议后续单独升级 |
| 低 | 仓库仍跟踪 `privateKey.key`、`publicKey.key`、`src/linux.txt` | 安全风险；建议移除并轮换（本次未复制、未外传） |

---

## 10. 判定说明

- **通过项**：补丁应用与范围、后端 restore/双配置构建、MSTest 无新增失败、前端 install/build/lint、登录页 200 且 1440×900 精确居中、菜单/消息页渲染、DOM 残留清零、代码生成器产物编译。
- **不通过项**：权限表格页面布局不正常（内容被裁剪）；带树列表页面布局不正常（表格下移）；另有 `context` 未定义的表单渲染缺陷。

**最终结论：不通过。** 需修复上述 3 项后重新验收；构建与单元测试部分本轮未见回归。

---

## 附录：关键命令

```bash
# 补丁
sha256sum final-upgrade.patch
git apply --check final-upgrade.patch
git apply final-upgrade.patch

# 后端
dotnet restore src/api/FastFrame.sln
dotnet build src/api/FastFrame.sln -c Debug --no-restore
dotnet build src/api/FastFrame.sln -c Release --no-restore
dotnet test src/api/FastFrame.Test/FastFrame.Test.csproj -c Debug --no-build

# 前端
cd src/admin/vue-admin
npm install --no-audit --no-fund
npm run build
npm run lint
npm run dev            # http://localhost:8081

# 浏览器几何测量（CDP）
# 登录卡片：dx=0, dy=0（1440×900）
# 列表表格：y=900；移除 v-divider 后 y=141
# 权限窗口：.v-tabs-window 高 35px

# 代码生成器（临时副本）
printf 'OaLeave\n' | timeout 20 dotnet FastFrame.CodeGenerate.dll
```
