using ART.BE.BL.SystemContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class BlockedIpConfig : IEntityTypeConfiguration<BlockedIp>
    {
        public void Configure(EntityTypeBuilder<BlockedIp> builder)
        {
            builder.ToTable("BlockedIps");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Ip).IsRequired().HasMaxLength(45);
            builder.Property(x => x.Reason).HasMaxLength(255);
            builder.Property(x => x.Source).IsRequired().HasMaxLength(10);
            builder.HasIndex(x => x.Ip).IsUnique();

            builder.Property(x => x.CreatedBy).HasMaxLength(50);
            builder.Property(x => x.LastModifiedBy).HasMaxLength(50);
            builder.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
