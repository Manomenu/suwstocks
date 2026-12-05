import { expect, type Locator, type Page, test } from "@playwright/test";

import { asClaude, SERVER, textOf } from "../e2e/claude-desktop";
import { text } from "./text/text";

const PUBLIC_HOST = "suwstocks.example.com:8443";

function profile(page: Page) {
    return page.getByRole("banner").getByRole("button", { name: text.buttons.showProfile });
}

function serveAsPublicName(page: Page) {
    return page.route("**/api/connection", async (route) => {
        const response = await page.request.get(`${SERVER}/api/connection`, { headers: { Host: PUBLIC_HOST } });
        await route.fulfill({ response });
    });
}

async function openGuide(page: Page) {
    await page.goto("/");
    await profile(page).click();
    await page.getByRole("menuitem", { name: text.buttons.connectClaude }).click();
    return page.getByRole("dialog", { name: text.connection.title });
}

interface ConfigEntry {
    mcpServers: Record<string, { command: string; args: string[] }>;
}

async function shownEntry(guide: Locator) {
    const entry = JSON.parse(await guide.locator("pre").innerText()) as ConfigEntry;
    const server = entry.mcpServers[text.app.name];
    return { command: server?.command, address: server?.args.at(-1) ?? "" };
}

interface ShownConnection {
    mcpAddress: string;
}

async function seenByClaude(address: string, hostResolvesTo?: string) {
    return asClaude(
        address,
        async (claude) => ({
            tools: (await claude.listTools()).tools.map((tool) => tool.name),
            connection: JSON.parse(textOf(await claude.callTool({ name: "connection", arguments: {} }))) as ShownConnection,
        }),
        hostResolvesTo,
    );
}

function expectEveryKindOfTool(tools: string[]) {
    expect(tools.length).toBeGreaterThan(0);
    expect(tools).toContain("start-following-company");
    expect(tools).toContain("list-companies");
}

function background(page: Page) {
    return profile(page).evaluate((button) => getComputedStyle(button).backgroundColor);
}

test("AC-interface-47 the profile in the bar lists only what works today under its highlighted icon, and Esc closes the list and gives focus back, a click beside it closes it and leaves focus where it landed", async ({
    page,
}) => {
    await page.goto("/");
    const options = page.getByRole("menu", { name: text.buttons.showProfile });
    const closed = await background(page);

    await profile(page).click();
    await expect(options.getByRole("menuitem")).toHaveText([text.buttons.connectClaude]);
    await page.mouse.move(10, 500);
    await expect.poll(() => background(page)).not.toBe(closed);
    const icon = await profile(page).boundingBox();
    const list = await options.boundingBox();
    expect(Math.round((list?.x ?? 0) + (list?.width ?? 0))).toBe(Math.round((icon?.x ?? 0) + (icon?.width ?? 0)));
    expect(list?.y ?? 0).toBeGreaterThan((icon?.y ?? 0) + (icon?.height ?? 0));
    await page.keyboard.press("Escape");
    await expect(options).toBeHidden();
    await expect(profile(page)).toBeFocused();
    await expect(page.getByRole("heading", { level: 1, name: text.reading.title })).toBeVisible();

    await profile(page).click();
    await expect(options).toBeVisible();
    await expect(async () => {
        await page.mouse.click(10, 500);
        await expect(options).toBeHidden({ timeout: 200 });
    }).toPass();
    await expect(profile(page)).not.toBeFocused();
});

test("AC-ontology-actions-14: an app on this machine shows the entry for Claude Desktop's configuration file with its working MCP address", async ({
    page,
}) => {
    const guide = await openGuide(page);
    const guideText = text.connection.guides["self-hosted"];

    await expect(guide.getByRole("listitem")).toHaveText(guideText.steps);
    await expect(guide.getByRole("button", { name: text.buttons.copy })).toHaveText("");
    const { command, address } = await shownEntry(guide);
    expect(command).toBe("npx");
    expect(address).toBe(`${SERVER}/mcp`);

    await page.keyboard.press("Escape");
    await expect(guide).toBeHidden();
    await expect(profile(page)).toBeFocused();
});

test("AC-ontology-actions-15: an app reached under a public name shows the custom connector steps with that address", async ({ page }) => {
    await serveAsPublicName(page);

    const guide = await openGuide(page);

    await expect(guide.getByRole("listitem")).toHaveText(text.connection.guides.deployed.steps);
    await expect(guide.locator("pre")).toHaveText(`http://${PUBLIC_HOST}/mcp`);
    await expect(guide.getByText(text.connection.guides.deployed.code)).toBeVisible();
});

test("AC-ontology-actions-16: Claude connects to the address shown on this machine and sees its actions and reads", async ({ page }) => {
    const guide = await openGuide(page);
    const { address } = await shownEntry(guide);

    const seen = await seenByClaude(address);

    expectEveryKindOfTool(seen.tools);
    expect(seen.connection.mcpAddress).toBe(address);
});

test("AC-ontology-actions-16: the address shown under a public name keeps the scheme and port the request came with, and Claude, sent to that address, sees the actions and reads", async ({
    page,
}) => {
    await serveAsPublicName(page);
    const guide = await openGuide(page);
    const shown = new URL(await guide.locator("pre").innerText());
    expect(shown.protocol).toBe(new URL(SERVER).protocol);
    expect(shown.host).toBe(PUBLIC_HOST);

    const seen = await seenByClaude(shown.href, SERVER);

    expectEveryKindOfTool(seen.tools);
    expect(seen.connection.mcpAddress).toBe(shown.href);
});
