using System.Globalization;

namespace Verus.Companies.Domain;

/// <summary>Offline rules from the embedded publicsuffix.org snapshot, including wildcard exceptions.</summary>
public static class PublicSuffixDomains
{
    private static readonly HashSet<string> Exact = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Wildcards = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Exceptions = new(StringComparer.Ordinal);
    private static readonly HashSet<string> Tlds = new(StringComparer.Ordinal);

    static PublicSuffixDomains()
    {
        using var stream = typeof(PublicSuffixDomains).Assembly.GetManifestResourceStream(
            "Verus.Companies.Domain.Data.public_suffix_list.dat")!;
        using var reader = new StreamReader(stream);
        var idn = new IdnMapping();
        while (reader.ReadLine() is { } line)
        {
            line = line.Trim();
            if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
            var exception = line.StartsWith('!');
            var wildcard = line.StartsWith("*.", StringComparison.Ordinal);
            var rule = idn.GetAscii(exception ? line[1..] : wildcard ? line[2..] : line).ToLowerInvariant();
            (exception ? Exceptions : wildcard ? Wildcards : Exact).Add(rule);
            Tlds.Add(rule.Split('.')[^1]);
        }
    }

    public static string? GetRegistrableLabel(string asciiHost)
    {
        var labels = asciiHost.ToLowerInvariant().Split('.');
        if (labels.Length < 2 || !Tlds.Contains(labels[^1])) return null;
        var suffixLength = 1;
        for (var i = 0; i < labels.Length; i++)
        {
            var suffix = string.Join('.', labels[i..]);
            if (Exceptions.Contains(suffix))
            {
                suffixLength = labels.Length - i - 1;
                break;
            }
            if (Exact.Contains(suffix)) suffixLength = Math.Max(suffixLength, labels.Length - i);
            if (i > 0 && Wildcards.Contains(suffix))
                suffixLength = Math.Max(suffixLength, labels.Length - i + 1);
        }
        return labels.Length > suffixLength ? labels[^(suffixLength + 1)] : null;
    }
}
