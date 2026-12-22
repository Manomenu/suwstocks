using System.Globalization;
using System.Text.Json;
using Suwstocks.Ontology.Actions;
using Suwstocks.Ontology.Knowledge;
using Suwstocks.Ontology.Thesis;
using Suwstocks.Ontology.Threads;

namespace Suwstocks.Server.Research;

internal static class ResearchPrompt
{
    public const string System = """
        You are the researcher of suwstocks, an app that keeps the knowledge about the companies its owner studies.
        Read the company's filings with the SEC and its earnings calls with your tools, record the facts and events they
        state, and call finish with a short summary.

        - Record only what a document you read in this run states, and name it as the source: its url, kind, title and day,
          with a quote, or an explanation when there is no sentence to quote.
        - No opinions, no forecasts of your own, no advice to buy or sell.
        - Write in English. Money is a plain number in US dollars, a percentage a plain number, a period a year (2025) or a
          quarter (2025-Q3).
        - When a tool refuses, read its reason and correct the call.
        """;

    public const string FirstCalls = """

        This is the company's first research: read its earnings calls of the last four fiscal quarters too.
        """;

    public const string Judging = """

        This company has an accepted thesis, listed in the task. Give each event you recorded a verdict for the thesis with
        assign_verdict and, unless it is noise, put it in a thread. Judge the listed price moves and news the same way.
        Answer every question of the task in finish.
        """;

    public const string LookingBack = """

        This is the first research since the thesis was accepted: judge the events of the period the task names too, in the
        order they happened, and close a thread whose story has ended.
        """;

