# FastFrame 阶段二（M1–M6）独立整体回归报告

> 执行方：测试工程师（独立回归，不引用开发侧结论）
> 日期：2026-12-19
> 范围：基线复现、六个独立补丁/累积补丁应用与回退、门禁实测、静态自检、API 兼容、M1–M6 验收核对、迁移命令核验
> 约束遵守：未修改任何源码、未修复问题、未执行任何 EF 命令/DDL、未推远端、未建 PR

---

## 1. 总结论

**有条件通过。**

- 基线可 100% 复现：Debug/Release 构建 0 警告 0 错误；MSTest `17 例 / 8 通过 / 9 失败`；前端 lint 0/0、build 成功（5 条既有 `INEFFECTIVE_DYNAMIC_IMPORT`，`dist` 8,997,943 B）。
- 六个增量补丁按 **M1 → M6 → M2 → M3 → M4 → M5** 顺序 `git apply --check` → `apply` → `git apply -R --check` 全部成功；每步 tree 已记录。
- 累积补丁在干净 PHASE2_BASE 上应用后的 tree 与按序应用最终 tree **完全一致**（`8a166617…`），且与开发侧验证文档记录的最终 tree 一致。
- 补丁后门禁：构建仍 0 警告 0 错误；MSTest 失败用例名集合与基线 **逐字一致、无新增失败**；前端 lint/build 通过。
- 静态自检：`Migrations/**` 零 diff；`bin/obj/node_modules/dist/public/libs/wwwroot/lib` 零 diff；`*.template.cs`、`BaseEntityMapping.cs` 零 diff；`FastFrame.Metadata` 不引用 `FastFrame.Application`；补丁无口令/私钥/真实凭据；无裸 SQL；API 路由仅新增、无删除/类型变更。

**但存在 3 个中等缺陷 + 5 个低危问题，且所有运行期（L5/L6）项目在本环境无法执行，必须条件性通过：**

1. M6「跨租户访问返回 404」不满足：静态链路显示返回 **500**（空引用）而非 404（详见问题 P-01）。
2. M2 `PATCH /api/studio/metadata/{module}` 在非根租户上下文下无法命中/更新全局覆盖行，会重复插入（问题 P-02）。
3. `GET /api/AuditLog/List` 未做租户过滤，多租户下可跨租户查看审计（问题 P-03）。

上线前建议：修复/确认 P-01～P-03，并在 MySQL + Redis + 已迁移 + 可登录双租户环境完成第 10 节列出的 L5/L6 复验。自动化门禁层面（构建、单测失败集合、前端、静态、API 兼容）**全部通过**。

---

## 2. 环境与输入

| 项 | 值 |
| --- | --- |
| 操作系统 | Debian GNU/Linux 13（容器） |
| .NET SDK | 11.0.101（同时安装 8.0.428），`$HOME/.dotnet` |
| Node / npm | v22.23.4 / 10.9.9 |
| 数据库/缓存 | **无 MySQL、无 Redis**；未执行迁移；未启动 WebHost |
| 仓库 | 团队仓库 FastFrame（`origin=https://github.com/gongjie18675517757/FastFrame.git`） |
| 上游基线 | `master` @ `acb2db2c3002035786a1fda123865bfdda7043fc`（tree `a85c36d4…`） |
| 基线补丁 | `fastframe-upgrade/final-upgrade.patch`、`delivery/optimizations.patch` |
| 交付补丁 | `lowcode-delivery/patches/phase2-m1..m6.patch`、`phase2-cumulative.patch` |
| 开发侧最终提交 | `d9a45769865b9dd653f08c8ef4b6eaa78bb76ed2`（**远端不存在，无法直接取到**，见 §4.4） |

工作克隆（均在 /tmp，未污染团队工作区）：

| 目录 | 用途 |
| --- | --- |
| `/tmp/p2/seq` | 基线门禁实测 |
| `/tmp/p2/seq2` | 干净 PHASE2_BASE + 六补丁顺序应用 + 最终门禁 |
| `/tmp/p2/cum` | 干净 PHASE2_BASE + 累积补丁 |
| `/tmp/p2/m1` | M1 树前端门禁 |

---

## 3. 基线复现（PHASE2_BASE）

```bash
git clone <workspace> /tmp/p2/seq && cd /tmp/p2/seq && git checkout acb2db2c
git apply --check <final-upgrade.patch> && git apply <final-upgrade.patch>
git apply --check <optimizations.patch> && git apply <optimizations.patch>
git add -A && git commit -m "chore: phase2 baseline (upgrade + lowrisk optimizations)"
```

