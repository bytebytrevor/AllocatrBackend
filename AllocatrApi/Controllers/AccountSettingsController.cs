using System.Text;
using AllocatrApi.Data;
using AllocatrApi.Dtos.Settings;
using AllocatrApi.Models;
using AllocatrApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace AllocatrApi.Controllers;

[ApiController, Authorize]
[Route("api/account/settings")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(16384)]
public sealed class AccountSettingsController(
    UserManager<AllocatrUser> users,
    SignInManager<AllocatrUser> signIn,
    AllocatrDbContext db,
    AccountSecurityEmailSender email,
    ILogger<AccountSettingsController> logger
) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        var visibility = await db.AllocatProfiles.AsNoTracking()
            .Where(p => p.AllocatrUserId == user.Id)
            .Select(p => (bool?)p.IsVisible).SingleOrDefaultAsync(ct);
        return Ok(new
        {
            userId = user.Id,
            email = user.Email,
            emailConfirmed = user.EmailConfirmed,
            isAllocat = user.IsAllocat,
            isProfileVisible = user.IsAllocat ? visibility : null,
            notifications = Preferences(user),
        });
    }

    [HttpPut("notifications")]
    public async Task<IActionResult> SaveNotifications(NotificationPreferencesDto request)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        user.EmailProjectInvitations = request.EmailProjectInvitations!.Value;
        user.EmailInvitationResponses = request.EmailInvitationResponses!.Value;
        user.EmailProjectChanges = request.EmailProjectChanges!.Value;
        var result = await users.UpdateAsync(user);
        return result.Succeeded ? Ok(Preferences(user)) : IdentityFailure(result);
    }

    [HttpPost("password")]
    [EnableRateLimiting("auth-attempts")]
    public async Task<IActionResult> ChangePassword(ChangePasswordDto request)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        if (!await CheckPasswordAsync(user, request.CurrentPassword)) return IncorrectPassword();
        if (request.CurrentPassword == request.NewPassword)
            return BadRequest(new { message = "Choose a password different from your current password." });
        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded) return IdentityFailure(result);
        await signIn.RefreshSignInAsync(user);
        await NotifyAsync(user.Email!, user.FullName, passwordChanged: true);
        return Ok(new { message = "Your password has been changed." });
    }

    [HttpPost("email")]
    [EnableRateLimiting("verification-email")]
    public async Task<IActionResult> RequestEmailChange(RequestEmailChangeDto request)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        if (!await CheckPasswordAsync(user, request.CurrentPassword)) return IncorrectPassword();
        var address = request.NewEmail.Trim();
        if (string.Equals(user.Email, address, StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Enter a different email address." });
        var existing = await users.FindByEmailAsync(address);
        if (existing is not null)
            return BadRequest(new { message = "That email address cannot be used. Try a different address." });
        try
        {
            await email.SendEmailChangeAsync(user, address);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Email change confirmation could not be sent for user {UserId}", user.Id);
            return StatusCode(503, new { message = "The confirmation email could not be sent. Your current email has not changed." });
        }
        return Ok(new { message = "Check your new inbox to confirm the change.", retryAfterSeconds = 60 });
    }

    [HttpPost("email/confirm")]
    [EnableRateLimiting("auth-attempts")]
    public async Task<IActionResult> ConfirmEmailChange(ConfirmEmailChangeDto request)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        if (request.UserId != user.Id)
            return StatusCode(403, new { message = "Sign in to the account that requested this email change." });
        var address = request.NewEmail.Trim();
        string token;
        try { token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token)); }
        catch (Exception ex) when (ex is FormatException or ArgumentException) { return InvalidLink(); }
        var oldAddress = user.Email!;
        var existing = await users.FindByEmailAsync(address);
        if (existing is not null && existing.Id != user.Id)
            return BadRequest(new { message = "That email address cannot be used. Request a new change in Settings." });
        // Identity's email and username updates must succeed together: login uses email.
        await using var transaction = await db.Database.BeginTransactionAsync();
        var result = await users.ChangeEmailAsync(user, address, token);
        if (!result.Succeeded) return InvalidLink();
        result = await users.SetUserNameAsync(user, address);
        if (!result.Succeeded) return IdentityFailure(result);
        await transaction.CommitAsync();
        await signIn.RefreshSignInAsync(user);
        await NotifyAsync(oldAddress, user.FullName, passwordChanged: false);
        return Ok(new { message = "Your email address has been changed and verified." });
    }

    private async Task<bool> CheckPasswordAsync(AllocatrUser user, string password) =>
        (await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true)).Succeeded;

    private async Task NotifyAsync(string address, string name, bool passwordChanged)
    {
        try { await email.SendNoticeAsync(address, name, passwordChanged); }
        catch (Exception ex) { logger.LogError(ex, "Account security notice delivery failed"); }
    }

    private static object Preferences(AllocatrUser user) => new
    {
        user.EmailProjectInvitations,
        user.EmailInvitationResponses,
        user.EmailProjectChanges,
    };

    private BadRequestObjectResult IncorrectPassword() =>
        BadRequest(new { message = "Your current password is incorrect, or your account is temporarily locked. Try again shortly." });

    private BadRequestObjectResult InvalidLink() =>
        BadRequest(new { message = "This email change link is invalid or has expired. Request a new one in Settings." });

    private BadRequestObjectResult IdentityFailure(IdentityResult result) =>
        BadRequest(new { message = string.Join(" ", result.Errors.Select(e => e.Description)) });
}
