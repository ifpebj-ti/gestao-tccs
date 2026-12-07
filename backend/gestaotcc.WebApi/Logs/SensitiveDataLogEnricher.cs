using System.Text.RegularExpressions;
using Serilog.Core;
using Serilog.Events;

namespace gestaotcc.WebApi.Logs;

/// <summary>
/// Removes personal and secret values from structured application log events.
/// </summary>
public sealed class SensitiveDataLogEnricher : ILogEventEnricher
{
    private static readonly ScalarValue Redacted = new("[REDACTED]");
    private static readonly Regex EmailPattern = new(
        @"\b[A-Z0-9.!#$%&'*+/=?^_`{|}~-]+@[A-Z0-9](?:[A-Z0-9-]{0,61}[A-Z0-9])?(?:\.[A-Z0-9](?:[A-Z0-9-]{0,61}[A-Z0-9])?)+\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex CpfPattern = new(
        @"(?<!\d)(?:\d{3}\.\d{3}\.\d{3}-\d{2}|\d{11})(?!\d)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex PhonePattern = new(
        @"(?<!\d)(?:\+?55\s*)?\(?\d{2}\)?[\s.-]?\d{4,5}[\s.-]?\d{4}(?!\d)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex BearerPattern = new(
        @"\bBearer\s+[A-Za-z0-9._~+/=-]+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex JwtPattern = new(
        @"\beyJ[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly HashSet<string> SensitivePropertyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "name", "error", "message", "detail", "payload", "body", "requestbody", "responsebody",
        "document", "documenttext", "documenthtml"
    };
    private static readonly string[] SensitivePropertySuffixes =
    [
        "email", "cpf", "siape", "registration", "matricula", "phone", "phonenumber", "telephone", "telefone",
        "token", "password", "senha", "secret", "accesscode", "verificationcode", "invitationcode", "proof",
        "filename", "filepath", "filekey", "storagefolderpath", "tccfile", "documentname", "documentcontent",
        "documentdata", "filecontent", "htmlcontent", "emailbody", "summary", "tcctitle", "studentname", "advisorname",
        "recipientname", "membername", "username", "fullname", "errormessage", "errordetail", "userid", "studentid",
        "memberid", "advisorid", "recipientid"
    ];

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory _)
    {
        foreach (var property in logEvent.Properties.ToArray())
        {
            var sanitizedValue = Sanitize(property.Key, property.Value);
            if (!ReferenceEquals(sanitizedValue, property.Value))
                logEvent.AddOrUpdateProperty(new LogEventProperty(property.Key, sanitizedValue));
        }
    }

    private static LogEventPropertyValue Sanitize(string propertyName, LogEventPropertyValue value)
    {
        if (IsSensitiveProperty(propertyName)) return Redacted;

        return value switch
        {
            ScalarValue { Value: string text } => SanitizeText(text),
            StructureValue structure => new StructureValue(
                structure.Properties.Select(property => new LogEventProperty(
                    property.Name,
                    Sanitize(property.Name, property.Value))), structure.TypeTag),
            SequenceValue sequence => new SequenceValue(sequence.Elements.Select(element => Sanitize(propertyName, element))),
            DictionaryValue dictionary => new DictionaryValue(dictionary.Elements.Select(pair =>
            {
                var keyText = pair.Key.Value as string;
                return new KeyValuePair<ScalarValue, LogEventPropertyValue>(
                    (ScalarValue)Sanitize(propertyName, pair.Key),
                    Sanitize(keyText ?? propertyName, pair.Value));
            })),
            _ => value
        };
    }

    private static bool IsSensitiveProperty(string propertyName)
    {
        var compactName = new string(propertyName.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        return SensitivePropertyNames.Contains(compactName) ||
            SensitivePropertySuffixes.Any(suffix => compactName.EndsWith(suffix, StringComparison.Ordinal));
    }

    private static LogEventPropertyValue SanitizeText(string text)
    {
        var sanitized = EmailPattern.Replace(text, "[REDACTED]");
        sanitized = CpfPattern.Replace(sanitized, "[REDACTED]");
        sanitized = PhonePattern.Replace(sanitized, "[REDACTED]");
        sanitized = BearerPattern.Replace(sanitized, "Bearer [REDACTED]");
        sanitized = JwtPattern.Replace(sanitized, "[REDACTED]");
        return sanitized == text ? new ScalarValue(text) : new ScalarValue(sanitized);
    }
}
