import { describe, expect, it } from "vitest";

import { SCREENS, type ScreenName } from "./screens";
import { SHORTCUTS, shortcutsOnScreen } from "./shortcuts";

describe("the shortcuts", () => {
    it.each(Object.entries(SHORTCUTS))("%s says what it does in at most two words", (_id, shortcut) => {
        expect(shortcut.label.split(" ").length).toBeLessThanOrEqual(2);
    });

    it.each(Object.keys(SCREENS) as ScreenName[])("on %s, no key does two things", (screen) => {
        const keys = shortcutsOnScreen(screen).map((id) => SHORTCUTS[id].key);

        expect(new Set(keys).size).toBe(keys.length);
    });
});
