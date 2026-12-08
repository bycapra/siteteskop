using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Siteteskop.Modules.Identity.Domain;

namespace Siteteskop.Modules.Identity.Infrastructure;

internal sealed class SiteMembershipConfiguration : IEntityTypeConfiguration<SiteMembership>
{
    public void Configure(EntityTypeBuilder<SiteMembership> b)
    {
        b.ToTable("site_memberships");
        b.Property(x => x.Role).HasConversion<string>().HasMaxLength(32);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);

        // Aynı kullanıcı aynı sitede yalnızca bir aktif üyeliğe sahip olabilir.
        b.HasIndex(x => new { x.UserId, x.SiteId }).IsUnique().HasFilter("is_deleted = false");
        b.HasIndex(x => x.SiteId);
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.ToTable("refresh_tokens");
        b.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
        b.Property(x => x.ReplacedByTokenHash).HasMaxLength(128);
        b.Property(x => x.CreatedByIp).HasMaxLength(64);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => x.UserId);
        b.HasOne<Shared.Identity.AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
