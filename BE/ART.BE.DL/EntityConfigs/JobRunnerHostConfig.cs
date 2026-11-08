using ART.BE.BL.JobContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class JobRunnerHostConfig : IEntityTypeConfiguration<JobRunnerHost>
    {
        public void Configure(EntityTypeBuilder<JobRunnerHost> builder)
        {
            builder.ToTable("JobRunnerHosts");
            builder.HasKey(x => x.Id);

            builder.Property(x => x.Name).HasMaxLength(200);

            builder.Property(x => x.CreatedBy).HasMaxLength(50);
            builder.Property(x => x.LastModifiedBy).HasMaxLength(50);
            builder.HasIndex(x => x.GuidId).IsUnique();
        }
    }
}
