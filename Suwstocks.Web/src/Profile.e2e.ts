import { expect, type Page, test } from "@playwright/test";

import { text } from "./text/text";

const SERVER = `http://127.0.0.1:${process.env["E2E_SERVER_PORT"] ?? "6371"}`;

function profile(page: Page) {
    return page.getByRole("banner").getByRole("button", { name: text.buttons.showProfile });
}

async function openGuide(page: Page) {
    await page.goto("/");
    await profile(page).click();
    await page.getByRole("button", { name: text.buttons.connectClaude }).click();
    return page.getByRole("dialog", { name: text.connection.title });
}

async function toolsAt(page: Page, address: string): Promise<number> {
    const response = await page.request.post(address, {
        headers: { Accept: "application/json, text/event-stream" },
        data: { jsonrpc: "2.0", id: 1, method: "tools/list" },
    });
    expect(response.ok()).toBe(true);
    return (await response.text()).split("\n").filter((line) => line.startsWith("data:")).length;
}

test("AC-interface-47 the profile in the bar lists only what works today, and Esc closes the list and gives focus back", async ({
    page,
}) => {
    await page.goto("/");
    const options = page.getByRole("list", { name: text.profile.options });

    await profile(page).click();
    await expect(options.getByRole("button")).toHaveText([text.buttons.connectClaude]);
    await page.keyboard.press("Escape");
    await expect(options).toBeHidden();
    await expect(profile(page)).toBeFocused();
    await expect(page.getByRole("heading", { level: 1, name: text.reading.title })).toBeVisible();

    await profile(page).click();
    await page.mouse.click(10, 500);
    await expect(options).toBeHidden();
});

test("AC-ontology-actions-14: an app on this machine shows the entry for Claude Desktop's configuration file with its working MCP address", async ({
    page,
}) => {
    const guide = await openGuide(page);
    const guideText = text.connection.guides["self-hosted"];

    await expect(guide.getByRole("listitem")).toHaveText(guideText.steps);
    const entry = JSON.parse(await guide.locator("pre").innerText()) as { mcpServers: Record<string, { command: string; args: string[] }> };
    const server = entry.mcpServers[text.app.name];
    expect(server?.command).toBe("npx");
    const address = server?.args.at(-1) ?? "";
    expect(address).toBe(`${SERVER}/mcp`);
    expect(await toolsAt(page, address)).toBe(1);

    await page.keyboard.press("Escape");
    await expect(guide).toBeHidden();
    await expect(profile(page)).toBeFocused();
});

test("AC-ontology-actions-15: an app reached under a public name shows the custom connector steps with that address", async ({ page }) => {
    await page.route("**/api/connection", async (route) => {
        const response = await page.request.get(`${SERVER}/api/connection`, { headers: { Host: "suwstocks.example.com" } });
        await route.fulfill({ response });
    });

    const guide = await openGuide(page);

    await expect(guide.getByRole("listitem")).toHaveText(text.connection.guides.deployed.steps);
    await expect(guide.locator("pre")).toHaveText("http://suwstocks.example.com/mcp");
    await expect(guide.getByText(text.connection.guides.deployed.code)).toBeVisible();
});
