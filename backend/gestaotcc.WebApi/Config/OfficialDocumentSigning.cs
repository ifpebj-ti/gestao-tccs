using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using gestaotcc.Application.Gateways;
using iText.Forms;
using iText.Kernel.Pdf;
using iText.Kernel.Utils;
using iText.Signatures;
using Microsoft.AspNetCore.DataProtection;

namespace gestaotcc.WebApi.Config;

public sealed record IssuedDocument(long TccId, long DocumentId, long UserId, int Length, string Hash,
    string? ScheduleDate, string? ScheduleTime, string? ScheduleLocation);

public sealed class OfficialDocumentSigning(IDataProtectionProvider provider, IConfiguration configuration,
    IUserGateway users, ILogger<OfficialDocumentSigning> logger)
{
    public const string ProofHeader = "X-Gradus-Document-Proof";
    private readonly ITimeLimitedDataProtector protector = provider
        .CreateProtector("Gradus.OfficialDocumentSigning.v1").ToTimeLimitedDataProtector();

    public bool HasTrustedRoot => !string.IsNullOrWhiteSpace(configuration["GovBrSigning:RootCertificateBase64"]) ||
        !string.IsNullOrWhiteSpace(configuration["GovBrSigning:RootCertificatePath"]);

    public string Issue(long tccId, long documentId, long userId, byte[] pdf,
        string? date = null, string? time = null, string? location = null) => protector.Protect(
        JsonSerializer.Serialize(new IssuedDocument(tccId, documentId, userId, pdf.Length,
            Convert.ToHexString(SHA256.HashData(pdf)), date, time, location)), TimeSpan.FromHours(24));

    public async Task<IssuedDocument?> Validate(long tccId, long documentId, long userId, string? proof, byte[] pdf)
    {
        if (proof is null || proof.Length > 4096 || !HasTrustedRoot) return null;
        try
        {
            var issued = JsonSerializer.Deserialize<IssuedDocument>(protector.Unprotect(proof));
            if (issued is null || issued.TccId != tccId || issued.DocumentId != documentId || issued.UserId != userId ||
                !HasOriginalRevision(pdf, issued)) return null;

            using var original = new PdfDocument(new PdfReader(new MemoryStream(pdf, 0, issued.Length, writable: false)));
            using var signed = new PdfDocument(new PdfReader(new MemoryStream(pdf, writable: false)));
            var newSignature = ReadNewSignature(original, signed);
            if (newSignature is null) return null;

            var user = await users.FindById(userId);
            var cpf = new string((user?.CPF ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
            if (cpf.Length != 11) return null;

            using var signer = X509CertificateLoader.LoadCertificate(newSignature.GetSigningCertificate().GetEncoded());
            if (!CertificateMatches(signer, cpf) || !BuildTrustedChain(signer, newSignature)) return null;
            return issued;
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogWarning("Assinatura externa inválida para o documento {DocumentId}. Tipo {ErrorType}.", documentId, error.GetType().Name);
            return null;
        }
    }

    internal static bool HasOriginalRevision(byte[] pdf, IssuedDocument issued) => issued.Length > 0 && issued.Length < pdf.Length &&
        string.Equals(Convert.ToHexString(SHA256.HashData(pdf.AsSpan(0, issued.Length))), issued.Hash, StringComparison.Ordinal);

    internal static PdfPKCS7? ReadNewSignature(PdfDocument original, PdfDocument signed)
    {
        var originalSignatures = new SignatureUtil(original).GetSignatureNames();
        var util = new SignatureUtil(signed);
        var signedFields = util.GetSignatureNames();
        if (signedFields.Count != originalSignatures.Count + 1 || !originalSignatures.SequenceEqual(signedFields.Take(originalSignatures.Count)))
            return null;

        var last = signedFields.Last();
        if (!util.SignatureCoversWholeDocument(last)) return null;
        var signature = util.ReadSignatureData(last);
        if (!signature.VerifySignatureIntegrityAndAuthenticity() || !PreservesOfficialPages(original, signed, last)) return null;
        return signature;
    }

    internal static bool PreservesOfficialPages(PdfDocument original, PdfDocument signed, string signatureName)
    {
        var form = PdfAcroForm.GetAcroForm(signed, false);
        var fields = form?.GetAllFormFields();
        var signedFields = new SignatureUtil(signed).GetSignatureNames();
        if (fields is null || form!.GetPdfObject().ContainsKey(PdfName.XFA) || fields.Count != signedFields.Count || !signedFields.All(fields.ContainsKey) ||
            !fields.TryGetValue(signatureName, out var newField) || newField.GetWidgets() is not { Count: 1 } widgets ||
            original.GetNumberOfPages() != signed.GetNumberOfPages()) return false;

        var widget = widgets[0].GetPdfObject();
        if (widget.ContainsKey(PdfName.A) || widget.ContainsKey(PdfName.AA)) return false;

        var compare = new CompareTool().DisableCachedPagesComparison();
        if (compare.CompareDictionariesByStructure(original.GetCatalog().GetPdfObject(), signed.GetCatalog().GetPdfObject(),
                [PdfName.Pages, PdfName.AcroForm, PdfName.DSS, PdfName.Extensions])?.IsOk() == false) return false;

        var added = 0;
        for (var page = 1; page <= original.GetNumberOfPages(); page++)
        {
            var previous = original.GetPage(page);
            var next = signed.GetPage(page);
            if (!previous.GetContentBytes().AsSpan().SequenceEqual(next.GetContentBytes()) ||
                !previous.GetCropBox().EqualsWithEpsilon(next.GetCropBox()) || previous.GetRotation() != next.GetRotation() ||
                compare.CompareDictionariesByStructure(previous.GetPdfObject(), next.GetPdfObject(), [PdfName.Annots, PdfName.Parent])?.IsOk() == false ||
                !PreservesPageParents(compare, previous.GetPdfObject(), next.GetPdfObject()))
                return false;

            var oldAnnotations = previous.GetAnnotations();
            var newAnnotations = next.GetAnnotations();
            var retained = newAnnotations.Where(annotation => annotation.GetPdfObject().GetIndirectReference() != widget.GetIndirectReference()).ToList();
            added += newAnnotations.Count - retained.Count;
            if (retained.Count != oldAnnotations.Count) return false;
            for (var index = 0; index < oldAnnotations.Count; index++)
                if (compare.CompareDictionariesByStructure(oldAnnotations[index].GetPdfObject(), retained[index].GetPdfObject(), [PdfName.P])?.IsOk() == false)
                    return false;
        }
        return added == 1;
    }

    private static bool PreservesPageParents(CompareTool compare, PdfDictionary previous, PdfDictionary next)
    {
        for (var depth = 0; depth < 32; depth++)
        {
            var before = previous.GetAsDictionary(PdfName.Parent);
            var after = next.GetAsDictionary(PdfName.Parent);
            if (before is null || after is null) return before is null && after is null;
            if (compare.CompareDictionariesByStructure(before, after, [PdfName.Kids, PdfName.Parent])?.IsOk() == false) return false;
            previous = before;
            next = after;
        }
        return false;
    }

    internal static bool CertificateMatches(X509Certificate2 certificate, string cpf)
    {
        var subject = new AsnReader(certificate.SubjectName.RawData, AsnEncodingRules.DER).ReadSequence();
        while (subject.HasData)
        {
            var names = subject.ReadSetOf();
            while (names.HasData)
            {
                var attribute = names.ReadSequence();
                var oid = attribute.ReadObjectIdentifier();
                if (oid is not ("2.5.4.5" or "2.5.4.3")) continue;
                var tag = attribute.PeekTag();
                if (tag.TagClass != TagClass.Universal || tag.TagValue is not (12 or 18 or 19)) continue;
                var value = attribute.ReadCharacterString((UniversalTagNumber)tag.TagValue);
                if (oid == "2.5.4.5" && value == cpf || oid == "2.5.4.3" && value.EndsWith($":{cpf}", StringComparison.Ordinal))
                    return true;
            }
        }
        return false;
    }

    private bool BuildTrustedChain(X509Certificate2 signer, PdfPKCS7 signature)
    {
        var rootBase64 = configuration["GovBrSigning:RootCertificateBase64"];
        using var root = !string.IsNullOrWhiteSpace(rootBase64)
            ? X509CertificateLoader.LoadCertificate(Convert.FromBase64String(rootBase64))
            : X509CertificateLoader.LoadCertificateFromFile(configuration["GovBrSigning:RootCertificatePath"]!);
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(root);
        chain.ChainPolicy.DisableCertificateDownloads = true;
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.UrlRetrievalTimeout = TimeSpan.FromSeconds(4);
        var certificates = signature.GetSignCertificateChain().Select(value => X509CertificateLoader.LoadCertificate(value.GetEncoded())).ToList();
        try
        {
            foreach (var certificate in certificates) chain.ChainPolicy.ExtraStore.Add(certificate);
            if (!chain.Build(signer)) return false;
            chain.ChainPolicy.RevocationMode = X509RevocationMode.Online;
            chain.ChainPolicy.RevocationFlag = X509RevocationFlag.ExcludeRoot;
            return chain.Build(signer);
        }
        finally
        {
            foreach (var certificate in certificates) certificate.Dispose();
        }
    }
}
