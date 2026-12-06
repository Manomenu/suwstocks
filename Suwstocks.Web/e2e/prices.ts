import { type APIRequestContext, expect, type Page } from "@playwright/test";

const TWIN = process.env["SUWGATE_STACK_TWINS_URL"] ?? process.env["E2E_TWIN_URL"] ?? "";

export function weekdays(count: number): string[] {
    const days: string[] = [];
    const day = new Date();
    day.setUTCHours(0, 0, 0, 0);
    while (days.length < count) {
        day.setUTCDate(day.getUTCDate() - 1);
        if (day.getUTCDay() !== 0 && day.getUTCDay() !== 6) days.unshift(day.toISOString().slice(0, 10));
    }
    return days;
}

export async function seedPrices(
    page: Page,
    ticker: string,
    days: string[],
    changes: (day: string, index: number) => number,
): Promise<void> {
    let close = 100;
    const closes = days.map((date, index) => {
        close = close * (1 + changes(date, index) / 100);
        return { date, adjClose: Number(close.toFixed(4)) };
    });
    const response = await page.request.post(`${TWIN}/tiingo/twin/prices`, { data: { ticker, closes } });
    expect(response.ok()).toBe(true);
}

export async function clearPrices(request: APIRequestContext): Promise<void> {
    await request.delete(`${TWIN}/tiingo/twin/prices`);
}
