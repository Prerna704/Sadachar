using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Sadachar.Core.Entities;
using Sadachar.Core.Enums;
using Sadachar.Infrastructure.Data;
using System.Text.Json;

namespace Sadachar.Web.Services;

/// <summary>
/// Idempotent startup seeder that ensures courses, lessons (with YouTube links),
/// study materials, quizzes, assignments, schedules, announcements, role links,
/// and compliance/conduct records are populated in the database.
/// </summary>
public static class DatabaseEcosystemSeeder
{
    public static async Task SeedAsync(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        CancellationToken cancellationToken = default)
    {
        // 1. Ensure Identity Roles exist & sync AspNetUserRoles
        string[] canonicalRoles = ["Student", "Teacher", "Admin", "Parent"];
        foreach (var roleName in canonicalRoles)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
                await roleManager.CreateAsync(new IdentityRole(roleName));
        }

        var allUsers = await db.Users.ToListAsync(cancellationToken);
        foreach (var user in allUsers)
        {
            var roleName = user.Role == UserRole.Volunteer ? "Teacher" : user.Role.ToString();
            if (canonicalRoles.Contains(roleName) && !await userManager.IsInRoleAsync(user, roleName))
            {
                await userManager.AddToRoleAsync(user, roleName);
            }

            if (!await db.AccessibilityPreferences.AnyAsync(p => p.UserId == user.Id, cancellationToken))
            {
                db.AccessibilityPreferences.Add(new AccessibilityPreference
                {
                    UserId = user.Id,
                    FontSize = 100,
                    FontFamily = user.Disability == DisabilityType.SpecificLearningDisability ? "dyslexia" : "default",
                    Theme = "light",
                    LineSpacing = 1.6m,
                    ReadAloud = true
                });
            }
        }
        await db.SaveChangesAsync(cancellationToken);

        // 2. Ensure core Courses exist
        var defaultCourses = new[]
        {
            new Course
            {
                Title = "Data Structures",
                Subject = "Computer Science",
                Description = "Foundational algorithms, pointers, arrays, stacks, queues, linked lists, and trees with accessible visual diagrams.",
                IsPublished = true
            },
            new Course
            {
                Title = "Database Systems",
                Subject = "Computer Science",
                Description = "Relational database concepts, SQL queries, schema normalization, indexing, and transaction management.",
                IsPublished = true
            },
            new Course
            {
                Title = "Web Technologies",
                Subject = "Computer Science",
                Description = "HTML5 semantics, modern CSS, JavaScript, responsive layouts, and WCAG 2.2 AA accessibility guidelines.",
                IsPublished = true
            },
            new Course
            {
                Title = "Digital Literacy",
                Subject = "Computer Science",
                Description = "Essential digital skills, internet safety, assistive technologies, screen readers, and accessibility standards.",
                IsPublished = true
            },
            new Course
            {
                Title = "Communication Skills",
                Subject = "Communication",
                Description = "Effective verbal, non-verbal, and accessible written communication across academic and professional contexts.",
                IsPublished = true
            }
        };

        foreach (var c in defaultCourses)
        {
            if (!await db.Courses.AnyAsync(existing => existing.Title == c.Title, cancellationToken))
                db.Courses.Add(c);
        }
        await db.SaveChangesAsync(cancellationToken);

        var courses = await db.Courses.Include(c => c.Lessons).ToListAsync(cancellationToken);

