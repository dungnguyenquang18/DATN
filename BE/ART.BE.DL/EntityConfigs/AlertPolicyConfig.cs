using ART.BE.BL.InferenceContext.Entities;
using ART.BE.BL.InferenceContext.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class AlertPolicyConfig : IEntityTypeConfiguration<AlertPolicy>
    {
        public void Configure(EntityTypeBuilder<AlertPolicy> b)
        {
            b.HasKey(x => x.Id);

            b.ToTable("AlertPolicies");
            b.Property(x => x.Mode).HasConversion<int>();

            b.Property(x => x.CreatedBy).HasMaxLength(50);
            b.Property(x => x.LastModifiedBy).HasMaxLength(50);
            b.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
