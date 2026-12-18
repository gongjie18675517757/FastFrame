# FastFrame 技术栈升级最终补丁 回归测试报告

- 测试对象：`final-upgrade.patch`（约 946 KB，120 个文件，基线 commit `acb2db2c3002035786a1fda123865bfdda7043fc`）
- 测试类型：独立回归验证（只验证，不修改被验证代码）
- 测试日期：2026-12-18（Asia/Shanghai）
- 测试执行：测试工程师（Team Agent）

## 0. 结论

**通过（按本次验收判定标准：构建通过、前端构建/lint 通过、MSTest 未出现基线之外的新失败）。**

同时存在 **1 项非阻断前端布局回归**（Vuetify 2 行对齐属性未迁移）和若干运行期未覆盖风险，详见第 7、8 节。是否上线由用户/产品决定，本报告只陈述事实与影响。

---

## 1. 测试环境与工具版本

| 项目 | 版本/说明 |
| --- | --- |
| 操作系统 | Debian GNU/Linux 13 (trixie), x86_64 |
| 基线代码 | `git rev-parse HEAD` = `acb2db2c3002035786a1fda123865bfdda7043fc`（分支 `trae/agent-1bafcd7e293638a0`，工作区干净） |
| .NET SDK | **11.0.101**（`dotnet-install.sh --channel 11.0 --version 11.0.101` 安装成功） |
| .NET Runtime | Microsoft.NETCore.App 11.0.1 / Microsoft.AspNetCore.App 11.0.1 |
| EF Core | Microsoft.EntityFrameworkCore **10.0.12** |
| MySQL Provider | **MySql.EntityFrameworkCore 10.0.12**（Oracle） |
| Node.js / npm | **v22.23.4 / 10.9.9** |
| Vue / Vuetify | **3.5.47 / 4.4.1** |
| Vue Router / Vuex | 4.6.5 / 4.1.0 |
| Vite / @vitejs/plugin-vue | **8.4.4 / 6.1.1** |
| ESLint / eslint-plugin-vue | 8.57.1 / 9.33.0 |
| 浏览器 | 本机 Chrome（headless，`/opt/google/chrome/chrome`） |

---

## 2. 补丁应用与范围校验

### 2.1 干净基线应用

- `git apply --check`：**成功（exit 0）**，无冲突、无拒绝块。
- `git apply`：**成功**，仅提示 43 行新增空白字符误用（trailing whitespace），不影响代码。
- 变更规模：`120 files changed, 4828 insertions(+), 14305 deletions(-)`。
- 工作区变更构成：112 个修改、6 个新增、3 个删除。

新增文件（6）：

| 文件 | 说明 |
| --- | --- |
| `global.json` | 固定 SDK 11.0.101 |
| `src/admin/vue-admin/.npmrc` | npm registry 配置 |
| `src/admin/vue-admin/index.html` | Vite 入口 HTML |
| `src/admin/vue-admin/vite.config.js` | Vite 配置（端口 8081、代理、alias） |
| `src/admin/vue-admin/src/components/ScrollArea.vue` | Vuetify 4 适配组件 |
| `src/admin/vue-admin/src/utils/render.js` | 渲染工具（Vue 3 h 函数） |

删除文件（3）：`babel.config.js`、`public/index.html`、`vue.config.js`（Vue CLI 4 遗留，被 Vite 取代）。

### 2.2 禁止范围检查

| 检查项 | 结果 |
| --- | --- |
| 是否包含 `Migrations/**` 变更 | **否（0 处）** |
| 是否包含 `bin/`、`obj/`、`node_modules`、`dist/` 变更 | **否（0 处）** |
| 是否包含 `public/libs`、`wwwroot/lib` 变更 | **否（0 处）** |
| 是否新增/修改 EF 迁移 | **否**；`src/api/FastFrame.Database/Migrations/` 下 3 个既有文件状态未变 |
| 是否复制既有部署口令 / RSA 私钥 | **否**；补丁新增行中未发现 `PRIVATE KEY`、口令或密钥块；`src/api/FastFrame.WebHost/privateKey.key`、`publicKey.key`、`src/linux.txt` 均未被补丁触及 |

> 备注：仓库本身仍跟踪 `privateKey.key`、`publicKey.key` 与 `src/linux.txt`（含部署口令记录）。这是**补丁前已存在的风险**，本次未复制、未外传，但建议仓库所有者尽快移除并轮换密钥/口令。

---

## 3. 后端验证

### 3.1 还原与构建

| 步骤 | 命令 | 结果 |
| --- | --- | --- |
| 还原 | `dotnet restore src/api/FastFrame.sln` | **成功**，8 个项目全部还原 |
| Debug 构建 | `dotnet build src/api/FastFrame.sln -c Debug --no-restore` | **成功**，0 警告 / 0 错误 |
| Release 构建 | `dotnet build src/api/FastFrame.sln -c Release --no-restore` | **成功**，0 警告 / 0 错误 |

