# FastFrame 技术栈升级可行性评估与技术方案

- 评估对象：FastFrame 仓库（默认分支 `master`，本地检出 `trae/agent-8118aa32fe29ab34`），根目录 `/workspace/FastFrame-vfyabkv5`
- 评估方式：只读分析 + 在 `/tmp` 副本中做安装/构建/探针实验；未修改仓库源码、未提交、未推送、未执行任何 DDL
- 评估时间：2026-12-18（沙箱 Debian 13 / x86_64，Node v22.23.4 / npm 10.9.9）
- 结论口径：**只写实测到的结果**；未实测的内容在"待验证项"中单独列出

---

## 0. 结论摘要

1. **.NET 11 可行，但不是主要障碍**：`dotnet-install.sh --channel 11.0` 在沙箱内成功安装 **SDK 11.0.101 / Runtime 11.0.1 / ASP.NET Core 11.0.1**。只把 8 个项目的 `TargetFramework` 从 `net8.0` 改为 `net11.0`（包版本一个不动）即可 **0 error 构建通过**（仅 6 条 NU1510 警告）。
2. **MySQL ORM 是硬阻塞**：Pomelo 最新稳定版仅 **9.0.0**，其依赖区间为 `Microsoft.EntityFrameworkCore.Relational [9.0.0, 9.0.999]`，即**只支持 EF Core 9**。实测 `EF Core 11.0.1 + Pomelo 9.0.0` 在运行期直接抛 `MissingMethodException`。Pomelo 的 EF Core 10 支持 issue（#2007/#2050/#2022）截至 2026-11 仍为 open，无发布时间表。因此"**net11.0 + EF Core 11 + MySQL**"当前不可行。
3. **基线本身不可编译/不可构建**：后端 `OaLeaveDto.template.cs` 生成物出现重复 `Days` 属性（CS0102、CS0029）；前端全新安装后 `v-calendar/lib/components/date-picker.umd` 路径已不存在导致 `npm run build` 失败；仓库内 `package-lock.json` 的下载地址指向已过期证书的淘宝镜像（`CERT_HAS_EXPIRED`），`npm ci` 不可用。**升级前必须先修基线**。
4. **前端是"重写级"迁移**：Vue 2.7.16 / Vuetify 2.7.2 / Vue CLI 4.5.19，共 89 个 `.vue`（模板 10,699 行）+ 50 个 `.js`（14,777 行，其中图标映射 7,452 行），75 种 `v-*` 组件、12 个函数式组件、旧 `slot-scope` 语法、7 处 `.sync`、`new Vue()` 事件总线、`$listeners/$attrs` 反射式上下文、模板字符串动态 `import`。npm 上最新稳定 Vuetify 主版本为 **4（4.4.1）**，Vuetify 3 末版为 3.13.8。
5. **建议路线**：分两条并行工作流——后端先 `net11.0` 落地、ORM 走"EF Core 9 + Pomelo 9"或"切 Oracle MySQL 提供程序"二选一；前端先上 Vite（保留 Vue 2），再整体迁 Vue 3 + Vuetify 4，最后回补代码生成器模板。**EF Core 11 不应作为硬目标**，除非接受更换数据库提供程序。

---

## 1. .NET 11 SDK 可行性（实测）

### 1.1 安装命令与结果

```bash
curl -sSL -o /tmp/dotnet-install.sh https://dot.net/v1/dotnet-install.sh
chmod +x /tmp/dotnet-install.sh
/tmp/dotnet-install.sh --channel 11.0 --install-dir /tmp/dotnet11 --no-path
```

安装输出（关键行）：

```
dotnet-install: Attempting to download using aka.ms link https://builds.dotnet.microsoft.com/dotnet/Sdk/11.0.101/dotnet-sdk-11.0.101-linux-x64.tar.gz
dotnet-install: Remote file ... size is 211478232 bytes.
dotnet-install: Installed version is 11.0.101
dotnet-install: Installation finished successfully.
```

```bash
export DOTNET_ROOT=/tmp/dotnet11 PATH=/tmp/dotnet11:$PATH
dotnet --version      # 11.0.101
dotnet --list-sdks    # 11.0.101 [/tmp/dotnet11/sdk]
dotnet --list-runtimes
# Microsoft.AspNetCore.App 11.0.1
# Microsoft.NETCore.App 11.0.1
```

为做 net8/net11 对照，另装 net8 运行时到同一 root：

```bash
/tmp/dotnet-install.sh --channel 8.0 --runtime dotnet --install-dir /tmp/dotnet11 --no-path
# 之后 dotnet --list-runtimes 同时含 Microsoft.NETCore.App 8.0.34 与 11.0.1
```

### 1.2 版本与支持周期（`releases-index.json` 实测）

| 渠道 | 最新 SDK | 最新运行时 | 支持阶段 | EOL |
|---|---|---|---|---|
| 11.0 | 11.0.101 | 11.0.1 | active（STS） | 2028-11-14 |
| 10.0 | 10.0.405 | 10.0.16 | active（LTS） | 2028-11-14 |
| 9.0 | 9.0.321 | 9.0.23 | **eol** | 2026-11-10 |
| 8.0 | 8.0.428 | 8.0.34 | **eol** | 2026-11-10 |

> 关键事实：**当前基线 net8.0 已过 EOL（2026-11-10）**，升级有安全合规价值；但 .NET 11 是 STS，EOL 与 .NET 10 LTS 同日（2028-11-14）。
> SDK 11 能构建 net8.0 目标（目标包从 NuGet 还原），实测基线 net8 构建成功，因此可"先装 SDK 11、暂不换 TFM"平滑过渡。

---

## 2. 后端依赖兼容矩阵（NuGet 实测）

查询方式：`https://api.nuget.org/v3-flatcontainer/{id}/index.json` 取版本，`.../{id}/{version}/{id}.nuspec` 取 TFM 与依赖。数据截取时间 2026-12-18。

