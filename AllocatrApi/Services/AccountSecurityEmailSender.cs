using System.Net;
using System.Text;
using AllocatrApi.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace AllocatrApi.Services;

public sealed class AccountSecurityEmailSender(
    UserManager<AllocatrUser> users,
    IEmailService email,
    IConfiguration configuration
)
{
    public async Task SendEmailChangeAsync(AllocatrUser user, string newEmail)
    {
        var token = await users.GenerateChangeEmailTokenAsync(user, newEmail);
        var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        // Fragments are not sent in the frontend HTTP request or its referrer.
        var fragment = QueryHelpers.AddQueryString("", new Dictionary<string, string?>
        {
            ["userId"] = user.Id.ToString(),
            ["newEmail"] = newEmail,
            ["token"] = encoded,
        }).TrimStart('?');
        var url = FrontendOrigin().TrimEnd('/') + "/settings/confirm-email#" + fragment;
        var name = WebUtility.HtmlEncode(user.FullName);
        var html = $"""
            {EmailLayout.Eyebrow("Account security")}
            <h1 style="font-family:{EmailLayout.FontFamily};font-size:26px;line-height:35px;">Confirm your new email address</h1>
            <p>Hi {name},</p>
            <p>Confirm this address to use it for signing in and receiving Allocatr emails.</p>
            {EmailLayout.ActionLink("Confirm email change", url)}
            <p>Your current email address stays active until you confirm. Sign in to the account that requested this change before confirming.</p>
            <p>If you did not request this change, ignore this message.</p>
            {EmailLayout.FallbackLink(url)}
            """;
        await email.SendAsync(newEmail, "Confirm your new Allocatr email address", html,
            $"Hi {user.FullName},\n\nConfirm your new Allocatr email address:\n{url}\n\nSign in to the account that requested this change. Your current email stays active until you confirm. If you did not request this, ignore this message.");
    }

    // Security notices deliberately bypass optional project email preferences.
    public async Task SendNoticeAsync(string address, string name, bool passwordChanged)
    {
        var title = passwordChanged ? "Your password was changed" : "Your email address was changed";
        var html = $"""
            {EmailLayout.Eyebrow("Account security")}
            <h1 style="font-family:{EmailLayout.FontFamily};font-size:26px;line-height:35px;">{title}</h1>
            <p>Hi {WebUtility.HtmlEncode(name)},</p>
            <p>{title} on Allocatr.</p>
            <p>If this was not you, visit Allocatr and use the password recovery option immediately.</p>
            """;
        await email.SendAsync(address, title + " on Allocatr", html,
            $"Hi {name},\n\n{title} on Allocatr. If this was not you, visit Allocatr and use the password recovery option immediately.");
    }

    private string FrontendOrigin()
    {
        var configured = configuration["Frontend:BaseUrl"]
            ?? configuration["EmailVerification:FrontendBaseUrl"];
        if (!Uri.TryCreate(configured, UriKind.Absolute, out var origin)
            || origin.AbsolutePath != "/" || !string.IsNullOrEmpty(origin.Query)
            || !string.IsNullOrEmpty(origin.Fragment) || !string.IsNullOrEmpty(origin.UserInfo)
            || (origin.Scheme != Uri.UriSchemeHttps
                && !(origin.Scheme == Uri.UriSchemeHttp && origin.IsLoopback)))
            throw new InvalidOperationException("Configure Frontend:BaseUrl with the frontend HTTPS origin.");
        return origin.AbsoluteUri;
    }
}
