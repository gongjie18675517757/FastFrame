# FastFrame 阶段二（M1–M6）独立整体回归报告（第二轮 · 回归修复复验）

> 执行方：测试工程师（独立复验，不引用开发侧门禁结论）
> 日期：2026-12-19
> 对象：分支 `phase2-m1-m6-fix`，最终提交 `ce106a01c38505c96245e642c844fea6ba1d9cb4`，tree `14db08768e7d68974af14430712d18e2752f7091`
> 范围：干净基线复现、更新后六补丁顺序/累积/回退、Debug/Release 构建、MSTest、前端 lint/build、P-01～P-08 逐项复核、静态与 API 兼容、迁移文档
> 约束遵守：未修改任何源码、未执行任何 EF 命令或 DDL、未推远端、未建 PR

---

## 1. 总结论

**通过（可进入交付）**，附运行期未覆盖声明。

| 门禁 | 基线（PHASE2_BASE） | 更新补丁后 | 判定 |
| --- | --- | --- | --- |
| 六补丁顺序应用最终 tree | — | `14db08768e7d68974af14430712d18e2752f7091`（与交付声明一致） | 通过 |
| 累积补丁 tree | — | `14db0876…`（与顺序应用完全一致） | 通过 |
| 每个增量补丁 `-R --check` | — | 六补丁在各自批次树全部通过 | 通过 |
| Debug 构建 | 0 警告 / 0 错误 | 0 警告 / 0 错误 | 通过 |
| Release 构建 | 0 警告 / 0 错误 | 0 警告 / 0 错误 | 通过 |
| MSTest | 17 / 通过 8 / 失败 9 | 19 / 通过 10 / 失败 9 | 通过（失败集合逐字一致，新增 2 例全通过） |
| 前端 lint | 0 错误 0 警告 | 0 错误 0 警告 | 通过 |
| 前端 build | 成功，5 条既有 `INEFFECTIVE_DYNAMIC_IMPORT`，`dist` 8,997,943 B | 成功，同样 5 条，`dist` 8,999,033 B | 通过（无新增告警） |
| 上一轮 3 中危 + 5 低危 | 全部存在 | P-01～P-08 静态落点全部命中 | 关闭 |
| 静态自检 | — | `Migrations/**`、构建产物、`*.template.cs` 零 diff；无凭据；无裸 SQL | 通过 |
| API 兼容 | — | 动作 66 → 70，仅新增，无删除/改名 | 通过 |

**结论依据**：更新后的补丁在干净基线上一比一复现出交付声明的 tree；自动化门禁无回退；上一轮报告的中危 P-01/P-02/P-03 与低危 P-04/P-05/P-07/P-08 已在代码层面落实并被本次复验确认；P-06 以“保持现有 API 不重构”的方式处理并在交付说明中解释，符合“不强行重构、现有 API 不变”的约束。

**仍需条件说明**：本环境无 MySQL / Redis、未执行迁移、未启动 WebHost，所有 L5（运行期）/L6（浏览器）验收项一律标注 **未覆盖**，不以静态结论替代（见第 8 节）。另发现 1 条**基线遗留**风险（R-2，非本次补丁引入，见第 7 节），建议在运行期复验中优先确认。

---

## 2. 环境与输入

| 项 | 值 |
| --- | --- |
| 操作系统 | Debian GNU/Linux 13（容器） |
| .NET SDK | 11.0.101（`$HOME/.dotnet`） |
| Node / npm | v22.23.4 / 10.9.9 |
| 数据库 / 缓存 | **无 MySQL、无 Redis**；未迁移；未启动 WebHost |
| 上游基线 | `master` @ `acb2db2c3002035786a1fda123865bfdda7043fc` |
| 基线补丁 | `fastframe-upgrade/final-upgrade.patch`、`delivery/optimizations.patch` |
| 交付补丁目录 | `lowcode-delivery/patches/`（7 个文件，SHA256 与 verification 文档一致） |
| 克隆目录 | `/tmp/p2v2/seq`（基线）、`/tmp/p2v2/seq2`（顺序应用）、`/tmp/p2v2/cum`（累积） |

补丁 SHA256（实测，与 `phase2-verification.md` 记录逐字一致）：

