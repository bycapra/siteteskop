using System.Linq.Expressions;
using System.Reflection;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Siteteskop.Shared.Domain;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Identity;
using Siteteskop.Shared.Modules;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Security;

namespace Siteteskop.Shared.Persistence;

/// <summary>
/// Uygulamanın tek DbContext'i. Her modül kendi entity konfigürasyonlarını
/// (<see cref="IEntityTypeConfiguration{TEntity}"/>) kendi assembly'sinde tanımlar;
/// burada otomatik taranır.
/// </summary>
public class AppDbContext(
    DbContextOptions<AppDbContext> options,
    ModuleCatalog modules,
    ITenantContext tenant,
    ICurrentUser currentUser,
    TimeProvider clock)
    : IdentityDbContext<AppUser, AppRole, Guid>(options)
{
    // Query filter'lar bu özellikleri her sorguda yeniden okur (EF parametreleştirir).
    public Guid? CurrentSiteId => tenant.SiteId;
    public bool BypassTenantFilter => tenant.BypassFilter;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>(b =>
        {
            b.ToTable("users");
            b.Property(u => u.FullName).HasMaxLength(200).IsRequired();
        });
        builder.Entity<AppRole>().ToTable("roles");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserRole<Guid>>().ToTable("user_roles");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<Guid>>().ToTable("user_tokens");
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityRoleClaim<Guid>>().ToTable("role_claims");

        foreach (var module in modules.Modules)
            builder.ApplyConfigurationsFromAssembly(module.Assembly);

        ApplyGlobalFilters(builder);
    }

    private void ApplyGlobalFilters(ModelBuilder builder)
    {
        var method = typeof(AppDbContext).GetMethod(nameof(SetFilter), BindingFlags.NonPublic | BindingFlags.Instance)!;

        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            var clr = entityType.ClrType;
            if (!typeof(BaseEntity).IsAssignableFrom(clr) || entityType.BaseType is not null)
                continue;

            method.MakeGenericMethod(clr).Invoke(this, [builder]);
        }
    }

    private void SetFilter<T>(ModelBuilder builder) where T : BaseEntity
    {
        Expression<Func<T, bool>> filter = typeof(ITenantEntity).IsAssignableFrom(typeof(T))
            ? e => !e.IsDeleted &&
                   (BypassTenantFilter || EF.Property<Guid>(e, nameof(ITenantEntity.SiteId)) == CurrentSiteId)
            : e => !e.IsDeleted;

        builder.Entity<T>().HasQueryFilter(filter);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        ApplyAuditAndTenantRules();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyAuditAndTenantRules();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    private void ApplyAuditAndTenantRules()
    {
        var now = clock.GetUtcNow();
        var userId = currentUser.UserId;

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.Entity is IImmutableEntity && entry.State is EntityState.Modified or EntityState.Deleted)
                throw new InvalidOperationException(
                    $"{entry.Metadata.ClrType.Name} değiştirilemez bir defter kaydıdır; düzeltme ters kayıtla yapılmalıdır.");

            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = now;
                    entry.Entity.CreatedBy = userId;
                    if (entry.Entity is ITenantEntity added)
                        EnsureTenant(added);
                    break;

                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;
                    entry.Entity.UpdatedBy = userId;
                    if (entry.Entity is ITenantEntity modified)
                        EnsureTenant(modified);
                    break;

                case EntityState.Deleted:
                    // Fiziksel silme yerine soft delete
                    entry.State = EntityState.Modified;
                    entry.Entity.IsDeleted = true;
                    entry.Entity.DeletedAt = now;
                    entry.Entity.DeletedBy = userId;
                    break;
            }
        }

        foreach (var entry in ChangeTracker.Entries<AppUser>().Where(e => e.State == EntityState.Added))
            entry.Entity.CreatedAt = now;
    }

    /// <summary>Bir sitenin verisinin başka bir site bağlamında yazılmasını engeller.</summary>
    private void EnsureTenant(ITenantEntity entity)
    {
        if (entity.SiteId == Guid.Empty)
        {
            entity.SiteId = tenant.SiteId
                ?? throw new AppValidationException("siteId", "Aktif site seçilmeden bu kayıt oluşturulamaz.");
            return;
        }

        if (!tenant.BypassFilter && entity.SiteId != tenant.SiteId)
            throw new ForbiddenException("Kayıt aktif siteye ait değil.");
    }
}
