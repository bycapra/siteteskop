using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Siteteskop.Modules.Maintenance.Domain;

namespace Siteteskop.Modules.Maintenance.Infrastructure;

// Diğer modüllerin tablolarına giden FK'ler (sites, units, users, cash_entries) migration'da elle yazılır
// (bkz. AddMaintenance); bölüm silme IUnitDeletionGuard ile engellenir.

internal sealed class MaintenanceCategoryConfiguration : IEntityTypeConfiguration<MaintenanceCategory>
{
    public void Configure(EntityTypeBuilder<MaintenanceCategory> b)
    {
        b.ToTable("maintenance_categories");
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.HasIndex(x => new { x.SiteId, x.Name }).IsUnique().HasFilter("is_deleted = false");
    }
}

internal sealed class MaintenanceRequestConfiguration : IEntityTypeConfiguration<MaintenanceRequest>
{
    public void Configure(EntityTypeBuilder<MaintenanceRequest> b)
    {
        b.ToTable("maintenance_requests");
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(4000).IsRequired();
        b.Property(x => x.Location).HasMaxLength(200);
        b.Property(x => x.Contractor).HasMaxLength(200);
        b.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.HasIndex(x => new { x.SiteId, x.Number }).IsUnique().HasFilter("is_deleted = false");
        b.HasIndex(x => new { x.SiteId, x.Status });
        b.HasIndex(x => x.ReporterUserId);
        b.HasIndex(x => x.UnitId);
        b.HasOne<MaintenanceCategory>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MaintenanceEventConfiguration : IEntityTypeConfiguration<MaintenanceEvent>
{
    public void Configure(EntityTypeBuilder<MaintenanceEvent> b)
    {
        b.ToTable("maintenance_events");
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(24);
        b.Property(x => x.Body).HasMaxLength(4000);
        b.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(16);
        b.HasIndex(x => x.RequestId);
        b.HasOne<MaintenanceRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MaintenanceAttachmentConfiguration : IEntityTypeConfiguration<MaintenanceAttachment>
{
    public void Configure(EntityTypeBuilder<MaintenanceAttachment> b)
    {
        b.ToTable("maintenance_attachments");
        b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(127).IsRequired();
        b.Property(x => x.StorageKey).HasMaxLength(200).IsRequired();
        b.HasIndex(x => x.RequestId);
        b.HasOne<MaintenanceRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MaintenanceEvent>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MaintenanceExpenseConfiguration : IEntityTypeConfiguration<MaintenanceExpense>
{
    public void Configure(EntityTypeBuilder<MaintenanceExpense> b)
    {
        b.ToTable("maintenance_expenses");
        // Bir gider kaydı en fazla bir talebe bağlanır.
        b.HasIndex(x => x.CashEntryId).IsUnique().HasFilter("is_deleted = false");
        b.HasIndex(x => x.RequestId);
        b.HasOne<MaintenanceRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
    }
}