说明：`Program.cs` 中 OpenAPI 类型仅在 `#if DEBUG` 分支使用，Release 构建亦通过；`FastFrame.SourceGenerator` 仍为 `netstandard2.0`，属合理保留。

### 3.2 MSTest 全量结果

命令：`dotnet test src/api/FastFrame.Test/FastFrame.Test.csproj -c Debug --no-build --logger trx`

| 指标 | 本次补丁 | 给定基线 | 判定 |
| --- | --- | --- | --- |
| 用例总数 | 17 | 17 | 一致 |
| 通过 | 8 | 8 | 一致 |
| 失败 | 9 | 9 | 一致 |
| 失败用例集合 | 见下表 | 见下表 | **完全一致，无新增失败** |
| 总耗时 | 2.79 s | — | — |

逐项结果：

| 用例 | 结果 | 本次实际信息 |
| --- | --- | --- |
| `Test` (test1) | 通过 | — |
| `Test_EachLoopChild` | 通过 | — |
| `Test_GetTypeName` | 通过 | — |
| `Test_NewId`（2 个数据行） | 通过 | — |
| `Test_NewId2` | 通过 | — |
| `Test_NewLongId2` | 通过 | — |
| `Test_SelectLoopChild` | 通过 | — |
| `TestCRUD`（user1–user4，4 例） | 失败 | `InvalidOperationException: Unable to resolve service for type 'IOptionsMonitor<IdentityConfig>' while attempting to activate 'IdentityManagerService'` |
| `TestRegist`（test1/test2，2 例） | 失败 | 同上（DI 解析失败，发生在连接数据库之前） |
| `Test_NewLongId` | 失败 | `Assert.AreEqual 失败。应为: <926633>，实际为: <1000000>`（历史缺陷） |
| `Test_GetClassSummary` | 失败 | `Assert.AreEqual 失败。应为: <表外键信息>，实际为: <>`（历史缺陷） |
| `Test_VerificationPassword` | 失败 | `System.Reflection.TargetParameterCountException: Parameter count mismatch`（历史缺陷） |

### 3.3 基线对比的独立性说明

为确认“无新增失败”，在 `/tmp` 隔离目录用 `git archive acb2db2` 还原基线，并安装 .NET 8.0.428 复跑：

1. 基线 commit **原样无法编译**：`FastFrame.Application/OA/OaLeave/Dto/OaLeaveDto.template.cs` 中 `Days` 属性重复定义（`CS0102`）。补丁已删除重复的 `ValueRange<int> Days` 块，属修复项。
2. 在隔离副本中仅删除该重复属性后，基线可编译；复跑结果为 **17 例 / 8 通过 / 9 失败**，失败用例名称、失败原因与本次补丁完全一致（DI 错误、3 个历史断言/反射缺陷）。
3. 结论：**未出现基线之外的新失败**；补丁反而修复了基线无法编译的问题。

> 与给定基线描述的差异：给定描述称 `TestCRUD`/`TestRegist` “因无 MySQL/Redis”失败；实测（基线与补丁一致）是测试宿主未注册 `IOptionsMonitor<IdentityConfig>`，在建立数据库连接前即失败。因此这两类用例并未真正覆盖 MySQL/Redis 连接与 CRUD 路径。

---

## 4. 前端验证（`src/admin/vue-admin`）

### 4.1 安装 / 构建 / Lint

| 步骤 | 命令 | 结果 |
| --- | --- | --- |
| 安装 | `npm install --no-audit --no-fund` | **成功**，added 264 packages（有 deprecation 警告，见风险） |
| 构建 | `npm run build`（Vite 8.4.4） | **成功**，1527 modules transformed，2.33 s，`dist` 约 9.4 MB |
| Lint | `npm run lint`（ESLint 8 + vue3-essential） | **成功，exit 0，0 错误 0 警告** |

构建仅有 5 条 `[INEFFECTIVE_DYNAMIC_IMPORT]` 提示（`MenuGroup.vue`、`Pages.vue`、`Home.vue`、`FlowDesign.vue`、`FlowNode.vue` 同时被静态/动态导入），不阻断构建。

### 4.2 Dev Server 与登录页渲染

| 检查 | 结果 |
| --- | --- |
| `npm run dev` | 成功，Vite v8.4.4，监听 `0.0.0.0:8081` |
| `GET /login` | **HTTP 200**（返回 Vite 入口 HTML，932 B） |
| `GET /src/main.js` | HTTP 200，23661 B（Vue 3 `createApp` 入口已编译） |
| `GET /src/views/Login.vue` | HTTP 200，25468 B（单文件组件编译成功） |
| Chrome headless 渲染 | DOM 已挂载（`v-application`、帐号/密码输入框、登陆按钮、注册链接均存在），截图可见登录卡片与表单 |
| 后端接口 | `/api/Tenant/GetCurrent`、`/api/Account/SlideVerifify` 代理返回 `ECONNREFUSED`，属**无后端时的预期失败** |