| 项 | 结果 |
| --- | --- |
| 两个基线补丁 `--check` / `apply` | 均成功（`final-upgrade.patch` 有既有行尾空格告警，不影响应用） |
| 基线提交 | 本地 `7486e79`（与开发侧 `dfd870c` 提交号必然不同，属本地提交元数据差异） |
| **PHASE2_BASE tree** | `a9499edb2a6a345e888e0f2a5e2ba19196d6ed7a` |
| 工作区残留 | `git status --porcelain` = 0 |

### 3.1 基线门禁实测

| 门禁 | 命令 | 实测结果 |
| --- | --- | --- |
| Debug 构建 | `dotnet build FastFrame.sln -c Debug` | 成功，**0 警告 / 0 错误**（32.28s） |
| Release 构建 | `dotnet build FastFrame.sln -c Release` | 成功，**0 警告 / 0 错误** |
| MSTest | `dotnet test FastFrame.Test/FastFrame.Test.csproj -c Debug --logger trx` | **总计 17 / 通过 8 / 失败 9** |
| 前端 lint | `npm run lint` | 退出码 0，0 error / 0 warning |
| 前端 build | `npm run build` | 成功，5 条 `INEFFECTIVE_DYNAMIC_IMPORT`，`dist` **8,997,943 B** |

基线失败用例集合（9，作为唯一比对口径）：

```
TestCRUD (user1)
TestCRUD (user2)
TestCRUD (user3)
TestCRUD (user4)
Test_GetClassSummary
Test_NewLongId
TestRegist (test1,123456)
TestRegist (test2,123456)
Test_VerificationPassword (0756803045b3dd96ace39af25ab0d83a,77f688a672ed34adb885444b93ddc77e,)
```

失败原因与基线一致：`TestCRUD/TestRegist/Test_VerificationPassword` 为依赖服务解析异常（`Unable to resolve service for type IOptionsMonitor<...>`，无 MySQL/运行环境）；`Test_GetClassSummary`、`Test_NewLongId` 为既有断言差异。与补丁无关。

---

## 4. 补丁应用、tree 与回退验证

### 4.1 顺序应用（干净 PHASE2_BASE，`/tmp/p2/seq2`）

每步均执行：`git apply --check` → `git apply` → `git apply -R --check`（在当批树上验证可独立回退）→ 提交并记录 tree。

| 顺序 | 补丁 | `--check` | `apply` | `-R --check` | 本步 tree | 变更规模 |
| --- | --- | --- | --- | --- | --- | --- |
| 0 | PHASE2_BASE | — | — | — | `a9499edb2a6a345e888e0f2a5e2ba19196d6ed7a` | — |
| 1 | phase2-m1.patch | OK | OK | OK | `7786da478494a5f2334f652214195f57a32f2386` | 7 文件 +192/−7 |
| 2 | phase2-m6.patch | OK | OK | OK | `36357e5dc2f95e9ab76ed5d1c60d8bd27f0c9fa7` | 9 文件 +213/−14 |
| 3 | phase2-m2.patch | OK | OK | OK | `6b876a060f83791254c6f4b87a32182c95b3330d` | 21 文件 +1328/−274 |
| 4 | phase2-m3.patch | OK | OK | OK | `1612bc8ab28b08fb576e3453f953937d56c901aa` | 7 文件 +331/−1 |
| 5 | phase2-m4.patch | OK | OK | OK | `b750b470a9030f7668f3d3f9ff33a4e32923138f` | 8 文件 +494/−1 |
| 6 | phase2-m5.patch | OK | OK | OK | `8a16661707507ceacaa7c117bb10bd6b55191b97` | 5 文件 +870/−0 |

> 说明：M1 补丁 `generate.js` 有 1 处行尾空格告警，不影响应用与 lint；未修改补丁内容。

### 4.2 累积补丁一致性（`/tmp/p2/cum`）

| 项 | 结果 |
| --- | --- |
| `phase2-cumulative.patch` `git apply --check`（干净 PHASE2_BASE） | OK |
| 应用后 `git write-tree` | `8a16661707507ceacaa7c117bb10bd6b55191b97` |
| 与顺序应用最终 tree 比对 | **完全一致** |
| 累积补丁反向 `git apply -R --check`（在最终树上） | OK |

### 4.3 每个批次树可独立回退

六个增量补丁在各自"应用后树"上 `git apply -R --check` 全部通过（见 §4.1 列），满足"可独立回退"。

### 4.4 与开发侧最终提交比对

- 尝试 `git fetch origin d9a45769865b9dd653f08c8ef4b6eaa78bb76ed2` → `not our ref`；本地与 `origin/master` 均无此对象（该提交只在开发侧本地分支，未推送）。
- 因此**无法直接读取该提交的 tree**。间接比对：开发侧 `phase2-verification.md` 第 98 行记录"最终 tree = `8a166617…`"，与本次补丁应用结果**完全一致**。
- 结论：补丁应用后的最终树与开发侧声明的最终提交树一致（提交本身不可获取，标注为间接验证）。

---