| 补丁 | SHA256 |
| --- | --- |
| phase2-m1.patch | `d8aa99067cec18cb2626bc43187dac70228d5a8f28ad48e1d8e12662bdfac900` |
| phase2-m6.patch | `fb539e0f8d013a27680dee836a52ea76d47f31bc261c2703a9738bffb30ed30c` |
| phase2-m2.patch | `c17edbd9dbe1572515fbdb0ed473f65a6860af0b8b76870b3392478bb9c7e966` |
| phase2-m3.patch | `01aa96795a00e08cf19e54453259d47a36e92dad6a79e46490222bc9e8d6b835` |
| phase2-m4.patch | `4f4cafe6bb94cd4ebe1ed6df2edb80acbecd543044567568b8ade930fb7b2a4f` |
| phase2-m5.patch | `f7f43a60515bca58074c2a825aaba8aa983532f2efc1a6891d7ae9bf224bfbcc` |
| phase2-cumulative.patch | `c6751f2269be0d8a006b3134fe1272c1bc63a6ad1a0fdc09792e6c026dc27bdf` |

---

## 3. 干净基线与补丁复现

### 3.1 PHASE2_BASE

```bash
git clone <workspace> /tmp/p2v2/seq && cd /tmp/p2v2/seq && git checkout acb2db2c
git apply --check <final-upgrade.patch> && git apply <final-upgrade.patch>
git apply --check <optimizations.patch>  && git apply <optimizations.patch>
git add -A && git commit -m "chore: phase2 baseline"
```

| 项 | 结果 |
| --- | --- |
| 两个基线补丁 `--check` / `apply` | 均成功（`final-upgrade.patch` 有既有行尾空白告警，不影响应用） |
| **PHASE2_BASE tree** | `a9499edb2a6a345e888e0f2a5e2ba19196d6ed7a`（与上一轮一致，基线未漂移） |
| 工作树残留 | 0 |

### 3.2 六个增量补丁顺序应用（干净 PHASE2_BASE）

顺序按交付说明：**M1 → M6 → M2 → M3 → M4 → M5**。每步 `git apply --check` → `git apply` → 在当批树上 `git apply -R --check` → 提交并记录 tree。

| 顺序 | 补丁 | `--check` | `apply` | `-R --check`（当批树） | 本步 tree | 变更规模 |
| --- | --- | --- | --- | --- | --- | --- |
| 0 | PHASE2_BASE | — | — | — | `a9499edb…` | — |
| 1 | phase2-m1.patch | OK | OK | OK | `e2d1ea5f0353ffc6949d5d627f563b6945b399f6` | 10 文件 +276/−7 |
| 2 | phase2-m6.patch | OK | OK | OK | `1db9a1f41451ca05c9603d379d2ba25d09219aca` | 10 文件 +226/−14 |
| 3 | phase2-m2.patch | OK | OK | OK | `08bceaed3df9eb1cca0207c5c4b5a1722ad04725` | 21 文件 +1352/−274 |
| 4 | phase2-m3.patch | OK | OK | OK | `a43472e86508b05f45e9e76bea3e91218697e29d` | 7 文件 +337/−1 |
| 5 | phase2-m4.patch | OK | OK | OK | `b1b47a3fb823a8f770f155712c0b954729996d7f` | 8 文件 +500/−1 |
| 6 | phase2-m5.patch | OK | OK | OK | `14db08768e7d68974af14430712d18e2752f7091` | 5 文件 +874/−0 |

- **最终 tree `14db08768e7d68974af14430712d18e2752f7091`，与交付声明逐字一致。**
- 回退语义说明：六个补丁是**增量**补丁，`-R --check` 只能在其“应用后的当批树”上成立（六次全部通过）。在最终树上只有最后一个（m5）可反向，其余失败属增量补丁的正常语义，**不是缺陷**，也不影响“可独立回退”要求。

### 3.3 累积补丁一致性

| 项 | 结果 |
| --- | --- |
| `phase2-cumulative.patch` `--check`（干净 PHASE2_BASE） | OK |
| 应用后 `git write-tree` | `14db08768e7d68974af14430712d18e2752f7091` |
| 与顺序应用最终 tree 比对 | **完全一致** |
| 累积补丁 `-R --check`（最终树） | OK |

### 3.4 与开发侧最终提交比对

