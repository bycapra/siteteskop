using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Siteteskop.Modules.Treasury.Domain;

namespace Siteteskop.Modules.Treasury.Infrastructure;

internal sealed class CashAccountConfiguration : IEntityTypeConfiguration<CashAccount>
{
    public void Configure(EntityTypeBuilder<CashAccount> b)
    {
        b.ToTable("cash_accounts");
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.BankName).HasMaxLength(100);
        b.Property(x => x.Iban).HasMaxLength(34);
        b.HasIndex(x => new { x.SiteId, x.Name }).IsUnique().HasFilter("is_deleted = false");
        // Sitede tek varsayılan hesap.
        b.HasIndex(x => x.SiteId).IsUnique().HasFilter("is_default = true AND is_deleted = false")
            .HasDatabaseName("ix_cash_accounts_site_id_default");
    }
}

internal sealed class CashCategoryConfiguration : IEntityTypeConfiguration<CashCategory>
{
    public void Configure(EntityTypeBuilder<CashCategory> b)
    {
        b.ToTable("cash_categories");
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.HasIndex(x => new { x.SiteId, x.Kind, x.Name }).IsUnique().HasFilter("is_deleted = false");
    }
}

internal sealed class CashEntryConfiguration : IEntityTypeConfiguration<CashEntry>
{
    public void Configure(EntityTypeBuilder<CashEntry> b)
    {
        b.ToTable("cash_entries");
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.Description).HasMaxLength(500).IsRequired();
        b.Property(x => x.Counterparty).HasMaxLength(200);
        b.Property(x => x.DocumentNo).HasMaxLength(100);
        b.Property(x => x.ReversalReason).HasMaxLength(500);

        b.HasIndex(x => new { x.SiteId, x.Date });
        b.HasIndex(x => x.ReversalOfId).IsUnique().HasFilter("reversal_of_id IS NOT NULL AND is_deleted = false");
        b.HasOne<CashEntry>().WithMany().HasForeignKey(x => x.ReversalOfId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CashAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<CashCategory>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}
