import { cn, ErrorScreen, formatTime } from "@maniumek/suwfrontkit";
import type { UseQueryResult } from "@tanstack/react-query";
import type { ReactNode } from "react";

import { text } from "../text/text";

export function Bone({ className }: { className: string }) {
    return <span aria-hidden className={cn("block rounded-md bg-muted", className)} />;
}

export function ScreenState<T, Empty extends T>({
    query,
    skeleton,
    isEmpty,
    empty,
    children,
}: {
    query: UseQueryResult<T>;
    skeleton: ReactNode;
    isEmpty: (data: T) => data is Empty;
    empty: ReactNode;
    children: (data: Exclude<T, Empty>) => ReactNode;
}) {
    if (query.data === undefined) {
        if (query.isError) {
            return (
                <ErrorScreen
                    error={text.screen.failedReason}
                    title={text.screen.failed}
                    onRetry={() => void query.refetch()}
                    retryLabel={text.buttons.retry}
                />
            );
        }
        return <div aria-busy="true">{skeleton}</div>;
    }
    return (
        <>
            {query.isError && <p className="text-sm text-warning">{text.screen.offline(formatTime(new Date(query.dataUpdatedAt)))}</p>}
            {isEmpty(query.data) ? empty : children(query.data as Exclude<T, Empty>)}
        </>
    );
}
