using ART.BE.BL.ModelContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class LogDictionaryConfig : IEntityTypeConfiguration<LogDictionary>
    {
        public void Configure(EntityTypeBuilder<LogDictionary> b)
        {
            b.HasKey(x => x.Id);

            b.ToTable("LogDictionaries");
            b.Property(x => x.Version).IsRequired().HasMaxLength(30);
            b.HasIndex(x => x.Version).IsUnique();

            b.Property(x => x.CreatedBy).HasMaxLength(50);
            b.Property(x => x.LastModifiedBy).HasMaxLength(50);
            b.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
