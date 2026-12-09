using gestaotcc.Infra.Gateways;
using iText.Kernel.Pdf;

namespace gestaotcc.Test.Platform;

public class PdfPlatformTests
{
    [Fact]
    public async Task HtmlPdfCanBeReadByPdfSharpOnCurrentPlatform()
    {
        var bytes = await new ITextGateway().ConvertHtmlToPdf(
            "<html><body><p>GradusFlow: teste de documento.</p></body></html>");
        Assert.True(bytes.Length > 100);
        using var stream = new MemoryStream(bytes);
        using var document = new PdfDocument(new PdfReader(stream));
        Assert.True(document.GetNumberOfPages() > 0);
    }
}
