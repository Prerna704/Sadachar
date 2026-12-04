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

public sealed record WeeklyLearningDayViewModel(
    DateTime DateUtc,
    long ActivitySeconds,
    int CompletedItemsCount = 0,
    int QuizzesCount = 0,
    int? AverageQuizScore = null,
    int PerformanceScore = 0);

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

public sealed record TopicPerformanceViewModel(
    string Topic,
    double AverageScore,
    int Attempts);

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

public sealed record CourseEngagementViewModel(
    string StudentName,
    string CourseTitle,
    int ActivityCount,
    int ProgressPercent,
    DateTime? LastViewedAtUtc,
    bool Completed);

public sealed class StudentDashboardViewModel
{
    public string FullName { get; init; } = string.Empty;
    public IReadOnlyList<CourseProgressViewModel> Courses { get; init; } = [];
    public IReadOnlyList<CourseCertificateSummaryViewModel> EarnedCertificates { get; init; } = [];
    public int EnrolledCourseCount => Courses.Count;
    public int CompletedCourseCount => Courses.Count(course =>
        course.LessonCount > 0 && course.CompletedLessons == course.LessonCount);
    public int EarnedCertificateCount => EarnedCertificates.Count;
    public int InProgressCourseCount => Courses.Count(course =>
        course.CompletedLessons > 0 && course.CompletedLessons < course.LessonCount);
    public int PendingAssignmentCount { get; init; }
    public int UpcomingAssessmentCount { get; init; }
    public IReadOnlyList<PendingAssignmentViewModel> PendingAssignments { get; init; } = [];
    public IReadOnlyList<UpcomingAssessmentViewModel> UpcomingAssessments { get; init; } = [];
    public IReadOnlyList<WeeklyLearningDayViewModel> WeeklyActivity { get; init; } = [];
    public IReadOnlyList<StudentQuizScoreViewModel> RecentQuizScores { get; init; } = [];
    public IReadOnlyList<TopicPerformanceViewModel> TopicPerformance { get; init; } = [];
    public IReadOnlyDictionary<Guid, int> CourseStudyMinutes { get; init; } = new Dictionary<Guid, int>();
    public IReadOnlyList<LearningRecommendationViewModel> Recommendations { get; init; } = [];
    public IReadOnlyList<DashboardActivityViewModel> RecentActivities { get; init; } = [];
    public IReadOnlyList<AnnouncementViewModel> Announcements { get; init; } = [];
    public int ResourceCount { get; init; }
    public int OpenSupportTicketCount { get; init; }
    public int OverallProgress { get; init; }
    public double LearningHours { get; init; }
    public int AttendancePresentCount { get; init; }
    public int AttendanceTotalCount { get; init; }
    public int AttendanceRatePercent => AttendanceTotalCount == 0
        ? 100
        : (int)Math.Round(100d * AttendancePresentCount / AttendanceTotalCount);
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
    public IReadOnlyList<CourseEngagementViewModel> CourseEngagement { get; init; } = [];
}

public sealed class TeacherDashboardViewModel
{
    public string FullName { get; init; } = string.Empty;
    public int TotalStudentsCount { get; init; }
    public int AssignedStudentsCount { get; init; }
    public int TotalCoursesCount { get; init; }
    public int TotalLessonsCount { get; init; }
    public int TotalQuizzesCount { get; init; }
    public int AverageQuizScore { get; init; }
    public int WeeklyCohortMinutes { get; init; }
    public int TodayPresentCount { get; init; }
    public int TodayAttendanceCount { get; init; }
    public IReadOnlyList<string> AvailableClasses { get; init; } = [];
    public IReadOnlyList<TeacherActivityDayViewModel> TeacherActivity { get; init; } = [];
    public IReadOnlyList<AttendanceRecordViewModel> RecentAttendance { get; init; } = [];
    public IReadOnlyList<DashboardStudentViewModel> Students { get; init; } = [];
    public IReadOnlyList<TeacherStudentRosterViewModel> StudentRoster { get; init; } = [];
    public IReadOnlyList<TeacherCourseOverviewViewModel> Courses { get; init; } = [];
    public IReadOnlyList<ScheduleItemViewModel> UpcomingActivities { get; init; } = [];
    public IReadOnlyList<SupportTaskViewModel> PendingSupportTasks { get; init; } = [];
    public IReadOnlyList<AssessmentReportViewModel> Reports { get; init; } = [];
    public IReadOnlyList<DashboardActivityViewModel> RecentActivities { get; init; } = [];
    public IReadOnlyList<AnnouncementViewModel> Notifications { get; init; } = [];
    public IReadOnlyList<CourseEngagementViewModel> CourseEngagement { get; init; } = [];
}