`git fetch origin ce106a01c38505c96245e642c844fea6ba1d9cb4` → `not our ref`（分支未推送，符合交付声明）。因此以 **tree 比对**为准：本地复现 tree 与声明的 `14db0876…` 逐字一致，等价于提交内容一致。

---

## 4. 门禁实测对照

### 4.1 构建与单测

| 门禁 | 基线实测 | 补丁后实测 | 判定 |
| --- | --- | --- | --- |
| `dotnet build FastFrame.sln -c Debug` | 成功，0 警告 / 0 错误 | 成功，0 警告 / 0 错误 | 不高于基线 |
| `dotnet build FastFrame.sln -c Release` | 成功，0 警告 / 0 错误 | 成功，0 警告 / 0 错误 | 不高于基线 |
| `dotnet test FastFrame.Test -c Debug` | 总计 17 / 通过 8 / 失败 9 | **总计 19 / 通过 10 / 失败 9** | 通过 |

失败用例名集合（唯一比对口径，`diff` 无输出）：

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

- 9 个失败用例**逐字一致**，无新增失败、无“顺手修好”。
- 总数 17→19、通过 8→10，来源为新增 2 个离线用例，trx 实测均为 `outcome="Passed"`：
  - `MetadataVersion_ChangesWhenRulesChange`（P-05）
  - `ETagMatcher_MatchesMultiValueWeakTagAndStar`（P-08a）
- 9 个基线失败原因仍为环境依赖（`Unable to resolve service for type IOptionsMonitor<...>`）与两条既有断言差异，与补丁无关。

### 4.2 前端

| 门禁 | 基线实测 | 补丁后实测 |
| --- | --- | --- |
| `npm run lint` | 退出码 0，0 error / 0 warning | 退出码 0，0 error / 0 warning |
| `npm run build` | 成功；5 条 `INEFFECTIVE_DYNAMIC_IMPORT`；`dist` 8,997,943 B | 成功；同样 5 条；`dist` 8,999,033 B（+1,090 B） |

补丁只触碰 `src/admin/vue-admin/src/generate.js`、`components/Page/ListPageCore.js` 两个前端文件，均在 M1/M5 批次内，已随最终树整体 lint/build 覆盖。

---

## 5. P-01～P-08 逐项复核（更新后补丁）

> 复核方式：在最终 tree（`14db0876`）上读代码定位落点；标 L1 的为静态确认，真实行为一律另列第 8 节“未覆盖”。

