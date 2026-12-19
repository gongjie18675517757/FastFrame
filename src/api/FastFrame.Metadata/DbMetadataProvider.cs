using FastFrame.Database;
using FastFrame.Entity.Metadata;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FastFrame.Metadata
{
    /// <summary>
    /// 数据库元数据覆盖层：全局(Tenant_Id=null) → 租户，只覆盖非空字段
    /// </summary>
    public class DbMetadataProvider(DataBase context) : IMetadataOverlayProvider
    {
        public MetadataOverlay GetOverlay(string moduleName, string tenantId)
        {
            if (string.IsNullOrWhiteSpace(moduleName))
                return null;

            tenantId = string.IsNullOrWhiteSpace(tenantId) ? null : tenantId;

            var moduleMetas = context.Set<ModuleMeta>()
                .AsNoTracking()
                .Where(v => v.ModuleName == moduleName && (v.Tenant_Id == null || v.Tenant_Id == tenantId))
                .OrderBy(v => v.Tenant_Id == null ? 0 : 1)
                .ToList();

            var fieldMetas = context.Set<FieldMeta>()
                .AsNoTracking()
                .Where(v => v.ModuleName == moduleName && (v.Tenant_Id == null || v.Tenant_Id == tenantId))
                .OrderBy(v => v.Tenant_Id == null ? 0 : 1)
                .ToList();

            var ruleMetas = context.Set<FieldRuleMeta>()
                .AsNoTracking()
                .Where(v => v.ModuleName == moduleName && (v.Tenant_Id == null || v.Tenant_Id == tenantId))
                .OrderBy(v => v.Tenant_Id == null ? 0 : 1)
                .ToList();

            if (moduleMetas.Count == 0 && fieldMetas.Count == 0 && ruleMetas.Count == 0)
                return null;

            var overlay = new MetadataOverlay();

            foreach (var item in moduleMetas)
            {
                overlay.Description = item.Description ?? overlay.Description;
                overlay.IsTree = item.IsTree ?? overlay.IsTree;
                overlay.AllowImport = item.AllowImport ?? overlay.AllowImport;
            }

            /*同一字段可能有全局与租户两条，按全局→租户顺序合并，后者覆盖前者*/
            var fieldDic = new Dictionary<string, FieldOverlay>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in fieldMetas)
            {
                if (!fieldDic.TryGetValue(item.FieldName, out var field))
                {
                    field = new FieldOverlay { FieldName = item.FieldName };
                    fieldDic[item.FieldName] = field;
                }

                field.DataType = item.DataType ?? field.DataType;
                field.Widget = item.Widget ?? field.Widget;
                field.PropsJson = item.PropsJson ?? field.PropsJson;
                field.Hide = item.Hide ?? field.Hide;
                field.Readonly = item.Readonly ?? field.Readonly;
                field.IsRequired = item.IsRequired ?? field.IsRequired;
                field.OrderVal = item.OrderVal ?? field.OrderVal;
                field.Description = item.Description ?? field.Description;
                field.Permission = item.Permission ?? field.Permission;
                field.ExtJson = item.ExtJson ?? field.ExtJson;
            }

            overlay.Fields.AddRange(fieldDic.Values);

            foreach (var item in ruleMetas)
            {
                overlay.Rules.Add(new FieldRuleOverlay
                {
                    FieldName = item.FieldName,
                    RuleName = item.RuleName,
                    RuleParsJson = item.RuleParsJson,
                    Message = item.Message
                });
            }

            return overlay.HasValue ? overlay : null;
        }
    }
}
