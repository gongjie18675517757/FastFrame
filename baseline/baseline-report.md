# FastFrame 升级后基线验证报告

- 报告生成时间：2026-12-18（Asia/Shanghai）
- 被测状态：`acb2db2c`（干净基线）+ `final-upgrade.patch`（.NET 11 / EF Core 10 / Oracle MySQL / Vue 3 / Vuetify 4 / Vite）
- 结论用途：作为后续优化实施与独立回归的对比基线（口径见第 6 节）

---

## 1. 被测状态与可复现信息

| 项目 | 值 |
| --- | --- |
| 仓库 | FastFrame（origin: `https://github.com/gongjie18675517757/FastFrame.git`） |
| 基线提交 | `acb2db2c3002035786a1fda123865bfdda7043fc`（提交说明：优化） |
| 基线工作区 | 干净（`git status --porcelain` 输出 0 行） |
| 升级补丁 | `/trae/shared/agv2_30d9d66d0ca2082176b9dca4deedfe496a1b24ce/fastframe-upgrade/final-upgrade.patch` |
| 补丁大小 | 957,708 字节 |
| 补丁 SHA-256 | `cf1522e739b76cc20aa913292715b72a03690d579a1c95e7bea33d3b49cb0715` |
| 补丁文件数 | 121 个 `diff --git` 条目 |
| 补丁预检 | `git apply --check -v` 退出码 0（全部文件检查通过） |
| 补丁应用 | `git apply` 退出码 0；仅提示“43 行新增空白字符误用 / 38 个空白误用被抑制”，属行尾空白提示，不影响应用 |
| 应用后统计 | 112 修改 / 3 删除 / 7 新增未跟踪；`git diff --stat` = 118 files changed, +4609, −14412（未跟踪新文件不计入） |
| Migrations 变更 | 补丁内 `Migrations/` 命中 0 处，未涉及数据库迁移 |
| 改动分布 | 前端 `src/admin/vue-admin` 102 个文件；后端 17 个（CodeGenerate 8、WebHost 2、Test 2、Application 2、Repository/Infrastructure/Entity/Database 各 1）；根目录 `global.json` |
| 构建副本 | `/workspace/baseline-build/FastFrame`，本地分支 `baseline/acb2db2c-upgrade`（非 detached HEAD） |

为满足“不改动仓库业务代码”，所有构建与测试均在独立副本执行，团队工作区 `/workspace/FastFrame-7f02og8m` 保持干净（`git status` 0 项，HEAD 未变动）。

---

## 2. 验证环境

| 项目 | 实际值 |
| --- | --- |
| 操作系统 | Debian GNU/Linux 13 (trixie)，5 vCPU / 9 GB 内存 |
| .NET SDK | **11.0.101**（`global.json` 固定 `11.0.101`，`rollForward: latestFeature`），另装 8.0.428 |
| .NET Runtime | Microsoft.NETCore.App 11.0.1、Microsoft.AspNetCore.App 11.0.1（及 8.0.34） |
| Node / npm | Node **v22.23.4** / npm **10.9.9** |
| Git | 2.47.3 |
| NuGet 源 | 仅 `nuget.org`（`https://api.nuget.org/v3/index.json`），仓库内无 `nuget.config` |
| npm 源 | 项目 `.npmrc` 声明 `registry.npmjs.org`，但被环境变量覆盖为 `https://registry.npmmirror.com`（实际生效） |
| 数据库 | **无** MySQL/MSSQL 实例（`localhost:3306` 未监听），无 mysql 客户端，无 docker |
| 目标框架 | 8 个项目 `net11.0`，`FastFrame.SourceGenerator` 为 `netstandard2.0` |

---

## 3. 结果总览

| # | 验证项 | 结果 | 耗时 | 关键结论 |
| --- | --- | --- | --- | --- |
| 1 | 后端 Debug 构建 | **通过** | 39 s | 0 错误 / 0 警告 |
| 2 | 后端 Release 构建 | **通过** | 23 s | 0 错误 / 0 警告 |
| 3 | MSTest 测试 | **失败** | 25 s | 总计 17：通过 8 / 失败 9 / 跳过 0 |
| 4 | 前端 `npm install` | **通过** | 6 s | 264 包，11 条 deprecated 告警 |
| 5 | 前端 `npm run build` | **通过** | 2 s | 1529 模块，dist 9.5 MB，5 条告警 |
| 6 | 前端 `npm run lint` | **通过** | 3 s | 141 个文件，0 错误 / 0 警告 |