## 5. 补丁后门禁实测（最终树 `8a16661`）

| 门禁 | 基线实测 | 补丁后实测 | 判定 |
| --- | --- | --- | --- |
| Debug 构建 | 0 警告 / 0 错误 | **0 警告 / 0 错误** | 通过（不高于基线） |
| Release 构建 | 0 警告 / 0 错误 | **0 警告 / 0 错误** | 通过 |
| MSTest | 17 / 8 / 9 | **17 / 8 / 9** | 通过（集合一致） |
| 前端 lint | 0/0 | **0/0（退出码 0）** | 通过 |
| 前端 build | 成功，5 条既有告警，8,997,943 B | **成功，5 条既有告警，8,999,033 B（+1,090 B）** | 通过（无新增告警） |
| M1 树前端（单独实测） | — | lint 0/0；build 成功；5 条既有告警；`dist` 8,998,102 B | 通过 |
| M2/M3/M4/M6 | — | 补丁不含前端文件（`grep '^diff --git a/src/admin'` 计数为 0），未单独跑 lint | 符合"仅 M1/M5 触碰前端" |

失败集合比对命令与结果：

```bash
grep 'outcome="Failed"' base.trx  | grep -o 'testName="[^"]*"' | sort -u > base-failed.txt
grep 'outcome="Failed"' final.trx | grep -o 'testName="[^"]*"' | sort -u > final-failed.txt
diff base-failed.txt final-failed.txt   # 无输出
```

**结论：失败用例名集合 9/9 完全一致，无新增失败、无"顺手修好"。**

---

## 6. 静态自检

| 检查项 | 命令 | 结果 |
| --- | --- | --- |
| `Migrations/**` 零 diff | `git diff --name-only BASE HEAD -- src/api/FastFrame.Database/Migrations` | **0 个文件** |
| 构建/依赖产物零 diff | `git diff --name-only BASE HEAD \| grep -E '(^\|/)(bin\|obj\|node_modules\|dist)/\|public/libs\|wwwroot/lib'` | **0 个文件** |
| `*.template.cs` 零 diff | `git diff --name-only BASE HEAD \| grep '\.template\.cs'` | **0 个文件** |
| `BaseEntityMapping.cs`、`ResourceMapping.template.cs` | `git diff --name-only` | **0 个文件** |
| 新项目依赖方向 | `grep -rn FastFrame.Application src/api/FastFrame.Metadata` | **0 处**；csproj 仅引用 Entity/Infrastructure/Database/Repository |
| `ModuleStruct`/`ModuleFieldStrut` 独占 | 逐批 `git diff` 统计 | 仅 **M1** 修改（2 文件），M2–M5 为 0 |
| 补丁凭据扫描 | 私钥 `BEGIN ... PRIVATE KEY`；新增行 `password=/server=/User ID=` | **0 命中**；无部署口令、无私钥、无真实连接串 |
| `appsettings.json` | `git diff BASE HEAD` | 仅新增 `Feature` 段（6 组开关，默认值符合计划） |
| `package.json`/`package-lock.json` | `git diff --name-only` | **0 个文件** |
| 测试工程/用例 | `git diff --name-only -- FastFrame.Test` | **0 个文件** |
| 裸 SQL 脚本 | `git diff --name-only \| grep '\.sql$'` | **0 个文件** |
| 新增实体/映射范围 | 文件清单 | 仅 `Entity/Metadata/**`、`Entity/Basis/AuditLog.cs`、`Entity/Basis/Resource.cs`、`Mapping/Metadata/**`、`Mapping/Basis/AuditLog/**`、`Mapping/Basis/Resource/ResourceMapping.cs`，均在允许范围 |
| `Program.cs` 阶段二标记 | `grep -c '\[phase2-m'` | 10 处 |
| 变更总量 | `git diff --name-status BASE HEAD` | 50 个文件（后端 48 + 前端 2） |

> 观察（非补丁问题）：仓库将 `FastFrame.Application/Entity/Infrastructure/WebHost.xml` 四个文档文件纳入版本管理，任何一次 `dotnet build` 都会重写它们，使 `git status` 非空；**基线同样如此**，与阶段二补丁无关。核对补丁内容时以提交树为准（上述 50 个文件不含这 4 个 XML）。

---

## 7. API 兼容性

### 7.1 现有端点