| 包 | 项目当前 | 最新稳定 | 包内 TFM | 关键依赖约束 | net11.0 结论 |
|---|---|---|---|---|---|
| Microsoft.EntityFrameworkCore | 8.0.0 | **11.0.1** | net11.0 | — | 可用 |
| Pomelo.EntityFrameworkCore.MySql | 8.0.0-beta.2 | **9.0.0**（无更高，含预发布） | net8.0 | `EFCore.Relational [9.0.0, 9.0.999]` | **不支持 EF Core 10/11**；可跑在 net11 运行时上 |
| MySql.EntityFrameworkCore（Oracle，未引用） | — | 10.0.12 / 11.0.0-preview | net8.0/9.0/10.0（preview 含 net11.0） | EF Core 8.0.31 / 9.0.20 / 10.0.12（preview 组为 EF 11 preview） | **唯一能配 EF Core 10 的稳定 MySQL 提供程序** |
| AspectCore.Core / .Extensions.Reflection | 2.4.0 | **3.0.0** | net6.0/8.0/9.0/10.0 | — | 无 net11 资产，走 net10 资产（编译通过） |
| AspectCore.Extensions.DependencyInjection | 2.4.0 | **3.0.0** | net6.0/8.0/9.0/10.0 | net10 组依赖 MEDI 10.0.0 | 同上（编译通过） |
| Hangfire.Core / Hangfire.AspNetCore | 1.8.6 | **1.8.25** | netstandard2.0 / netcoreapp3.0 | — | 可用（netstandard2.0 资产） |
| HangFire.Redis.StackExchange | 1.9.4-beta | **1.14.0** | netstandard2.0 | Hangfire.Core 1.8.18、StackExchange.Redis 2.8.31 | 可用 |
| StackExchange.Redis | 2.7.4 | **3.5.15**（4.0.237-alpha） | net8.0/net10.0 | — | 可用，但 **API 破坏**（见下） |
| DistributedLock.Redis | 1.0.2 | **1.1.1** | netstandard2.0/2.1 | StackExchange.Redis 2.7.33 | 可用（与 SER 3.x 共存的运行期行为需回归） |
| EPPlus | 7.0.1 | **8.7.4** | net8.0/9.0/10.0 | — | 可用，但 **8.x 强制许可 API**，实测抛 `LicenseNotSetException` |
| Swashbuckle.AspNetCore | 6.5.0 | **11.0.1** | **net10.0/net11.0（仅）** | Microsoft.OpenApi 2.x | 可用，但 **命名空间/引用类型破坏**；不再支持 net8 |
| Microsoft.AspNetCore.Mvc.NewtonsoftJson | 8.0.0 | **11.0.1** | net11.0 | — | 可用 |
| Microsoft.AspNetCore.SignalR.Protocols.NewtonsoftJson | 8.0.0 | **11.0.1** | net11.0 | — | 可用 |
| Microsoft.Extensions.Logging.Log4Net.AspNetCore | 7.0.0 | **10.0.0** | 至 net10.0 | log4net 3.3.0 | 可用 |
| Microsoft.Extensions.*（DI/Hosting/Options 等） | 8.0.0 | **11.0.1** | net11.0 | — | 可用；net11 起提示 NU1510（可移除显式引用） |
| System.Linq.Dynamic.Core | 1.3.6 | **1.8.1** | 含 **net11.0** 资产 | — | 可用 |
| Dapper | 2.1.21 | **2.1.100** | net10.0 | — | 可用 |
| ZKWeb.System.Drawing | 4.0.1 | **4.0.1（唯一版本）** | netstandard2.0 | — | 编译可用；**Linux 运行期 GDI 初始化失败**（实测） |
| Funcular.DotNetCore.IdGenerators.Net | 1.0.0 | 1.0.0（唯一版本） | — | — | 无更高版本可选，需回归 |
| AwaitableCompletionSource | 1.0.0 | 1.0.0（唯一版本） | — | — | 同上 |
| MSTest.TestFramework / TestAdapter | 3.1.1 | **4.5.3** | — | — | 可用；4.x 分析器会暴露既有测试缺陷 |
| Microsoft.NET.Test.Sdk | 17.8.0 | **18.13.0** | — | — | 可用 |
| Microsoft.CodeAnalysis.CSharp | 3.9.0 | 未核对最新 | netstandard2.0 | — | 该项目 `FastFrame.SourceGenerator` **不在 .sln 内**，对主构建无影响 |

### 2.1 明确"尚不支持 net11.0 / EF Core 11"的项

| 项 | 实测/查证 | 影响 | 可选方案（不实施，仅给选项） |
|---|---|---|---|
| **Pomelo 9.0.0 vs EF Core 10/11** | nuspec 依赖区间 `[9.0.0, 9.0.999]`；EF 11 时构建仅 1 条 NU1608，运行期 `MissingMethodException: Microsoft.EntityFrameworkCore.Diagnostics.AbstractionsStrings.ArgumentIsEmpty` | MySQL 无法使用 EF Core 10/11 | A. 用 EF Core 9 + Pomelo 9（实测可用）；B. 换 Oracle `MySql.EntityFrameworkCore` 10.0.12 配 EF Core 10；C. 等 Pomelo（issue #2007 等 open）；D. 换库（PostgreSQL/SQL Server 官方提供程序） |
| **AspectCore 3.0.0** | 无 net11.0 资产（最高 net10.0） | 编译可过，AOP 拦截器在 net11 运行期未验证 | 保留 3.0.0 走 net10 资产并做拦截器冒烟；或减少对 AOP 依赖 |
| **Swashbuckle 11.0.1** | TFM 仅 net10/net11 | 一旦升级就无法再回退到 net8 目标 | 与 TFM 决策绑定；或暂留 6.5.0（net8 兼容） |
| **EPPlus 8.7.4** | 运行期抛 `LicenseNotSetException`（实测） | Excel 导出功能不可用 | 购买商业授权并设置 `ExcelPackage.License`；或保留 EPPlus 7；或换 ClosedXML/MiniExcel（需评估） |
| **ZKWeb.System.Drawing 4.0.1** | `new Bitmap(...)` → `TypeInitializationException`（缺 libgdiplus，实测） | 滑动验证码在 Linux 容器不可用（**与升级无关的既有问题**） | 容器装 libgdiplus；或换 SkiaSharp/ImageSharp 重写验证码 |
| **MSTest 4.x** | 分析器报 `MSTEST0014`（`Test_UserPassword.cs:9` DataRow 参数数与方法参数数不匹配） | 该用例本来就在失败（见 §3.4） | 先修测试代码，再升级 MSTest |

---

## 3. 后端实测实验（在 `/tmp` 副本中进行，仓库零改动）

副本路径：`/tmp/ffbuild`（基线）、`/tmp/ffbuild11`（仅改 TFM）、`/tmp/ffbuild11b`（TFM + 全量包升级）。统一使用 SDK 11.0.101。

### 3.1 实验一：基线 net8.0（SDK 11 构建）

`dotnet build FastFrame.sln` 结果：**失败**

```
FastFrame.Application/OA/OaLeave/Dto/OaLeaveDto.template.cs(178,19): error CS0102: 类型"OaLeaveDto"已经包含"Days"的定义
```

删除重复属性后继续：

```
FastFrame.Application/OA/OaLeave/OaLeaveService.template.cs(52,15): error CS0029: 无法将类型"decimal?"隐式转换为"FastFrame.Entity.ValueRange<int>"
```

两处同源：生成器把字段 `Days` 同时生成为 `ValueRange<int>`（161-173 行）与 `Decimal?`（178 行）。把 178 行与 Service 中的 `Days = _oaLeave.Days,` 去掉后：

```
已成功生成。0 个警告 0 个错误
```

> 这是**升级前必须修的基线缺陷**，且说明"生成物未被 CI 编译验证"。

### 3.2 实验二：仅把 TFM 改为 net11.0（包版本不动）

`<TargetFramework>net11.0</TargetFramework>` × 8 个项目（`FastFrame.SourceGenerator` 保持 netstandard2.0）：

