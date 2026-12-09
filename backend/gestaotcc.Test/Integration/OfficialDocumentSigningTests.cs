using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using gestaotcc.Application.Gateways;
using gestaotcc.Application.Helpers;
using gestaotcc.WebApi.Config;
using iText.Bouncycastle.Crypto;
using iText.Bouncycastle.X509;
using iText.Commons.Bouncycastle.Cert;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;
using iText.Signatures;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace gestaotcc.Test.Integration;

public class OfficialDocumentSigningTests
{
    [Fact]
    public async Task Validate_RejectsMissingOrOversizedProofAndMissingTrustedRoot()
    {
        var pdf = CreatePdf("Anexo oficial");
        var users = Substitute.For<IUserGateway>();
        var provider = new EphemeralDataProtectionProvider();
        var trusted = CreateValidator(provider, users, trustedRoot: true);
        var untrusted = CreateValidator(provider, users, trustedRoot: false);
        var proof = trusted.Issue(1, 2, 3, pdf);

        Assert.Null(await trusted.Validate(1, 2, 3, null, pdf));
        Assert.Null(await trusted.Validate(1, 2, 3, new string('x', 4097), pdf));
        Assert.Null(await untrusted.Validate(1, 2, 3, proof, pdf));
        Assert.Null(await trusted.Validate(1, 2, 3, "invalid-proof", pdf));
        await users.DidNotReceive().FindById(Arg.Any<long>());
    }

    [Theory]
    [InlineData(9, 2, 3)]
    [InlineData(1, 9, 3)]
    [InlineData(1, 2, 9)]
    [InlineData(1, 2, 3)]
    public async Task Validate_RejectsMismatchedIssueIdentityOrPdfWithoutOriginalRevision(long tccId, long documentId, long userId)
    {
        var pdf = CreatePdf("Anexo oficial");
        var users = Substitute.For<IUserGateway>();
        var validator = CreateValidator(new EphemeralDataProtectionProvider(), users, trustedRoot: true);
        var proof = validator.Issue(1, 2, 3, pdf);

        Assert.Null(await validator.Validate(tccId, documentId, userId, proof, pdf));
        await users.DidNotReceive().FindById(Arg.Any<long>());
    }

    [Fact]
    public void OnlyFormValuesAreAppliedToTheOfficialTemplate()
    {
        const string template = "<h1>Anexo oficial</h1><input name='data_defesa'><textarea></textarea><input type='checkbox'>";
        var html = OfficialPdfFields.Render(template, ["valor divergente", "<em>entrada</em>", "true"],
            new Dictionary<string, string> { ["data_defesa"] = "04/12/2026" });
        Assert.Equal("<h1>Anexo oficial</h1>04/12/2026&lt;em&gt;entrada&lt;/em&gt;&#9745;", html);
    }

    [Fact]
    public void GenuineNewSignatureMustPreserveTheIssuedPdfAndPreviousSignatures()
    {
        var original = CreatePdf("Anexo oficial do projeto");
        var issued = new IssuedDocument(1, 2, 3, original.Length, Convert.ToHexString(SHA256.HashData(original)), null, null, null);
        var first = Sign(original, "signer1");
        var second = Sign(first, "signer2");

        Assert.True(OfficialDocumentSigning.HasOriginalRevision(first, issued));
        Assert.False(OfficialDocumentSigning.HasOriginalRevision(original, issued));
        Assert.False(OfficialDocumentSigning.HasOriginalRevision(Sign(CreatePdf("Outro projeto"), "signer1"), issued));
        Assert.True(IsSignedRevision(original, first), DescribeDifference(original, first));
        Assert.True(IsSignedRevision(first, second));
        Assert.False(IsSignedRevision(original, second));

        using var changed = new MemoryStream();
        using (var pdf = new PdfDocument(new PdfReader(new MemoryStream(original)), new PdfWriter(changed), new StampingProperties().UseAppendMode()))
        using (var document = new Document(pdf))
            document.Add(new Paragraph("Texto inserido depois da emissão"));
        var altered = Sign(changed.ToArray(), "signer1");
        Assert.True(OfficialDocumentSigning.HasOriginalRevision(altered, issued));
        Assert.False(IsSignedRevision(original, altered));
    }

