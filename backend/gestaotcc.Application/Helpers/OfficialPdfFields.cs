using System.Net;
using System.Text.RegularExpressions;

namespace gestaotcc.Application.Helpers;

public static partial class OfficialPdfFields
{
    public static string Render(string template, IReadOnlyList<string>? fields, IReadOnlyDictionary<string, string>? officialValues = null)
    {
        var index = 0;
        return EditableField().Replace(template, match =>
        {
            var position = index++;
            var name = NameAttribute().Match(match.Value).Groups["value"].Value;
            var defaultValue = match.Groups["body"].Success ? match.Groups["body"].Value : ValueAttribute().Match(match.Value).Groups["value"].Value;
            var value = officialValues?.TryGetValue(name, out var official) == true ? official
                : fields is not null && position < fields.Count ? fields[position]
                : WebUtility.HtmlDecode(defaultValue);
            if (Checkable().IsMatch(match.Value))
                return value == "true" ? "&#9745;" : "&#9744;";

            return WebUtility.HtmlEncode(value ?? string.Empty).Replace("\r\n", "\n").Replace("\n", "<br />");
        });
    }

    [GeneratedRegex("<input\\b[^>]*>|<textarea\\b[^>]*>(?<body>.*?)</textarea\\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex EditableField();

    [GeneratedRegex("^<input\\b[^>]*\\btype\\s*=\\s*['\"](?:checkbox|radio)['\"]", RegexOptions.IgnoreCase)]
    private static partial Regex Checkable();

    [GeneratedRegex("\\bname\\s*=\\s*['\"](?<value>[^'\"]*)['\"]", RegexOptions.IgnoreCase)]
    private static partial Regex NameAttribute();

    [GeneratedRegex("\\bvalue\\s*=\\s*['\"](?<value>[^'\"]*)['\"]", RegexOptions.IgnoreCase)]
    private static partial Regex ValueAttribute();
}
