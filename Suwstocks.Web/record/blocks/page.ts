import type { Locator, Page } from "@playwright/test";

import { NAME } from "../parse.ts";
import { arg, type Blocks } from "./block.ts";

const TYPING_DELAY_MS = 45;
const MARK_MS = 450;
const READ_STEP_PX = 24;
const READ_STEP_MS = 350;
const READ_MARGIN_PX = 24;
const MAX_READ_STEPS = 400;

async function shown(target: Locator, what: string): Promise<void> {
    await target
        .first()
        .waitFor({ state: "visible" })
        .catch(() => {
            throw new Error(`${what} is not on the screen`);
        });
}

function scrollTowards(element: Element, { pixels, endWithin }: { pixels: number; endWithin: number }): boolean {
    let container = element.parentElement;
    while (container !== null) {
        const overflow = getComputedStyle(container).overflowY;
        if ((overflow === "auto" || overflow === "scroll") && container.scrollHeight > container.clientHeight) break;
        container = container.parentElement;
    }
    const scroller = container ?? document.scrollingElement ?? document.documentElement;
    const before = scroller.scrollTop;
    const rest = scroller.scrollHeight - scroller.scrollTop - scroller.clientHeight;
    scroller.scrollBy(0, rest <= endWithin ? rest : pixels);
    return scroller.scrollTop !== before;
}

async function mark(page: Page, target: Locator): Promise<void> {
    await target.scrollIntoViewIfNeeded();
    const box = await target.boundingBox();
    if (box === null) return;
    await page.evaluate(
        ({ x, y, ms }) => {
            const ring = document.createElement("div");
            ring.style.cssText = `position:fixed;left:${x - 14}px;top:${y - 14}px;width:28px;height:28px;border-radius:50%;border:3px solid #e8590c;background:rgb(232 89 12 / 25%);pointer-events:none;z-index:2147483647`;
            document.body.append(ring);
            ring.animate(
                [
                    { transform: "scale(.4)", opacity: 1 },
                    { transform: "scale(1.5)", opacity: 0 },
                ],
                { duration: ms, fill: "forwards" },
            );
            setTimeout(() => {
                ring.remove();
            }, ms);
        },
        { x: box.x + box.width / 2, y: box.y + box.height / 2, ms: MARK_MS },
    );
    await page.waitForTimeout(MARK_MS);
}

function clickable(page: Page, name: string): Locator {
    return page
        .getByRole("button", { name, exact: true })
        .or(page.getByRole("link", { name, exact: true }))
        .or(page.getByRole("menuitem", { name, exact: true }))
        .or(page.getByRole("radio", { name, exact: true }))
        .or(page.locator("summary").filter({ hasText: new RegExp(`^${name.replace(/[.*+?^${}()|[\]\\]/gu, "\\$&")}$`, "u") }));
}

export const page = {
    open: {
        args: ["path"],
        does: "go to a path of the app, such as / or /companies/AAPL",
        run: async (stage, args) => {
            await stage.page.goto(arg(args, 0));
        },
    },
    fill: {
        args: ["label", "text"],
        does: "type a text into the field with this label, key by key",
        run: async (stage, args) => {
            const field = stage.page.getByLabel(arg(args, 0), { exact: true });
            await shown(field, `a field labelled "${arg(args, 0)}"`);
            await mark(stage.page, field);
            await field.clear();
            await field.pressSequentially(arg(args, 1), { delay: TYPING_DELAY_MS });
        },
    },
    press: {
        args: ["key"],
        does: "press a key in the focused field, such as Enter or Escape",
        run: async (stage, args) => {
            await stage.page.keyboard.press(arg(args, 0));
        },
    },
    click: {
        args: ["name"],
        does: "click the button, the link, the menu item, the option of a choice or the folded part with this name",
        run: async (stage, args) => {
            const name = arg(args, 0);
            const target = clickable(stage.page, name);
            await shown(target, `a button, a link, a menu item or a folded part named "${name}"`);
            await mark(stage.page, target);
            await target.click();
        },
    },
    hover: {
        args: ["name"],
        does: "rest the pointer on the button, the link, the menu item, the option of a choice or the folded part with this name, to show what appears on hover",
        run: async (stage, args) => {
            const name = arg(args, 0);
            const target = clickable(stage.page, name);
            await shown(target, `a button, a link, a menu item or a folded part named "${name}"`);
            await mark(stage.page, target);
            await target.hover();
        },
    },
    see: {
        args: ["text"],
        does: "wait until this exact text is on the screen; the recording fails when it never shows",
        run: async (stage, args) => {
            await shown(stage.page.getByText(arg(args, 0), { exact: true }), `the text "${arg(args, 0)}"`);
        },
    },
    read: {
        args: ["text"],
        does: "scroll down slowly, at a pace a viewer can read, until this exact text is fully on the screen, and on to the end of the page when only a margin is left below it; for content longer than the screen",
        run: async (stage, args) => {
            const target = stage.page.getByText(arg(args, 0), { exact: true }).first();
            await shown(target, `the text "${arg(args, 0)}"`);
            const viewport = stage.page.viewportSize() ?? { width: 960, height: 600 };
            for (let step = 0; step < MAX_READ_STEPS; step++) {
                const box = await target.boundingBox();
                const bottom = box === null ? Number.POSITIVE_INFINITY : box.y + box.height;
                if (bottom <= viewport.height - READ_MARGIN_PX) {
                    await target.evaluate(scrollTowards, { pixels: 0, endWithin: READ_MARGIN_PX });
                    return;
                }
                const moved = await target.evaluate(scrollTowards, { pixels: READ_STEP_PX, endWithin: 0 });
                if (!moved) {
                    if (bottom <= viewport.height) return;
                    break;
                }
                await stage.page.waitForTimeout(READ_STEP_MS);
            }
            throw new Error(`the text "${arg(args, 0)}" did not come into view by scrolling down`);
        },
    },
    "read-to-end": {
        args: [],
        does: "scroll down slowly, at a pace a viewer can read, to the end of the page; for content whose last text is not known ahead",
        run: async (stage) => {
            const body = stage.page.locator("main").or(stage.page.locator("body")).first();
            for (let step = 0; step < MAX_READ_STEPS; step++) {
                const moved = await body.evaluate(scrollTowards, { pixels: READ_STEP_PX, endWithin: 0 });
                if (!moved) return;
                await stage.page.waitForTimeout(READ_STEP_MS);
            }
        },
    },
    pause: {
        args: ["seconds"],
        does: "hold the picture, so the viewer can read the screen",
        refuse: (args) => {
            const seconds = Number(arg(args, 0));
            return Number.isFinite(seconds) && seconds > 0 ? undefined : "the seconds are a positive number, such as 2 or 1.5";
        },
        run: async (stage, args) => {
            await stage.page.waitForTimeout(Number(arg(args, 0)) * 1000);
        },
    },
    reload: {
        args: [],
        does: "reload the page, to show that what was saved is still there",
        run: async (stage) => {
            await stage.page.reload();
        },
    },
    shot: {
        args: ["label"],
        does: "save a screenshot of this moment beside the video, as <name>-<label>.png",
        refuse: (args) => (NAME.test(arg(args, 0)) ? undefined : "the label is lower-case letters, digits and hyphens, such as after"),
        run: async (stage, args) => {
            await stage.shot(arg(args, 0));
        },
    },
} satisfies Blocks;
