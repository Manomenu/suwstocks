import { formatDate } from "@maniumek/suwfrontkit";
import { expect, type Locator, type Page, test } from "@playwright/test";

import type { components } from "../api/openapi";
import { asClaude, MCP_DOOR, textOf } from "../../e2e/claude-desktop";
import { entriesOf } from "../../e2e/history";
import { act, AGENT, done, EVIDENCE, fresh, OWNER, rejectWithReason } from "../../e2e/actions";
import { claudeResearches, researchEnded, scriptResearch, TWIN, WHILE_RESEARCHING } from "../../e2e/research";
import { seedReports } from "../../e2e/basics";
import { RESEARCH } from "../../e2e/tags";
import { text } from "../text/text";

type Schemas = components["schemas"];
type Id = number | string;

const CLAIM = "Marża operacyjna zostaje co najmniej na 20%";
const IN_WORDS = "marża spada poniżej 20%";
const BELOW_20: Schemas["NumericThreshold"] = { breaks: "below", number: 20 };

function assumptionDraft(more: Partial<Schemas["AssumptionDraft"]> = {}): Schemas["AssumptionDraft"] {
    return {
        kind: "must-stay-true",
        claim: CLAIM,
        watch: { indicator: "operating-margin" },
        threshold: IN_WORDS,
        horizon: "do końca 2028",
        numericThreshold: BELOW_20,
        ...more,
    };
}

function thesis(ticker: string, draft: Schemas["AssumptionDraft"]) {
    return { company: ticker, sentence: "Spółka zarabia na chmurze.", assumptions: [{ change: "add", draft }] };
}

async function watched(page: Page, researched = false): Promise<{ ticker: string; assumption: Id }> {
    const ticker = fresh();
    if (researched) await seedReports(page, ticker, { filings: [] });
    await done(page, "add-company", { ticker }, OWNER);
    await done(page, "change-thesis", thesis(ticker, assumptionDraft()), OWNER);
    return { ticker, assumption: (await thesisOf(page, ticker)).assumptions[0]?.id ?? 0 };
}

async function thesisOf(page: Page, ticker: string): Promise<Schemas["CompanyThesis"]> {
    return (await (await page.request.get(`/api/companies/${ticker}/thesis`)).json()) as Schemas["CompanyThesis"];
}

async function margin(
    page: Page,
    ticker: string,
    period: string,
    number: number,
    source: { kind?: Schemas["SourceKind"]; title?: string } = {},
): Promise<Id> {
    const entry = await done(
        page,
        "record-observation",
        {
            company: ticker,
            indicator: "operating-margin",
            period,
            value: { number },
            source: {
                url: `https://example.com/${fresh(12)}`,
                kind: source.kind ?? "filing",
                title: source.title ?? `10-Q ${period}`,
                publishedOn: "2026-10-28",
                evidence: EVIDENCE,
            },
        },
        AGENT,
    );
    return entry.subject?.id ?? 0;
}

async function waitingStates(page: Page, ticker: string): Promise<Schemas["ThesisProposal"][]> {
    return (await thesisOf(page, ticker)).proposals.filter((one) => one.edit.state != null);
}

function entry(page: Page, ticker: string): Locator {
    return page
        .getByRole("list", { name: text.reading.entries, exact: true })
        .getByRole("listitem", { name: text.reading.entryLabel(ticker, text.reading.proposal), exact: true });
}

function assumptionOf(page: Page): Locator {
    return page
        .getByRole("region", { name: text.thesis.title, exact: true })
        .getByRole("list", { name: text.thesis.assumptions, exact: true })
        .getByRole("listitem", { name: CLAIM, exact: true });
}

function crossing(period: string, value: string, document: string, recordedAt: string): string {
    return text.thesis.crossing(
        `${text.knowledge.indicators["operating-margin"]} ${period}`,
        value,
        text.thesis.sides.below,
        "20%",
        `${text.knowledge.sourceKinds.filing} “${document}”`,
        formatDate("2026-10-28"),
        formatDate(recordedAt),
    );
}

async function refusal(page: Page, data: object): Promise<string> {
    const response = await act(page, "change-thesis", data, OWNER);
    expect(response.status()).toBe(422);
    return ((await response.json()) as { code: string }).code;
}

test("AC-thesis-checks-3: an assumption that looks at a number can have a threshold in numbers beside the one in words, and no other can", async ({
    page,
}) => {
    const ticker = fresh();
    await done(page, "add-company", { ticker }, OWNER);

    expect(await refusal(page, thesis(ticker, assumptionDraft({ watch: { event: "results" } })))).toBe("numeric-threshold-invalid");
    expect(
        await refusal(page, thesis(ticker, assumptionDraft({ watch: { indicator: "revenue-engine-payer", subject: { name: "Chmura" } } }))),
    ).toBe("numeric-threshold-invalid");
    expect(await refusal(page, thesis(ticker, assumptionDraft({ numericThreshold: { breaks: "below", number: null } })))).toBe(
        "numeric-threshold-invalid",
    );
    await done(page, "change-thesis", thesis(ticker, assumptionDraft()), OWNER);
    await page.goto(`/companies/${ticker}`);

    await expect(assumptionOf(page)).toContainText(`${IN_WORDS} · ${text.thesis.numericThreshold(text.thesis.sides.below, "20%")}`);
});

