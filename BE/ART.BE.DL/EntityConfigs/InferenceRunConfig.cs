using ART.BE.BL.InferenceContext.Entities;
using ART.BE.BL.InferenceContext.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class InferenceRunConfig : IEntityTypeConfiguration<InferenceRun>
    {
        public void Configure(EntityTypeBuilder<InferenceRun> b)
        {
            b.HasKey(x => x.Id);

            b.ToTable("InferenceRuns");
            b.Property(x => x.Status).HasConversion<int>();
            b.Property(x => x.Error).HasMaxLength(4000);
            b.HasOne(x => x.ModelVersion).WithMany(m => m.Runs).HasForeignKey(x => x.ModelVersionId).OnDelete(DeleteBehavior.Restrict);
            // chạy lại cùng cửa sổ không tạo bản ghi trùng
            b.HasIndex(x => x.WindowEndUtc).IsUnique();
            b.HasIndex(x => new { x.Status, x.WindowEndUtc });

            b.Property(x => x.CreatedBy).HasMaxLength(50);
            b.Property(x => x.LastModifiedBy).HasMaxLength(50);
            b.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
