# FastFrame 阶段二（M1–M6）验证报告

> 本报告只记录**实际执行**的命令与输出；未执行的运行期验证单独列在文末，不声称通过。

## 1. 环境

| 项 | 值 |
| --- | --- |
| 日期 | 2026-12-19 |
| .NET SDK | 11.0.101（`$HOME/.dotnet`）、8.0.428 并存 |
| Node / npm | 见基线记录（本机已可用） |
| 数据库 | 本机未启动 MySQL；连接串为 `Local_Mysql`（localhost、空口令） |
| 基线 | `master` @ `acb2db2c` + `final-upgrade.patch` + `optimizations.patch` = `dfd870c` |

## 2. 基线门禁（实施前实测）

| 门禁 | 命令 | 结果 |
| --- | --- | --- |
| Debug 构建 | `dotnet build FastFrame.sln -c Debug` | 成功，0 警告 / 0 错误 |
| Release 构建 | `dotnet build FastFrame.sln -c Release` | 成功，0 警告 / 0 错误 |
| MSTest | `dotnet test FastFrame.Test/FastFrame.Test.csproj -c Debug` | 总计 17，通过 8，失败 9 |
| 前端 lint | `npm run lint` | 0 错误 / 0 警告 |
| 前端 build | `npm run build` | 成功；5 条 `INEFFECTIVE_DYNAMIC_IMPORT`；`dist` 8,997,943 B |

基线失败用例集合（9 个，作为逐批比对基准）：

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

失败原因均为本机无 MySQL / 依赖环境（与上一轮基线一致），本次实施未改动相关用例与代码路径。

## 3. 逐批门禁

| 批次 | Debug | Release | MSTest（总/过/失） | 失败集合 | 前端 | 结论 |
| --- | --- | --- | --- | --- | --- | --- |
| M1 | 0 警告 0 错误 | 0 警告 0 错误 | 17 / 8 / 9 | 与基线完全一致 | lint 0/0；build 5 条既有告警 | 通过 |
| M6 | 0 警告 0 错误 | 0 警告 0 错误 | 17 / 8 / 9 | 与基线完全一致 | 未触碰前端，仅跑 build 通过 | 通过 |
| M2 | 0 警告 0 错误 | 0 警告 0 错误 | 17 / 8 / 9 | 与基线完全一致 | 未触碰前端，仅跑 build 通过 | 通过 |
| M3 | 0 警告 0 错误 | 0 警告 0 错误 | 17 / 8 / 9 | 与基线完全一致 | 未触碰前端，仅跑 build 通过 | 通过 |
| M4 | 0 警告 0 错误 | 0 警告 0 错误 | 17 / 8 / 9 | 与基线完全一致 | 未触碰前端，仅跑 build 通过 | 通过 |
| M5 | 0 警告 0 错误 | 0 警告 0 错误 | 17 / 8 / 9 | 与基线完全一致 | lint 0/0；build 成功，5 条既有告警；`dist` 8,999,033 B | 通过 |
| 整体回归 | 0 警告 0 错误 | 0 警告 0 错误 | 17 / 8 / 9 | 与基线完全一致 | lint 0/0；build 成功 | 通过 |

说明：
- M1/M5 触碰前端，均完整执行 `npm run lint` 与 `npm run build`。
- M2/M3/M4/M6 未触碰前端，按要求至少执行 `npm run build`，均通过。
- M5 的 `dist` 体积较基线 +1,090 B，来自新增导入按钮与上传逻辑；`INEFFECTIVE_DYNAMIC_IMPORT` 数量保持 5 条，未新增告警。

## 4. 静态自检

在最终树 `d9a4576` 上执行：

| 检查 | 命令 | 结果 |
| --- | --- | --- |
| 迁移零改动 | `git diff --name-only dfd870c..HEAD -- src/api/FastFrame.Database/Migrations` | 0 个文件 |
| 构建产物零改动 | `git diff --name-only dfd870c..HEAD \| grep -E '(bin\|obj\|node_modules\|dist)/\|public/libs\|wwwroot/lib'` | 0 个文件 |
| M2 依赖方向 | `grep -rn "FastFrame.Application" src/api/FastFrame.Metadata` | 0 处 |
| M2 项目引用 | `FastFrame.Metadata.csproj` 仅引用 Entity/Infrastructure/Database/Repository | 符合 |
| 冻结文件 | `ResourceMapping.template.cs`、`BaseEntityMapping.cs`、`ModuleStruct.cs` 以外的生成文件 | 未改动 |
| `ModuleStruct`/`ModuleFieldStrut` | 仅 M1 修改，M2–M5 零改动 | 符合 |
| 补丁凭据扫描 | `grep -inE "BEGIN ... PRIVATE KEY\|password[=:]..." patches/*.patch` | 仅命中既有 `appsettings.json` 上下文行 `"Local_Mysql": "server=localhost;...;password=;..."`（空口令、本机地址、**非新增行**）；无部署口令、无私钥、无真实凭据 |