耗时均含进程启动与（首次）还原；数值为本机单次实测，仅用于同机对比。

---

## 4. 逐项明细

### 4.1 后端 Debug 构建 — 通过

前置：`export PATH=/home/trae/.dotnet:$PATH`（SDK 未加入默认 PATH，`dotnet` 需显式指向 `/home/trae/.dotnet/dotnet`）。

```bash
cd /workspace/baseline-build/FastFrame
dotnet build src/api/FastFrame.sln -c Debug
```

- 退出码 0，墙钟 39 s；MSBuild 报告 `已用时间 00:00:35.83`；首次隐式还原 `FastFrame.WebHost` 用时 6.16 s。
- 结果行（原文）：`已成功生成。 0 个警告 0 个错误`
- 全部 8 个程序集成功产出至 `bin/Debug/net11.0/`：Entity、Infrastructure、Database、CodeGenerate、Repository、Application、Test、WebHost。
- 依赖关键版本：`Microsoft.EntityFrameworkCore 10.0.12`、`MySql.EntityFrameworkCore 10.0.12`、`Microsoft.EntityFrameworkCore.Tools 10.0.12`（仅 Debug 条件引用）、`Microsoft.Extensions.Configuration 11.0.1`。

### 4.2 后端 Release 构建 — 通过

```bash
dotnet build src/api/FastFrame.sln -c Release
```

- 退出码 0，墙钟 23 s；MSBuild 报告 `已用时间 00:00:21.71`。
- 结果行（原文）：`已成功生成。 0 个警告 0 个错误`
- 产出至 `bin/Release/net11.0/`，无 `NETSDK` 类告警（例如无 net11.0 目标框架不受支持提示）。

结论：在 .NET SDK 11.0.101 下，升级后的后端解决方案 Debug/Release 均可零告警编译，目标框架与包版本组合（net11.0 + EF Core 10.0.12 + MySql.EntityFrameworkCore 10.0.12）可用。

### 4.3 MSTest 测试 — 失败（8 通过 / 9 失败）

```bash
dotnet test src/api/FastFrame.Test/FastFrame.Test.csproj -c Debug \
  --logger "trx;LogFileName=mstest.trx" --results-directory /workspace/baseline/logs/trx
```

- 退出码 1；墙钟 25 s，测试执行 `持续时间: 2 s`。
- 汇总行（原文）：

```
失败!  - 失败:     9，通过:     8，已跳过:     0，总计:    17，持续时间: 2 s - FastFrame.Test.dll (net11.0)
```

- 运行时附加告警（原文）：

```
VSTEST_ARTIFACTS_DIRECTORY environment variable was not found, falling back to a user-private temporary directory.
This is most likely caused by an outdated Microsoft.NET.Test.Sdk package reference in the test project.
```

（测试工程引用 `Microsoft.NET.Test.Sdk 17.8.0` + `MSTest.TestAdapter/TestFramework 3.1.1`，在 net11.0 下可运行但已被判为偏旧。）

#### 失败用例清单（9 个）