| 编号 | 上轮等级 | 修复声明 | 本次证据（最终 tree） | 判定 |
| --- | --- | --- | --- | --- |
| P-01 | 中 | null → 404 | `ResourceMiddleware.cs:92-98`（下载/缩略图）与 `:246-252`（分片上传提交）在 `TryGetResourceReader` 返回 null 时统一 `NotFound(context)`；`NotFound` 于 `:381-390` 固定写 404 + `{Code:404,Message:"资源过期"}`；null 由 `ResourceService.cs:70-78`（不存在 / 跨租户）产生 | 已修复（L1；端到端未覆盖） |
| P-02 | 中 | 全局行直读直写 | `StudioMetadataController.cs:49-50`（`dataBase.Set<ModuleMeta>()` + `Tenant_Id == null`）、`:57/60`（新建显式 `Tenant_Id = null`）、`:78-92`（FieldMeta 同法）、`:114-132`（FieldRuleMeta 同法）、`:138-143`（已有全局规则可更新参数/提示）、`:148-151`（一次 SaveChanges + 失效缓存）；`BaseQueryable.cs:36` 的仓储租户条件被绕开 | 已修复（L1；多租户连续 PATCH 未覆盖） |
| P-03 | 中 | 审计列表租户过滤 | `AuditLogController.cs:33-37`：`tenantId` 非空时 `query.Where(v => v.Tenant_Id == tenantId)`；根租户（空租户）不加条件保持全量。`AuditLog` 仅实现 `IEntity, INotGenerateKey`（`AuditLog.cs:9`），不走仓储租户条件，过滤语义确定 | 已修复（L1；双租户可见性未覆盖） |
| P-04 | 低 | 权限键文档更正 | `StudioMetadataController.cs:22-30`：`[Route("api/studio/metadata")]` + `[Permission("Update","维护元数据")]`；`PermissionMiddleware` 按 `控制器名去 Controller + "." + key` 生成 → 实际生效 `StudioMetadata.Update`。交付文档 `phase2-summary.md` §3/§4、`phase2-pending-confirmations.md` §8 均写 `StudioMetadata.Update`，已一致 | 已关闭 |
| P-05 | 低 | Rules 纳入版本哈希 | `MetadataVersion.cs:55-62`：规则按 `RuleName` → `RulePars` 稳定排序，序列化 `RuleName=pars@Message` 参与 SHA256；新增单测通过 | 已修复（L1 + L3） |
| P-06 | 低 | 不新增 `BaseImportController` | `ImportController.cs:16` 仍为 `: ControllerBase`；全仓 `grep BaseImportController` = 0；路由/契约与计划一致；`phase2-summary.md` §3 M5 给出不重构理由 | 按“保持 API 不变”处理，接受 |
| P-07 | 低 | 迁移文档去硬编码路径 | `phase2-migration-commands.md` §1/§2 为 `cd "$(git rev-parse --show-toplevel)/src/api" && dotnet ef ... --configuration Release` 一整行；§7 改为 `<仓库根目录>` 占位；四份交付文档 `grep '/workspace\|/home/\|/tmp/'` = 0 命中 | 已关闭 |
| P-08a | 低 | ETag 多值解析 | `ETagMatcher.cs:1-40`：按 `,` 拆分、去 `W/`、支持 `*`、忽略大小写与引号；`CommonController.cs:56` 改为调用；原私有 `IsETagMatch` 已删除（`:56` 处替换，净 −20 行） | 已修复（L1 + L3） |
| P-08b | 低 | `ModuleFieldRule.Message` | `ModuleFieldRule.cs:21` 新增 `Message`；`MetadataResolver.cs:195` 从 `FieldRuleOverlay.Message` 填充；`RuleEngine.cs:79-80` 命中内置规则且配置了提示时以自定义文案替换 | 已修复（L1；400 文案未覆盖） |
| P-08c | 低 | 文件字段导入提示 | `ExcelImportProvider.cs:452-453`：`Relate == Resource` 时抛 `InvalidOperationException("文件字段不支持导入")` | 已修复（L1；真实导入未覆盖） |

其余能力点复查（未被本轮修复触碰，仍与上一轮结论一致）：

- M1：`ModuleStruts` 契约仅新增 `Version/SchemaRevision/Tenant_Id/AllowImport`（`ModuleStruct.cs` diff 全为 `+`），`CommonController.cs:44-58` 在 `Feature:MetaVersioning`（默认 true）关闭时不写 ETag、不处理条件请求；前端缓存键 `name@version`（`src/generate.js:64` 注释与实现）。
- M2：`DbMetadataProvider.cs:24-37` 取 `Tenant_Id == null || == 当前租户` 并按“全局→租户”排序；`MetadataResolver.cs:156-195` 以 `??` 合并且不覆盖已有非空值；`Feature:MetaOverlay` 默认 false。
- M3：`BaseService.cs:264-279`（Add）与 `:407-423`（Update）在 `MapTo/MapSet` **之前**校验，`IServiceProvider.GetService<IRuleEngine>()` 可选解析未改构造依赖；`ExceptionMiddleware.cs:41-50` 返回 400 + `{Message, Code:-3, Errors:[{Field,Message}]}`，其余异常分支未变。
- M4：`BaseRepository.cs:129-158` 仅只读 `OriginalValues/CurrentValues` 做 diff，`:262-269` 仍先算 diff 再 `State = Modified`，**未改变全列覆盖语义**；`AuditWriter.cs` 在提交成功事件中独立 `SaveChanges` 且异常被吞；敏感字段按名脱敏。
- M5：模板/严格表头/分批/事务/5000 行上限/错误上限 200 未变；`ImportController.cs` 两个端点与 `Permission("Import")`。
- M6：`AppSessionProvider.cs:25` 优先 `ITenantContext.TenantId`；缓存键租户段与附件“先新后旧”双探未变；`Resource.Tenant_Id`（`Resource.cs:55`）与手写映射保持，模板映射零改动；`Feature:TenantNamespace` 默认 false。

---

## 6. 静态自检与 API 兼容

### 6.1 静态自检（基线 `a9499ed` → 最终 `14db0876`）