```
已成功生成。6 个警告 0 个错误
warning NU1510: PackageReference Microsoft.Extensions.DependencyInjection.Abstractions/Hosting.Abstractions/Options 将不会被裁剪（可移除）
```

产物：`bin/Debug/net11.0/*.dll`（含 WebHost、CodeGenerate）。

> 结论：**TFM 切换本身零代码改动**，风险低，可作为独立阶段先落地。

### 3.3 实验三：TFM net11.0 + 全量升级到最新稳定包

升级项：EF Core 11.0.1、Pomelo 9.0.0、AspectCore 3.0.0、Hangfire 1.8.25、HangFire.Redis.StackExchange 1.14.0、StackExchange.Redis 3.5.15、EPPlus 8.7.4、Swashbuckle 11.0.1、Mvc.NewtonsoftJson/SignalR.NewtonsoftJson 11.0.1、Log4Net 10.0.0、Dapper 2.1.100、System.Linq.Dynamic.Core 1.8.1、MSTest 4.5.3、Test.Sdk 18.13.0、DistributedLock.Redis 1.1.1。

编译期共 4 处破坏（全部为第三方 API 变更，需改代码）：

| # | 位置 | 错误 | 原因 |
|---|---|---|---|
| 1 | `FastFrame.Infrastructure/Cache/CacheProvider.cs:85` | `CS1503: 无法从 System.TimeSpan? 转换为 StackExchange.Redis.Expiration` | SER 3.x 把过期参数改为 `Expiration` 结构（有 `TimeSpan` 隐式转换，但 `TimeSpan?` 不行） |
| 2 | `FastFrame.WebHost/Program.cs:29` | `CS0234: 命名空间 Microsoft.OpenApi 中不存在 Models` | OpenApi 2.x 扁平化命名空间 |
| 3 | `FastFrame.WebHost/Program.cs:276` | `CS0117: OpenApiSecurityScheme 未包含 Reference` | 引用改为 `OpenApiSecuritySchemeReference` |
| 4 | `FastFrame.WebHost/Program.cs:274` | `CS0029: string[] → List<string>` | `AddSecurityRequirement(Func<...>)` 签名变化 |

按上述 4 点改动后：

```
已成功生成。8 个警告 0 个错误
warning NU1608: Pomelo.EntityFrameworkCore.MySql 9.0.0 需要 Microsoft.EntityFrameworkCore.Relational (>= 9.0.0 && <= 9.0.999)，
                但版本 Microsoft.EntityFrameworkCore.Relational 11.0.1 已解决
```

### 3.4 运行期探针（决定性证据）

探针工程：net11.0 控制台，`UseMySql` + `GenerateCreateScript()`。

| 组合 | 结果 |
|---|---|
| EF Core **11.0.1** + Pomelo 9.0.0 | `PROBE_FAIL: System.MissingMethodException` / `Method not found: 'System.String Microsoft.EntityFrameworkCore.Diagnostics.AbstractionsStrings.ArgumentIsEmpty(System.Object)'` |
| EF Core **9.0.12** + Pomelo 9.0.0 | `PROBE_MODEL_OK: 1`，并正常生成 `CREATE TABLE ... utf8mb4` DDL |

> 印证：**net11 运行时 + EF Core 9 + Pomelo 9 是当前唯一"可编译且可运行"的 MySQL 组合**；EF Core 11 与 Pomelo 是二进制级不兼容（不是警告可以忽略的那种）。

另测 EPPlus/绘图：

```
EPPLUS_FAIL: OfficeOpenXml.LicenseNotSetException :: Please set the license using one of the methods on the static property ExcelPackage.License
DRAWING_FAIL: System.TypeInitializationException :: The type initializer for 'System.DrawingCore.GDIPlus' threw an exception
```

### 3.5 MSTest 实测（net8 与 net11 对照）

执行（排除依赖 MySQL 的 `AccountTest` / `UserServiceTest`，测试连接串写死 `localhost` 且 `ServerVersion.Parse("5.6.40")`）：

```bash
dotnet test FastFrame.Test/FastFrame.Test.csproj \
  --filter "FullyQualifiedName~RsaTestClass|FullyQualifiedName~Test_IdGenerate|FullyQualifiedName~Test_T4Help|FullyQualifiedName~Test_UserPassword"
```

| 目标框架 | 结果 |
|---|---|
| net8.0 | 失败 3 / 通过 5 / 共 8（2 s） |
| net11.0 | 失败 3 / 通过 5 / 共 8（2 s） |

失败用例（两框架完全一致，属既有缺陷，不是升级回归）：

- `Test_NewLongId`：`Assert.AreEqual 失败。应为 <761593>，实际为 <1000000>`
- `Test_GetClassSummary`：`应为 <表外键信息>，实际为 <>`（依赖 XML 文档文件未随测试输出）
- `Test_VerificationPassword`：`TargetParameterCountException`（MSTest 4 分析器 `MSTEST0014` 已指出 `Test_UserPassword.cs:9` 的 `DataRow` 参数数与方法参数数不匹配）

> 质量门禁基线：**非 DB 用例 5/8 通过**；升级后不得低于该基线。

---

## 4. 前端迁移盘点

### 4.1 规模与结构

| 指标 | 数值 |
|---|---|
| `.vue` 文件 | 89 个，模板 10,699 行 |
| `.js` 文件 | 50 个，14,777 行（含 `Icons/materialdesignicons.js` 5,427 + `material.js` 1,073 + `fontawesome.js` 952） |
| 顶层目录 | `components/`（Dialog/Inputs/Maps/Message/Page/Table/Trees/common）、`views/`（Basis/Flow/OA/Index）、`router/`、`store/`、`utils/`、`httpClient/`、`hubs/`、`plugins/`、`config/`、`assets/`、`Icons/` |
| 最大文件 | `components/Page/ListPageCore.js` 1,073 行、`FormPageCore.js` 853 行、`views/Flow/Design/FlowDesign.vue` 634 行、`views/Flow/Design/FlowNode.vue` 573 行 |
| 冗余文件 | `components/Inputs/SearchInput copy.vue`（文件名含空格）；`views/About.vue` 中 `Vue.extend`/`$mount` 均为注释 |

### 4.2 版本基线（`package.json` + 实际安装）