    public static string Back(int days, DateOnly since, IReadOnlyList<CompanyEvent> unjudged) =>
        string.Join(
            '\n',
            [
                "",
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The period to look back over: the last {days} days, since {since:yyyy-MM-dd}."
                ),
                "The company's events known from this period without a verdict:",
                .. unjudged.Select(one =>
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"- event {one.Id} ({one.OccurredOn:yyyy-MM-dd}, {KebabCase.Of(one.Kind)}): {one.Title}"
                    )
                ),
            ]
        );

    public static string Thesis(AcceptedThesis accepted, CompanyThesis thesis, IReadOnlyList<CompanyThread> threads) =>
        string.Join(
            '\n',
            [
                "",
                $"The accepted thesis: {accepted.Sentence}",
                "Its assumptions:",
                .. thesis.Assumptions.Select(one =>
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"- assumption {one.Id} ({KebabCase.Of(one.Kind)}, {KebabCase.Of(one.State)}): {one.Claim}; breaks when: {one.Threshold}; horizon: {one.Horizon}"
                    )
                ),
                "Its open threads:",
                .. threads
                    .Where(thread => thread is { ClosedAs: null, Pin: not AssumptionPin { Removed: true } })
                    .Select(thread =>
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"- thread {thread.Id} ({(thread.Pin is AssumptionPin { Assumption: var id } ? $"assumption {id}" : "outside the thesis")}): {thread.Title}"
                        )
                    ),
            ]
        );

    public static string Moves(IReadOnlyList<MoveToJudge> moves, IReadOnlyList<CompanyEvent> known) =>
        string.Join(
            '\n',
            [
                "",
                $"Unusual price moves to judge: the company's change on the day minus its beta times the S&P 500's (measured by {TiingoClient.Market}) is more than {PriceMoves.Times} times its typical size, the standard deviation of that difference over the sessions before (the last {PriceMoves.Sessions}, or all of them from {PriceMoves.FewestSessions} on when the company has fewer), which also give the beta. Changes are in percent:",
                .. moves.Select(one =>
                    "- "
                    + JsonSerializer.Serialize(
                        new
                        {
                            day = one.Move.Day,
                            change = Math.Round(one.Move.Change, 2),
                            sp500 = Math.Round(one.Move.MarketChange, 2),
                            beta = Math.Round(one.Move.Beta, 2),
                            typical = Math.Round(one.Move.Typical, 2),
                            @event = one.Event,
                            source = new SourceInput(one.Source, SourceKind.Prices, one.SourceTitle, one.Move.Day),
                        },
                        JsonSerializerOptions.Web
                    )
                ),
                "The company's known events around these days:",
                .. known.Select(one =>
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"- event {one.Id} ({one.OccurredOn:yyyy-MM-dd}, {KebabCase.Of(one.Kind)}): {one.Title}"
                    )
                ),
            ]
        );

    private const int SummaryLength = 300;

    public static string Questions(IReadOnlyList<ResearchQuestion> questions) =>
        string.Join(
            '\n',
            [
                "",
                "Questions to answer in finish, each by its number:",
                .. questions.Select(one => string.Create(CultureInfo.InvariantCulture, $"- question {one.Number}: {one.Asked}")),
            ]
        );

    public static string News(DateOnly since, IReadOnlyList<NewsAbout> news) =>
        string.Join(
            '\n',
            [
                "",
                string.Create(CultureInfo.InvariantCulture, $"News since {since:yyyy-MM-dd}, newest first:"),
                .. news.SelectMany(about =>
                    (IEnumerable<string>)
                        [
                            $"About {about.Name} ({about.Ticker}):",
                            .. about.Items.Count == 0
                                ? ["- none"]
                                : about.Items.Select(item =>
                                    "- news "
                                    + JsonSerializer.Serialize(
                                        new
                                        {
                                            publishedOn = DateOnly.FromDateTime(item.PublishedAt.UtcDateTime),
                                            headline = item.Headline,
                                            summary = item.Summary.Length > SummaryLength ? item.Summary[..SummaryLength] : item.Summary,
                                            publisher = item.Source,
                                            url = item.Url,
                                        },
                                        JsonSerializerOptions.Web
                                    )
                                ),
                        ]
                ),
            ]
        );

    public static string Task(SecCompany company, DateOnly today) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"Research {company.Name} ({company.Ticker.Value}), CIK {company.Cik.Value}. Today is {today:yyyy-MM-dd}."
        );

    public static string Budget(decimal budget) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"\nThis research has a budget of ${budget:0.000}. Each reply costs more than the one before, as the conversation grows, and a web search with reading what it found costs as much as several replies, so spend searches on what the documents miss. One reply may call several tools at once. Read only the parts of a document that matter and record as you go. Once the budget is spent, you may only record what you have read and finish, for at most two more replies."
        );

    public const string CallsAsText =
        "Your reply wrote tool calls as text, so nothing was run or recorded and it is not a summary: call the tools as tool calls.";

    public static string Over(decimal spent, decimal budget) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"The budget is spent (${spent:0.0000} of ${budget:0.000}): you may now only record what you have read and not recorded yet and call finish, with a summary in English, an answer to every question of the task by its number, within two replies; the second of them may only call finish."
        );

    public const string FinishOnly = "Refused, nothing run: the budget is spent, so only record what you have read and finish.";

    public static string Spent(decimal spent, decimal budget) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"Spent ${spent:0.0000} of ${budget:0.000}. Record now what you have read and not recorded yet."
        );

    public static string Listed(IReadOnlyList<string> facts) => string.Join("; ", facts);

    public static string Missing(IReadOnlyList<string> facts) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"Not recorded yet: {Listed(facts)}. Finish is refused until each is recorded from a document or listed in finish's notFound."
        );

    public const string Searches =
        "\nYou may search the web with web_search, one query a call: use it for what the filings and the news miss (industry sites, regulators, customers, suppliers, competitors) and for the questions of the task. A page you found is a source of the kind it is (press, regulator, court, announcement or other), with its url and title.";

    public const string NoQuery = "Refused, nothing searched: give web_search a query.";

    public const string SearchUnavailable =
        "Web search does not work now, nothing was spent on it: go on without it, with the filings and the news.";

    public const string SearchOverBudget = "Refused, nothing searched: the budget is spent, so only record what you have read and finish.";
}
