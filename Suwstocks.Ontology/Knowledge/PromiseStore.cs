using Dapper;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

internal static class PromiseStore
{
    public static async Task<long> PromiseForChangeAsync(
        ActionScope scope,
        PromiseAddress address,
        PromiseAuthor author,
        string words,
        DateOnly? deadline,
        CancellationToken cancellationToken
    )
    {
        var parameters = new
        {
            company = address.Owner.Company,
            factor = address.Owner.Factor,
            indicator = KebabCase.Of(address.Indicator),
            subject = address.Subject,
            period = address.Period,
            stage = address.Stage is { } stage ? KebabCase.Of(stage) : null,
            low = address.Low,
            high = address.High,
            authorKind = KebabCase.Of(author.Kind),
            author = author.Name,
            words,
            deadline,
            now = scope.Now,
        };
        await scope.Connection.ExecuteAsync(
            scope.Command(
                """
                INSERT INTO promises (company, factor, indicator, subject, period, stage, low, high, author_kind, author, words, deadline, recorded_at)
                VALUES (@company, @factor, @indicator, @subject, @period, @stage, @low, @high, @authorKind, @author, @words, @deadline, @now)
                ON CONFLICT DO NOTHING
                """,
                parameters,
                cancellationToken
            )
        );
        return await scope.Connection.QuerySingleAsync<long>(
            scope.Command(
                """
                SELECT id FROM promises
                WHERE company IS NOT DISTINCT FROM @company AND factor IS NOT DISTINCT FROM @factor AND indicator = @indicator
                    AND lower(subject) IS NOT DISTINCT FROM lower(@subject) AND period IS NOT DISTINCT FROM @period
                    AND stage IS NOT DISTINCT FROM @stage AND low IS NOT DISTINCT FROM @low AND high IS NOT DISTINCT FROM @high
                    AND deadline IS NOT DISTINCT FROM @deadline AND author_kind = @authorKind AND lower(author) = lower(@author)
                FOR UPDATE
                """,
                parameters,
                cancellationToken
            )
        );
    }

    public static Task BackAsync(ActionScope scope, long promise, long source, Evidence? evidence, CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(
            scope.Command(
                """
                INSERT INTO promise_sources (promise, source, added_at, evidence_kind, evidence) VALUES (@promise, @source, @now, @kind, @words)
                ON CONFLICT (promise, source) DO UPDATE SET
                    evidence_kind = COALESCE(promise_sources.evidence_kind, EXCLUDED.evidence_kind),
                    evidence = COALESCE(promise_sources.evidence, EXCLUDED.evidence)
                """,
                new
                {
                    promise,
                    source,
                    now = scope.Now,
                    kind = evidence?.KindColumn,
                    words = evidence?.WordsColumn,
                },
                cancellationToken
            )
        );
}
