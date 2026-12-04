using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using Sadachar.Core.Entities;
using Sadachar.Core.Enums;
using Sadachar.Infrastructure.Data;
using Sadachar.Web.Services;
using Sadachar.Web.ViewModels;

namespace Sadachar.Web.Controllers;

[Authorize]
[Route("Dashboard")]
public class DashboardController(ApplicationDbContext db, NotificationService notifications) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        await SetDashboardThemeAsync(ct);

        if (User.IsInRole(nameof(UserRole.Student)))
            return View("Student", await BuildStudentDashboardAsync(UserId, ct));
        if (User.IsInRole(nameof(UserRole.Parent)))
            return View("Parent", await BuildParentDashboardAsync(UserId, ct));
        if (User.IsInRole(nameof(UserRole.Teacher)) || User.IsInRole(nameof(UserRole.Volunteer)))
            return View("Teacher", await BuildVolunteerDashboardAsync(UserId, ct));
        if (User.IsInRole(nameof(UserRole.Admin)))
            return View("Admin", await BuildAdminDashboardAsync(ct));

        return Redirect("/");
    }

    [Authorize(Roles = "Student")]
    [HttpGet("Lesson/{lessonId:guid}")]
    public async Task<IActionResult> Lesson(Guid lessonId, CancellationToken ct)
    {
        var lesson = await db.Lessons.AsNoTracking()
            .Where(item => item.Id == lessonId)
            .Select(item => new
            {
                item.Id,
                item.CourseId,
                item.Title,
                item.Content,
                item.LearningObjectives,
                item.DurationMinutes,
                item.VideoUrl,
                item.TranscriptUrl,
                CourseTitle = item.Course!.Title
            })
            .FirstOrDefaultAsync(ct);

        if (lesson is null) return NotFound();
        if (!await db.Enrollments.AnyAsync(enrollment => enrollment.UserId == UserId && enrollment.CourseId == lesson.CourseId, ct))
            return Forbid();

        var isCompleted = await db.LearningActivities.AnyAsync(activity =>
            activity.UserId == UserId && activity.LessonId == lessonId && activity.IsCompleted, ct);
        var lessons = await db.Lessons.AsNoTracking().Where(item => item.CourseId == lesson.CourseId)
            .OrderBy(item => item.Order).Select(item => new LessonOutlineItem(item.Id, item.Title,
                db.LearningActivities.Any(activity => activity.UserId == UserId && activity.LessonId == item.Id && activity.IsCompleted)))
            .ToListAsync(ct);
        var selectedIndex = lessons.FindIndex(item => item.Id == lessonId);
        var completedLessons = lessons.Count(item => item.IsCompleted);
        var resourceRows = await db.LearningResources.AsNoTracking().Where(item => item.IsPublished && item.CourseId == lesson.CourseId)
            .OrderBy(item => item.Title).Select(item => new { item.Title, item.Description, item.Type, item.FileUrl, item.FileName }).ToListAsync(ct);
        var resources = resourceRows.Select(item => new LessonResourceItem(item.Title, item.Description, item.Type,
            SafeContentUrl(item.FileUrl) ? item.FileUrl : null, item.FileName)).ToList();
        var quizzes = await db.Quizzes.AsNoTracking().Where(item => item.CourseId == lesson.CourseId && item.IsPublished)
            .OrderBy(item => item.Title).Select(item => new LessonQuizItem(item.Id, item.Title, item.Topic)).ToListAsync(ct);
        ViewData["DashboardName"] = await GetFullNameAsync(UserId, ct);
        await SetDashboardThemeAsync(ct);

        return View("Lesson", new LessonDetailsViewModel(
            lesson.CourseTitle,
            lesson.CourseId,
            lesson.Id,
            lesson.Title,
            lesson.Content,
            lesson.LearningObjectives,
            lesson.DurationMinutes,
            SafeContentUrl(lesson.VideoUrl) ? lesson.VideoUrl : null,
            SafeContentUrl(lesson.TranscriptUrl) ? lesson.TranscriptUrl : null,
            isCompleted,
            lessons.Count == 0 ? 0 : (int)Math.Round(100d * completedLessons / lessons.Count),
            completedLessons,
            lessons.Count,
            selectedIndex > 0 ? lessons[selectedIndex - 1].Id : null,
            selectedIndex >= 0 && selectedIndex + 1 < lessons.Count ? lessons[selectedIndex + 1].Id : null,
            lessons,
            resources,
            quizzes));
    }

    [Authorize(Roles = "Student")]
    [HttpPost("Lesson/{lessonId:guid}/complete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkLessonCompleted(Guid lessonId, CancellationToken ct)
    {
        var lesson = await db.Lessons.AsNoTracking()
            .Where(item => item.Id == lessonId)
            .Select(item => new { item.Id, item.CourseId })
            .FirstOrDefaultAsync(ct);

        if (lesson is null) return NotFound();
        if (!await db.Enrollments.AnyAsync(enrollment => enrollment.UserId == UserId && enrollment.CourseId == lesson.CourseId, ct))
            return Forbid();

        if (!await db.LearningActivities.AnyAsync(activity =>
                activity.UserId == UserId && activity.LessonId == lessonId && activity.IsCompleted, ct))
        {
            db.LearningActivities.Add(new LearningActivity
            {
                UserId = UserId,
                CourseId = lesson.CourseId,
                LessonId = lessonId,
                Type = "lesson",
                ProgressPercent = 100,
                IsCompleted = true
            });
            await db.SaveChangesAsync(ct);
        }

        return Redirect("/Dashboard#lessons");
    }

    [Authorize(Roles = "Student")]
    [HttpPost("Certificates/{courseId:guid}/issue")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> IssueCertificate(Guid courseId, CancellationToken ct)
    {
        var existingCertificate = await db.CourseCertificates.AsNoTracking()
            .Where(item => item.UserId == UserId && item.CourseId == courseId)
            .Select(item => new { item.VerificationId })
            .FirstOrDefaultAsync(ct);
        if (existingCertificate is not null)
            return RedirectToAction(nameof(Certificate), new { verificationId = existingCertificate.VerificationId });

        var course = await db.Courses.AsNoTracking()
            .Where(item => item.Id == courseId)
            .Select(item => new { item.Id, item.Title })
            .FirstOrDefaultAsync(ct);

        if (course is null) return NotFound();
        if (!await db.Enrollments.AnyAsync(enrollment => enrollment.UserId == UserId && enrollment.CourseId == courseId, ct))
            return Forbid();
        var lessonIds = await db.Lessons.AsNoTracking()
            .Where(lesson => lesson.CourseId == courseId)
            .Select(lesson => lesson.Id)
            .ToArrayAsync(ct);
        if (lessonIds.Length == 0) return Redirect("/Dashboard#certificates");

        var completedRows = await db.LearningActivities.AsNoTracking()
            .Where(activity => activity.UserId == UserId && activity.IsCompleted &&
                activity.LessonId.HasValue && lessonIds.Contains(activity.LessonId.Value))
            .Select(activity => new { LessonId = activity.LessonId!.Value, activity.OccurredAtUtc })
            .ToListAsync(ct);

        if (completedRows.Select(item => item.LessonId).Distinct().Count() != lessonIds.Length)
            return Redirect("/Dashboard#certificates");

        var studentName = await db.Users.AsNoTracking()
            .Where(user => user.Id == UserId)
            .Select(user => user.FullName)
            .SingleAsync(ct);
        var certificate = new CourseCertificate
        {
            VerificationId = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)),
            UserId = UserId,
            CourseId = course.Id,
            StudentName = studentName,
            CourseTitle = course.Title,
            CompletedAtUtc = completedRows.Max(item => item.OccurredAtUtc)
        };
        db.CourseCertificates.Add(certificate);

        try
        {
            await db.SaveChangesAsync(ct);
            await notifications.NotifyUsersAsync([UserId], "certificate", "Certificate available", $"Your certificate for {course.Title} is ready to view.", $"/Dashboard/Certificate/{certificate.VerificationId}", "certificate", certificate.Id.ToString(), ct);
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            var concurrentlyIssuedCertificate = await db.CourseCertificates.AsNoTracking()
                .Where(item => item.UserId == UserId && item.CourseId == courseId)
                .Select(item => new { item.VerificationId })
                .FirstOrDefaultAsync(ct);
            if (concurrentlyIssuedCertificate is null) throw;
            return RedirectToAction(nameof(Certificate), new { verificationId = concurrentlyIssuedCertificate.VerificationId });
        }

        return RedirectToAction(nameof(Certificate), new { verificationId = certificate.VerificationId });
    }

    [Authorize(Roles = "Student")]
    [HttpGet("Certificate/{verificationId}")]
    public async Task<IActionResult> Certificate(string verificationId, CancellationToken ct)
    {
        var normalizedId = NormalizeCertificateId(verificationId);
        if (normalizedId is null) return NotFound();

        var certificate = await db.CourseCertificates.AsNoTracking()
            .Where(item => item.UserId == UserId && item.VerificationId == normalizedId)
            .Select(item => new CourseCertificateViewModel(
                item.StudentName,
                item.CourseTitle,
                item.CompletedAtUtc,
                item.VerificationId))
            .FirstOrDefaultAsync(ct);
        if (certificate is null) return NotFound();

        ViewData["DashboardName"] = certificate.StudentName;
        await SetDashboardThemeAsync(ct);
        return View("Certificate", certificate);
    }

    [Authorize(Roles = "Student")]
    [HttpGet("Certificate/{verificationId}/download")]
    public async Task<IActionResult> DownloadCertificate(string verificationId, CancellationToken ct)
    {
        var normalizedId = NormalizeCertificateId(verificationId);
        if (normalizedId is null) return NotFound();

        var certificate = await db.CourseCertificates.AsNoTracking()
            .Where(item => item.UserId == UserId && item.VerificationId == normalizedId)
            .Select(item => new CourseCertificateViewModel(
                item.StudentName,
                item.CourseTitle,
                item.CompletedAtUtc,
                item.VerificationId))
            .FirstOrDefaultAsync(ct);
        if (certificate is null) return NotFound();

        var pdf = CourseCertificatePdfGenerator.Generate(certificate);
        return File(pdf, "application/pdf", $"Sadaachar-Certificate-{certificate.VerificationId}.pdf");
    }

    [AllowAnonymous]
    [HttpGet("/Certificates/Verify/{verificationId}")]
    public async Task<IActionResult> VerifyCertificate(string verificationId, CancellationToken ct)
    {
        var normalizedId = NormalizeCertificateId(verificationId);
        var certificate = normalizedId is null
            ? null
            : await db.CourseCertificates.AsNoTracking()
                .Where(item => item.VerificationId == normalizedId)
                .Select(item => new CertificateVerificationViewModel(
                    true,
                    item.VerificationId,
                    item.StudentName,
                    item.CourseTitle,
                    item.CompletedAtUtc))
                .FirstOrDefaultAsync(ct);

        return View("CertificateVerification", certificate ?? new CertificateVerificationViewModel(
            false,
            normalizedId ?? string.Empty,
            null,
            null,
            null));
    }

    private static string? NormalizeCertificateId(string? value) =>
        value is { Length: 32 } && value.All(char.IsAsciiHexDigit)
            ? value.ToUpperInvariant()
            : null;

    private async Task SetDashboardThemeAsync(CancellationToken ct)
    {
        var savedTheme = await db.AccessibilityPreferences.AsNoTracking()
            .Where(preference => preference.UserId == UserId)
            .Select(preference => preference.Theme)
            .FirstOrDefaultAsync(ct);

        ViewData["DashboardTheme"] = savedTheme switch
        {
            "dark" => "dark",
            "high-contrast" => "high-contrast",
            _ => "light"
        };
        Response.Cookies.Append("Sadachar.Theme", (string)ViewData["DashboardTheme"]!, new CookieOptions
        {
            MaxAge = TimeSpan.FromDays(365),
            Path = "/",
            SameSite = SameSiteMode.Lax,
            Secure = Request.IsHttps,
            IsEssential = true
        });
    }

    [HttpPost("Announcement/{announcementId:guid}/read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAnnouncementRead(Guid announcementId, CancellationToken ct)
    {
        if (!await db.Announcements.AnyAsync(item => item.Id == announcementId && item.IsPublished, ct))
            return NotFound();

        if (!await db.AnnouncementReads.AnyAsync(read =>
                read.UserId == UserId && read.AnnouncementId == announcementId, ct))
        {
            db.AnnouncementReads.Add(new AnnouncementRead
            {
                UserId = UserId,
                AnnouncementId = announcementId
            });
            await db.SaveChangesAsync(ct);
        }

        return Redirect("/Dashboard#notifications");
    }

    private async Task<StudentDashboardViewModel> BuildStudentDashboardAsync(string userId, CancellationToken ct)
    {
        var fullName = await GetFullNameAsync(userId, ct);
        var coursesByStudent = await GetCourseProgressAsync([userId], ct);
        var courses = coursesByStudent.GetValueOrDefault(userId) ?? [];
        var earnedCertificates = await db.CourseCertificates.AsNoTracking()
            .Where(certificate => certificate.UserId == userId)
            .OrderByDescending(certificate => certificate.CompletedAtUtc)
            .Select(certificate => new CourseCertificateSummaryViewModel(
                certificate.CourseId,
                certificate.CourseTitle,
                certificate.CompletedAtUtc,
                certificate.VerificationId))
            .ToListAsync(ct);
        var courseIds = courses.Select(course => course.Id).Distinct().ToArray();
        var activities = await GetRecentActivitiesAsync([userId], new Dictionary<string, string> { [userId] = fullName }, ct);
        var announcements = await GetStudentAnnouncementsAsync(userId, ct);
        var resourceCount = await db.LearningResources.CountAsync(resource => resource.IsPublished, ct);
        var openTickets = await db.GrievanceTickets.CountAsync(ticket =>
            ticket.StudentId == userId && ticket.Status != TicketStatus.Resolved && ticket.Status != TicketStatus.Rejected, ct);
        var nowUtc = DateTime.UtcNow;
        var totalSeconds = await db.LearningActivities.AsNoTracking().Where(activity => activity.UserId == userId)
            .SumAsync(activity => (long)activity.ProgressSeconds, ct);
        var lessonCount = courses.Sum(course => course.LessonCount);
        var completedLessons = courses.Sum(course => course.CompletedLessons);
        var weekStartUtc = nowUtc.Date.AddDays(-6);
        var weeklyRows = await db.LearningActivities.AsNoTracking()
            .Where(activity => activity.UserId == userId && activity.OccurredAtUtc >= weekStartUtc)
            .Select(activity => new { activity.OccurredAtUtc, activity.ProgressSeconds })
            .ToListAsync(ct);
        var activitySecondsByDate = weeklyRows
            .GroupBy(activity => activity.OccurredAtUtc.Date)
            .ToDictionary(group => group.Key, group => group.Sum(activity => (long)activity.ProgressSeconds));
        var weeklyActivity = Enumerable.Range(0, 7)
            .Select(offset =>
            {
                var date = weekStartUtc.AddDays(offset);
                return new WeeklyLearningDayViewModel(date, activitySecondsByDate.GetValueOrDefault(date));
            })
            .ToList();

        var pendingAssignmentsQuery = db.Assignments.AsNoTracking()
            .Where(assignment => assignment.IsPublished &&
                courseIds.Contains(assignment.CourseId) &&
                assignment.DueAtUtc >= nowUtc &&
                !db.AssignmentSubmissions.Any(submission =>
                    submission.AssignmentId == assignment.Id && submission.UserId == userId));
        var pendingAssignmentCount = await pendingAssignmentsQuery.CountAsync(ct);
        var pendingAssignments = await pendingAssignmentsQuery
            .Join(db.Courses.AsNoTracking(),
                assignment => assignment.CourseId,
                course => course.Id,
                (assignment, course) => new
                {
                    assignment.Id,
                    assignment.Title,
                    CourseTitle = course.Title,
                    assignment.DueAtUtc
                })
            .OrderBy(assignment => assignment.DueAtUtc)
            .Take(5)
            .Select(assignment => new PendingAssignmentViewModel(
                assignment.Id,
                assignment.Title,
                assignment.CourseTitle,
                assignment.DueAtUtc))
            .ToListAsync(ct);

        var upcomingAssessmentsQuery = db.ScheduleEvents.AsNoTracking()
            .Where(item =>
                (item.UserId == null || item.UserId == userId) &&
                item.StartsAtUtc >= nowUtc &&
                (item.Type == "Quiz" || item.Type == "Examination") &&
                (!item.CourseId.HasValue || courseIds.Contains(item.CourseId.Value)));
        var upcomingAssessmentCount = await upcomingAssessmentsQuery.CountAsync(ct);
        var upcomingAssessmentRows = await upcomingAssessmentsQuery
            .OrderBy(item => item.StartsAtUtc)
            .Take(5)
            .Select(item => new
            {
                item.Id,
                item.Title,
                item.Type,
                item.StartsAtUtc,
                item.CourseId,
                item.AccessNotes
            })
            .ToListAsync(ct);
        var assessmentCourseIds = upcomingAssessmentRows
            .Where(item => item.CourseId.HasValue)
            .Select(item => item.CourseId!.Value)
            .Distinct()
            .ToArray();
        var assessmentCourseTitles = assessmentCourseIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await db.Courses.AsNoTracking()
                .Where(course => assessmentCourseIds.Contains(course.Id))
                .ToDictionaryAsync(course => course.Id, course => course.Title, ct);
        var upcomingAssessments = upcomingAssessmentRows
            .Select(item => new UpcomingAssessmentViewModel(
                item.Id,
                item.Title,
                item.Type,
                item.StartsAtUtc,
                item.CourseId is Guid courseId ? assessmentCourseTitles.GetValueOrDefault(courseId) : null,
                item.AccessNotes))
            .ToList();

        var recentQuizScores = await db.QuizAttempts.AsNoTracking()
            .Where(attempt => attempt.UserId == userId)
            .Join(db.Quizzes.AsNoTracking(),
                attempt => attempt.QuizId,
                quiz => quiz.Id,
                (attempt, quiz) => new
                {
                    quiz.Title,
                    quiz.Topic,
                    attempt.Score,
                    attempt.AttemptedAtUtc
                })
            .OrderByDescending(attempt => attempt.AttemptedAtUtc)
            .Take(5)
            .Select(attempt => new StudentQuizScoreViewModel(
                attempt.Title,
                attempt.Topic,
                attempt.Score,
                attempt.AttemptedAtUtc))
            .ToListAsync(ct);
        var topicPerformance = await db.QuizAttempts.AsNoTracking()
            .Where(attempt => attempt.UserId == userId)
            .Join(db.Quizzes.AsNoTracking(),
                attempt => attempt.QuizId,
                quiz => quiz.Id,
                (attempt, quiz) => new { quiz.Topic, attempt.Score })
            .GroupBy(attempt => attempt.Topic)
            .Select(group => new
            {
                Topic = group.Key,
                AverageScore = group.Average(attempt => attempt.Score),
                Attempts = group.Count()
            })
            .OrderBy(topic => topic.AverageScore)
            .ToListAsync(ct);

        var recommendations = new List<LearningRecommendationViewModel>();
        var weakestTopic = topicPerformance.FirstOrDefault(topic =>
            topic.AverageScore < 60 && !string.IsNullOrWhiteSpace(topic.Topic));
        if (weakestTopic is not null)
        {
            var relatedResources = await db.LearningResources.AsNoTracking()
                .Where(resource => resource.IsPublished && resource.Subject.Contains(weakestTopic.Topic))
                .OrderBy(resource => resource.Title)
                .Select(resource => resource.Title)
                .Take(3)
                .ToListAsync(ct);
            var scoreDescription = $"Your average quiz score is {Math.Round(weakestTopic.AverageScore)}% across {weakestTopic.Attempts} attempt(s).";
            var resourceDescription = relatedResources.Count > 0
                ? $"Review {string.Join(", ", relatedResources)} to strengthen this topic."
                : "No matching study resource is published yet. Review your enrolled courses or ask your teacher for practice material.";
            recommendations.Add(new LearningRecommendationViewModel(
                $"Review {weakestTopic.Topic}",
                $"{scoreDescription} {resourceDescription}",
                relatedResources.Count > 0 ? "Browse study resources" : "Review my courses",
                relatedResources.Count > 0 ? "/#screen-resources" : "/Dashboard#courses"));
        }

        var nextLesson = courses
            .Where(course => course.Lessons.Any(lesson => !lesson.IsCompleted))
            .OrderByDescending(course => course.CompletedLessons > 0)
            .Select(course => new
            {
                Course = course,
                Lesson = course.Lessons.First(lesson => !lesson.IsCompleted)
            })
            .FirstOrDefault();
        if (nextLesson is not null)
        {
            recommendations.Add(new LearningRecommendationViewModel(
                $"Continue {nextLesson.Course.Title}",
                $"Your next lesson is {nextLesson.Lesson.Title}. Progress is based on your recorded completed lessons.",
                "Continue lesson",
                $"/Dashboard/Lesson/{nextLesson.Lesson.Id}"));
        }

        if (recommendations.Count == 0)
        {
            var availableCourse = await db.Courses.AsNoTracking()
                .Where(course => course.IsPublished && !courseIds.Contains(course.Id))
                .OrderBy(course => course.Title)
                .Select(course => new { course.Title, course.Subject })
                .FirstOrDefaultAsync(ct);
            if (availableCourse is not null)
            {
                var subject = string.IsNullOrWhiteSpace(availableCourse.Subject)
                    ? "learning"
                    : availableCourse.Subject;
                recommendations.Add(new LearningRecommendationViewModel(
                    $"Explore {availableCourse.Title}",
                    $"This published {subject} course is available in the learning catalog.",
                    "Browse courses",
                    "/#screen-resources"));
            }
        }

        return new StudentDashboardViewModel
        {
            FullName = fullName,
            Courses = courses,
            EarnedCertificates = earnedCertificates,
            PendingAssignmentCount = pendingAssignmentCount,
            PendingAssignments = pendingAssignments,
            UpcomingAssessmentCount = upcomingAssessmentCount,
            UpcomingAssessments = upcomingAssessments,
            WeeklyActivity = weeklyActivity,
            RecentQuizScores = recentQuizScores,
            Recommendations = recommendations,
            RecentActivities = activities,
            Announcements = announcements,
            ResourceCount = resourceCount,
            OpenSupportTicketCount = openTickets,
            OverallProgress = lessonCount == 0 ? 0 : (int)Math.Floor(100d * completedLessons / lessonCount),
            LearningHours = Math.Round(totalSeconds / 3600d, 1)
        };
    }

    private async Task<ParentDashboardViewModel> BuildParentDashboardAsync(string parentId, CancellationToken ct)
    {
        var fullName = await GetFullNameAsync(parentId, ct);
        var linkedStudents = await db.ParentStudentLinks.AsNoTracking()
            .Where(link => link.ParentUserId == parentId)
            .Join(db.Users.AsNoTracking().Where(user => user.IsActive && user.Role == UserRole.Student),
                link => link.StudentUserId,
                user => user.Id,
                (link, user) => new { user.Id, user.FullName })
            .Distinct()
            .ToListAsync(ct);

        var studentIds = linkedStudents.Select(student => student.Id).ToArray();
        var names = linkedStudents.ToDictionary(student => student.Id, student => student.FullName);
        var coursesByStudent = await GetCourseProgressAsync(studentIds, ct);
        var children = linkedStudents.Select(student => new DashboardStudentViewModel(
            student.FullName,
            coursesByStudent.GetValueOrDefault(student.Id) ?? [])).ToList();
        var reports = await GetAssessmentReportsAsync(studentIds, names, ct);
        var activities = await GetRecentActivitiesAsync(studentIds, names, ct);
        var notifications = await GetParentNotificationsAsync(studentIds, ct);

        return new ParentDashboardViewModel
        {
            FullName = fullName,
            Children = children,
            Reports = reports,
            RecentActivities = activities,
            Notifications = notifications
        };
    }

    private async Task<VolunteerDashboardViewModel> BuildVolunteerDashboardAsync(string volunteerId, CancellationToken ct)
    {
        var fullName = await GetFullNameAsync(volunteerId, ct);
        var assignedStudents = await db.VolunteerStudentAssignments.AsNoTracking()
            .Where(assignment => assignment.VolunteerUserId == volunteerId)
            .Join(db.Users.AsNoTracking().Where(user => user.IsActive && user.Role == UserRole.Student),
                assignment => assignment.StudentUserId,
                user => user.Id,
                (assignment, user) => new { user.Id, user.FullName })
            .Distinct()
            .ToListAsync(ct);

        var studentIds = assignedStudents.Select(student => student.Id).ToArray();
        var names = assignedStudents.ToDictionary(student => student.Id, student => student.FullName);
        var coursesByStudent = await GetCourseProgressAsync(studentIds, ct);
        var students = assignedStudents.Select(student => new DashboardStudentViewModel(
            student.FullName,
            coursesByStudent.GetValueOrDefault(student.Id) ?? [])).ToList();
        var courseIds = coursesByStudent.Values.SelectMany(courses => courses).Select(course => course.Id).Distinct().ToArray();
        var activities = await db.ScheduleEvents.AsNoTracking()
            .Where(item => item.StartsAtUtc >= DateTime.UtcNow &&
                (item.UserId == volunteerId ||
                 (item.UserId == null && item.CourseId == null) ||
                 (item.UserId != null && studentIds.Contains(item.UserId)) ||
                 (item.CourseId != null && courseIds.Contains(item.CourseId.Value))))
            .OrderBy(item => item.StartsAtUtc)
            .Take(10)
            .Select(item => new { item.Title, item.Type, item.StartsAtUtc, item.UserId, item.AccessNotes })
            .ToListAsync(ct);
        var supportTasks = await db.GrievanceTickets.AsNoTracking()
            .Where(ticket => studentIds.Contains(ticket.StudentId)
                && ticket.Status != TicketStatus.Resolved && ticket.Status != TicketStatus.Rejected)
            .OrderBy(ticket => ticket.CreatedAt)
            .Take(10)
            .Select(ticket => new
            {
                ticket.TicketId,
                ticket.Status,
                ticket.CreatedAt,
                ticket.SLAExpiryDateTime,
                ticket.StudentId
            })
            .ToListAsync(ct);
        var reports = await GetAssessmentReportsAsync(studentIds, names, ct);
        var recentActivities = await GetRecentActivitiesAsync(studentIds, names, ct);
        var notifications = await GetStudentAnnouncementsAsync(volunteerId, ct);
        var courseEngagement = await GetCourseEngagementAsync(studentIds, names, ct);

        return new VolunteerDashboardViewModel
        {
            FullName = fullName,
            Students = students,
            UpcomingActivities = activities.Select(item => new ScheduleItemViewModel(
                item.Title,
                item.Type,
                item.StartsAtUtc,
                item.UserId is not null && names.TryGetValue(item.UserId, out var name) ? name : null,
                item.AccessNotes)).ToList(),
            PendingSupportTasks = supportTasks.Select(item => new SupportTaskViewModel(
                item.TicketId,
                item.Status.ToString(),
                item.CreatedAt,
                item.SLAExpiryDateTime,
                names[item.StudentId])).ToList(),
            Reports = reports,
            RecentActivities = recentActivities,
            Notifications = notifications
            ,CourseEngagement = courseEngagement
        };
    }

    [Authorize(Roles = "Teacher")]
    [HttpGet("AssignedStudents")]
    public IActionResult AssignedStudents() => Redirect("/Dashboard#students");

    private async Task<AdminDashboardViewModel> BuildAdminDashboardAsync(CancellationToken ct)
    {
        var recentUsers = await db.Users.AsNoTracking().OrderByDescending(u => u.CreatedAtUtc).Take(8)
            .Select(u => new AdminUserSummaryViewModel(u.FullName, u.Email ?? "", u.Role.ToString(), u.CreatedAtUtc, u.IsActive)).ToListAsync(ct);
        var studentIds = await db.Users.AsNoTracking().Where(u => u.IsActive && u.Role == UserRole.Student).Select(u => u.Id).ToArrayAsync(ct);
        var studentNames = await db.Users.AsNoTracking().Where(u => studentIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        var studentCourseDetails = await GetCourseEngagementAsync(studentIds, studentNames, ct);
        var teacherDetails = await db.Users.AsNoTracking().Where(u => u.Role == UserRole.Teacher || u.Role == UserRole.Volunteer)
            .Select(u => new AdminTeacherSummaryViewModel(u.FullName, u.Email ?? "", db.VolunteerStudentAssignments.Count(a => a.VolunteerUserId == u.Id), u.IsActive)).ToListAsync(ct);
        return new AdminDashboardViewModel
        {
            TotalStudents = await db.Users.CountAsync(u => u.Role == UserRole.Student, ct),
            TotalParents = await db.Users.CountAsync(u => u.Role == UserRole.Parent, ct),
            TotalTeachers = await db.Users.CountAsync(u => u.Role == UserRole.Teacher || u.Role == UserRole.Volunteer, ct),
            TotalCourses = await db.Courses.CountAsync(ct),
            ActiveEnrollments = await db.Enrollments.CountAsync(ct),
            PendingGrievances = await db.GrievanceTickets.CountAsync(t => t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Rejected, ct),
            ResolvedGrievances = await db.GrievanceTickets.CountAsync(t => t.Status == TicketStatus.Resolved, ct),
            RecentUsers = recentUsers,
            ResourceCount = await db.LearningResources.CountAsync(ct),
            AssignmentCount = await db.VolunteerStudentAssignments.CountAsync(ct)
            ,StudentCourseDetails = studentCourseDetails
            ,TeacherDetails = teacherDetails
        };
    }

    private async Task<List<CourseEngagementViewModel>> GetCourseEngagementAsync(
        string[] studentIds, IReadOnlyDictionary<string, string> names, CancellationToken ct)
    {
        if (studentIds.Length == 0) return [];
        var rows = await db.Enrollments.AsNoTracking()
            .Where(e => studentIds.Contains(e.UserId))
            .Join(db.Courses.AsNoTracking(), e => e.CourseId, c => c.Id,
                (e, c) => new { e.UserId, CourseTitle = c.Title, CourseId = c.Id })
            .ToListAsync(ct);
        var result = new List<CourseEngagementViewModel>();
        foreach (var row in rows)
        {
            var activities = await db.LearningActivities.AsNoTracking()
                .Where(a => a.UserId == row.UserId && a.CourseId == row.CourseId)
                .Select(a => new { a.OccurredAtUtc, a.IsCompleted, a.LessonId })
                .ToListAsync(ct);
            var lessonCount = await db.Lessons.CountAsync(l => l.CourseId == row.CourseId, ct);
            var completed = activities.Where(a => a.IsCompleted && a.LessonId.HasValue).Select(a => a.LessonId).Distinct().Count();
            result.Add(new CourseEngagementViewModel(names.GetValueOrDefault(row.UserId, "Student"), row.CourseTitle,
                activities.Count, lessonCount == 0 ? 0 : (int)Math.Round(100d * completed / lessonCount),
                activities.Count == 0 ? null : activities.Max(a => a.OccurredAtUtc), lessonCount > 0 && completed == lessonCount));
        }
        return result.OrderByDescending(item => item.LastViewedAtUtc).ToList();
    }

    private async Task<string> GetFullNameAsync(string userId, CancellationToken ct) =>
        await db.Users.AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.FullName)
            .SingleAsync(ct);

    private async Task<Dictionary<string, List<CourseProgressViewModel>>> GetCourseProgressAsync(
        string[] userIds,
        CancellationToken ct)
    {
        if (userIds.Length == 0) return [];

        var enrollmentRows = await db.Enrollments.AsNoTracking()
            .Where(enrollment => userIds.Contains(enrollment.UserId))
            .Join(db.Courses.AsNoTracking(),
                enrollment => enrollment.CourseId,
                course => course.Id,
                (enrollment, course) => new
                {
                    enrollment.UserId,
                    course.Id,
                    course.Title,
                    course.Subject
                })
            .OrderBy(item => item.Title)
            .ToListAsync(ct);

        var courseIds = enrollmentRows.Select(row => row.Id).Distinct().ToArray();
        if (courseIds.Length == 0) return [];

        var lessons = await db.Lessons.AsNoTracking()
            .Where(lesson => courseIds.Contains(lesson.CourseId))
            .OrderBy(lesson => lesson.Order)
            .Select(lesson => new
            {
                lesson.Id,
                lesson.CourseId,
                lesson.Title,
                lesson.Order,
                lesson.DurationMinutes,
                lesson.VideoUrl,
                lesson.TranscriptUrl
            })
            .ToListAsync(ct);
        var lessonIds = lessons.Select(lesson => lesson.Id).ToArray();
        var completedLessons = new List<(string UserId, Guid LessonId)>();
        if (lessonIds.Length > 0)
        {
            var completedRows = await db.LearningActivities.AsNoTracking()
                .Where(activity => userIds.Contains(activity.UserId) && activity.IsCompleted &&
                    activity.LessonId.HasValue && lessonIds.Contains(activity.LessonId.Value))
                .Select(activity => new { activity.UserId, LessonId = activity.LessonId!.Value })
                .Distinct()
                .ToListAsync(ct);
            completedLessons.AddRange(completedRows.Select(item => (item.UserId, item.LessonId)));
        }
        var completedSet = completedLessons.ToHashSet();
        var lessonsByCourse = lessons.GroupBy(lesson => lesson.CourseId)
            .ToDictionary(group => group.Key, group => group.ToList());
        var result = new Dictionary<string, List<CourseProgressViewModel>>();

        foreach (var enrollment in enrollmentRows)
        {
            var courseLessons = lessonsByCourse.GetValueOrDefault(enrollment.Id) ?? [];
            var lessonProgress = courseLessons.Select(lesson => new LessonProgressViewModel(
                lesson.Id,
                lesson.Title,
                lesson.Order,
                lesson.DurationMinutes,
                SafeContentUrl(lesson.VideoUrl) ? lesson.VideoUrl : null,
                SafeContentUrl(lesson.TranscriptUrl) ? lesson.TranscriptUrl : null,
                completedSet.Contains((enrollment.UserId, lesson.Id)))).ToList();
            var completedCount = lessonProgress.Count(lesson => lesson.IsCompleted);
            var course = new CourseProgressViewModel(
                enrollment.Id,
                enrollment.Title,
                enrollment.Subject,
                lessonProgress.Count,
                completedCount,
                lessonProgress.Count == 0 ? 0 : (int)Math.Floor(100d * completedCount / lessonProgress.Count),
                lessonProgress);

            if (!result.TryGetValue(enrollment.UserId, out var studentCourses))
            {
                studentCourses = [];
                result[enrollment.UserId] = studentCourses;
            }

            studentCourses.Add(course);
        }

        return result;
    }

    private async Task<List<DashboardActivityViewModel>> GetRecentActivitiesAsync(
        string[] userIds,
        IReadOnlyDictionary<string, string> names,
        CancellationToken ct)
    {
        if (userIds.Length == 0) return [];

        var rows = await db.LearningActivities.AsNoTracking()
            .Where(activity => userIds.Contains(activity.UserId))
            .OrderByDescending(activity => activity.OccurredAtUtc)
            .Take(10)
            .Select(activity => new
            {
                activity.UserId,
                activity.Type,
                activity.Topic,
                activity.CourseId,
                activity.OccurredAtUtc,
                activity.IsCompleted
            })
            .ToListAsync(ct);
        var courseIds = rows.Where(row => row.CourseId.HasValue).Select(row => row.CourseId!.Value).Distinct().ToArray();
        var courses = courseIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await db.Courses.AsNoTracking().Where(course => courseIds.Contains(course.Id))
                .ToDictionaryAsync(course => course.Id, course => course.Title, ct);

        return rows.Select(row => new DashboardActivityViewModel(
            names.GetValueOrDefault(row.UserId, "Student"),
            row.IsCompleted ? "Completed a lesson" : row.Type,
            row.CourseId is Guid courseId ? courses.GetValueOrDefault(courseId, "Learning activity") : "Learning activity",
            row.Topic,
            row.OccurredAtUtc)).ToList();
    }

    private async Task<List<AssessmentReportViewModel>> GetAssessmentReportsAsync(
        string[] studentIds,
        IReadOnlyDictionary<string, string> names,
        CancellationToken ct)
    {
        if (studentIds.Length == 0) return [];

        var rows = await db.QuizAttempts.AsNoTracking()
            .Where(attempt => studentIds.Contains(attempt.UserId))
            .Join(db.Quizzes.AsNoTracking(),
                attempt => attempt.QuizId,
                quiz => quiz.Id,
                (attempt, quiz) => new
                {
                    attempt.UserId,
                    quiz.Title,
                    quiz.Topic,
                    attempt.Score,
                    attempt.AttemptedAtUtc
                })
            .OrderByDescending(report => report.AttemptedAtUtc)
            .Take(10)
            .ToListAsync(ct);

        return rows.Select(report => new AssessmentReportViewModel(
            names.GetValueOrDefault(report.UserId, "Student"),
            report.Title,
            report.Topic,
            report.Score,
            report.AttemptedAtUtc)).ToList();
    }

    private async Task<List<AnnouncementViewModel>> GetStudentAnnouncementsAsync(string userId, CancellationToken ct) =>
        await db.Announcements.AsNoTracking()
            .Where(announcement => announcement.IsPublished)
            .OrderByDescending(announcement => announcement.PublishedAtUtc)
            .Take(5)
            .Select(announcement => new AnnouncementViewModel(
                announcement.Id,
                announcement.Title,
                announcement.Body,
                announcement.PublishedAtUtc,
                db.AnnouncementReads.Any(read => read.UserId == userId && read.AnnouncementId == announcement.Id)))
            .ToListAsync(ct);

    private async Task<List<AnnouncementViewModel>> GetParentNotificationsAsync(string[] studentIds, CancellationToken ct)
    {
        if (studentIds.Length == 0) return [];

        var rows = await db.Announcements.AsNoTracking()
            .Where(announcement => announcement.IsPublished)
            .Select(announcement => new
            {
                announcement.Id,
                announcement.Title,
                announcement.Body,
                announcement.PublishedAtUtc,
                ReadChildren = db.AnnouncementReads.Count(read =>
                    read.AnnouncementId == announcement.Id && studentIds.Contains(read.UserId))
            })
            .Where(announcement => studentIds.Length > announcement.ReadChildren)
            .OrderByDescending(announcement => announcement.PublishedAtUtc)
            .Take(5)
            .ToListAsync(ct);

        return rows.Select(announcement => new AnnouncementViewModel(
            announcement.Id,
            announcement.Title,
            announcement.Body,
            announcement.PublishedAtUtc,
            false,
            studentIds.Length - announcement.ReadChildren)).ToList();
    }

    private static bool SafeContentUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        if (value.StartsWith("/", StringComparison.Ordinal))
            return value.StartsWith("/uploads/resources/", StringComparison.Ordinal) &&
                !value.Contains("..", StringComparison.Ordinal);
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
    }
}
