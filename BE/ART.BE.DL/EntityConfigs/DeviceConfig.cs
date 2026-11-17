using ART.BE.BL.DeviceContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class DeviceConfig : IEntityTypeConfiguration<Device>
    {
        public void Configure(EntityTypeBuilder<Device> b)
        {
            b.HasKey(x => x.Id);

            b.ToTable("Devices");
            b.Property(x => x.Ip).IsRequired().HasMaxLength(45);
            b.Property(x => x.Hostname).IsRequired().HasMaxLength(100);
            b.HasIndex(x => x.Ip).IsUnique();
            b.HasIndex(x => x.ExternalId).IsUnique();
            b.HasIndex(x => x.IsMonitored);

            b.Property(x => x.CreatedBy).HasMaxLength(50);
            b.Property(x => x.LastModifiedBy).HasMaxLength(50);
            b.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
