using ART.BE.BL.DeviceContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class LogWindowConfig : IEntityTypeConfiguration<LogWindow>
    {
        public void Configure(EntityTypeBuilder<LogWindow> b)
        {
            b.HasKey(x => x.Id);

            b.ToTable("LogWindows");
            b.Property(x => x.Tokens).HasColumnType("integer[]");
            b.HasOne(x => x.Device).WithMany(d => d.Windows).HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.DeviceId, x.WindowEndUtc }).IsUnique();
            b.HasIndex(x => x.WindowEndUtc);

            b.Property(x => x.CreatedBy).HasMaxLength(50);
            b.Property(x => x.LastModifiedBy).HasMaxLength(50);
            b.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
