using FastFrame.Database;
using FastFrame.Entity;
using FastFrame.Infrastructure;
using FastFrame.Infrastructure.Audit;
using FastFrame.Infrastructure.EventBus;
using FastFrame.Infrastructure.Interface;
using FastFrame.Repository.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;

namespace FastFrame.Repository
{
    internal class BaseRepository<T>(DataBase context,
                          EventListenManger eventListenManger,
                          IServiceProvider loader,
                          IApplicationSession appSession) : BaseQueryable<T>(context, appSession), IRepository<T> where T : class, IEntity
    {
        private const string TranCommitSuccessEventKey = "TranCommitSuccessEventKey";

        /// <summary>
        /// 审计批次ID：同一仓储实例(请求范围)内共享
        /// </summary>
        private string auditBatchId;

        private string AuditBatchId => auditBatchId ??= IdGenerate.NetLongId().ToString();

        private static readonly BindingFlags auditPropertyFlags = BindingFlags.Public | BindingFlags.Instance;

        /// <summary>
        /// 是否开启当前模块的审计
        /// </summary>
        private bool AuditEnabled()
        {
            /*不审计审计表自身*/
            if (typeof(T) == typeof(Entity.Basis.AuditLog))
                return false;

            var configuration = loader.GetService<IConfiguration>();
            if (configuration == null)
                return false;

            return configuration
                .GetSection("Feature:Audit:Modules")
                .GetChildren()
                .Select(v => v.Value)
                .Any(v => string.Equals(v, typeof(T).Name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 提交成功后写审计；审计失败不得影响业务响应
        /// </summary>
        private void AddAuditListen(List<AuditRecord> records)
        {
            if (records == null || records.Count == 0 || !AuditEnabled())
                return;

            AddCommitEventListen(async sp =>
            {
                try
                {
                    var writer = sp.GetService<IAuditWriter>();
                    if (writer != null)
                        await writer.WriteAsync(records);
                }
                catch
                {
                    /*审计为旁路能力，写入异常只记录在日志侧，不冒泡*/
                }
            });
        }

        /// <summary>
        /// 新增/删除的快照审计(逐字段)
        /// </summary>
        private List<AuditRecord> BuildSnapshotAuditRecords(T entity, string action)
        {
            var records = new List<AuditRecord>();
            if (entity == null || !AuditEnabled())
                return records;

            var currUser = CurrUser;
            var tenantId = AppSession?.Tenant_Id;
            var ipAddress = AppSession?.GetIPAddress()?.ToString();

            foreach (var property in typeof(T).GetProperties(auditPropertyFlags))
            {
                if (property.GetIndexParameters().Length > 0 || !property.CanRead)
                    continue;

                /*主键与租户列不入审计明细*/
                if (property.Name is "Id" or "Tenant_Id")
                    continue;

                var text = AuditOptions.ToText(property.GetValue(entity));
                if (string.IsNullOrEmpty(text))
                    continue;

                text = AuditOptions.MaskIfSensitive(property.Name, text);

                records.Add(new AuditRecord
                {
                    ModuleName = typeof(T).Name,
                    BillId = entity.Id,
                    Action = action,
                    FieldName = property.Name,
                    BeforeValue = action == "Delete" ? text : null,
                    AfterValue = action == "Add" ? text : null,
                    OperatorId = currUser?.Id,
                    OperateTime = DateTime.Now,
                    IPAddress = ipAddress,
                    TenantId = tenantId,
                    BatchId = AuditBatchId
                });
            }

            return records;
        }

        /// <summary>
        /// 更新的字段级diff(只读OriginalValues/CurrentValues，不改更新语义)
        /// </summary>
        private List<AuditRecord> BuildUpdateAuditRecords(EntityEntry<T> entry, T entity)
        {
            var records = new List<AuditRecord>();
            if (entity == null || !AuditEnabled())
                return records;

            /*未跟踪实体没有原值快照，无法计算diff(已知限制，不改变全列覆盖语义)*/
            if (entry.State == EntityState.Detached)
                return records;

            context.ChangeTracker.DetectChanges();

            var currUser = CurrUser;
            var tenantId = AppSession?.Tenant_Id;
            var ipAddress = AppSession?.GetIPAddress()?.ToString();

            foreach (var property in entry.Metadata.GetProperties())
            {
                if (property.IsShadowProperty() || property.PropertyInfo == null)
                    continue;

                if (property.Name is "Id" or "Tenant_Id")
                    continue;

                var originalValue = entry.OriginalValues[property.Name];
                var currentValue = entry.CurrentValues[property.Name];

                if (Equals(originalValue, currentValue))
                    continue;

                records.Add(new AuditRecord
                {
                    ModuleName = typeof(T).Name,
                    BillId = entity.Id,
                    Action = "Update",
                    FieldName = property.Name,
                    BeforeValue = AuditOptions.MaskIfSensitive(property.Name, AuditOptions.ToText(originalValue)),
                    AfterValue = AuditOptions.MaskIfSensitive(property.Name, AuditOptions.ToText(currentValue)),
                    OperatorId = currUser?.Id,
                    OperateTime = DateTime.Now,
                    IPAddress = ipAddress,
                    TenantId = tenantId,
                    BatchId = AuditBatchId
                });
            }

            return records;
        }

        /// <summary>
        /// 添加事务提交后的事件
        /// 注意:此处的回调中一定要处理异常
        /// </summary>
        /// <param name="func"></param>
        public void AddCommitEventListen(Func<IServiceProvider, Task> func)
        {
            eventListenManger.AddEventListen(TranCommitSuccessEventKey, func);
        }

        /// <summary>
        /// 添加
        /// </summary> 
        public virtual async Task<T> AddAsync(T entity)
        {
            /*自动生成主键*/
            if (entity is not INotGenerateKey || entity.Id.IsNullOrWhiteSpace())
                entity.Id = IdGenerate.NetId();

            /*自动填充租户ID*/
            var tenant_id = AppSession?.Tenant_Id;
            if (entity is IHasTenant hasTenant && tenant_id != null)
                hasTenant.Tenant_Id = tenant_id;

            var entityEntry = context.Entry(entity);
            entityEntry.State = EntityState.Added;

            /*提交成功后写审计(新增逐字段记录)*/
            AddAuditListen(BuildSnapshotAuditRecords(entity, "Add"));

            await Task.CompletedTask;

            return entityEntry.Entity;
        }

        /// <summary>
        /// 删除
        /// </summary> 
        public virtual async Task DeleteAsync(T entity)
        {
            /*删除前先取快照，提交成功后写审计*/
            AddAuditListen(BuildSnapshotAuditRecords(entity, "Delete"));

            if (entity is IHasManage hasManage)
            {
                hasManage.Modify_User_Id = CurrUser?.Id;
                hasManage.ModifyTime = DateTime.Now;
            }
            if (entity is IHasSoftDelete)
            {
                context.Entry(entity).Property("isdeleted").CurrentValue = true;
                context.Entry(entity).State = EntityState.Modified;
            }
            else
            {
                context.Entry(entity).State = EntityState.Deleted;
            }

            await Task.CompletedTask;
        }

        /// <summary>
        /// 删除
        /// </summary> 
        public virtual async Task DeleteAsync(string id)
        {
            var entity = await Queryable.FirstOrDefaultAsync(x => x.Id == id);
            await DeleteAsync(entity);

            //if (IsTransactionOpening)
            //    await context.SaveChangesAsync();
        }

        /// <summary>
        /// 更新数据
        /// </summary> 
        public virtual async Task<T> UpdateAsync(T entity)
        {
            await Task.CompletedTask;

            var entityEntry = context.Entry(entity);

            /*只读OriginalValues/CurrentValues计算字段级diff，不改变全列覆盖语义*/
            AddAuditListen(BuildUpdateAuditRecords(entityEntry, entity));

            /*如果附加过了，则不重新附加*/
            if (context.ChangeTracker.Entries<T>().Any(v => v.State != EntityState.Detached && v.Entity.Id == entity.Id))
                return entity;

            entityEntry.State = EntityState.Modified;

            //await EventBus.TriggerEventAsync(new EntityUpdateing<T>(entityEntry.Entity));

            //if (IsTransactionOpening)
            //    await context.SaveChangesAsync();

            return entityEntry.Entity;
        }

     


        /// <summary>
        /// 获取单条数据
        /// </summary> 
        public virtual async Task<T> GetAsync(string id)
        {
            
            return await context.Set<T>().FindAsync(id);
        }

        public async Task<int> CommmitAsync()
        {
            var count = await context.SaveChangesAsync();

            /*触发事务提交完成的事件*/
            foreach (var item in eventListenManger[TranCommitSuccessEventKey])
                await item?.Invoke(loader);

            return count;
        }

        public Task<int> ExecSqlAsync(string sql)
        {
            return context.Database.ExecuteSqlRawAsync(sql);
        }

        public string GetDbTableName()
        {

            var entityType = context.Set<T>().EntityType;
            return string.Join(".", new[] { entityType.GetSchema(), entityType.GetTableName() }.Where(v => !v.IsNullOrWhiteSpace()));
        }

        public string GetDbColumnName(string propName)
        {
            return context.Set<T>().EntityType.FindProperty(propName).GetColumnName();
        }
    }
}
