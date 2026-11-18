using ART.BE.BL.InferenceContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class PredictionCauseConfig : IEntityTypeConfiguration<PredictionCause>
    {
        public void Configure(EntityTypeBuilder<PredictionCause> b)
        {
            b.HasKey(x => x.Id);

            b.ToTable("PredictionCauses");
            b.HasOne(x => x.Prediction).WithMany(p => p.Causes).HasForeignKey(x => x.PredictionId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.PredictionId, x.Rank }).IsUnique();

            b.Property(x => x.CreatedBy).HasMaxLength(50);
            b.Property(x => x.LastModifiedBy).HasMaxLength(50);
            b.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