public sealed record TeacherActivityDayViewModel(
    DateTime DateLocal,
    int SessionsCount,
    int AttendanceMarkedCount,
    int ContentItemsCount,
    int ActivityScore);

public sealed record AttendanceRecordViewModel(
    Guid Id,
    string StudentId,
    string StudentName,
    string ClassLevel,
    string? CourseTitle,
    DateTime AttendanceDate,
    string Status,
    string? Remarks);

public sealed record TeacherStudentRosterViewModel(
    string StudentId,
    string StudentCode,
    string FullName,
    string Email,
    string StudentCategory,
    string ClassLevel,
    string Disability,
    string? ProfilePhotoUrl,
    bool IsAssignedToMe,
    int EnrolledCoursesCount,
    int AverageProgressPercent,
    int WeeklyStudyMinutes,
    int? LatestQuizScore,
    int AttendancePresentCount,
    int AttendanceTotalCount,
    int AttendanceRatePercent,
    string? TodayStatus = null);

public sealed record TeacherCourseOverviewViewModel(
    Guid Id,
    string Title,
    string Subject,
    string TargetClass,
    string Description,
    bool IsPublished,
    int LessonCount,
    int QuizCount,
    int AssignmentCount,
    int EnrolledCount,
    int AverageCompletionPercent);

public sealed class AdminDashboardViewModel
{
    public int TotalStudents { get; init; }
    public int TotalParents { get; init; }
    public int TotalTeachers { get; init; }
    public int TotalCourses { get; init; }
    public int ActiveEnrollments { get; init; }
    public int PendingGrievances { get; init; }
    public int ResolvedGrievances { get; init; }
    public int ResourceCount { get; init; }
    public int AssignmentCount { get; init; }
    public IReadOnlyList<AdminUserSummaryViewModel> RecentUsers { get; init; } = [];
    public IReadOnlyList<CourseEngagementViewModel> StudentCourseDetails { get; init; } = [];
    public IReadOnlyList<AdminTeacherSummaryViewModel> TeacherDetails { get; init; } = [];
    public IReadOnlyList<TeacherStudentRosterViewModel> StudentRoster { get; init; } = [];
}

public sealed record AdminUserSummaryViewModel(string FullName, string Email, string Role, DateTime CreatedAtUtc, bool IsActive);
public sealed record AdminTeacherSummaryViewModel(string FullName, string Email, int AssignedStudentCount, bool IsActive);

public sealed record LessonDetailsViewModel(
    string CourseTitle,
    Guid CourseId,
    Guid Id,
    string Title,
    string Content,
    string LearningObjectives,
    int DurationMinutes,
    string? VideoUrl,
    string? TranscriptUrl,
    bool IsCompleted,
    int CourseProgress,
    int CompletedLessons,
    int TotalLessons,
    Guid? PreviousLessonId,
    Guid? NextLessonId,
    IReadOnlyList<LessonOutlineItem> Lessons,
    IReadOnlyList<LessonResourceItem> Resources,
    IReadOnlyList<LessonQuizItem> Quizzes);

public sealed record LessonOutlineItem(Guid Id, string Title, bool IsCompleted);
public sealed record LessonResourceItem(string Title, string Description, string Type, string? FileUrl, string? FileName);
public sealed record LessonQuizItem(Guid Id, string Title, string Topic);

public sealed record CourseCertificateViewModel(
    string StudentName,
    string CourseTitle,
    DateTime CompletedAtUtc,
    string VerificationId);

public sealed record CourseCertificateSummaryViewModel(
    Guid CourseId,
    string CourseTitle,
    DateTime CompletedAtUtc,
    string VerificationId);

public sealed record CertificateVerificationViewModel(
    bool IsValid,
    string VerificationId,
    string? StudentName,
    string? CourseTitle,
    DateTime? CompletedAtUtc);
