using FastFrame.Entity;
using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Module;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;

namespace FastFrame.Metadata
{
    /// <summary>
    /// 反射元数据源：把原先ModuleExportProvider中的反射逻辑迁出
    /// </summary>
    public class ReflectionMetadataProvider(IModuleDesProvider descriptionProvider) : IMetadataProvider
    {
        private static readonly Dictionary<string, ModuleStruct> cache = new();
        private static readonly object sync = new();

        public int Order => 0;

        public bool TryGet(string moduleName, out ModuleStruct module)
        {
            module = null;
            if (string.IsNullOrWhiteSpace(moduleName))
                return false;

            var name = moduleName.ToLowerInvariant();
            if (!TypeManger.TryGetType(name, out var type))
                return false;

            lock (sync)
            {
                if (!cache.TryGetValue(name, out module))
                {
                    module = Build(name, type);
                    cache[name] = module;
                }
            }

            return module != null;
        }

        /// <summary>
        /// 清空反射缓存(仅供测试/失效使用)
        /// </summary>
        public static void ClearCache()
        {
            lock (sync)
                cache.Clear();
        }

        private ModuleStruct Build(string name, Type type)
        {
            var fieldInfoStructs = new List<ModuleFieldStrut>();

            foreach (var x in type.GetProperties())
            {
                /*排除标志*/
                if (TryGetAttribute<ExcludeAttribute>(x, out _))
                    continue;

                TryGetAttribute<HideAttribute>(x, out var hideAttribute);
                TryGetAttribute<ReadOnlyAttribute>(x, out var readOnlyAttribute);
                TryGetAttribute<RelatedToAttribute>(x, out var relatedToAttribute);
                TryGetAttribute<RequiredAttribute>(x, out var requiredAttribute);

                /*实际类型*/
                var nullableType = T4Help.GetNullableType(x.PropertyType);

                TryGetAttribute<StringLengthAttribute>(x, out var stringLengthAttribute);
                TryGetAttribute<FormGroupAttribute>(x, out var formGroupAttribute);
                TryGetAttribute<EnumItemAttribute>(x, out var enumItemAttribute);
                TryGetAttribute<IsPrimaryFieldAttribute>(x, out var isPrimaryFieldAttribute);

                /*字段信息*/
                if (relatedToAttribute?.RelatedType != null)
                {
                    var type_name = relatedToAttribute.RelatedType == typeof(Entity.Basis.Resource) ? "File" : "String";
                    fieldInfoStructs.Add(new ModuleFieldStrut()
                    {
                        Name = x.Name.Replace("_Id", "_Value"),
                        Type = type_name,
                        DataType = type_name,
                        Description = descriptionProvider.GetPropertyDescription(x),
                        Hide = hideAttribute?.HideMark.ToString(),
                        Readonly = readOnlyAttribute?.ReadOnlyMark.ToString(),
                        Rules = GetRules(x),
                        Relate = relatedToAttribute.RelatedType.Name,
                        RelateKeyFieldName = x.Name,
                        RelateIsTree = typeof(ITreeEntity).IsAssignableFrom(relatedToAttribute.RelatedType),
                        Length = null,
                        EnumValues = Array.Empty<KeyValuePair<string, string>>(),
                        IsRequired = requiredAttribute != null,
                        GroupNames = formGroupAttribute?.GroupNames,
                        IsLink = isPrimaryFieldAttribute != null,
                        EnumItemInfo = null
                    });
                }
                else
                {
                    var type_is_array = nullableType != typeof(string) &&
                        nullableType
                        .GetInterfaces()
                        .Any(v => v.IsGenericType && v.GetGenericTypeDefinition() == typeof(IEnumerable<>));

                    if (nullableType != typeof(string) &&
                       !type_is_array &&
                       nullableType.IsGenericType &&
                       nullableType.IsInterface &&
                       nullableType.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                    {
                        type_is_array = true;
                    }

                    var type_name = type_is_array ? "Array" : nullableType.Name;

                    fieldInfoStructs.Add(new ModuleFieldStrut()
                    {
                        Name = x.Name,
                        Type = type_name,
                        DataType = type_name,
                        Description = descriptionProvider.GetPropertyDescription(x),
                        Hide = hideAttribute?.HideMark.ToString(),
                        Readonly = readOnlyAttribute?.ReadOnlyMark.ToString(),
                        Rules = GetRules(x),
                        Relate = null,
                        RelateIsTree = false,
                        RelateKeyFieldName = x.Name,
                        Length = stringLengthAttribute?.MaximumLength,
                        EnumValues = GetEnumValues(nullableType),
                        IsRequired = requiredAttribute != null,
                        GroupNames = formGroupAttribute?.GroupNames,
                        IsLink = isPrimaryFieldAttribute != null,
                        EnumItemInfo = enumItemAttribute == null ? null : (int)enumItemAttribute.Name
                    });
                }
            }

            var @struct = new ModuleStruct()
            {
                Name = type.Name,
                Form = null,
                Description = descriptionProvider.GetClassDescription(type),
                FieldInfoStruts = fieldInfoStructs,
                IsTree = typeof(ITreeEntity).IsAssignableFrom(type),
                HasManage = typeof(IHasManage).IsAssignableFrom(type),
                HasFiles = typeof(IHaveMultiFile).IsAssignableFrom(type),
                HaveCheck = typeof(IHaveCheck).IsAssignableFrom(type),
                HaveNumber = typeof(IHaveNumber).IsAssignableFrom(type),
                SchemaRevision = 1,
                AllowImport = false,
            };

            @struct.Version = MetadataVersion.Compute(name, fieldInfoStructs);

            return @struct;
        }

        private IEnumerable<KeyValuePair<string, string>> GetEnumValues(Type type)
        {
            if (type.IsArray)
                type = type.GetElementType();

            type = T4Help.GetNullableType(type);

            if (!type.IsEnum)
                return null;

            return Enum
                 .GetNames(type)
                 .Select(item => new KeyValuePair<string, string>(item, descriptionProvider.GetEnumSummary(type, item)));
        }

        private IEnumerable<ModuleFieldRule> GetRules(PropertyInfo prop)
        {
            if (TryGetAttribute<RequiredAttribute>(prop, out _))
                yield return new ModuleFieldRule("required");

            if (TryGetAttribute<StringLengthAttribute>(prop, out var stringLengthAttribute))
                yield return new ModuleFieldRule("stringLength",
                    stringLengthAttribute.MinimumLength.ToString(),
                    stringLengthAttribute.MaximumLength.ToString());

            if (TryGetAttribute<RangeAttribute>(prop, out var rangeAttribute))
                yield return new ModuleFieldRule("range",
                    rangeAttribute.Minimum?.ToString() ?? string.Empty,
                    rangeAttribute.Maximum?.ToString() ?? string.Empty);

            if (TryGetAttribute<UniqueAttribute>(prop, out var uniqueAttribute))
                yield return new ModuleFieldRule("unique", new[] { prop.DeclaringType.Name }.Concat(uniqueAttribute.UniqueNames.Append(prop.Name)).ToArray());

            if (TryGetAttribute<UniqueAttribute>(prop, out _))
                yield return new ModuleFieldRule($"is{T4Help.GetNullableType(prop.PropertyType).Name}");
        }

        private static bool TryGetAttribute<T>(PropertyInfo propertyInfo, out T attr) where T : Attribute
        {
            attr = propertyInfo.GetCustomAttribute<T>();
            return attr != null;
        }
    }
}
