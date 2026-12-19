# 阶段二数据库迁移命令

> 实施方只修改了实体、`DbContext` 与映射，**未生成、未修改、未提交任何 `Migrations/**` 文件，也未执行任何 EF 命令或 DDL**。以下命令请由具备数据库权限的同事在 FastFrame 仓库根目录自行执行。

## 1. 生成迁移（主命令，完整可复制的一整行）

```bash
cd "$(git rev-parse --show-toplevel)/src/api" && dotnet ef migrations add Phase2_Metadata_Audit_TenantResource --project FastFrame.Database --startup-project FastFrame.WebHost --context DataBase --configuration Release
```

## 2. 应用迁移（主命令，完整可复制的一整行）

```bash
cd "$(git rev-parse --show-toplevel)/src/api" && dotnet ef database update --project FastFrame.Database --startup-project FastFrame.WebHost --context DataBase --configuration Release
```

## 3. 本次迁移包含的结构变更

| 变更 | 来源批次 | 说明 |
| --- | --- | --- |
| 新表 `Metadata_ModuleMeta` | M2 | 模块级覆盖（说明/树/是否导入/版本） |
| 新表 `Metadata_FieldMeta` | M2 | 字段展示属性覆盖 |
| 新表 `Metadata_FieldRuleMeta` | M2 | 字段规则覆盖 |
| 新表 `Basis_AuditLog` | M4 | 业务数据字段级审计 |
| `Basis_Resource` 新增 `Tenant_Id` 列 + 索引 | M6 | 附件租户隔离 |

> 实际表名/列名以 EF 生成的迁移文件为准；本仓库 `BaseEntityMapping` 按“命名空间去掉前两段 + 类名”生成表名。

## 4. 执行顺序与发布约束

1. **迁移必须先于代码发布**，尤其是 M6：`Resource` 映射已包含 `Tenant_Id`，若先发布代码后迁移，所有 `Resource` 查询会因缺列失败，附件上传/下载/列表均受影响。
2. M2/M4 的表在功能开关关闭时不会被访问，但仍建议与代码同批迁移，避免开关打开后首次请求报错。
3. 若只能分步发布：先执行迁移，再发布代码；回滚时先关闭 `Feature:MetaOverlay/Feature:Audit:Modules/Feature:ExcelImport:Enabled/Feature:TenantNamespace`，再回退代码。

## 5. 迁移前未覆盖的运行期验证

未执行迁移前，以下验证**未覆盖**，不能视为通过：

- M2：覆盖层读取、双源合并、`PATCH /api/studio/metadata/{module}` 落库与新版本计算。
- M4：审计写入、字段级 diff、敏感字段脱敏落库、`GET /api/AuditLog/List`。
- M6：`Resource.Tenant_Id` 写入/读取、同租户 MD5 去重、跨租户读取拒绝、附件双探路径。
- M5：实际导入（依赖业务表与关联表数据）。

## 6. 存量数据回填

- `Basis_Resource.Tenant_Id` 为可空列；存量行为 `NULL`，按“根租户/历史数据可读”处理。
- 存量附件的租户归属**需要由用户按实际业务执行回填**（例如按上传人所属租户回填）。实施方不执行、不提交回填脚本或裸 SQL。
- 回填前请确认：跨租户读取校验在 `Tenant_Id` 非空时生效；`NULL` 行保持可读，避免回填过程中附件不可用。

## 7. 工作区绝对路径参考（等价命令）

当前任务工作区的 `api` 绝对路径为 `/workspace/FastFrame-c4vzflf3/src/api`。等价的完整一行命令：

```bash
cd /workspace/FastFrame-c4vzflf3/src/api && dotnet ef migrations add Phase2_Metadata_Audit_TenantResource --project FastFrame.Database --startup-project FastFrame.WebHost --context DataBase --configuration Release
```

```bash
cd /workspace/FastFrame-c4vzflf3/src/api && dotnet ef database update --project FastFrame.Database --startup-project FastFrame.WebHost --context DataBase --configuration Release
```

> 主命令仍以上方第 1、2 节的 `git rev-parse --show-toplevel` 形式为准，可在任意克隆路径使用。