| # | 测试类 | 用例 | 错误类型 | 关键报错行 / 断言 | 代码定位 |
| --- | --- | --- | --- | --- | --- |
| 1 | `FastFrame.Test.AccountTest` | `TestRegist (test1,123456)` | InvalidOperationException | `Unable to resolve service for type 'Microsoft.Extensions.Options.IOptionsMonitor`1[FastFrame.Infrastructure.Identity.IdentityConfig]' while attempting to activate 'FastFrame.Application.Account.IdentityManagerService'` | `Base/BaseBusinService.cs:13` |
| 2 | `FastFrame.Test.AccountTest` | `TestRegist (test2,123456)` | 同上 | 同上（0.001 s 即失败） | 同上 |
| 3 | `FastFrame.Test.Basis.UserServiceTest` | `TestCRUD (user1)` | 同上 | 同上 | `BaseBusinService.Init()` → `Basis/UserServiceTest.cs:23` |
| 4 | `FastFrame.Test.Basis.UserServiceTest` | `TestCRUD (user2)` | 同上 | 同上 | 同上 |
| 5 | `FastFrame.Test.Basis.UserServiceTest` | `TestCRUD (user3)` | 同上 | 同上 | 同上 |
| 6 | `FastFrame.Test.Basis.UserServiceTest` | `TestCRUD (user4)` | 同上 | 同上 | 同上 |
| 7 | `FastFrame.UnitTest.Test_IdGenerate` | `Test_NewLongId` | 断言失败 | `Assert.AreEqual 失败。应为: <870102>，实际为: <1000000>。`（100 万次并发取号仅 870,102 个唯一值，存在重复 ID） | `Test_IdGenerate.cs:53` |
| 8 | `FastFrame.UnitTest.Test_T4Help` | `Test_GetClassSummary` | 断言失败 | `Assert.AreEqual 失败。应为: <表外键信息>，实际为: <>。` | `Test_T4Help.cs:19` |
| 9 | `FastFrame.UnitTest.Test_UserPassword` | `Test_VerificationPassword (0756…,77f6…,)` | TargetParameterCountException | `System.Reflection.TargetParameterCountException: Parameter count mismatch.`（`[DataRow]` 传 3 个参数，方法无参） | `Test_UserPassword.cs:7-11` |

#### 通过用例清单（8 个）

`RsaTestClass.Test (test1)`、`Test_Extension.Test_EachLoopChild`、`Test_Extension.Test_SelectLoopChild`、`Test_IdGenerate.Test_NewId`、`Test_IdGenerate.Test_NewId2`、`Test_IdGenerate.Test_NewLongId2`、`Test_InterfaceS.Test_NewId`、`Test_T4Help.Test_GetTypeName`。

#### 失败归因（附证据，区分实测与推断）

- **第 1–6 项（7 个 DI 失败）**：测试自建容器（`Base/BaseServiceTest.cs`）只调用了 `.AddServices().AddRepository()`，未注册 `IOptionsMonitor<IdentityConfig>`；而 `IdentityManagerService` 的构造参数要求它。**说明：这是测试宿主装配缺口，不是本次升级引入**——证据：补丁对 Test 目录仅改动 `BaseServiceTest.cs` 的一行（`UseMySql` → `UseMySQL`）与 `FastFrame.Test.csproj`；`git show acb2db2c:src/api/FastFrame.Application/Account/IdentityManagerService.cs` 显示升级前该构造函数已依赖 `IOptionsMonitor<IdentityConfig>`。**未在升级前状态实际运行测试**，故“升级前同样失败”为代码比对的推断，非实测结论。
- **第 7 项（`Test_NewLongId`）**：ID 生成器在 100 万次并发取号下出现重复，属实现/环境相关问题（与 Linux 下的 worker id 配置、时钟回拨相关）；该测试文件未被补丁修改。
- **第 8 项（`Test_GetClassSummary`）**：测试内硬编码 Windows 路径 `D:\CoreProject\FastFrame\src\FastFrame\Lib`，在 Linux 上必然取不到文件而返回空串；该测试文件未被补丁修改。
- **第 9 项（`Test_VerificationPassword`）**：`[DataRow]` 提供 3 个实参但方法签名为无参，MSTest 反射调用必然抛 `TargetParameterCountException`；该测试文件未被补丁修改。
- **数据库未参与验证**：本环境无 MySQL 实例；且 7 个业务测试均在与数据库交互之前（DI 解析阶段）失败，因此"数据库连通性、真实 CRUD、MySQL 语法兼容"在此基线上**未被验证**，不能据此判断 Oracle MySQL 提供程序可用性。

结论：测试项失败，其中 7 个为测试宿主 DI 装配缺口、2 个为断言/反射缺陷、另 1 个（`Test_NewLongId`）为并发 ID 唯一性缺陷；均需后续修复，但仅有第 7 项可能涉及产品代码正确性，应优先确认。

### 4.4 前端 npm install — 通过

```bash
cd /workspace/baseline-build/FastFrame/src/admin/vue-admin
npm install --no-audit --no-fund
```