| 依赖 | 声明 | 实际安装 | npm 最新稳定 |
|---|---|---|---|
| vue | ^2.7.10 | **2.7.16** | 3.5.47 |
| vue-router | ^3.6.4 | 3.6.x（legacy 3.6.5） | **5.7.5**（Vue3） |
| vuex | ^3.6.2 | 3.6.2 | 4.1.0（末版）/ pinia 4.1.1 |
| vuetify | ^2.6.9 | **2.7.2** | **4.4.1**（3.x 末版 3.13.8；2.x 末版 2.7.2） |
| @vue/cli-service | ^4.5.19 | 4.5.19 | —（目标 Vite **8.4.4**） |
| vue-template-compiler | ^2.7.10 | 2.7.16 | — |
| axios | ^0.19.2 | 0.19.2 | 1.22.0 |
| @microsoft/signalr | ^3.1.28 | 3.1.28 | 11.0.0 |
| v-calendar | ^2.4.1 | 2.4.2 | 3.1.2（`next`） |
| @logicflow/core | ^1.2.1 | 1.2.1 | 2.2.5 |
| vue-perfect-scrollbar | ^0.2.1 | 0.2.1 | 0.2.1（多年未更新，Vue2 专用） |
| vuedraggable | ^2.24.3 | 2.24.3 | 4.1.0（Vue3） |
| jsencrypt | ^3.2.1 | 3.2.1 | 3.5.4 |
| @mdi/font | ^5.9.55 | 5.9.55 | 7.4.47 |
| material-design-icons-iconfont | ^5.0.1 | 5.0.1 | 5.0.1 |
| sass / sass-loader | ^1.54.5 / ^8.0.2 | — | sass-embedded 2.1.0 |
| eslint / eslint-plugin-vue | ^6.8.0 / ^6.2.2 | — | eslint-plugin-vue 10.x（需 ESLint 9 flat config） |

Vite/工具链版本要求（npm 元数据）：`vite@8.4.4` engines `node ^20.19.0 || >=22.12.0`（本机 22.23.4 满足）；`@vitejs/plugin-vue@6.1.1` peer `vue ^3.2.25 || ^3.6.0-rc.15`、`vite ^5||^6||^7||^8`；`vuetify@4.4.1` peer `vue ^3.5.0 || ^3.6.0-0`、`vite-plugin-vuetify >=2.1.0`；`vue-router@5.7.5` peer `vue ^3.5.34`、`pinia ^3||^4`。

> **确认：npm 上最新稳定 Vuetify 主版本为 4**（4.4.1，2026-12-15；4.0.0 发布于 2026-02-23）。

### 4.3 Vuetify 2 使用范围（实测计数）

组件使用 Top（`<v-*` 出现次数，共 75 种）：

```
v-btn 97 / v-icon 66 / v-divider 49 / v-spacer 48 / v-card-text 39 / v-card 38
v-toolbar-title 31 / v-list-item 30 / v-toolbar 29 / v-list-item-title 26
v-card-actions 24 / v-text-field 23 / v-list 20 / v-flex 20 / v-menu 19
v-list-item-content 17 / v-layout 15 / v-col 14 / v-radio 20 / v-container 13
v-subheader 12 / v-row 11 / v-checkbox 8 / v-radio-group 7 / v-chip 5
v-data-table 3 / v-toolbar-items 3 / v-btn-toggle 3 / v-input 3 / v-navigation-drawer 3
v-progress-linear 3 / v-main 3 / v-tabs 2 / v-img 2 / v-autocomplete 2
```

Vuetify 2 → 3/4 需要改写的重点（含 v2 遗留 1.x 语法）：

- `v-flex` 20 处、`v-layout` 15 处（Vuetify 1.x 栅格，2.x 仍保留但 3.x 移除）→ 改 `v-row/v-col`
- `v-list-item-content` 17 处、`v-list-item-avatar` 4 处、`v-list-item-icon` 3 处（3.x 移除，改 prop/slot）
- `v-subheader` 12 处（3.x 改名 `v-list-subheader`）
- `v-radio` 20 处、`v-radio-group` 7 处、`v-checkbox` 8 处（`value`→`model-value`、`@input`→`@update:model-value`）
- `v-data-table` 3 处（props/slot 体系变化）、`v-btn-toggle` 3 处、`v-input` 3 处、`v-toolbar-items` 3 处

Vuetify 运行时 API（`$vuetify.*`，共 24 处）：

```
$vuetify.breakpoint.smAndDown  11
$vuetify.breakpoint.xs          3
$vuetify.dark                   3
$vuetify.theme.themes.light.primary  2
$vuetify.theme.themes.dark.primary   2
$vuetify.theme.dark             1
```

- 3.x：`$vuetify.breakpoint` → `$vuetify.display`（`*Only` 属性移除）
- 3.x：`$vuetify.dark` 移除；主题改为 `useTheme()` / `theme.global`，不能再直接改 `theme.themes.light.primary`
- 主题定制集中在 `src/plugins/vuetify.js`（light 主题 8 个色值 + `icons.iconfont='mdi'` + `zhHans` locale）+ `main.js:42-43` + `components/Setting.vue:234-238`（运行时换主题色/暗色）
- 图标：`@mdi/font` + `material-design-icons-iconfont` CSS，另有 `src/Icons/*.js` 图标映射；3.x 改为 icon set（`mdi`/`mdi-svg`）配置

指令与函数式调用：

- `v-resize` 1 处（`components/Page/FormPage.vue:2`）→ 3.x 改 `useDisplay()`+`watch` 或 `v-resize` 指令插件
- `v-scroll-y-transition` 2 处（`components/Page/ListPage.vue:111,128`）
- 无 `v-ripple`/`v-intersect`/`v-click-outside` 直接使用

样式：17 个 `.vue` 使用 `<style lang="stylus">`；**无** `lang="scss"` 块、无 `.scss/.styl` 独立文件。

### 4.4 Vue 2 专有 API 清单（Vue 3 破坏点）

