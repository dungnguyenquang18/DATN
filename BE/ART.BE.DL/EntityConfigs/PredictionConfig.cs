using ART.BE.BL.InferenceContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class PredictionConfig : IEntityTypeConfiguration<Prediction>
    {
        public void Configure(EntityTypeBuilder<Prediction> b)
        {
            b.HasKey(x => x.Id);

            b.ToTable("Predictions");
            b.HasOne(x => x.Run).WithMany(r => r.Predictions).HasForeignKey(x => x.RunId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.RunId, x.DeviceId }).IsUnique();
            b.HasIndex(x => new { x.RunId, x.PCombined });
            b.HasIndex(x => x.DeviceId);

            b.Property(x => x.CreatedBy).HasMaxLength(50);
            b.Property(x => x.LastModifiedBy).HasMaxLength(50);
            b.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
