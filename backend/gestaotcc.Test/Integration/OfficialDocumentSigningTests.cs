using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using gestaotcc.Application.Gateways;
using gestaotcc.Application.Helpers;
using gestaotcc.Domain.Entities.User;
using gestaotcc.WebApi.Config;
using iText.Bouncycastle.Crypto;
using iText.Bouncycastle.X509;
using iText.Commons.Bouncycastle.Cert;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;
using iText.Signatures;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;

namespace gestaotcc.Test.Integration;

public class OfficialDocumentSigningTests
{
    private static readonly Lazy<(byte[] Original, byte[] Signed, byte[] Certificate)> SignedDocument = new(() =>
    {
        var original = CreatePdf("Anexo de teste");
        using var key = RSA.Create(2048);
        using var certificate = CreateCertificate(key);
        return (original, Sign(original, "signer", key, certificate), certificate.RawData);
    });

    [Fact]
    public async Task AcceptsTheIssuedDocumentWhenTheCertificateMatchesTheUserAndTrustedRoot()
    {
        var document = SignedDocument.Value;
        var users = Substitute.For<IUserGateway>();
        users.FindById(3).Returns(new UserEntity { Id = 3, CPF = "123.456.789-09" });
        var signing = CreateSigning(users, document.Certificate);
        var proof = signing.Issue(1, 2, 3, document.Original, "15/12/2026", "14:00", "Sala 9");

        var issued = await signing.Validate(1, 2, 3, proof, document.Signed);

        Assert.NotNull(issued);
        Assert.Equal("15/12/2026", issued.ScheduleDate);
        Assert.Equal("14:00", issued.ScheduleTime);
        Assert.Equal("Sala 9", issued.ScheduleLocation);
    }

    [Theory]
    [InlineData(9, 2, 3)]
    [InlineData(1, 9, 3)]
    [InlineData(1, 2, 9)]
    public async Task RejectsAProofOutsideItsTccDocumentOrUser(long tccId, long documentId, long userId)
    {
        var document = SignedDocument.Value;
        var users = Substitute.For<IUserGateway>();
        var signing = CreateSigning(users, document.Certificate);
        var proof = signing.Issue(1, 2, 3, document.Original);

        Assert.Null(await signing.Validate(tccId, documentId, userId, proof, document.Signed));
        await users.DidNotReceive().FindById(Arg.Any<long>());
    }

    [Fact]
    public async Task RejectsMissingMalformedAndOversizedProofsAndRequiresATrustedRoot()
    {
        var document = SignedDocument.Value;
        var users = Substitute.For<IUserGateway>();
        var signing = CreateSigning(users, document.Certificate);
        var withoutRoot = CreateSigning(users);
        Assert.False(withoutRoot.HasTrustedRoot);

        Assert.Null(await signing.Validate(1, 2, 3, null, document.Signed));
        Assert.Null(await signing.Validate(1, 2, 3, new string('a', 4097), document.Signed));
        Assert.Null(await signing.Validate(1, 2, 3, "invalid", document.Signed));
        Assert.Null(await withoutRoot.Validate(1, 2, 3, withoutRoot.Issue(1, 2, 3, document.Original), document.Signed));
        Assert.Null(await signing.Validate(1, 2, 3, signing.Issue(1, 2, 3, document.Original), document.Original));
        await users.DidNotReceive().FindById(Arg.Any<long>());
    }

    [Fact]
    public async Task RejectsARevisionThatHasNoNewSignature()
    {
        var original = CreatePdf("Anexo oficial");
        var pdfWithUnsignedRevision = AppendText(original, "Alteração sem assinatura");
        var users = Substitute.For<IUserGateway>();
        var signing = CreateSigning(users, [1]);
        var proof = signing.Issue(1, 2, 3, original);

        Assert.Null(await signing.Validate(1, 2, 3, proof, pdfWithUnsignedRevision));
        await users.DidNotReceive().FindById(Arg.Any<long>());
    }

    [Fact]
    public async Task RejectsARevisionAddedAfterTheNewSignature()
    {
        var document = SignedDocument.Value;
        var pdfWithLaterRevision = AppendText(document.Signed, "Alteração após assinatura");
        var users = Substitute.For<IUserGateway>();
        var signing = CreateSigning(users, document.Certificate);
        var proof = signing.Issue(1, 2, 3, document.Original);

        Assert.Null(await signing.Validate(1, 2, 3, proof, pdfWithLaterRevision));
        await users.DidNotReceive().FindById(Arg.Any<long>());
    }