        // 3. Seed Lessons (with real YouTube video URLs) for any course that has 0 lessons
        var lessonTemplates = new Dictionary<string, (string Title, string Content, string Objectives, int Minutes, string VideoUrl)[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Data Structures"] =
            [
                ("Arrays & Memory Representation",
                 "An array stores elements of the same data type in contiguous memory locations. Indexing allows O(1) random access by calculating baseAddress + index * elementSize.\n\nKey takeaway: Arrays excel at fast lookups, while insertions or deletions in the middle require shifting elements.",
                 "Understand contiguous memory allocation\nAnalyze O(1) index access vs O(n) insertion\nImplement basic array traversal and search",
                 18, "https://www.youtube.com/watch?v=RBSGKlAvoiM"),
                ("Linked Lists: Insertion & Traversal",
                 "A linked list stores items in sequential nodes. Each node holds a data value and a pointer reference to the next node.\n\nTo insert at the head, create a new node and point it to the old head, then update the head reference.",
                 "Compare singly linked lists with arrays\nTrace head and tail node insertions\nUnderstand dynamic memory pointers",
                 22, "https://www.youtube.com/watch?v=njTh_OwMljA"),
                ("Stacks, Queues & Recursion",
                 "Stacks follow Last-In First-Out (LIFO) semantics via push and pop operations, whereas Queues follow First-In First-Out (FIFO) via enqueue and dequeue.\n\nFunction call stacks enable recursion and backtracking algorithms.",
                 "Differentiate LIFO stacks from FIFO queues\nTrace recursive call frames\nApply stacks to expression evaluation",
                 20, "https://www.youtube.com/watch?v=wjI1WNcIntg")
            ],
            ["Database Systems"] =
            [
                ("Relational Model & ER Diagrams",
                 "Relational databases organize information into tables (relations) made of rows (tuples) and columns (attributes). Primary keys uniquely identify rows, while foreign keys preserve referential integrity across tables.",
                 "Design entity-relationship diagrams\nDefine primary and foreign key constraints\nMap entities into normalized tables",
                 20, "https://www.youtube.com/watch?v=HXV3zeQKqGY"),
                ("SQL Queries, Joins & Filtering",
                 "Structured Query Language (SQL) provides SELECT, WHERE, JOIN, GROUP BY, and HAVING clauses to query and aggregate relational data reliably.",
                 "Write SELECT queries with WHERE filters\nCombine related tables using INNER and LEFT JOIN\nSummarize data using GROUP BY",
                 25, "https://www.youtube.com/watch?v=7S_tz1z_5bA"),
                ("Normalization (1NF, 2NF, 3NF)",
                 "Normalization eliminates redundant data and update anomalies. First Normal Form ensures atomic values; Second Normal Form removes partial dependencies; Third Normal Form removes transitive dependencies.",
                 "Eliminate repeating groups in 1NF\nIdentify functional dependencies for 2NF and 3NF\nBalance normalization with query performance",
                 19, "https://www.youtube.com/watch?v=GFQaEYEc8_8")
            ],
            ["Web Technologies"] =
            [
                ("Semantic HTML5 & Landmarks",
                 "Semantic elements such as <header>, <nav>, <main>, <article>, and <footer> communicate document structure directly to assistive technologies and screen readers.",
                 "Structure pages using semantic landmarks\nProvide proper heading hierarchy (H1-H3)\nWrite descriptive alt text for images",
                 16, "https://www.youtube.com/watch?v=kUMe1FH4CHE"),
                ("Responsive CSS & High Contrast",
                 "Modern CSS Grid and Flexbox adapt layouts smoothly across desktop, tablet, and mobile viewports while CSS custom properties enable light, dark, and high-contrast accessible themes.",
                 "Build fluid layouts with CSS Grid and Flexbox\nMeet WCAG 2.2 AA contrast ratios (4.5:1)\nSupport prefers-reduced-motion",
                 22, "https://www.youtube.com/watch?v=OXGznpKZ_sA"),
                ("WCAG 2.2 AA & ARIA Best Practices",
                 "WCAG 2.2 rests on four principles: Perceivable, Operable, Understandable, and Robust (POUR). Always prefer native HTML controls before adding ARIA attributes.",
                 "Apply POUR accessibility principles\nEnsure 44x44px touch targets and visible focus rings\nUse aria-live regions for dynamic updates",
                 24, "https://www.youtube.com/watch?v=e2nkq3h1P68")
            ],
            ["Digital Literacy"] =
            [
                ("Screen Readers & Keyboard Navigation",
                 "Keyboard-first navigation uses Tab, Shift+Tab, Enter, Space, and Arrow keys so learners with visual or motor impairments can operate every control independently.",
                 "Navigate web apps without a mouse\nUnderstand NVDA and screen reader announcements\nUse skip links and focus indicators",
                 15, "https://www.youtube.com/watch?v=3f31oufqFSM"),
                ("Assistive Tools & Adaptive Reading",
                 "Adaptive reading settings—including Lexend/OpenDyslexic fonts, adjustable line spacing, high contrast themes, and text-to-speech—remove reading barriers.",
                 "Customize text size and line spacing\nEnable synchronized text-to-speech\nSelect dyslexia-friendly typography",
                 14, "https://www.youtube.com/watch?v=cO6r6r5x8pI"),
                ("Online Safety & DPDP Act 2023 Privacy",
                 "India's Digital Personal Data Protection (DPDP) Act 2023 protects student personal data through purpose limitation, consent, pseudonymization, and data minimization.",
                 "Recognize safe digital practices\nUnderstand student data rights under DPDP 2023\nReport cyberbullying or ableist conduct safely",
                 17, "https://www.youtube.com/watch?v=aO858HyKI VAT".Replace(" ", ""))
            ],
            ["Communication Skills"] =
            [
                ("Active Listening & Inclusive Dialogue",
                 "Inclusive communication values clarity, patience, respectful language, and multi-modal expression so every student participates with dignity.",
                 "Practice active, empathetic listening\nAvoid ableist idioms and exclusionary phrasing\nProvide clear multi-format instructions",
                 15, "https://www.youtube.com/watch?v=HAnw168huqA"),
                ("Accessible Presentations & Captions",
                 "Presentations become accessible when slides maintain high contrast, readable font sizes, spoken descriptions of visuals, and accurate live captions.",
                 "Design high-contrast, uncluttered slides\nDescribe charts verbally during talks\nVerify video captions and transcripts",
                 18, "https://www.youtube.com/watch?v=Iwpi1Lm6dFo"),
                ("Professional Writing & Plain Language",
                 "Plain language uses concise sentences, active voice, and logical headings so emails, reports, and study notes are easy to understand for everyone.",
                 "Write clear, structured academic emails\nApply plain-language formatting\nOrganize reports with descriptive headings",
                 16, "https://www.youtube.com/watch?v=vtIzMaLkCaM")
            ]
        };

