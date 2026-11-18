using ART.BE.BL.InferenceContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class RunQualityConfig : IEntityTypeConfiguration<RunQuality>
    {
        public void Configure(EntityTypeBuilder<RunQuality> b)
        {
            b.HasKey(x => x.Id);

            b.ToTable("RunQualities");
            b.HasOne(x => x.Run).WithOne(r => r.Quality).HasForeignKey<RunQuality>(x => x.RunId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => x.RunId).IsUnique();

            b.Property(x => x.CreatedBy).HasMaxLength(50);
            b.Property(x => x.LastModifiedBy).HasMaxLength(50);
            b.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