- 控制器路由/动作属性基线 75 条 → 补丁后 82 条，`diff` 结果**只有新增**（2×`[HttpGet]`、1×`[HttpPatch("{module}")]`、1×`[HttpPost]`、3×控制器 `[Route]`），**无删除、无修改**。
- 现有控制器中只有 `CommonController` 被修改：`ModuleStruts` 返回类型由 `ModuleStruct` 改为 `ActionResult<ModuleStruct>`（`CommonController.cs:42`），HTTP 响应体不变，新增 `ETag` 响应头与 304 能力；请求参数未变。
- `BaseController`、`BaseCURDController`、`OaLeave` 等现有控制器动作签名零改动。
- `ExceptionMiddleware` 仅新增 `ValidationException` 分支（400 + `Errors`），`UniqueException`/`MsgException`/`NotFoundException`/兜底分支逻辑与字段保持不变（`ExceptionMiddleware.cs:25-80`）。
- 响应字段：`ModuleStruct` 新增 `Version/SchemaRevision/Tenant_Id/AllowImport`（`ModuleStruct.cs:57-72`），`ModuleFieldStrut` 新增 `DataType/Widget/Props/OrderVal/Permission/Ext`（`ModuleFieldStrut.cs:88-113`），均为**新增可选字段**；原有字段名称/类型/语义未变。`Resource.Tenant_Id` 标注 `[Exclude]`，不进入模块元数据与页面。
- `ModuleStruct.Form` 由"进程内首次生成后缓存"改为"每次请求生成"（`MetadataResolver.cs:96`），JSON 结构不变，属计划要求的行为修正。

**API 兼容结论：通过（只增不改）。**

### 7.2 新增端点与权限键（实际生效值）

权限键由 `PermissionMiddleware.cs:43-50` 按 `{控制器名去 Controller}.{key}` 生成；`ApplicationInitialProvider.cs:110-117` 同规则注册权限定义。

| 端点 | 权限键（实际） | 权限键（交付文档） | 一致性 |
| --- | --- | --- | --- |
| `PATCH /api/studio/metadata/{module}` | **`StudioMetadata.Update`** | `Studio.Update` | **不一致（问题 P-04）** |
| `GET /api/AuditLog/List` | `AuditLog.List` | `AuditLog.List` | 一致 |
| `GET /api/Import/Template` | `Import.Import` | `Import.Import` | 一致 |
| `POST /api/Import/Upload` | `Import.Import` | `Import.Import` | 一致 |

新增端点请求/返回：

- `PATCH /api/studio/metadata/{module}`：`MetadataPatchInput`（Description/IsTree/AllowImport/Fields[]/Rules[]），返回 `{ Module, Version }`。
- `GET /api/AuditLog/List?module=&billId=&page_index=&page_size=`：返回分页 `AuditLog`。
- `GET /api/Import/Template?module=`：返回 `.xlsx` 文件流。
- `POST /api/Import/Upload?module=&skip_error_rows=`：`IFormFile file`，返回 `ImportResult { Total, Success, Failed, Errors:[{Row,Field,Message}] }`。

---

## 8. M1–M6 验收标准逐项核对

> 等级：L1 静态 / L2 构建 / L3 单测 / L4 前端 / L5 运行期 / L6 浏览器。L5/L6 在本环境一律标"未覆盖"，不以 L1–L4 代替。

### M1 元数据契约加固与版本化

| 验收项 | 等级 | 证据（文件:行号） | 结论 |
| --- | --- | --- | --- |
| 响应只增字段，原字段零变化 | L1 | `ModuleStruct.cs:57-72`、`ModuleFieldStrut.cs:88-113`；两文件仅 M1 修改 | 通过 |
| `AllowImport` 默认 false、`SchemaRevision=1` | L1 | `ReflectionMetadataProvider.cs:151-152` | 通过 |
| 版本为纯函数 SHA256 前 16 位小写 | L1 | `MetadataVersion.cs:12-59`（无 IO/DI） | 通过 |
| ETag 写入 + `If-None-Match` 命中 304 空体 | L1/L5 | `CommonController.cs:42-77` | 代码符合；**HTTP 未覆盖** |
| `If-None-Match` 大小写/弱标签/`*` | L1 | `CommonController.cs:65-77` | 通过（未处理单头多值逗号列表，边界见 P-08） |
| 开关关闭行为等价基线 | L1 | `CommonController.cs:51-52`（`GetValue(..., true)`） | 通过 |
| 前端缓存键 `name@version` + 失败回退 | L1/L6 | `generate.js:71-92` | 代码符合；**浏览器未覆盖** |
| `appsettings.json` 6 组开关 | L1 | `appsettings.json` Feature 段 | 通过 |
| 改任一实体特性后 ETag 变化 | L1 | `MetadataVersion.cs:30-54` 未包含 `Rules` | **部分满足（P-05）** |

### M6 租户上下文与附件隔离

