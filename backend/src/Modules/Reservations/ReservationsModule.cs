using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Siteteskop.Modules.Reservations.Application;
using Siteteskop.Shared.Modules;
using Siteteskop.Shared.Security;
using Siteteskop.Shared.Web;

namespace Siteteskop.Modules.Reservations;

public sealed class ReservationsModule : IModule
{
    public string Name => "Reservations";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ReservationService>();
        services.AddValidatorsFromAssembly(typeof(ReservationsModule).Assembly, includeInternalTypes: true);
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var areas = app.MapGroup("/api/common-areas").WithTags("CommonAreas").RequireAuthorization(Policies.SiteMember);
        areas.MapGet("/", (ReservationService svc, CancellationToken ct) => svc.CalendarAsync(ct));
        areas.MapPost("/", async (AreaInput input, ReservationService svc, CancellationToken ct) =>
        {
            var area = await svc.SaveAreaAsync(null, input, ct);
            return Results.Created($"/api/common-areas/{area.Id}", area);
        }).RequireAuthorization(Policies.SiteManagement).Validate<AreaInput>();
        areas.MapPut("/{id:guid}", (Guid id, AreaInput input, ReservationService svc, CancellationToken ct)
            => svc.SaveAreaAsync(id, input, ct)).RequireAuthorization(Policies.SiteManagement).Validate<AreaInput>();

        var bookings = app.MapGroup("/api/reservations").WithTags("Reservations").RequireAuthorization(Policies.SiteMember);
        bookings.MapGet("/day", (Guid areaId, DateOnly date, ReservationService svc, CancellationToken ct)
            => svc.DayAsync(areaId, date, ct));
        bookings.MapGet("/mine", ([AsParameters] PageQuery query, ReservationService svc, CancellationToken ct)
            => svc.MineAsync(query, ct));
        bookings.MapPost("/", async (ReservationInput input, ReservationService svc, CancellationToken ct) =>
        {
            var booking = await svc.BookAsync(input, ct);
            return Results.Created($"/api/reservations/{booking.Id}", booking);
        }).Validate<ReservationInput>();
        bookings.MapDelete("/{id:guid}", async (Guid id, ReservationService svc, CancellationToken ct) =>
        {
            await svc.CancelAsync(id, ct);
            return Results.NoContent();
        });
    }
}
