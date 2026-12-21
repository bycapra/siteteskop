using Siteteskop.Shared.Domain;

namespace Siteteskop.Modules.Reservations.Domain;

public sealed class CommonArea : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public required string Name { get; set; }
    public int Opens { get; set; }
    public int Closes { get; set; }
    public bool IsActive { get; set; }
}

public sealed class Reservation : BaseEntity, ITenantEntity
{
    public Guid SiteId { get; set; }
    public Guid AreaId { get; set; }
    public Guid UserId { get; set; }
    public DateOnly Date { get; set; }
    public int Hour { get; set; }
}
