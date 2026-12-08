namespace Verus.Companies.Application;

public sealed class DomainHeuristicRelevanceValidator : IRelevanceValidator
{
    public Task<RelevanceResult> ValidateAsync(string companyName, string websiteUrl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var score = RelevanceScoring.Best(RelevanceScoring.Normalize(companyName, true),
            RelevanceScoring.DomainTokens(websiteUrl));
        return Task.FromResult(new RelevanceResult(score >= 0.75, score,
            score >= 0.75 ? null : "Website domain must be relevant to the company name."));
    }
}
