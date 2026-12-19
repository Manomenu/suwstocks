using System.Diagnostics;

namespace Suwstocks.Ontology.Actions;

public static class RefusalDetail
{
    public static string Of(ActionRefusal reason) =>
        reason switch
        {
            ActionRefusal.ActorNotAllowed =>
                "This actor may not run this action: GET /api/actions lists who may run each one; an owner-only action runs only on the owner's word.",
            ActionRefusal.TickerInvalid =>
                "Send the ticker of a US-listed company: 1 to 5 letters, optionally a class suffix such as BRK.B.",
            ActionRefusal.CompanyNameUnavailable =>
                "The official name of the company cannot be read from the list of US-listed companies now: try again in a few minutes.",
            ActionRefusal.CompanyUnknown => "No company has this ticker: add it first.",
            ActionRefusal.CompanyAlreadyFollowed => "The company is already followed: there is nothing to change.",
            ActionRefusal.CompanyNotFollowed => "The company is not followed: there is nothing to change.",
            ActionRefusal.SourceMissing => "Every fact needs its source: send the document's url, kind, title and publication date.",
            ActionRefusal.SourceInvalid => "Send the source as an absolute http(s) url with the document's title and its publication date.",
            ActionRefusal.FactorUnknown =>
                "This company depends on no factor of this name: record what its revenue engine or cost line depends on first, with this name, and read the company's knowledge for the factors' names.",
            ActionRefusal.PromiseIncomplete =>
                "A promise needs who said it (its kind and name) and their words; send its deadline, or none when it has no deadline.",
            ActionRefusal.PromiseTargetInvalid =>
                "A promise points at what will settle it: a fact of the company or of a factor it depends on that takes a number, with its subject and period and the promised value as low and high (equal for one number, low not above high); or an initiative's stage (any but abandoned), with the initiative's name and no period nor value.",
            ActionRefusal.StatementUnknown =>
                "A transcript source must be the url of one statement of a transcript you read with read_transcript, as it gives it.",
            ActionRefusal.EvidenceMissing =>
                "Every source carries its evidence in English: kind quote with the key sentences that back the fact, word for word (translated when the source is in another language), or kind explanation with one sentence on where in the source and which item, period and value back it when the source has no sentence to quote (a table, a chart, a picture).",
            ActionRefusal.QuoteNotSaid =>
                "A transcript source's evidence is a quote of the key sentences of the statement it names, word for word as read_transcript gives them; join parts left out with ...",
            ActionRefusal.TranscriptInvalid =>
                "Send the transcript's quarter (such as 2026Q3), its url and at least one statement, each with its speaker and words.",
            ActionRefusal.ConsensusInvalid =>
                "Send the day the consensus was read, its url and at least one period, each with its label (2027 or 2026-Q3) and the day it ends.",
            ActionRefusal.ConsensusUnknown =>
                "A consensus source must be the url of the analysts' consensus you read with read_consensus, as it gives it.",
            ActionRefusal.ConsensusNotInCopy =>
                "An analysts' promise is the consensus as read: author kind analysts, a consensus source from read_consensus, and the company's revenue of one period it lists, with that period's lowest and highest revenue estimate as low and high.",
            ActionRefusal.SubjectInvalid =>
                "Name the revenue engine, the initiative or the factor, give a competitor's ticker (another company's), and send no subject for capital and management.",
            ActionRefusal.IndicatorMissing => "Every fact names its indicator: send one of the indicators the contract lists.",
            ActionRefusal.PeriodInvalid =>
                "Send the period the value is about as 2025 or 2025-Q3 (a year for an initiative's stage), and none for a fact without a period.",
            ActionRefusal.ValueInvalid =>
                "Send exactly the value the indicator takes: text, number (a whole one for counts and years), flag or stage.",
            ActionRefusal.CauseInvalid =>
                "Only a new price move names its cause, and the cause is another event of the same company; leave the cause out when none was found.",
            ActionRefusal.KindCollectedByCode =>
                "Insider trades are collected from the insiders' own filings by code: record this event under another kind.",
            ActionRefusal.TradeInvalid =>
                "An insider trade names the filing, the insider and the role, buys or sells, a positive number of shares and, when known, a positive price.",
            ActionRefusal.EventIncomplete => "A new event needs its kind, a title and the day it happened.",
            ActionRefusal.EventUnknown => "No current event of this company has this id: read the company's events for the ids.",
            ActionRefusal.MergeInvalid => "Merge two different current events of the same company.",
            ActionRefusal.SplitInvalid =>
                "Move some, not all, of the event's own sources to the new event: name at least one of them and leave at least one.",
            ActionRefusal.CompanyAlreadyKnown => "A company with this ticker is already in the ontology: open it instead of adding it.",
            ActionRefusal.ThesisMissing =>
                "The company has no accepted thesis yet: an event is judged against a thesis, so accept one first.",
            ActionRefusal.ThesisAccepted => "The company already has an accepted thesis: propose a change to it instead.",
            ActionRefusal.ThesisIncomplete =>
                "A thesis is a short text and at least one assumption: send the text (the sentence field) of a company's first thesis and keep at least one assumption.",
            ActionRefusal.ThesisTooLong => "A thesis is a few sentences, at most 500 characters: shorten the text in the sentence field.",
            ActionRefusal.ChangeEmpty => "Send what changes: the thesis text, the market line or at least one assumption.",
            ActionRefusal.AssumptionIncomplete =>
                "Every assumption needs its kind, a claim, what it looks at, a breaking threshold and a time horizon, none of them blank; a removal names only the assumption.",
            ActionRefusal.WatchInvalid =>
                "An assumption looks at one thing in the company's knowledge: either an indicator (with the subject its part needs and, optionally, a period that fits it) or an event kind, never both.",
            ActionRefusal.AssumptionUnknown =>
                "No current assumption of this company has this id, or the change names it twice: read the company's thesis for the ids.",
            ActionRefusal.BasisMissing =>
                "Every proposed assumption names the facts it follows from: the ids of the company's observations or events.",
            ActionRefusal.BasisUnknown => "Every fact a proposal names must be an observation or an event of the same company.",
            ActionRefusal.ProposalUnknown => "No waiting proposal has this id: read the company's thesis for the waiting proposals.",
            ActionRefusal.StateMissing => "Send the state the assumption is in now: holds, strengthened, under pressure or broken.",
            ActionRefusal.StateUnchanged => "The assumption is already in this state: there is nothing to change.",
            ActionRefusal.ReasonMissing => "Say why: this action needs a reason.",
            ActionRefusal.ResearchRunning =>
                "The company is being researched right now: wait until the run ends (list-research shows it), then ask again.",
            ActionRefusal.BasicsIncomplete =>
                "A basics check needs exactly one answer for every rule, a gap only when there is no data, and a position from 0 to 100.",
            ActionRefusal.ResearchNotRunning => "No research run with this id is going: there is nothing to finish.",
            ActionRefusal.VerdictInvalid =>
                "A verdict toward an assumption (supports, pressures, breaks) names the assumption; outside-thesis and noise name none, and outside-thesis also sends the proposed assumption (proposal) the event calls for.",
            ActionRefusal.VerdictUnchanged => "The event already has this verdict for this assumption: there is nothing to change.",
            ActionRefusal.VerdictMissing =>
                "A thread follows events that have a verdict other than noise for its assumption (outside-thesis for a thread outside the thesis): assign the verdict first.",
            ActionRefusal.ThreadIncomplete =>
                "A new thread needs a title and a one-sentence summary of what happened, an extension a summary of what changed, and closing a thread says how: resolved or noise.",
            ActionRefusal.ThreadUnknown => "No thread has this id: read the company's threads for the ids.",
            ActionRefusal.ThreadClosed =>
                "The thread is closed: a later event of a story closed as noise does not reopen it; the owner reopens a thread when he wants to.",
            ActionRefusal.ThreadNotClosed => "The thread is open: there is nothing to reopen.",
            ActionRefusal.EventInThread =>
                "This event already belongs to a thread of this assumption: extend that thread with new events instead of opening another one.",
            ActionRefusal.EntryUnknown => "No entry of the reading list has this kind and id: read the reading list for them.",
            _ => throw new UnreachableException($"The refusal {reason} has no detail: add its sentence here."),
        };
}
