# FastFrame 技术栈升级 版本交付报告

- 仓库：FastFrame
- 基线提交：`acb2db2c`
- 报告日期：2026-12-18
- 范围：`src/api`（后端 8 个项目 + 代码生成器）、`src/admin/vue-admin`（管理端前端）
- 升级目标：.NET 8 → .NET 11；Vue 2 → Vue 3；Vuetify 2 → 最新稳定版；Vue CLI → Vite

---

## 一、结果与范围

### 1.1 最终补丁

| 项目 | 内容 |
|---|---|
| 文件数 | 121 个 |
| 体积 | 957,708 字节 |
| SHA-256 | `cf1522e739b76cc20aa913292715b72a03690d579a1c95e7bea33d3b49cb0715` |
| 基线 | `acb2db2c`（干净基线上 `git apply` 成功） |
| 迁移文件 | 无新增、无修改，`Migrations/**` 零改动 |

### 1.2 后端

8 个项目目标框架统一由 `net8.0` 升级为 `net11.0`。

| 依赖 | 升级前 | 升级后 |
|---|---|---|
| EF Core | 8.0.0 | 10.0.12 |
| MySQL 提供程序 | Pomelo `8.0.0-beta.2` | 移除，改用 Oracle `MySql.EntityFrameworkCore` 10.0.12（`MySql.Data` 26.10.0） |
| Swashbuckle | 6.5.0 | 11.0.1 |
| Mvc.NewtonsoftJson / SignalR.NewtonsoftJson / Configuration 等 | 8.0.0 | 11.0.1 |

以下依赖保持不变：

| 依赖 | 版本 |
|---|---|
| StackExchange.Redis | 2.7.4 |
| Hangfire | 1.8.6 |
| AspectCore | 2.4.0 |
| Dapper | 2.1.21 |
| EPPlus | 7.0.1 |
| MSTest | 3.1.1 |

### 1.3 前端

约 100 个前端文件发生改动。

| 依赖 | 升级前 | 升级后 |
|---|---|---|
| Vue | 2.7.16 | 3.5.47 |
| Vuetify | 2.7.2 | 4.4.1 |
| 构建工具 | Vue CLI 4.5.19 | Vite 8.4.4（`@vitejs/plugin-vue` 6.1.1） |
| Vue Router | 3.x | 4.6.5 |
| Vuex | 3.x | 4.1.0（未引入 Pinia） |
| 事件总线 | Vue 实例 | mitt 3.0.1 |
| v-calendar | 2.x | 3.1.2 |

### 1.4 代码生成器

- `Add.vue`、`List.vue` 模板与 `VueJsCodeBuilder` 已适配 Vue 3 / Vuetify 4；
- 页面模板改用 `@/components/Page` 别名导入；
- 保留 `area` / `name` / `direction` 结构与原有生成能力；
- 以 OaLeave 抽样生成 6 个产物，编译与 lint 均通过。

---

## 二、验证结论

### 2.1 构建与测试

| 验证项 | 方式 | 结果 |
|---|---|---|
| 后端编译 | Debug / Release 构建 | 0 警告、0 错误 |
| 后端单测 | MSTest 17 例 | 8 通过 / 9 失败，与基线逐项一致，无新增失败 |
| 前端依赖 | `npm install` | 通过 |
| 前端构建 | `npm run build` | 通过 |
| 前端静态检查 | `npm run lint` | 通过 |

### 2.2 前端页面验证

| 验证项 | 结果 |
|---|---|
| `/login` 页面 | HTTP 200；1440×900 下登录卡片偏差 dx=0、dy=0 |
| 权限弹窗 | `.v-tabs-window` 高度 450/482px，内容完整 |
| `/user/list` 列表页 | 表格 x=435、y=141、w=977、h=705，树与表格并排显示 |
| 输入组件无匹配项 | 无 `ReferenceError` |
| 组件解析 | 无未解析组件告警 |

### 2.3 静态扫描

以下模式扫描结果均为 0：

