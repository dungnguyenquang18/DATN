using ART.BE.BL.SystemContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class SettingConfig : IEntityTypeConfiguration<Setting>
    {
        public void Configure(EntityTypeBuilder<Setting> builder)
        {
            builder.ToTable("Settings");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Key).HasMaxLength(255);
            builder.Property(x => x.Group).HasMaxLength(255);
            builder.Property(x => x.ValueType).HasConversion<string>().HasMaxLength(255);
            builder.Property(x => x.Description).HasMaxLength(255);
            builder.HasIndex(x => x.Key).IsUnique();

            builder.Property(x => x.CreatedBy).HasMaxLength(50);
            builder.Property(x => x.LastModifiedBy).HasMaxLength(50);
            builder.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
