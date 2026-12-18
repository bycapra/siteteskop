using System.Text.RegularExpressions;
using FluentValidation;
using Siteteskop.Shared.Identity;

namespace Siteteskop.Modules.Identity.Application;

// ---------- Auth ----------
public sealed record LoginRequest(string Email, string Password);
public sealed record RefreshRequest(string RefreshToken);

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);

public sealed record MembershipSummary(Guid SiteId, string SiteName, SiteRole Role);

public sealed record MeResponse(
    Guid Id,
    string Email,
    string FullName,
    string? PhoneNumber,
    bool IsSuperAdmin,
    IReadOnlyList<MembershipSummary> Memberships);

// ---------- Users (SuperAdmin) ----------
public sealed record UserDto(
    Guid Id,
    string Email,
    string FullName,
    string? PhoneNumber,
    bool IsActive,
    bool IsSuperAdmin,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt);

public sealed record UserDetailDto(UserDto User, IReadOnlyList<MembershipSummary> Memberships);

public sealed record UserListQuery(string? Search = null, int Page = 1, int PageSize = 25);

public sealed record CreateUserRequest(
    string Email,
    string FullName,
    string? PhoneNumber,
    string Password,
    bool IsSuperAdmin = false);

public sealed record UpdateUserRequest(
    string FullName,
    string? PhoneNumber,
    bool IsActive,
    bool IsSuperAdmin);

public sealed record ResetPasswordRequest(string NewPassword);

// ---------- Site üyeleri (aktif site) ----------
public sealed record MemberDto(
    Guid MembershipId,
    Guid UserId,
    string Email,
    string FullName,
    string? PhoneNumber,
    SiteRole Role,
    bool IsActive,
    DateTimeOffset CreatedAt);

/// <summary>
/// Siteye üye ekler. E-posta ile kayıtlı kullanıcı varsa yalnızca üyelik eklenir;
/// yoksa yeni kullanıcı oluşturulur (FullName ve Password zorunlu olur).
/// </summary>
public sealed record AddMemberRequest(
    string Email,
    SiteRole Role,
    string? FullName = null,
    string? PhoneNumber = null,
    string? Password = null);

public sealed record UpdateMemberRequest(SiteRole Role);

// ---------- Validators ----------
internal sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("E-posta zorunludur.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Şifre zorunludur.");
    }
}

internal sealed class RefreshRequestValidator : AbstractValidator<RefreshRequest>
{
    public RefreshRequestValidator() =>
        RuleFor(x => x.RefreshToken).NotEmpty().WithMessage("Refresh token zorunludur.");
}

internal sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256).WithMessage("Geçerli bir e-posta girin.");
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200).WithMessage("Ad soyad zorunludur.");
        RuleFor(x => x.PhoneNumber).TurkishPhone();
        RuleFor(x => x.Password).NotEmpty().WithMessage("Şifre zorunludur.");
    }
}

internal sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200).WithMessage("Ad soyad zorunludur.");
        RuleFor(x => x.PhoneNumber).TurkishPhone();
    }
}

internal sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator() =>
        RuleFor(x => x.NewPassword).NotEmpty().WithMessage("Yeni şifre zorunludur.");
}

internal sealed class AddMemberRequestValidator : AbstractValidator<AddMemberRequest>
{
    public AddMemberRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256).WithMessage("Geçerli bir e-posta girin.");
        RuleFor(x => x.Role).IsInEnum().WithMessage("Geçersiz rol.");
        RuleFor(x => x.FullName).MaximumLength(200);
        RuleFor(x => x.PhoneNumber).TurkishPhone();
    }
}

internal sealed class UpdateMemberRequestValidator : AbstractValidator<UpdateMemberRequest>
{
    public UpdateMemberRequestValidator() => RuleFor(x => x.Role).IsInEnum().WithMessage("Geçersiz rol.");
}

internal static class PhoneRules
{
    /// <summary>Telefon biçimi: <c>(999) 999 99 99</c>. Alan isteğe bağlıdır (null kabul edilir).</summary>
    public const string Pattern = @"^\(\d{3}\) \d{3} \d{2} \d{2}$";

    private static readonly Regex Regex = new(Pattern, RegexOptions.CultureInvariant);

    public static IRuleBuilderOptions<T, string?> TurkishPhone<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => string.IsNullOrWhiteSpace(v) || Regex.IsMatch(v.Trim()))
            .WithMessage("Telefon (999) 999 99 99 biçiminde olmalıdır.");

    /// <summary>Boş telefonu null olarak saklar.</summary>
    public static string? Normalize(string? phone) => string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
}
