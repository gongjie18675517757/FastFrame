using FastFrame.Infrastructure.Module;
using System;

namespace FastFrame.Metadata
{
    /// <summary>
    /// 模块默认表单值提供者(扩展点)
    /// </summary>
    public interface IModuleDefaultValueProvider
    {
        /// <summary>
        /// 生成模块表单的默认值对象
        /// </summary>
        /// <param name="entityType">实体类型</param>
        /// <param name="module">模块元数据</param>
        /// <returns></returns>
        object CreateDefaultValue(Type entityType, ModuleStruct module);
    }
}