### 4.3 发现的非阻断缺陷：Vuetify 2 对齐属性未迁移

`src/views/Login.vue` 将 `v-layout/v-flex` 改成了 `v-row/v-col`，但保留了 Vuetify 2 的 `align-center justify-center` 属性：

```html
<v-container fluid fill-height>
  <v-row align-center justify-center>
```

Vuetify 3/4 的行组件使用 `align="center"` / `justify="center"`。渲染后的 DOM 为：

```html
<div class="v-row v-row--density-default" align-center="" justify-center="">
```

属性未被识别为 class，登录卡片因此**靠左上显示而非居中**（已用 headless Chrome 截图确认）。同类残留统计：

| 残留写法 | 命中数 | 性质 |
| --- | --- | --- |
| `justify-center`（作为属性） | 14 | **待修**（应改为 `justify="center"`） |
| `align-center`（作为属性/旧辅助类） | 16 | **待修**（应改为 `align="center"`） |
| `fill-height`（v-container 属性） | 2 | **待修**（Vuetify 3/4 已无此属性） |
| `dense` | 14 | 部分为旧 class 字符串/旧属性，**待评估** |
| `outlined` | 9 | 多为旧 class 字符串，**待评估** |

影响：构建与运行不受阻断，但相关页面（登录、注册、405、用户中心、租户中心、部分列表/弹窗）的居中和间距可能偏离设计稿。建议在视觉验收前统一迁移。

---

## 5. 代码生成器验证

在 `/tmp/cg-work`（仓库完整临时副本，排除 `.git`/`node_modules`/`bin`/`obj`/`dist`）中执行，**未覆盖仓库现有文件**：

1. 删除临时副本中 OaLeave 既有生成物（Dto/Service/Controller/Mapping/List.vue/Add.vue）。
2. 以 `OaLeave` 为输入运行升级后的 `FastFrame.CodeGenerate`，成功生成 6 个文件：
   - `src/api/FastFrame.WebHost/Controllers/OA/OaLeave/OaLeaveController.template.cs`
   - `src/api/FastFrame.Application/OA/OaLeave/Dto/OaLeaveDto.template.cs`
   - `src/api/FastFrame.Application/OA/OaLeave/OaLeaveService.template.cs`
   - `src/api/FastFrame.Database/Mapping/OA/OaLeave/OaLeaveMapping.template.cs`
   - `src/admin/vue-admin/src/views/OA/OaLeave/List.vue`
   - `src/admin/vue-admin/src/views/OA/OaLeave/Add.vue`
3. 后端生成物编译：临时副本 `dotnet restore + build Debug` **成功，0 警告 / 0 错误**。
4. 前端生成物：`npx eslint src/views/OA/OaLeave` **exit 0**；`npm run build` **成功**（1530+ 模块）。

说明：生成器为交互式控制台程序，生成完成后仍回到输入循环，本次用 `timeout` 结束进程，属预期行为，不是缺陷。

---

## 6. 迁移完整性静态检查

扫描范围：`src/admin/vue-admin/src`、`src/api/FastFrame.CodeGenerate` 的 `Add.vue`/`List.vue`、根级 `index.html`/`vite.config.js`；排除 `node_modules`、`dist`、`bin`、`obj`。

### 6.1 Vue 2 / Vuetify 2 残留

| 检查项 | 命中 | 判定 |
| --- | --- | --- |
| `new Vue(` | 0 | 通过 |
| `$listeners` | 1 | **合理保留**：`src/utils/render.js:196` 仅注释说明“等价于 Vue 2 的 $listeners”，无运行时代码 |
| `slot-scope` | 0 | 通过 |
| `v-flex` | 0 | 通过 |
| `v-layout` | 0 | 通过 |
| `v-subheader` | 0 | 通过 |
| `v-list-item-content` | 0 | 通过 |
| `v-tab-item` | 0 | 通过 |
| `beforeDestroy` / `destroyed(` | 0 | 通过 |
| `require.context` | 0 | 通过 |
| `process.env.VUE_APP` | 0 | 通过 |
| `Vue.prototype` | 0 | 通过 |
| `vuetify-loader` | 0 | 通过 |
| `Vue.use` / `filters:` | 0 | 通过 |
| 代码生成器 Vue 模板中的上述模式 | 0 | 通过 |

**结论：任务清单内的 Vue2/Vuetify2 残留已清零；另发现清单外的 Vuetify 2 行对齐属性残留（第 4.3 节），需修复。**

### 6.2 Pomelo 残留

