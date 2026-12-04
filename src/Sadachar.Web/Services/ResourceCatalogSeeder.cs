using Microsoft.EntityFrameworkCore;
using Sadachar.Core.Entities;
using Sadachar.Infrastructure.Data;

namespace Sadachar.Web.Services;

public static class ResourceCatalogSeeder
{
    public static async Task SeedAsync(ApplicationDbContext db, CancellationToken cancellationToken = default)
    {
        foreach (var name in LearningResourceCategoryNames.Library)
        {
            if (!await db.ResourceCategories.AnyAsync(c => c.Name == name, cancellationToken))
                db.ResourceCategories.Add(new ResourceCategory { Name = name, Description = $"Published resources in the {name} library category." });
        }

        var resources = new[]
        {
            new LearningResource { Title = "Class 6 Mathematics — Ganita Prakash", Description = "Official NCERT Class 6 Mathematics textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "Mathematics", FileUrl = "https://ncert.nic.in/textbook.php?fegp1=0-10", TranscriptUrl = "https://www.youtube.com/watch?v=9G0m3w4y8Yk" },
            new LearningResource { Title = "Class 6 Science — Curiosity", Description = "Official NCERT Class 6 Science textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "Science", FileUrl = "https://ncert.nic.in/textbook.php?fecu1=0-12", TranscriptUrl = "https://www.youtube.com/watch?v=2X4Q9uK6iE0" },
            new LearningResource { Title = "Class 6 English — Poorvi", Description = "Official NCERT Class 6 English textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "English", FileUrl = "https://ncert.nic.in/textbook.php?fepr1=0-5" },
            new LearningResource { Title = "Class 7 Mathematics — Ganita Prakash", Description = "Official NCERT Class 7 Mathematics textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "Mathematics", FileUrl = "https://ncert.nic.in/textbook.php?gegp1=0-8" },
            new LearningResource { Title = "Class 7 Science — Curiosity", Description = "Official NCERT Class 7 Science textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "Science", FileUrl = "https://ncert.nic.in/textbook.php?gecu1=0-12" },
            new LearningResource { Title = "Class 7 English — Poorvi", Description = "Official NCERT Class 7 English textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "English", FileUrl = "https://ncert.nic.in/textbook.php?gepr1=0-5" },
            new LearningResource { Title = "Class 8 Mathematics — Ganita Prakash Part I", Description = "Official NCERT Class 8 Mathematics textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "Mathematics", FileUrl = "https://ncert.nic.in/textbook.php?hegp1=0-7" },
            new LearningResource { Title = "Class 8 Science — Curiosity", Description = "Official NCERT Class 8 Science textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "Science", FileUrl = "https://ncert.nic.in/textbook.php?hecu1=0-13" },
            new LearningResource { Title = "Class 8 English — Poorvi", Description = "Official NCERT Class 8 English textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "English", FileUrl = "https://ncert.nic.in/textbook.php?hepr1=0-5" },
            new LearningResource { Title = "Class 9 Mathematics — Ganita Manjari", Description = "Official NCERT Class 9 Mathematics textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "Mathematics", FileUrl = "https://ncert.nic.in/textbook.php?iemh1=0-8" },
            new LearningResource { Title = "Class 9 Science — Exploration", Description = "Official NCERT Class 9 Science textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "Science", FileUrl = "https://ncert.nic.in/textbook.php?iesc1=0-13" },
            new LearningResource { Title = "Class 9 English — Kaveri", Description = "Official NCERT Class 9 English textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "English", FileUrl = "https://ncert.nic.in/textbook.php?iebe1=0-8" },
            new LearningResource { Title = "Class 10 Mathematics", Description = "Official NCERT Class 10 Mathematics textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "Mathematics", FileUrl = "https://ncert.nic.in/textbook.php?jemh1=0-14" },
            new LearningResource { Title = "Class 10 Science", Description = "Official NCERT Class 10 Science textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "Science", FileUrl = "https://ncert.nic.in/textbook.php?jesc1=0-13" },
            new LearningResource { Title = "Class 10 English — First Flight", Description = "Official NCERT Class 10 English textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "English", FileUrl = "https://ncert.nic.in/textbook.php?jeff1=0-9" },

            // Curated YouTube Video Tutorials for Courses & Study Materials
            new LearningResource
            {
                Title = "Data Structures & Algorithms — Linked Lists & Arrays (YouTube)",
                Description = "Visual YouTube lecture covering arrays, linked lists, stacks, queues, and recursion with clear captions.",
                Type = "YouTube Video",
                Category = "Video Tutorials",
                Subject = "Computer Science",
                EstimatedMinutes = 25,
                AccessibilityNotes = "Auto-captions and structured transcript supported on YouTube.",
                FileUrl = "https://www.youtube.com/watch?v=RBSGKlAvoiM"
            },
            new LearningResource
            {
                Title = "Web Technologies — HTML, CSS & WCAG 2.2 Accessibility (YouTube)",
                Description = "Hands-on YouTube guide to semantic HTML5, modern responsive CSS, and WCAG 2.2 AA accessibility.",
                Type = "YouTube Video",
                Category = "Video Tutorials",
                Subject = "Web Technologies",
                EstimatedMinutes = 30,
                AccessibilityNotes = "Includes semantic code walkthroughs and screen-reader examples.",
                FileUrl = "https://www.youtube.com/watch?v=e2nkq3h1P68"
            },
            new LearningResource
            {
                Title = "Database Systems — Relational Databases, SQL & Normalization (YouTube)",
                Description = "Step-by-step YouTube video tutorial on relational schemas, SQL queries, indexing, and normalization.",
                Type = "YouTube Video",
                Category = "Video Tutorials",
                Subject = "Database Systems",
                EstimatedMinutes = 28,
                AccessibilityNotes = "Closed captions enabled; beginner-friendly pacing.",
                FileUrl = "https://www.youtube.com/watch?v=HXV3zeQKqGY"
            },
            new LearningResource
            {
                Title = "Digital Literacy — Assistive Tech & Screen Reader Essentials (YouTube)",
                Description = "Practical YouTube walkthrough of digital safety, assistive tools, keyboard navigation, and NVDA basics.",
                Type = "YouTube Video",
                Category = "Video Tutorials",
                Subject = "Digital Literacy",
                EstimatedMinutes = 18,
                AccessibilityNotes = "Demonstrates full keyboard-only workflows.",
                FileUrl = "https://www.youtube.com/watch?v=3f31oufqFSM"
            },
            new LearningResource
            {
                Title = "Communication Skills — Inclusive & Professional Communication (YouTube)",
                Description = "Guided YouTube session on effective verbal, non-verbal, and accessible written communication.",
                Type = "YouTube Video",
                Category = "Video Tutorials",
                Subject = "Communication",
                EstimatedMinutes = 20,
                AccessibilityNotes = "Clear audio narration with subtitles.",
                FileUrl = "https://www.youtube.com/watch?v=HAnw168huqA"
            }
        };

        foreach (var resource in resources)
        {
            resource.IsPublished = true;
            var existing = await db.LearningResources.FirstOrDefaultAsync(r => r.FileUrl == resource.FileUrl, cancellationToken);
            if (existing is null)
            {
                db.LearningResources.Add(resource);
            }
            else if (string.IsNullOrWhiteSpace(existing.TranscriptUrl) && !string.IsNullOrWhiteSpace(resource.TranscriptUrl))
            {
                existing.TranscriptUrl = resource.TranscriptUrl;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
