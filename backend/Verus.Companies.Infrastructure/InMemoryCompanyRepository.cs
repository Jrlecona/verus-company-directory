using System.Collections.Concurrent;
using Verus.Companies.Application;
using Verus.Companies.Domain;

namespace Verus.Companies.Infrastructure;

public sealed class InMemoryCompanyRepository : ICompanyRepository
{
    private readonly ConcurrentDictionary<Guid, Company> companies = new();

    public Task AddAsync(Company company, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(company);
        cancellationToken.ThrowIfCancellationRequested();
        if (!companies.TryAdd(company.Id, company))
            throw new InvalidOperationException("A company with this ID already exists.");
        return Task.CompletedTask;
    }

    public Task<Company?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        companies.TryGetValue(id, out var company);
        return Task.FromResult(company is null ? null : Copy(company));
    }

    public Task<IReadOnlyList<Company>> ListAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // ToArray captures a stable snapshot; callers cannot mutate the backing dictionary.
        IReadOnlyList<Company> snapshot = Array.AsReadOnly(companies.ToArray().Select(p => Copy(p.Value)).ToArray());
        return Task.FromResult(snapshot);
    }

    private static Company Copy(Company company) => Company.Restore(company.Id, company.Name, company.WebsiteUrl);
}
