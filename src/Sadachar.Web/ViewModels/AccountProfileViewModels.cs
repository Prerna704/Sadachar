using System.ComponentModel.DataAnnotations;
using Sadachar.Core.Enums;

namespace Sadachar.Web.ViewModels;

public sealed class ProfilePageViewModel
{
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public DisabilityType Disability { get; init; } = DisabilityType.None;
    public string UserId { get; init; } = string.Empty;
    public string StudentId { get; init; } = string.Empty;
    public string? ProfilePhotoUrl { get; init; }
    public string StudentCategory { get; init; } = "A";
    public int EnrolledCourseCount { get; init; }
    public int CompletedCourseCount { get; init; }
    public int EarnedCertificateCount { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public bool EmailConfirmed { get; init; }
    public bool TwoFactorEnabled { get; init; }
    public ProfileEditInput Edit { get; init; } = new();
    public ChangePasswordInput Password { get; init; } = new();
    public ProfilePreferencesInput Preferences { get; init; } = new();
    public bool OpenEditPanel { get; init; }
}

public sealed class ProfileEditInput
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [StringLength(30)]
    [RegularExpression(@"^[+\d\s().-]*$", ErrorMessage = "Enter a valid phone number.")]
    public string? PhoneNumber { get; set; }

    public DisabilityType Disability { get; set; } = DisabilityType.None;

    [RegularExpression("^[ABC]$", ErrorMessage = "Select category A, B, or C.")]
    public string StudentCategory { get; set; } = "A";
}

public sealed class ChangePasswordInput
{
    [Required]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 8)]
    [RegularExpression(@".*\d.*", ErrorMessage = "Your new password must include at least one number.")]
    public string NewPassword { get; set; } = string.Empty;

    [Required]
    [Compare(nameof(NewPassword), ErrorMessage = "The new passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed class ProfilePreferencesInput
{
    [Range(80, 200)]
    public int FontSize { get; set; } = 100;

    [Required]
    [RegularExpression("^(default|dyslexia|mono)$")]
    public string FontFamily { get; set; } = "default";

    [Required]
    [RegularExpression("^(paper|light|dark|high-contrast)$")]
    public string Theme { get; set; } = "light";

    [Range(typeof(decimal), "1", "3")]
    public decimal LineSpacing { get; set; } = 1.6m;

    public bool ReduceMotion { get; set; }
    public bool UnderlineLinks { get; set; }
    public bool ReadAloud { get; set; } = true;
    public bool LargeTargets { get; set; }
    public bool VisualAlerts { get; set; }
    public bool SimpleLanguage { get; set; }
    public bool VoiceControl { get; set; }
    public bool EmailNotifications { get; set; } = true;
    public bool LearningReminders { get; set; } = true;
    public bool GrievanceUpdates { get; set; } = true;
}