| 检查项 | 命令 | 结果 |
| --- | --- | --- |
| `Migrations/**` 零 diff | `git diff --name-only BASE HEAD -- src/api/FastFrame.Database/Migrations` | 0 文件 |
| 构建/依赖产物零 diff | 过滤 `bin|obj|node_modules|dist|public/libs|wwwroot/lib` | 0 文件 |
| `*.template.cs` 零 diff | `git diff --name-only BASE HEAD \| grep '\.template\.cs$'` | 0 文件 |
| 裸 SQL | `git diff --name-only BASE HEAD \| grep '\.sql$'` | 0 文件 |
| `FastFrame.Metadata` 依赖方向 | `grep -rn FastFrame.Application src/api/FastFrame.Metadata` | 0 处 |
| 补丁凭据扫描 | 7 个补丁 `grep -nE "PRIVATE KEY\|password=\|User ID=\|uid=\|pwd="` | 仅 2 处**上下文行**（`appsettings.json` 既有 `password=;` 本机空口令连接串），无新增凭据、无私钥 |
| 变更规模 | `git diff --name-only BASE HEAD \| wc -l` | 54 文件（后端 52 + 前端 2） |
| 新增实体/映射范围 | 文件清单 | 仅 `Entity/Metadata/**`、`Entity/Basis/AuditLog.cs`、`Entity/Basis/Resource.cs`、`Mapping/Metadata/**`、`Mapping/Basis/AuditLog/**`、`Mapping/Basis/Resource/ResourceMapping.cs` |
| 修复增量范围 | `git diff 8a16661(上轮最终 tree) 14db0876 --stat` | 11 文件（190+/53−），全部落在 P-01～P-08 声明落点（含新增测试） |

> 观察（基线同样存在，非补丁问题）：仓库把 `FastFrame.Application/Entity/Infrastructure/WebHost.xml` 纳入版本管理，任何 `dotnet build` 都会重写，使 `git status` 非空。

### 6.2 API 兼容

- 控制器 HTTP 动作属性总数：基线 **66** → 补丁后 **70**，新增 4 个，**无删除、无改名**：
  - `GET /api/AuditLog/List`（`AuditLogController`）
  - `GET /api/Import/Template`、`POST /api/Import/Upload`（`ImportController`）
  - `PATCH /api/studio/metadata/{module}`（`StudioMetadataController`）
- 现有控制器中仅 `CommonController` 被修改：`ModuleStruts` 返回类型改为 `ActionResult<ModuleStruct>` 并新增 ETag/304，**HTTP 响应体不变、请求参数不变**；其余控制器动作签名零改动（`git diff --stat` 仅 4 个控制器文件，其中 3 个为新增）。
- 响应字段：`ModuleStruct` / `ModuleFieldStrut` 变更全为 `+`，原有字段名/类型/语义未变。
- 权限键（实际生效）：`StudioMetadata.Update`、`AuditLog.List`、`Import.Import`，与交付文档一致。

---

## 7. 问题清单

### 7.1 上一轮问题关闭情况

| 编号 | 上轮等级 | 本轮状态 |
| --- | --- | --- |
| P-01 资源中间件 null→500 | 中 | **关闭**（代码落点确认；端到端未覆盖） |
| P-02 Studio 保存端点租户冲突/重复插入 | 中 | **关闭**（改为 DbContext 直连全局行；多租户运行期未覆盖） |
| P-03 审计列表无租户过滤 | 中 | **关闭** |
| P-04 权限键文档不一致 | 低 | **关闭** |
| P-05 Rules 未纳入版本 | 低 | **关闭**（含单测） |
| P-06 无 BaseImportController | 低 | **接受不重构**（API 不变，文档说明；不构成缺陷） |
| P-07 迁移文档硬编码路径 | 低 | **关闭** |
| P-08 ETag 多值 / Message / 文件字段提示 | 低 | **关闭**（含单测） |

### 7.2 本轮新增残留观察（不影响交付判定）

