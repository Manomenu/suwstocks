import { expect, type Locator, type Page, test } from "@playwright/test";

import { claudeResearches, REQUIRED_FACTS, researchEnded, type Run, scriptResearch, TWIN, WHILE_RESEARCHING } from "../../e2e/research";
import { RESEARCH } from "../../e2e/tags";
import { text } from "../text/text";

const BRANNOCK = "BRNK";
const CONDOR = "CNDR";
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

async function researched(page: Page, state: "finished" | "failed"): Promise<void> {
    await claudeResearches(BRANNOCK);
    await expect
        .poll(async () => {
            const runs = (await (await page.request.get("/api/research")).json()) as Run[];
            return runs.find((run) => run.ticker === BRANNOCK)?.state.kind;
        }, WHILE_RESEARCHING)
        .toBe(state);
}

function allQuestions(page: Page): Locator {
    return page.getByRole("list", { name: research.allQuestions, exact: true }).getByRole("listitem");
}

test("AC-thesis-threads-34 AC-thesis-threads-35 AC-service-twin-15: research of a company with a thesis reads the news of the company and each competitor, walks a question for each part of its ontology and says where it found something", async ({
    page,
}) => {
    await followed(page);
    await page.goto(`/spolki/${BRANNOCK}`);

    await researched(page, "finished");

    await expect(page.getByText(`${research.news(2)} ${research.searches(0)} ${research.questions(5, 1)}`, { exact: true })).toBeVisible();
    await expect(page.getByRole("list", { name: research.questions(5, 1), exact: true })).toContainText(
        `${research.questionKinds.legal()} Pozew opisany w newsie: Brannock Optics faces a patent suit over its lens coating.`,
    );

    await act(page, "record-observation", {
        company: BRANNOCK,
        indicator: "competitor-arena",
        subject: { name: "Condor Glass", ticker: "CNDR" },
        value: { text: "soczewki do aparatów" },
        source: { url: "https://example.com/condor-arena", kind: "press", title: "Condor", publishedOn: "2026-11-02" },
    });
    await researched(page, "finished");

    await expect(page.getByText(`${research.news(3)} ${research.searches(0)} ${research.questions(6, 1)}`, { exact: true })).toBeVisible(
        WHILE_RESEARCHING,
    );
    await page.getByText(research.allQuestions, { exact: true }).click();
    await expect(allQuestions(page)).toHaveCount(6);
    await expect(allQuestions(page).first()).toContainText(research.questionKinds.assumption(CLAIM));
    await expect(allQuestions(page).nth(1)).toContainText(research.questionKinds.competitor("Condor Glass Inc. (CNDR)"));
});

test("AC-thesis-threads-36: a finish that leaves a question unanswered is refused, and the research finishes once every question has an answer, nothing found included", async ({
    page,
}) => {
    await followed(page);
    const nothing = "Nic nie znaleziono w badanym okresie.";
    const answers = Array.from({ length: 10 }, (_, index) => ({ question: index + 1, found: false, answer: nothing }));
    await scriptResearch(page, BRANNOCK, [
        { kind: "CallsTools", calls: [{ name: "finish", arguments: JSON.stringify({ summary: "Bez odpowiedzi." }) }] },
        { kind: "CallsTools", calls: [{ name: "finish", arguments: JSON.stringify({ summary: "Odpowiedziano.", answers }) }] },
    ]);
    await page.goto(`/spolki/${BRANNOCK}`);

    await researched(page, "finished");

    await page.getByText(research.allQuestions, { exact: true }).click();
    await expect(allQuestions(page).first()).toContainText(nothing);
    await expect(page.getByText(research.failures["question-skipped"], { exact: false })).toHaveCount(0);
});

test("AC-thesis-threads-38: research of a company with a thesis may search the web and the page says how many times it did", async ({
    page,
}) => {
    await followed(page);
    const answers = Array.from({ length: 10 }, (_, index) => ({ question: index + 1, found: false, answer: "Nic nowego." }));
    await scriptResearch(page, BRANNOCK, [
        { kind: "CallsTools", searches: 1, calls: [{ name: "finish", arguments: JSON.stringify({ summary: "Bez odpowiedzi." }) }] },
        {
            kind: "CallsTools",
            searches: 1,
            calls: [{ name: "finish", arguments: JSON.stringify({ summary: "Szukano w sieci.", answers }) }],
        },
    ]);
    await page.goto(`/spolki/${BRANNOCK}`);

    await researched(page, "finished");

    await expect(page.getByText(research.searches(2), { exact: false })).toBeVisible();
});

test("AC-thesis-threads-38: research of a company without a thesis has no questions and still says how many times it searched the web", async ({
    page,
}) => {
    const scripted = await page.request.post(`${TWIN}/openrouter/twin/script`, {
        data: [
            {
                kind: "CallsTools",
                searches: 1,
                calls: [
                    {
                        name: "record_observation",
                        arguments: JSON.stringify({
                            indicator: "shares-outstanding",
                            period: "2025",
                            value: { number: 52_000_000 },
                            source: { url: "https://example.com/condor", kind: "press", title: "Condor", publishedOn: "2026-11-20" },
                        }),
                    },
                ],
            },
            { kind: "CallsTools", searches: 1, calls: [{ name: "finish", arguments: JSON.stringify({ summary: "Bez braków." }) }] },
            {
                kind: "CallsTools",
                searches: 1,
                calls: [{ name: "finish", arguments: JSON.stringify({ summary: "Szukano w sieci.", notFound: REQUIRED_FACTS }) }],
            },
        ],
    });
    expect(scripted.ok()).toBe(true);
    const added = await page.request.post("/api/actions/add-company", { data: { ticker: CONDOR } });
    if (added.status() === 422) await claudeResearches(CONDOR);
    else expect(added.ok(), await added.text()).toBe(true);
    await researchEnded(page, CONDOR);
    await page.goto(`/spolki/${CONDOR}`);

    await expect(page.getByText(research.searches(3), { exact: true })).toBeVisible();
});
