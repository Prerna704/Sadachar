using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using Sadachar.Core.Entities;
using Sadachar.Core.Enums;
using Sadachar.Infrastructure.Data;
using Sadachar.Web.ViewModels;
using Sadachar.Web.Services;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Sadachar.Web.Controllers;

[Route("[controller]/[action]")]
[AutoValidateAntiforgeryToken]
public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ApplicationDbContext _db;
    private readonly IAntiforgery _antiforgery;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext db,
        IAntiforgery antiforgery,
        IWebHostEnvironment environment,
        ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _db = db;
        _antiforgery = antiforgery;
        _environment = environment;
        _logger = logger;
    }

    [AllowAnonymous]
    [HttpGet("/api/account/csrf")]
    public IActionResult CsrfToken()
    {
        var tokens = _antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new { RequestToken = tokens.RequestToken });
    }

    [Authorize]
    [HttpGet("/api/account/me")]
    public async Task<IActionResult> CurrentUser()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive)
        {
            return Unauthorized();
        }

        return Ok(new
        {
            user.FullName,
            user.Email,
            Role = user.Role.ToString(),
            Disability = user.Disability.ToString()
        });
    }

    [Authorize]
    [HttpPut("/api/account/me")]
    public async Task<IActionResult> UpdateCurrentUser([FromBody] ProfileUpdateRequest request)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Trim().Length > 150) return BadRequest(new { message = "Enter a name up to 150 characters." });
        user.FullName = request.FullName.Trim();
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded) return BadRequest(result.Errors.Select(e => e.Description));
        await _signInManager.RefreshSignInAsync(user);
        return Ok(new { user.FullName, user.Email });
    }

    public record ProfileUpdateRequest(string FullName);

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return Redirect("/Dashboard");
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is null || !user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(
            user,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return Redirect("/Dashboard");
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Too many unsuccessful attempts. Please wait a few minutes before trying again.");
            return View(model);
        }

        ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
        return View(model);
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return Redirect("/Dashboard");
        }

        return View(new StudentRegistrationViewModel());
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult ForgotPassword(string? email = null) => View(new ForgotPasswordViewModel { Email = email ?? string.Empty });

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is not null && user.IsActive)
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var link = Url.Action(nameof(ResetPassword), "Account", new { email = user.Email, token }, Request.Scheme);
            if (_environment.IsDevelopment()) TempData["PasswordResetLink"] = link;
            else _logger.LogInformation("Password reset requested for an existing account. Configure an email provider to deliver the reset link.");
        }

        TempData["PasswordResetRequested"] = "If an active account matches that email, password reset instructions have been sent.";
        return RedirectToAction(nameof(ForgotPassword));
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult ResetPassword(string? email, string? token)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
        {
            TempData["PasswordResetError"] = "That password reset link is invalid or incomplete.";
            return RedirectToAction(nameof(ForgotPassword));
        }

        return View(new ResetPasswordViewModel { Email = email, Token = token });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user is null || !user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "This reset link is invalid or has expired.");
            return View(model);
        }

        var result = await _userManager.ResetPasswordAsync(user, model.Token, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(nameof(model.Password), error.Description);
            return View(model);
        }

        TempData["AuthMessage"] = "Your password has been reset. Sign in with your new password.";
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Register(StudentRegistrationViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
            Role = model.Role switch
            {
                RegistrationRole.Student => UserRole.Student,
                RegistrationRole.Parent => UserRole.Parent,
                RegistrationRole.Teacher => UserRole.Teacher,
                _ => throw new InvalidOperationException("Unsupported registration role.")
            },
            Disability = DisabilityType.None,
            CreatedAtUtc = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(
                    error.Code == "DuplicateEmail" || error.Code == "DuplicateUserName"
                        ? nameof(model.Email)
                        : nameof(model.Password),
                    error.Description);
            }

            return View(model);
        }

        await _signInManager.SignInAsync(user, isPersistent: true);
        return Redirect("/Dashboard");
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile(CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive)
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction(nameof(Login));
        }

        return await RenderProfileAsync(user, ct: ct);
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> UpdateProfile(
        [Bind(Prefix = "Edit")] ProfileEditInput input,
        CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();

        input.FullName = input.FullName?.Trim() ?? string.Empty;
        if (input.FullName.Length < 2)
        {
            ModelState.AddModelError("Edit.FullName", "Enter a name with at least 2 characters.");
        }

        if (!ModelState.IsValid)
        {
            return await RenderProfileAsync(user, input, openEditPanel: true, ct: ct);
        }

        user.FullName = input.FullName;
        if (user.Role == UserRole.Student)
        {
            user.StudentCategory = input.StudentCategory;
        }
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return await RenderProfileAsync(user, input, openEditPanel: true, ct: ct);
        }

        await _signInManager.RefreshSignInAsync(user);
        TempData["ProfileMessage"] = "Your profile has been updated.";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpPost]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<IActionResult> UploadProfilePhoto(IFormFile photo, CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();
        if (photo is null || photo.Length == 0)
        {
            TempData["ProfileMessage"] = "Choose a photo to upload.";
            return RedirectToAction(nameof(Profile));
        }

        var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp" };
        var extension = Path.GetExtension(photo.FileName);
        if (!allowedExtensions.Contains(extension) || photo.Length > 5 * 1024 * 1024)
        {
            TempData["ProfileMessage"] = "Upload a JPG, PNG, or WebP photo no larger than 5 MB.";
            return RedirectToAction(nameof(Profile));
        }

        var uploadDirectory = Path.Combine(_environment.WebRootPath, "uploads", "profiles");
        Directory.CreateDirectory(uploadDirectory);
        var fileName = $"{user.Id}{extension.ToLowerInvariant()}";
        var filePath = Path.Combine(uploadDirectory, fileName);
        await using (var stream = System.IO.File.Create(filePath))
        {
            await photo.CopyToAsync(stream, ct);
        }

        user.ProfilePhotoUrl = $"/uploads/profiles/{fileName}";
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            TempData["ProfileMessage"] = "The photo could not be saved.";
            return RedirectToAction(nameof(Profile));
        }

        await _signInManager.RefreshSignInAsync(user);
        TempData["ProfileMessage"] = "Your profile photo has been uploaded.";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize(Roles = "Student")]
    [HttpGet]
    public async Task<IActionResult> DownloadStudentId(CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();

        var studentId = BuildStudentId(user.Id);
        QuestPDF.Settings.License = LicenseType.Community;
        var pdf = Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A6.Landscape());
                page.Margin(24);
                page.PageColor(Colors.White);
                page.Content().Border(2).BorderColor("#6F5CB3").Padding(18).Column(column =>
                {
                    column.Spacing(8);
                    column.Item().Text("SADAACHAR").FontSize(16).Bold().FontColor("#59459A");
                    column.Item().Text("STUDENT IDENTITY CARD").FontSize(10).Bold().FontColor("#625C76");
                    column.Item().PaddingTop(10).Text(user.FullName).FontSize(20).Bold();
                    column.Item().Text(text =>
                    {
                        text.Span("Student ID: ").SemiBold();
                        text.Span(studentId);
                    });
                    column.Item().Text(text =>
                    {
                        text.Span("Email: ").SemiBold();
                        text.Span(user.Email ?? "");
                    });
                    column.Item().Text(text =>
                    {
                        text.Span("Category: ").SemiBold();
                        text.Span(user.StudentCategory);
                    });
                    column.Item().PaddingTop(8).Text("Education Without Barriers").FontSize(9).FontColor("#625C76");
                });
            });
        }).GeneratePdf();

        return File(pdf, "application/pdf", $"Sadachar-Student-ID-{studentId}.pdf");
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> ChangePassword(
        [Bind(Prefix = "Password")] ChangePasswordInput input,
        CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();

        if (!ModelState.IsValid)
        {
            return await RenderProfileAsync(user, password: input, ct: ct);
        }

        var result = await _userManager.ChangePasswordAsync(user, input.CurrentPassword, input.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                var key = error.Code == "PasswordMismatch" ? "Password.CurrentPassword" : "Password.NewPassword";
                ModelState.AddModelError(key, error.Description);
            }

            return await RenderProfileAsync(user, password: input, ct: ct);
        }

        await _signInManager.RefreshSignInAsync(user);
        TempData["ProfileMessage"] = "Your password has been changed.";
        return Redirect("/Account/Profile#security");
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> SavePreferences(
        [Bind(Prefix = "Preferences")] ProfilePreferencesInput input,
        CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();

        if (!ModelState.IsValid)
        {
            return await RenderProfileAsync(user, preferences: input, ct: ct);
        }

        var saved = await _db.AccessibilityPreferences
            .SingleOrDefaultAsync(preference => preference.UserId == user.Id, ct);
        if (saved is null)
        {
            saved = new AccessibilityPreference { UserId = user.Id };
            _db.AccessibilityPreferences.Add(saved);
        }

        saved.FontSize = input.FontSize;
        saved.FontFamily = input.FontFamily;
        saved.Theme = input.Theme;
        saved.LineSpacing = input.LineSpacing;
        saved.ReduceMotion = input.ReduceMotion;
        saved.UnderlineLinks = input.UnderlineLinks;
        saved.ReadAloud = input.ReadAloud;
        saved.LargeTargets = input.LargeTargets;
        saved.VisualAlerts = input.VisualAlerts;
        saved.SimpleLanguage = input.SimpleLanguage;
        saved.VoiceControl = input.VoiceControl;
        saved.EmailNotifications = input.EmailNotifications;
        saved.LearningReminders = input.LearningReminders;
        saved.GrievanceUpdates = input.GrievanceUpdates;
        await _db.SaveChangesAsync(ct);

        Response.Cookies.Append("Sadachar.Theme", input.Theme == "paper" ? "light" : input.Theme, new CookieOptions
        {
            MaxAge = TimeSpan.FromDays(365),
            Path = "/",
            SameSite = SameSiteMode.Lax,
            Secure = Request.IsHttps,
            IsEssential = true
        });
        TempData["ProfileMessage"] = "Your preferences have been saved.";
        return RedirectToAction(nameof(Profile));
    }

    private static string BuildStudentId(string userId)
    {
        var suffix = userId.Replace("-", "", StringComparison.Ordinal).ToUpperInvariant();
        return $"SDC-{(suffix.Length > 8 ? suffix[^8..] : suffix)}";
    }

    private async Task<IActionResult> RenderProfileAsync(
        ApplicationUser user,
        ProfileEditInput? edit = null,
        ChangePasswordInput? password = null,
        ProfilePreferencesInput? preferences = null,
        bool openEditPanel = false,
        CancellationToken ct = default)
    {
        var saved = await _db.AccessibilityPreferences.AsNoTracking()
            .SingleOrDefaultAsync(item => item.UserId == user.Id, ct);
        var enrolledCourseCount = await _db.Enrollments.CountAsync(
            enrollment => enrollment.UserId == user.Id, ct);
        var earnedCertificateCount = await _db.CourseCertificates.CountAsync(
            certificate => certificate.UserId == user.Id, ct);
        var enrolledCourseIds = await _db.Enrollments.AsNoTracking()
            .Where(enrollment => enrollment.UserId == user.Id)
            .Select(enrollment => enrollment.CourseId)
            .ToArrayAsync(ct);
        var completedCourseCount = 0;
        if (enrolledCourseIds.Length > 0)
        {
            var courseLessonCounts = await _db.Lessons.AsNoTracking()
                .Where(lesson => enrolledCourseIds.Contains(lesson.CourseId))
                .GroupBy(lesson => lesson.CourseId)
                .Select(group => new { CourseId = group.Key, Count = group.Count() })
                .ToListAsync(ct);
            var completedLessonRows = await _db.LearningActivities.AsNoTracking()
                .Where(activity => activity.UserId == user.Id && activity.IsCompleted &&
                    activity.LessonId.HasValue)
                .Select(activity => activity.LessonId!.Value)
                .ToListAsync(ct);
            var lessonCourseIds = await _db.Lessons.AsNoTracking()
                .Where(lesson => completedLessonRows.Contains(lesson.Id))
                .Select(lesson => new { lesson.Id, lesson.CourseId })
                .ToListAsync(ct);
            completedCourseCount = courseLessonCounts.Count(course =>
                course.Count > 0 &&
                lessonCourseIds.Count(row => row.CourseId == course.CourseId &&
                    completedLessonRows.Contains(row.Id)) == course.Count);
        }
        var theme = saved?.Theme switch
        {
            "dark" => "dark",
            "high-contrast" => "high-contrast",
            _ => "light"
        };
        ViewData["Title"] = "Profile";
        ViewData["DashboardRole"] = user.Role.ToString();
        ViewData["DashboardName"] = user.FullName;
        ViewData["DashboardTheme"] = theme;

        return View("Profile", new ProfilePageViewModel
        {
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            Role = user.Role.ToString(),
            UserId = user.Id,
            StudentId = BuildStudentId(user.Id),
            ProfilePhotoUrl = user.ProfilePhotoUrl,
            StudentCategory = user.StudentCategory,
            EnrolledCourseCount = enrolledCourseCount,
            CompletedCourseCount = completedCourseCount,
            EarnedCertificateCount = earnedCertificateCount,
            CreatedAtUtc = user.CreatedAtUtc,
            EmailConfirmed = user.EmailConfirmed,
            TwoFactorEnabled = user.TwoFactorEnabled,
            Edit = edit ?? new ProfileEditInput
            {
                FullName = user.FullName,
                StudentCategory = user.StudentCategory
            },
            Password = password ?? new ChangePasswordInput(),
            Preferences = preferences ?? new ProfilePreferencesInput
            {
                FontSize = saved?.FontSize ?? 100,
                FontFamily = saved?.FontFamily ?? "default",
                Theme = saved?.Theme ?? "light",
                LineSpacing = saved?.LineSpacing ?? 1.6m,
                ReduceMotion = saved?.ReduceMotion ?? false,
                UnderlineLinks = saved?.UnderlineLinks ?? false,
                ReadAloud = saved?.ReadAloud ?? true,
                LargeTargets = saved?.LargeTargets ?? false,
                VisualAlerts = saved?.VisualAlerts ?? false,
                SimpleLanguage = saved?.SimpleLanguage ?? false,
                VoiceControl = saved?.VoiceControl ?? false,
                EmailNotifications = saved?.EmailNotifications ?? true,
                LearningReminders = saved?.LearningReminders ?? true,
                GrievanceUpdates = saved?.GrievanceUpdates ?? true
            },
            OpenEditPanel = openEditPanel
        });
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return Redirect("~/");
    }
}