test("AC-thesis-checks-4 AC-thesis-checks-9: a crossed threshold proposes broken by itself, with the fact as its evidence and a ready justification", async ({
    page,
}) => {
    const { ticker, assumption } = await watched(page);

    await margin(page, ticker, "2026-Q2", 24);
    await margin(page, ticker, "2026-Q3", 18, { kind: "press", title: "Gazeta o marży" });
    expect(await waitingStates(page, ticker)).toHaveLength(0);
    const fact = await margin(page, ticker, "2026-Q3", 18);

    const [proposal] = await waitingStates(page, ticker);
    expect(proposal?.edit.state).toMatchObject({ assumption, state: "broken", crossing: { observation: fact, value: 18 } });
    const [byCode] = await entriesOf(page, ticker, "propose-thesis-change");
    expect(byCode).toMatchObject({ actor: "threshold-check", subject: { kind: "thesis-change", id: proposal?.id } });
    await page.goto("/");
    await expect(entry(page, ticker)).toContainText(text.thesis.stateTo(CLAIM, text.thesis.states.broken));
    await expect(entry(page, ticker)).toContainText(
        `${text.thesis.justification}: ${crossing("Q3 2026", "18%", "10-Q 2026-Q3", proposal?.edit.state?.crossing?.recordedAt ?? "")}`,
    );
});

test("AC-thesis-checks-5: a fact a decided proposal came from does not propose again, and a waiting state proposal is reworded instead of a second one", async ({
    page,
}) => {
    const { ticker, assumption } = await watched(page);
    const event = (
        await done(page, "record-event", {
            company: ticker,
            kind: "results",
            title: "Słabszy kwartał",
            occurredOn: "2026-10-28",
            source: {
                url: `https://example.com/${fresh(12)}`,
                kind: "filing",
                title: "8-K",
                publishedOn: "2026-10-28",
                evidence: EVIDENCE,
            },
        })
    ).subject?.id;
    await done(page, "assign-verdict", { event, verdict: "pressures", assumption, reason: "Marża spada." });
    await done(page, "open-thread", { event, title: "Marża spada", summary: "Marża spadła.", assumption, state: "under-pressure" });

    const fact = await margin(page, ticker, "2026-Q3", 18);
    const [reworded, ...more] = await waitingStates(page, ticker);
    expect(more).toHaveLength(0);
    expect(reworded?.edit.state).toMatchObject({ state: "broken", events: [event], crossing: { observation: fact } });

    await done(page, "reject-proposal", { proposal: reworded?.id, reason: "Jeden kwartał to za mało." }, OWNER);
    expect(await margin(page, ticker, "2026-Q3", 18, { title: "10-Q, poprawka" })).toBe(fact);
    expect(await waitingStates(page, ticker)).toHaveLength(0);

    const later = await margin(page, ticker, "2026-Q4", 17);
    expect((await waitingStates(page, ticker)).map((one) => one.edit.state?.crossing?.observation)).toEqual([later]);
});

test("AC-thesis-checks-10 AC-thesis-checks-7: accept saves the proposal's justification as your reason, which you can change first, and the reason shows in the thesis history and under the assumption", async ({
    page,
}) => {
    const { ticker } = await watched(page);
    await margin(page, ticker, "2026-Q3", 18);
    const justification = crossing(
        "Q3 2026",
        "18%",
        "10-Q 2026-Q3",
        (await waitingStates(page, ticker))[0]?.edit.state?.crossing?.recordedAt ?? "",
    );
    await page.goto("/");
    await entry(page, ticker).getByRole("button", { name: text.buttons.accept, exact: true }).click();
    await expect.poll(async () => (await entriesOf(page, ticker, "accept-proposal"))[0]?.reason).toBe(justification);

    await done(page, "change-assumption-state", { assumption: (await thesisOf(page, ticker)).assumptions[0]?.id, state: "holds" }, OWNER);
    await margin(page, ticker, "2026-Q4", 16);
    await page.goto(`/companies/${ticker}`);
    const proposal = page.getByRole("article", { name: text.thesis.proposal, exact: true });
    await proposal.getByRole("button", { name: text.buttons.changeReason, exact: true }).click();
    await proposal.getByRole("textbox", { name: text.thesis.yourReason, exact: true }).fill("Dwa kwartały poniżej progu.");
    await proposal.getByRole("button", { name: text.buttons.accept, exact: true }).click();
    await expect.poll(async () => (await entriesOf(page, ticker, "accept-proposal"))[0]?.reason).toBe("Dwa kwartały poniżej progu.");

    await assumptionOf(page).getByText(text.thesis.assumptionHistory, { exact: true }).click();
    const history = assumptionOf(page).getByRole("list", { name: text.thesis.assumptionHistory, exact: true });
    await history.getByText(text.journal.reason).first().click();
    await expect(history).toContainText("Dwa kwartały poniżej progu.");
    await page.getByText(text.thesis.history, { exact: true }).click();
    await expect(page.getByRole("list", { name: text.thesis.history, exact: true })).toContainText(justification);
});

