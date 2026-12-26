using ART.BE.BL.ModelContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class ModelVersionConfig : IEntityTypeConfiguration<ModelVersion>
    {
        public void Configure(EntityTypeBuilder<ModelVersion> b)
        {
            b.HasKey(x => x.Id);

            b.ToTable("ModelVersions");
            b.Property(x => x.Name).IsRequired().HasMaxLength(50);
            b.Property(x => x.ArtPath).IsRequired().HasMaxLength(255);
            b.Property(x => x.LgbmPath).HasMaxLength(255);
            b.Property(x => x.ModelKey).HasMaxLength(100);
            b.Property(x => x.ModelType).HasMaxLength(30);
            b.Property(x => x.Sha256).HasMaxLength(64);
            b.Property(x => x.Description).HasMaxLength(1000);
            b.HasOne(x => x.Dictionary).WithMany().HasForeignKey(x => x.DictionaryId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.Name).IsUnique();
            // chỉ một phiên bản được kích hoạt tại một thời điểm
            b.HasIndex(x => x.IsActive).IsUnique().HasFilter("\"IsActive\" = true");

            b.Property(x => x.CreatedBy).HasMaxLength(50);
            b.Property(x => x.LastModifiedBy).HasMaxLength(50);
            b.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
