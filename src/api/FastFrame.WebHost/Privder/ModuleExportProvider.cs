using FastFrame.Infrastructure.Module;
using FastFrame.Metadata;
using System.Collections.Generic;

namespace FastFrame.WebHost.Privder
{
    /// <summary>
    /// 模块结构提供者：委派给元数据解析器(反射源 + 覆盖层)，接口签名不变
    /// </summary>
    public class ModuleExportProvider(IMetadataResolver resolver) : IModuleExportProvider
    {
        /// <summary>
        /// 获取模块结构
        /// </summary>
        public ModuleStruct GetModuleStruts(string name)
        {
            return resolver.GetModuleStruts(name);
        }

        /// <summary>
        /// 需要审核的模块
        /// </summary>
        public IEnumerable<KeyValuePair<string, string>> HaveCheckModuleList()
        {
            return resolver.HaveCheckModuleList();
        }

        /// <summary>
        /// 需要编码的模块
        /// </summary>
        public IEnumerable<KeyValuePair<string, string>> HaveNumberModuleList()
        {
            return resolver.HaveNumberModuleList();
        }

        /// <summary>
        /// 注册模块(覆盖语义)
        /// </summary>
        public void RegisterModule(params ModuleStruct[] moduleStructs)
        {
            resolver.RegisterModule(moduleStructs);
        }
    }
}
