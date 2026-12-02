namespace Sadachar.Web.ViewModels;

public sealed record LessonProgressViewModel(
    Guid Id,
    string Title,
    int Order,
    int DurationMinutes,
    string? VideoUrl,
    string? TranscriptUrl,
    bool IsCompleted);

public sealed record CourseProgressViewModel(
    Guid Id,
    string Title,
    string Subject,
    int LessonCount,
    int CompletedLessons,
    int ProgressPercent,
    IReadOnlyList<LessonProgressViewModel> Lessons);

public sealed record DashboardActivityViewModel(
    string StudentName,
    string Action,
    string CourseTitle,
    string? Topic,
    DateTime OccurredAtUtc);

public sealed record WeeklyLearningDayViewModel(DateTime DateUtc, long ActivitySeconds);

public sealed record PendingAssignmentViewModel(
    Guid Id,
    string Title,
    string CourseTitle,
    DateTime DueAtUtc);

public sealed record UpcomingAssessmentViewModel(
    Guid Id,
    string Title,
    string Type,
    DateTime StartsAtUtc,
    string? CourseTitle,
    string? AccessNotes);

public sealed record StudentQuizScoreViewModel(
    string Title,
    string Topic,
    int Score,
    DateTime AttemptedAtUtc);

public sealed record LearningRecommendationViewModel(
    string Title,
    string Description,
    string ActionLabel,
    string ActionHref);

public sealed record AssessmentReportViewModel(
    string StudentName,
    string Title,
    string Topic,
    int Score,
    DateTime AttemptedAtUtc);

public sealed record AnnouncementViewModel(
    Guid Id,
    string Title,
    string Body,
    DateTime PublishedAtUtc,
    bool IsRead,
    int UnreadChildren = 0);

public sealed record ScheduleItemViewModel(
    string Title,
    string Type,
    DateTime StartsAtUtc,
    string? StudentName,
    string? AccessNotes);

public sealed record SupportTaskViewModel(
    Guid TicketId,
    string Status,
    DateTime CreatedAt,
    DateTime SLAExpiryDateTime,
    string StudentName);

public sealed record DashboardStudentViewModel(
    string FullName,
    IReadOnlyList<CourseProgressViewModel> Courses);

public sealed class StudentDashboardViewModel
{
    public string FullName { get; init; } = string.Empty;
    public IReadOnlyList<CourseProgressViewModel> Courses { get; init; } = [];
    public int EnrolledCourseCount => Courses.Count;
    public int CompletedCourseCount => Courses.Count(course =>
        course.LessonCount > 0 && course.CompletedLessons == course.LessonCount);
    public int InProgressCourseCount => Courses.Count(course =>
        course.CompletedLessons > 0 && course.CompletedLessons < course.LessonCount);
    public int PendingAssignmentCount { get; init; }
    public int UpcomingAssessmentCount { get; init; }
    public IReadOnlyList<PendingAssignmentViewModel> PendingAssignments { get; init; } = [];
    public IReadOnlyList<UpcomingAssessmentViewModel> UpcomingAssessments { get; init; } = [];
    public IReadOnlyList<WeeklyLearningDayViewModel> WeeklyActivity { get; init; } = [];
    public IReadOnlyList<StudentQuizScoreViewModel> RecentQuizScores { get; init; } = [];
    public IReadOnlyList<LearningRecommendationViewModel> Recommendations { get; init; } = [];
    public IReadOnlyList<DashboardActivityViewModel> RecentActivities { get; init; } = [];
    public IReadOnlyList<AnnouncementViewModel> Announcements { get; init; } = [];
    public int ResourceCount { get; init; }
    public int OpenSupportTicketCount { get; init; }
    public int OverallProgress { get; init; }
    public double LearningHours { get; init; }
}

public sealed class ParentDashboardViewModel
{
    public string FullName { get; init; } = string.Empty;
    public IReadOnlyList<DashboardStudentViewModel> Children { get; init; } = [];
    public IReadOnlyList<AssessmentReportViewModel> Reports { get; init; } = [];
    public IReadOnlyList<DashboardActivityViewModel> RecentActivities { get; init; } = [];
    public IReadOnlyList<AnnouncementViewModel> Notifications { get; init; } = [];
}

public sealed class VolunteerDashboardViewModel
{
    public string FullName { get; init; } = string.Empty;
    public IReadOnlyList<DashboardStudentViewModel> Students { get; init; } = [];
    public IReadOnlyList<ScheduleItemViewModel> UpcomingActivities { get; init; } = [];
    public IReadOnlyList<SupportTaskViewModel> PendingSupportTasks { get; init; } = [];
    public IReadOnlyList<AssessmentReportViewModel> Reports { get; init; } = [];
    public IReadOnlyList<DashboardActivityViewModel> RecentActivities { get; init; } = [];
    public IReadOnlyList<AnnouncementViewModel> Notifications { get; init; } = [];
}

public sealed record LessonDetailsViewModel(
    string CourseTitle,
    Guid CourseId,
    Guid Id,
    string Title,
    string Content,
    int DurationMinutes,
    string? VideoUrl,
    string? TranscriptUrl,
    bool IsCompleted);

public sealed record CourseCertificateViewModel(
    string StudentName,
    string CourseTitle,
    DateTime CompletedAtUtc);
