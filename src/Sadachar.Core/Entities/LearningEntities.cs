using System.ComponentModel.DataAnnotations;

namespace Sadachar.Core.Entities;

public class Course
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(160)] public string Title { get; set; } = string.Empty;
    [MaxLength(100)] public string Subject { get; set; } = string.Empty;
    [MaxLength(60)] public string TargetClass { get; set; } = "All Classes";
    [MaxLength(2000)] public string Description { get; set; } = string.Empty;
    public bool IsPublished { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
    public ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();
}

public class Lesson
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CourseId { get; set; }
    [MaxLength(160)] public string Title { get; set; } = string.Empty;
    [MaxLength(20000)] public string Content { get; set; } = string.Empty;
    [MaxLength(4000)] public string LearningObjectives { get; set; } = string.Empty;
    public int Order { get; set; }
    public int DurationMinutes { get; set; }
    [MaxLength(1000)] public string? VideoUrl { get; set; }
    [MaxLength(1000)] public string? TranscriptUrl { get; set; }
    public Course? Course { get; set; }
}

public class LearningResource
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? CourseId { get; set; }
    [MaxLength(200)] public string Title { get; set; } = string.Empty;
    [MaxLength(1000)] public string Description { get; set; } = string.Empty;
    [MaxLength(60)] public string Type { get; set; } = "Study guide";
    [MaxLength(100)] public string Category { get; set; } = string.Empty;
    [MaxLength(100)] public string Subject { get; set; } = string.Empty;
    [MaxLength(20)] public string Difficulty { get; set; } = "Beginner";
    public int EstimatedMinutes { get; set; } = 15;
    [MaxLength(1000)] public string? FileUrl { get; set; }
    [MaxLength(260)] public string? FileName { get; set; }
    [MaxLength(1000)] public string? TranscriptUrl { get; set; }
    [MaxLength(1000)] public string? ThumbnailUrl { get; set; }
    [MaxLength(500)] public string? AccessibilityNotes { get; set; }
    public bool IsPublished { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class ResourceCategory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(100)] public string Name { get; set; } = string.Empty;
    [MaxLength(500)] public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public static class LearningResourceCategoryNames
{
    public static readonly string[] Library =
    [
        "PDF Notes",
        "E-books",
        "Video Tutorials",
        "NPTEL Resources",
        "External Learning Links",
        "Study Materials"
    ];
}

public class Enrollment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
    public Guid CourseId { get; set; }
    public DateTime EnrolledAtUtc { get; set; } = DateTime.UtcNow;
    public ApplicationUser? User { get; set; }
    public Course? Course { get; set; }
}

public class ParentStudentLink
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(450)] public string ParentUserId { get; set; } = string.Empty;
    [MaxLength(450)] public string StudentUserId { get; set; } = string.Empty;
    public DateTime LinkedAtUtc { get; set; } = DateTime.UtcNow;
}

public class VolunteerStudentAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(450)] public string VolunteerUserId { get; set; } = string.Empty;
    [MaxLength(450)] public string StudentUserId { get; set; } = string.Empty;
    public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;
}

public class LearningActivity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
    public Guid? CourseId { get; set; }
    public Guid? LessonId { get; set; }
    public Guid? ResourceId { get; set; }
    [MaxLength(40)] public string Type { get; set; } = "lesson";
    public int ProgressSeconds { get; set; }
    public int? MediaPositionSeconds { get; set; }
    public int? ProgressPercent { get; set; }
    public int? Score { get; set; }
    public bool IsCompleted { get; set; }
    [MaxLength(100)] public string? Topic { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}

public class ResourceBookmark
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
    public Guid ResourceId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class LessonBookmark
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
    public Guid LessonId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class AccessibilityPreference
{
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
    public int FontSize { get; set; } = 100;
    [MaxLength(20)] public string FontFamily { get; set; } = "default";
    [MaxLength(20)] public string Theme { get; set; } = "light";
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

public class Announcement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(180)] public string Title { get; set; } = string.Empty;
    [MaxLength(3000)] public string Body { get; set; } = string.Empty;
    public DateTime PublishedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsPublished { get; set; } = true;
}

public class AnnouncementRead
{
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
    public Guid AnnouncementId { get; set; }
    public DateTime ReadAtUtc { get; set; } = DateTime.UtcNow;
}

public class ScheduleEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(450)] public string? UserId { get; set; }
    public Guid? CourseId { get; set; }
    [MaxLength(180)] public string Title { get; set; } = string.Empty;
    [MaxLength(40)] public string Type { get; set; } = "Class";
    [MaxLength(500)] public string? AccessNotes { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
}

public class Assignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CourseId { get; set; }
    [MaxLength(180)] public string Title { get; set; } = string.Empty;
    [MaxLength(3000)] public string Description { get; set; } = string.Empty;
    public DateTime DueAtUtc { get; set; }
    public bool IsPublished { get; set; }
}

public class AssignmentSubmission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
    public Guid AssignmentId { get; set; }
    [MaxLength(10000)] public string SubmissionText { get; set; } = string.Empty;
    public DateTime SubmittedAtUtc { get; set; } = DateTime.UtcNow;
    public int? Score { get; set; }
}

public class Quiz
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CourseId { get; set; }
    [MaxLength(180)] public string Title { get; set; } = string.Empty;
    [MaxLength(100)] public string Topic { get; set; } = string.Empty;
    [MaxLength(30000)] public string QuestionsJson { get; set; } = "[]";
    public bool IsPublished { get; set; }
}

public class QuizAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
    public Guid QuizId { get; set; }
    public int Score { get; set; }
    public DateTime AttemptedAtUtc { get; set; } = DateTime.UtcNow;
}

public class CourseCertificate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(32)] public string VerificationId { get; set; } = string.Empty;
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
    public Guid CourseId { get; set; }
    [MaxLength(200)] public string StudentName { get; set; } = string.Empty;
    [MaxLength(160)] public string CourseTitle { get; set; } = string.Empty;
    public DateTime CompletedAtUtc { get; set; }
    public DateTime IssuedAtUtc { get; set; } = DateTime.UtcNow;
}

public static class SadacharClassCatalog
{
    public static readonly string[] Options =
    [
        "All Classes",
        "Class 6",
        "Class 7",
        "Class 8",
        "Class 9",
        "Class 10",
        "Class 11",
        "Class 12",
        "UG / College"
    ];
}

public class AttendanceRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(450)] public string StudentUserId { get; set; } = string.Empty;
    [MaxLength(450)] public string TeacherUserId { get; set; } = string.Empty;
    public Guid? CourseId { get; set; }
    [MaxLength(60)] public string ClassLevel { get; set; } = "All Classes";
    public DateTime AttendanceDate { get; set; }
    [MaxLength(20)] public string Status { get; set; } = "Present";
    [MaxLength(300)] public string? Remarks { get; set; }
    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
}
