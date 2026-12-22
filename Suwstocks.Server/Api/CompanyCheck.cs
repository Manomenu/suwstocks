using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Api;

internal sealed record CompanyCheck(
    string Ticker,
    string Name,
    DateTimeOffset? CheckedAt,
    bool Overdue,
    bool CheckedThisMorning,
    DateTimeOffset NextCheckAt
)
{
    private static readonly TimeSpan Fresh = TimeSpan.FromHours(24);

    public static CompanyCheck Of(FollowedResearch company, DateTimeOffset now, DateTimeOffset lastMorning, DateTimeOffset nextMorning) =>
        new(
            company.Ticker,
            company.Name,
            company.CheckedAt,
            company.CheckedAt is not { } checkedAt || now - checkedAt > Fresh,
            company.CheckedAt >= lastMorning,
            nextMorning
        );
}