test("AC-thesis-checks-6 AC-thesis-checks-7: rejecting asks for one sentence of reason on the list and the company page, Claude cannot reject without one, and the reason shows where the decision is", async ({
    page,
}) => {
    const { ticker } = await watched(page);
    const proposalOf = async () => (await waitingStates(page, ticker))[0]?.id;
    await margin(page, ticker, "2026-Q3", 18);

    const byClaude = await asClaude(MCP_DOOR, async (claude) =>
        claude.callTool({ name: "reject-proposal", arguments: { ownerAsked: true, input: { proposal: await proposalOf() } } }),
    );
    expect(byClaude.isError).toBe(true);
    expect(textOf(byClaude)).toContain("Say why");

    await page.goto("/");
    const listed = entry(page, ticker);
    await listed.getByRole("button", { name: text.buttons.reject, exact: true }).click();
    await listed.getByRole("button", { name: text.buttons.reject, exact: true }).click();
    await expect(listed.getByRole("alert")).toHaveText(text.refusals["reason-missing"]);
    await rejectWithReason(listed, "To jednorazowy koszt.");
    await expect(listed).toHaveCount(0);

    await margin(page, ticker, "2026-Q4", 17);
    await page.goto(`/companies/${ticker}`);
    const proposal = page.getByRole("article", { name: text.thesis.proposal, exact: true });
    await rejectWithReason(proposal, "Restrukturyzacja, minie.");
    await expect
        .poll(async () => (await entriesOf(page, ticker, "reject-proposal")).map((one) => one.reason))
        .toEqual(["Restrukturyzacja, minie.", "To jednorazowy koszt."]);
    await assumptionOf(page).getByText(text.thesis.assumptionHistory, { exact: true }).click();
    await expect(assumptionOf(page).getByRole("list", { name: text.thesis.assumptionHistory, exact: true })).toContainText(
        "To jednorazowy koszt.",
    );
});

test(
    "AC-thesis-checks-8: the next research gets every rejected proposal of an assumption and a thread with its content and your reason",
    RESEARCH,
    async ({ page }) => {
        const { ticker, assumption } = await watched(page, true);
        await margin(page, ticker, "2026-Q3", 18);
        const reason = `Jednorazowy koszt ${fresh()}.`;
        await done(page, "reject-proposal", { proposal: (await waitingStates(page, ticker))[0]?.id, reason }, OWNER);
        const event = (
            await done(page, "record-event", {
                company: ticker,
                kind: "competition",
                title: "Spółka wchodzi w drony",
                occurredOn: "2026-11-02",
                source: {
                    url: `https://example.com/${fresh(12)}`,
                    kind: "press",
                    title: "Drony",
                    publishedOn: "2026-11-02",
                    evidence: EVIDENCE,
                },
            })
        ).subject?.id;
        await done(page, "assign-verdict", { event, verdict: "outside-thesis", reason: "Nowy rynek." });
        await done(page, "open-thread", {
            event,
            title: "Drony",
            summary: "Spółka zapowiada drony.",
            proposal: { ...assumptionDraft(), claim: "Drony dają przychód", numericThreshold: null },
        });
        const drones = (await thesisOf(page, ticker)).proposals.find((one) => one.edit.state == null)?.id;
        await done(page, "reject-proposal", { proposal: drones, reason: "To marketing, nie przychód." }, OWNER);

        await scriptResearch(page, ticker, [
            { kind: "CallsTools", calls: [{ name: "finish", arguments: JSON.stringify({ summary: "Nic nowego." }) }] },
        ]);
        await claudeResearches(ticker);
        const taskOf = async () => {
            const bodies = (await (await page.request.get(`${TWIN}/openrouter/twin/requests`)).json()) as {
                messages: { role: string; content?: string | null }[];
            }[];
            return bodies
                .flatMap((body) => body.messages)
                .map((message) => message.content ?? "")
                .find((content) => content.includes(reason));
        };
        await expect.poll(taskOf, WHILE_RESEARCHING).toBeDefined();
        await researchEnded(page, ticker);
        const task = await taskOf();
        expect(task).toContain(`- assumption ${String(assumption)}: the state broken of "${CLAIM}"; his reason: ${reason}`);
        expect(task).toMatch(/- thread \d+: add the assumption "Drony dają przychód"; his reason: To marketing, nie przychód\./u);
    },
);