| 验收项 | 等级 | 证据（文件:行号） | 结论 |
| --- | --- | --- | --- |
| `ITenantContext`（AsyncLocal，Set/Push） | L1 | `ITenantContext.cs:32-57` | 通过 |
| 会话解析租户后写入上下文 | L1 | `AppSessionProvider.cs:25,159` | 通过 |
| 中间件在会话初始化之后 | L1 | `Program.cs:354-358`、`TenantContextMiddleware.cs:12-22` | 通过 |
| 缓存键含租户段，无租户走 `global` | L1 | `CacheProvider.cs:49-59` | 通过 |
| 新文件写 `{tenant}/{yyyy}/{MM}/{dd}/{id}` | L1 | `LocalResourceProvider.cs:70-90` | 通过 |
| 读取双探（先新后旧） | L1 | `LocalResourceProvider.cs:44-68` | 通过 |
| `Resource.Tenant_Id` 映射（长度 25 + 固定索引名） | L1 | `Resource.cs:51-56`、`ResourceMapping.cs:17-30` | 通过 |
| `BaseEntityMapping`/`ResourceMapping.template.cs` 零改动 | L1 | `git diff` 0 | 通过 |
| 跨租户访问 → **404（不是 500）** | L1/L5 | `ResourceService.cs:74-78` 返回 null；`ResourceMiddleware.cs:92-93` 未判空 → NRE → 500 | **不满足（P-01）；HTTP 未覆盖** |
| 未迁移即发布导致附件不可用的硬门禁 | L1 | `phase2-migration-commands.md` §4、§6 | 通过（文档明确） |
| 迁移先于 M6 发布、存量 Tenant_Id 回填责任 | L1 | 同上 §4.1、§6 | 通过 |

### M2 元数据覆盖层与双源合并

| 验收项 | 等级 | 证据（文件:行号） | 结论 |
| --- | --- | --- | --- |
| 新项目 `FastFrame.Metadata` 入 sln，引用方向无环 | L1 | `FastFrame.Metadata.csproj`；`FastFrame.sln:37`；`FastFrame.WebHost.csproj:80` | 通过 |
| 不引用 `FastFrame.Application` | L1 | grep 0 处 | 通过 |
| 双源合并：反射 → 全局 → 租户，空值不覆盖 | L1 | `DbMetadataProvider.cs:22-88`、`MetadataResolver.cs:86-93,156-201` | 通过 |
| 覆盖后重算版本 | L1 | `MetadataResolver.cs:199-200` | 通过（规则不参与，见 P-05） |
| `Feature:MetaOverlay=false` 不查覆盖表 | L1 | `MetadataResolver.cs:77-92` | 通过 |
| `Form` 每次请求生成、默认值不丢失 | L1 | `DefaultModuleDefaultValueProvider.cs:16-42`、`MetadataResolver.cs:95-97` | 通过 |
| `RegisterModule` 覆盖语义、重复不抛 | L1 | `MetadataResolver.cs:120-140` | 通过 |
| 保存端点单 DbContext 一次提交 + 失效缓存 | L1 | `StudioMetadataController.cs:44-128` | 通过 |
| 保存端点在租户下可用、全局行可更新 | L1/L5 | `StudioMetadataController.cs:49,74,106` + `BaseQueryable.cs:35-37` | **不满足（P-02）；DB 未覆盖** |
| 覆盖层读写/版本变化 | L5 | — | **未覆盖** |

### M3 服务端校验

| 验收项 | 等级 | 证据（文件:行号） | 结论 |
| --- | --- | --- | --- |
| 默认全关（白名单空） | L1 | `RuleEngine.cs:21-36`、`appsettings.json` | 通过 |
| 校验在 `MapTo/MapSet` 之前 | L1 | `BaseService.cs:262-272,277,408` | 通过 |
| 未给被测服务新增构造依赖 | L1 | 通过 `loader.GetService<IRuleEngine>()` 可选解析 | 通过 |
| 内置规则 required/stringLength/range | L1 | `RuleEngine.cs:96-148`、`ReflectionMetadataProvider.cs:175-187` | 通过 |
| 错误体 400 + `{Message, Code:-3, Errors:[{Field,Message}]}` | L1/L5 | `ExceptionMiddleware.cs:41-50`、`IRuleEngine.cs:38-61` | 代码符合；**HTTP 未覆盖** |
| 原 `MsgException` 错误体不变 | L1 | `ExceptionMiddleware.cs:51-59` | 通过 |
| 开启模块后 400/200、存量数据合规 | L5 | — | **未覆盖** |

### M4 业务数据变更审计