| 项 | 数量/位置 | Vue 3 处理 |
|---|---|---|
| 函数式组件 `functional: true` | **12 处**：`components/Inputs/index.js:163,292`、`components/Inputs/EnumItemInput.js:5`、`components/Inputs/SearchInput.vue:6`、`components/common/index.js:8,35`、`components/Page/FormPageCore.js:447`、`components/Page/ListPageCore.js:622,992`、`components/Page/handleFlow.js:116` 等 | 3.x 移除 `functional`，改为普通组件或纯函数 |
| 渲染函数签名 `render(h, ctx)` / `h(tag, {props}, children)` | `components/Inputs/index.js:164,329`、`components/Inputs/TextArea.js`、`components/Inputs/FileInput.js`、`components/Maps/**` | 3.x `h(type, props, children)`，props/slots 扁平化 |
| 旧插槽语法 `slot="x"` + `slot-scope` | `components/Table/DataTable.vue:22-23`、`views/Index/PlainTable.vue:16`、`views/Index/PlainTableOrder.vue:21` | 改 `v-slot` / `#x` |
| `.sync` 修饰符 | 7 处 / 5 文件（`FlowNode.vue`×2、`BaseTree.vue`×2、`DataTable.vue`、`SelectMulitInput.vue`、`SearchInput copy.vue`） | 3.x 移除，改 `v-model:prop` + `@update:prop` |
| 全局事件总线 `new Vue()` | `src/utils/index.js:20`（`eventBus`），消费点 `FormPageCore.js:718-719`、`ListPageCore.js:1039`、`main.js:23`；`$on/$off` 共 7 处 | 换 mitt/tiny-emitter 或 provide/inject |
| `Vue.prototype.*` | `$http`（`httpClient/index.js:93`）、`$message`（`components/Message/index.js:262`）、`$eventBus`（`main.js:23`） | `app.config.globalProperties` |
| `Vue.use(Vuetify, {...})` + `new Vuetify()` | `plugins/vuetify.js:36,72` | `createVuetify()` + `app.use()` |
| 全局过滤器 `Vue.filter('substring')` | `components/common/index.js:42`，模板使用 2 处（`FlowNodeContent.vue:72`、`FlowNodeAttrs.vue:314`） | 3.x 移除过滤器，改方法/computed |
| `this.$listeners` / `$attrs` / `$props` / `$slots` 反射式上下文 | `utils/index.js:408-419`（`makeVueContext`）、`FormPageCore.js:667-692`、`ListPageCore.js:957`、`ListPage.vue:206` | `$listeners` 移除并合入 `$attrs`；slot 变函数 |
| 自定义"继承"工厂 | `components/Page/index.js:160,169`（`mergeVueComponentInstance`）合并 data/methods/computed | 需重写成组合式或保留 Options API + 显式合并 slf |
| 动态 `import()` 模板字符串 | `router/index.js:38,55,66,77,87,97,107,117,127,139,151,173,184,194` | Vite 要求 `import.meta.glob` 显式映射 |
| `process.env.NODE_ENV` | `src/config/index.js:4` | Vite 可用 `process.env.NODE_ENV`，但更推荐 `import.meta.env` |
| SignalR 客户端 | `src/hubs/index.js`（`@microsoft/signalr` 3.1.28，`withUrl("/hub/message")`） | 升级到 11.0.0 并做连接回归 |
| `vue-perfect-scrollbar` | 7 个文件（`Meidia/List.vue`、`FlowDesign.vue`、`SearchDialog.vue`、`FormPage.vue`、`Menus.vue`、`BaseTree.vue`、`Setting.vue`） | 无 Vue3 版本，需替换（overlayscrollbars 等） |
| `vuedraggable` | package.json 声明，代码中**未使用** | 可直接删除或升 4.x |
| `v-calendar` | `components/Inputs/DateInput.vue:25` | 升 3.x（Vue3）并改 API |
| wangEditor（静态库） | `RichInput.vue:9` 通过 `/libs/wangEditor.min.js` 的 `RemoteJS` 动态加载 | Vite 需放 `public/` 并保持绝对路径 |

### 4.5 构建配置（Vue CLI / webpack）

`vue.config.js`（全文 42 行）：

- `transpileDependencies: ["vuetify"]` → Vite 用 `vite-plugin-vuetify` 的 tree-shaking，无需此项
- `pages.index`：entry `src/main.js`、template `public/index.html`、title `xxx企业模块化开发模板`
- `devServer`：host `0.0.0.0`、port **8081**、proxy 4 条 → `http://localhost:62431/`（`/api`、`/hub`(ws)、`/swagger`、`/hangfire`）→ Vite `server.proxy`（`ws: true` 对应 `ws` 选项）
- **无** `chainWebpack`/`configureWebpack`/自定义 alias/`outputDir`/`publicPath`；`@` alias 依赖 Vue CLI 默认
- **无** `.env*` 文件；`public/index.html` 使用 `<%= BASE_URL %>` 与 `<%= htmlWebpackPlugin.options.title %>` → Vite 需把 `index.html` 移到项目根并用 `%BASE_URL%`/`<title>` 固化
- `babel.config.js`：`@vue/cli-plugin-babel/preset`（Vite 用 esbuild 目标，可移除）
- ESLint 6 + `plugin:vue/essential` + `babel-eslint` 解析器 → ESLint 9 flat config + `eslint-plugin-vue` 10 需重写配置
- 入口副作用式注册：`main.js` 依次 `import './hubs'`、`'./httpClient'`、`'./components/Message'`、`'./components/common'`、`'./utils'`（依赖副作用顺序，Vite 下仍可用但建议显式化）

### 4.6 前端基线构建实测

```bash
# 副本 /tmp/fe
npm install --legacy-peer-deps --no-audit --no-fund            # 失败：锁文件指向 registry.npm.taobao.org / registry.nlark.com
#  -> CERT_HAS_EXPIRED / ECONNRESET，npm error "Exit handler never called!"
rm -rf node_modules package-lock.json
npm install --legacy-peer-deps --no-audit --no-fund --registry=https://registry.npmjs.org
#  -> added 1479 packages in 2m（vue 2.7.16 / vuetify 2.7.2）
npm run build
#  -> ERROR Failed to compile with 1 error
#     This dependency was not found: * v-calendar/lib/components/date-picker.umd
```

把导入改为 `import { DatePicker } from "v-calendar";` 后：

```
DONE  Build complete. The dist directory is ready to be deployed.
```

> 结论：**前端在"重建干净依赖"这一前提下，只差 1 处依赖 API 适配即可构建成功**；但仓库内锁定文件已不可用（镜像证书过期），必须重建。

---

## 5. 代码生成器 FastFrame.CodeGenerate 适配点

| 维度 | 实测情况 | 适配点 |
|---|---|---|
| 依赖 | 仅引用 `FastFrame.Entity`、`FastFrame.Infrastructure`；无第三方 NuGet；`OutputType=Exe` | net11 下已构建成功，无需改依赖 |
| 模板文件 | `Add.vue`、`List.vue`（`CopyToOutputDirectory=PreserveNewest`），占位符 `{{AreaName}}`/`{{ModuleName}}`/`{{Description}}` | 前端迁 Vue3 后需同步模板（仍生成 Options API + 工厂函数 `makeFormPageInheritedFromBaseFormPage`，只要工厂保留即可低改动） |
| 生成物路径 | `VueJsCodeBuilder.cs:20` `TargetPath => $@"{Directory.GetParent(SolutionDir).Parent}\admin\vue-admin\src\views"`；`40` 行 `$"{TargetPath}\\{areaName}\\{type.Name}"` | **Windows 反斜杠硬编码**。Linux 实测：C# 生成物落到 `/tmp/ffbuild11/\FastFrame.Database\...`（文件名含反斜杠），Vue 生成物报 `UnauthorizedAccessException: Access to the path '/tmp\admin\vue-admin\src\views\OA\OaLeave' is denied` |
| 入口 | `Program.cs:15` `new DirectoryInfo("../../../../")` 推断解决方案根；交互式 `Console.ReadLine()` 选择类型 | 依赖 CWD 与交互输入，不适合 CI；建议加命令行参数 |
| 生成物缺陷 | `OaLeaveDto.template.cs` 重复 `Days`（`ValueRange<int>` 与 `Decimal?`），导致 Application 无法编译 | 修正实体/生成规则（同名 Range 字段与标量字段冲突），并把"生成后编译"纳入门禁 |
| 覆盖范围 | `Build/` 下 Controller/Dto/Mapping/Repository/Service/ViewModel/VueJs 7 类生成器；`*.template.cs` 可被覆盖 | 定制逻辑必须在非 template partial 文件，升级改造时保持此约定 |
| 其它 | `FastFrame.SourceGenerator`（netstandard2.0 + Roslyn 3.9.0）**不在 .sln**，主构建不引用 | 可暂不处理；若启用需升 Roslyn 并处理 analyzer 打包 |

