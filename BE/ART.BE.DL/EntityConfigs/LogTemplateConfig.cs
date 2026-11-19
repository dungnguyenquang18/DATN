using ART.BE.BL.ModelContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class LogTemplateConfig : IEntityTypeConfiguration<LogTemplate>
    {
        public void Configure(EntityTypeBuilder<LogTemplate> b)
        {
            b.HasKey(x => x.Id);

            b.ToTable("LogTemplates");
            b.Property(x => x.Content).IsRequired();
            b.HasOne(x => x.Dictionary).WithMany(d => d.Templates).HasForeignKey(x => x.DictionaryId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.DictionaryId, x.ConceptId }).IsUnique();

            b.Property(x => x.CreatedBy).HasMaxLength(50);
            b.Property(x => x.LastModifiedBy).HasMaxLength(50);
            b.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
