# FastFrame 阶段二（M1–M6）验证报告（回归修复版）

> 仅记录实际执行结果；未执行的运行期验证单列，不声称通过。
> 本版对应独立回归报告 `phase2-independent-regression.md` 的中/低危修复。

## 1. 环境

| 项 | 值 |
| --- | --- |
| 日期 | 2026-12-19 |
| .NET SDK | 11.0.101（`$HOME/.dotnet`），另装 8.0.428 |
| Node / npm | 可用（本机已有依赖） |
| 数据库/缓存 | **未启动 MySQL/Redis**；未执行迁移；未启动 WebHost |
| 基线 | `master` @ `acb2db2c` + 两个基线补丁 = `dfd870c` |
| 分支 | `phase2-m1-m6-fix`（本地，无上游） |
| 最终提交 | `ce106a01c38505c96245e642c844fea6ba1d9cb4` |
| 最终 tree | `14db08768e7d68974af14430712d18e2752f7091` |

## 2. 基线与逐批门禁

### 2.1 基线（PHASE2_BASE，实测）

| 门禁 | 结果 |
| --- | --- |
| Debug 构建 | 成功，0 警告 / 0 错误 |
| Release 构建 | 成功，0 警告 / 0 错误 |
| MSTest | 总计 17 / 通过 8 / 失败 9 |
| 前端 lint | 0 错误 / 0 警告 |
| 前端 build | 成功；5 条既有 `INEFFECTIVE_DYNAMIC_IMPORT`；`dist` 8,997,943 B |

基线失败用例集合（唯一比对口径）：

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

### 2.2 逐批门禁（每批在独立 worktree 中实测）

| 批次 | 提交 | Debug | Release | MSTest（总/过/失） | 失败集合 | 前端 | 结论 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| M1 | `d31866f` | 0/0 | 0/0 | 19 / 10 / 9 | 与基线一致 | lint 0/0；build 成功（5 条既有告警） | 通过 |
| M6 | `d153177` | 0/0 | 0/0 | 19 / 10 / 9 | 与基线一致 | 未触碰，最终树 build 通过 | 通过 |
| M2 | `2f33876` | 0/0 | 0/0 | 19 / 10 / 9 | 与基线一致 | 未触碰，最终树 build 通过 | 通过 |
| M3 | `b722939` | 0/0 | 0/0 | 19 / 10 / 9 | 与基线一致 | 未触碰，最终树 build 通过 | 通过 |
| M4 | `c3e4699` | 0/0 | 0/0 | 19 / 10 / 9 | 与基线一致 | 未触碰，最终树 build 通过 | 通过 |
| M5 | `ce106a0` | 0/0 | 0/0 | 19 / 10 / 9 | 与基线一致 | lint 0/0；build 成功（5 条既有告警）；`dist` 8,999,033 B | 通过 |
| 整体回归 | `ce106a0` | 0/0 | 0/0 | 19 / 10 / 9 | 与基线一致 | lint 0/0；build 成功 | 通过 |

**计数变化说明**：按要求为可离线验证的修复新增 2 个单元测试（`FastFrame.Test/Phase2/Phase2MetadataTests.cs`），因此总数 17→19、通过 8→10；**9 个失败用例名集合与基线逐字一致，无新增失败、无“顺手修好”**。

逐批失败集合比对命令：

```bash
for f in gate-m1 gate-d153177 gate-2f33876 gate-b722939 gate-c3e4699 gate-ce106a0; do
  grep -o 'testName="[^"]*"[^>]*outcome="Failed"' $f.trx | sed 's/testName="//;s/".*//' | sort -u > $f-failed.txt
  diff baseline-failed.txt $f-failed.txt
done
# 六次均无输出
```

## 3. 新增离线测试

位置：`src/api/FastFrame.Test/Phase2/Phase2MetadataTests.cs`

| 测试 | 覆盖修复 | 结果 |
| --- | --- | --- |
| `MetadataVersion_ChangesWhenRulesChange` | P-05：规则变化必须改变版本 | 通过 |
| `ETagMatcher_MatchesMultiValueWeakTagAndStar` | P-08a：多值/弱标签/`*`/大小写 | 通过 |

执行：

```bash
dotnet test FastFrame.Test/FastFrame.Test.csproj -c Debug
# 失败: 9，通过: 10，总计: 19（9 个失败为基线环境依赖用例）
```

## 4. 补丁应用/回退与 tree 比对

在干净克隆 + 基线后按 `M1 → M6 → M2 → M3 → M4 → M5` 执行：

```bash
git apply --check <patch> && git apply <patch> && git apply -R --check <patch>
```

| 项 | 结果 |
| --- | --- |
| 基线两个补丁 | `--check` / `apply` 成功 |
| 6 个增量补丁 | 全部 `--check` → `apply` → `-R --check` 成功（M1_OK…M5_OK） |
| 顺序应用最终 tree | `14db08768e7d68974af14430712d18e2752f7091` |
| 仓库 HEAD tree | `14db08768e7d68974af14430712d18e2752f7091`（完全一致） |
| 工作区残留 | 仅未跟踪的交付目录 `delivery/` |

