import type { ReactNode } from "react";

import { text } from "../text/text";

export function ThreadTitle({ thread, unread, children }: { thread: number | string; unread: boolean; children: ReactNode }) {
    return (
        <span data-thread={String(thread)} className={unread ? "font-semibold" : "font-normal text-muted-foreground"}>
            {unread && (
                <>
                    <span aria-hidden className="mr-2 inline-block size-2 rounded-full bg-primary align-middle" />
                    <span className="sr-only">{text.threads.unread}</span>
                </>
            )}
            {children}
        </span>
    );
}
