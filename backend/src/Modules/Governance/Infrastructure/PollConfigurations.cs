using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Siteteskop.Modules.Governance.Domain;

namespace Siteteskop.Modules.Governance.Infrastructure;

// site_id → sites ve unit_id → units FK'leri migration'da elle yazılır (bkz. AddPolls);
// oyu olan bölümün silinmesi IUnitDeletionGuard ile engellenir.

internal sealed class PollConfiguration : IEntityTypeConfiguration<Poll>
{
    public void Configure(EntityTypeBuilder<Poll> b)
    {
        b.ToTable("polls");
        b.Property(x => x.Question).HasMaxLength(300).IsRequired();
        b.Property(x => x.Description).HasMaxLength(4000);
        b.Property(x => x.Audience).HasConversion<string>().HasMaxLength(16);
        b.HasIndex(x => new { x.SiteId, x.PublishedAt });
    }
}

internal sealed class PollOptionConfiguration : IEntityTypeConfiguration<PollOption>
{
    public void Configure(EntityTypeBuilder<PollOption> b)
    {
        b.ToTable("poll_options");
        b.Property(x => x.Text).HasMaxLength(200).IsRequired();
        b.HasIndex(x => x.PollId);
        b.HasOne<Poll>().WithMany().HasForeignKey(x => x.PollId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PollVoteConfiguration : IEntityTypeConfiguration<PollVote>
{
    public void Configure(EntityTypeBuilder<PollVote> b)
    {
        b.ToTable("poll_votes");
        b.HasIndex(x => new { x.PollId, x.UnitId }).IsUnique().HasFilter("is_deleted = false");
        b.HasIndex(x => x.UnitId);
        b.HasOne<Poll>().WithMany().HasForeignKey(x => x.PollId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PollOption>().WithMany().HasForeignKey(x => x.OptionId).OnDelete(DeleteBehavior.Restrict);
    }
}
