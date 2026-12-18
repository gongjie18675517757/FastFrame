# FastFrame 技术栈升级执行计划与任务拆解

- 计划版本：v1（规划稿，未执行任何代码改动）
- 日期：2026-12-18
- 目标：后端 .NET 8 → .NET 11（net11.0）；前端 Vue 2.7 → Vue 3、Vuetify 2 → 最新稳定版、Vue CLI 4.5 → Vite 最新稳定版
- 范围：`src/api`（WebHost / Application / Repository / Database / Entity / Infrastructure / CodeGenerate / SourceGenerator / Test）、`src/admin/vue-admin`
- 硬约束：不改动已应用的历史 EF 迁移、不生成迁移文件、不交付 SQL（由用户执行 EF 命令）；不推送远端、不建 PR

---

## 一、结论与前置阻塞

1. 两条技术栈（后端 / 前端）在依赖上互不阻塞，可在同一里程碑内并行推进；真正必须串行的是"每一栈内部的依赖顺序"。
2. 三个硬前置必须先解决，否则计划无法进入执行：
   - **P1｜.NET 11 SDK 不可用**：当前任务环境 `dotnet` 不存在（`dotnet --version` → command not found）。后端所有 restore/build/test 门禁在 SDK 就绪前**不可执行**，也不允许以"代码看起来对"替代门禁结论。
   - **P2｜Pomelo MySQL 无 .NET 11 / EF Core 11 稳定版**：仓库现用 `Pomelo.EntityFrameworkCore.MySql 8.0.0-beta.2`（本身是 beta）。这是全计划最高风险项，需架构设计师给结论、用户拍板（见 D01）。
   - **P3｜Vuetify 目标版本锁定**：需求写"最新稳定版"，执行首日需锁定具体版本并记录到版本矩阵；若届时最新稳定版已跨大版本（如 4.x），其破坏性变更需回到 D03 重新评估。
3. 前端环境已可用：Node v22.23.4、npm 10.9.9，registry（npmmirror）可达（`npm ping` 通），`node_modules` 未安装。前端工作流可立即启动。
4. 当前分支 `trae/agent-cea6bb0a086b923e` 干净，无未提交改动。

---

## 二、现状基线（本次实测）

