using System.Security.Claims;
using FootballTrivia.Api.Contracts;
using FootballTrivia.Api.Filters;
using FootballTrivia.Infrastructure.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace FootballTrivia.Api.Controllers;

[ApiController]
[Route("auth")]
[ServiceFilter(typeof(ApiAntiforgeryFilter))]
public sealed class AuthController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    IAntiforgery antiforgery,
    IConfiguration configuration,
    ILogger<AuthController> logger) : ControllerBase
{
    [HttpGet("csrf")]
    [AllowAnonymous]
    public ActionResult<CsrfTokenResponse> CsrfToken()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new CsrfTokenResponse(tokens.RequestToken!));
    }

    [HttpGet("providers")]
    [AllowAnonymous]
    public ActionResult<AuthProvidersResponse> Providers() =>
        Ok(new AuthProvidersResponse(
            !string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientId"]) &&
            !string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientSecret"])));

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<AuthUserResponse>> Me()
    {
        var user = await users.GetUserAsync(User);
        return user is null ? Unauthorized() : Ok(ToResponse(user));
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthUserResponse>> Register(RegisterRequest request)
    {
        var displayName = request.DisplayName.Trim();
        var email = request.Email.Trim();
        if (displayName.Length is < 2 or > 80 || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email))
            return BadRequest(new { message = "Ad 2–80 simvol, e-poçt isə düzgün formatda olmalıdır." });

        var user = new ApplicationUser { UserName = email, Email = email, DisplayName = displayName };
        var result = await users.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            var errors = result.Errors.Select(error => error.Code switch
            {
                "DuplicateEmail" or "DuplicateUserName" => "Bu e-poçt artıq qeydiyyatdan keçib.",
                "PasswordTooShort" => "Şifrə ən azı 8 simvol olmalıdır.",
                "PasswordRequiresDigit" => "Şifrədə ən azı bir rəqəm olmalıdır.",
                "PasswordRequiresUpper" => "Şifrədə ən azı bir böyük hərf olmalıdır.",
                "PasswordRequiresLower" => "Şifrədə ən azı bir kiçik hərf olmalıdır.",
                "PasswordRequiresNonAlphanumeric" => "Şifrədə ən azı bir xüsusi simvol olmalıdır.",
                _ => error.Description
            }).ToArray();
            return BadRequest(new { message = string.Join(" ", errors) });
        }

        await signIn.SignInAsync(user, isPersistent: true);
        return Created("/auth/me", ToResponse(user));
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthUserResponse>> Login(LoginRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        var result = user is null
            ? Microsoft.AspNetCore.Identity.SignInResult.Failed
            : await signIn.PasswordSignInAsync(user, request.Password, isPersistent: true, lockoutOnFailure: true);
        if (!result.Succeeded)
            return Unauthorized(new { message = "E-poçt və ya şifrə yanlışdır, yaxud hesab müvəqqəti kilidlənib." });
        return Ok(ToResponse(user!));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    [HttpGet("google")]
    [AllowAnonymous]
    public IActionResult Google()
    {
        if (string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientId"]) ||
            string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientSecret"]))
            return Problem("Google girişi aktiv deyil. Serverdə Google OAuth mühit dəyişənlərini qurun.",
                statusCode: StatusCodes.Status503ServiceUnavailable);

        var frontend = configuration["Frontend:BaseUrl"] ?? "http://localhost:5173";
        var callback = $"/auth/google/complete?frontend={Uri.EscapeDataString(frontend)}";
        var properties = signIn.ConfigureExternalAuthenticationProperties("Google", callback);
        return Challenge(properties, "Google");
    }

    [HttpGet("google/complete")]
    [AllowAnonymous]
    public async Task<IActionResult> GoogleComplete([FromQuery] string? frontend)
    {
        var safeFrontend = configuration["Frontend:BaseUrl"] ?? "http://localhost:5173";
        if (!string.Equals(frontend, safeFrontend, StringComparison.Ordinal))
            return Redirect($"{safeFrontend}/?authError=google_failed");

        var info = await signIn.GetExternalLoginInfoAsync();
        var email = info?.Principal.FindFirstValue(ClaimTypes.Email);
        var verificationClaims = info?.Principal.Claims
            .Where(claim => claim.Type is "google_email_verified" or "google_verified_email")
            .Select(claim => claim.Value)
            .ToArray() ?? [];
        var verified = verificationClaims.Any(value =>
            bool.TryParse(value, out var isVerified) && isVerified ||
            string.Equals(value, "1", StringComparison.Ordinal));
        if (info is null)
        {
            logger.LogWarning("Google callback did not contain an external login ticket.");
            return Redirect($"{safeFrontend}/?authError=google_unverified");
        }
        if (string.IsNullOrWhiteSpace(email) || !verified)
        {
            logger.LogWarning("Google callback email check failed. HasEmail={HasEmail}; VerificationClaims={VerificationClaims}",
                !string.IsNullOrWhiteSpace(email), string.Join(",", verificationClaims));
            return Redirect($"{safeFrontend}/?authError=google_unverified");
        }

        var user = await users.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
        if (user is null)
        {
            user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                var displayName = info.Principal.FindFirstValue(ClaimTypes.Name)
                    ?? info.Principal.FindFirstValue("name")
                    ?? email.Split('@')[0];
                user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    DisplayName = displayName.Length <= 80 ? displayName : displayName[..80]
                };
                var created = await users.CreateAsync(user);
                if (!created.Succeeded)
                    return Redirect($"{safeFrontend}/?authError=google_failed");
            }
            else if (!user.EmailConfirmed)
            {
                user.EmailConfirmed = true;
                await users.UpdateAsync(user);
            }

            var linked = await users.AddLoginAsync(user, info);
            if (!linked.Succeeded)
                return Redirect($"{safeFrontend}/?authError=google_failed");
        }

        await signIn.SignInAsync(user, isPersistent: true);
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        return Redirect($"{safeFrontend}/?auth=success");
    }

    private static AuthUserResponse ToResponse(ApplicationUser user) =>
        new(user.Id, user.DisplayName, user.Email ?? string.Empty);
}