---

## 6. 分阶段实施方案

> 阶段划分原则：**先修基线 → 后端与前端解耦并行 → ORM/UI 两个"决策型"变更放在各自末尾**。每个阶段都有可执行验证命令与门禁，不通过不进入下一阶段。

### 阶段 0：基线修复（不改任何版本）

| 工作 | 内容 |
|---|---|
| 后端 | 修正 `OaLeaveDto` 的 `Days` 字段重复（改实体/生成规则，不手改最终生成物） |
| 前端 | `DateInput.vue` 的 `v-calendar` 导入改为包导出；删除 `SearchInput copy.vue`；重建 `package-lock.json`（指向 `registry.npmjs.org`） |
| 验证 | `dotnet build` 0 error；`dotnet test --filter`（非 DB）5/8；`npm run build` 成功 |
| 门禁 | 三项全绿 + 记录警告基线（NU1510×3、MSTest 分析器告警） |

### 阶段 1：SDK 与工具链

| 工作 | 内容 |
|---|---|
| 环境 | 安装 SDK 11.0.101（保留 net8 运行时做对照）；新增 `global.json` 固定 `"version": "11.0.101"`, `"rollForward": "latestFeature"`（新增文件，按团队规范评审） |
| 验证 | `dotnet --version`、`dotnet --list-sdks`；在 net8 目标下重跑 `dotnet build`/`dotnet test` 确认无回归 |
| 门禁 | 构建/测试结果与阶段 0 完全一致 |

### 阶段 2：TFM 切换 net8.0 → net11.0（包版本不动）

| 工作 | 内容 |
|---|---|
| 改动 | 8 个 `csproj` 的 `TargetFramework`（`FastFrame.SourceGenerator` 保持 netstandard2.0） |
| 验证 | `dotnet build FastFrame.sln`（实测 0 error / 6 NU1510）；`dotnet test` 非 DB 用例 5/8；白名单接口冒烟 |
| 门禁 | 0 error；非 DB 用例不低于基线；单实例灰度部署通过；确认 `ApplicationInitialProvider.InitialAsync()`（启动即 `Database.MigrateAsync()`）在升级后**首次启动前**已按 §7-R2 处理 |

### 阶段 3：后端依赖升级（三条子轨，按风险从低到高）

| 子轨 | 内容 | 验证 |
|---|---|---|
| 3a 框架包 | `Microsoft.*` 8.0.0 → 11.0.1（Mvc.NewtonsoftJson、SignalR.Protocols.NewtonsoftJson、Extensions.*），并按 NU1510 清理可移除的显式引用 | 构建 + 启动 + Swagger 可打开 |
| 3b 非 ORM 三方 | AspectCore 2.4.0→3.0.0；Hangfire 1.8.6→1.8.25；HangFire.Redis.StackExchange 1.9.4-beta→1.14.0；StackExchange.Redis 2.7.4→3.5.15（改 `CacheProvider.cs:85` 的 `Expiration`）；Swashbuckle 6.5.0→11.0.1（改 `Program.cs:29/274/276`）；Log4Net 7→10；Dapper 2.1.100；System.Linq.Dynamic.Core 1.8.1；DistributedLock.Redis 1.1.1 | 构建 + Redis 缓存/分布式锁/定时任务/日志/导出冒烟 |
| 3c ORM（需决策，见 §8-D2） | A：EF Core **9.0.x** + Pomelo **9.0.0**（已实测可运行）；B：EF Core **10.0.x** + Oracle `MySql.EntityFrameworkCore` 10.0.12（需评估迁移与 SQL 差异）；C：维持 EF Core 8/9 不动 | 模型构建 + `GenerateCreateScript()` 对比 + 关键查询回归 + `dotnet ef migrations has-pending-model-changes`（由用户执行） |

门禁：0 error；非 DB 用例不低于基线；缓存/队列/导出/验证码逐项冒烟；**Migrations 目录零 diff**，若 EF 模型变更需要迁移，仅交付命令给用户执行：

```bash
# 由用户在本地/目标环境执行（本次评估不执行、不生成）
dotnet ef migrations add <Name> -p src/api/FastFrame.Database -s src/api/FastFrame.WebHost
dotnet ef migrations script --idempotent -p src/api/FastFrame.Database -s src/api/FastFrame.WebHost -o <out.sql>
```

### 阶段 4：前端构建工具 Vite 化（保持 Vue 2.7，降低一次性风险）

| 工作 | 内容 |
|---|---|
| 工具链 | 引入 `vite@8` + `@vitejs/plugin-vue2@2.3.4` + `sass-embedded`；删除 `@vue/cli-*`、`babel`、`vuetify-loader`（改用 `vite-plugin-vuetify@1.x` 对应 Vue2/Vuetify2 版本，需按实际兼容矩阵核对） |
| 入口 | `index.html` 移到根目录，`<%= BASE_URL %>`→`/`、标题固化；`environments` 用 `.env.*` + `import.meta.env` |
| 路由 | `router/index.js` 13 处模板字符串 `import()` → `import.meta.glob('@/views/**/*.vue')` 映射 |
| 代理 | `server.port=8081`、`host=0.0.0.0`、`proxy` 4 条（含 `ws: true`） |
| 样式 | `lang="stylus"` 17 个文件继续由 stylus 预处理器处理（Vite 支持 `stylus`）；`@mdi/font`/`material-design-icons-iconfont` CSS 导入方式调整 |
| 静态资源 | `public/libs/**`（font-awesome 4.7、wangEditor.min.js）保持 `public/` 绝对路径引用不变 |
| 验证 | `vite build` 成功；产物与 webpack 产物对比（首屏 chunk、静态资源路径）；`vite preview` + dev 代理联调后端 4 条路由 |
| 门禁 | 构建成功、dev/prod 代理可用、页面白屏率 0 |

### 阶段 5：Vue 3 + Vuetify 4 迁移（可再切两小步）

| 步骤 | 内容 |
|---|---|
| 5a 运行时 | `createApp` + `app.config.globalProperties`（`$http/$message/$eventBus`）；事件总线换 mitt/tiny-emitter（7 处 `$on/$off`）；`$listeners`→`$attrs`（`makeVueContext` 等 4 处）；12 个函数式组件改写；旧 slot 语法 3 文件；`.sync` 7 处 → `v-model:xxx`；过滤器 `substring` 改方法/computed（2 模板）；渲染函数签名（Inputs/Maps/TextArea/FileInput）；Vuex→Pinia（可选，见 §8-D5） |
| 5b Vuetify | `createVuetify` + `vite-plugin-vuetify`；`$vuetify.breakpoint`→`display`（14 处）；`$vuetify.dark`→`theme.global.name`（4 处）；主题定制迁移到 `themes` 配置 + `useTheme()`（`plugins/vuetify.js`、`main.js`、`Setting.vue`）；组件改写按 §4.3 清单（v-flex/v-layout/v-list-item-content/v-subheader/v-radio/v-data-table 等）；`v-resize` 改 `useDisplay`；MD3 排版/断点/阴影/CSS 层级兼容片段（Vuetify 4 官方支持逐项恢复旧行为） |
| 第三方 | `v-calendar`→3.1.2；`vue-perfect-scrollbar`（7 文件）→替代方案；`@logicflow/core`→2.2.5；`@microsoft/signalr`→11.0.0；`axios`→1.22.0；`vuedraggable` 删除或升 4.x |
| 验证 | 89 个页面逐页视觉回归（重点：`Index`、`Basis/*`、`Flow/Design/*`、`OA/OaLeave`、`components/Page/*`）；关键链路 E2E（登录/租户切换/列表 CRUD/表单/流程设计/文件上传/消息推送/导出）；构建体积与首屏对比 |
| 门禁 | 视觉与功能回归清单全通过；无控制台 error；关键接口 0 报错；构建成功 |

