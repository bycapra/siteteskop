using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Siteteskop.Modules.Dues.Domain;

namespace Siteteskop.Modules.Dues.Infrastructure;

internal sealed class AccrualConfiguration : IEntityTypeConfiguration<Accrual>
{
    public void Configure(EntityTypeBuilder<Accrual> b)
    {
        b.ToTable("accruals");
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Method).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Basis).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.ReversalReason).HasMaxLength(500);
        b.Property(x => x.InputAmount).HasPrecision(18, 2);
        b.Property(x => x.TotalAmount).HasPrecision(18, 2);

        b.HasIndex(x => new { x.SiteId, x.PeriodYear, x.PeriodMonth });
        // Bir tahakkuk en fazla bir kez iptal edilebilir.
        b.HasIndex(x => x.ReversalOfId).IsUnique().HasFilter("reversal_of_id IS NOT NULL AND is_deleted = false");
        b.HasOne<Accrual>().WithMany().HasForeignKey(x => x.ReversalOfId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne(x => x.Accrual).HasForeignKey(x => x.AccrualId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AccrualLineConfiguration : IEntityTypeConfiguration<AccrualLine>
{
    public void Configure(EntityTypeBuilder<AccrualLine> b)
    {
        b.ToTable("accrual_lines");
        b.Property(x => x.Weight).HasPrecision(18, 8);
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.HasIndex(x => new { x.AccrualId, x.UnitId }).IsUnique().HasFilter("is_deleted = false");
        b.HasIndex(x => new { x.SiteId, x.UnitId });
        // units tablosu Sites modülüne ait: modüller birbirine bağlanmasın diye FK yalnızca
        // migration'da tanımlanır (bkz. AddAccruals); silme IUnitDeletionGuard ile engellenir.
    }
}

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.ToTable("payments");
        b.Property(x => x.Method).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.PayerName).HasMaxLength(200);
        b.Property(x => x.Reference).HasMaxLength(100);
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.ReversalReason).HasMaxLength(500);

        b.HasIndex(x => new { x.SiteId, x.ReceiptNo }).IsUnique().HasFilter("receipt_no IS NOT NULL AND is_deleted = false");
        b.HasIndex(x => new { x.SiteId, x.UnitId, x.PaymentDate });
        b.HasIndex(x => x.AccountId);
        b.HasIndex(x => x.ReversalOfId).IsUnique().HasFilter("reversal_of_id IS NOT NULL AND is_deleted = false");
        b.HasOne<Payment>().WithMany().HasForeignKey(x => x.ReversalOfId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Allocations).WithOne(x => x.Payment).HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        // unit_id → units, site_id → sites (AddPayments) ve account_id → cash_accounts (AddTreasury) FK'ları
        // migration'da elle tanımlanır.
    }
}

internal sealed class PaymentAllocationConfiguration : IEntityTypeConfiguration<PaymentAllocation>
{
    public void Configure(EntityTypeBuilder<PaymentAllocation> b)
    {
        b.ToTable("payment_allocations");
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.HasIndex(x => x.AccrualLineId);
        b.HasIndex(x => new { x.SiteId, x.PaymentId });
        b.HasOne(x => x.AccrualLine).WithMany().HasForeignKey(x => x.AccrualLineId).OnDelete(DeleteBehavior.Restrict);
    }
}
