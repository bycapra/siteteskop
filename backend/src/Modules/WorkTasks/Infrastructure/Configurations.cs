using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Siteteskop.Modules.WorkTasks.Domain;

namespace Siteteskop.Modules.WorkTasks.Infrastructure;

internal sealed class WorkTaskConfiguration : IEntityTypeConfiguration<WorkTask>
{
    public void Configure(EntityTypeBuilder<WorkTask> b)
    {
        b.ToTable("work_tasks");
        b.Property(x => x.Title).HasMaxLength(200);
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.Location).HasMaxLength(200);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.HasMany(x => x.Schedules).WithOne().HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.SiteId, x.IsActive });
    }
}

internal sealed class WorkTaskScheduleConfiguration : IEntityTypeConfiguration<WorkTaskSchedule>
{
    public void Configure(EntityTypeBuilder<WorkTaskSchedule> b)
    {
        b.ToTable("work_task_schedules");
        b.Property(x => x.Frequency).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => new { x.SiteId, x.TaskId, x.ValidFrom });
        b.HasIndex(x => x.AssigneeUserId);
    }
}

internal sealed class WorkTaskRecordConfiguration : IEntityTypeConfiguration<WorkTaskRecord>
{
    public void Configure(EntityTypeBuilder<WorkTaskRecord> b)
    {
        b.ToTable("work_task_records");
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Note).HasMaxLength(1000);
        b.HasOne<WorkTask>().WithMany().HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Attachments).WithOne().HasForeignKey(x => x.RecordId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.TaskId, x.OccurrenceDate }).IsUnique().HasFilter("is_deleted = false");
        b.HasIndex(x => new { x.SiteId, x.OccurrenceDate });
        b.HasIndex(x => x.ByUserId);
    }
}

internal sealed class WorkTaskAttachmentConfiguration : IEntityTypeConfiguration<WorkTaskAttachment>
{
    public void Configure(EntityTypeBuilder<WorkTaskAttachment> b)
    {
        b.ToTable("work_task_attachments");
        b.Property(x => x.FileName).HasMaxLength(255);
        b.Property(x => x.ContentType).HasMaxLength(150);
        b.Property(x => x.StorageKey).HasMaxLength(300);
        b.HasIndex(x => new { x.SiteId, x.RecordId });
    }
}
