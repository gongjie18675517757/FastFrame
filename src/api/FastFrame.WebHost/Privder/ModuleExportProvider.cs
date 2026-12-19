using FastFrame.Entity;
using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Interface;
using FastFrame.Infrastructure.Module;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;
using AspectCore.Extensions.Reflection;

namespace FastFrame.WebHost.Privder
{
    public class ModuleExportProvider : IModuleExportProvider
    {
        private readonly IModuleDesProvider descriptionProvider;
        private readonly IApplicationSession appSessionProvider;
        private static readonly Dictionary<string, ModuleStruct> cacheModuleKvs = new();
        private static IEnumerable<KeyValuePair<string, string>> haveCheckModuleList = null;
        private static readonly object _lock = new();

        public ModuleExportProvider(IModuleDesProvider descriptionProvider, IApplicationSession appSessionProvider)
        {
            this.descriptionProvider = descriptionProvider;
            this.appSessionProvider = appSessionProvider;
        }

        /// <summary>
        /// 获取模块结构
        /// </summary>  
        public ModuleStruct GetModuleStruts(string name)
        {
            name = name.ToLower();
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            if (!TypeManger.TryGetType(name, out var type))
            {
                return null;
            }



            if (!cacheModuleKvs.TryGetValue(name, out var @struct))
            {
                var fieldInfoStructs = new List<ModuleFieldStrut>();

                foreach (var x in type.GetProperties())
                {
                    /*排除标志*/
                    if (TryGetAttribute<ExcludeAttribute>(x, out _))
                        continue;

                    /*隐藏标记*/
                    TryGetAttribute<HideAttribute>(x, out var hideAttribute);

                    /*只读标记*/
                    TryGetAttribute<ReadOnlyAttribute>(x, out var readOnlyAttribute);

                    /*关联标记*/
                    TryGetAttribute<RelatedToAttribute>(x, out var relatedToAttribute);

                    /*必填*/
                    TryGetAttribute<RequiredAttribute>(x, out var requiredAttribute);

                    /*实际类型*/
                    var nullableType = T4Help.GetNullableType(x.PropertyType);

                    /*长度*/
                    TryGetAttribute<StringLengthAttribute>(x, out var stringLengthAttribute);

                    /*分组*/
                    TryGetAttribute<FormGroupAttribute>(x, out var formGroupAttribute);

                    /*数据字典*/
                    TryGetAttribute<EnumItemAttribute>(x, out var enumItemAttribute);

                    /*是否主要字段*/
                    TryGetAttribute<IsPrimaryFieldAttribute>(x, out var isPrimaryFieldAttribute);

                    /*字段信息*/
                    if (relatedToAttribute?.RelatedType != null)
                    {
                        fieldInfoStructs.Add(new ModuleFieldStrut()
                        {
                            Name = x.Name.Replace("_Id", "_Value"),
                            Type = relatedToAttribute?.RelatedType == typeof(Entity.Basis.Resource) ? "File" : "String",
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

                         if (nullableType!=typeof(string) && 
                            !type_is_array &&
                            nullableType.IsGenericType &&
                            nullableType.IsInterface &&
                            nullableType.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                        {
                            type_is_array = true;
                        }



                        fieldInfoStructs.Add(new ModuleFieldStrut()
                        {
                            Name = x.Name,
                            Type = type_is_array ? "Array" : nullableType.Name,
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




                /*显式数据类型：与类型名等价，供控件注册表/导入导出使用*/
                foreach (var item in fieldInfoStructs)
                    item.DataType ??= item.Type;

                /*模块信息*/
                @struct = new ModuleStruct()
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

                /*版本=内容哈希，实体特性变化时版本必须变化*/
                @struct.Version = MetadataVersion.Compute(name, fieldInfoStructs);

                cacheModuleKvs.Add(name, @struct);
            }

            var instance = Activator.CreateInstance(type);

            if (instance is IHasManage hasManage)
            {
                var curr = appSessionProvider.CurrUser;
                hasManage.Create_User_Id = curr?.Id;
                hasManage.CreateTime = DateTime.Now;
                hasManage.Modify_User_Id = curr?.Id;
                hasManage.ModifyTime = DateTime.Now;
            }

            if (instance is IHaveNumber haveNumber)
                haveNumber.SetNumber("保存时自动生成");

            var dic = instance
                .GetType()
                .GetProperties()
                .ToDictionary(
                    v => v.Name,
                    v => v.GetReflector().GetValue(instance)
                );

            foreach (var item in @struct.FieldInfoStruts)
                if (!dic.ContainsKey(item.Name))
                    dic.Add(item.Name, null);


            @struct.Form = dic;


            return @struct;
        }

        /// <summary>
        /// 需要审核的模块
        /// </summary>
        /// <returns></returns>
        public IEnumerable<KeyValuePair<string, string>> HaveCheckModuleList()
        {
            lock (_lock)
            {
                var haveCheckType = typeof(IHaveCheck);
                if (haveCheckModuleList == null)
                    haveCheckModuleList = TypeManger.RegisterdTypes
                      .Where(v => haveCheckType.IsAssignableFrom(v) && v.IsClass && !v.IsAbstract)
                      .Select(v => new KeyValuePair<string, string>(v.Name, descriptionProvider.GetClassDescription(v)))
                      .Concat(cacheModuleKvs.Values.Where(v => v.HaveCheck).Select(v => new KeyValuePair<string, string>(v.Name, v.Description)))
                      .Distinct()
                      .ToList();
            }
            return haveCheckModuleList;
        }

        /// <summary>
        /// 需要编码的模块
        /// </summary>
        /// <returns></returns>
        public IEnumerable<KeyValuePair<string, string>> HaveNumberModuleList()
        {
            lock (_lock)
            {
                var haveCheckType = typeof(IHaveNumber);
                if (haveCheckModuleList == null)
                    haveCheckModuleList = TypeManger.RegisterdTypes
                      .Where(v => haveCheckType.IsAssignableFrom(v) && v.IsClass && !v.IsAbstract)
                      .Select(v => new KeyValuePair<string, string>(v.Name, descriptionProvider.GetClassDescription(v)))
                      .Concat(cacheModuleKvs.Values.Where(v => v.HaveCheck).Select(v => new KeyValuePair<string, string>(v.Name, v.Description)))
                      .Distinct()
                      .ToList();
            }
            return haveCheckModuleList;
        }

        /// <summary>
        /// 注册模块
        /// </summary>
        /// <param name="moduleStructs"></param>
        public void RegisterModule(params ModuleStruct[] moduleStructs)
        {
            foreach (var item in moduleStructs)
            {
                cacheModuleKvs.Add(item.Name.ToLower(), item);
            }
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

            if (TryGetAttribute<UniqueAttribute>(prop, out var uniqueAttribute))
                yield return new ModuleFieldRule("unique", new[] { prop.DeclaringType.Name }.Concat(uniqueAttribute.UniqueNames.Append(prop.Name)).ToArray());

            if (TryGetAttribute<UniqueAttribute>(prop, out _))
                yield return new ModuleFieldRule($"is{T4Help.GetNullableType(prop.PropertyType).Name}");
        }

        private bool TryGetAttribute<T>(PropertyInfo propertyInfo, out T attr) where T : Attribute
        {
            attr = propertyInfo.GetCustomAttribute<T>();
            if (attr != null)
                return true;
            return false;
        }

        private bool TryGetAttribute<T>(Type type, out T attr) where T : Attribute
        {
            attr = type.GetCustomAttribute<T>();
            if (attr != null)
                return true;
            return false;
        }
    }
}