    [Fact]
    public void CertificateMustIdentifyTheExpectedCpf()
    {
        using var rsa = RSA.Create(2048);
        using var certificate = CreateCertificate(rsa);
        Assert.True(OfficialDocumentSigning.CertificateMatches(certificate, "12345678909"));
        Assert.False(OfficialDocumentSigning.CertificateMatches(certificate, "11111111111"));
    }

    private static bool IsSignedRevision(byte[] original, byte[] signed)
    {
        using var oldPdf = new PdfDocument(new PdfReader(new MemoryStream(original)));
        using var updated = new PdfDocument(new PdfReader(new MemoryStream(signed)));
        return OfficialDocumentSigning.ReadNewSignature(oldPdf, updated) is not null;
    }

    private static string DescribeDifference(byte[] original, byte[] signed)
    {
        using var oldPdf = new PdfDocument(new PdfReader(new MemoryStream(original)));
        using var updated = new PdfDocument(new PdfReader(new MemoryStream(signed)));
        var compare = new iText.Kernel.Utils.CompareTool().DisableCachedPagesComparison();
        var validator = new SignatureUtil(updated);
        var name = validator.GetSignatureNames().Single();
        return $"Coverage: {validator.SignatureCoversWholeDocument(name)}, integrity: {validator.ReadSignatureData(name).VerifySignatureIntegrityAndAuthenticity()}, annotations: {updated.GetPage(1).GetAnnotations().Count}\n" +
            compare.CompareDictionariesByStructure(oldPdf.GetCatalog().GetPdfObject(), updated.GetCatalog().GetPdfObject(),
            [PdfName.Pages, PdfName.AcroForm, PdfName.DSS])?.GetReport() + "\n" +
            compare.CompareDictionariesByStructure(oldPdf.GetPage(1).GetPdfObject(), updated.GetPage(1).GetPdfObject(),
                [PdfName.Annots, PdfName.Parent])?.GetReport();
    }

    private static byte[] CreatePdf(string title)
    {
        using var output = new MemoryStream();
        using (var document = new Document(new PdfDocument(new PdfWriter(output))))
            document.Add(new Paragraph(title));
        return output.ToArray();
    }

    private static OfficialDocumentSigning CreateValidator(IDataProtectionProvider provider, IUserGateway users, bool trustedRoot)
    {
        var settings = new Dictionary<string, string?>();
        if (trustedRoot) settings["GovBrSigning:RootCertificateBase64"] = "configured";
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new OfficialDocumentSigning(provider, configuration, users, NullLogger<OfficialDocumentSigning>.Instance);
    }

    private static X509Certificate2 CreateCertificate(RSA rsa) => new CertificateRequest("CN=Pessoa de Teste:12345678909",
        rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

    private static byte[] Sign(byte[] original, string field)
    {
        using var output = new MemoryStream();
        using var rsa = RSA.Create(2048);
        using var certificate = CreateCertificate(rsa);
        var signingCertificate = new X509CertificateBC(new X509CertificateParser().ReadCertificate(certificate.RawData));
        var signingKey = new PrivateKeyBC(PrivateKeyFactory.CreateKey(rsa.ExportPkcs8PrivateKey()));
        using var input = new MemoryStream(original, writable: false);
        using var reader = new PdfReader(input);
        var signer = new PdfSigner(reader, output, new StampingProperties().UseAppendMode());
        signer.SetSignerProperties(new SignerProperties().SetFieldName(field).SetPageNumber(1).SetPageRect(new Rectangle(10, 10, 150, 35)));
        signer.SignDetached(new PrivateKeySignature(signingKey, "SHA-256"), new IX509Certificate[] { signingCertificate },
            null, null, null, 0, PdfSigner.CryptoStandard.CADES);
        return output.ToArray();
    }
}
