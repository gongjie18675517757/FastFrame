using FastFrame.Entity.Basis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FastFrame.Database.Mapping.Basis
{
    /// <summary>
    /// 业务数据变更审计映射(手写，非生成)
    /// </summary>
    public class AuditLogMapping : BaseEntityMapping<AuditLog>
    {
        public override void ModelEntityCreating(EntityTypeBuilder<AuditLog> entityTypeBuilder)
        {
            base.ModelEntityCreating(entityTypeBuilder);

            entityTypeBuilder
                .HasIndex(v => new { v.ModuleName, v.Bill_Id })
                .HasDatabaseName("Index_AuditLog_ModuleName_Bill_Id");

            entityTypeBuilder
                .HasIndex(v => v.OperateTime)
                .HasDatabaseName("Index_AuditLog_OperateTime");
        }
    }
}
