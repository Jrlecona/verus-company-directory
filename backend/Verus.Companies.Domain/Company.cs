using System.Globalization;

namespace Verus.Companies.Domain;

public sealed class Company
{
    public Guid Id { get; private init; }
    public string Name { get; private init; }
    public string WebsiteUrl { get; private init; }
    public string Domain { get; private init; }

    private Company(string name, string websiteUrl, string domain, Guid? id = null)
    {
        Id = id ?? Guid.NewGuid();
        Name = name;
        WebsiteUrl = websiteUrl;
        Domain = domain;
    }

    /// <summary>Reconstitutes trusted persisted or seeded data, enforcing the same invariants as creation.</summary>
    public static Company Restore(Guid id, string? name, string? websiteUrl)
    {
        if (id == Guid.Empty) throw new ArgumentException("Company ID must not be empty.", nameof(id));
        var validated = Create(name, websiteUrl);
        return new Company(validated.Name, validated.WebsiteUrl, validated.Domain, id);
    }

    public static Company Create(string? name, string? websiteUrl)
    {
        var errors = new Dictionary<string, string>();
        var trimmedName = name?.Trim() ?? "";
        if (trimmedName.Length is < 2 or > 150)
            errors["name"] = "Company name must contain 2–150 characters after trimming.";
        if (!TryNormalizeUrl(websiteUrl, out var normalizedUrl, out var domain))
            errors["websiteUrl"] = "Website URL must be an absolute HTTP or HTTPS URL with a valid DNS host and TLD.";
        if (errors.Count > 0) throw new CompanyValidationException(errors);
        return new Company(trimmedName, normalizedUrl, domain);
    }

    private static bool TryNormalizeUrl(string? value, out string normalized, out string domain)
    {
        normalized = domain = "";
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text) || text.Any(char.IsWhiteSpace) || text.Contains('\\') ||
            !Uri.TryCreate(text, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            uri.HostNameType != UriHostNameType.Dns) return false;
        try
        {
            var host = new IdnMapping().GetAscii(uri.Host).ToLowerInvariant();
            if (host.Length > 253 || host.Split('.').Any(label => label.Length is < 1 or > 63 ||
                label[0] == '-' || label[^1] == '-' ||
                label.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-')) ||
                PublicSuffixDomains.GetRegistrableLabel(host) is null) return false;
            var builder = new UriBuilder(uri) { Host = host, Scheme = uri.Scheme.ToLowerInvariant() };
            if (uri.IsDefaultPort) builder.Port = -1;
            normalized = builder.Uri.AbsoluteUri;
            domain = host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (UriFormatException) { return false; }
    }
}