| 维度 | 现状 | 证据 |
|---|---|---|
| 后端项目 | 8 个 `net8.0` 项目 + 1 个 `netstandard2.0`（SourceGenerator），411 个 .cs，约 31.6k 行 | [FastFrame.sln](file:///workspace/FastFrame-onj8b0fk/src/api/FastFrame.sln) |
| 入口形态 | Minimal Hosting（`WebApplication.CreateBuilder`）+ AspectCore `DynamicProxyServiceProviderFactory` | [Program.cs](file:///workspace/FastFrame-onj8b0fk/src/api/FastFrame.WebHost/Program.cs#L57-L62) |
| EF / Provider | EF Core `8.0.0`、Pomelo `8.0.0-beta.2` | [FastFrame.Database.csproj](file:///workspace/FastFrame-onj8b0fk/src/api/FastFrame.Database/FastFrame.Database.csproj#L24-L26) |
| 数据库版本假设 | `ServerVersion.Parse("5.6.40")`（MySQL 5.6） | [Program.cs](file:///workspace/FastFrame-onj8b0fk/src/api/FastFrame.WebHost/Program.cs#L155)、[BaseServiceTest.cs](file:///workspace/FastFrame-onj8b0fk/src/api/FastFrame.Test/Base/BaseServiceTest.cs#L30) |
| 迁移资产 | 1 个已应用迁移 + `DataBaseModelSnapshot.cs` | `src/api/FastFrame.Database/Migrations/` |
| 关键第三方 | AspectCore 2.4.0、Hangfire 1.8.6、HangFire.Redis.StackExchange 1.9.4-beta、StackExchange.Redis 2.7.4、DistributedLock.Redis 1.0.2、EPPlus 7.0.1、ZKWeb.System.Drawing 4.0.1、Dapper 2.1.21、System.Linq.Dynamic.Core 1.3.6、Swashbuckle 6.5.0、Mvc.NewtonsoftJson 8.0.0、Log4Net provider 7.0.0、MSTest 3.1.1 | 各 csproj |
| 编译选项 | 全部项目 `EnablePreviewFeatures=true` + `LangVersion=preview` | 各 csproj |
| SourceGenerator | `Microsoft.CodeAnalysis.CSharp 3.9.0`；且**未包含在 .sln 中、无任何项目引用**（孤立项目） | [FastFrame.SourceGenerator.csproj](file:///workspace/FastFrame-onj8b0fk/src/api/FastFrame.SourceGenerator/FastFrame.SourceGenerator.csproj) |
| 前端规模 | 89 个 `.vue` + 50 个 `.js`，约 25.3k 行 | `src/admin/vue-admin/src` |
| 前端栈 | Vue 2.7.10 / vue-router 3.6.4 / vuex 3.6.2 / Vuetify 2.6.9 / Vue CLI 4.5.19 / sass 1.54 / @babel/polyfill / axios 0.19 | [package.json](file:///workspace/FastFrame-onj8b0fk/src/admin/vue-admin/package.json#L10-L45) |
| 应用入口 | `new Vue({...}).$mount()`、运行时改 `this.$vuetify.theme.themes.light.primary`、`Vue.prototype.$http/$eventBus` | [main.js](file:///workspace/FastFrame-onj8b0fk/src/admin/vue-admin/src/main.js#L26-L45) |
| Vuetify 注册 | `Vue.use(Vuetify,{components})` + `es5/locale/zh-Hans` + `icons.iconfont`（均为 v2 写法） | [plugins/vuetify.js](file:///workspace/FastFrame-onj8b0fk/src/admin/vue-admin/src/plugins/vuetify.js) |
| 构建耦合 | `vue.config.js` 的 `pages`/`devServer.proxy`（/api、/hub ws、/swagger、/hangfire）；`public/index.html` 使用 `<%= BASE_URL %>`、`htmlWebpackPlugin.options.title` | [vue.config.js](file:///workspace/FastFrame-onj8b0fk/src/admin/vue-admin/vue.config.js)、[index.html](file:///workspace/FastFrame-onj8b0fk/src/admin/vue-admin/public/index.html) |
| 动态路由 | 路由用模板字符串 `import(\`@/views/${area}/${key}/${page}\`)` 懒加载 | [router/index.js](file:///workspace/FastFrame-onj8b0fk/src/admin/vue-admin/src/router/index.js#L24-L36) |
| 事件总线 | `export const eventBus = new Vue()`，业务中 `$on/$off` 共 7 处 | [utils/index.js](file:///workspace/FastFrame-onj8b0fk/src/admin/vue-admin/src/utils/index.js#L20)、`components/Page/*.js` |
| Vue 2 专有写法 | `.sync` 7、`$listeners` 7、`$scopedSlots` 4、`slot-scope` 4、`slot="x"` 8、`filters` 1、`beforeDestroy/destroyed` 6、`Vue.prototype` 3 | 全仓 grep 统计 |
| Vuetify 2 待迁移组件 | `v-flex` 20、`v-layout` 15、`v-list-item-content` 17、`v-list-item-action` 14、`v-subheader` 12、`v-list-item-avatar` 4、`v-list-item-group` 2、`v-tab-item` 2、`v-treeview` 2、`v-data-table` 3（`headers` 相关 8）、`v-lazy`/`v-data-iterator`/`v-color-picker`/`v-slide-x-reverse-transition` 各 1 | 全仓 grep 统计 |
| 代码生成器 | 从 `List.vue`/`Add.vue` 模板生成页面到 `vue-admin/src/views`，产物继承 `components/Page` 的基类工厂 | [VueJsCodeBuilder.cs](file:///workspace/FastFrame-onj8b0fk/src/api/FastFrame.CodeGenerate/Build/VueJsCodeBuilder.cs#L20-L48) |
| 测试 | MSTest 3.1.1 + Test.Sdk 17.8.0；部分用例依赖 MySQL 连接 | [FastFrame.Test.csproj](file:///workspace/FastFrame-onj8b0fk/src/api/FastFrame.Test/FastFrame.Test.csproj)、`FastFrame.Test/Base/BaseServiceTest.cs` |

---

## 三、任务拆解

### 3.1 任务总览

| ID | 任务 | 建议角色 | 依赖 | 规模 | 并行组 |
|---|---|---|---|---|---|
| T01 | 版本矩阵冻结与工具链落地 | 架构设计师 | 用户决策 D01/D03 | S | 阶段0 |
| T02 | 升级策略与分支/提交纪律确认 | 项目管理 + 架构设计师 | T01 | S | 阶段0 |
| T03 | 后端 TFM → net11.0 与编译选项清理 | 后端开发 | T01、SDK 就绪 | M | 后端 A |
| T04 | EF Core 11 + Pomelo 适配（不动迁移） | 后端开发 + 架构 | T03、D01 | L | 后端 A |
| T05 | 基础设施依赖升级/替换 | 后端开发 | T03 | L | 后端 B（与 T04 并行） |
| T06 | 后端编译/单测门禁与启动冒烟 | 后端开发 | T04、T05 | M | 后端 C |
| T07 | 前端内核切换（Vue3 + Vite + 入口/路由/Store/全局 API） | 前端开发 | T02 | L | 前端 A |
| T08 | Vuetify 3 接入（注册/主题/图标/国际化） | 前端开发 | T07 | M | 前端 B |
| T09 | 组件与业务页迁移（89 SFC） | 前端开发 | T08 | L | 前端 B |
| T10 | 前端第三方库替换与构建优化 | 前端开发 | T07、T08 | M | 前端 B |
| T11 | 代码生成模板与基类适配 | 全栈开发 | T09 架构冻结、T06 | M | 生成器 |
| T12 | 生成器端到端验证（后端分层 + Vue 页面） | 全栈开发 + 测试 | T11 | S | 生成器 |
| T13 | 回归测试执行（后端/前端/联调） | 测试工程师 | T06、T10、T12 | L | 回归 |
| T14 | 缺陷修复迭代与复测 | 各开发 + 测试 | T13 | M | 回归 |
| T15 | 版本收口（交付清单/遗留/回滚） | 项目管理 | T14 | S | 收口 |

规模说明：S ≈ 单点改动（≤5 文件）；M ≈ 单层改动（5–30 文件）；L ≈ 跨层或大面积机械替换（>30 文件或 89 SFC 级别）。

---

### 3.2 任务详情

#### T01 版本矩阵冻结与工具链落地

- 背景：需求写的是"最新稳定版"，但 .NET 11 / EF 11 / Pomelo / Vuetify / Vite 的可用性会直接决定任务能否成立；必须先冻结一份可复现的版本矩阵，避免执行中各人装到不同版本。
- 输入：架构设计师的 .NET 11 SDK 与依赖兼容性评估结论；`npm view` / NuGet 查询结果；[package.json](file:///workspace/FastFrame-onj8b0fk/src/admin/vue-admin/package.json)、各 csproj。
- 交付物：
  1. 版本矩阵表（包名 → 现版本 → 目标版本 → 是否有 net11/TFM 兼容资产 → 备注），后端 + 前端各一份；
  2. 后端 SDK 落地方式结论：`global.json` 固定 SDK 版本（`rollForward` 策略）、或容器/镜像方式；
  3. 前端 `package.json` 目标版本清单（Vue 3 / Vuetify 3 / Vite / @vitejs/plugin-vue / sass / eslint 系列 / 各 UI 依赖）。
- 完成标准：矩阵中每个包都标注了"已验证可用/待验证/不可用"；不可用项必须有替代方案或列入 D 决策；`dotnet --list-sdks` 能列出 11.x（或明确记录该环境仍不可用）。
- 依赖：无代码依赖；受 D01、D03 约束。

#### T02 升级策略与分支/提交纪律确认

- 背景：后端与前端的破坏面完全不同，若混在一个大提交里，无法定位回归来源，也无法回滚单栈。
- 输入：T01 版本矩阵；当前仓库分支状态。
- 交付物：策略说明（一次切换 vs 分层切换、提交粒度、分支命名、回滚点定义）；明确的"禁止项"清单（不推远端、不建 PR、不生成迁移、不交付 SQL）。
- 完成标准：策略经用户确认；每条提交按"可独立编译/可独立构建"切分；回滚点写明对应提交。
- 依赖：T01。

#### T03 后端 TFM → net11.0 与编译选项清理

- 背景：8 个 `net8.0` 项目需统一升到 `net11.0`；同时所有项目带 `EnablePreviewFeatures=true` 与 `LangVersion=preview`，升级后继续保留会造成"语言特性预览开关掩盖兼容问题"，需要显式决策并清理。
- 输入：各 csproj；T01 的 SDK 版本。
- 交付物：全部 csproj 的 TFM 变更；`global.json`；`LangVersion`/`EnablePreviewFeatures` 处理结论与改动；`FastFrame.SourceGenerator`（孤立项目）的处置结论（升级 Roslyn 到与 SDK 匹配的 4.x/5.x，或明确移出构建范围）。
- 完成标准：`dotnet restore` + `dotnet build src/api/FastFrame.sln -c Debug` 0 error；构建日志中无 SDK 版本回退提示；SourceGenerator 若保留则能独立构建。
- 依赖：T01；**前置：.NET 11 SDK 可用**（否则本任务无法验证，只能产出改动草案）。

#### T04 EF Core 11 + Pomelo 适配（不动迁移）

- 背景：`FastFrame.Database` 是数据访问核心，`DataBase.cs` + 迁移快照 + 映射共同决定运行时行为。EF 大版本会改变默认约定、类型映射与查询翻译，而本计划**禁止生成迁移**，因此必须保证"EF 11 下模型与既有快照仍然匹配"，否则会卡在无法通过迁移消化的差异上。
- 输入：`FastFrame.Database.csproj`、[DataBase.cs](file:///workspace/FastFrame-onj8b0fk/src/api/FastFrame.Database/DataBase.cs)、`Migrations/*`、`Mapping/*`、`FmtCommandInterceptor.cs`、`Program.cs` 中的 `UseMySql` 配置、T01 的 Pomelo 结论。
- 交付物：EF Core / Pomelo / EF Tools / Design 的目标版本与配置改动；`ServerVersion` 处理方案（5.6.40 假设是否仍成立）；模型差异清单（若 EF11 产生 pending model changes，逐条列出原因与"改映射回到兼容"的处理方式）；EF 相关编译问题修复。
- 完成标准：
  - `dotnet build` 通过；
  - `git status --porcelain src/api/FastFrame.Database/Migrations` 为空（迁移与快照零改动）；
  - 若 SDK/工具可用，只读执行 `dotnet ef migrations has-pending-model-changes`（**该命令不生成文件**）并记录结果；若存在 pending changes，必须给出处理方案并经用户确认（D02），不得自行生成迁移。
- 依赖：T03、D01。

#### T05 基础设施依赖升级/替换

- 背景：除 EF 外还有一批与运行时强耦合的包，其中多个处于 beta/停更状态，且升级后可能"编译通过但运行期静默失效"（尤其 AOP、缓存、定时任务）。
- 输入：各 csproj 包引用；`Program.cs` 的服务注册与中间件管线；风险清单 R03–R08。
- 交付物：
  1. 依赖升级/替换清单与改动（AspectCore 2.4.0、Hangfire 1.8.6 与 HangFire.Redis.StackExchange 1.9.4-beta、StackExchange.Redis 2.7.4、DistributedLock.Redis 1.0.2、Log4Net provider 7.0.0、Swashbuckle 6.5.0、Mvc.NewtonsoftJson 8.0.0、SignalR Newtonsoft 协议、EPPlus 7.0.1、ZKWeb.System.Drawing 4.0.1、Dapper、System.Linq.Dynamic.Core、MSTest/Test.Sdk）；
  2. 每个高风险包的"替代方案与回退方案"说明（含 API 不兼容点）；
  3. AOP 生效性验证方法（如何证明事务/权限/缓存拦截器在 net11 下仍被代理）。
- 完成标准：`dotnet build` 0 error；无包版本冲突/降级警告；每个替换项都有对应的验证手段，而不是仅"能编译"。
- 依赖：T03；可与 T04 并行，但两者都修改 csproj 时需约定合并顺序，避免冲突。

#### T06 后端编译/单测门禁与启动冒烟

- 背景：需要把"能编译"升级为"能启动、依赖注入能构建、拦截器能生效"。沙箱无 MySQL/Redis，必须把可验证与不可验证边界写清楚，不能把未覆盖当通过。
- 输入：T03/T04/T05 产出；`FastFrame.WebHost` 配置；`FastFrame.Test` 用例清单。
- 交付物：门禁执行记录（命令 + 结果 + 失败原因）；可脱离数据库运行的用例清单与结果；Host 启动冒烟结论（能否构建 DI 容器、能否到监听端口）；未覆盖项清单。
- 完成标准：
  - `dotnet restore` / `dotnet build` / `dotnet test`（可运行子集）全部有明确结果记录；
  - 启动冒烟结论明确（通过 / 因缺 DB 无法完成 / 失败并附日志）；
  - 未覆盖项逐条列出并标注原因（缺 MySQL、缺 Redis）。
- 依赖：T04、T05。

#### T07 前端内核切换（Vue 3 + Vite + 入口/路由/Store/全局 API）

- 背景：Vue 3 的 SFC 编译链、全局 API、路由与状态管理都需要替换；同时 Vuetify 2 的按需加载依赖 `vuetify-loader`（webpack 生态），在 Vite 下无等价物，因此 Vue 3 + Vite + Vuetify 3 在依赖关系上是一个整体，必须按"内核 → UI → 业务页"分层提交，而不能三跳各自为战。
- 输入：`package.json`、`vue.config.js`、`public/index.html`、`src/main.js`、`src/router/*`、`src/store/*`、`src/httpClient/index.js`、`src/utils/index.js`。
- 交付物：
  1. `vite.config.js`（alias `@`、dev server 端口 8081、`/api` `/hub`(ws) `/swagger` `/hangfire` 代理、sass 配置、`vite-plugin-vuetify`）；
  2. 根 `index.html`（替换 `<%= BASE_URL %>` / `htmlWebpackPlugin`，改用 `%BASE_URL%` 与 `VITE_*`）；
  3. 新入口 `createApp`、全局属性（`$http`、`$message`、`$eventBus`）、主题初始化迁移；
  4. Vue Router 4 改造：`createRouter`/`createWebHistory`、`*` 兜底改 `/:pathMatch(.*)*`、`beforeEach` 签名、**动态视图加载改为 `import.meta.glob`**（现为模板字符串动态 import，Vite 无法静态分析）；
  5. Vuex 4 改造：`createStore`；
  6. 事件总线替换：`new Vue()` 无法承载 `$on/$off`，改为独立 emitter（mitt/自实现），并迁移 7 处调用；
  7. 删除 `@babel/polyfill`、`vue-template-compiler`、`vuetify-loader`、CLI 相关依赖。
- 完成标准：`npm ci`（或 `npm install`）成功；`npm run dev` 能启动并渲染空壳页面；`npm run build` 0 error；路由能跳转到至少 3 个真实页面（即使页面内部仍待迁移）；浏览器控制台无未捕获错误。
- 依赖：T02（策略）；与后端 T03–T05 完全并行。

#### T08 Vuetify 3 接入（注册/主题/图标/国际化）

- 背景：现注册方式 `Vue.use(Vuetify,{components})`、`es5/locale`、`icons.iconfont`、运行时直接改 `theme.themes.light.primary` 都是 v2 语义，v3 全部变化。
- 输入：[plugins/vuetify.js](file:///workspace/FastFrame-onj8b0fk/src/admin/vue-admin/src/plugins/vuetify.js)、[main.js](file:///workspace/FastFrame-onj8b0fk/src/admin/vue-admin/src/main.js#L40-L44)、`src/Icons/*`、`src/assets` 样式、`config/index.js`。
- 交付物：`createVuetify` 配置（`icons.defaultSet`、`locale` + `zhHans` 消息、`theme` 定义）；主题色动态切换的 v3 写法（替代直接改 `theme.themes.light.primary`）；Sass 变量/样式入口调整；图标字体依赖替换（`@mdi/font`、`material-design-icons-iconfont` 的取舍）；`v-application` 等根级结构修正。
- 完成标准：空壳应用在 Vuetify 3 下正常渲染；主题色配置项生效且刷新后保持；无 v2 专属 API 调用（`Vue.use(Vuetify`、`es5/locale`、`icons.iconfont`、`theme.themes`）残留。
- 依赖：T07。

#### T09 组件与业务页迁移（89 SFC）

- 背景：存量页面大量使用 v2 布局与列表结构，v3 中 `v-flex`/`v-layout`（迁至 labs 或改用 grid）、`v-list-item-content`/`v-list-item-action`/`v-list-item-avatar`（结构扁平化）、`v-subheader`（→ `v-list-subheader`）、`v-tab-item`（→ `v-window-item`）、`v-data-table` 的 `headers` 结构（`text/value` → `title/key` 等）、`v-lazy`/`v-slide-x-reverse-transition` 等均需改写；同时要清理 Vue 2 专有语法。
- 输入：`src/views/**`（89 SFC）、`src/components/**`（Page/Table/Inputs/Dialog/Trees 等基类组件）、`src/Icons/**`、`src/rules.js`。
- 交付物：
  1. 组件映射清单（v2 组件/属性 → v3 写法 → 影响文件数），按"基础组件 → 公共组件 → 业务页"顺序落地；
  2. Vue 2 语法清理：`.sync` → `v-model:prop`、`$listeners` → `$attrs`/`v-bind`、`slot-scope`/`slot=` → `v-slot`、`$scopedSlots` → `$slots`、`filters` → 方法/计算属性、`beforeDestroy` → `beforeUnmount`；
  3. `components/Page` 基类（ListPageCore/FormPageCore）与 `components/Table` 的适配，保持"生成页面继承基类"的契约不变。
- 完成标准：
  - `npm run build` 通过，且全仓 grep 无 `.sync`、`slot-scope`、`$listeners`、`$scopedSlots`、`Vue.filter`、`v-flex`、`v-layout`、`v-list-item-content`、`v-subheader`、`v-tab-item` 残留；
  - 89 个 SFC 全部能编译；
  - 关键页面（登录、首页、菜单、系统管理列表/表单、流程设计器、OA、聊天）在浏览器可打开且无控制台报错。
- 依赖：T08。可与 T10 并行，但同一文件避免并发修改。

#### T10 前端第三方库替换与构建优化

- 背景：多个依赖只支持 Vue 2 或与 Vue 3 版本不匹配，不替换则业务页无法编译。
- 输入：`package.json`、`src/hubs`、`src/httpClient`、`src/components/**`。
- 交付物：替换清单与改动：`vue-perfect-scrollbar`（Vue2 专用）、`v-calendar` 2 → 3 或替代、`@logicflow/core` 1.2 → 支持 Vue3 的版本/集成方式、`vuedraggable` 2 → 4、`@microsoft/signalr` 3.1 → 新版、`axios` 0.19 → 1.x（拦截器/错误处理/取消请求语义）、`material-design-icons-iconfont` 取舍；构建告警清理（chunk 体积、动态导入）。
- 完成标准：`npm run build` 通过且无"未解析依赖"；SignalR 连接代码在新版客户端下能建立连接（无后端时至少验证到握手请求发出）；axios 拦截器的租户头/token 注入逻辑保持不变。
- 依赖：T07、T08。

#### T11 代码生成模板与基类适配

- 背景：生成器从 `List.vue`/`Add.vue` 模板生成页面并写入 `src/views`，模板产物依赖 `components/Page` 基类。前端迁移后若模板不更新，生成出来的新页面会立刻不可用，等于"代码生成能力"退化。
- 输入：[List.vue](file:///workspace/FastFrame-onj8b0fk/src/api/FastFrame.CodeGenerate/List.vue)、[Add.vue](file:///workspace/FastFrame-onj8b0fk/src/api/FastFrame.CodeGenerate/Add.vue)、`components/Page/index.js` 与基类、`router/areas/**`（路由是数据驱动，不由生成器写入，需确认新增页面能被路由发现）。
- 交付物：模板与基类适配；生成器自身在 net11 下的编译修复；生成契约说明（模板占位符、输出路径、是否需要同步更新 areas 配置）。
- 完成标准：模板产物在 Vue 3 + Vuetify 3 下可编译；基类契约（`makeListPageInheritedFromBaseListPage` / `makeFormPageInheritedFromBaseFormPage`）保持可用；生成器不产出迁移或 SQL。
- 依赖：T09 的基类结构冻结、T06 的后端可编译。

#### T12 生成器端到端验证（后端分层 + Vue 页面）

- 背景：仅"模板能编译"不足以证明生成能力可用，必须真跑一次生成。
- 输入：一个用于验证的实体（建议选无外部依赖的简单实体，或使用测试用例中的实体）；生成器配置。
- 交付物：一次完整生成的记录（生成的后端分层文件 + Vue 页面路径）、生成结果的编译/构建结论、发现的问题清单。
- 完成标准：生成的 C# 能被解决方案编译；生成的 Vue 页面能被 `npm run build` 构建；未产生迁移文件、未产生 SQL；生成物与既有代码风格一致（模板/非模板 partial 边界未被破坏）。
- 依赖：T11。

#### T13 回归测试执行（后端/前端/联调）

- 背景：升级的验收标准是"业务功能与代码生成能力保持可用"，必须按功能域回归，而不是只看构建成功。
- 输入：T06、T10、T12 的可运行产物；本计划第五节的回归矩阵。
- 交付物：回归报告（用例 → 环境 → 结果 → 证据）；未覆盖项与原因；缺陷单列表（分级）。
- 完成标准：回归矩阵中每个域都有明确结论（通过/失败/未覆盖+原因）；失败项全部进入缺陷单；未覆盖项经用户确认。
- 依赖：T06、T10、T12。

#### T14 缺陷修复迭代与复测

- 背景：大版本升级的缺陷通常成批出现且互相掩盖，需要固定循环，避免无限返工。
- 输入：T13 缺陷单。
- 交付物：修复提交（按栈分离）；复测记录；回归结论更新。
- 完成标准：阻断级/严重级缺陷清零；一般级缺陷有明确处理结论（修复或转为遗留并说明影响）；复测覆盖原失败用例 + 关联用例。
- 依赖：T13。

#### T15 版本收口

- 背景：升级类项目最容易"改完就散"，需要形成可交付、可回滚、可复盘的收口物。
- 输入：T13/T14 结果、版本矩阵终版、缺陷遗留。
- 交付物：交付清单（改动范围、版本矩阵、门禁记录）、遗留问题与风险清单、回滚方案（分支/提交级）、下一版本输入建议。
- 完成标准：交付清单中每一项都有证据链接；遗留问题均有责任人与影响说明；回滚路径经演练确认（本地切回即可）。
- 依赖：T14。

---

## 四、串并行编排与里程碑

### 4.1 依赖关系

```
阶段0   T01 版本矩阵 ──► T02 策略/纪律
                │
                ├───────────────► 后端泳道 ─────────────────┐
                │   T03 TFM/SDK ──► T04 EF/Pomelo ──┐        │
                │        └────────► T05 依赖升级 ────┴─► T06 后端门禁
                │                                            │
                └───────────────► 前端泳道 ─────────────────┤
                    T07 Vue3+Vite ──► T08 Vuetify3 ──► T09 页面迁移
                            └────────► T10 第三方库 ──────────┤
                                                             │
                                         T11 生成器适配 ◄────┘（需 T09 基类冻结 + T06）
                                                │
                                                ▼
                                         T12 生成器闭环 ──► T13 回归 ──► T14 修复循环 ──► T15 收口
```

### 4.2 串行 / 并行判定

| 关系 | 说明 |
|---|---|
| 必须串行（栈内） | T03→T04、T03→T05（均改 csproj，需约定先后）、T07→T08→T09、T11→T12、T13→T14→T15 |
| 可并行（栈间） | 后端 T03–T06 与前端 T07–T10 完全并行 |
| 可并行（栈内） | T04 与 T05（不同关注点，需约定 csproj 合并顺序）；T09 与 T10（不同文件为主，需避免同文件并发） |
| 汇合点 | T11 必须等 T09 的基类结构冻结 + T06 后端可编译，否则模板会随基类反复返工 |
| 强制前置 | .NET 11 SDK 就绪 → 否则后端泳道只产出改动草案，不得宣称完成 |

### 4.3 里程碑与出口条件

| 里程碑 | 内容 | 出口条件 |
|---|---|---|
| M0 决策与前置 | T01、T02；SDK 就绪；D01/D03 拍板 | 版本矩阵冻结；`dotnet --list-sdks` 有 11.x；Pomelo 策略有结论 |
| M1 后端可用 | T03–T06 | `dotnet build` 0 error；可运行用例通过；Migrations 零改动；启动冒烟结论明确 |
| M2 前端可跑 | T07、T08 | `npm run dev` 可访问；空壳 + 主题 + 至少 3 个真实路由可打开；`npm run build` 通过 |
| M3 存量页面迁移完成 | T09、T10 | 89 SFC 全编译；禁用写法 grep 清零；关键页面可交互 |
| M4 生成能力闭环 | T11、T12 | 一次真实生成的后端 + Vue 产物均可编译/构建；无迁移/SQL 产出 |
| M5 回归与收口 | T13–T15 | 阻断/严重缺陷清零；回归报告 + 交付清单 + 回滚方案就绪 |

> 注：M1 与 M2/M3 并行推进，M1 受 SDK 阻塞时不得阻塞 M2/M3 启动，但 M5 不得在 M1 缺失的情况下判定通过。

---

## 五、质量门禁

### 5.1 分阶段门禁

| 门禁 | 阶段 | 验证方式 | 通过标准 | 环境缺失时的替代与未覆盖项 |
|---|---|---|---|---|
| G0 前置 | M0 前 | `dotnet --list-sdks`；`npm ping`；`npm config get registry` | SDK 11.x 可用；registry 可达 | 无替代。SDK 缺失 → 后端门禁标记"未验证"，不得进入 M1 |
| G1 后端构建 | T03/T04/T05 后 | `dotnet restore src/api/FastFrame.sln` + `dotnet build src/api/FastFrame.sln -c Debug` | 0 error，无包版本降级/冲突警告 | 无替代。缺 SDK 时只能做代码审查，结论记为"未验证" |
| G2 后端测试 | T06 | `dotnet test src/api/FastFrame.Test/FastFrame.Test.csproj -c Debug --no-build` | 可运行用例全绿；依赖 DB 的用例显式跳过并记录 | 缺 MySQL：跳过依赖持久化用例，改以"编译 + DI 容器构建 + 无 DB 启动冒烟"替代；未覆盖：登录鉴权、CRUD、事务、工作流持久化 |
| G3 前端依赖与构建 | T07–T10 | `npm ci`（或 `npm install`）+ `npm run build` | 安装无 peer 冲突（或冲突已记录并处理）；构建 0 error | 缺后端：代理请求失败不影响构建门禁；未覆盖：接口联调 |
| G4 静态检查 | T09/T10 | `npm run lint`（ESLint 升级后）+ 禁用写法 grep | lint 0 error；grep 结果为空 | 无替代 |
| G5 生成器闭环 | T12 | 实际执行生成 + 对产物执行 build/构建 | 后端产物编译通过、Vue 产物构建通过 | 无替代 |
| G6 功能回归 | T13 | 回归矩阵 + 浏览器冒烟 | 关键域全部通过，或失败项已转缺陷 | 缺 MySQL/Redis：以编译、静态检查、构建、无 DB 冒烟替代；未覆盖项必须在报告中列明并经用户确认 |

门禁命令清单（后端）：
- `dotnet restore src/api/FastFrame.sln`
- `dotnet build src/api/FastFrame.sln -c Debug --no-restore`
- `dotnet test src/api/FastFrame.Test/FastFrame.Test.csproj -c Debug --no-build`
- 只读模型一致性（可选，不生成文件）：`dotnet ef migrations has-pending-model-changes --project src/api/FastFrame.Database`

门禁命令清单（前端）：
- `npm ci`（首次切换依赖后使用 `npm install` 生成新 lock，再以 `npm ci` 验证可复现）
- `npm run build`
- `npm run lint`
- 禁用写法检查：`grep -rn "Vue.filter\|\.sync=\|slot-scope\|\$listeners\|\$scopedSlots\|<v-flex\|<v-layout\|v-list-item-content\|v-subheader\|v-tab-item" src/admin/vue-admin/src`

约束型门禁（每个里程碑都执行）：
- `git status --porcelain src/api/FastFrame.Database/Migrations` 必须为空；
- `git diff --name-only` 中不得出现 `*.sql`；
- 不得执行 `dotnet ef migrations add` / `database update`；
- 不 push、不建 PR（`git log origin/<branch>..HEAD` 应保持本地未推送状态）。

### 5.2 回归矩阵（G6）

| 功能域 | 验证点 | 无 MySQL/Redis 时 |
|---|---|---|
| 登录/验证码/多租户 | 登录、验证码图片、租户切换 | 未覆盖（需 DB + Redis） |
| 菜单与权限 | 动态路由、按钮权限 | 前端可验证路由与渲染；权限判定未覆盖 |
| 列表/表单 CRUD | 增删改查、分页、搜索、列设置 | 未覆盖 |
| 导入导出 | EPPlus 导出、模板导入 | 未覆盖（需 DB + 文件系统） |
| 工作流 | 设计器加载、流程发起与审批 | 设计器前端可验证；运行时未覆盖 |
| OA/资料库 | 上传、预览、权限 | 未覆盖 |
| 站内消息/SignalR | 连接、收发、在线状态 | 未覆盖（需后端 + Redis） |
| 定时任务 | Hangfire 面板、任务执行 | 未覆盖（需 Redis） |
| 缓存/分布式锁 | 缓存命中、锁互斥 | 未覆盖（需 Redis） |
| 代码生成 | 生成后端分层 + Vue 页面 | 可覆盖（编译/构建级） |

### 5.3 回归不通过时的迭代循环

1. 分诊：按"阻断（无法构建/无法启动）→ 严重（核心功能不可用）→ 一般（局部异常/样式）"定级。
2. 归属：按栈归到后端/前端/生成器，跨栈问题先定位是契约变化还是实现缺陷，避免互相甩单。
3. 修复：单次修复只解决一类问题，保持提交可独立编译。
4. 复测：原失败用例 + 受影响关联用例；门禁全量重跑（不接受只跑单点）。
5. 熔断：同一门禁连续 3 轮未收敛，停止局部修补，升级为方案级问题（回到 D 决策或调整顺序/换实现路径），由用户确认。
6. 记录：每轮保留门禁输出，作为最终交付证据。

---

## 六、风险清单

| ID | 风险 | 概率/影响 | 依据 | 应对 |
|---|---|---|---|---|
| R01 | Pomelo 无 EF Core 11 稳定版 | 高/致命 | 现用即 `8.0.0-beta.2`，该项目历史上大版本滞后 | D01 四选一：等待官方版本 / 自编译适配 / 换 MySQL 官方 EF Provider / 运行时先升 net11 而 EF 暂留 8.x；未定案前 T04 不启动 |
| R02 | EF 11 默认约定变化导致模型与既有快照不一致 | 中/高 | 禁止生成迁移，差异无法用迁移消化 | 先只读执行 `has-pending-model-changes`；有差异则改映射/配置回到兼容，或由用户决策（D02） |
| R03 | AspectCore 2.4.0 在 net11 下代理失效 | 中/高 | 通过 `UseServiceProviderFactory` 替换容器；AOP 承担事务/权限/缓存 | 增加"代理生效"专项验证（接口实现类型、拦截器日志）；失效则评估替换为内置 DI + 显式装饰 |
| R04 | HangFire.Redis.StackExchange `1.9.4-beta` 停更 | 中/中 | beta 版本，长期无稳定版 | 评估替代 Redis 存储实现；保留回退到原版本 |
| R05 | `ZKWeb.System.Drawing` 在 Linux/net11 不可用 | 中/高 | 6 处使用（验证码、滑动验证、Excel 导出等） | 评估 SkiaSharp/ImageSharp 替换；先确认调用面再改 |
| R06 | EPPlus 7→8 许可与 API 变化 | 中/中 | EPPlus 5+ 为 Polyform 非商业许可 | 由用户决策（D05）；可选保留 7.x 或替换 |
| R07 | Log4Net provider / Swashbuckle 版本滞后 | 中/低 | `Microsoft.Extensions.Logging.Log4Net.AspNetCore 7.0.0`、Swashbuckle 6.5 | 验证 net11 兼容；必要时改直连 log4net 或升级 Swashbuckle 至新 OpenApi 模型 |
| R08 | MySQL 5.6.40 不被新版连接器支持 | 中/高 | 代码硬编码 `ServerVersion.Parse("5.6.40")` | 决策 D06（保留 5.6 需锁定连接器版本；或升级服务端） |
| R09 | Vuetify 3 组件语义变更面大 | 高/高 | 40+ 组件写法、`v-data-table` headers、主题 API 全变 | 先建映射清单再批量改；按"基础→公共→业务"分层提交 |
| R10 | Vite 无法解析模板字符串动态 import | 高/高 | 路由按 `@/views/${area}/${key}/${page}.vue` 动态导入 | 改 `import.meta.glob` 并保留按需加载；用真实路由验证 |
| R11 | EventBus 依赖 Vue 实例 `$on/$off` | 高/高 | `new Vue()` + 7 处调用 | 换独立 emitter；全量替换后 grep 清零 |
| R12 | axios 0.19→1.x 语义变化 | 中/中 | 拦截器、错误对象、取消请求差异 | 回归登录/token/租户头注入路径 |
| R13 | 生成器模板与基类强耦合 | 中/高 | 模板产物直接继承 `components/Page` 基类 | T11 等基类冻结后再改；T12 用真实生成验证 |
| R14 | 任务环境无 .NET SDK | 确定/高 | `dotnet` 不存在 | 由用户/基础设施提供 .NET 11 SDK；否则后端门禁记为"未验证"，不得宣称通过 |
| R15 | 前端仅支持 Vue2 的依赖 | 高/中 | `vue-perfect-scrollbar`、`v-calendar@2`、`vuedraggable@2`、`@logicflow@1.2`、`@microsoft/signalr@3.1` | 按 T10 清单替换；不可替换则改造为自研轻量组件 |
| R16 | 无视觉基线，样式回归不可判定 | 高/中 | 无截图基线、无视觉测试 | 由用户确认可接受的视觉差异范围（D04）；关键页人工核对 |

---

## 七、需要用户决策的点

| ID | 决策点 | 选项 | 不决策的后果 |
|---|---|---|---|
| D01 | EF/Pomelo 路线 | ①等 Pomelo 官方 ②自编译 fork ③换 MySQL 官方 Provider ④运行时先升 net11、EF 暂留 8.x | T04 无法启动，后端升级卡死 |
| D02 | 若 EF11 导致模型与快照不一致 | ①改映射保持兼容（推荐） ②例外允许生成迁移（违背当前约束） ③暂缓 EF 升级 | 无法在"不生成迁移"约束下收敛 |
| D03 | Vuetify 目标版本 | 执行时最新稳定版（3.x 或届时 4.x）；需锁定具体版本 | 迁移范围不可估，返工风险高 |
| D04 | 视觉/交互差异容忍度 | 允许布局类组件改造带来的像素级差异；或要求逐页完全一致 | 页面迁移无法验收 |
| D05 | EPPlus 许可 | 保留 7.x / 升级 8.x（非商业许可）/ 换其他导出库 | 导出功能可能被迫停工 |
| D06 | MySQL 服务端版本 | 维持 5.6 并锁定连接器 / 升级到 8.0+ | 连接器升级后可能运行期失败 |
| D07 | 切换方式 | 后端与前端各自单分支、分层提交（推荐）；或一次性大切换 | 无法定位回归来源、无法单栈回滚 |
| D08 | 代码生成器范围 | 生成产物同步迁移到 Vue 3（推荐）；或仅保证后端生成可用 | "代码生成能力可用"的验收口径不清 |

> 已按约束默认执行、无需再确认的项：不推远端、不建 PR、不改历史迁移、不生成迁移、不交付 SQL；数据库结构与 EF 命令由用户执行。

---

## 八、交付物与范围边界

### 8.1 本计划的交付物

1. 本执行计划文档（任务、编排、门禁、风险、决策）；
2. 任务总览表（可直接作为派发依据）；
3. 里程碑出口条件与门禁命令清单；
4. 风险与决策清单（待用户拍板项）。

### 8.2 本计划不做的事

- 不修改任何代码、csproj、package.json；
- 不生成迁移、不提供 SQL、不改历史迁移；
- 不安装依赖、不执行构建（本次为规划阶段）；
- 不推送远端、不创建 PR。

### 8.3 执行阶段的交付物（预定义）

- 后端：TFM 与依赖改动、编译/测试报告、启动冒烟结论、迁移零改动证明；
- 前端：`vite.config.js`、新入口与路由/Store、Vuetify 3 配置、89 SFC 迁移结果、构建与 lint 报告；
- 生成器：模板与基类适配、一次真实生成的闭环证据；
- 收口：回归报告、缺陷遗留清单、交付清单、回滚方案。