    [Fact]
    public void OfficialPageValidationRejectsDocumentsWithoutSignatureFields()
    {
        var pdf = CreatePdf("Anexo oficial");
        using var original = new PdfDocument(new PdfReader(new MemoryStream(pdf)));
        using var submitted = new PdfDocument(new PdfReader(new MemoryStream(pdf)));

        Assert.False(OfficialDocumentSigning.PreservesOfficialPages(original, submitted, "assinatura"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OfficialPageValidationRejectsContentChangesAndAddedPages(bool addPage)
    {
        var originalBytes = CreatePdf("Anexo oficial");
        var signedBytes = Sign(originalBytes, "signer");
        var alteredBytes = addPage ? AppendPage(signedBytes) : AppendText(signedBytes, "Conteúdo alterado");
        using var original = new PdfDocument(new PdfReader(new MemoryStream(originalBytes)));
        using var submitted = new PdfDocument(new PdfReader(new MemoryStream(alteredBytes)));
        var signatureName = new SignatureUtil(submitted).GetSignatureNames().Last();

        Assert.False(OfficialDocumentSigning.PreservesOfficialPages(original, submitted, signatureName));
    }

    [Theory]
    [InlineData("123456789")]
    [InlineData("111.111.111-11")]
    [InlineData(null)]
    public async Task RejectsASignatureWhenTheAccountCpfIsMissingOrDifferent(string? cpf)
    {
        var document = SignedDocument.Value;
        var users = Substitute.For<IUserGateway>();
        if (cpf is not null)
            users.FindById(3).Returns(new UserEntity { Id = 3, CPF = cpf });
        var signing = CreateSigning(users, document.Certificate);
        var proof = signing.Issue(1, 2, 3, document.Original);

        Assert.Null(await signing.Validate(1, 2, 3, proof, document.Signed));
        await users.Received(1).FindById(3);
    }

    [Fact]
    public async Task RejectsAMatchingCpfWhenTheSignerIsOutsideTheConfiguredTrustChain()
    {
        var document = SignedDocument.Value;
        var users = Substitute.For<IUserGateway>();
        users.FindById(3).Returns(new UserEntity { Id = 3, CPF = "12345678909" });
        using var key = RSA.Create(2048);
        using var differentCertificate = CreateCertificate(key);
        var signing = CreateSigning(users, differentCertificate.RawData);
        var proof = signing.Issue(1, 2, 3, document.Original);

        Assert.Null(await signing.Validate(1, 2, 3, proof, document.Signed));
        await users.Received(1).FindById(3);
    }

    [Fact]
    public void OnlyFormValuesAreAppliedToTheOfficialTemplate()
    {
        const string template = "<h1>Anexo oficial</h1><input name='data_defesa'><textarea></textarea><input type='checkbox'>";
        var html = OfficialPdfFields.Render(template, ["valor divergente", "<em>entrada</em>", "true"],
            new Dictionary<string, string> { ["data_defesa"] = "04/12/2026" });
        Assert.Equal("<h1>Anexo oficial</h1>04/12/2026&lt;em&gt;entrada&lt;/em&gt;&#9745;", html);
    }

    [Theory]
    [InlineData("<input value='A&amp;B'>", "A&amp;B")]
    [InlineData("<INPUT NAME = \"campo\" VALUE = \"texto\" />", "texto")]
    [InlineData("<input name='campo' value=''>", "")]
    [InlineData("<input placeholder='material'>", "")]
    [InlineData("<textarea name='observacao'>&lt;nota&gt;\r\nlinha</textarea >", "&lt;nota&gt;<br />linha")]
    [InlineData("<TEXTAREA>linha 1\nlinha 2</TEXTAREA>", "linha 1<br />linha 2")]
    [InlineData("<input TYPE = 'radio' VALUE = 'true'>", "&#9745;")]
    [InlineData("<input type=\"checkbox\" value=\"false\">", "&#9744;")]
    [InlineData("<input type='CHECKBOX' name='confirmado'>", "&#9744;")]
    [InlineData("<input type='text' value='true'>", "true")]
    [InlineData("<p>Texto fixo</p><input value='fim'>", "<p>Texto fixo</p>fim")]
    public void UnfilledFieldsUseTheEscapedTemplateDefaults(string template, string expected)
    {
        Assert.Equal(expected, OfficialPdfFields.Render(template, null));
    }

    [Fact]
    public void PartialFormValuesPreserveLaterDefaultsAndRenderPlainText()
    {
        const string template = "<input name='official'><textarea>Não preenchido</textarea><input name='extra' value='padrão'>";
        var rendered = OfficialPdfFields.Render(template, ["substituição", "a\r\nb & c"],
            new Dictionary<string, string> { ["official"] = "<validado>", ["unused"] = "ignorado" });

        Assert.Equal("&lt;validado&gt;a<br />b &amp; cpadr&#227;o", rendered);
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

    [Fact]
    public void CertificateMatchesCpfInTheSerialNumberAttribute()
    {
        using var rsa = RSA.Create(2048);
        using var certificate = new CertificateRequest("SERIALNUMBER=12345678909", rsa, HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

        Assert.True(OfficialDocumentSigning.CertificateMatches(certificate, "12345678909"));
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

    private static byte[] AppendText(byte[] original, string text)
    {
        using var output = new MemoryStream();
        using (var pdf = new PdfDocument(new PdfReader(new MemoryStream(original)), new PdfWriter(output),
                   new StampingProperties().UseAppendMode()))
        using (var document = new Document(pdf))
            document.Add(new Paragraph(text));
        return output.ToArray();
    }

    private static byte[] AppendPage(byte[] original)
    {
        using var output = new MemoryStream();
        using (var pdf = new PdfDocument(new PdfReader(new MemoryStream(original)), new PdfWriter(output),
                   new StampingProperties().UseAppendMode()))
            pdf.AddNewPage();
        return output.ToArray();
    }

    private static X509Certificate2 CreateCertificate(RSA rsa) => new CertificateRequest("CN=Pessoa de Teste:12345678909",
        rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

    private static OfficialDocumentSigning CreateSigning(IUserGateway users, byte[]? certificate = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["GovBrSigning:RootCertificateBase64"] = certificate is null ? null : Convert.ToBase64String(certificate)
        };
        return new OfficialDocumentSigning(new EphemeralDataProtectionProvider(),
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(), users, NullLogger<OfficialDocumentSigning>.Instance);
    }

    private static byte[] Sign(byte[] original, string field)
    {
        using var rsa = RSA.Create(2048);
        using var certificate = CreateCertificate(rsa);
        return Sign(original, field, rsa, certificate);
    }

    private static byte[] Sign(byte[] original, string field, RSA rsa, X509Certificate2 certificate)
    {
        using var output = new MemoryStream();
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
