using ART.BE.BL.JobContext.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ART.BE.DL.EntityConfigs
{
    public class JobRunConfig : IEntityTypeConfiguration<JobRun>
    {
        public void Configure(EntityTypeBuilder<JobRun> b)
        {
            b.ToTable("JobRuns");
            b.HasKey(x => x.Id);
            b.Property(x => x.Status).HasConversion<int>();
            b.Property(x => x.Trigger).HasConversion<int>();
            b.Property(x => x.JobTypeSnapshot).HasMaxLength(100);
            b.Property(x => x.RunnerId).HasMaxLength(100);
            b.Property(x => x.LogPath).HasMaxLength(500);
            b.Property(x => x.Error).HasMaxLength(4000);

            b.HasOne(x => x.Job).WithMany(j => j.Runs).HasForeignKey(x => x.JobId);

            b.HasIndex(x => new { x.JobId, x.CreatedAt });
            b.HasIndex(x => new { x.Status, x.CreatedAt });    
            b.HasIndex(x => x.ActiveLockKey).IsUnique();

            b.Property(x => x.CreatedBy).HasMaxLength(50);
            b.Property(x => x.LastModifiedBy).HasMaxLength(50);
            b.HasIndex(x => x.GuidId).IsUnique();


        }
    }
}
