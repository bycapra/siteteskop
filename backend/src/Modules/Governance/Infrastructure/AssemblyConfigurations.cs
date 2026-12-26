using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Siteteskop.Modules.Governance.Domain;

namespace Siteteskop.Modules.Governance.Infrastructure;

// site_id → sites ve unit_id → units FK'leri migration'da elle yazılır (bkz. AddAssemblies);
// toplantı listesindeki bölümün silinmesi IUnitDeletionGuard ile engellenir.

internal sealed class AssemblyConfiguration : IEntityTypeConfiguration<Assembly>
{
    public void Configure(EntityTypeBuilder<Assembly> b)
    {
        b.ToTable("assemblies");
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Location).HasMaxLength(300).IsRequired();
        b.Property(x => x.SecondLocation).HasMaxLength(300);
        b.Property(x => x.ChairName).HasMaxLength(200);
        b.Property(x => x.ClerkName).HasMaxLength(200);
        b.HasIndex(x => new { x.SiteId, x.FirstAt });
    }
}

internal sealed class AssemblyAgendaItemConfiguration : IEntityTypeConfiguration<AssemblyAgendaItem>
{
    public void Configure(EntityTypeBuilder<AssemblyAgendaItem> b)
    {
        b.ToTable("assembly_agenda_items");
        b.Property(x => x.Title).HasMaxLength(300).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.DecisionType).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.DecisionText).HasMaxLength(4000);
        b.Property(x => x.Result).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.ResultNote).HasMaxLength(1000);
        b.HasIndex(x => x.AssemblyId);
        b.HasOne<Assembly>().WithMany().HasForeignKey(x => x.AssemblyId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AssemblyOwnerConfiguration : IEntityTypeConfiguration<AssemblyOwner>
{
    public void Configure(EntityTypeBuilder<AssemblyOwner> b)
    {
        b.ToTable("assembly_owners");
        // Ortak malikte adlar yan yana yazılır; uzunluk sınırsızdır.
        b.Property(x => x.UserIds).HasColumnType("uuid[]");
        b.HasIndex(x => x.AssemblyId);
        b.HasOne<Assembly>().WithMany().HasForeignKey(x => x.AssemblyId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AssemblyUnitConfiguration : IEntityTypeConfiguration<AssemblyUnit>
{
    public void Configure(EntityTypeBuilder<AssemblyUnit> b)
    {
        b.ToTable("assembly_units");
        b.Property(x => x.BlockName).HasMaxLength(200).IsRequired();
        b.Property(x => x.UnitNumber).HasMaxLength(50).IsRequired();
        b.HasIndex(x => new { x.AssemblyId, x.UnitId }).IsUnique().HasFilter("is_deleted = false");
        b.HasIndex(x => x.UnitId);
        b.HasOne<Assembly>().WithMany().HasForeignKey(x => x.AssemblyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AssemblyOwner>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AssemblyAttendanceConfiguration : IEntityTypeConfiguration<AssemblyAttendance>
{
    public void Configure(EntityTypeBuilder<AssemblyAttendance> b)
    {
        b.ToTable("assembly_attendances");
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.ProxyName).HasMaxLength(200);
        b.HasIndex(x => new { x.AssemblyId, x.Round, x.OwnerId }).IsUnique().HasFilter("is_deleted = false");
        b.HasOne<Assembly>().WithMany().HasForeignKey(x => x.AssemblyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AssemblyOwner>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AssemblyOwner>().WithMany().HasForeignKey(x => x.ProxyOwnerId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AssemblyVoteConfiguration : IEntityTypeConfiguration<AssemblyVote>
{
    public void Configure(EntityTypeBuilder<AssemblyVote> b)
    {
        b.ToTable("assembly_votes");
        b.Property(x => x.Choice).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Reason).HasMaxLength(1000);
        b.HasIndex(x => new { x.AgendaItemId, x.OwnerId }).IsUnique().HasFilter("is_deleted = false");
        b.HasIndex(x => x.AssemblyId);
        b.HasOne<Assembly>().WithMany().HasForeignKey(x => x.AssemblyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AssemblyAgendaItem>().WithMany().HasForeignKey(x => x.AgendaItemId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AssemblyOwner>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AssemblyEventConfiguration : IEntityTypeConfiguration<AssemblyEvent>
{
    public void Configure(EntityTypeBuilder<AssemblyEvent> b)
    {
        b.ToTable("assembly_events");
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Note).HasMaxLength(1000);
        b.Property(x => x.ByName).HasMaxLength(200);
        b.HasIndex(x => x.AssemblyId);
        b.HasOne<Assembly>().WithMany().HasForeignKey(x => x.AssemblyId).OnDelete(DeleteBehavior.Restrict);
    }
}
