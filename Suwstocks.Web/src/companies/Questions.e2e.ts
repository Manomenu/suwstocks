import { expect, type Page, test } from "@playwright/test";
import { EVIDENCE } from "../../e2e/actions";

import { claudeResearches, ownerResearches, researchEnded, type Run, scriptResearch, WHILE_RESEARCHING } from "../../e2e/research";
import { RESEARCH } from "../../e2e/tags";
import { text } from "../text/text";

const BRANNOCK = "BRNK";
const CLAIM = "Producenci aparatów zostają przy powłokach Brannock";
const { research } = text;

test.describe.configure({ mode: "serial", ...RESEARCH });

async function act(page: Page, action: string, data: object): Promise<void> {
    const response = await page.request.post(`/api/actions/${action}`, { data, headers: { Actor: "agent" } });
    expect(response.ok(), await response.text()).toBe(true);
}

async function followed(page: Page): Promise<void> {
    const added = await page.request.post("/api/actions/add-company", { data: { ticker: BRANNOCK } });
    if (added.status() === 422) return;
    expect(added.ok(), await added.text()).toBe(true);
    await ownerResearches(page, BRANNOCK);
    await researchEnded(page, BRANNOCK);
    const thesis = await page.request.post("/api/actions/change-thesis", {
        data: {
            company: BRANNOCK,
            sentence: "Brannock Optics sprzedaje powłoki soczewek producentom aparatów.",
            assumptions: [
                {
                    change: "add",
                    draft: {
                        kind: "must-happen",
                        claim: CLAIM,
                        watch: { event: "contract" },
                        threshold: "utrata dwóch dużych producentów",
                        horizon: "do końca 2027",
                    },
                },
            ],
        },
    });
    expect(thesis.ok(), await thesis.text()).toBe(true);
    await researchEnded(page, BRANNOCK);
}

async function researched(page: Page, state: "finished" | "failed"): Promise<Run> {
    await claudeResearches(BRANNOCK);
    let ended: Run | undefined;
    await expect
        .poll(async () => {
            const runs = (await (await page.request.get("/api/research")).json()) as Run[];
            ended = runs.find((run) => run.ticker === BRANNOCK);
            return ended?.state.kind;
        }, WHILE_RESEARCHING)
        .toBe(state);
    if (ended === undefined) throw new Error(`no research of ${BRANNOCK}`);
    return ended;
}

function asked(run: Run): string[] {
    return run.questions.map((question) => `${question.kind} ${question.subject ?? ""}`.trim());
}

test("AC-thesis-threads-34 AC-thesis-threads-35 AC-service-twin-15: research of a company with a thesis reads the news of the company and each competitor, walks a question for each part of its ontology, keeps where it found something, and the company page does not list the questions", async ({
    page,
}) => {
    await followed(page);
    await page.goto(`/companies/${BRANNOCK}`);

    const first = await researched(page, "finished");

    await expect(page.getByText(`${research.news(2)} ${research.searches(0)}`, { exact: true })).toBeVisible();
    expect(first.questions).toHaveLength(5);
    expect(first.questions.filter((question) => question.found)).toEqual([
        expect.objectContaining({
            kind: "legal",
            answer: "A lawsuit described in the news: Brannock Optics faces a patent suit over its lens coating.",
        }),
    ]);
    await expect(page.getByText("A lawsuit described in the news", { exact: false })).toHaveCount(0);

    await act(page, "record-observation", {
        company: BRANNOCK,
        indicator: "competitor-arena",
        subject: { name: "Condor Glass", ticker: "CNDR" },
        value: { text: "soczewki do aparatów" },
        source: { url: "https://example.com/condor-arena", kind: "press", title: "Condor", publishedOn: "2026-11-02", evidence: EVIDENCE },
    });
    const second = await researched(page, "finished");

    await expect(page.getByText(`${research.news(3)} ${research.searches(0)}`, { exact: true })).toBeVisible(WHILE_RESEARCHING);
    expect(asked(second).slice(0, 2)).toEqual([`assumption ${CLAIM}`, "competitor Condor Glass Inc. (CNDR)"]);
    expect(second.questions).toHaveLength(6);
});

test("AC-thesis-threads-36: a finish that leaves a question unanswered is refused and the research goes on, and it finishes once every question has an answer, nothing found included", async ({
    page,
}) => {
    await followed(page);
    const nothing = "Nic nie znaleziono w badanym okresie.";
    const answers = Array.from({ length: 10 }, (_, index) => ({ question: index + 1, found: false, answer: nothing }));
    await scriptResearch(page, BRANNOCK, [
        { kind: "CallsTools", calls: [{ name: "finish", arguments: JSON.stringify({ summary: "Bez odpowiedzi." }) }] },
        { kind: "CallsTools", calls: [{ name: "finish", arguments: JSON.stringify({ summary: "Odpowiedziano.", answers }) }] },
    ]);
    await page.goto(`/companies/${BRANNOCK}`);

    const run = await researched(page, "finished");

    expect(run.questions.map((question) => question.answer)).toContain(nothing);
    expect(run.questions.every((question) => question.answer !== null)).toBe(true);
    await expect(page.getByText(research.failures["question-skipped"], { exact: false })).toHaveCount(0);
});