- 退出码 0，墙钟 6 s，结果行 `added 264 packages in 6s`。
- 实际生效源为 `https://registry.npmmirror.com`（环境变量覆盖了项目 `.npmrc` 声明的 npmjs.org）；`package-lock.json` 为 `lockfileVersion 3`、含 300 个包条目。
- 11 条 deprecated 告警，其中需关注：`axios@0.19.2: Critical security vulnerability fixed in v0.21.1`、`eslint@8.57.1: This version is no longer supported`、`glob@7.2.3 / glob@10.5.0`、`rimraf@3.0.2`、`request@2.88.2`、`uuid@3.4.0`。
- 与 package.json 声明的解析结果一致（无 `ERESOLVE`、无 peer 冲突失败）。

### 4.5 前端 npm run build — 通过

```bash
npm run build      # vite build
```

- 退出码 0，墙钟 2 s；结果行 `✓ built in 1.55s`，`✓ 1529 modules transformed.`，产物 `dist/` 共 9.5 MB。
- 实际安装版本：`vue@3.5.47`、`vue-router@4.6.5`、`vuex@4.1.0`、`vuetify@4.4.1`、`vite@8.4.4`、`@vitejs/plugin-vue@6.1.1`、`eslint@8.57.1`。
- 告警共 5 条，均为 `[INEFFECTIVE_DYNAMIC_IMPORT]`（同一模块既动态又静态导入，动态导入无法单独拆包）：
  1. `src/components/MenuGroup.vue`（被 `Menus.vue` 静态导入）
  2. `src/views/Pages.vue`（被 `Home.vue` 静态导入）
  3. `src/views/Home.vue`（被 `router/index.js` 静态导入）
  4. `src/views/Flow/Design/FlowDesign.vue`（被 `Flow/WorkFlow/Add.vue` 静态导入）
  5. `src/views/Flow/Design/FlowNode.vue`（被 `FlowDesign.vue` 静态导入）
- 产物体积提示（非告警）：主包 `dist/static/index-DDAnLW1k.js 1,441.19 kB │ gzip: 467.92 kB`，`About-C2qhlw70.js 588.40 kB`；字体与图标 woff2/ttf 合计约 3 MB。构建通过但首屏体积偏大，可作为后续优化观察点（不影响本次基线判定）。

### 4.6 前端 npm run lint — 通过

```bash
npm run lint       # eslint src --ext .js,.vue
```

- 退出码 0，墙钟 3 s，无任何输出。
- 复核执行范围：`npx eslint src --ext .js,.vue -f json` 返回 **141 个被检查文件（与 src 下 .js/.vue 总数 141 一致），0 error / 0 warning**，确认 lint 实际生效而非空跑。
- 说明：ESLint 配置以内联 `eslintConfig`（`plugin:vue/vue3-essential`，`ecmaVersion 2022`）方式提供，未使用 `eslint.config.js` 扁平配置；在 ESLint 8.57.1 下工作正常，后续升级到 ESLint 9 需迁移配置格式。

---

## 5. 环境前置条件清单

**必需（本次均已满足）**

1. .NET SDK **11.0.101**（`global.json` 固定，`rollForward: latestFeature`）；仅有 8.0.x 时无法满足该文件要求。
2. Node.js 22.x（实测 22.23.4）与 npm 10.x（实测 10.9.9）；`package.json` 为 ESM（`"type": "module"`），需 Node 支持 ESM 与 Vite 8。
3. 可访问 NuGet 公开源 `nuget.org`（无需私有源，仓库无 `nuget.config`）；首次还原约 6 s。
4. 可访问 npm 源（实测经环境变量走 `registry.npmmirror.com`，无需私有源）。
5. 构建机需预留约 1 GB 以上磁盘（Backend bin/obj + 前端 node_modules/dist，本次 dist 9.5 MB）。

**可选 / 本次缺失（影响覆盖度，不影响构建类结论）**

