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
    public async Task<IActionResult> CurrentUser(CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive)
        {
            return Unauthorized();
        }

        return Ok(await BuildCurrentUserPayloadAsync(user, ct));
    }

    [Authorize]
    [HttpPut("/api/account/me")]
    public async Task<IActionResult> UpdateCurrentUser([FromBody] ProfileUpdateRequest request, CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Trim().Length < 2 || request.FullName.Trim().Length > 150)
            return BadRequest(new { message = "Enter a full name between 2 and 150 characters." });

        user.FullName = request.FullName.Trim();

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var nextEmail = request.Email.Trim();
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(nextEmail))
                return BadRequest(new { message = "Enter a valid email address." });

            if (!string.Equals(nextEmail, user.Email, StringComparison.OrdinalIgnoreCase))
            {
                var existing = await _userManager.FindByEmailAsync(nextEmail);
                if (existing is not null && existing.Id != user.Id)
                    return Conflict(new { message = "That email address is already registered to another account." });

                var syncUserName = string.Equals(user.UserName, user.Email, StringComparison.OrdinalIgnoreCase);
                var emailResult = await _userManager.SetEmailAsync(user, nextEmail);
                if (!emailResult.Succeeded)
                    return BadRequest(new { message = emailResult.Errors.FirstOrDefault()?.Description ?? "Could not update email." });

                if (syncUserName)
                {
                    await _userManager.SetUserNameAsync(user, nextEmail);
                }
            }
        }

        if (request.PhoneNumber is not null)
        {
            var phone = request.PhoneNumber.Trim();
            if (phone.Length > 30 || (phone.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(phone, @"^[+\d\s().-]+$")))
                return BadRequest(new { message = "Enter a valid phone number up to 30 characters." });

            user.PhoneNumber = phone.Length == 0 ? null : phone;
        }

        if (request.Disability.HasValue && Enum.IsDefined(typeof(DisabilityType), request.Disability.Value))
        {
            user.Disability = request.Disability.Value;
        }

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded) return BadRequest(new { message = result.Errors.FirstOrDefault()?.Description ?? "Profile update failed." });
        await _signInManager.RefreshSignInAsync(user);
        return Ok(await BuildCurrentUserPayloadAsync(user, ct));
    }

    [Authorize]
    [HttpPost("/api/account/me/photo")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<IActionResult> UploadCurrentUserPhoto(IFormFile? photo, CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();

        var (success, message) = await SaveProfilePhotoAsync(user, photo, ct);
        if (!success) return BadRequest(new { message });

        return Ok(new { profilePhotoUrl = user.ProfilePhotoUrl, message });
    }

    [Authorize]
    [HttpDelete("/api/account/me/photo")]
    public async Task<IActionResult> DeleteCurrentUserPhoto()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();

        DeleteUserProfilePhotoFiles(user.Id);
        user.ProfilePhotoUrl = null;
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded) return BadRequest(new { message = "Profile photo could not be removed." });

        await _signInManager.RefreshSignInAsync(user);
        return Ok(new { profilePhotoUrl = (string?)null, message = "Profile photo removed." });
    }

    [Authorize]
    [HttpPost("/api/account/me/password")]
    public async Task<IActionResult> ChangeCurrentUserPassword([FromBody] ChangePasswordInput input)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();

        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault()
                ?? "Please fill in all password fields correctly.";
            return BadRequest(new { message = firstError });
        }

        var result = await _userManager.ChangePasswordAsync(user, input.CurrentPassword, input.NewPassword);
        if (!result.Succeeded)
        {
            return BadRequest(new { message = result.Errors.FirstOrDefault()?.Description ?? "Could not change password." });
        }

        await _signInManager.RefreshSignInAsync(user);
        return Ok(new { message = "Password updated successfully." });
    }

    public record ProfileUpdateRequest(
        string FullName,
        string? Email = null,
        string? PhoneNumber = null,
        string? StudentCategory = null,
        DisabilityType? Disability = null);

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

        var identifier = model.Email.Trim();
        var user = await _userManager.FindByEmailAsync(identifier)
            ?? await _userManager.FindByNameAsync(identifier);
        if (user is null)
        {
            _logger.LogWarning("Login failed: no account found for {Identifier}.", identifier);
            ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
            return View(model);
        }

        if (!user.IsActive)
        {
            _logger.LogWarning("Login failed: account {UserId} is inactive.", user.Id);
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
            _logger.LogInformation("User {UserId} signed in successfully.", user.Id);
            if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return Redirect("/Dashboard");
        }

        if (result.IsLockedOut)
        {
            _logger.LogWarning("Login failed: account {UserId} is locked out.", user.Id);
            ModelState.AddModelError(string.Empty, "Too many unsuccessful attempts. Please wait a few minutes before trying again.");
            return View(model);
        }

        _logger.LogWarning(
            "Login failed for {UserId}: invalid credentials (IsNotAllowed={IsNotAllowed}, RequiresTwoFactor={RequiresTwoFactor}).",
            user.Id,
            result.IsNotAllowed,
            result.RequiresTwoFactor);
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
    public async Task<IActionResult> Register(
        StudentRegistrationViewModel model,
        [FromServices] RoleManager<IdentityRole> roleManager)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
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

        var roleName = user.Role.ToString();
        if (!await roleManager.RoleExistsAsync(roleName))
        {
            await roleManager.CreateAsync(new IdentityRole(roleName));
        }
        await _userManager.AddToRoleAsync(user, roleName);

        if (!await _db.AccessibilityPreferences.AnyAsync(p => p.UserId == user.Id))
        {
            _db.AccessibilityPreferences.Add(new AccessibilityPreference
            {
                UserId = user.Id,
                FontSize = 100,
                FontFamily = "default",
                Theme = "light",
                LineSpacing = 1.6m,
                ReadAloud = true
            });
            await _db.SaveChangesAsync();
        }

        _logger.LogInformation("Registered new user {UserId} ({Email}) with role {Role}.", user.Id, user.Email, roleName);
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
        input.Email = input.Email?.Trim() ?? string.Empty;
        input.PhoneNumber = input.PhoneNumber?.Trim();

        if (input.FullName.Length < 2)
        {
            ModelState.AddModelError("Edit.FullName", "Enter a name with at least 2 characters.");
        }

        if (!string.Equals(input.Email, user.Email, StringComparison.OrdinalIgnoreCase))
        {
            var existing = await _userManager.FindByEmailAsync(input.Email);
            if (existing is not null && existing.Id != user.Id)
            {
                ModelState.AddModelError("Edit.Email", "That email address is already in use.");
            }
        }

        if (!ModelState.IsValid)
        {
            return await RenderProfileAsync(user, input, openEditPanel: true, ct: ct);
        }

        user.FullName = input.FullName;
        user.PhoneNumber = string.IsNullOrWhiteSpace(input.PhoneNumber) ? null : input.PhoneNumber;
        if (Enum.IsDefined(typeof(DisabilityType), input.Disability))
        {
            user.Disability = input.Disability;
        }

        if (!string.Equals(input.Email, user.Email, StringComparison.OrdinalIgnoreCase))
        {
            var syncUserName = string.Equals(user.UserName, user.Email, StringComparison.OrdinalIgnoreCase);
            var emailResult = await _userManager.SetEmailAsync(user, input.Email);
            if (!emailResult.Succeeded)
            {
                foreach (var error in emailResult.Errors) ModelState.AddModelError("Edit.Email", error.Description);
                return await RenderProfileAsync(user, input, openEditPanel: true, ct: ct);
            }

            if (syncUserName)
            {
                await _userManager.SetUserNameAsync(user, input.Email);
            }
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
    public async Task<IActionResult> UploadProfilePhoto(IFormFile? photo, CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();

        var (_, message) = await SaveProfilePhotoAsync(user, photo, ct);
        TempData["ProfileMessage"] = message;
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> RemoveProfilePhoto()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();

        DeleteUserProfilePhotoFiles(user.Id);
        user.ProfilePhotoUrl = null;
        var result = await _userManager.UpdateAsync(user);
        if (result.Succeeded)
        {
            await _signInManager.RefreshSignInAsync(user);
            TempData["ProfileMessage"] = "Your profile photo has been removed.";
        }
        else
        {
            TempData["ProfileMessage"] = "The photo could not be removed.";
        }

        return RedirectToAction(nameof(Profile));
    }

    [Authorize(Roles = "Student")]
    [HttpGet]
    public async Task<IActionResult> DownloadStudentId(CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Unauthorized();

        var studentId = BuildStudentId(user.Id);
        var enrolledCount = await _db.Enrollments.CountAsync(e => e.UserId == user.Id, ct);
        var certCount = await _db.CourseCertificates.CountAsync(c => c.UserId == user.Id, ct);

        var logoPath = Path.Combine(_environment.WebRootPath, "images", "logo.jpg");
        var hasLogo = System.IO.File.Exists(logoPath);

        string? photoPath = null;
        if (!string.IsNullOrWhiteSpace(user.ProfilePhotoUrl) &&
            user.ProfilePhotoUrl.StartsWith("/uploads/profiles/", StringComparison.OrdinalIgnoreCase))
        {
            var candidate = Path.Combine(
                _environment.WebRootPath,
                user.ProfilePhotoUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            var ext = Path.GetExtension(candidate);
            if (System.IO.File.Exists(candidate) &&
                (ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
                 ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                 ext.Equals(".png", StringComparison.OrdinalIgnoreCase)))
            {
                photoPath = candidate;
            }
        }

        var initials = string.Join("", user.FullName
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2)
            .Select(part => part[..1].ToUpperInvariant()));
        if (string.IsNullOrWhiteSpace(initials)) initials = "SD";

        QuestPDF.Settings.License = LicenseType.Community;
        var pdf = Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A6.Landscape());
                page.Margin(14);
                page.PageColor("#F4F1FF");

                page.Content().Border(1.5f).BorderColor("#5B47B8").Background("#FFFFFF").Column(root =>
                {
                    // Rich Indigo Header Band
                    root.Item().Background("#2E2170").PaddingHorizontal(14).PaddingVertical(9).Row(header =>
                    {
                        if (hasLogo)
                        {
                            header.ConstantItem(34).Height(34).Background("#FFFFFF").Padding(2).AlignMiddle().AlignCenter()
                                .Image(logoPath).FitArea();
                            header.ConstantItem(8);
                        }

                        header.RelativeItem().Column(brand =>
                        {
                            brand.Item().Text("SADAACHAR").FontSize(13).Bold().FontColor("#FFFFFF");
                            brand.Item().Text("Education Without Barriers.").FontSize(7.5f).FontColor("#D8D0FF");
                        });

                        header.AutoItem().AlignMiddle().Background("#F2B705").PaddingHorizontal(8).PaddingVertical(4)
                            .Text("DIGITAL STUDENT ID").FontSize(7.5f).Bold().FontColor("#1D1542");
                    });

                    // Gold Accent Bar
                    root.Item().Height(2.5f).Background("#F2B705");

                    // Main Card Body
                    root.Item().Padding(12).Row(body =>
                    {
                        // Left Portrait + Category Column
                        body.ConstantItem(82).Column(left =>
                        {
                            left.Spacing(6);
                            if (photoPath is not null)
                            {
                                left.Item().Height(86).Border(1.5f).BorderColor("#6F5CB3").Background("#F6F4FF")
                                    .AlignCenter().AlignMiddle().Image(photoPath).FitArea();
                            }
                            else
                            {
                                left.Item().Height(86).Border(1.5f).BorderColor("#6F5CB3").Background("#ECE7FF")
                                    .AlignCenter().AlignMiddle()
                                    .Text(initials).FontSize(24).Bold().FontColor("#3A2A82");
                            }

                            left.Item().Background("#EDE9FE").Border(1).BorderColor("#C7BAFA").PaddingVertical(3).PaddingHorizontal(6)
                                .AlignCenter().Text($"CATEGORY {user.StudentCategory}").FontSize(7.5f).Bold().FontColor("#3A2A82");
                        });

                        body.ConstantItem(12);

                        // Right Identity & Academic Details
                        body.RelativeItem().Column(info =>
                        {
                            info.Spacing(4);
                            info.Item().Text(user.FullName).FontSize(15).Bold().FontColor("#17142B");
                            info.Item().Text($"Verified Inclusive Learner · Member since {user.CreatedAtUtc.ToLocalTime():MMM yyyy}")
                                .FontSize(7.5f).SemiBold().FontColor("#157347");

                            info.Item().PaddingVertical(3).LineHorizontal(0.8f).LineColor("#E6E1F7");

                            void AddField(string label, string value)
                            {
                                info.Item().Row(r =>
                                {
                                    r.ConstantItem(78).Text(label).FontSize(8).SemiBold().FontColor("#625C76");
                                    r.RelativeItem().Text(value).FontSize(8.5f).Bold().FontColor("#1D1A31");
                                });
                            }

                            AddField("Student ID", studentId);
                            AddField("Email", user.Email ?? "—");
                            if (!string.IsNullOrWhiteSpace(user.PhoneNumber))
                                AddField("Phone", user.PhoneNumber);
                            AddField("Accommodation", user.Disability.ToString());
                            AddField("Academic Record", $"{enrolledCount} Course{(enrolledCount == 1 ? "" : "s")} · {certCount} Certificate{(certCount == 1 ? "" : "s")}");
                        });
                    });

                    // Footer Security & Compliance Strip
                    root.Item().ExtendVertical().AlignBottom().Background("#F2EFFC").BorderTop(0.8f).BorderColor("#DDD6F6")
                        .PaddingHorizontal(14).PaddingVertical(6).Row(footer =>
                        {
                            footer.RelativeItem().Text("RPwD Act 2016 · WCAG 2.2 AA · DPDP Act 2023")
                                .FontSize(6.5f).FontColor("#5E567B");
                            footer.AutoItem().Text($"REF: {studentId} · AUTHORIZED CARD")
                                .FontSize(6.5f).Bold().FontColor("#3A2A82");
                        });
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

    private void DeleteUserProfilePhotoFiles(string userId)
    {
        var uploadDirectory = Path.Combine(_environment.WebRootPath, "uploads", "profiles");
        if (!Directory.Exists(uploadDirectory)) return;

        foreach (var existingFile in Directory.GetFiles(uploadDirectory, $"{userId}*"))
        {
            try { System.IO.File.Delete(existingFile); } catch { }
        }
    }

    private async Task<(bool Success, string Message)> SaveProfilePhotoAsync(
        ApplicationUser user,
        IFormFile? photo,
        CancellationToken ct)
    {
        if (photo is null || photo.Length == 0)
            return (false, "Choose a photo to upload.");

        var allowedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp" };
        var extension = Path.GetExtension(photo.FileName);
        if (!allowedExtensions.Contains(extension) || photo.Length > 5 * 1024 * 1024)
            return (false, "Upload a JPG, PNG, or WebP photo no larger than 5 MB.");

        var uploadDirectory = Path.Combine(_environment.WebRootPath, "uploads", "profiles");
        Directory.CreateDirectory(uploadDirectory);
        DeleteUserProfilePhotoFiles(user.Id);

        var fileName = $"{user.Id}-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}{extension.ToLowerInvariant()}";
        var filePath = Path.Combine(uploadDirectory, fileName);
        await using (var stream = System.IO.File.Create(filePath))
        {
            await photo.CopyToAsync(stream, ct);
        }

        user.ProfilePhotoUrl = $"/uploads/profiles/{fileName}";
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return (false, "The photo could not be saved.");

        await _signInManager.RefreshSignInAsync(user);
        return (true, "Your profile photo has been updated.");
    }

    private async Task<object> BuildCurrentUserPayloadAsync(ApplicationUser user, CancellationToken ct)
    {
        var enrolledCourseCount = await _db.Enrollments.CountAsync(e => e.UserId == user.Id, ct);
        var earnedCertificateCount = await _db.CourseCertificates.CountAsync(c => c.UserId == user.Id, ct);
        var completedLessonsCount = await _db.LearningActivities
            .Where(a => a.UserId == user.Id && a.IsCompleted && a.LessonId.HasValue)
            .Select(a => a.LessonId!.Value)
            .Distinct()
            .CountAsync(ct);

        return new
        {
            user.Id,
            user.FullName,
            user.Email,
            PhoneNumber = user.PhoneNumber ?? string.Empty,
            Role = user.Role.ToString(),
            Disability = user.Disability.ToString(),
            DisabilityValue = (int)user.Disability,
            user.StudentCategory,
            StudentId = BuildStudentId(user.Id),
            user.ProfilePhotoUrl,
            user.CreatedAtUtc,
            user.EmailConfirmed,
            user.TwoFactorEnabled,
            EnrolledCourseCount = enrolledCourseCount,
            CompletedLessonsCount = completedLessonsCount,
            EarnedCertificateCount = earnedCertificateCount
        };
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
            PhoneNumber = user.PhoneNumber ?? string.Empty,
            Role = user.Role.ToString(),
            Disability = user.Disability,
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
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber,
                Disability = user.Disability,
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
