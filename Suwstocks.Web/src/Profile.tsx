import { Button, Menu, MenuItem } from "@maniumek/suwfrontkit";
import { UserRound } from "lucide-react";
import { useState } from "react";

import { ClaudeDesktop } from "./ClaudeDesktop";
import { text } from "./text/text";

export function Profile() {
    const [connecting, setConnecting] = useState(false);
    return (
        <>
            <Menu
                align="end"
                trigger={
                    <Button type="button" variant="ghost" size="sm" aria-label={text.buttons.showProfile}>
                        <UserRound aria-hidden />
                    </Button>
                }
            >
                <MenuItem
                    onSelect={() => {
                        setConnecting(true);
                    }}
                >
                    {text.buttons.connectClaude}
                </MenuItem>
            </Menu>
            <ClaudeDesktop open={connecting} onOpenChange={setConnecting} />
        </>
    );
}
