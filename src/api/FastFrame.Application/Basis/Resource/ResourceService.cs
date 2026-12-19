using FastFrame.Entity.Basis;
using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Cache;
using FastFrame.Infrastructure.Interface;
using FastFrame.Infrastructure.Resource;
using FastFrame.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace FastFrame.Application.Basis
{
    public partial class ResourceService : IService, IResourceStoreProvider
    {
        private readonly IRepository<Resource> resourceRepository;
        private readonly ICacheProvider cacheProvider;
        private readonly IResourceProvider resourceProvider;
        private readonly IApplicationSession sessionProvider;
        private readonly bool tenantNamespaceEnabled;

        public ResourceService(IRepository<Resource> resourceRepository,
                               ICacheProvider cacheProvider,
                               IResourceProvider resourceProvider,
                               IApplicationSession sessionProvider,
                               IConfiguration configuration)
        {
            this.resourceRepository = resourceRepository;
            this.cacheProvider = cacheProvider;
            this.resourceProvider = resourceProvider;
            this.sessionProvider = sessionProvider;
            tenantNamespaceEnabled = string.Equals(configuration?["Feature:TenantNamespace"], "true", StringComparison.OrdinalIgnoreCase);
        }


        public async Task<string> GetPathByMd5Async(string md5)
        {
            if (string.IsNullOrWhiteSpace(md5))
                return null;

            IQueryable<Resource> query = resourceRepository.Where(r => r.MD5 == md5);

            /*租户命名空间开启时，MD5去重限定在同租户内；关闭时保持原有跨租户复用行为*/
            if (tenantNamespaceEnabled)
            {
                var tenantId = sessionProvider?.Tenant_Id;
                query = tenantId.IsNullOrWhiteSpace()
                            ? query.Where(r => r.Tenant_Id == null)
                            : query.Where(r => r.Tenant_Id == tenantId);
            }

            return await query
                        .Select(r => r.Path)
                        .FirstOrDefaultAsync();
        }

        [AutoCacheInterceptor]
        public virtual async Task<IResourceRedearInfo> TryGetResourceReader(string resourceId)
        {
            var info = await cacheProvider.GetAsync<Resource>(resourceId);

            info ??= await resourceRepository
                          .Where(v => v.Id == resourceId)
                          .MapTo<Resource, Resource>()
                          .FirstOrDefaultAsync();

            if (info == null)
                return null;

            /*跨租户访问拒绝(历史 null 行仍按可读处理)*/
            var currTenantId = sessionProvider?.Tenant_Id;
            if (!currTenantId.IsNullOrWhiteSpace() &&
                !info.Tenant_Id.IsNullOrWhiteSpace() &&
                !string.Equals(info.Tenant_Id, currTenantId, StringComparison.Ordinal))
                return null;

            await cacheProvider.SetAsync(resourceId, info, TimeSpan.FromDays(1));

            var resourceReader = await resourceProvider.ReadAsync(info.Path);

            return new LocalFileResourceStreamModel(info.Name, info.ContentType, info.UploadTime, resourceReader);
        }

        public async Task<IResourceInfo> TrySaveResource(string name, string contentType, Stream stream)
        {
            var md5 = stream.ToMD5();
            var path = await GetPathByMd5Async(md5);
            var has_exists = !path.IsNullOrWhiteSpace() && await resourceProvider.ExistsAsync(path);

            if (!has_exists)
                path = await resourceProvider.WriteAsync(stream, name, contentType);


            return await SaveToDatabase(name, contentType, stream.Length, md5, path, has_exists);
        }

        public async Task<IResourceInfo> TrySaveEmptyResource(string name, string contentType, long size, string md5)
        {
            var path = await GetPathByMd5Async(md5);

            var has_exists = !path.IsNullOrWhiteSpace() && await resourceProvider.ExistsAsync(path);

            if (!has_exists)
                path = await resourceProvider.WriteAsync(new MemoryStream(), name, contentType);

            return await SaveToDatabase(name, contentType, size, md5, path, has_exists);
        }

        private static readonly Regex replace_name_regex = file_name_replace_regex();

        private async Task<IResourceInfo> SaveToDatabase(string name, string contentType, long size, string md5, string path, bool has_exists)
        {
            if (!name.IsNullOrWhiteSpace())
                name = replace_name_regex.Replace(name, "_");

            var curr = sessionProvider.CurrUser;
            var resource = await resourceRepository.AddAsync(new Resource
            {
                ContentType = contentType,
                Name = name,
                Path = path,
                Size = size,
                MD5 = md5,
                UploadTime = DateTime.Now,
                Uploader_Id = curr?.Id,
                Tenant_Id = sessionProvider.Tenant_Id,
                Id = null
            });

            await resourceRepository.CommmitAsync();

            var model = resource.MapTo<Resource, ResourceModel>();

            if (curr != null)
                model.UploaderName = curr.Name;

            model.HasUpload = !has_exists;

            return model;
        }

        [GeneratedRegex("([^\\u4e00-\\u9fa50-9a-zA-Z\\.])+", RegexOptions.Compiled)]
        private static partial Regex file_name_replace_regex();
    }
}