| 扫描项 | 命中数 |
|---|---|
| `v-list-item-action` / `v-list-item-icon` / `v-list-item-avatar` / `v-list-item-content` / `v-list-item-group` | 0 |
| `v-data-table__wrapper` | 0 |
| 非 `v-theme--` 形式的 `theme--light` / `theme--dark` | 0 |
| `Pomelo` / `UseMySql(` / `ServerVersion.Parse` | 0 |

### 2.4 数据库相关

- `Migrations/**` 零改动；
- 未执行任何 `dotnet ef` 命令，未执行任何 DDL。

---

## 三、破坏性变更与行为差异

### 3.1 数据库提供程序替换（需重点关注）

- Pomelo 的 `MySql:CharSet` 等注解不被 Oracle 提供程序识别，**新建库 DDL 不再带显式字符集与表注释**，将采用落库默认值，建议库级默认字符集使用 `utf8mb4`。
- 既有迁移、历史表结构、真实 SQL 方言均需在 MySQL 环境中验证。

### 3.2 Vuetify 4（MD3）

- 间距、圆角、部分工具类与 Vuetify 2 不完全一致；
- 已迁移移除的组件（`v-list-item-action` 等），并补充兼容样式。

### 3.3 Vue 3

- 事件总线改为 mitt，Vuex 升级至 4，Router 升级至 4；
- 业务代码保留 Options API，未做组件写法重写；
- 生成器输出的页面已改为 Vue 3 / Vuetify 4，**外部自定义生成模板需同步调整**。

### 3.4 其他

- EPPlus 维持 7.0.1，许可方案未变。

---

## 四、需要用户执行的命令

本次无新增或修改的 EF 迁移，**无需执行任何 EF 迁移命令**。

1. 在本地 `acb2db2c` 基线上应用补丁（或按团队流程合入本地分支）：

   ```bash
   git apply final-upgrade.patch
   ```

2. 后端构建（.NET SDK 11.0.101）：

   ```bash
   dotnet restore
   dotnet build
   ```

3. 前端构建：

   ```bash
   npm install && npm run build
   ```

---

## 五、未覆盖项与风险

### 5.1 环境缺失导致的未覆盖项

当前验证环境无 MySQL、无 Redis，以下均**未验证**：

- 真实数据库连接与查询翻译；
- 迁移执行；
- Hangfire 与 Redis 相关能力；
- AspectCore 运行时行为；
- Swagger 实际生成；
- EPPlus 导出；
- Linux 下 GDI 验证码。

### 5.2 功能与性能

- 权限保存、通知菜单、主题切换等真实后端交互未验证；
- Vuetify 全量引入导致构建体积偏大。

### 5.3 仓库与基线问题

- 仓库仍跟踪部署口令与 RSA 私钥，建议移除并轮换；
- 基线缺少 `TeeVue.vue`。

### 5.4 测试失败说明

`TestCRUD` / `TestRegist` 的失败根因为测试宿主未注册 `IOptionsMonitor<IdentityConfig>`，且无 DB / Redis，属**既有测试基础设施问题**，与本次升级无关。

---

## 六、复盘与下一版本建议

1. **补齐真实环境回归**：先在 MySQL 8 + Redis 环境做完整业务回归，重点验证 Oracle Provider 对历史迁移表的兼容性、类型映射与 SQL 方言差异。
2. **处理运行依赖**：确认 EPPlus 许可方案；补齐 Linux GDI（`libgdiplus`）运行依赖。
3. **安全整改**：移除仓库中的部署口令与 RSA 私钥并完成轮换。
4. **体积优化**：Vuetify 改为按需加载。
5. **测试与页面完善**：完善测试夹具（注册所需配置项、提供可用的 DB / Redis 替代），补齐缺失页面。

---

## 七、交付物清单

| 交付物 | 说明 |
|---|---|
| `final-upgrade.patch` | 121 个文件、957,708 字节，SHA-256 `cf1522e7…0715`，可在 `acb2db2c` 干净基线应用 |
| 本报告 | 升级范围、验证结论、破坏性变更、用户操作、风险与后续建议 |

> 本次交付不含 SQL 脚本，不含迁移文件；数据库变更与 EF 命令由用户在本地环境执行。
