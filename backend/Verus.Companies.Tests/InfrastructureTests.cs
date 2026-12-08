using Verus.Companies.Application;
using Verus.Companies.Domain;
using Verus.Companies.Infrastructure;

namespace Verus.Companies.Tests;

public sealed class InfrastructureTests
{
    [Fact]
    public async Task ConcurrentInsertsAreVisibleAndSnapshotsAreDefensive()
    {
        var repository = new InMemoryCompanyRepository();
        var companies = Enumerable.Range(0, 100).Select(_ => Company.Create("Acme", "https://acme.com")).ToArray();
        await Task.WhenAll(companies.Select(c => Task.Run(() => repository.AddAsync(c))));
        var snapshot = await repository.ListAsync();
        Assert.Equal(100, snapshot.Count);
        Assert.Equal(100, snapshot.Select(c => c.Id).Distinct().Count());
        Assert.NotSame(companies[0], snapshot.Single(c => c.Id == companies[0].Id));
        Assert.Throws<NotSupportedException>(() => ((IList<Company>)snapshot).Clear());
        await repository.AddAsync(Company.Create("Other", "https://other.com"));
        Assert.Equal(100, snapshot.Count);
        Assert.Equal(101, (await repository.ListAsync()).Count);
        var fetched = await repository.GetByIdAsync(companies[0].Id);
        Assert.Equal(companies[0].Id, fetched!.Id);
        Assert.NotSame(companies[0], fetched);
        Assert.Null(await repository.GetByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task DuplicateIdsCannotOverwriteCompanies()
    {
        var repository = new InMemoryCompanyRepository();
        var company = Company.Create("Acme", "https://acme.com");
        await repository.AddAsync(company);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repository.AddAsync(company));
        Assert.Single(await repository.ListAsync());
    }

    [Fact]
    public async Task RepositoryHonorsCancellation()
    {
        var repository = new InMemoryCompanyRepository();
        var token = new CancellationToken(true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => repository.AddAsync(Company.Create("Acme", "https://acme.com"), token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => repository.GetByIdAsync(Guid.NewGuid(), token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => repository.ListAsync(token));
        Assert.Empty(await repository.ListAsync());
    }

    [Fact]
    public async Task SeederIsIdempotentAndUsesDeterministicIds()
    {
        var first = new InMemoryCompanyRepository();
        using var seeder = new SampleCompanySeeder(first, new DomainHeuristicRelevanceValidator());
        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => seeder.SeedAsync()));
        var samples = await first.ListAsync();
        Assert.Equal(2, samples.Count);
        var second = new InMemoryCompanyRepository();
        using var other = new SampleCompanySeeder(second, new DomainHeuristicRelevanceValidator());
        await other.SeedAsync();
        Assert.Equal(samples.Select(c => c.Id).Order(), (await second.ListAsync()).Select(c => c.Id).Order());
        foreach (var c in samples)
            Assert.True((await new DomainHeuristicRelevanceValidator().ValidateAsync(c.Name, c.WebsiteUrl)).IsValid);
    }

    [Fact]
    public async Task SeederHonorsStrategyAndCancellation()
    {
        var repository = new InMemoryCompanyRepository();
        using var seeder = new SampleCompanySeeder(repository, new RejectingValidator());
        await Assert.ThrowsAsync<CompanyValidationException>(() => seeder.SeedAsync());
        Assert.Empty(await repository.ListAsync());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => seeder.SeedAsync(new CancellationToken(true)));
    }

    [Fact]
    public void RestorePreservesInvariantsAndIdentity()
    {
        var id = Guid.NewGuid();
        var company = Company.Restore(id, " Acme ", "https://ACME.com");
        Assert.Equal(id, company.Id);
        Assert.Equal("Acme", company.Name);
        Assert.Throws<ArgumentException>(() => Company.Restore(Guid.Empty, "Acme", "https://acme.com"));
        Assert.Throws<CompanyValidationException>(() => Company.Restore(id, "", "bad"));
    }

    private sealed class RejectingValidator : IRelevanceValidator
    {
        public Task<RelevanceResult> ValidateAsync(string companyName, string websiteUrl, CancellationToken cancellationToken = default) =>
            Task.FromResult(new RelevanceResult(false, 0, "Unrelated domain."));
    }
}
