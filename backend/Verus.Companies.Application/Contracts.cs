using Verus.Companies.Domain;

namespace Verus.Companies.Application;

public sealed record CreateCompanyRequest(string? Name, string? WebsiteUrl);
public sealed record CompanyResponse(Guid Id, string Name, string WebsiteUrl, string Domain);
public sealed record CompanySearchQuery(string? Search = null, string? Name = null,
    string? Domain = null, string? SortBy = "relevance");
public sealed record CompanySearchItemResponse(Guid Id, string Name, string WebsiteUrl,
    string Domain, decimal RelevanceScore);
public sealed record RelevanceResult(bool IsValid, double SimilarityScore, string? FailureReason = null);

public interface IRelevanceValidator
{
    Task<RelevanceResult> ValidateAsync(string companyName, string websiteUrl,
        CancellationToken cancellationToken = default);
}

public interface ICompanyRepository
{
    Task AddAsync(Company company, CancellationToken cancellationToken = default);
    Task<Company?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Company>> ListAsync(CancellationToken cancellationToken = default);
}

public interface ICompanySeeder
{
    Task SeedAsync(CancellationToken cancellationToken = default);
}

public interface ICompanyService
{
    Task<CompanyResponse> CreateAsync(CreateCompanyRequest request, CancellationToken cancellationToken = default);
    Task<CompanyResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CompanySearchItemResponse>> SearchAsync(CompanySearchQuery query,
        CancellationToken cancellationToken = default);
}
