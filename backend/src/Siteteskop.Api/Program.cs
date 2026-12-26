using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using Serilog;
using Siteteskop.Api.Infrastructure;
using Siteteskop.Modules.Announcements;
using Siteteskop.Modules.Documents;
using Siteteskop.Modules.Dues;
using Siteteskop.Modules.Governance;
using Siteteskop.Modules.Maintenance;
using Siteteskop.Modules.Reservations;
using Siteteskop.Modules.WorkTasks;
using Siteteskop.Modules.Treasury;
using Siteteskop.Modules.Identity;
using Siteteskop.Modules.Identity.Infrastructure;
using Siteteskop.Modules.Sites;
using Siteteskop.Shared.Errors;
using Siteteskop.Shared.Files;
using Siteteskop.Shared.Modules;
using Siteteskop.Shared.MultiTenancy;
using Siteteskop.Shared.Persistence;
using Siteteskop.Shared.Reports;
using Siteteskop.Shared.Security;

// ---------------------------------------------------------------------------
// Modüller: yeni bir modül eklemek için buraya bir satır ekleyin.
// ---------------------------------------------------------------------------
IModule[] modules =
[
    new IdentityModule(),
    new SitesModule(),
    new DuesModule(),
    new TreasuryModule(),
    new AnnouncementsModule(),
    new MaintenanceModule(),
    new ReservationsModule(),
    new WorkTasksModule(),
    new DocumentsModule(),
    new GovernanceModule(),
];

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Host.UseSerilog((ctx, lc) => lc.ReadFrom.Configuration(ctx.Configuration));

// ---------- Çekirdek servisler ----------
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<TenantContext>();
builder.Services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
builder.Services.AddScoped<IReportHeaderFactory, ReportHeaderFactory>();
builder.Services.AddSingleton(new ModuleCatalog(modules));
builder.Services.AddFileStorage();

builder.Services.AddDbContext<AppDbContext>(o => o
    .UseNpgsql(config.GetConnectionString("Default"), npgsql =>
        npgsql.MigrationsAssembly(typeof(Program).Assembly.GetName().Name))
    .UseSnakeCaseNamingConvention()
    .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)));

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Doğrulama hata anahtarları JSON ile aynı (camelCase) olsun: { "errors": { "number": [...] } }
ValidatorOptions.Global.PropertyNameResolver = (_, member, _) =>
    member is null ? null : JsonNamingPolicy.CamelCase.ConvertName(member.Name);

builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
    ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// ---------- Kimlik doğrulama / yetkilendirme ----------
var jwt = config.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = jwt.GetSigningKey(),
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = AppClaims.Name,
            RoleClaimType = AppClaims.Role,
        };
    });
builder.Services.AddAppAuthorization();

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    var permit = config.GetValue("RateLimiting:AuthPermitPerMinute", 10);
    o.AddPolicy(IdentityModule.AuthRateLimitPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = permit, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()
    .WithExposedHeaders("Content-Disposition")));

builder.Services.AddOpenApi(o =>
{
    o.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
    o.AddOperationTransformer<SiteHeaderOperationTransformer>();
});

// ---------- Modüller ----------
foreach (var module in modules)
    module.AddServices(builder.Services, config);

var app = builder.Build();

// ---------- Pipeline ----------
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<TenantMiddleware>();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(o => o.WithTitle("Siteteskop API"));
}

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous().WithTags("System");

foreach (var module in modules)
    module.MapEndpoints(app);

await app.InitializeDatabaseAsync();
await app.RunAsync();

/// <summary>Integration testlerinde WebApplicationFactory için.</summary>
public partial class Program;
