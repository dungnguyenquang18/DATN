using ART.BE.BL.DeviceContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class DeviceApiKeyConfig : IEntityTypeConfiguration<DeviceApiKey>
    {
        public void Configure(EntityTypeBuilder<DeviceApiKey> b)
        {
            b.HasKey(x => x.Id);

            b.ToTable("DeviceApiKeys");
            b.Property(x => x.Name).IsRequired().HasMaxLength(100);
            b.Property(x => x.KeyHash).IsRequired().HasMaxLength(64);
            b.Property(x => x.Prefix).IsRequired().HasMaxLength(16);
            b.HasIndex(x => x.KeyHash).IsUnique();
            b.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => x.DeviceId);

            b.Property(x => x.CreatedBy).HasMaxLength(50);
            b.Property(x => x.LastModifiedBy).HasMaxLength(50);
            b.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