### 阶段 6：代码生成器适配与生成物回归

| 工作 | 内容 |
|---|---|
| 路径 | `VueJsCodeBuilder.cs:20/40` 改 `Path.Combine` 与 `Path.DirectorySeparatorChar`；`Program.cs:95` 同步 |
| 模板 | `Add.vue`/`List.vue` 与前端工厂契约对齐（Vue3/Vuetify4 后的组件 props/slots 变化） |
| 可测性 | 增加非交互参数（类型/区域/是否覆盖），使生成可在 CI 执行 |
| 验证 | Linux 与 Windows 各执行一次生成；生成物 `dotnet build` 通过；生成页面可打开；`OaLeave` 重复字段问题不再复现 |
| 门禁 | 生成→编译→页面打开 全链路绿 |

### 并行编排

```
阶段0 基线修复（串行，前后端可并行修）
        │
        ├── 后端工作流：阶段1 → 阶段2 → 阶段3(3a→3b→3c) ─────────┐
        │                                                        ├→ 阶段6 生成器（依赖前端 5b 的组件契约）
        └── 前端工作流：阶段4(Vite+Vue2) → 阶段5a(Vue3) → 阶段5b(Vuetify4) ┘
```

- 可并行：后端 3a/3b 与前端阶段 4 完全独立；3c（ORM）与 5a 也互不阻塞
- 必须串行：阶段 0 全绿 → 各工作流启动；阶段 6 必须等 5b 稳定
- 建议分支策略：`upgrade/backend-*` 与 `upgrade/frontend-*` 分支持续集成，主干保持可发布（不推送远端，由用户决定）

### 质量门禁（各阶段通用）

1. `dotnet build FastFrame.sln` 0 error，警告集不新增（当前基线：NU1510×3、MSTest 分析器 4 类）
2. `dotnet test`（非 DB 用例）≥ 5/8，且不新增失败
3. DB 相关测试需 MySQL：当前测试连接串写死 `localhost` 且 `ServerVersion.Parse("5.6.40")`，需要独立测试库（见 §7-R6）
4. `Migrations/**` 零 diff；EF 模型变更仅交付命令由用户执行
5. `npm ci`/`npm install` 可从官方源复现；`vite build` 0 error
6. 关键链路冒烟脚本（登录、列表、表单、导出、消息、流程）必须绿

---

## 7. 风险清单

| # | 风险 | 证据/影响 | 应对 |
|---|---|---|---|
| R1 | **Pomelo 不支持 EF Core 10/11** | nuspec 依赖 `[9.0.0, 9.0.999]`；EF11 运行期 `MissingMethodException`；Pomelo issue #2007/#2050/#2022 仍 open | ORM 路线需决策（§8-D2）；EF Core 11 不作为硬目标 |
| R2 | **启动即自动迁移**：`ApplicationInitialProvider.cs:49` `Database.MigrateAsync()` | 升级 EF/提供程序后首启可能执行 DDL 或失败 | 升级版本先在影子库验证；必要时临时关闭自动迁移（代码改动需评审），并由用户执行迁移 |
| R3 | EF Core 9 已随 .NET 9 EOL（2026-11-10） | 组合"受支持 .NET 11 + 受支持 ORM"当前不存在 | 若合规要求受支持组件：选 EF Core 10 + Oracle 提供程序；否则记录例外 |
| R4 | EPPlus 8 许可与运行时 | 实测 `LicenseNotSetException`；代码中无任何 `ExcelPackage.License` 设置 | 购买授权并初始化许可；或维持 EPPlus 7；或替换库（需评估） |
| R5 | System.Drawing/GDI 在 Linux 不可用 | 实测 `TypeInitializationException`（`GDIPlus`），无 libgdiplus | 容器加 libgdiplus，或重写验证码（SkiaSharp/ImageSharp） |
| R6 | 测试与 DB 耦合 | `BaseServiceTest` 直连 `localhost` 且硬编码 MySQL 5.6.40 | 引入测试库/容器化 MySQL；确认目标 MySQL 版本（5.6 已 EOL） |
| R7 | StackExchange.Redis 3.x API 破坏 | 实测 `CacheProvider.cs:85` 编译错误 | 改 `Expiration` 用法；`DistributedLock.Redis`/`Hangfire.Redis` 对 SER 版本有下限约束，需联合回归 |
| R8 | AspectCore 3.0.0 无 net11 资产 | 走 net10 资产编译通过，**拦截器运行期未验证** | 对 `LockMethodAttribute`/`AutoCacheInterceptor` 做专项冒烟 |
| R9 | Swashbuckle 11 只支持 net10/net11 | 若需回退 net8 则不可用 | TFM 决策一次到位；否则暂留 Swashbuckle 6.5.0 |
| R10 | 前端锁文件失效 | 实测 `CERT_HAS_EXPIRED`（`registry.npm.taobao.org`/`registry.nlark.com`） | 重建 `package-lock.json`，CI 固定官方源与 `npm ci` |
| R11 | Vuetify 2→4 是视觉重构 | MD3 排版/断点/阴影/CSS 层级全变，89 页面 | 采用官方"兼容片段先回退旧视觉，再逐项收敛"的两步法；建立页面回归清单 |
| R12 | Vue 3 破坏点集中 | 12 函数式组件、`$listeners`、事件总线、动态 import、`.sync`、过滤器 | 按 §4.4 清单逐项改造，禁止"边迁边加需求" |
| R13 | 代码生成器 Windows 路径硬编码 | Linux 实测生成到 `/tmp\admin\...` 并抛 `UnauthorizedAccessException` | 改 `Path.Combine`；生成后编译纳入门禁 |
| R14 | 生成物缺陷未纳入 CI | `OaLeaveDto` 重复 `Days` 直接导致主项目编译失败 | 门禁加"生成→编译"；修复生成规则 |
| R15 | 仓库内含部署口令与 RSA 私钥（`privateKey.key` 还配置了复制到输出目录） | 违反安全基线 | 升级过程中不外传、不写入报告/日志；建议从仓库移除并轮换 |
| R16 | 一次性大版本升级的回归面 | 后端 9 项目 + 前端 89 页面 + 生成器 | 分阶段门禁 + 灰度 + 可回滚标签（由用户决定发布节奏） |

