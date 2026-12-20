using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Identity;
using FastFrame.Infrastructure.Resource;
using FastFrame.WebHost.Middleware;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace FastFrame.WebHost.Privder
{
    /// <summary>
    /// 资源提供者(使用本地文件目录)
    /// </summary>
    public class LocalResourceProvider : IResourceProvider
    {
        private readonly IOptionsMonitor<ResourceOption> option;
        private readonly ITenantContext tenantContext;
        private readonly bool tenantNamespaceEnabled;

        public LocalResourceProvider(IOptionsMonitor<ResourceOption> option,
                                     ITenantContext tenantContext,
                                     IConfiguration configuration)
        {
            this.option = option;
            this.tenantContext = tenantContext;
            tenantNamespaceEnabled = string.Equals(configuration?["Feature:TenantNamespace"], "true", StringComparison.OrdinalIgnoreCase);
        }



        /// <summary>
        /// 读取文件
        /// </summary>
        /// <param name="relativelyPath"></param>
        /// <returns></returns>
        public async Task<IResourceReader> ReadAsync(string relativelyPath)
        {
            await Task.CompletedTask;
            var path = GetReadFilePath(relativelyPath);
            return new LocalResourceReader(path, relativelyPath);
        }

        /// <summary>
        /// 读取路径双探：先新路径(带租户段)，不存在再回退旧路径(保证存量文件可读)
        /// </summary>
        private string GetReadFilePath(string relativelyPath)
        {
            var tenantId = tenantContext?.TenantId;
            if (!tenantId.IsNullOrWhiteSpace() &&
                !relativelyPath.IsNullOrWhiteSpace() &&
                !relativelyPath.Replace("\\", "/").StartsWith($"{tenantId}/", StringComparison.OrdinalIgnoreCase))
            {
                var prefixedPath = GetFilePath(Path.Combine(tenantId, relativelyPath));
                if (File.Exists(prefixedPath))
                    return prefixedPath;
            }

            return GetFilePath(relativelyPath);
        }

        /// <summary>
        /// 生成一个目录(相对路径)
        /// </summary>
        /// <returns></returns>
        public string MakeDirectoryAsRelativelyPath()
        {
            var parts = new List<string>();

            /*租户命名空间：开关关闭时落旧路径*/
            var tenantId = tenantContext?.TenantId;
            if (tenantNamespaceEnabled && !tenantId.IsNullOrWhiteSpace())
                parts.Add(tenantId);

            /*目录的相对路径*/
            parts.Add($"{DateTime.Now.Year}");
            parts.Add($"{DateTime.Now.Month}");
            parts.Add($"{DateTime.Now.Day}");
            parts.Add(IdGenerate.NetLongId().ToString());

            return Path.Combine(parts.ToArray());
        }

        /// <summary>
        /// 生成一个绝对路径
        /// </summary>
        /// <returns></returns>
        public string MakeDirectoryAbsolutePath()
        {
            var path = IResourceProvider.GetRuntimeDirectory(Path.Combine(option.CurrentValue.BasePath, MakeDirectoryAsRelativelyPath()));

            var directoryInfo = new DirectoryInfo(path);

            directoryInfo.Create();
            return directoryInfo.FullName;
        }

        /// <summary>
        /// 写入文件
        /// </summary>
        /// <param name="stream"></param>
        /// <param name="input_file_name"></param>
        /// <param name="content_type"></param>
        /// <returns></returns>
        public async Task<string> WriteAsync(Stream stream, string input_file_name, string content_type)
        {
            /*文件名来自客户端，只取文件名部分，防止目录穿越*/
            var store_file_name = Path.GetFileName(input_file_name);
            store_file_name = store_file_name.CheckIsNullOrWhiteSpace(Path.GetRandomFileName());
            var file_extension = Path.GetExtension(store_file_name);
            file_extension = file_extension.CheckIsNullOrWhiteSpace(".obj");

            /*判断是否对文件名混淆*/
            var has_encryption = true;

            /*指定的文件类型不混淆*/
            if (has_encryption && !option.CurrentValue.UnwantedEncryptionFileNameRegex.IsNullOrWhiteSpace())
                has_encryption = !Regex.IsMatch(file_extension, option.CurrentValue.UnwantedEncryptionFileNameRegex);

            if (has_encryption)
                store_file_name = Path.GetRandomFileName();

            /*文件的相对路径*/
            var file_relativelyPath = Path.Combine(MakeDirectoryAsRelativelyPath(), store_file_name);

            var base_path = option.CurrentValue.BasePath;

            /*文件完整路径*/
            var file_full_path = IResourceProvider.GetRuntimeDirectory(Path.Combine(base_path, file_relativelyPath));

            var file_info = new FileInfo(file_full_path);

            /*最终路径必须在基础目录内*/
            var base_absolute_path = new DirectoryInfo(IResourceProvider.GetRuntimeDirectory(base_path)).FullName;
            if (!file_info.FullName.StartsWith(base_absolute_path + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new MsgException("文件名不合法");

            if (!file_info.Directory.Exists)
                file_info.Directory.Create();

            using (var fileStream = file_info.Create())
            {
                stream.Position = 0;
                await stream.CopyToAsync(fileStream);

                await fileStream.FlushAsync();
            }

            return file_relativelyPath;
        }


        /// <summary>
        /// 根据相对路径，返回完整路径
        /// </summary>
        /// <param name="relativelyPath"></param>
        /// <returns></returns>
        public string GetFilePath(string relativelyPath)
            => IResourceProvider.GetRuntimeDirectory(Path.Combine(new DirectoryInfo(option.CurrentValue.BasePath).FullName, relativelyPath));

        public async Task<bool> ExistsAsync(string relativelyPath)
        {
            await Task.CompletedTask;
            var path = GetFilePath(relativelyPath);
            return new LocalResourceReader(path, relativelyPath).Exists();
        }

        private class LocalResourceReader : IResourceReader
        {
            private readonly string file_Name;
            private readonly string relativelyPath;

            public LocalResourceReader(string file_name, string relativelyPath)
            {
                file_Name = new FileInfo(file_name).FullName;
                this.relativelyPath = relativelyPath;
            }

            public bool TryGetStream(out Stream stream)
            {
                if (Exists())
                {
                    stream = File.OpenRead(file_Name);
                    return stream.CanRead;
                }

                stream = null;
                return false;
            }

            public bool TryGetLocalFileFullName(out string file_name)
            {
                file_name = file_Name;
                return true;
            }

            public bool Exists()
            {
                return File.Exists(file_Name);
            }

            public bool TryGetRelativelyPath(out string relativelyPath)
            {
                relativelyPath = this.relativelyPath;
                return File.Exists(file_Name);
            }
        }


    }
}