| 检查项 | 命中 | 判定 |
| --- | --- | --- |
| `Pomelo.EntityFrameworkCore.MySql` 包引用 | 0 | 通过 |
| `UseMySql(` | 0 | 通过 |
| `ServerVersion.Parse` | 0 | 通过 |
| 新 Provider 使用点 | 3 | `Program.cs:157`、`BaseServiceTest.cs:30` 使用 `UseMySQL(...)`；`FastFrame.Database.csproj:25` 引用 `MySql.EntityFrameworkCore 10.0.12` |

**结论：Pomelo 迁移干净，无残留。**

---

## 7. 未覆盖项

1. **无 MySQL / Redis 运行期验证**：环境无数据库与 Redis，`TestCRUD`/`TestRegist` 在 DI 阶段即失败；未验证 Oracle MySQL Provider 的连接、SQL 翻译、事务、分页、JSON、DateTime、Guid 等运行期行为。
2. **无后端联调**：登录、注册、CRUD、工作流、OA、站内消息等接口未做端到端验证；登录页接口失败为预期。
3. **未执行 EF 迁移**：按约束未运行任何 `dotnet ef` 命令、未执行 DDL、未生成 SQL；迁移快照与模型一致性仅做静态检查。
4. **未逐页视觉验收**：仅对 `/login` 做浏览器渲染与截图；其余页面仅保证可构建，未验证布局/交互。
5. **未跑 Release 配置测试**：MSTest 仅在 Debug 下执行（Debug/Release 构建均通过）。
6. **未验证浏览器兼容性**：仅用本机 Chrome headless。

---

## 8. 遗留问题与风险

| 级别 | 问题 | 影响与建议 |
| --- | --- | --- |
| 中 | Vuetify 2 行对齐/容器属性残留（`align-center` 16 处、`justify-center` 14 处、`fill-height` 2 处），登录页已确认卡片未居中 | 视觉回归；建议统一改为 `align="center"` / `justify="center"`，容器改用 `class="h-100"` 或 `fill-height` 的 V4 等价写法，并做页面级截图比对 |
| 中 | 测试宿主未注册 `IOptionsMonitor<IdentityConfig>`，`TestCRUD`/`TestRegist` 无法进入数据库逻辑 | 属基线既有问题；导致 MySQL/Redis 相关路径零覆盖，建议补测试 DI 注册或改用具真实依赖的集成测试环境 |
| 中 | Oracle `MySql.EntityFrameworkCore` 与 Pomelo 在 SQL 方言、迁移生成、类型映射上存在差异，运行期未验证 | 上线前需在真实 MySQL 上跑核心业务回归（登录、CRUD、分页、工作流） |
| 低 | 5 条 `INEFFECTIVE_DYNAMIC_IMPORT` 构建提示 | 影响分包体积，不影响功能 |
| 低 | `axios@0.19.2` 等旧依赖存在安全告警/弃用提示 | 建议后续单独升级，避免与本次迁移混在一起 |
| 低 | 仓库继续跟踪 `privateKey.key`、`publicKey.key`、`src/linux.txt`（部署口令） | 安全风险；建议移除并轮换密钥/口令（本次未复制、未外传） |
| 信息 | 基线 commit `acb2db2` 本身因 `OaLeaveDto` 重复 `Days` 无法编译 | 补丁已修复；说明基线测试数据需在修复后的工作区才能复现 |

---

## 9. 判定

- 补丁可在干净基线 `acb2db2` 上无冲突应用，范围符合约束（无迁移、无构建产物、无第三方库目录、无密钥复制）。
- 后端 Debug/Release 均 0 警告 0 错误；MSTest 17 例结果与基线逐项一致，**无新增失败**。
- 前端 install/build/lint 全部通过，`/login` 返回 200 且页面成功渲染（无后端时接口失败属预期）。
- 代码生成器生成的后端代码可编译、前端页面可 lint/构建。
- 存在 1 项非阻断布局回归（Vuetify 2 对齐属性）及运行期数据库未覆盖风险。

**最终结论：通过（附上述遗留问题与风险）。**

---

## 附录：关键命令

```bash
# 补丁
cd /workspace/FastFrame-l7kbhvfd
git apply --check /trae/shared/agv2_30d9d66d0ca2082176b9dca4deedfe496a1b24ce/fastframe-upgrade/final-upgrade.patch
git apply /trae/shared/agv2_30d9d66d0ca2082176b9dca4deedfe496a1b24ce/fastframe-upgrade/final-upgrade.patch

# .NET 11 SDK
bash dotnet-install.sh --channel 11.0 --version 11.0.101 --install-dir <SDK_DIR>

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
npm run dev            # Vite 8.4.4, http://localhost:8081
curl -I http://localhost:8081/login

# 代码生成器（临时副本）
printf 'OaLeave\n' | timeout 20 dotnet FastFrame.CodeGenerate.dll
```