---

## 8. 需要用户决策的取舍与可选项

| # | 决策点 | 选项 | 建议与代价 |
|---|---|---|---|
| D1 | 目标 TFM | A. `net11.0`（STS，EOL 2028-11-14）<br>B. `net10.0`（LTS，同 EOL 日期） | 两者都能跑通；若强调"长期支持 + 生态成熟"选 B；若强调"最新特性 + 与既定目标一致"选 A。代价：B 需再确认一次包 TFM 组合（本报告实测的是 net11） |
| D2 | **MySQL ORM 路线（最关键）** | A. EF Core 9.0.x + Pomelo 9.0.0（**已实测可运行**，但 EF9 已 EOL）<br>B. EF Core 10.0.x + Oracle `MySql.EntityFrameworkCore` 10.0.12（受支持，需提供程序切换 + 迁移基线 + SQL 差异回归）<br>C. 维持 EF Core 8（继续 net8）等待 Pomelo<br>D. 换数据库（PostgreSQL/SQL Server 官方提供程序） | 建议 **B 作为长期方案、A 作为过渡**：A 的代价是 ORM 处于 EOL；B 的代价是提供程序语义差异（类型映射/函数翻译/迁移历史表）与"是否新建迁移基线"的决策。不建议 C（net8 已 EOL） |
| D3 | 是否必须 EF Core 11 | 是/否 | 若"是"，只能走 `MySql.EntityFrameworkCore 11.0.0-preview`（预览版，不建议生产）；建议"否"，把 EF 版本与 TFM 解耦 |
| D4 | 前端 UI 目标 | A. Vuetify 4.4.1（最新稳定，MD3）<br>B. Vuetify 3.13.8（3.x 末版） | 建议 A（一次到位，官方提供 v3→v4 兼容片段与 codemod/MCP 扫描）；B 的代价是后续还要再迁一次 |
| D5 | 状态管理 | A. Vuex 4.1.0（末版）<br>B. Pinia 4.1.1 | 建议 B（Vue3 生态主线，vue-router 5 的 peer 依赖也是 pinia）；代价是 `store/index.js` 396 行 + 模块需重写 |
| D6 | 迁移节奏 | A. 一步到位（Vite + Vue3 + Vuetify4 同批）<br>B. 两步（先 Vite + Vue2 上线，再 Vue3 + Vuetify4） | 建议 B：阶段 4 有独立收益（构建提速/依赖重建），且把"构建工具迁移"与"框架迁移"两类风险拆开 |
| D7 | 视觉风格 | A. 接受 MD3 新视觉<br>B. 先用兼容片段维持 2.x 视觉，后续逐步收敛 | 建议 B 作为默认，避免"框架升级 + 视觉改版"叠加影响业务验收 |
| D8 | EPPlus | A. 购买商业授权并设置许可<br>B. 维持 7.x<br>C. 替换开源库 | 需商务/合规决策；技术上门禁是"导出功能可用" |
| D9 | 验证码绘图 | A. 容器装 libgdiplus 维持现状<br>B. 重构为 SkiaSharp/ImageSharp | 与升级无关但会阻塞 Linux 部署验证；建议 B（长期） |
| D10 | 代码生成器定位 | A. 保持内部工具、仅修路径与模板<br>B. 升级为可 CI 执行的命令行工具 | 建议 B（生成→编译门禁所需），代价是增加参数化与回归脚本 |

---

## 9. 待验证项（本次未实测，需在实施阶段补齐）

1. AspectCore 3.0.0 拦截器（`LockMethodAttribute`、`AutoCacheInterceptor`）在 net11 运行期的实际行为
2. Hangfire + `HangFire.Redis.StackExchange 1.14.0` + `StackExchange.Redis 3.5.15` 的作业执行/重试行为
3. 目标 MySQL 服务实际版本与 Pomelo 9（/Oracle 提供程序）的最低版本要求（当前代码/测试硬编码 5.6.40）
4. EF Core 9/10 下的模型差异与迁移影响（需用 `dotnet ef migrations has-pending-model-changes` 在用户环境确认）
5. 前端 89 个页面的视觉与交互回归（需真实后端与数据）
6. Vite 8 + `@vitejs/plugin-vue2` + Vuetify 2 的组合兼容性（本次只验证了 Vue CLI 构建）
7. `@logicflow/core` 2.x 在流程设计器（`FlowDesign.vue`）中的 API 迁移成本
8. 生产部署形态（`web.config`/`fast.conf`/`linux.txt` 存在）与 net11 运行时的匹配

---

## 附录 A：复现命令清单

```bash
# 1) SDK
curl -sSL -o /tmp/dotnet-install.sh https://dot.net/v1/dotnet-install.sh && chmod +x /tmp/dotnet-install.sh
/tmp/dotnet-install.sh --channel 11.0 --install-dir /tmp/dotnet11 --no-path
/tmp/dotnet-install.sh --channel 8.0 --runtime dotnet --install-dir /tmp/dotnet11 --no-path   # 对照用
export DOTNET_ROOT=/tmp/dotnet11 PATH=/tmp/dotnet11:$PATH
dotnet --info

# 2) 后端构建/测试（在源码副本中进行，避免污染仓库 bin/obj）
rsync -a --exclude bin --exclude obj src/api/ /tmp/ffbuild/
cd /tmp/ffbuild && dotnet build FastFrame.sln -v m
dotnet test FastFrame.Test/FastFrame.Test.csproj \
  --filter "FullyQualifiedName~RsaTestClass|FullyQualifiedName~Test_IdGenerate|FullyQualifiedName~Test_T4Help|FullyQualifiedName~Test_UserPassword"

# 3) 版本核对
curl -sSL https://api.nuget.org/v3-flatcontainer/pomelo.entityframeworkcore.mysql/index.json
curl -sSL https://api.nuget.org/v3-flatcontainer/pomelo.entityframeworkcore.mysql/9.0.0/pomelo.entityframeworkcore.mysql.nuspec
curl -sSL https://registry.npmjs.org/vuetify/latest

# 4) 前端
cd /tmp/fe && rm -rf node_modules package-lock.json
npm install --legacy-peer-deps --no-audit --no-fund --registry=https://registry.npmjs.org
npm run build
```

## 附录 B：本次分析未触碰仓库的证明

- 所有构建、安装、探针实验均在 `/tmp` 副本（`/tmp/ffbuild`、`/tmp/ffbuild11`、`/tmp/ffbuild11b`、`/tmp/fe`、`/tmp/probe*`）中进行
- 仓库工作区未产生源码/配置改动，未执行 `git add/commit/push`，未创建 PR
- 未执行 `dotnet ef` 任何子命令，未生成/修改 `Migrations/**`，未执行任何 DDL
- 未修改 `bin/obj`、`node_modules`、`public/libs`、`wwwroot/lib`
- 报告中未记录仓库内的部署口令与私钥内容
