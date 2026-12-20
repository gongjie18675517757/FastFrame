using System.Collections.Generic;

namespace FastFrame.Application.ExcelImport
{
    /// <summary>
    /// 导入结果
    /// </summary>
    public class ImportResult
    {
        /// <summary>
        /// 数据行总数(不含表头)
        /// </summary>
        public int Total { get; set; }

        /// <summary>
        /// 成功行数
        /// </summary>
        public int Success { get; set; }

        /// <summary>
        /// 失败行数
        /// </summary>
        public int Failed { get; set; }

        /// <summary>
        /// 错误明细
        /// </summary>
        public List<ImportError> Errors { get; } = [];
    }

    /// <summary>
    /// 导入错误
    /// </summary>
    public class ImportError
    {
        /// <summary>
        /// Excel行号
        /// </summary>
        public int Row { get; set; }

        /// <summary>
        /// 字段名
        /// </summary>
        public string Field { get; set; }

        /// <summary>
        /// 错误信息
        /// </summary>
        public string Message { get; set; }
    }

    /// <summary>
    /// 模板下载与导入
    /// </summary>
    public interface IImportProvider
    {
        /// <summary>
        /// 生成导入模板
        /// </summary>
        System.Threading.Tasks.Task<byte[]> GenerateTemplateAsync(string module);

        /// <summary>
        /// 解析并导入
        /// </summary>
        System.Threading.Tasks.Task<ImportResult> ImportAsync(string module, System.IO.Stream stream, bool skipErrorRows);
    }
}
