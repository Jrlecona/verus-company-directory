using Verus.Companies.Application;
using Verus.Companies.Domain;

namespace Verus.Companies.Infrastructure;

public sealed class SampleCompanySeeder(ICompanyRepository repository, IRelevanceValidator validator)
    : ICompanySeeder, IDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var samples = new[]
            {
                Company.Restore(Guid.Parse("11111111-1111-4111-8111-111111111111"), "Acme Inc", "https://acme.com"),
                Company.Restore(Guid.Parse("22222222-2222-4222-8222-222222222222"), "Blue Sky LLC", "https://blue-sky.com")
            };
            foreach (var company in samples)
            {
                if (await repository.GetByIdAsync(company.Id, cancellationToken) is not null) continue;
                var relevance = await validator.ValidateAsync(company.Name, company.WebsiteUrl, cancellationToken);
                if (!relevance.IsValid)
                    throw new CompanyValidationException(new Dictionary<string, string>
                        { ["websiteUrl"] = relevance.FailureReason ?? "Sample website is not relevant." });
                await repository.AddAsync(company, cancellationToken);
            }
        }
        finally { gate.Release(); }
    }

    public void Dispose() => gate.Dispose();
}