| 验收项 | 等级 | 证据（文件:行号） | 结论 |
| --- | --- | --- | --- |
| 未改变 UPDATE 全列覆盖语义 | L1 | `BaseRepository.cs:256-277`（`State=Modified`）；`IsModified` 0 处 | 通过 |
| diff 只读 Original/CurrentValues | L1 | `BaseRepository.cs:128-176` | 通过 |
| 提交后事件写入、异常不冒泡 | L1 | `BaseRepository.cs:60-78,291-300` | 通过 |
| `Batch_Id` 同请求共享 | L1 | `BaseRepository.cs:28-34` | 通过（运行期未覆盖） |
| 敏感字段脱敏 | L1 | `AuditOptions.cs:14-44`；M4 前后值均脱敏 | 通过 |
| 不审计自身、不审计查询 | L1 | `BaseRepository.cs:36-38`；仅 Add/Update/Delete 挂载 | 通过 |
| 审计落库/回滚无痕/并发/性能 | L5 | — | **未覆盖** |
| `GET /api/AuditLog/List` 可用且租户隔离 | L1/L5 | `AuditLogController.cs:27-46`；`AuditLog.cs:9` 未实现 `IHasTenant` | **租户隔离缺口（P-03）；HTTP 未覆盖** |

### M5 Excel 导入

| 验收项 | 等级 | 证据（文件:行号） | 结论 |
| --- | --- | --- | --- |
| 模板复用导出列定义、三页签、必填红字 | L1 | `ExcelImportProvider.cs:117-173`、`390-396` | 通过 |
| 表头严格（缺列/多列/重复） | L1 | `ExcelImportProvider.cs:408-438` | 通过 |
| 单次 ≤5000、每批 500、错误 ≤200 | L1 | `ExcelImportProvider.cs:35-45,218-221,261-267` | 通过 |
| 默认整单事务；`skip_error_rows` 按批 | L1 | `ExcelImportProvider.cs:301-388` | 通过 |
| 复用 M3 `IRuleEngine` | L1 | `ExcelImportProvider.cs:197,248-259` | 通过 |
| 关联/字典/枚举/日期/数组解析 | L1 | `ExcelImportProvider.cs:440-620` | 通过 |
| 开关双条件（Enabled + Modules） | L1 | `ExcelImportProvider.cs:93-103` | 通过 |
| 前端按钮仅 `AllowImport==true`、结果转义 | L1/L6 | `ListPageCore.js:82-88,947-987` | 代码符合；**浏览器未覆盖** |
| 独立 `BaseImportController` 基类 | L1 | 实际为 `ImportController : ControllerBase`（`ImportController.cs:16`） | **实现偏差（P-06）** |
| 实际导入/回滚/关联解析 | L5 | — | **未覆盖** |

---

## 9. 迁移命令核验

| 检查点 | 结果 |
| --- | --- |
| 生成迁移为完整可复制的一整行 | 通过：`cd "$(git rev-parse --show-toplevel)/src/api" && dotnet ef migrations add Phase2_Metadata_Audit_TenantResource --project FastFrame.Database --startup-project FastFrame.WebHost --context DataBase --configuration Release` |
| 应用迁移为完整可复制的一整行 | 通过：`cd "$(git rev-parse --show-toplevel)/src/api" && dotnet ef database update --project FastFrame.Database --startup-project FastFrame.WebHost --context DataBase --configuration Release` |
| 含 `cd` 到实际 api 目录 | 通过（`git rev-parse` 形式可移植；另见 P-07 的绝对路径变体问题） |
| 含 `--configuration Release` | 通过（两条命令均含） |
| 无裸 SQL 脚本 | 通过：补丁与交付物中 `.sql` 文件 0 个，仅有命令与结构变更说明 |
| 迁移先于 M6 发布 | 通过：文档 §4.1 明确"先迁移后发布"，并说明未迁移时 `Resource` 查询失败 |
| 存量 `Tenant_Id` 回填责任 | 通过：§6 明确由用户按业务回填，交付方不执行、不提交 SQL |
| 结构变更清单 | 通过：3 张 Metadata 表 + `Basis_AuditLog` + `Basis_Resource.Tenant_Id`（含索引） |

---

## 10. 未覆盖的运行期清单（不得判为通过）

以下均因无 MySQL/Redis、未执行迁移、未启动 WebHost、无浏览器会话而**未实测**：

**数据库相关（需迁移后）**
1. M1：`ETag`/304 的实际网络表现、前端 `name@version` 缓存命中与刷新。
2. M2：覆盖层三表读写、全局→租户合并、`PATCH /api/studio/metadata/{module}` 落库与版本变化、默认值 `Create_User_Id/CreateTime`。
3. M3：开启白名单后 400 错误体 `Errors` 的字段定位、合法数据 200、存量数据兼容。
4. M4：审计落库、字段级 diff、`Batch_Id` 共享、事务失败无痕、并发、敏感字段落库脱敏、`GET /api/AuditLog/List` 分页与权限。
5. M5：模板下载、实际导入、表头拒绝、关联名称解析/重名、字典/枚举、默认回滚与 `skip_error_rows`、5000 行上限。
6. M6：`Resource.Tenant_Id` 读写、索引、同租户 MD5 去重、跨租户访问状态码、附件双探与存量文件可读、缓存键租户前缀、无租户后台任务 `global`。

