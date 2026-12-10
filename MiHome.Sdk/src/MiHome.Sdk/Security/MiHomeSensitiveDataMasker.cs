using System.Text.RegularExpressions;

namespace MiHome.Sdk.Security;

public static partial class MiHomeSensitiveDataMasker
{
    private const string RedactedValue = "***REDACTED***";

    private static readonly Regex JsonSecretRegex = new(
        "\"(?<key>serviceToken|yetAnotherServiceToken|ssecurity|psecurity|passToken|token|password|cUserId|rc4_hash__|signature)\"\\s*:\\s*\"(?<val>[^\"]+)\"",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex CookieSecretRegex = new(
        "(?<key>serviceToken|yetAnotherServiceToken|passToken|ssecurity)=(?<val>[^;\\s,&]+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string Mask(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        var masked = JsonSecretRegex.Replace(raw, m => $"\"{m.Groups["key"].Value}\":\"{RedactedValue}\"");
        masked = CookieSecretRegex.Replace(masked, m => $"{m.Groups["key"].Value}={RedactedValue}");
        return masked;
    }
}
