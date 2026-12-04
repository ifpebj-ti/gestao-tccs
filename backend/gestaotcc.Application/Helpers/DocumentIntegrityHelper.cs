using System.Security.Cryptography;
using System.Text;

namespace gestaotcc.Application.Helpers;

public static class DocumentIntegrityHelper
{
    public static string ComputeSha256(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
    }

    public static bool VerifySha256(byte[] content, string? expectedHash)
    {
        if (string.IsNullOrWhiteSpace(expectedHash))
        {
            return true;
        }

        var actualHash = ComputeSha256(content);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(actualHash),
            Encoding.ASCII.GetBytes(expectedHash.Trim().ToLowerInvariant()));
    }
}