| 编号 | 等级 | 位置 | 现象 | 影响与建议 |
| --- | --- | --- | --- | --- |
| R-1 | 低 | `ResourceMiddleware.cs:220-221` | 分片上传“初始化”分支在 `TrySaveEmptyResource` 后直接解引用 `TryGetResourceReader` 结果，未判空 | 新建资源以当前租户落库并缓存，正常流程不会命中跨租户拒绝分支；仅在“缓存未按租户分段 + 同 ID 跨租户缓存串号”的理论组合下可能 500。属基线既有代码，P-01 要求的三条链路已覆盖。建议下一版顺手加固 |
| R-2 | 中（**基线遗留，非本补丁引入**） | `FastFrame.Repository/BaseQueryable.cs:36` | 条件写的是 `EF.Property<string>(v, "tenant_id")`，而实体属性/模型属性名为 `Tenant_Id`。用 EF Core 10 + MySQL 提供程序离线探针实测：小写名在**查询翻译阶段直接抛** `InvalidOperationException`（`EF.Property ... translation failed`），精确名正常生成 SQL | 触发条件为 `AppSession.Tenant_Id` 非空。M6 引入租户上下文后，**非根租户**下任何 `IHasTenant`（`BaseEntity` 派生）实体的仓储查询仍会走到该条件。M2 覆盖层用 `DbContext.Set<T>()` 直连、`AuditLog`/`Resource` 不实现 `IHasTenant`，均不受影响。该行在基线中即存在（`git show a9499edb:` 相同），不在本次补丁 diff 内；本环境无 MySQL 无法判定实际租户会话是否非空，故**不据此判不通过**，但建议纳入运行期复验第一优先级，并单独排期修复 |
| R-3 | 低（文档口径） | `MetadataResolver.cs:161-182`、`DbMetadataProvider.cs:47-71` | 合并使用 `??`，属“null 不覆盖”；写成空字符串的覆盖值仍会生效 | 与文档“空值不覆盖”在严格语义上存在细微差异；保存端点只有显式传值才写入，风险低。未纳入本轮修复范围 |
| R-4 | 低（工程整洁） | `phase2-m1.patch` 中 `generate.js` 1 处既有行尾空格 | `git apply` 打印 1 条 trailing whitespace 警告 | 不影响应用与 lint；基线 `final-upgrade.patch` 本身也有同类既有告警。未修改补丁内容 |

---

## 8. 未覆盖的运行期清单（不得判为通过）

本环境无 MySQL / Redis、未迁移、未启动 WebHost、未开浏览器，下列项**均未覆盖**：

1. **P-01**：真实跨租户下载 / 缩略图 / 分片上传返回 404（静态已消除空引用分支）。
2. **P-02**：非根租户下连续两次 `PATCH /api/studio/metadata/{module}` 只更新同一全局行、不重复插入；租户覆盖行不被该端点改写、读取仍按租户隔离。
3. **P-03**：双租户审计互不可见、根租户全量可见。
4. **P-05 / P-08a**：真实 ETag 变化与 304 协商（含多值头、弱标签、`*`）在 HTTP 层的行为。
5. **P-08b**：自定义 `Message` 在 400 响应体中的实际文案。
6. **P-08c**：Excel 导入文件字段的实际错误行提示。
7. M1 前端 `name@version` 缓存命中、304 请求；M5 导入按钮显示与结果弹窗。
8. M2 覆盖层读取、双源合并、`PATCH` 落库与新版本计算。
9. M4 审计落库、字段级 diff、脱敏、Batch_Id、回滚无痕、并发（P1-12 并发语义未改）。
10. M5 实际导入、整单事务回滚、`skip_error_rows` 分批、关联字段按显示名解析。
11. M6 附件租户目录、同租户 MD5 去重、跨租户读取拒绝、双探回退。
12. **R-2**：非根租户会话下仓储查询是否抛异常（需 MySQL + 双租户可登录环境）。
13. 性能与并发（M4 100 次更新、M5 500+ 行）。

**发布前置条件（沿用交付文档，本次复核确认表述完整）**：迁移必须先于代码发布，尤其 `Basis_Resource.Tenant_Id`；存量 `Tenant_Id` 回填责任在用户侧，实施方不提供、不执行 SQL。

---

## 9. 建议

1. 交付层面可按“通过”推进；上线顺序严格遵守“先迁移后发布”。
2. 运行期复验按第 8 节 1–12 项执行，其中 R-2 建议最先验证（双租户登录后访问任一 `BaseEntity` 列表，如用户/角色）。
3. 若本版本即要开启 `Feature:TenantNamespace`，建议先修复 R-2（属性名改为 `Tenant_Id`）再做租户验收；该项属基线缺陷，可单独排期。
4. R-1、R-3、R-4 建议合并进下一版本的清理项，不阻塞本次交付。
