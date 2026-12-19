using FastFrame.Entity;
using FastFrame.Infrastructure.Interface;
using FastFrame.Infrastructure.Module;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FastFrame.Metadata
{
    /// <summary>
    /// 默认表单值实现：保留原有"当前用户+当前时间"逻辑
    /// </summary>
    public class DefaultModuleDefaultValueProvider(IServiceProvider loader) : IModuleDefaultValueProvider
    {
        public object CreateDefaultValue(Type entityType, ModuleStruct module)
        {
            var instance = Activator.CreateInstance(entityType);

            if (instance is IHasManage hasManage)
            {
                var curr = loader.GetService<IApplicationSession>()?.CurrUser;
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
                .ToDictionary(v => v.Name, v => v.GetValue(instance));

            foreach (var item in module.FieldInfoStruts)
                if (!dic.ContainsKey(item.Name))
                    dic.Add(item.Name, null);

            return dic;
        }
    }
}
