using System.ComponentModel.DataAnnotations;

namespace AllocatrApi.Dtos.Settings;

public sealed class NotificationPreferencesDto
{
    [Required]
    public bool? EmailProjectInvitations { get; set; }
    [Required]
    public bool? EmailInvitationResponses { get; set; }
    [Required]
    public bool? EmailProjectChanges { get; set; }
}

public sealed class ChangePasswordDto
{
    [Required, StringLength(128)]
    public string CurrentPassword { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 8)]
    public string NewPassword { get; set; } = "";
}

public sealed class RequestEmailChangeDto
{
    [Required, EmailAddress, StringLength(254)]
    public string NewEmail { get; set; } = "";
    [Required, StringLength(128)]
    public string CurrentPassword { get; set; } = "";
}

public sealed class ConfirmEmailChangeDto
{
    public Guid UserId { get; set; }
    [Required, EmailAddress, StringLength(254)]
    public string NewEmail { get; set; } = "";
    [Required, StringLength(4096)]
    public string Token { get; set; } = "";
}
