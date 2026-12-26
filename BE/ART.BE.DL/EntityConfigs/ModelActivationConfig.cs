using ART.BE.BL.ModelContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class ModelActivationConfig : IEntityTypeConfiguration<ModelActivation>
    {
        public void Configure(EntityTypeBuilder<ModelActivation> b)
        {
            b.HasKey(x => x.Id);

            b.ToTable("ModelActivations");
            b.HasOne(x => x.ModelVersion).WithMany().HasForeignKey(x => x.ModelVersionId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.PreviousModelVersion).WithMany().HasForeignKey(x => x.PreviousModelVersionId).OnDelete(DeleteBehavior.Restrict);

            b.Property(x => x.CreatedBy).HasMaxLength(50);
            b.Property(x => x.LastModifiedBy).HasMaxLength(50);
            b.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
