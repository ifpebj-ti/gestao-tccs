using System.Net.Mail;

namespace gestaotcc.Application.Helpers;

public static class InstitutionalEmailPolicy
{
    private const string InstitutionalDomain = "ifpe.edu.br";

    public static bool IsValidInstitutionalEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;

        var trimmed = email.Trim();
        if (trimmed.Any(char.IsWhiteSpace)) return false;

        if (!MailAddress.TryCreate(trimmed, out var parsed) ||
            !string.Equals(parsed.Address, trimmed, StringComparison.Ordinal))
            return false;

        var atIndex = trimmed.LastIndexOf('@');
        if (atIndex <= 0 || atIndex == trimmed.Length - 1) return false;

        var host = trimmed[(atIndex + 1)..].TrimEnd('.').ToLowerInvariant();
        if (host == InstitutionalDomain) return true;

        const string suffix = "." + InstitutionalDomain;
        if (!host.EndsWith(suffix, StringComparison.Ordinal)) return false;

        var prefix = host[..^suffix.Length];
        if (string.IsNullOrEmpty(prefix)) return false;

        var labels = prefix.Split('.');
        return labels.All(IsValidDnsLabel);
    }

    private static bool IsValidDnsLabel(string label)
    {
        if (string.IsNullOrEmpty(label) || label.Length > 63) return false;
        if (!char.IsLetterOrDigit(label[0]) || !char.IsLetterOrDigit(label[^1])) return false;
        return label.All(ch => char.IsLetterOrDigit(ch) || ch == '-');
    }
}
