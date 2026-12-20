using FastFrame.Entity.Basis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Linq;

namespace FastFrame.Database.Mapping.Basis
{
	/// <summary>
	/// 资源(非生成部分)：租户列显式映射
	/// </summary>
	/// <remarks>
	/// 生成器只覆盖 .template.cs，本文件不会被重跑覆盖。
	/// 不改 BaseEntityMapping 的全局租户列块，租户列只在具体映射内显式配置。
	/// </remarks>
	public partial class ResourceMapping
	{
		public override void ModelEntityCreating(EntityTypeBuilder<Resource> entityTypeBuilder)
		{
			base.ModelEntityCreating(entityTypeBuilder);

			entityTypeBuilder
				.Property(v => v.Tenant_Id)
				.HasColumnName(nameof(Resource.Tenant_Id))
				.HasMaxLength(25)
				.IsUnicode();

			/*基础映射对以Id结尾的属性已自动建索引，这里保证列存在索引且名称固定*/
			if (!entityTypeBuilder.Metadata.GetIndexes().Any(v => v.Properties.Any(p => p.Name == nameof(Resource.Tenant_Id))))
				entityTypeBuilder.HasIndex(v => v.Tenant_Id).HasDatabaseName($"Index_{nameof(Resource)}_Tenant_Id");
		}
	}
}
