using Microsoft.Extensions.Logging;
using Verus.Companies.Domain;

namespace Verus.Companies.Application;

public sealed class CompanyService(ICompanyRepository repository, IRelevanceValidator relevanceValidator,
    ILogger<CompanyService> logger) : ICompanyService
{
    public async Task<CompanyResponse> CreateAsync(CreateCompanyRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        var company = Company.Create(request.Name, request.WebsiteUrl);
        var relevance = await relevanceValidator.ValidateAsync(company.Name, company.WebsiteUrl, cancellationToken);
        if (!relevance.IsValid)
            throw new CompanyValidationException(new Dictionary<string, string>
                { ["websiteUrl"] = relevance.FailureReason ?? "Website domain is not relevant to the company name." });
        cancellationToken.ThrowIfCancellationRequested();
        await repository.AddAsync(company, cancellationToken);
        logger.LogInformation("Created company {CompanyId}", company.Id);
        return Map(company);
    }

    public async Task<CompanyResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var company = await repository.GetByIdAsync(id, cancellationToken);
        logger.LogInformation("Queried company {CompanyId}; found {Found}", id, company is not null);
        return company is null ? null : Map(company);
    }

    public async Task<IReadOnlyList<CompanySearchItemResponse>> SearchAsync(CompanySearchQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();
        var sort = query.SortBy?.Trim();
        if (!string.IsNullOrEmpty(sort) && !string.Equals(sort, "relevance", StringComparison.OrdinalIgnoreCase))
            throw new CompanyValidationException(new Dictionary<string, string>
                { ["sortBy"] = "Only relevance sorting is supported." });
        var name = query.Name?.Trim();
        var domain = query.Domain?.Trim().ToLowerInvariant();
        if (domain?.StartsWith("www.", StringComparison.Ordinal) == true) domain = domain[4..];
        var search = RelevanceScoring.Normalize(query.Search?.Trim() ?? "");
        var fullSearch = string.Concat(search);
        var results = new List<CompanySearchItemResponse>();
        foreach (var company in await repository.ListAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!string.IsNullOrEmpty(name) && !company.Name.Contains(name, StringComparison.OrdinalIgnoreCase)) continue;
            if (!string.IsNullOrEmpty(domain) && !company.Domain.Contains(domain, StringComparison.OrdinalIgnoreCase)) continue;
            decimal score = 0;
            if (search.Length > 0)
            {
                var nameTokens = RelevanceScoring.Normalize(company.Name, true);
                var domainTokens = RelevanceScoring.DomainTokens(company.WebsiteUrl);
                var n = RelevanceScoring.Best(search, nameTokens);
                var d = RelevanceScoring.Best(search, domainTokens);
                if (Math.Max(n, d) < 0.75) continue;
                var exact = fullSearch == string.Concat(nameTokens) || fullSearch == string.Concat(domainTokens) ? 1m : 0m;
                score = Math.Round(100m * (0.60m * (decimal)n + 0.30m * (decimal)d + 0.10m * exact),
                    2, MidpointRounding.AwayFromZero);
            }
            results.Add(new(company.Id, company.Name, company.WebsiteUrl, company.Domain, score));
        }
        logger.LogInformation("Queried directory; returned {ResultCount} companies; search applied {HasSearch}",
            results.Count, search.Length > 0);
        return results.OrderByDescending(c => c.RelevanceScore).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Id).ToArray();
    }

    private static CompanyResponse Map(Company c) => new(c.Id, c.Name, c.WebsiteUrl, c.Domain);
}
