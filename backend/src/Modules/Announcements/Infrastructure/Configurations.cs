using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Siteteskop.Modules.Announcements.Domain;

namespace Siteteskop.Modules.Announcements.Infrastructure;

internal sealed class AnnouncementConfiguration : IEntityTypeConfiguration<Announcement>
{
    public void Configure(EntityTypeBuilder<Announcement> b)
    {
        b.ToTable("announcements");
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Body).HasMaxLength(10000).IsRequired();
        b.Property(x => x.Importance).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.BlockIds).HasColumnType("uuid[]");
        b.HasIndex(x => new { x.SiteId, x.PublishAt });
    }
}

internal sealed class AnnouncementReadConfiguration : IEntityTypeConfiguration<AnnouncementRead>
{
    public void Configure(EntityTypeBuilder<AnnouncementRead> b)
    {
        b.ToTable("announcement_reads");
        b.HasIndex(x => new { x.AnnouncementId, x.UserId }).IsUnique().HasFilter("is_deleted = false");
        b.HasIndex(x => new { x.SiteId, x.UserId });
        b.HasOne<Announcement>().WithMany().HasForeignKey(x => x.AnnouncementId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AnnouncementAttachmentConfiguration : IEntityTypeConfiguration<AnnouncementAttachment>
{
    public void Configure(EntityTypeBuilder<AnnouncementAttachment> b)
    {
        b.ToTable("announcement_attachments");
        b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(127).IsRequired();
        b.Property(x => x.StorageKey).HasMaxLength(200).IsRequired();
        b.HasIndex(x => x.AnnouncementId);
        b.HasOne<Announcement>().WithMany().HasForeignKey(x => x.AnnouncementId).OnDelete(DeleteBehavior.Restrict);
    }
}