6. MySQL 实例（`localhost:3306`，库名 `FastFrameDb`，用户 `root` 空密码）—— `FastFrame.Test/appsettings.json` 的 `Local_Mysql` 连接串；缺失导致数据库相关用例未真正执行。
7. Windows 专属路径（`D:\CoreProject\...`、`ResourceOption.BasePath=D:\Resource`）—— Linux 下 `Test_GetClassSummary` 必然失败。
8. 时区/时钟同步与机器标识（影响雪花 ID 唯一性）—— 与 `Test_NewLongId` 失败相关。
9. 未使用 docker / 未安装 mysql 客户端（本环境不可用，故未尝试容器化数据库）。

---

## 6. 作为后续对比基线的口径

复跑命令（保持同一顺序，便于逐项对比）：

```bash
# 0) 准备：干净基线 + 补丁（在独立副本中执行）
git clone <FastFrame 仓库> FastFrame && cd FastFrame
git checkout -b baseline/acb2db2c-upgrade acb2db2c
git apply --check final-upgrade.patch && git apply final-upgrade.patch

# 1) 后端
export PATH=/home/trae/.dotnet:$PATH
dotnet build src/api/FastFrame.sln -c Debug
dotnet build src/api/FastFrame.sln -c Release
dotnet test src/api/FastFrame.Test/FastFrame.Test.csproj -c Debug --logger "trx;LogFileName=mstest.trx"

# 2) 前端
cd src/admin/vue-admin
npm install --no-audit --no-fund
npm run build
npm run lint
```

对比判定基准（本基线值）：

| 指标 | 基线值 | 回归判定 |
| --- | --- | --- |
| Debug 构建 | 退出码 0，0 错误 0 警告 | 出现任何 error 或新增 warning 即回归 |
| Release 构建 | 退出码 0，0 错误 0 警告 | 同上 |
| 测试总数 / 通过 / 失败 | 17 / 8 / 9 | 总数变化需说明；失败集合变化即需确认（新增失败=回归，减少=修复生效） |
| 前端 install | 退出码 0，264 包 | 出现 `ERESOLVE`/peer 冲突即回归 |
| 前端 build | 退出码 0，1529 模块 | 退出码非 0 即回归；5 条 `INEFFECTIVE_DYNAMIC_IMPORT` 视为基线已知噪声 |
| 前端 lint | 141 文件 / 0 error / 0 warning | 新增任何 error/warning 即回归 |

已知“基线红点”（后续优化与回归需持续跟踪，不是本次新增问题）：`AccountTest.TestRegist`×2、`UserServiceTest.TestCRUD`×4（测试宿主缺 `IOptionsMonitor<IdentityConfig>`）、`Test_NewLongId`（并发 ID 重复）、`Test_GetClassSummary`（Windows 硬编码路径）、`Test_VerificationPassword`（DataRow 参数个数不符）。

---

## 7. 约束遵守说明

- **未改动仓库业务代码**：补丁只应用在独立副本 `/workspace/baseline-build/FastFrame`，团队工作区 `/workspace/FastFrame-7f02og8m` 全程保持 HEAD=`acb2db2c`、`git status` 0 项。
- **未触碰数据库结构**：补丁不含 `Migrations/` 变更；未执行任何 `dotnet ef` 命令、未执行 DDL/DML。
- **未手工改动生成物**：`bin`/`obj`/`node_modules`/`dist` 全部由构建/安装命令生成，未编辑；未触碰 `public/libs`、`wwwroot/lib`。
- **未推送、未建 PR**：仅在本地副本创建分支 `baseline/acb2db2c-upgrade`，未配置推送。
- **无推测替代结果**：所有“通过/失败”均附命令、退出码、原始输出行与日志；无法执行的部分（数据库连通性、真实 CRUD、MySQL 语法兼容）已明确标注为“未验证”。

---

## 8. 附件（原始日志）

| 文件 | 内容 |
| --- | --- |
| `logs/debug-build.log` | Debug 构建完整输出 |
| `logs/release-build.log` | Release 构建完整输出 |
| `logs/mstest.log` | `dotnet test` 控制台输出（含 9 条失败堆栈） |
| `logs/trx/mstest.trx` | MSTest 结构化结果（逐用例结果与耗时） |
| `logs/npm-install.log` | npm install 输出（含 deprecated 告警） |
| `logs/npm-build.log` | vite build 输出（含 5 条告警与产物清单） |
| `logs/npm-lint.log` | eslint 输出（空，退出码 0） |
