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
        if (User.IsInRole(nameof(UserRole.Teacher)))
            return View("Teacher", await BuildTeacherDashboardAsync(UserId, ct));
        if (User.IsInRole(nameof(UserRole.Volunteer)))
            return View("Volunteer", await BuildVolunteerDashboardAsync(UserId, ct));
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
            .Select(item => new { item.Id, item.CourseId, item.DurationMinutes })
            .FirstOrDefaultAsync(ct);

        if (lesson is null) return NotFound();
        if (!await db.Enrollments.AnyAsync(enrollment => enrollment.UserId == UserId && enrollment.CourseId == lesson.CourseId, ct))
            return Forbid();

        if (!await db.LearningActivities.AnyAsync(activity =>
                activity.UserId == UserId && activity.LessonId == lessonId && activity.IsCompleted, ct))
        {
            var recordedSeconds = await db.LearningActivities
                .Where(activity => activity.UserId == UserId && activity.LessonId == lessonId)
                .SumAsync(activity => activity.ProgressSeconds, ct);
            var targetSeconds = Math.Max(60, lesson.DurationMinutes * 60);
            var completionSeconds = Math.Max(0, targetSeconds - recordedSeconds);

            db.LearningActivities.Add(new LearningActivity
            {
                UserId = UserId,
                CourseId = lesson.CourseId,
                LessonId = lessonId,
                Type = "lesson",
                ProgressSeconds = completionSeconds,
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
        var weekStartLocal = DateTime.Now.Date.AddDays(-6);
        var weekQueryStartUtc = weekStartLocal.AddDays(-1).ToUniversalTime();
        var weeklyRows = await db.LearningActivities.AsNoTracking()
            .Where(activity => activity.UserId == userId && activity.OccurredAtUtc >= weekQueryStartUtc)
            .Select(activity => new
            {
                activity.OccurredAtUtc,
                activity.ProgressSeconds,
                activity.IsCompleted,
                activity.Type
            })
            .ToListAsync(ct);
        var weeklyQuizzes = await db.QuizAttempts.AsNoTracking()
            .Where(attempt => attempt.UserId == userId && attempt.AttemptedAtUtc >= weekQueryStartUtc)
            .Select(attempt => new { attempt.AttemptedAtUtc, attempt.Score })
            .ToListAsync(ct);

        var rowsByDate = weeklyRows
            .GroupBy(activity => activity.OccurredAtUtc.ToLocalTime().Date)
            .ToDictionary(group => group.Key, group => group.ToList());
        var quizzesByDate = weeklyQuizzes
            .GroupBy(attempt => attempt.AttemptedAtUtc.ToLocalTime().Date)
            .ToDictionary(group => group.Key, group => group.ToList());

        var weeklyActivity = Enumerable.Range(0, 7)
            .Select(offset =>
            {
                var date = weekStartLocal.AddDays(offset);
                var dayRows = rowsByDate.GetValueOrDefault(date) ?? [];
                var dayQuizzes = quizzesByDate.GetValueOrDefault(date) ?? [];
                var daySeconds = dayRows.Sum(r => (long)r.ProgressSeconds);
                var completedItems = dayRows.Count(r => r.IsCompleted);
                var avgQuizScore = dayQuizzes.Count > 0 ? (int?)Math.Round(dayQuizzes.Average(q => q.Score)) : null;

                var studyPoints = Math.Min(40, (int)Math.Round((daySeconds / 60d) * 1.5));
                var completionPoints = Math.Min(30, completedItems * 12 + dayRows.Count * 3);
                var quizPoints = avgQuizScore.HasValue
                    ? (int)Math.Round(avgQuizScore.Value * 0.30)
                    : (completedItems > 0 ? 15 : (daySeconds > 0 ? 5 : 0));
                var perfScore = (daySeconds == 0 && completedItems == 0 && dayQuizzes.Count == 0 && dayRows.Count == 0)
                    ? 0
                    : Math.Clamp(studyPoints + completionPoints + quizPoints, 10, 100);

                return new WeeklyLearningDayViewModel(
                    date,
                    daySeconds,
                    completedItems,
                    dayQuizzes.Count,
                    avgQuizScore,
                    perfScore);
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

        var studentAttendance = await db.AttendanceRecords.AsNoTracking()
            .Where(a => a.StudentUserId == userId)
            .Select(a => a.Status)
            .ToListAsync(ct);
        var studentAttTotal = studentAttendance.Count;
        var studentAttPresent = studentAttendance.Count(s => s is "Present" or "Late");

        var courseStudySeconds = await db.LearningActivities.AsNoTracking()
            .Where(a => a.UserId == userId && a.CourseId != null)
            .GroupBy(a => a.CourseId!.Value)
            .Select(g => new { CourseId = g.Key, Seconds = g.Sum(a => (long)a.ProgressSeconds) })
            .ToDictionaryAsync(
                x => x.CourseId,
                x => x.Seconds <= 0 ? 0 : Math.Max(1, (int)Math.Round(x.Seconds / 60d)),
                ct);

        var topicPerfModels = topicPerformance
            .Where(t => !string.IsNullOrWhiteSpace(t.Topic))
            .Select(t => new TopicPerformanceViewModel(t.Topic, Math.Round(t.AverageScore, 1), t.Attempts))
            .ToList();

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
            TopicPerformance = topicPerfModels,
            CourseStudyMinutes = courseStudySeconds,
            Recommendations = recommendations,
            RecentActivities = activities,
            Announcements = announcements,
            ResourceCount = resourceCount,
            OpenSupportTicketCount = openTickets,
            OverallProgress = lessonCount == 0 ? 0 : (int)Math.Floor(100d * completedLessons / lessonCount),
            LearningHours = Math.Round(totalSeconds / 3600d, 1),
            AttendancePresentCount = studentAttPresent,
            AttendanceTotalCount = studentAttTotal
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

    [Authorize(Roles = "Teacher,Admin")]
    [HttpPost("UpdateStudentCategory")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStudentCategory(string studentId, string studentCategory, string? returnTab = null, CancellationToken ct = default)
    {
        var category = studentCategory?.Trim().ToUpperInvariant();
        if (category is not ("A" or "B" or "C"))
        {
            TempData["TeacherFeedback"] = "Select a valid student category (A, B, or C).";
            return Redirect("/Dashboard#roster");
        }

        var student = await db.Users.FirstOrDefaultAsync(
            u => u.Id == studentId && u.IsActive && u.Role == UserRole.Student, ct);
        if (student is null)
        {
            TempData["TeacherFeedback"] = "Student account not found.";
            return Redirect("/Dashboard#roster");
        }

        student.StudentCategory = category;
        await db.SaveChangesAsync(ct);
        TempData["TeacherFeedback"] = $"{student.FullName} is now assigned to Category {category}.";
        return Redirect(string.IsNullOrWhiteSpace(returnTab) ? "/Dashboard#roster" : $"/Dashboard#{returnTab}");
    }

    [Authorize(Roles = "Teacher,Admin")]
    [HttpPost("ToggleStudentAssignment")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStudentAssignment(string studentId, CancellationToken ct)
    {
        var student = await db.Users.AsNoTracking()
            .Where(u => u.Id == studentId && u.IsActive && u.Role == UserRole.Student)
            .Select(u => new { u.Id, u.FullName })
            .FirstOrDefaultAsync(ct);
        if (student is null)
        {
            TempData["TeacherFeedback"] = "Student account not found.";
            return Redirect("/Dashboard#roster");
        }

        var existing = await db.VolunteerStudentAssignments
            .FirstOrDefaultAsync(a => a.VolunteerUserId == UserId && a.StudentUserId == studentId, ct);
        if (existing is not null)
        {
            db.VolunteerStudentAssignments.Remove(existing);
            await db.SaveChangesAsync(ct);
            TempData["TeacherFeedback"] = $"{student.FullName} removed from your assigned cohort.";
        }
        else
        {
            db.VolunteerStudentAssignments.Add(new VolunteerStudentAssignment
            {
                VolunteerUserId = UserId,
                StudentUserId = studentId
            });
            await db.SaveChangesAsync(ct);
            TempData["TeacherFeedback"] = $"{student.FullName} added to your assigned cohort.";
        }

        return Redirect("/Dashboard#roster");
    }

    [Authorize(Roles = "Teacher,Admin")]
    [HttpPost("UpdateStudentClass")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStudentClass(string studentId, string classLevel, CancellationToken ct = default)
    {
        classLevel = classLevel?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(classLevel) || classLevel.Length > 60)
        {
            TempData["TeacherFeedback"] = "Select a valid class.";
            return Redirect("/Dashboard#roster");
        }

        var student = await db.Users.FirstOrDefaultAsync(
            u => u.Id == studentId && u.IsActive && u.Role == UserRole.Student, ct);
        if (student is null)
        {
            TempData["TeacherFeedback"] = "Student account not found.";
            return Redirect("/Dashboard#roster");
        }

        student.ClassLevel = classLevel;
        await db.SaveChangesAsync(ct);
        TempData["TeacherFeedback"] = $"{student.FullName} assigned to {classLevel}.";
        return Redirect("/Dashboard#roster");
    }

    [Authorize(Roles = "Teacher,Admin")]
    [HttpPost("MarkSingleAttendance")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkSingleAttendance(string studentId, string status, Guid? courseId, DateTime? attendanceDate, string? remarks, string? returnTab = null, CancellationToken ct = default)
    {
        var normalizedStatus = status?.Trim() switch
        {
            "Present" => "Present",
            "Absent" => "Absent",
            "Late" => "Late",
            "Excused" => "Excused",
            _ => null
        };
        if (normalizedStatus is null)
        {
            TempData["TeacherFeedback"] = "Select a valid attendance status.";
            return Redirect("/Dashboard#attendance");
        }

        var student = await db.Users.AsNoTracking()
            .Where(u => u.Id == studentId && u.IsActive && u.Role == UserRole.Student)
            .Select(u => new { u.Id, u.FullName, u.ClassLevel })
            .FirstOrDefaultAsync(ct);
        if (student is null)
        {
            TempData["TeacherFeedback"] = "Student account not found.";
            return Redirect("/Dashboard#attendance");
        }

        var day = (attendanceDate ?? DateTime.Now).Date;
        var existing = await db.AttendanceRecords.FirstOrDefaultAsync(a =>
            a.StudentUserId == student.Id && a.AttendanceDate == day && a.CourseId == courseId, ct);
        if (existing is null)
        {
            db.AttendanceRecords.Add(new AttendanceRecord
            {
                StudentUserId = student.Id,
                TeacherUserId = UserId,
                CourseId = courseId,
                ClassLevel = student.ClassLevel,
                AttendanceDate = day,
                Status = normalizedStatus,
                Remarks = remarks?.Trim()
            });
        }
        else
        {
            existing.TeacherUserId = UserId;
            existing.ClassLevel = student.ClassLevel;
            existing.Status = normalizedStatus;
            existing.Remarks = remarks?.Trim();
            existing.RecordedAtUtc = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        TempData["TeacherFeedback"] = $"{student.FullName} marked {normalizedStatus} for {day:MMM d, yyyy}.";
        return Redirect(string.IsNullOrWhiteSpace(returnTab) ? "/Dashboard#attendance" : $"/Dashboard#{returnTab}");
    }

    [Authorize(Roles = "Teacher,Admin")]
    [HttpPost("MarkClassAttendance")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkClassAttendance(
        DateTime attendanceDate,
        string classLevel,
        Guid? courseId,
        Dictionary<string, string> statuses,
        Dictionary<string, string>? remarks,
        CancellationToken ct = default)
    {
        if (statuses is null || statuses.Count == 0)
        {
            TempData["TeacherFeedback"] = "Select at least one student to record attendance.";
            return Redirect("/Dashboard#attendance");
        }

        var day = (attendanceDate == default ? DateTime.Now : attendanceDate).Date;
        var studentIds = statuses.Keys.ToArray();
        var studentsById = await db.Users.AsNoTracking()
            .Where(u => studentIds.Contains(u.Id) && u.IsActive && u.Role == UserRole.Student)
            .ToDictionaryAsync(u => u.Id, u => u, ct);

        var existingRows = await db.AttendanceRecords
            .Where(a => studentIds.Contains(a.StudentUserId) && a.AttendanceDate == day && a.CourseId == courseId)
            .ToListAsync(ct);
        var existingByStudent = existingRows.ToDictionary(x => x.StudentUserId);

        int savedCount = 0;
        foreach (var (sid, rawStatus) in statuses)
        {
            if (!studentsById.TryGetValue(sid, out var student)) continue;
            var normalized = rawStatus?.Trim() switch
            {
                "Present" => "Present",
                "Absent" => "Absent",
                "Late" => "Late",
                "Excused" => "Excused",
                _ => null
            };
            if (normalized is null) continue;

            var note = remarks is not null && remarks.TryGetValue(sid, out var r) ? r?.Trim() : null;
            var targetClass = string.IsNullOrWhiteSpace(classLevel) || classLevel == "All Classes"
                ? student.ClassLevel
                : classLevel.Trim();

            if (existingByStudent.TryGetValue(sid, out var existing))
            {
                existing.TeacherUserId = UserId;
                existing.ClassLevel = targetClass;
                existing.Status = normalized;
                existing.Remarks = note;
                existing.RecordedAtUtc = DateTime.UtcNow;
            }
            else
            {
                db.AttendanceRecords.Add(new AttendanceRecord
                {
                    StudentUserId = sid,
                    TeacherUserId = UserId,
                    CourseId = courseId,
                    ClassLevel = targetClass,
                    AttendanceDate = day,
                    Status = normalized,
                    Remarks = note
                });
            }
            savedCount++;
        }

        await db.SaveChangesAsync(ct);
        TempData["TeacherFeedback"] = $"Saved attendance for {savedCount} learner(s) on {day:MMM d, yyyy}.";
        return Redirect("/Dashboard#attendance");
    }

    [Authorize(Roles = "Teacher,Admin")]
    [HttpPost("TeacherCreateCourse")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TeacherCreateCourse(string title, string subject, string targetClass, string description, CancellationToken ct)
    {
        title = title?.Trim() ?? string.Empty;
        subject = subject?.Trim() ?? string.Empty;
        targetClass = string.IsNullOrWhiteSpace(targetClass) ? "All Classes" : targetClass.Trim();
        if (targetClass.Length > 60) targetClass = targetClass[..60];
        description = description?.Trim() ?? string.Empty;
        if (title.Length < 2 || title.Length > 160 || subject.Length < 2 || subject.Length > 100)
        {
            TempData["TeacherFeedback"] = "Enter a valid course title and subject.";
            return Redirect("/Dashboard#curriculum");
        }

        var course = new Course { Title = title, Subject = subject, TargetClass = targetClass, Description = description, IsPublished = true };
        db.Courses.Add(course);
        await db.SaveChangesAsync(ct);
        await notifications.NotifyStudentsAsync("course", "New course available", $"{course.Title} ({course.TargetClass}) is now available to explore.", "/#screen-resources", "course", course.Id.ToString(), null, ct);
        await db.SaveChangesAsync(ct);
        TempData["TeacherFeedback"] = $"Course \"{course.Title}\" for {course.TargetClass} published.";
        return Redirect("/Dashboard#curriculum");
    }

    [Authorize(Roles = "Teacher,Admin")]
    [HttpPost("TeacherAddLesson")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TeacherAddLesson(Guid courseId, string title, int order, int durationMinutes, string? videoUrl, string content, string? learningObjectives, CancellationToken ct)
    {
        var course = await db.Courses.AsNoTracking().Where(c => c.Id == courseId).Select(c => new { c.Id, c.Title, c.IsPublished }).FirstOrDefaultAsync(ct);
        title = title?.Trim() ?? string.Empty;
        if (course is null || title.Length < 2 || title.Length > 160)
        {
            TempData["TeacherFeedback"] = "Select a course and enter a valid lesson title.";
            return Redirect("/Dashboard#curriculum");
        }

        var trimmedVideo = string.IsNullOrWhiteSpace(videoUrl) ? null : videoUrl.Trim();
        if (trimmedVideo is not null && !SafeContentUrl(trimmedVideo))
        {
            TempData["TeacherFeedback"] = "Video URL must be a valid HTTPS link (e.g. YouTube).";
            return Redirect("/Dashboard#curriculum");
        }

        var lesson = new Lesson
        {
            CourseId = courseId,
            Title = title,
            Order = Math.Max(1, order),
            DurationMinutes = Math.Clamp(durationMinutes, 1, 300),
            VideoUrl = trimmedVideo,
            Content = content?.Trim() ?? string.Empty,
            LearningObjectives = learningObjectives?.Trim() ?? string.Empty
        };
        db.Lessons.Add(lesson);
        await db.SaveChangesAsync(ct);
        if (course.IsPublished)
        {
            await notifications.NotifyStudentsAsync("lesson", "New lesson available", $"{lesson.Title} was added to {course.Title}.", $"/Dashboard/Lesson/{lesson.Id}", "lesson", lesson.Id.ToString(), courseId, ct);
            await db.SaveChangesAsync(ct);
        }

        TempData["TeacherFeedback"] = $"Lesson \"{lesson.Title}\" added to {course.Title}.";
        return Redirect("/Dashboard#curriculum");
    }

    [Authorize(Roles = "Teacher,Admin")]
    [HttpPost("TeacherCreateQuiz")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TeacherCreateQuiz(Guid courseId, string title, string topic, string question, string option0, string option1, string option2, string option3, int correctOption, CancellationToken ct)
    {
        var courseExists = await db.Courses.AnyAsync(c => c.Id == courseId, ct);
        title = title?.Trim() ?? string.Empty;
        topic = topic?.Trim() ?? string.Empty;
        question = question?.Trim() ?? string.Empty;
        var options = new[] { option0?.Trim(), option1?.Trim(), option2?.Trim(), option3?.Trim() }
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Select(o => o!)
            .ToArray();

        if (!courseExists || title.Length < 2 || topic.Length < 2 || question.Length < 3 || options.Length < 2 || correctOption < 0 || correctOption >= options.Length)
        {
            TempData["TeacherFeedback"] = "Complete the quiz title, topic, question, and at least 2 answer options.";
            return Redirect("/Dashboard#curriculum");
        }

        var payload = System.Text.Json.JsonSerializer.Serialize(new[] { new { Question = question, Options = options, CorrectOption = correctOption } });
        var quiz = new Quiz { CourseId = courseId, Title = title, Topic = topic, QuestionsJson = payload, IsPublished = true };
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync(ct);
        await notifications.NotifyStudentsAsync("assessment", "New assessment", $"The assessment {quiz.Title} is ready in your course.", "/Dashboard#assignments", "quiz", quiz.Id.ToString(), courseId, ct);
        await db.SaveChangesAsync(ct);
        TempData["TeacherFeedback"] = $"Quiz \"{quiz.Title}\" published.";
        return Redirect("/Dashboard#curriculum");
    }

    [Authorize(Roles = "Teacher,Admin")]
    [HttpPost("TeacherCreateAssignment")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TeacherCreateAssignment(Guid courseId, string title, string description, DateTime dueAtLocal, CancellationToken ct)
    {
        var courseExists = await db.Courses.AnyAsync(c => c.Id == courseId, ct);
        title = title?.Trim() ?? string.Empty;
        var dueUtc = DateTime.SpecifyKind(dueAtLocal, DateTimeKind.Local).ToUniversalTime();
        if (!courseExists || title.Length < 2 || dueUtc <= DateTime.UtcNow)
        {
            TempData["TeacherFeedback"] = "Choose a course, enter an assignment title, and select a future due date.";
            return Redirect("/Dashboard#curriculum");
        }

        var item = new Assignment { CourseId = courseId, Title = title, Description = description?.Trim() ?? "", DueAtUtc = dueUtc, IsPublished = true };
        db.Assignments.Add(item);
        await db.SaveChangesAsync(ct);
        await notifications.NotifyStudentsAsync("assignment", "New assignment", $"{item.Title} is due {item.DueAtUtc.ToLocalTime():g}.", "/Dashboard#assignments", "assignment", item.Id.ToString(), courseId, ct);
        await db.SaveChangesAsync(ct);
        TempData["TeacherFeedback"] = $"Assignment \"{item.Title}\" posted.";
        return Redirect("/Dashboard#curriculum");
    }

    [Authorize(Roles = "Teacher,Admin")]
    [HttpPost("TeacherScheduleSession")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TeacherScheduleSession(Guid? courseId, string title, string type, DateTime startsAtLocal, string? accessNotes, CancellationToken ct)
    {
        title = title?.Trim() ?? string.Empty;
        type = string.IsNullOrWhiteSpace(type) ? "Accessibility session" : type.Trim();
        var startsUtc = DateTime.SpecifyKind(startsAtLocal, DateTimeKind.Local).ToUniversalTime();
        if (title.Length < 2 || (courseId.HasValue && !await db.Courses.AnyAsync(c => c.Id == courseId.Value, ct)))
        {
            TempData["TeacherFeedback"] = "Enter a valid session title.";
            return Redirect("/Dashboard#curriculum");
        }

        db.ScheduleEvents.Add(new ScheduleEvent
        {
            CourseId = courseId,
            Title = title,
            Type = type,
            StartsAtUtc = startsUtc,
            EndsAtUtc = startsUtc.AddHours(1),
            AccessNotes = accessNotes?.Trim()
        });
        await db.SaveChangesAsync(ct);
        TempData["TeacherFeedback"] = $"Session \"{title}\" scheduled.";
        return Redirect("/Dashboard#curriculum");
    }

    private async Task<TeacherDashboardViewModel> BuildTeacherDashboardAsync(string teacherId, CancellationToken ct)
    {
        var volunteerView = await BuildVolunteerDashboardAsync(teacherId, ct);
        var assignedIds = (await db.VolunteerStudentAssignments.AsNoTracking()
            .Where(a => a.VolunteerUserId == teacherId)
            .Select(a => a.StudentUserId)
            .ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);

        var roster = await BuildStudentRosterAsync(assignedIds, ct);
        var courseRows = await db.Courses.AsNoTracking()
            .OrderBy(c => c.Title)
            .Select(c => new
            {
                c.Id,
                c.Title,
                c.Subject,
                c.TargetClass,
                c.Description,
                c.IsPublished,
                LessonCount = db.Lessons.Count(l => l.CourseId == c.Id),
                QuizCount = db.Quizzes.Count(q => q.CourseId == c.Id),
                AssignmentCount = db.Assignments.Count(a => a.CourseId == c.Id),
                EnrolledCount = db.Enrollments.Count(e => e.CourseId == c.Id)
            })
            .ToListAsync(ct);

        var allEnrollments = await db.Enrollments.AsNoTracking().Select(e => new { e.UserId, e.CourseId }).ToListAsync(ct);
        var completedLessonsRows = await db.LearningActivities.AsNoTracking()
            .Where(a => a.IsCompleted && a.LessonId.HasValue && a.CourseId.HasValue)
            .Select(a => new { a.UserId, CourseId = a.CourseId!.Value, LessonId = a.LessonId!.Value })
            .Distinct()
            .ToListAsync(ct);

        var courses = courseRows.Select(c =>
        {
            var enrolledUsers = allEnrollments.Where(e => e.CourseId == c.Id).Select(e => e.UserId).Distinct().ToArray();
            var avgCompletion = 0;
            if (enrolledUsers.Length > 0 && c.LessonCount > 0)
            {
                var totalPct = enrolledUsers.Sum(uid =>
                {
                    var done = completedLessonsRows.Count(x => x.UserId == uid && x.CourseId == c.Id);
                    return (int)Math.Round(100d * done / c.LessonCount);
                });
                avgCompletion = (int)Math.Round((double)totalPct / enrolledUsers.Length);
            }

            return new TeacherCourseOverviewViewModel(
                c.Id, c.Title, c.Subject, c.TargetClass, c.Description, c.IsPublished,
                c.LessonCount, c.QuizCount, c.AssignmentCount, c.EnrolledCount, avgCompletion);
        }).ToList();

        var assignedRoster = roster.Where(r => r.IsAssignedToMe).ToList();
        var weeklyCohortMinutes = (assignedRoster.Count > 0 ? assignedRoster : roster).Sum(r => r.WeeklyStudyMinutes);
        var avgQuizScore = volunteerView.Reports.Count > 0
            ? (int)Math.Round(volunteerView.Reports.Average(r => r.Score))
            : 0;

        var todayLocal = DateTime.Now.Date;
        var weekStartLocal = todayLocal.AddDays(-6);
        var weekQueryStartUtc = weekStartLocal.AddDays(-1).ToUniversalTime();
        var studentNamesById = roster.ToDictionary(r => r.StudentId, r => r.FullName);
        var courseTitleById = courses.ToDictionary(c => c.Id, c => c.Title);

        var recentAttRows = await db.AttendanceRecords.AsNoTracking()
            .OrderByDescending(a => a.AttendanceDate)
            .ThenByDescending(a => a.RecordedAtUtc)
            .Take(25)
            .ToListAsync(ct);

        var todayAttRows = recentAttRows.Where(a => a.AttendanceDate.Date == todayLocal).ToList();
        var recentAttendance = recentAttRows.Select(a => new AttendanceRecordViewModel(
            a.Id,
            a.StudentUserId,
            studentNamesById.GetValueOrDefault(a.StudentUserId, "Student"),
            a.ClassLevel,
            a.CourseId.HasValue ? courseTitleById.GetValueOrDefault(a.CourseId.Value) : null,
            a.AttendanceDate,
            a.Status,
            a.Remarks)).ToList();

        var teacherAttDates = await db.AttendanceRecords.AsNoTracking()
            .Where(a => a.TeacherUserId == teacherId && a.RecordedAtUtc >= weekQueryStartUtc)
            .Select(a => new { a.AttendanceDate, a.RecordedAtUtc })
            .ToListAsync(ct);
        var coursesCreatedDates = await db.Courses.AsNoTracking()
            .Where(c => c.CreatedAtUtc >= weekQueryStartUtc)
            .Select(c => c.CreatedAtUtc)
            .ToListAsync(ct);
        var scheduleDates = await db.ScheduleEvents.AsNoTracking()
            .Where(s => s.StartsAtUtc >= weekQueryStartUtc && s.StartsAtUtc <= DateTime.UtcNow.AddDays(1))
            .Select(s => s.StartsAtUtc)
            .ToListAsync(ct);

        var teacherActivity = Enumerable.Range(0, 7).Select(offset =>
        {
            var date = weekStartLocal.AddDays(offset);
            var attCount = teacherAttDates.Count(a => a.AttendanceDate.Date == date || a.RecordedAtUtc.ToLocalTime().Date == date);
            var sessCount = scheduleDates.Count(d => d.ToLocalTime().Date == date);
            var contentCount = coursesCreatedDates.Count(d => d.ToLocalTime().Date == date);
            var score = (attCount == 0 && sessCount == 0 && contentCount == 0)
                ? 0
                : Math.Clamp(attCount * 10 + sessCount * 25 + contentCount * 25, 15, 100);
            return new TeacherActivityDayViewModel(date, sessCount, attCount, contentCount, score);
        }).ToList();

        return new TeacherDashboardViewModel
        {
            FullName = volunteerView.FullName,
            TotalStudentsCount = roster.Count,
            AssignedStudentsCount = volunteerView.Students.Count,
            TotalCoursesCount = courses.Count,
            TotalLessonsCount = courses.Sum(c => c.LessonCount),
            TotalQuizzesCount = courses.Sum(c => c.QuizCount),
            AverageQuizScore = avgQuizScore,
            WeeklyCohortMinutes = weeklyCohortMinutes,
            TodayPresentCount = todayAttRows.Count(a => a.Status is "Present" or "Late"),
            TodayAttendanceCount = todayAttRows.Count,
            AvailableClasses = SadacharClassCatalog.Options,
            TeacherActivity = teacherActivity,
            RecentAttendance = recentAttendance,
            Students = volunteerView.Students,
            StudentRoster = roster,
            Courses = courses,
            UpcomingActivities = volunteerView.UpcomingActivities,
            PendingSupportTasks = volunteerView.PendingSupportTasks,
            Reports = volunteerView.Reports,
            RecentActivities = volunteerView.RecentActivities,
            Notifications = volunteerView.Notifications,
            CourseEngagement = volunteerView.CourseEngagement
        };
    }

    private async Task<List<TeacherStudentRosterViewModel>> BuildStudentRosterAsync(HashSet<string> assignedIds, CancellationToken ct)
    {
        var studentUsers = await db.Users.AsNoTracking()
            .Where(u => u.IsActive && u.Role == UserRole.Student)
            .OrderBy(u => u.FullName)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                Email = u.Email ?? "",
                u.StudentCategory,
                u.ClassLevel,
                Disability = u.Disability.ToString(),
                u.ProfilePhotoUrl
            })
            .ToListAsync(ct);

        var studentIds = studentUsers.Select(u => u.Id).ToArray();
        var progressByStudent = await GetCourseProgressAsync(studentIds, ct);
        var weekStartUtc = DateTime.Now.Date.AddDays(-6).ToUniversalTime();
        var weeklySecByUser = await db.LearningActivities.AsNoTracking()
            .Where(a => studentIds.Contains(a.UserId) && a.OccurredAtUtc >= weekStartUtc)
            .GroupBy(a => a.UserId)
            .Select(g => new { UserId = g.Key, Seconds = g.Sum(a => a.ProgressSeconds) })
            .ToDictionaryAsync(x => x.UserId, x => x.Seconds, ct);

        var latestQuizByUser = await db.QuizAttempts.AsNoTracking()
            .Where(a => studentIds.Contains(a.UserId))
            .GroupBy(a => a.UserId)
            .Select(g => new { UserId = g.Key, Score = g.OrderByDescending(x => x.AttemptedAtUtc).Select(x => (int?)x.Score).FirstOrDefault() })
            .ToDictionaryAsync(x => x.UserId, x => x.Score, ct);

        var todayDate = DateTime.Now.Date;
        var attendanceByUser = await db.AttendanceRecords.AsNoTracking()
            .Where(a => studentIds.Contains(a.StudentUserId))
            .GroupBy(a => a.StudentUserId)
            .Select(g => new
            {
                UserId = g.Key,
                Total = g.Count(),
                Present = g.Count(x => x.Status == "Present" || x.Status == "Late")
            })
            .ToDictionaryAsync(x => x.UserId, x => x, ct);
        var todayStatusByUser = await db.AttendanceRecords.AsNoTracking()
            .Where(a => studentIds.Contains(a.StudentUserId) && a.AttendanceDate == todayDate)
            .OrderByDescending(a => a.RecordedAtUtc)
            .ToListAsync(ct);
        var latestTodayStatus = todayStatusByUser
            .GroupBy(a => a.StudentUserId)
            .ToDictionary(g => g.Key, g => g.First().Status);

        return studentUsers.Select(u =>
        {
            var suffix = u.Id.Replace("-", "", StringComparison.Ordinal).ToUpperInvariant();
            var studentCode = $"SDC-{(suffix.Length > 8 ? suffix[^8..] : suffix)}";
            var courses = progressByStudent.GetValueOrDefault(u.Id) ?? [];
            var totalLessons = courses.Sum(c => c.LessonCount);
            var completedLessons = courses.Sum(c => c.CompletedLessons);
            var avgProgress = totalLessons == 0 ? 0 : (int)Math.Round(100d * completedLessons / totalLessons);
            var att = attendanceByUser.GetValueOrDefault(u.Id);
            var attTotal = att?.Total ?? 0;
            var attPresent = att?.Present ?? 0;
            return new TeacherStudentRosterViewModel(
                u.Id,
                studentCode,
                u.FullName,
                u.Email,
                u.StudentCategory,
                u.ClassLevel,
                u.Disability,
                u.ProfilePhotoUrl,
                assignedIds.Contains(u.Id),
                courses.Count,
                avgProgress,
                (int)Math.Round(weeklySecByUser.GetValueOrDefault(u.Id) / 60d),
                latestQuizByUser.GetValueOrDefault(u.Id),
                attPresent,
                attTotal,
                attTotal == 0 ? 100 : (int)Math.Round(100d * attPresent / attTotal),
                latestTodayStatus.GetValueOrDefault(u.Id));
        }).ToList();
    }

    [Authorize(Roles = "Teacher,Volunteer")]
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
        var studentRoster = await BuildStudentRosterAsync([], ct);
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
            AssignmentCount = await db.VolunteerStudentAssignments.CountAsync(ct),
            StudentCourseDetails = studentCourseDetails,
            TeacherDetails = teacherDetails,
            StudentRoster = studentRoster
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
