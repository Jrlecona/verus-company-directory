using System.Text.RegularExpressions;
using Verus.Companies.Domain;

namespace Verus.Companies.Application;

internal static partial class RelevanceScoring
{
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
        { "inc", "incorporated", "llc", "corp", "corporation", "ltd", "limited" };

    [GeneratedRegex(@"[\p{L}\p{N}]+", RegexOptions.CultureInvariant)]
    private static partial Regex Tokens();

    internal static string[] Normalize(string value, bool stripLegalSuffixes = false) =>
        Tokens().Matches(value.ToLowerInvariant()).Select(m => m.Value)
            .Where(t => !stripLegalSuffixes || !StopWords.Contains(t)).ToArray();

    internal static string[] DomainTokens(string websiteUrl) => Normalize(
        PublicSuffixDomains.GetRegistrableLabel(new Uri(websiteUrl).IdnHost) ?? "");

    private static IEnumerable<string> Candidates(string[] tokens) =>
        tokens.Where(t => t.Length > 1).Append(string.Concat(tokens)).Where(t => t.Length > 0).Distinct();

    internal static double Best(string[] left, string[] right) =>
        Candidates(left).SelectMany(_ => Candidates(right), Similarity).DefaultIfEmpty(0).Max();

    internal static double Similarity(string a, string b)
    {
        if (a == b) return 1;
        if (a.Contains(b, StringComparison.Ordinal) || b.Contains(a, StringComparison.Ordinal))
            return (double)Math.Min(a.Length, b.Length) / Math.Max(a.Length, b.Length);
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        var current = new int[b.Length + 1];
        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1),
                    previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (previous, current) = (current, previous);
        }
        return 1d - (double)previous[b.Length] / Math.Max(a.Length, b.Length);
    }
}
