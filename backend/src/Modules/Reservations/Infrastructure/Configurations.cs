using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Siteteskop.Modules.Reservations.Domain;

namespace Siteteskop.Modules.Reservations.Infrastructure;

internal sealed class AreaConfiguration : IEntityTypeConfiguration<CommonArea>
{
    public void Configure(EntityTypeBuilder<CommonArea> b)
    {
        b.ToTable("common_areas");
        b.Property(x => x.Name).HasMaxLength(100);
        b.HasIndex(x => new { x.SiteId, x.Name }).IsUnique().HasFilter("is_deleted = false");
    }
}

internal sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> b)
    {
        b.ToTable("reservations");
        b.HasOne<CommonArea>().WithMany().HasForeignKey(x => x.AreaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.SiteId, x.AreaId, x.Date, x.Hour }).IsUnique().HasFilter("is_deleted = false");
        b.HasIndex(x => new { x.SiteId, x.UserId, x.Date });
    }
}
