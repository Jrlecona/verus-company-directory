using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Verus.Companies.Application;

namespace Verus.Companies.Tests;

public sealed class ApiTests
{
    [Fact]
    public async Task CreatesAndRetrievesResourceAcrossRequests()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var post = await client.PostAsJsonAsync("/api/companies", new CreateCompanyRequest(" Acme Inc ", " HTTPS://WWW.ACME.COM:443 "));
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        var created = (await post.Content.ReadFromJsonAsync<CompanyResponse>())!;
        Assert.Equal("Acme Inc", created.Name);
        Assert.Equal("https://www.acme.com/", created.WebsiteUrl);
        Assert.Equal("acme.com", created.Domain);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.EndsWith($"/api/companies/{created.Id}", post.Headers.Location!.ToString());
        var get = await client.GetAsync(post.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(created, await get.Content.ReadFromJsonAsync<CompanyResponse>());
        Assert.Single((await client.GetFromJsonAsync<CompanySearchItemResponse[]>("/api/companies"))!);
    }

    [Theory]
    [InlineData("{}", "name")]
    [InlineData("{\"name\":\"A\",\"websiteUrl\":\"https://acme.com\"}", "name")]
    [InlineData("{\"name\":\"Acme\",\"websiteUrl\":\"bad\"}", "websiteUrl")]
    [InlineData("{\"name\":\"Acme\",\"websiteUrl\":\"https://zzzz.com\"}", "websiteUrl")]
    [InlineData("{", "body")]
    [InlineData("null", "body")]
    [InlineData("", "body")]
    [InlineData("{\"name\":42,\"websiteUrl\":\"https://acme.com\"}", "name")]
    public async Task InvalidRequestsReturnFieldProblemsWithoutPersistence(string json, string field)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var response = await client.PostAsync("/api/companies", new StringContent(json, Encoding.UTF8, "application/json"));
        var problem = await AssertProblem(response, HttpStatusCode.BadRequest, "/api/companies");
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out var messages));
        Assert.False(string.IsNullOrWhiteSpace(messages[0].GetString()));
        Assert.Empty((await client.GetFromJsonAsync<CompanySearchItemResponse[]>("/api/companies"))!);
    }

    [Theory]
    [InlineData("/api/companies/99999999-9999-4999-8999-999999999999")]
    [InlineData("/api/companies/not-a-guid")]
    [InlineData("/missing")]
    public async Task MissingResourcesReturn404Problems(string path)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        await AssertProblem(await client.GetAsync(path), HttpStatusCode.NotFound, path);
    }

    [Fact]
    public async Task SearchFiltersAndRanksWithDeterministicTies()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        foreach (var (name, url) in new[] { ("Acne", "https://acne.com"), ("Zzzz", "https://zzzz.com"),
            ("Acme Inc", "https://acme.com"), ("Acme", "https://acmes.com"), ("Acme", "https://acmes.com") })
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/companies", new CreateCompanyRequest(name, url))).StatusCode);
        var ranked = (await client.GetFromJsonAsync<CompanySearchItemResponse[]>("/api/companies?search=acme&sortBy=relevance"))!;
        Assert.Equal(new[] { 100m, 94m, 94m, 67.5m }, ranked.Select(c => c.RelevanceScore));
        Assert.True(ranked[1].Id.CompareTo(ranked[2].Id) < 0);
        var filtered = (await client.GetFromJsonAsync<CompanySearchItemResponse[]>("/api/companies?search=ACME&name=%20INC%20&domain=WWW.ACME.COM"))!;
        Assert.Equal("Acme Inc", Assert.Single(filtered).Name);
        Assert.Empty((await client.GetFromJsonAsync<CompanySearchItemResponse[]>("/api/companies?search=nomatches"))!);
        Assert.Empty((await client.GetFromJsonAsync<CompanySearchItemResponse[]>("/api/companies?name=missing"))!);
        var all = (await client.GetFromJsonAsync<CompanySearchItemResponse[]>("/api/companies?search=&name=%20&domain="))!;
        Assert.Equal(5, all.Length);
        Assert.All(all, c => Assert.Equal(0m, c.RelevanceScore));
        Assert.Equal(all.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ThenBy(c => c.Id).Select(c => c.Id), all.Select(c => c.Id));
        var problem = await AssertProblem(await client.GetAsync("/api/companies?sortBy=name"), HttpStatusCode.BadRequest, "/api/companies");
        Assert.True(problem.GetProperty("errors").TryGetProperty("sortBy", out _));
    }

    [Fact]
    public async Task HostsAreIsolatedAndDefaultConfigurationIsEmpty()
    {
        using var first = new ApiFactory();
        using var second = new ApiFactory();
        using var one = first.CreateClient();
        using var two = second.CreateClient();
        Assert.False(first.Services.GetRequiredService<IConfiguration>().GetValue<bool>("SeedSampleData"));
        Assert.Empty((await one.GetFromJsonAsync<CompanySearchItemResponse[]>("/api/companies"))!);
        await one.PostAsJsonAsync("/api/companies", new CreateCompanyRequest("Acme", "https://acme.com"));
        Assert.Empty((await two.GetFromJsonAsync<CompanySearchItemResponse[]>("/api/companies"))!);
    }

    [Fact]
    public async Task ExplicitSeedingRunsAtStartupAndIsIdempotent()
    {
        using var factory = new ApiFactory(seed: true);
        using var client = factory.CreateClient();
        var initial = (await client.GetFromJsonAsync<CompanySearchItemResponse[]>("/api/companies"))!;
        Assert.Equal(2, initial.Length);
        await factory.Services.GetRequiredService<ICompanySeeder>().SeedAsync();
        Assert.Equal(initial, (await client.GetFromJsonAsync<CompanySearchItemResponse[]>("/api/companies"))!);
    }

    [Theory]
    [InlineData("http://localhost:4200", true)]
    [InlineData("https://unapproved.example", false)]
    public async Task CorsAllowsOnlyConfiguredOriginIncludingJsonPreflight(string origin, bool allowed)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/companies");
        preflight.Headers.Add("Origin", origin);
        preflight.Headers.Add("Access-Control-Request-Method", "POST");
        preflight.Headers.Add("Access-Control-Request-Headers", "content-type");
        var response = await client.SendAsync(preflight);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Origin"));
        if (allowed)
        {
            Assert.Equal(origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
            Assert.Contains("POST", string.Join(",", response.Headers.GetValues("Access-Control-Allow-Methods")));
            Assert.Contains("content-type", string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers")));
        }
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/companies");
        request.Headers.Add("Origin", origin);
        var get = await client.SendAsync(request);
        Assert.Equal(allowed, get.Headers.Contains("Access-Control-Allow-Origin"));
        using var invalid = new HttpRequestMessage(HttpMethod.Post, "/api/companies") { Content = JsonContent.Create(new CreateCompanyRequest("Acme", "bad")) };
        invalid.Headers.Add("Origin", origin);
        var bad = await client.SendAsync(invalid);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal(allowed, bad.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task UnexpectedErrorsAreSanitized()
    {
        using var factory = new ApiFactory(brokenRepository: true);
        using var client = factory.CreateClient();
        var problem = await AssertProblem(await client.GetAsync("/api/companies"), HttpStatusCode.InternalServerError, "/api/companies");
        Assert.DoesNotContain("secret", problem.GetRawText());
        Assert.False(problem.TryGetProperty("stackTrace", out _));
    }

    private static async Task<JsonElement> AssertProblem(HttpResponseMessage response, HttpStatusCode status, string path)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, body.GetProperty("status").GetInt32());
        Assert.Equal(path, body.GetProperty("instance").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("type").GetString()));
        return body;
    }

    private sealed class ApiFactory(bool? seed = null, bool brokenRepository = false) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            if (seed is not null) builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["SeedSampleData"] = seed.ToString() }));
            if (brokenRepository) builder.ConfigureServices(services =>
                services.Replace(ServiceDescriptor.Singleton<ICompanyRepository>(new BrokenRepository())));
        }
    }

    private sealed class BrokenRepository : ICompanyRepository
    {
        public Task AddAsync(Verus.Companies.Domain.Company company, CancellationToken cancellationToken = default) => throw new InvalidOperationException("secret");
        public Task<Verus.Companies.Domain.Company?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => throw new InvalidOperationException("secret");
        public Task<IReadOnlyList<Verus.Companies.Domain.Company>> ListAsync(CancellationToken cancellationToken = default) => throw new InvalidOperationException("secret");
    }
}
