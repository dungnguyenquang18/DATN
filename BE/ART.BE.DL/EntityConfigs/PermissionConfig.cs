using ART.BE.BL.IdentityContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class PermissionConfig : IEntityTypeConfiguration<Permission>
    {
        public void Configure(EntityTypeBuilder<Permission> builder)
        {
            builder.ToTable("Permissions");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.PermissionCode)
                .IsRequired()
                .HasMaxLength(150);

            builder.Property(x => x.PermissionName)
                .IsRequired()
                .HasMaxLength(255);

            builder.Property(x => x.ModuleName)
                .IsRequired()
                .HasMaxLength(100);

            builder.HasIndex(x => x.PermissionCode)
                .IsUnique();

            builder.Property(x => x.CreatedBy).HasMaxLength(50);
            builder.Property(x => x.LastModifiedBy).HasMaxLength(50);
            builder.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
