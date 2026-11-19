using ART.BE.BL.IdentityContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class RolePermissionConfig : IEntityTypeConfiguration<RolePermission>
    {
        public void Configure(EntityTypeBuilder<RolePermission> builder)
        {
            builder.ToTable("RolePermissions");

            builder.HasKey(x => x.Id);

            builder.HasIndex(x => new { x.RoleId, x.PermissionId })
                .IsUnique();

            builder.Property(x => x.CreatedBy).HasMaxLength(50);
            builder.Property(x => x.LastModifiedBy).HasMaxLength(50);
            builder.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
