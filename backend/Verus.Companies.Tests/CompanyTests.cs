using Microsoft.Extensions.Logging.Abstractions;
using Verus.Companies.Application;
using Verus.Companies.Domain;

namespace Verus.Companies.Tests;

public sealed class CompanyTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(" A ")]
    public void RejectsInvalidNames(string? name) =>
        Assert.Contains("name", Assert.Throws<CompanyValidationException>(() => Company.Create(name, "https://acme.com")).Errors.Keys);

    [Theory]
    [InlineData(2)]
    [InlineData(150)]
    public void AcceptsTrimmedNameBoundaries(int length)
    {
        var c = Company.Create("  " + new string('a', length) + "  ", "https://acme.com");
        Assert.Equal(length, c.Name.Length);
        Assert.NotEqual(Guid.Empty, c.Id);
    }

    [Fact]
    public void RejectsOverlongName() => Assert.Throws<CompanyValidationException>(() =>
        Company.Create(new string('a', 151), "https://acme.com"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/relative")]
    [InlineData("ftp://acme.com")]
    [InlineData("https://localhost")]
    [InlineData("http://127.0.0.1")]
    [InlineData("http://[::1]")]
    [InlineData("https://acme")]
    [InlineData("https://acme.invalidtld")]
    [InlineData("https://acme..com")]
    [InlineData("https://-acme.com")]
    [InlineData("https://acme-.com")]
    [InlineData("https://ac_me.com")]
    [InlineData("https://ac me.com")]
    [InlineData("https://com")]
    [InlineData("https://co.uk")]
    [InlineData("https://acme.com:99999")]
    [InlineData("https://acme.com\\evil")]
    public void RejectsInvalidUrls(string? url) => Assert.Contains("websiteUrl",
        Assert.Throws<CompanyValidationException>(() => Company.Create("Acme", url)).Errors.Keys);

    [Theory]
    [InlineData(" HTTPS://WWW.Acme.COM:443/Path?q=Yes ", "https://www.acme.com/Path?q=Yes", "acme.com")]
    [InlineData("http://ACME.COM:80", "http://acme.com/", "acme.com")]
    [InlineData("https://bücher.de", "https://xn--bcher-kva.de/", "xn--bcher-kva.de")]
    [InlineData("https://acme.technology:8443", "https://acme.technology:8443/", "acme.technology")]
    public void NormalizesUrls(string input, string expected, string domain)
    {
        var c = Company.Create("Acme", input);
        Assert.Equal(expected, c.WebsiteUrl);
        Assert.Equal(domain, c.Domain);
    }

    [Fact]
    public void CollectsFieldErrorsAndProtectsState()
    {
        var error = Assert.Throws<CompanyValidationException>(() => Company.Create(null, null));
        Assert.Equal(2, error.Errors.Count);
        Assert.All(typeof(Company).GetProperties(), p => Assert.True(p.SetMethod is null || p.SetMethod.IsPrivate));
    }

    [Theory]
    [InlineData("www.acme.co.uk", "acme")]
    [InlineData("shop.acme.com", "acme")]
    [InlineData("shop.acme.ck", "shop")]
    [InlineData("www.ck", "www")]
    [InlineData("acme.invalidtld", null)]
    public void ResolvesPublicSuffixRules(string host, string? expected) =>
        Assert.Equal(expected, PublicSuffixDomains.GetRegistrableLabel(host));
}

public sealed class RelevanceTests
{
    [Theory]
    [InlineData("Acme", "https://acme.com", true, 1)]
    [InlineData(" ACME Inc LLC Corp Incorporated Corporation Ltd Limited ", "https://www.acme.com", true, 1)]
    [InlineData("Acme", "https://shop.acme.co.uk", true, 1)]
    [InlineData("Blue Sky", "https://blue-sky.com", true, 1)]
    [InlineData("Acme", "https://acne.com", true, 0.75)]
    [InlineData("Acme", "https://acmes.com", true, 0.8)]
    [InlineData("Acme", "https://ac.com", false, 0.5)]
    [InlineData("Acme", "https://zzzz.com", false, 0)]
    [InlineData("Inc LLC", "https://acme.com", false, 0)]
    [InlineData("A B", "https://ab.com", true, 1)]
    [InlineData("Incognito", "https://incognito.com", true, 1)]
    [InlineData("Blue, Sky!", "https://blue-sky.com", true, 1)]
    [InlineData("Abcde", "https://abxde.com", true, 0.8)]
    [InlineData("Abc", "https://axc.com", false, 0.6666666666666667)]
    public async Task ScoresNames(string name, string url, bool valid, double score)
    {
        var result = await new DomainHeuristicRelevanceValidator().ValidateAsync(name, url);
        Assert.Equal(valid, result.IsValid);
        Assert.Equal(score, result.SimilarityScore, 8);
        Assert.Equal(valid, result.FailureReason is null);
    }

    [Fact]
    public async Task IgnoresCompanyLookingSubdomainOnUnrelatedDomain()
    {
        var result = await new DomainHeuristicRelevanceValidator()
            .ValidateAsync("Acme", "https://acme.unrelated.com");
        Assert.False(result.IsValid);
        Assert.InRange(result.SimilarityScore, 0, 0.749999);
    }

    [Fact]
    public async Task HonorsCancellation() => await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
        new DomainHeuristicRelevanceValidator().ValidateAsync("Acme", "https://acme.com", new CancellationToken(true)));
}

