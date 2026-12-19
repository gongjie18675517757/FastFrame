using FastFrame.Entity.Metadata;
using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Interface;
using FastFrame.Infrastructure.Module;
using FastFrame.Infrastructure.Permission;
using FastFrame.Metadata;
using FastFrame.Repository;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FastFrame.WebHost.Controllers.Studio
{
    /// <summary>
    /// 元数据覆盖层最小保存端点(本期不做设计器UI)
    /// </summary>
    [ApiController]
    [Route("api/studio/metadata")]
    public class StudioMetadataController(IServiceProvider loader, IMetadataResolver resolver) : ControllerBase
    {
        /// <summary>
        /// 保存模块/字段的展示属性覆盖
        /// </summary>
        /// <param name="module">模块名</param>
        /// <param name="input">覆盖内容</param>
        /// <returns></returns>
        [HttpPatch("{module}")]
        [Permission("Update", "维护元数据")]
        public async Task<IActionResult> Patch(string module, [FromBody] MetadataPatchInput input)
        {
            if (input == null)
                throw new MsgException("参数不能为空");

            if (!TypeManger.TryGetType(module, out var type))
                throw new MsgException($"模块{module}不存在");

            var moduleName = type.Name;
            var currUserId = loader.GetService<IApplicationSession>()?.CurrUser?.Id;

            var moduleRepo = loader.GetService<IRepository<ModuleMeta>>();
            var fieldRepo = loader.GetService<IRepository<FieldMeta>>();
            var ruleRepo = loader.GetService<IRepository<FieldRuleMeta>>();

            var moduleEntity = await moduleRepo
                .Where(v => v.ModuleName == moduleName && v.Tenant_Id == null)
                .FirstOrDefaultAsync();

            if (moduleEntity == null)
            {
                moduleEntity = new ModuleMeta { ModuleName = moduleName };
                await moduleRepo.AddAsync(moduleEntity);
            }

            if (input.Description != null)
                moduleEntity.Description = input.Description;
            if (input.IsTree.HasValue)
                moduleEntity.IsTree = input.IsTree;
            if (input.AllowImport.HasValue)
                moduleEntity.AllowImport = input.AllowImport;

            moduleEntity.ModifyTime = DateTime.Now;
            moduleEntity.Modify_User_Id = currUserId;

            foreach (var fieldInput in input.Fields ?? [])
            {
                if (fieldInput == null || fieldInput.FieldName.IsNullOrWhiteSpace())
                    continue;

                var field = await fieldRepo
                    .Where(v => v.ModuleName == moduleName && v.FieldName == fieldInput.FieldName && v.Tenant_Id == null)
                    .FirstOrDefaultAsync();

                if (field == null)
                {
                    field = new FieldMeta { ModuleName = moduleName, FieldName = fieldInput.FieldName };
                    await fieldRepo.AddAsync(field);
                }

                field.DataType = fieldInput.DataType ?? field.DataType;
                field.Widget = fieldInput.Widget ?? field.Widget;
                field.PropsJson = fieldInput.PropsJson ?? field.PropsJson;
                field.Hide = fieldInput.Hide ?? field.Hide;
                field.Readonly = fieldInput.Readonly ?? field.Readonly;
                field.IsRequired = fieldInput.IsRequired ?? field.IsRequired;
                field.OrderVal = fieldInput.OrderVal ?? field.OrderVal;
                field.Description = fieldInput.Description ?? field.Description;
                field.Permission = fieldInput.Permission ?? field.Permission;
                field.ExtJson = fieldInput.ExtJson ?? field.ExtJson;
                field.ModifyTime = DateTime.Now;
                field.Modify_User_Id = currUserId;
            }

            foreach (var ruleInput in input.Rules ?? [])
            {
                if (ruleInput == null || ruleInput.FieldName.IsNullOrWhiteSpace() || ruleInput.RuleName.IsNullOrWhiteSpace())
                    continue;

                var exists = await ruleRepo
                    .AnyAsync(v => v.ModuleName == moduleName &&
                                   v.FieldName == ruleInput.FieldName &&
                                   v.RuleName == ruleInput.RuleName &&
                                   v.Tenant_Id == null);

                if (exists)
                    continue;

                await ruleRepo.AddAsync(new FieldRuleMeta
                {
                    ModuleName = moduleName,
                    FieldName = ruleInput.FieldName,
                    RuleName = ruleInput.RuleName,
                    RuleParsJson = ruleInput.RuleParsJson,
                    Message = ruleInput.Message,
                    ModifyTime = DateTime.Now,
                    Modify_User_Id = currUserId
                });
            }

            /*同一DbContext，一次提交覆盖全部变更*/
            await moduleRepo.CommmitAsync();

            /*保存后失效缓存，下一次读取拿到新版本*/
            resolver.Invalidate(moduleName);
            var meta = resolver.GetModuleStruts(moduleName);

            return Ok(new
            {
                Module = moduleName,
                meta?.Version
            });
        }
    }

    /// <summary>
    /// 元数据覆盖保存入参
    /// </summary>
    public class MetadataPatchInput
    {
        public string Description { get; set; }

        public bool? IsTree { get; set; }

        public bool? AllowImport { get; set; }

        public List<MetadataFieldPatchInput> Fields { get; set; } = [];

        public List<MetadataRulePatchInput> Rules { get; set; } = [];
    }

    /// <summary>
    /// 字段覆盖入参
    /// </summary>
    public class MetadataFieldPatchInput
    {
        public string FieldName { get; set; }
        public string DataType { get; set; }
        public string Widget { get; set; }
        public string PropsJson { get; set; }
        public string Hide { get; set; }
        public string Readonly { get; set; }
        public bool? IsRequired { get; set; }
        public int? OrderVal { get; set; }
        public string Description { get; set; }
        public string Permission { get; set; }
        public string ExtJson { get; set; }
    }

    /// <summary>
    /// 规则覆盖入参
    /// </summary>
    public class MetadataRulePatchInput
    {
        public string FieldName { get; set; }
        public string RuleName { get; set; }
        public string RuleParsJson { get; set; }
        public string Message { get; set; }
    }
}
