using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Siteteskop.Modules.Sites.Domain;
using Siteteskop.Shared.Identity;

namespace Siteteskop.Modules.Sites.Infrastructure;

internal sealed class SiteConfiguration : IEntityTypeConfiguration<Site>
{
    public void Configure(EntityTypeBuilder<Site> b)
    {
        b.ToTable("sites");
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.ManagementType).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Address).HasMaxLength(500);
        b.Property(x => x.City).HasMaxLength(100);
        b.Property(x => x.District).HasMaxLength(100);
        b.Property(x => x.TaxOffice).HasMaxLength(100);
        b.Property(x => x.TaxNumber).HasMaxLength(20);
        b.Property(x => x.Iban).HasMaxLength(34);
        b.Property(x => x.Phone).HasMaxLength(32);
        b.Property(x => x.Email).HasMaxLength(256);
        b.HasIndex(x => x.Name);

        b.HasMany(x => x.Blocks).WithOne().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BlockConfiguration : IEntityTypeConfiguration<Block>
{
    public void Configure(EntityTypeBuilder<Block> b)
    {
        b.ToTable("blocks");
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Description).HasMaxLength(500);
        b.HasIndex(x => new { x.SiteId, x.Name }).IsUnique().HasFilter("is_deleted = false");

        b.HasMany(x => x.Units).WithOne(x => x.Block).HasForeignKey(x => x.BlockId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class UnitConfiguration : IEntityTypeConfiguration<Unit>
{
    public void Configure(EntityTypeBuilder<Unit> b)
    {
        b.ToTable("units");
        b.Property(x => x.Number).HasMaxLength(20).IsRequired();
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.GrossArea).HasPrecision(10, 2);
        b.Property(x => x.NetArea).HasPrecision(10, 2);
        b.Property(x => x.RoomCount).HasMaxLength(20);
        b.Property(x => x.Notes).HasMaxLength(1000);

        b.HasIndex(x => new { x.BlockId, x.Number }).IsUnique().HasFilter("is_deleted = false");
        b.HasIndex(x => x.SiteId);
        b.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class UnitResidentConfiguration : IEntityTypeConfiguration<UnitResident>
{
    public void Configure(EntityTypeBuilder<UnitResident> b)
    {
        b.ToTable("unit_residents");
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);

        // Aynı kullanıcı aynı bölümde aynı anda yalnızca bir güncel kayda sahip olabilir.
        b.HasIndex(x => new { x.UnitId, x.UserId }).IsUnique().HasFilter("is_deleted = false AND move_out_date IS NULL");
        b.HasIndex(x => x.SiteId);
        b.HasIndex(x => x.UserId);

        b.HasOne(x => x.Unit).WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