**前端/浏览器**
7. M1 元数据缓存协商（304、失败回退不白屏）。
8. M5 "导入"按钮在 `AllowImport=true/false` 下的显示与上传结果弹窗。

**性能/并发**
9. M4 100 条更新耗时对比；M5 500+ 行导入耗时；并发更新语义（P1-12 计划未改）。
10. M6 多租户隔离的端到端越权验证（当前静态已发现 P-03 缺口）。

---

## 11. 问题清单（仅记录，不修复）

严重度定义：高=可阻塞上线/数据泄漏；**中=功能不达验收或需返工**；低=文档/边界/体验。

### P-01（中）M6 跨租户附件访问返回 500，而非验收要求的 404

- 位置：`src/api/FastFrame.Application/Basis/Resource/ResourceService.cs:74-78`（跨租户返回 `null`）；`src/api/FastFrame.WebHost/Middleware/ResourceMiddleware.cs:92-93`（未判空直接 `resourceStreamInfo.GetResourceReader()`）。
- 复现方式（需运行期）：MySQL + 迁移 + 两租户；租户 A 上传附件得到 `resource_id`；以租户 B 登录请求 `GET /api/file/{resource_id}`（下载/缩略图路径）。预期 404；静态链路推演为 `NullReferenceException` → `ExceptionMiddleware` 兜底 **500**（`ExceptionMiddleware.cs:70-79`）。
- 影响：越权仍被阻断（无数据泄漏），但错误语义不符验收（明确要求"404 不是 500"），前端/监控表现为系统错误。
- 备注：不存在的 `resource_id` 在基线同样会走空引用路径，属既有模式；但 M6 新增了"跨租户返回 null"的触发路径，且交付文档声称"404 语义"。

### P-02（中）M2 保存端点在非根租户下无法命中全局行并重复插入

- 位置：`src/api/FastFrame.WebHost/Controllers/Studio/StudioMetadataController.cs:49,74,103-106`（按 `Tenant_Id == null` 查询）；`src/api/FastFrame.Repository/BaseQueryable.cs:35-37`（仓储查询自动追加 `tenant_id == 当前租户`）；`ModuleMeta/FieldMeta/FieldRuleMeta : BaseEntity`（实现 `IHasTenant`）。
- 复现方式（需运行期）：设置非空租户上下文，连续两次 `PATCH /api/studio/metadata/oaLeave`，查询 `Metadata_ModuleMeta`/`Metadata_FieldMeta` 行数；预期同一行被更新，实际每次新增一行（且 `Tenant_Id=当前租户`），全局行不可达。若 `EF.Property("tenant_id")` 与模型属性 `Tenant_Id` 大小写不匹配，则该端点在该租户下直接抛错（需实测确认是"过滤"还是"异常"）。
- 影响：全局覆盖无法维护、重复行导致 `DbMetadataProvider.cs:52-72`（无稳定排序）合并结果不确定；元数据版本随重复保存抖动。

### P-03（中）审计列表未做租户过滤，多租户下可跨租户查看

- 位置：`src/api/FastFrame.Entity/Basis/AuditLog.cs:9`（`AuditLog : IEntity`，未实现 `IHasTenant`）；`src/api/FastFrame.WebHost/Controllers/Basis/AuditLog/AuditLogController.cs:29-45`（仅按 module/billId 过滤）。
- 复现方式（需运行期）：两租户分别产生审计记录；以租户 B 的有 `AuditLog.List` 权限用户调用 `GET /api/AuditLog/List`，预期仅 B 的记录，实际返回全部租户记录（`Tenant_Id` 字段可见）。
- 影响：多租户数据隔离缺口（审计数据可能含业务字段前后值）；属权限内可见，但跨租户可见不符合 M6 隔离目标。

### P-04（低）权限键文档与实际不一致

- 位置：`StudioMetadataController.cs:32` + `PermissionMiddleware.cs:43-50` → 实际键 `StudioMetadata.Update`；`phase2-pending-confirmations.md` 第 7 节写 `Studio.Update`。
- 影响：按文档授权会 403；发布配置前需按实际键授权或统一命名。

### P-05（低）ETag 版本未纳入校验规则，规则变更不触发版本变化

- 位置：`src/api/FastFrame.Infrastructure/Module/MetadataVersion.cs:30-54`（序列化不含 `field.Rules`）；`MetadataResolver.cs:193-196,199-200`（规则覆盖后重算版本仍不含规则）。
- 影响：仅修改 `[Range]`/`[Unique]` 等规则，或仅通过 M2 保存 `FieldRuleMeta` 时，`Version`/ETag 不变；前端 `name@version` 缓存不会刷新（验收"改任一实体特性后 ETag 必须变化"仅对已纳入序列化的属性成立）。
- 复现：静态可证；运行期可通过比较修改规则前后的 ETag 复验。

### P-06（低）M5 未按计划提供 `BaseImportController` 独立基类