        foreach (var course in courses)
        {
            if (course.Lessons.Count == 0 && lessonTemplates.TryGetValue(course.Title, out var templates))
            {
                for (int i = 0; i < templates.Length; i++)
                {
                    var t = templates[i];
                    db.Lessons.Add(new Lesson
                    {
                        CourseId = course.Id,
                        Title = t.Title,
                        Content = t.Content,
                        LearningObjectives = t.Objectives,
                        Order = i + 1,
                        DurationMinutes = t.Minutes,
                        VideoUrl = t.VideoUrl
                    });
                }
            }
        }
        await db.SaveChangesAsync(cancellationToken);

        // 4. Link YouTube Video Tutorial resources to their matching Courses so Lesson pages show course resources too
        var courseVideoMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Data Structures"] = "https://www.youtube.com/watch?v=RBSGKlAvoiM",
            ["Web Technologies"] = "https://www.youtube.com/watch?v=e2nkq3h1P68",
            ["Database Systems"] = "https://www.youtube.com/watch?v=HXV3zeQKqGY",
            ["Digital Literacy"] = "https://www.youtube.com/watch?v=3f31oufqFSM",
            ["Communication Skills"] = "https://www.youtube.com/watch?v=HAnw168huqA"
        };

        foreach (var course in courses)
        {
            if (courseVideoMappings.TryGetValue(course.Title, out var ytUrl))
            {
                var res = await db.LearningResources.FirstOrDefaultAsync(r => r.FileUrl == ytUrl, cancellationToken);
                if (res is not null && res.CourseId is null)
                {
                    res.CourseId = course.Id;
                }
            }
        }
        await db.SaveChangesAsync(cancellationToken);

        // 5. Seed Quizzes & Assignments for each Course if missing
        foreach (var course in courses)
        {
            if (!await db.Quizzes.AnyAsync(q => q.CourseId == course.Id, cancellationToken))
            {
                var questions = new[]
                {
                    new { Question = $"Which accessibility principle helps every learner access {course.Title} materials?", Options = new[] { "Perceivable & Operable design", "Hidden text only", "Mouse-only navigation", "Low-contrast grey text" }, CorrectOption = 0 },
                    new { Question = $"Why are captions and transcripts important in {course.Title} lectures?", Options = new[] { "They slow down playback", "They ensure hearing-impaired and all learners can follow along", "They remove headings", "They disable keyboard shortcuts" }, CorrectOption = 1 }
                };
                db.Quizzes.Add(new Quiz
                {
                    CourseId = course.Id,
                    Title = $"{course.Title} Mastery Check",
                    Topic = course.Subject,
                    QuestionsJson = JsonSerializer.Serialize(questions),
                    IsPublished = true
                });
            }

            if (!await db.Assignments.AnyAsync(a => a.CourseId == course.Id, cancellationToken))
            {
                db.Assignments.Add(new Assignment
                {
                    CourseId = course.Id,
                    Title = $"{course.Title} — Accessible Reflection Exercise",
                    Description = $"Submit a short plain-language summary of the key concepts learned in {course.Title} along with one accessibility improvement idea.",
                    DueAtUtc = DateTime.UtcNow.AddDays(10),
                    IsPublished = true
                });
            }
        }
        await db.SaveChangesAsync(cancellationToken);

        // 6. Seed Enrollments, Teacher-Student Assignments, and Parent-Student Links
        var students = allUsers.Where(u => u.Role == UserRole.Student && u.IsActive).ToList();
        var teachers = allUsers.Where(u => (u.Role == UserRole.Teacher || u.Role == UserRole.Volunteer) && u.IsActive).ToList();
        var parents = allUsers.Where(u => u.Role == UserRole.Parent && u.IsActive).ToList();

        foreach (var student in students)
        {
            // Enroll each student in at least the first 3 courses if they have fewer than 3 enrollments
            var existingCourseIds = await db.Enrollments
                .Where(e => e.UserId == student.Id)
                .Select(e => e.CourseId)
                .ToListAsync(cancellationToken);

            if (existingCourseIds.Count < 3)
            {
                foreach (var course in courses.Take(3))
                {
                    if (!existingCourseIds.Contains(course.Id))
                    {
                        db.Enrollments.Add(new Enrollment { UserId = student.Id, CourseId = course.Id });
                    }
                }
            }
        }
        await db.SaveChangesAsync(cancellationToken);

        if (teachers.Count > 0 && students.Count > 0 && !await db.VolunteerStudentAssignments.AnyAsync(cancellationToken))
        {
            var primaryTeacher = teachers.FirstOrDefault(t => t.Email == "teacher@accessed.local") ?? teachers[0];
            foreach (var student in students.Take(4))
            {
                db.VolunteerStudentAssignments.Add(new VolunteerStudentAssignment
                {
                    VolunteerUserId = primaryTeacher.Id,
                    StudentUserId = student.Id
                });
            }
            await db.SaveChangesAsync(cancellationToken);
        }

        if (parents.Count > 0 && students.Count > 0 && !await db.ParentStudentLinks.AnyAsync(cancellationToken))
        {
            var primaryStudent = students.FirstOrDefault(s => s.Email == "student@accessed.local") ?? students[0];
            foreach (var parent in parents)
            {
                db.ParentStudentLinks.Add(new ParentStudentLink
                {
                    ParentUserId = parent.Id,
                    StudentUserId = primaryStudent.Id
                });
            }
            await db.SaveChangesAsync(cancellationToken);
        }

        // 7. Seed Announcements & Schedule Events if empty
        if (!await db.Announcements.AnyAsync(cancellationToken))
        {
            db.Announcements.AddRange(
                new Announcement
                {
                    Title = "YouTube Video Lectures & Captioned Archives Added",
                    Body = "All core courses now feature embedded YouTube video tutorials with closed captions and downloadable study guides.",
                    PublishedAtUtc = DateTime.UtcNow.AddHours(-6),
                    IsPublished = true
                },
                new Announcement
                {
                    Title = "RPwD Act 2016 Compliance & 72-Hour Grievance SLA Active",
                    Body = "Accessibility barriers reported through the Support Portal are tracked automatically under a strict 72-hour resolution SLA.",
                    PublishedAtUtc = DateTime.UtcNow.AddDays(-1),
                    IsPublished = true
                }
            );
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.ScheduleEvents.AnyAsync(cancellationToken))
        {
            var firstCourse = courses.FirstOrDefault();
            db.ScheduleEvents.AddRange(
                new ScheduleEvent
                {
                    CourseId = firstCourse?.Id,
                    Title = "Live Accessible Lab: Data Structures & Screen Readers",
                    Type = "Accessibility session",
                    AccessNotes = "Ramp access confirmed · Room 204 · Live captions enabled",
                    StartsAtUtc = DateTime.UtcNow.AddDays(1).Date.AddHours(10),
                    EndsAtUtc = DateTime.UtcNow.AddDays(1).Date.AddHours(11)
                },
                new ScheduleEvent
                {
                    CourseId = courses.Skip(1).FirstOrDefault()?.Id,
                    Title = "Database Systems Assessment (Accommodated)",
                    Type = "Quiz",
                    AccessNotes = "+25% extra time approved for registered accessibility profiles",
                    StartsAtUtc = DateTime.UtcNow.AddDays(3).Date.AddHours(14),
                    EndsAtUtc = DateTime.UtcNow.AddDays(3).Date.AddHours(15)
                }
            );
            await db.SaveChangesAsync(cancellationToken);
        }

        // 8. Seed ComplianceLogs, ConductLogs (DPDP 2023), and GrievanceTickets if empty
        if (!await db.ComplianceLogs.AnyAsync(cancellationToken))
        {
            var auditor = allUsers.FirstOrDefault(u => u.Role == UserRole.Admin);
            db.ComplianceLogs.AddRange(
                new ComplianceLog
                {
                    MaterialId = "CSE-101-DS-MOD1",
                    MaterialTitle = "Data Structures: Linked Lists & Arrays (WCAG 2.2 AA)",
                    WcagScore = 94.00m,
                    IsRpwdCompliant = true,
                    AuditedAt = DateTime.UtcNow.AddDays(-2),
                    AuditRemarks = "Meets WCAG 2.2 Level AA contrast, ARIA landmarks, and alt-text standards.",
                    AuditorUserId = auditor?.Id
                },
                new ComplianceLog
                {
                    MaterialId = "WEB-202-HTML-MOD2",
                    MaterialTitle = "Web Technologies: Semantic HTML5 & Captioned Video",
                    WcagScore = 91.50m,
                    IsRpwdCompliant = true,
                    AuditedAt = DateTime.UtcNow.AddDays(-1),
                    AuditRemarks = "Full keyboard navigability and closed captions verified.",
                    AuditorUserId = auditor?.Id
                },
                new ComplianceLog
                {
                    MaterialId = "PHY-104-LAB-SCAN",
                    MaterialTitle = "Legacy Scanned Lab Sheet (Remediation Required)",
                    WcagScore = 62.00m,
                    IsRpwdCompliant = false,
                    AuditedAt = DateTime.UtcNow.AddDays(-3),
                    AuditRemarks = "Non-compliant under RPwD Act 2016 Section 40: lacks OCR text layer and alt text.",
                    AuditorUserId = auditor?.Id
                }
            );
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.ConductLogs.AnyAsync(cancellationToken))
        {
            db.ConductLogs.Add(new ConductLog
            {
                PseudonymizedUserHash = "8f3b14a67e9c5620df981e4ab612347890123456789abcdef0123456789abcde",
                IncidentType = IncidentType.ExclusionaryConduct,
                SanitizedContextSnippet = "Forum message flagged for exclusionary phrasing; personal identifiers [REDACTED_EMAIL] scrubbed under DPDP Act 2023.",
                AiConfidenceScore = 0.942m,
                FlaggedAtUtc = DateTime.UtcNow.AddDays(-2),
                DataRetentionExpiryUtc = DateTime.UtcNow.AddDays(88),
                IsReviewedByOmbudsman = false
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        // 9. Seed demo baseline activity ONLY for the built-in demo student account (never overwrite real learner metrics)
        var demoStudent = students.FirstOrDefault(s => string.Equals(s.Email, "student@accessed.local", StringComparison.OrdinalIgnoreCase));
        if (demoStudent is not null && courses.Count > 0)
        {
            var localToday = DateTime.Now.Date;
            var recentWindowStartUtc = localToday.AddDays(-6).ToUniversalTime();
            var hasDemoActivity = await db.LearningActivities.AnyAsync(
                a => a.UserId == demoStudent.Id && a.OccurredAtUtc >= recentWindowStartUtc,
                cancellationToken);

            if (!hasDemoActivity)
            {
                var lessonsByCourse = await db.Lessons.AsNoTracking().OrderBy(l => l.Order).ToListAsync(cancellationToken);
                var demoCourse = courses[0];
                var demoLesson = lessonsByCourse.FirstOrDefault(l => l.CourseId == demoCourse.Id);
                db.LearningActivities.AddRange(
                    new LearningActivity
                    {
                        UserId = demoStudent.Id,
                        CourseId = demoCourse.Id,
                        LessonId = demoLesson?.Id,
                        Type = "lesson",
                        ProgressSeconds = 900,
                        ProgressPercent = 100,
                        IsCompleted = demoLesson is not null,
                        Topic = demoCourse.Subject,
                        OccurredAtUtc = localToday.AddDays(-1).AddHours(16).ToUniversalTime()
                    },
                    new LearningActivity
                    {
                        UserId = demoStudent.Id,
                        CourseId = demoCourse.Id,
                        LessonId = demoLesson?.Id,
                        Type = "video",
                        ProgressSeconds = 1200,
                        ProgressPercent = 80,
                        IsCompleted = false,
                        Topic = demoCourse.Subject,
                        OccurredAtUtc = localToday.AddHours(11).ToUniversalTime()
                    }
                );
                await db.SaveChangesAsync(cancellationToken);
            }
        }
    }
}
