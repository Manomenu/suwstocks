using Dapper;
using Npgsql;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Knowledge;

public sealed class KnowledgeSearch(NpgsqlDataSource dataSource, KnowledgeStore knowledge, EventStore events)
{
    public const int MostHits = 20;

    private const double SimilarEnough = 0.6;

    private const string SelectSlots = """
        SELECT id, ticker, name, followed
        FROM (
            SELECT s.id, c.ticker, c.name, c.followed, max(greatest(
                word_similarity(@text, coalesce(o.text, '')),
                word_similarity(@text, coalesce(s.subject, f.name, rival.name, ''))
            )) AS similarity
            FROM slots s
            LEFT JOIN factors f ON f.id = s.factor
            JOIN companies c ON c.ticker = s.company OR EXISTS (
                SELECT 1 FROM observations d JOIN slots ds ON ds.id = d.slot
                WHERE ds.company = c.ticker AND ds.indicator = ANY(@dependsOn) AND lower(d.text) = lower(f.name)
            )
            LEFT JOIN companies rival ON rival.ticker = s.competitor
            JOIN observations o ON o.slot = s.id
            GROUP BY s.id, c.ticker
        ) hits
        WHERE similarity >= @similarEnough
        ORDER BY similarity DESC, id DESC, ticker
        LIMIT @mostHits
        """;

    private const string SelectEvents = """
        SELECT e.id, c.ticker, c.name, c.followed
        FROM events e JOIN companies c ON c.ticker = e.company
        WHERE e.merged_into IS NULL AND word_similarity(@text, e.title) >= @similarEnough
        ORDER BY word_similarity(@text, e.title) DESC, e.id DESC
        LIMIT @mostHits
        """;

    public async Task<IReadOnlyList<Relation>> RelationsAsync(Ticker company, CancellationToken cancellationToken)
    {
        var named = await knowledge.KnowledgeAsync(company, asOf: null, cancellationToken);
        var found = new List<Relation>();
        foreach (var recorder in named.CompetitorOf)
        {
            var known = await knowledge.KnowledgeAsync(Stored(recorder.Ticker), asOf: null, cancellationToken);
            found.AddRange(
                known
                    .Competitors.Where(competitor => competitor.Competitor?.Ticker == company.Value)
                    .Select(competitor => new Relation(recorder, [.. competitor.Slots.Where(slot => slot.Id is not null)]))
            );
        }
        return found;
    }

    public async Task<KnowledgeFound> FindAsync(string text, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new KnowledgeFound([], []);
        }
        var parameters = new
        {
            text = text.Trim(),
            similarEnough = SimilarEnough,
            mostHits = MostHits,
            dependsOn = KnowledgeStore.DependsOn,
        };
        IReadOnlyList<HitRow> slotHits;
        IReadOnlyList<HitRow> eventHits;
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            slotHits =
            [
                .. await connection.QueryAsync<HitRow>(
                    new CommandDefinition(SelectSlots, parameters, cancellationToken: cancellationToken)
                ),
            ];
            eventHits =
            [
                .. await connection.QueryAsync<HitRow>(
                    new CommandDefinition(SelectEvents, parameters, cancellationToken: cancellationToken)
                ),
            ];
        }
        return new KnowledgeFound(await FactsAsync(slotHits, cancellationToken), await EventsAsync(eventHits, cancellationToken));
    }

    private async Task<IReadOnlyList<FoundFact>> FactsAsync(IReadOnlyList<HitRow> hits, CancellationToken cancellationToken)
    {
        var facts = new Dictionary<(long, string), FoundFact>();
        foreach (var company in hits.Select(CompanyOf).Distinct())
        {
            var known = await knowledge.KnowledgeAsync(Stored(company.Ticker), asOf: null, cancellationToken);
            foreach (var fact in known.FactsOf(company))
            {
                if (fact.Slot.Id is { } id)
                {
                    facts[(id, company.Ticker)] = fact;
                }
            }
        }
        return [.. hits.Select(hit => facts[(hit.Id, hit.Ticker)])];
    }

    private async Task<IReadOnlyList<FoundEvent>> EventsAsync(IReadOnlyList<HitRow> hits, CancellationToken cancellationToken)
    {
        var found = new Dictionary<long, FoundEvent>();
        foreach (var company in hits.Select(CompanyOf).Distinct())
        {
            foreach (var happened in await events.EventsAsync(Stored(company.Ticker), asOf: null, cancellationToken))
            {
                found[happened.Id] = new FoundEvent(company, happened);
            }
        }
        return [.. hits.Select(hit => found[hit.Id])];
    }

    private static Company CompanyOf(HitRow hit) => new(hit.Ticker, hit.Name, hit.Followed);

    private static Ticker Stored(string ticker) =>
        Ticker.Parse(ticker) ?? throw new InvalidOperationException($"The stored ticker {ticker} is not a US ticker.");
}
