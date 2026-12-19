using FastFrame.Infrastructure.Module;

namespace FastFrame.Metadata
{
    /// <summary>
    /// 元数据基础源(反射源)
    /// </summary>
    public interface IMetadataProvider
    {
        /// <summary>
        /// 排序值(越小越靠前)
        /// </summary>
        int Order { get; }

        /// <summary>
        /// 尝试获取模块元数据(不包含默认表单值)
        /// </summary>
        /// <param name="moduleName"></param>
        /// <param name="module"></param>
        /// <returns></returns>
        bool TryGet(string moduleName, out ModuleStruct module);
    }

    /// <summary>
    /// 元数据覆盖层(数据库源)
    /// </summary>
    public interface IMetadataOverlayProvider
    {
        /// <summary>
        /// 获取覆盖层(空表返回null)
        /// </summary>
        /// <param name="moduleName"></param>
        /// <param name="tenantId"></param>
        /// <returns></returns>
        MetadataOverlay GetOverlay(string moduleName, string tenantId);
    }
}
