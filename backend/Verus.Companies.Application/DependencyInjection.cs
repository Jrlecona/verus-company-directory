using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Verus.Companies.Application;

public static class DependencyInjection
{
    /// <summary>The composition root supplies persistence and logging; callers may replace the relevance strategy.</summary>
    public static IServiceCollection AddCompanyApplication(this IServiceCollection services)
    {
        services.TryAddSingleton<IRelevanceValidator, DomainHeuristicRelevanceValidator>();
        services.TryAddScoped<ICompanyService, CompanyService>();
        return services;
    }
}
