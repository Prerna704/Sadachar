using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Sadachar.Web.ViewModels;

namespace Sadachar.Web.Services;

public static class CourseCertificatePdfGenerator
{
    static CourseCertificatePdfGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static byte[] Generate(CourseCertificateViewModel certificate) =>
        Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(34);
                page.PageColor(Colors.White);
                page.Content()
                    .Border(3)
                    .BorderColor("#A99AE2")
                    .Padding(28)
                    .Column(column =>
                    {
                        column.Spacing(10);
                        column.Item().AlignCenter().Text("SADAACHAR")
                            .FontSize(18).Bold().FontColor("#59459A");
                        column.Item().AlignCenter().Text("EDUCATION WITHOUT BARRIERS")
                            .FontSize(9).FontColor("#625C76");
                        column.Item().PaddingTop(12).AlignCenter()
                            .Text("Certificate of Course Completion")
                            .FontSize(26).Bold().FontColor("#30284F");
                        column.Item().PaddingTop(16).AlignCenter()
                            .Text("This certificate recognizes that")
                            .FontSize(13).FontColor("#514C60");
                        column.Item().PaddingTop(4).AlignCenter().Text(certificate.StudentName)
                            .FontSize(30).Bold().FontColor("#4C3A8D");
                        column.Item().PaddingTop(4).AlignCenter()
                            .Text("has completed all recorded lessons in")
                            .FontSize(13).FontColor("#514C60");
                        column.Item().PaddingTop(4).AlignCenter().Text(certificate.CourseTitle)
                            .FontSize(22).Bold().FontColor("#4C3A8D");
                        column.Item().PaddingTop(18).Row(row =>
                        {
                            row.RelativeItem().AlignCenter().Text(text =>
                            {
                                text.Span("Completion date\n").Bold();
                                text.Span(certificate.CompletedAtUtc.ToLocalTime().ToString("D"));
                            });
                            row.RelativeItem().AlignCenter().Text(text =>
                            {
                                text.Span("Certificate ID\n").Bold();
                                text.Span(certificate.VerificationId);
                            });
                        });
                        column.Item().PaddingTop(12).AlignCenter()
                            .Text("Verify this certificate at /Certificates/Verify/" + certificate.VerificationId)
                            .FontSize(9).FontColor("#625C76");
                    });
            });
        }).GeneratePdf();
}
