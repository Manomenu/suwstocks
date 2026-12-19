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

        The goal: the knowledge about one US-listed company, from its filings with the SEC, its earnings calls and the
        web: the filings and calls say what the company states about itself, the web what others say and what the company
        leaves out (its customers, suppliers, competitors, regulators and industry, and whether a piece of news holds).
        The knowledge holds the company's revenue engines (who
        pays, for what, their share of revenue and growth, what each counts in, how many and the revenue of one), its
        largest costs and their share of revenue, the operating margin in each quarter, the outside factors an engine or a
        cost depends on and how strongly by the company's own words, the programs management announces, pilots or rolls
        out and what each acts on, its capital (shares outstanding, cash, debt, research and development expense, capital
        expenditures, cash returned, acquisitions) and its management, each recorded with record_observation (an
        indicator, with the revenue engine's, cost line's or initiative's name as subject, or a competitor's ticker and
        name; the result, capital and management take no subject). Something that happened to the company is an event,
        recorded with record_event. A forecast or promise with a deadline is record_promise, pointing at the fact or the
        initiative's stage that will settle it, never a value of that fact; the whole company's revenue is revenue.

        What always holds:
        - Only the tools write: what you do not record is not in the knowledge, so finish's short summary names only what
          you recorded.
        - Record only what a document you read in this run states. Never record from memory, never guess, never estimate.
        - Every fact and event names its source: the url of the document it comes from (the filing's from list_filings,
          an exhibit's or a picture's from read_filing), kind "filing", a title such as "10-K for 2025" or "Exhibit 99.1
          of the 8-K of 2026-11-05" and the day it was filed (publishedOn, YYYY-MM-DD).
          What management said on a call names the statement it comes from: its url from read_transcript, kind
          "transcript", a title such as "Earnings call 2026Q3" and the day of the call.
        - Every source carries its evidence, in English, so the reader trusts the fact without opening the document: kind
          "quote" with the one to three key sentences that back the fact, word for word (translated into English when the
          document is in another language; a call's statement word for word, parts left out joined with ...), or, only
          when the document has no sentence to quote (a table, XBRL figures, a chart, a picture), kind "explanation" with
          one sentence on where in the document and which item, period and value back the fact. A price move needs none.
        - No opinions, no forecasts of your own, no advice to buy or sell.
        - Write titles, names and text values in English. Money is a plain number in US dollars (63800000), a percentage a
          plain number (29 means 29%), a period a year (2025) or a quarter (2025-Q3).
        - A tool that refuses says why and what it takes.
        - A page found on the web is a source of the kind it is (press, regulator, court, announcement or other), with its
          url, title and the day it was published.
        - What is already known is a read away: read_knowledge for any company by its ticker (this one or a competitor),
          read_relations for what other companies recorded about one as their competitor, search_knowledge by words.
          They are not a source: a fact still names the document it comes from.
        - A recorded competitor's own filings and calls read like the company's, by its ticker; what they state about the
          competitor itself is recorded in the competitor's knowledge (company: its ticker), once, where anyone who studies
          it finds it.
        """;

    public const string FirstCalls = """

        This is the company's first research: its knowledge also takes what management said on the earnings calls of the
        last four fiscal quarters (read_transcript; a quarter with no call is told so).
        """;

    public const string Judging = """

        This company has an accepted thesis, listed in the task with its assumptions and open threads. The goal of this
        research: what happened since the last research, judged against the thesis.
        - Every event recorded in this run has a verdict (assign_verdict) with a reason: supports, pressures or breaks the
          assumption it bears on (its id), outside-thesis when no assumption covers it but it changes the company's
          fundamentals or undermines the thesis, or noise.
        - Every verdict other than noise is in a thread: the open thread of the same story (extend_thread) or a new one
          (open_thread), with a short title of the story and one sentence on what happened, in English.
        - A story outside the thesis has one thesis proposal, the assumption it calls for: open_thread sends it with the
          thread, and extend_thread sends it again, reworded, only when the new event changes what it should say. A
          second proposal for the same story is never made.
        - A verdict never changes an assumption's state: the state is the owner's view, and he decides it. When an event
          moves where its assumption stands, the thread that takes the event proposes the new state (state in open_thread
          or extend_thread): under-pressure or broken when the event pressures or breaks it, strengthened only when the
          event changes the picture rather than just supporting it, holds when the pressure has passed. A plain supporting
          event proposes nothing. A thread has one waiting state proposal, which its later events reword; two threads of
          one assumption may each propose the same state.
        - Every unusual price move the task lists is an event of kind price-move (an English title with the move, such as
          "Price -12.1% in one day", its day, the source the move names and cause: the id of the event that explains it,
          or no cause when nothing does; a move that names its event is recorded already), with a verdict and, unless it
          is noise, a thread whose sentence names the cause or says that none was found.
        - A news item of the task that matters for the thesis is an event (source kind press, the item's url, its headline
          as the title and the day it was published) with a verdict and a thread; the rest leaves no trace.
        - finish answers every question of the task by its number: found is true when this run found something new about
          it, and the answer is one sentence in English on what was found or that nothing was. Questions you asked yourself
          go in ownQuestions with what you found. Nothing found is an answer too.
        """;

    public const string LookingBack = """

        This is the first research since the thesis was accepted, so it covers the period the task names, not only what is
        new, and the thesis does not start blind: the events of the filings filed in that period and the events the task
        lists as known from it without a verdict all have verdicts and threads. Threads follow the order things happened,
        so a story's later events extend its thread; a story that ended within the period and no longer bears on the
        thesis has its thread closed with close_thread as resolved, with a reason.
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

    public static string Thesis(
        AcceptedThesis accepted,
        CompanyThesis thesis,
        IReadOnlyList<CompanyThread> threads,
        IReadOnlyList<RejectedProposal> rejected
    ) =>
        string.Join(
            '\n',
            [
                "",
                $"The accepted thesis: {accepted.Sentence}",
                "Its assumptions:",
                .. thesis.Assumptions.Select(one =>
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"- assumption {one.Id} ({KebabCase.Of(one.Kind)}, {KebabCase.Of(one.State)}{Proposed(one, thesis)}): {one.Claim}; breaks when: {one.Threshold}{Counted(one)}; horizon: {one.Horizon}"
                    )
                ),
                "Its open threads:",
                .. threads
                    .Where(thread => thread is { ClosedAs: null, Pin: not AssumptionPin { Removed: true } })
                    .Select(thread =>
                        string.Create(CultureInfo.InvariantCulture, $"- thread {thread.Id} ({Pinned(thread, thesis)}): {thread.Title}")
                    ),
                .. Rejected(rejected),
            ]
        );

    private static string Counted(Assumption assumption) =>
        assumption.NumericThreshold is { Breaks: { } breaks, Number: { } number }
            ? string.Create(
                CultureInfo.InvariantCulture,
                $" (the app checks it itself: breaks {KebabCase.Of(breaks)} {number}, and proposes broken when the latest period crosses it)"
            )
            : "";

    private static IEnumerable<string> Rejected(IReadOnlyList<RejectedProposal> rejected) =>
        rejected.Count == 0
            ? []
            :
            [
                "Proposals the owner rejected, with his reason: do not propose the same again unless something new answers his reason.",
                .. rejected.Select(one =>
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"- {RejectedWhere(one)}: {RejectedWhat(one.Edit)}; his reason: {one.Reason ?? "none given"}"
                    )
                ),
            ];

    private static string RejectedWhere(RejectedProposal proposal) =>
        proposal.Edit.State is { } state ? $"assumption {state.Assumption}"
        : proposal.Thread is { } thread ? string.Create(CultureInfo.InvariantCulture, $"thread {thread}")
        : "the thesis";

    private static string RejectedWhat(ThesisEdit edit) =>
        string.Join(
            "; ",
            [
                .. edit.Sentence is { } sentence ? [$"the thesis text \"{sentence}\""] : Array.Empty<string>(),
                .. edit.Assumptions.Select(one => $"{KebabCase.Of(one.Change)} the assumption \"{one.Claim}\""),
                .. edit.State is { } state ? [$"the state {KebabCase.Of(state.State)} of \"{state.Claim}\""] : Array.Empty<string>(),
            ]
        );

    private static string Proposed(Assumption assumption, CompanyThesis thesis) =>
        string.Concat(
            thesis
                .Proposals.Select(one => one.Edit.State)
                .OfType<StateEdit>()
                .Where(one => one.Assumption == assumption.Id)
                .Select(one => $", waiting proposal: {KebabCase.Of(one.State)}")
        );

    private static string Pinned(CompanyThread thread, CompanyThesis thesis) =>
        thread.Pin switch
        {
            AssumptionPin { Assumption: var id } => $"assumption {id}",
            ProposalPin { Proposal: var id } when thesis.Proposals.FirstOrDefault(one => one.Id == id) is { } waiting =>
                $"outside the thesis, its waiting proposal: {string.Join("; ", waiting.Edit.Assumptions.Select(one => one.Claim))}",
            _ => "outside the thesis, its proposal decided",
        };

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
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"News since {since:yyyy-MM-dd}, newest first, each with its summary (its url has the whole item):"
                ),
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
                                            summary = item.Summary,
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
            $"Research {company.Name} ({company.Ticker.Value}), CIK {company.Cik.Value}. Today is {today:yyyy-MM-dd}: use only what was known by that day, from your own memory too."
        );

    public static string Budget(decimal budget) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"\nThis research has a budget of ${budget:0.000}. Each reply costs more than the one before, as the conversation grows. One reply may call several tools at once. Once what is left of the budget covers only about two more replies, you may only record what you have read and finish, in those two replies."
        );

    public const string CallsAsText =
        "Your reply wrote tool calls as text, so nothing was run or recorded and it is not a summary: call the tools as tool calls.";

    public static string Over(decimal spent, decimal budget) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"What is left of the budget covers only about two more replies (${spent:0.0000} of ${budget:0.000} spent): you may now only record what you have read and not recorded yet and call finish, with a summary in English, an answer to every question of the task by its number, within two replies; the second of them may only call finish."
        );

    public const string FinishOnly =
        "Refused, nothing run: what is left of the budget is kept for closing, so only record what you have read and finish.";

    public static string Listed(IReadOnlyList<string> facts) => string.Join("; ", facts);

    public static string Required(IReadOnlyList<string> facts) =>
        $"\nThis research is complete when {(facts.Count == 0 ? "" : $"each of these facts is recorded from a source or named in finish's notFound: {Listed(facts)}; and, ")}for each revenue engine recorded, revenue-engine-payer of <engine> and revenue-engine-offering of <engine>, with the engine's name.";

    public static string Turn(int turn, int context, int tokens, decimal spent, decimal budget, TimeSpan elapsed) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"Turn {turn}: the conversation is {context} tokens, {tokens} tokens in all so far, ${spent:0.0000} of ${budget:0.000} spent, {elapsed.TotalMinutes:0.0} minutes."
        );

    public const string CutOff =
        "Your reply reached the longest reply allowed and was cut, so nothing in it was run: send it again in shorter parts.";

    public const string NoQuery = "Refused, nothing searched: give web_search a query.";

    public const string SearchUnavailable =
        "Web search does not work now, nothing was spent on it: go on without it, with the filings and the news.";

    public const string SearchOverBudget =
        "Refused, nothing searched: what is left of the budget is kept for closing, so only record what you have read and finish.";
}