- 位置：`src/api/FastFrame.WebHost/Controllers/ImportController.cs:14-16`（`ImportController : ControllerBase`）。
- 影响：功能等价、未改现有 `BaseController`/`BaseCURDController`，但与执行计划 §2.3/§3.2 的文件与架构约定不一致，文档需同步或补基类。

### P-07（低）迁移文档绝对路径变体指向其他工作区

- 位置：`phase2-migration-commands.md` §7（`/workspace/FastFrame-c4vzflf3/src/api`）。
- 影响：该路径在本任务工作区（`/workspace/FastFrame-k7cg7ty6`）不存在，复制该变体会失败；主命令（`git rev-parse` 形式）可移植，建议删除环境相关绝对路径或改为占位符。

### P-08（低）边界：`If-None-Match` 单头多值未拆分；`FieldRuleMeta.Message` 不生效

- `If-None-Match` 按 `StringValues` 逐值比较（`CommonController.cs:56,65-77`），若代理/客户端把多个 ETag 合并到一行（`"a", "b"`）不会命中 304。
- `FieldRuleMeta.Message` 被保存但未使用：`MetadataResolver.cs:193-196` 构造 `ModuleFieldRule` 只传 `RuleName/RulePars`，而 `ModuleFieldRule` 无 Message 字段。
- `ExcelImportProvider.cs:449-460`：文件/多文件（`Relate=Resource`）字段未给出"不支持导入"的明确提示，而是走关联名称解析后报错，提示语与交付说明不完全一致。

> 另：构建会重写 4 个受版本管理的 `*.xml` 文档（基线同样如此），导致 `git status` 非空；建议后续将生成文档移出版本管理，本报告不作为阶段二缺陷计。

---

## 12. 证据、路径与校验值

### 12.1 共享目录（报告与补丁）

- 本报告：`/trae/shared/agv2_30d9d66d0ca2082176b9dca4deedfe496a1b24ce/lowcode-delivery/phase2-independent-regression.md`
- 补丁：`/trae/shared/agv2_30d9d66d0ca2082176b9dca4deedfe496a1b24ce/lowcode-delivery/patches/`

### 12.2 任务工作区副本（可预览）

- 报告副本：`/workspace/FastFrame-k7cg7ty6/delivery/phase2/phase2-independent-regression.md`
- 补丁：`/workspace/FastFrame-k7cg7ty6/delivery/phase2/patches/`（6 个独立补丁 + 1 个累积补丁）

### 12.3 补丁 SHA256

| 补丁 | SHA256 |
| --- | --- |
| phase2-m1.patch | `38846e1719079262a52fce70177df7fa26b8084967d87b8bc749a6330f17089c` |
| phase2-m6.patch | `f3c84bd872d37c0b477525b62514b3a9072be8dd5c344d2ff219edfc3ced20db` |
| phase2-m2.patch | `49863a0fa45630b11e2b2bc971b105c004de2176f31de32f4cfc486ccb2f49ad` |
| phase2-m3.patch | `d1805c23ce2c2d20870c3144659288e54b0e876c3f1aa49c227068fb7ee0161a` |
| phase2-m4.patch | `cb790d97ac04bbb4fc2b349e8037f34be9b22da254b61042d983f29aa80e9932` |
| phase2-m5.patch | `db98df4c735a8eec1ca40cb516da7f92661e57d728f615515f3dcf069667f171` |
| phase2-cumulative.patch | `af699fe2ddf12af21e5b5c42fdac693d5f5b47adedc1cb5cd227761c5a36e607` |

### 12.4 实测日志（本机，未纳入交付）

`/tmp/p2/base-{debug,release,test,lint,build,npm-install}.log`、`/tmp/p2/final-{debug,release,test,lint,build,npm-install}.log`、`/tmp/p2/m1-{lint,build}.log`、`/tmp/p2/{base,final}.trx`、`/tmp/p2/{base,final}-failed.txt`。

---

## 13. 结论与建议（不代替协调方决策）

- **门禁层面通过**：基线可复现、补丁可应用/可回退、顺序与累积结果一致、构建 0/0、失败集合 100% 一致、前端 lint/build 通过、静态与 API 兼容满足"只增不改"。
- **验收层面有条件**：M6 的跨租户 404（P-01）、M2 保存端点租户行为（P-02）、审计列表租户隔离（P-03）需修复或明确接受；P-04～P-08 为文档/边界问题。
- **运行期结论缺失**：按执行计划 §1.3，L5/L6 未执行，不得以本次 L1–L4 结果替代。建议在具备 MySQL + Redis + 已迁移 + 可登录双租户的环境，按第 10 节清单复验后再决定是否上线。
- 本次未修改任何源码、未执行任何 EF 命令/DDL、未推远端、未建 PR；等待协调方安排返工与联调环境。
