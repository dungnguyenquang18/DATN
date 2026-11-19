using ART.BE.BL.SystemContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class MailTemplateConfig : IEntityTypeConfiguration<MailTemplate>
    {
        public void Configure(EntityTypeBuilder<MailTemplate> builder)
        {
            builder.ToTable("MailTemplates");
            builder.HasKey(t => t.Id);
            builder.Property(t => t.Name)
                .IsRequired()
                .HasMaxLength(100);
            builder.Property(t => t.TemplateHtml);
            builder.HasIndex(x => x.Key).IsUnique();

            builder.Property(x => x.CreatedBy).HasMaxLength(50);
            builder.Property(x => x.LastModifiedBy).HasMaxLength(50);
            builder.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
