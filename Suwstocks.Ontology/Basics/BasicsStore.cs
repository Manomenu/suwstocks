using Dapper;
using Npgsql;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Companies;

namespace Suwstocks.Ontology.Basics;

public sealed class BasicsStore(NpgsqlDataSource dataSource)
{
    private const string LatestChecks = """
        SELECT DISTINCT ON (c.company) c.id, c.company, c.checked_at AS CheckedAt, c.filing, c.form, c.filed_on AS FiledOn,
            b.computed_on AS BreakpointsOn
        FROM basics_checks c LEFT JOIN share_issuance_breakpoints b ON b.id = c.breakpoints
        WHERE @company::text IS NULL OR c.company = @company
        ORDER BY c.company, c.id DESC
        """;

    private const string AnswersOf = """
        SELECT c.company, a.rule, a.verdict, a.gap, a.measured, a.compared, a.earlier, a.earlier_on AS EarlierOn, a.position,
            a.period_from AS PeriodFrom, a.period_to AS PeriodTo,
            (SELECT p.verdict FROM basics_checks pc JOIN basics_answers p ON p.basics_check = pc.id AND p.rule = a.rule
                WHERE pc.company = c.company AND pc.id < c.id AND pc.filing IS NOT NULL AND pc.filing <> c.filing
                ORDER BY pc.id DESC LIMIT 1) AS Previous
        FROM basics_answers a JOIN basics_checks c ON c.id = a.basics_check
        WHERE a.basics_check = ANY(@checks)
        """;

    public async Task<CompanyBasics?> LatestAsync(Ticker company, CancellationToken cancellationToken)
    {
        var (checks, answers) = await LatestOfAsync(company.Value, cancellationToken);
        return checks.SingleOrDefault() is { } check
            ? new CompanyBasics(new DateTimeOffset(check.CheckedAt), check.ToFiling(), Ordered(answers[check.Company]))
            : null;
    }

    public async Task<IReadOnlyList<BasicsSummary>> SummariesAsync(CancellationToken cancellationToken)
    {
        var (checks, answers) = await LatestOfAsync(null, cancellationToken);
        return [.. checks.Select(check => BasicsSummary.Of(check.Company, [.. answers[check.Company]]))];
    }

    public async Task<IReadOnlyList<BasicsState>> StatesAsync(CancellationToken cancellationToken)
    {
        var (checks, answers) = await LatestOfAsync(null, cancellationToken);
        return
        [
            .. checks.Select(check => new BasicsState(
                check.Company,
                new DateTimeOffset(check.CheckedAt),
                check.Filing,
                check.BreakpointsOn,
                answers[check.Company].Select(answer => answer.Rule).ToHashSet(),
                answers[check.Company].Any(answer => answer.Gap is { } gap && BasicsGaps.IsInterruption(gap))
            )),
        ];
    }

    public async Task<IReadOnlyList<ForecastInput>> ForecastsAsync(Ticker company, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var rows = await connection.QueryAsync<ForecastInput>(
            new CommandDefinition(
                "SELECT fiscal_year_end AS FiscalYearEnd, known_on AS KnownOn, eps FROM earnings_forecasts WHERE company = @company",
                new { company = company.Value },
                cancellationToken: cancellationToken
            )
        );
        return [.. rows];
    }

    public async Task<IssuanceBreakpoints?> BreakpointsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<BreakpointsRow>(
            new CommandDefinition(
                "SELECT computed_on AS ComputedOn, companies, quantiles FROM share_issuance_breakpoints ORDER BY computed_on DESC LIMIT 1",
                cancellationToken: cancellationToken
            )
        );
        return row?.ToBreakpoints();
    }

    internal static async Task<long> AddCheckAsync(ActionScope scope, RecordBasicsInput input, CancellationToken cancellationToken)
    {
        long? breakpoints = input.Breakpoints is { } issued
            ? await scope.Connection.QuerySingleAsync<long>(
                scope.Command(
                    """
                    INSERT INTO share_issuance_breakpoints (computed_on, companies, quantiles) VALUES (@computedOn, @companies, @quantiles)
                    ON CONFLICT (computed_on) DO UPDATE SET companies = EXCLUDED.companies, quantiles = EXCLUDED.quantiles
                    RETURNING id
                    """,
                    new
                    {
                        computedOn = issued.ComputedOn,
                        companies = issued.Companies,
                        quantiles = issued.Quantiles.ToArray(),
                    },
                    cancellationToken
                )
            )
            : null;
        var check = await scope.Connection.QuerySingleAsync<long>(
            scope.Command(
                """
                INSERT INTO basics_checks (company, filing, form, filed_on, breakpoints)
                VALUES (@company, @filing, @form, @filedOn, @breakpoints) RETURNING id
                """,
                new
                {
                    company = input.Company,
                    filing = input.Filing?.Accession,
                    form = input.Filing is { } filing ? ReportForms.SecForm(filing.Form) : null,
                    filedOn = input.Filing?.FiledOn,
                    breakpoints,
                },
                cancellationToken
            )
        );
        foreach (var answer in input.Answers)
        {
            await scope.Connection.ExecuteAsync(
                scope.Command(
                    """
                    INSERT INTO basics_answers (basics_check, rule, verdict, gap, measured, compared, earlier, earlier_on, position, period_from, period_to)
                    VALUES (@check, @rule, @verdict, @gap, @measured, @compared, @earlier, @earlierOn, @position, @from, @to)
                    """,
                    new
                    {
                        check,
                        rule = KebabCase.Of(answer.Rule),
                        verdict = KebabCase.Of(answer.Verdict),
                        gap = answer.Gap is { } gap ? KebabCase.Of(gap) : null,
                        answer.Measured,
                        answer.Compared,
                        answer.Earlier,
                        answer.EarlierOn,
                        answer.Position,
                        answer.From,
                        answer.To,
                    },
                    cancellationToken
                )
            );
        }
        foreach (var forecast in input.Forecasts)
        {
            await scope.Connection.ExecuteAsync(
                scope.Command(
                    """
                    INSERT INTO earnings_forecasts (company, fiscal_year_end, known_on, eps) VALUES (@company, @fiscalYearEnd, @knownOn, @eps)
                    ON CONFLICT DO NOTHING
                    """,
                    new
                    {
                        company = input.Company,
                        forecast.FiscalYearEnd,
                        forecast.KnownOn,
                        forecast.Eps,
                    },
                    cancellationToken
                )
            );
        }
        return check;
    }

    private static List<BasicsAnswer> Ordered(IEnumerable<BasicsAnswer> answers) => [.. answers.OrderBy(answer => answer.Rule)];

    private async Task<(IReadOnlyList<BasicsCheckRow> Checks, ILookup<string, BasicsAnswer> Answers)> LatestOfAsync(
        string? company,
        CancellationToken cancellationToken
    )
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var checks = (
            await connection.QueryAsync<BasicsCheckRow>(
                new CommandDefinition(LatestChecks, new { company }, cancellationToken: cancellationToken)
            )
        ).ToList();
        var answers = await connection.QueryAsync<BasicsAnswerRow>(
            new CommandDefinition(
                AnswersOf,
                new { checks = checks.Select(check => check.Id).ToArray() },
                cancellationToken: cancellationToken
            )
        );
        return (checks, answers.ToLookup(row => row.Company, row => row.ToAnswer()));
    }
}
