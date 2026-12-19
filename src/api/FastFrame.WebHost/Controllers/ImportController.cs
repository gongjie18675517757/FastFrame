using FastFrame.Application.ExcelImport;
using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Permission;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace FastFrame.WebHost.Controllers
{
    /// <summary>
    /// Excel导入(模板下载 + 导入)
    /// </summary>
    [ApiController]
    [Route("api/[controller]/[action]")]
    public class ImportController(IImportProvider importProvider) : ControllerBase
    {
        /// <summary>
        /// 下载导入模板
        /// </summary>
        /// <param name="module">模块名</param>
        /// <returns></returns>
        [HttpGet]
        [Permission("Import", "下载导入模板")]
        public async Task<FileResult> Template(string module)
        {
            var bytes = await importProvider.GenerateTemplateAsync(module);

            return File(
                bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"{module}-import-template.xlsx");
        }

        /// <summary>
        /// 导入Excel
        /// </summary>
        /// <param name="module">模块名</param>
        /// <param name="file">xlsx文件</param>
        /// <param name="skip_error_rows">是否跳过错误行</param>
        /// <returns></returns>
        [HttpPost]
        [Permission("Import", "导入")]
        public async Task<ImportResult> Upload(string module, IFormFile file, bool skip_error_rows = false)
        {
            if (file == null || file.Length == 0)
                throw new MsgException("请选择要导入的Excel文件");

            if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                throw new MsgException("只支持 .xlsx 文件");

            await using var stream = file.OpenReadStream();
            return await importProvider.ImportAsync(module, stream, skip_error_rows);
        }
    }
}
