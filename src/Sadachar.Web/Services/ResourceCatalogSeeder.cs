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
            new LearningResource { Title = "Class 6 Mathematics — Ganita Prakash", Description = "Official NCERT Class 6 Mathematics textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "Mathematics", FileUrl = "https://ncert.nic.in/textbook.php?fegp1=0-10" },
            new LearningResource { Title = "Class 6 Science — Curiosity", Description = "Official NCERT Class 6 Science textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "Science", FileUrl = "https://ncert.nic.in/textbook.php?fecu1=0-12" },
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
            new LearningResource { Title = "Class 10 English — First Flight", Description = "Official NCERT Class 10 English textbook. Read or download the chapter PDFs from the NCERT portal.", Type = "PDF study material", Category = "Study Materials", Subject = "English", FileUrl = "https://ncert.nic.in/textbook.php?jeff1=0-9" }
        };

        foreach (var resource in resources)
        {
            resource.IsPublished = true;
            if (!await db.LearningResources.AnyAsync(existing => existing.FileUrl == resource.FileUrl, cancellationToken))
                db.LearningResources.Add(resource);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