public sealed class CompanyServiceTests
{
    private readonly FakeRepository repository = new();
    private CompanyService Service(IRelevanceValidator? validator = null) =>
        new(repository, validator ?? new DomainHeuristicRelevanceValidator(), NullLogger<CompanyService>.Instance);

    [Fact]
    public void RegistersDefaultStrategyWithoutReplacingAnOverride()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddCompanyApplication();
        Assert.Contains(services, d => d.ServiceType == typeof(IRelevanceValidator) &&
            d.ImplementationType == typeof(DomainHeuristicRelevanceValidator));
        Assert.Contains(services, d => d.ServiceType == typeof(ICompanyService) &&
            d.ImplementationType == typeof(CompanyService));

        var custom = new TrackingValidator();
        Microsoft.Extensions.DependencyInjection.IServiceCollection overridden =
            new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        overridden.Add(Microsoft.Extensions.DependencyInjection.ServiceDescriptor.Singleton<IRelevanceValidator>(custom));
        overridden.AddCompanyApplication();
        Assert.Same(custom, Assert.Single(overridden, d => d.ServiceType == typeof(IRelevanceValidator)).ImplementationInstance);
    }

    [Fact]
    public async Task CreatesAndRetrievesNormalizedCompany()
    {
        var service = Service();
        var created = await service.CreateAsync(new(" Acme Inc ", " HTTPS://WWW.ACME.COM:443 "));
        Assert.Equal("Acme Inc", created.Name);
        Assert.Equal("https://www.acme.com/", created.WebsiteUrl);
        Assert.Equal("acme.com", created.Domain);
        Assert.Equal(created, await service.GetByIdAsync(created.Id));
        Assert.Null(await service.GetByIdAsync(Guid.NewGuid()));
        Assert.Single(repository.Items);
    }

    [Fact]
    public async Task FieldValidationPrecedesRelevanceAndNeverPersists()
    {
        var validator = new TrackingValidator();
        await Assert.ThrowsAsync<CompanyValidationException>(() => Service(validator).CreateAsync(new(null, "bad")));
        Assert.Equal(0, validator.Calls);
        Assert.Empty(repository.Items);
    }

    [Fact]
    public async Task RelevanceFailureNeverPersists()
    {
        var error = await Assert.ThrowsAsync<CompanyValidationException>(() =>
            Service().CreateAsync(new("Acme", "https://zzzz.com")));
        Assert.Contains("websiteUrl", error.Errors.Keys);
        Assert.Empty(repository.Items);
    }

    [Fact]
    public async Task UsesInjectedStrategyAndPropagatesCancellationTokens()
    {
        using var source = new CancellationTokenSource();
        var validator = new TrackingValidator();
        var service = Service(validator);
        var c = await service.CreateAsync(new("Acme", "https://unrelated.com"), source.Token);
        Assert.Equal(source.Token, validator.Token);
        Assert.Equal(source.Token, repository.Token);
        await service.GetByIdAsync(c.Id, source.Token);
        Assert.Equal(source.Token, repository.Token);
        await service.SearchAsync(new(), source.Token);
        Assert.Equal(source.Token, repository.Token);
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.CreateAsync(new("Acme", "https://acme.com"), source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.SearchAsync(new(), source.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetByIdAsync(c.Id, source.Token));
    }

    [Fact]
    public async Task RanksByWeightedScoreAndExcludesNonmatches()
    {
        repository.Items.AddRange([
            Company.Create("Acne", "https://acne.com"),
            Company.Create("Zzzz", "https://zzzz.com"),
            Company.Create("Acme Inc", "https://acme.com"),
            Company.Create("Acme", "https://acmes.com")]);
        var results = await Service().SearchAsync(new(Search: "acme"));
        Assert.Equal(new[] { "Acme Inc", "Acme", "Acne" }, results.Select(c => c.Name));
        Assert.Equal(new[] { 100m, 94m, 67.5m }, results.Select(c => c.RelevanceScore));
    }

    [Fact]
    public async Task ScoresRoundToTwoPlaces()
    {
        repository.Items.Add(Company.Create("Abcdefg", "https://abcdefh.com"));
        var result = Assert.Single(await Service().SearchAsync(new(Search: "abcdefg")));
        Assert.Equal(95.71m, result.RelevanceScore);
    }

    [Fact]
    public async Task CombinesTrimmedCaseInsensitiveFilters()
    {
        repository.Items.AddRange([Company.Create("Acme Labs", "https://acme.com"),
            Company.Create("Acme Labs", "https://acme.org"), Company.Create("Acme Shop", "https://acme.com")]);
        var result = Assert.Single(await Service().SearchAsync(new(Search: " ACME ", Name: " LABS ", Domain: " WWW.ACME.COM ")));
        Assert.Equal("Acme Labs", result.Name);
        Assert.Equal("acme.com", result.Domain);
    }

    [Fact]
    public async Task EmptySearchUsesAlphabeticalAndIdTiesWithZeroScores()
    {
        repository.Items.AddRange([Company.Create("Zulu", "https://zulu.com"),
            Company.Create("Acme", "https://acme.com"), Company.Create("Acme", "https://acme.org")]);
        foreach (var search in new string?[] { null, "", "   ", "!!!" })
        {
            var results = await Service().SearchAsync(new(Search: search));
            Assert.Equal(repository.Items.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ThenBy(c => c.Id).Select(c => c.Id), results.Select(c => c.Id));
            Assert.All(results, c => Assert.Equal(0m, c.RelevanceScore));
        }
    }

    [Fact]
    public async Task EmptyRepositoryAndNoMatchesReturnEmpty()
    {
        Assert.Empty(await Service().SearchAsync(new()));
        repository.Items.Add(Company.Create("Acme", "https://acme.com"));
        Assert.Empty(await Service().SearchAsync(new(Search: "zzzz")));
        Assert.Empty(await Service().SearchAsync(new(Name: "Other")));
    }

    [Fact]
    public async Task RejectsUnsupportedSortBeforeRepositoryAccess()
    {
        var error = await Assert.ThrowsAsync<CompanyValidationException>(() => Service().SearchAsync(new(SortBy: "name")));
        Assert.Contains("sortBy", error.Errors.Keys);
    }

    [Fact]
    public async Task PropagatesRepositoryFailures()
    {
        repository.Fail = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().CreateAsync(new("Acme", "https://acme.com")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().GetByIdAsync(Guid.NewGuid()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().SearchAsync(new()));
    }

    private sealed class TrackingValidator : IRelevanceValidator
    {
        public int Calls { get; private set; }
        public CancellationToken Token { get; private set; }
        public Task<RelevanceResult> ValidateAsync(string companyName, string websiteUrl, CancellationToken cancellationToken = default)
        {
            Calls++;
            Token = cancellationToken;
            return Task.FromResult(new RelevanceResult(true, 1));
        }
    }

    private sealed class FakeRepository : ICompanyRepository
    {
        public List<Company> Items { get; } = [];
        public CancellationToken Token { get; private set; }
        public bool Fail { get; set; }
        private void Check(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Token = token;
            if (Fail) throw new InvalidOperationException("Repository unavailable.");
        }
        public Task AddAsync(Company company, CancellationToken cancellationToken = default)
        {
            Check(cancellationToken);
            Items.Add(company);
            return Task.CompletedTask;
        }
        public Task<Company?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            Check(cancellationToken);
            return Task.FromResult(Items.Find(c => c.Id == id));
        }
        public Task<IReadOnlyList<Company>> ListAsync(CancellationToken cancellationToken = default)
        {
            Check(cancellationToken);
            return Task.FromResult<IReadOnlyList<Company>>(Items.ToArray());
        }
    }
}
