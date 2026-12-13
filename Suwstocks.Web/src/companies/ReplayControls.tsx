import { Button, Input, Label } from "@maniumek/suwfrontkit";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";

import { text } from "../text/text";
import { nextDay, replayQuery, replayRefusalOf, startReplay } from "./api";

const { replay } = text;

function refusalOf(error: unknown): string {
    const code = replayRefusalOf(error);
    return code === null ? text.app.saveFailed : replay.refusals[code];
}

function dayBefore(day: string): string {
    const date = new Date(`${day}T12:00:00Z`);
    date.setUTCDate(date.getUTCDate() - 1);
    return date.toISOString().slice(0, 10);
}

function Start({ lastDay }: { lastDay: string }) {
    const client = useQueryClient();
    const [day, setDay] = useState("");
    const start = useMutation({
        mutationFn: () => startReplay(day),
        onSettled: () => client.invalidateQueries(),
    });
    return (
        <li className="flex flex-col gap-2">
            <Label htmlFor="replay-start-day">{replay.startDay}</Label>
            <div className="flex items-center gap-3">
                <Input
                    id="replay-start-day"
                    type="date"
                    className="w-44"
                    max={dayBefore(lastDay)}
                    value={day}
                    onChange={(event) => {
                        setDay(event.target.value);
                    }}
                />
                <Button type="button" variant="outline" disabled={day === "" || start.isPending} onClick={() => start.mutate()}>
                    {text.buttons.startReplay}
                </Button>
            </div>
            <span className="max-w-xs text-sm text-muted-foreground" role={start.isError ? "alert" : undefined}>
                {start.isError ? refusalOf(start.error) : replay.startHint}
            </span>
        </li>
    );
}

function NextDay({ day }: { day: string }) {
    const client = useQueryClient();
    const move = useMutation({
        mutationFn: nextDay,
        onSettled: () => client.invalidateQueries(),
    });
    return (
        <li className="flex flex-col gap-2">
            <span className="font-medium">{replay.day(day)}</span>
            <div className="flex items-center gap-3">
                <Button type="button" variant="outline" disabled={move.isPending} onClick={() => move.mutate()}>
                    {text.buttons.nextDay}
                </Button>
                <span className="max-w-xs text-sm text-muted-foreground" role={move.isError ? "alert" : undefined}>
                    {move.isPending ? replay.moving : move.isError ? refusalOf(move.error) : replay.nextHint}
                </span>
            </div>
        </li>
    );
}

export function ReplayControls() {
    const state = useQuery(replayQuery).data;
    if (state === undefined) return null;
    return state.day === null ? <Start lastDay={state.lastDay} /> : <NextDay day={state.day} />;
}
