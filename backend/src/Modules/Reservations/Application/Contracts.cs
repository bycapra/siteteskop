using FluentValidation;

namespace Siteteskop.Modules.Reservations.Application;

public sealed record AreaInput(string Name, int Opens, int Closes, bool IsActive);
public sealed record AreaDto(Guid Id, string Name, int Opens, int Closes, bool IsActive);
public sealed record ReservationInput(Guid AreaId, DateOnly Date, int Hour);
public sealed record BookingDto(Guid Id, string AreaName, DateOnly Date, int Hour);
public sealed record SlotDto(int Hour, bool Taken, bool Mine, Guid? ReservationId, string? MemberName);
public sealed record CalendarDto(DateOnly Today, DateOnly LastDate, IReadOnlyList<AreaDto> Areas);

internal sealed class AreaValidator : AbstractValidator<AreaInput>
{
    public AreaValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Alan adını girin.")
            .MaximumLength(100).WithMessage("Alan adı en fazla 100 karakter olabilir.");
        RuleFor(x => x.Opens).InclusiveBetween(0, 23).WithMessage("Açılış saati 0–23 arasında olmalıdır.");
        RuleFor(x => x.Closes).InclusiveBetween(1, 24).WithMessage("Kapanış saati 1–24 arasında olmalıdır.")
            .GreaterThan(x => x.Opens).WithMessage("Kapanış saati açılıştan sonra olmalıdır.");
    }
}

internal sealed class ReservationValidator : AbstractValidator<ReservationInput>
{
    public ReservationValidator()
    {
        RuleFor(x => x.AreaId).NotEmpty().WithMessage("Ortak alan seçin.");
        RuleFor(x => x.Hour).InclusiveBetween(0, 23).WithMessage("Geçerli bir saat seçin.");
    }
}
