namespace FocusManager.Core.Rules;

/// <summary>
/// Pure-string SITE-003 website host-pattern input normalizer and duplicate detector.
/// Produces canonical patterns (<c>*</c>, <c>*.example.com</c>, or <c>example.com</c>)
/// without calling OS APIs.
/// </summary>
public static class SiteInputNormalizer
{
    /// <summary>
    /// Normalizes a user-supplied website host pattern according to SITE-003,
    /// returning <see langword="null"/> when the input is empty, contains internal whitespace,
    /// or does not represent a valid host pattern.
    /// </summary>
    public static string? NormalizePattern(string? input)
    {
        const int maxHostPatternCodePoints = 255; // ProfileDocument.WebsiteRule.hostPattern
        var pattern = NormalizeInput(input);
        // Apply the bound to the stored spelling, not the pasted URL or just the DNS suffix.
        if (pattern is { Length: > maxHostPatternCodePoints }
            && pattern.EnumerateRunes().Skip(maxHostPatternCodePoints).Any())
        {
            return null;
        }

        return pattern;
    }

    private static string? NormalizeInput(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        // Trim leading slashes before checking for "://" so "/https://example.com/" works
        // while bare schemes like "https://" retain "://" and fail host extraction instead of
        // collapsing into "https:".
        var trimmed = input.Trim().TrimStart('/');
        if (trimmed.Length == 0 || trimmed.Any(char.IsWhiteSpace))
        {
            return null;
        }

        if (trimmed.Contains("://", StringComparison.Ordinal))
        {
            return NormalizeHost(trimmed);
        }

        var value = trimmed.Trim('/');
        if (value.Length == 0)
        {
            return null;
        }

        if (string.Equals(value, "*", StringComparison.Ordinal))
        {
            return "*";
        }

        if (value.StartsWith("*.", StringComparison.Ordinal))
        {
            var suffix = NormalizeHost(value[2..]);
            return string.IsNullOrWhiteSpace(suffix)
                ? null
                : $"*.{suffix}";
        }

        return NormalizeHost(value);
    }

    /// <summary>
    /// Determines whether <paramref name="input"/> normalizes to a valid host pattern that
    /// already exists in <paramref name="existingPatterns"/> (case-insensitively).
    /// Returns <see langword="false"/> when <paramref name="input"/> is invalid.
    /// </summary>
    public static bool IsDuplicate(string? input, IEnumerable<string?> existingPatterns)
    {
        ArgumentNullException.ThrowIfNull(existingPatterns);

        var normalized = NormalizePattern(input);
        if (normalized is null)
        {
            return false;
        }

        foreach (var existing in existingPatterns)
        {
            if (string.Equals(existing, normalized, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var normalizedExisting = NormalizePattern(existing);
            if (normalizedExisting is not null
                && string.Equals(normalizedExisting, normalized, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string? NormalizeHost(string value)
    {
        var candidate = value.Trim();

        if (candidate.Length == 0 || candidate.Contains('*', StringComparison.Ordinal))
        {
            return null;
        }

        if (candidate.Contains("://", StringComparison.Ordinal))
        {
            if (!Uri.TryCreate(candidate, UriKind.Absolute, out var absoluteUri)
                || string.IsNullOrWhiteSpace(absoluteUri.Host))
            {
                return null;
            }

            return absoluteUri.Host.ToLowerInvariant();
        }

        if (candidate.Contains('/'))
        {
            candidate = candidate.Split('/')[0];
        }

        if (candidate.Contains(':'))
        {
            if (!Uri.TryCreate($"https://{candidate}", UriKind.Absolute, out var uriWithPort)
                || string.IsNullOrWhiteSpace(uriWithPort.Host))
            {
                return null;
            }

            candidate = uriWithPort.Host;
        }

        if (Uri.CheckHostName(candidate) == UriHostNameType.Unknown)
        {
            return null;
        }

        return candidate.ToLowerInvariant();
    }
}