补丁 SHA256：

| 补丁 | SHA256 |
| --- | --- |
| phase2-m1.patch | `d8aa99067cec18cb2626bc43187dac70228d5a8f28ad48e1d8e12662bdfac900` |
| phase2-m6.patch | `fb539e0f8d013a27680dee836a52ea76d47f31bc261c2703a9738bffb30ed30c` |
| phase2-m2.patch | `c17edbd9dbe1572515fbdb0ed473f65a6860af0b8b76870b3392478bb9c7e966` |
| phase2-m3.patch | `01aa96795a00e08cf19e54453259d47a36e92dad6a79e46490222bc9e8d6b835` |
| phase2-m4.patch | `4f4cafe6bb94cd4ebe1ed6df2edb80acbecd543044567568b8ade930fb7b2a4f` |
| phase2-m5.patch | `f7f43a60515bca58074c2a825aaba8aa983532f2efc1a6891d7ae9bf224bfbcc` |
| phase2-cumulative.patch | `c6751f2269be0d8a006b3134fe1272c1bc63a6ad1a0fdc09792e6c026dc27bdf` |

> M1 补丁中 `generate.js` 有 1 处既有行尾空格，不影响应用与 lint；未修改补丁内容。

## 5. 静态自检

| 检查 | 命令 | 结果 |
| --- | --- | --- |
| `Migrations/**` 零改动 | `git diff --name-only dfd870c..HEAD -- src/api/FastFrame.Database/Migrations` | 0 |
| 构建/依赖产物零改动 | 过滤 `bin|obj|node_modules|dist|public/libs|wwwroot/lib|*.xml` | 0 |
| `*.template.cs` 零改动 | `git diff --name-only ... | grep '\.template\.cs'` | 0 |
| M2 依赖方向 | `grep -rn FastFrame.Application src/api/FastFrame.Metadata` | 0 处 |
| `Program.cs` 阶段二标记 | `grep -c 'phase2-m'` | 10 |
| 变更文件总数 | `git diff --name-only dfd870c..HEAD | wc -l` | 54（含新增测试文件） |
| 补丁凭据扫描 | 私钥/新增连接串/真实凭据 | 0 命中（`appsettings.json` 仅有既有本机空口令连接串上下文） |
| 裸 SQL | `git diff --name-only | grep '\.sql$'` | 0 |

回归修复落点核对（静态）：

| 修复 | 证据 |
| --- | --- |
| P-01 | `ResourceMiddleware.cs:94`、`:248` 对 null 返回 `NotFound(context)`（404） |
| P-02 | `StudioMetadataController.cs:49/60` 使用 `dataBase.Set<ModuleMeta>()` 且显式 `Tenant_Id = null` |
| P-03 | `AuditLogController.cs:37` 按 `v.Tenant_Id == tenantId` 过滤 |
| P-04 | 文档权限键 `StudioMetadata.Update` |
| P-05 | `MetadataVersion.cs:55` 规则参与哈希 |
| P-08a | `ETagMatcher.cs` 多值/弱标签/`*`；`CommonController` 调用 |
| P-08b | `MetadataResolver.cs:195` 传 `Message`；`RuleEngine.cs:79` 使用自定义提示 |
| P-08c | `ExcelImportProvider.cs:453` 文件字段明确提示 |

## 6. 未覆盖的运行期验证（不得判为通过）

本机无 MySQL/Redis、未迁移、未启动 WebHost、未开浏览器，以下均未实测：

1. **P-01**：真实跨租户下载/缩略图/分片上传返回 404 的端到端行为（仅静态确认空引用分支已消除）。
2. **P-02**：非根租户下连续两次 PATCH 仅更新同一全局行、不重复插入；租户覆盖行隔离读取。
3. **P-03**：双租户审计记录互不可见；根租户全量可见。
4. **P-05/P-08a/P-08b/P-08c**：真实 ETag 变化、304 协商、自定义校验提示、Excel 文件字段提示。
5. M1 前端 `name@version` 缓存命中与 304；M5 导入按钮显示与上传结果弹窗。
6. M4 审计落库/diff/Batch_Id/回滚无痕/并发；M5 实际导入/回滚/关联解析；M6 附件租户目录与去重。
7. 性能与并发（M4 100 次更新、M5 500+ 行、P1-12 并发语义未改）。

## 7. 结论

- 中危 P-01/P-02/P-03 与低危 P-04/P-05/P-07/P-08 已修复；P-06 保持 API 不变并在交付说明中解释。
- 六批构建 0 警告 0 错误；失败用例集合与基线一致；前端 lint/build 通过；补丁正向/反向/树比对通过；静态自检通过。
- 运行期功能仍需在 MySQL + Redis + 已迁移 + 双租户可登录环境复验。
