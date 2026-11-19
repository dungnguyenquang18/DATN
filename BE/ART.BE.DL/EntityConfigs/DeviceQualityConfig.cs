using ART.BE.BL.InferenceContext.Entities;
using ART.BE.BL.InferenceContext.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class DeviceQualityConfig : IEntityTypeConfiguration<DeviceQuality>
    {
        public void Configure(EntityTypeBuilder<DeviceQuality> b)
        {
            b.HasKey(x => x.Id);

            b.ToTable("DeviceQualities");
            b.Property(x => x.Status).HasConversion<int>();
            b.HasOne(x => x.Run).WithMany(r => r.DeviceQualities).HasForeignKey(x => x.RunId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.RunId, x.DeviceId }).IsUnique();

            b.Property(x => x.CreatedBy).HasMaxLength(50);
            b.Property(x => x.LastModifiedBy).HasMaxLength(50);
            b.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