`Program.cs` 中阶段二注册块均带 `/*[phase2-mN]*/` 标记，共 10 处。

## 5. 补丁可应用/可回退验证

在 `/tmp/p2clone` 执行“干净克隆 + 基线 + 顺序打补丁”：

```bash
git clone /workspace/FastFrame-c4vzflf3 /tmp/p2clone
cd /tmp/p2clone && git checkout acb2db2c
# 基线两个补丁：先 --check 再 apply
git apply --check <final-upgrade.patch> && git apply <final-upgrade.patch>
git apply --check <optimizations.patch> && git apply <optimizations.patch>
# 6 个增量补丁：逐个 --check → apply → 反向 -R --check
for n in 1 6 2 3 4 5; do
  git apply --check patches/phase2-m$n.patch
  git apply patches/phase2-m$n.patch
  git apply -R --check patches/phase2-m$n.patch
done
```

结果：

| 项 | 结果 |
| --- | --- |
| 基线两补丁 | `git apply --check` 与 `apply` 均成功 |
| M1/M6/M2/M3/M4/M5 | 全部 `--check` → `apply` → `-R --check` 成功 |
| 最终树比对 | 克隆最终 tree `8a16661707507ceacaa7c117bb10bd6b55191b97` = 仓库 HEAD tree `8a16661707507ceacaa7c117bb10bd6b55191b97`（完全一致，含新增文件与删除文件） |
| 未提交残留 | 工作区 `git status --porcelain` 为 0 |

说明：`phase2-m1.patch` 中 `generate.js` 存在 1 处行尾空格（不影响应用与 lint），未修改补丁内容。

## 6. 关键行为回归点（代码级核对）

| 点 | 核对方式 | 结果 |
| --- | --- | --- |
| M3 校验在 `MapTo/MapSet` 之前 | `BaseService.AddAsync/UpdateAsync` 首行调用 `ValidateInputAsync` | 符合 |
| M3 默认全关 | `Feature:ServerValidation:Modules=[]`，`RuleEngine.IsEnabled` 白名单为空返回 false | 符合 |
| M4 UPDATE 语义不变 | `BaseRepository.UpdateAsync` 仍仅 `entityEntry.State = EntityState.Modified`，无 `IsModified`（0 处） | 符合 |
| M4 敏感脱敏 | `AuditOptions` 黑名单含 password/encryptionKey/secret/token/privateKey | 符合 |
| M4 提交后写入、失败不冒泡 | `AddCommitEventListen` 内 try/catch 调用 `IAuditWriter` | 符合 |
| M6 写新路径/读双探 | `MakeDirectoryAsRelativelyPath` 加租户段；`GetReadFilePath` 先新后旧 | 符合 |
| M6 缓存租户段 | `CacheProvider.ConvertKey` 开关开启时前缀 `{tenant|global}:` | 符合 |
| M2 不引用 Application | 静态 grep 0 处 | 符合 |
| M1 ETag 304 | `If-None-Match` 命中返回 `StatusCodeResult(304)`，无响应体 | 代码核对通过（未启动服务实测） |
| M5 列定义复用 | `ExcelImportProvider` 调用 `IExcelExportProvider.GenerateExcelColumns<TDto>` | 符合 |

## 7. 未覆盖的运行期验证（需环境/数据库/迁移后执行）

以下项目**未实测**，不得视为通过：

1. **数据库相关**：本机无 MySQL，未执行迁移，未实际验证：
   - M2 覆盖层读写（`ModuleMeta/FieldMeta/FieldRuleMeta`）。
   - M4 审计落库、字段级 diff、批量 `Batch_Id`。
   - M6 `Resource.Tenant_Id` 的新增列读写、索引、跨租户 404、双探命中。
   - M5 实际导入（含关联名称解析、字典/枚举、事务回滚）。
2. **HTTP 行为**：未启动 WebHost，未实测：
   - M1 `ETag`/`304` 网络表现与前端 `name@version` 缓存命中。
   - M2 `PATCH /api/studio/metadata/{module}` 的权限与合并效果。
   - M3 400 错误体中的 `Errors`。
   - M4 `GET /api/AuditLog/List` 分页与权限。
   - M5 模板下载、上传、`skip_error_rows` 两种事务策略。
3. **并发**：未做 100 次并发压测；M4 并发语义（P1-12）按计划未修改。
4. **浏览器 UI**：未在浏览器中点击“导入”按钮（后端/前端均已构建通过）。

## 8. 结论

- 6 个批次构建、MSTest、前端 lint/build、静态自检、补丁正向/反向验证均通过。
- 失败用例集合与基线 100% 一致，无新增失败。
- 运行期功能需在具备数据库并执行迁移后，由测试工程师做独立整体回归。
