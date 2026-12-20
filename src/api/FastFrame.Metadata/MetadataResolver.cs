using FastFrame.Entity;
using FastFrame.Infrastructure.Identity;
using FastFrame.Infrastructure.Module;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FastFrame.Metadata
{
    /// <summary>
    /// 元数据解析器：Base(反射) → 全局覆盖 → 租户覆盖，只覆盖非空字段
    /// </summary>
    public interface IMetadataResolver
    {
        /// <summary>
        /// 获取模块结构
        /// </summary>
        ModuleStruct GetModuleStruts(string name);

        /// <summary>
        /// 需要审核的模块
        /// </summary>
        IEnumerable<KeyValuePair<string, string>> HaveCheckModuleList();

        /// <summary>
        /// 需要编码的模块
        /// </summary>
        IEnumerable<KeyValuePair<string, string>> HaveNumberModuleList();

        /// <summary>
        /// 注册模块(覆盖语义)
        /// </summary>
        void RegisterModule(params ModuleStruct[] moduleStructs);

        /// <summary>
        /// 失效指定模块
        /// </summary>
        void Invalidate(string moduleName);
    }

    /// <summary>
    /// 元数据解析器实现
    /// </summary>
    public class MetadataResolver(IMetadataProvider baseProvider,
                                  IMetadataOverlayProvider overlayProvider,
                                  IModuleDefaultValueProvider defaultValueProvider,
                                  MetadataCache cache,
                                  IConfiguration configuration,
                                  IModuleDesProvider descriptionProvider,
                                  ITenantContext tenantContext) : IMetadataResolver
    {
        private static readonly Dictionary<string, ModuleStruct> registered = new();
        private static readonly object sync = new();

        /*与原实现保持一致：两个列表共用同一份缓存*/
        private static IEnumerable<KeyValuePair<string, string>> moduleListCache;
        private static readonly object listSync = new();

        public ModuleStruct GetModuleStruts(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            name = name.ToLowerInvariant();

            lock (sync)
            {
                if (registered.TryGetValue(name, out var registeredModule))
                    return Clone(registeredModule);
            }

            if (!TypeManger.TryGetType(name, out var type))
                return null;

            var overlayEnabled = IsOverlayEnabled();
            var tenantId = tenantContext?.TenantId;
            var cacheKey = MetadataCache.BuildKey(name, tenantId, overlayEnabled);

            if (!cache.TryGet(cacheKey, out var module))
            {
                if (!baseProvider.TryGet(name, out var baseModule) || baseModule == null)
                    return null;

                module = Clone(baseModule);
                module.Tenant_Id = tenantId;

                if (overlayEnabled)
                    ApplyOverlay(module, overlayProvider.GetOverlay(module.Name, tenantId));

                cache.Set(cacheKey, module);
            }

            var result = Clone(module);
            result.Form = defaultValueProvider.CreateDefaultValue(type, result);
            return result;
        }

        public IEnumerable<KeyValuePair<string, string>> HaveCheckModuleList() => BuildModuleList(typeof(IHaveCheck));

        public IEnumerable<KeyValuePair<string, string>> HaveNumberModuleList() => BuildModuleList(typeof(IHaveNumber));

        private IEnumerable<KeyValuePair<string, string>> BuildModuleList(Type interfaceType)
        {
            lock (listSync)
            {
                if (moduleListCache == null)
                    moduleListCache = TypeManger.RegisterdTypes
                      .Where(v => interfaceType.IsAssignableFrom(v) && v.IsClass && !v.IsAbstract)
                      .Select(v => new KeyValuePair<string, string>(v.Name, descriptionProvider.GetClassDescription(v)))
                      .Concat(registered.Values.Where(v => v.HaveCheck).Select(v => new KeyValuePair<string, string>(v.Name, v.Description)))
                      .Distinct()
                      .ToList();

                return moduleListCache;
            }
        }

        public void RegisterModule(params ModuleStruct[] moduleStructs)
        {
            if (moduleStructs == null)
                return;

            lock (sync)
            {
                foreach (var item in moduleStructs)
                {
                    if (item == null || string.IsNullOrWhiteSpace(item.Name))
                        continue;

                    /*覆盖语义：重复注册不抛异常*/
                    registered[item.Name.ToLowerInvariant()] = item;
                }
            }

            foreach (var item in moduleStructs)
                if (item != null && !string.IsNullOrWhiteSpace(item.Name))
                    Invalidate(item.Name);
        }

        public void Invalidate(string moduleName)
        {
            if (string.IsNullOrWhiteSpace(moduleName))
                return;

            cache.Invalidate(moduleName.ToLowerInvariant());

            lock (listSync)
                moduleListCache = null;
        }

        private bool IsOverlayEnabled()
            => string.Equals(configuration?["Feature:MetaOverlay"], "true", StringComparison.OrdinalIgnoreCase);

        private static void ApplyOverlay(ModuleStruct module, MetadataOverlay overlay)
        {
            if (overlay == null)
                return;

            module.Description = overlay.Description ?? module.Description;
            module.IsTree = overlay.IsTree ?? module.IsTree;
            module.AllowImport = overlay.AllowImport ?? module.AllowImport;

            foreach (var item in overlay.Fields)
            {
                var field = module.FieldInfoStruts
                    .FirstOrDefault(v => string.Equals(v.Name, item.FieldName, StringComparison.OrdinalIgnoreCase));

                if (field == null)
                    continue;

                field.DataType = item.DataType ?? field.DataType;
                field.Widget = item.Widget ?? field.Widget;
                field.Props = Deserialize<Dictionary<string, object>>(item.PropsJson) ?? field.Props;
                field.Hide = item.Hide ?? field.Hide;
                field.Readonly = item.Readonly ?? field.Readonly;
                field.IsRequired = item.IsRequired ?? field.IsRequired;
                field.OrderVal = item.OrderVal ?? field.OrderVal;
                field.Description = item.Description ?? field.Description;
                field.Permission = item.Permission ?? field.Permission;
                field.Ext = Deserialize<Dictionary<string, object>>(item.ExtJson) ?? field.Ext;
            }

            foreach (var item in overlay.Rules)
            {
                var field = module.FieldInfoStruts
                    .FirstOrDefault(v => string.Equals(v.Name, item.FieldName, StringComparison.OrdinalIgnoreCase));

                if (field == null || string.IsNullOrWhiteSpace(item.RuleName))
                    continue;

                var pars = Deserialize<string[]>(item.RuleParsJson) ?? Array.Empty<string>();
                field.Rules = (field.Rules ?? Enumerable.Empty<ModuleFieldRule>())
                                .Concat(new[] { new ModuleFieldRule(item.RuleName, pars) { Message = item.Message } })
                                .ToList();
            }

            /*覆盖后重新计算版本，保证ETag随覆盖内容变化*/
            module.Version = MetadataVersion.Compute(module.Name.ToLowerInvariant(), module.FieldInfoStruts);
        }

        private static T Deserialize<T>(string json) where T : class
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;

            try
            {
                return JsonConvert.DeserializeObject<T>(json);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 复制一份元数据，避免请求级Form写入共享缓存
        /// </summary>
        private static ModuleStruct Clone(ModuleStruct source)
        {
            return new ModuleStruct
            {
                Name = source.Name,
                Description = source.Description,
                IsTree = source.IsTree,
                HasManage = source.HasManage,
                HasFiles = source.HasFiles,
                HaveCheck = source.HaveCheck,
                HaveNumber = source.HaveNumber,
                Version = source.Version,
                SchemaRevision = source.SchemaRevision,
                Tenant_Id = source.Tenant_Id,
                AllowImport = source.AllowImport,
                Form = source.Form,
                FieldInfoStruts = (source.FieldInfoStruts ?? []).Select(v => new ModuleFieldStrut
                {
                    Name = v.Name,
                    Type = v.Type,
                    DataType = v.DataType,
                    Description = v.Description,
                    Hide = v.Hide,
                    Readonly = v.Readonly,
                    Rules = v.Rules,
                    Relate = v.Relate,
                    RelateKeyFieldName = v.RelateKeyFieldName,
                    RelateIsTree = v.RelateIsTree,
                    EnumValues = v.EnumValues,
                    IsRequired = v.IsRequired,
                    Length = v.Length,
                    GroupNames = v.GroupNames,
                    EnumItemInfo = v.EnumItemInfo,
                    IsLink = v.IsLink,
                    Widget = v.Widget,
                    Props = v.Props,
                    OrderVal = v.OrderVal,
                    Permission = v.Permission,
                    Ext = v.Ext
                }).ToList()
            };
        }
    }
}
