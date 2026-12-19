import { Button, Textarea } from "@maniumek/suwfrontkit";
import { useId, useState } from "react";

import { text } from "../text/text";
import { ActionLabel } from "./ActionLabel";

const { thesis: words } = text;

function focusOnce(field: HTMLTextAreaElement | null): void {
    field?.focus();
}

export function ProposalDecision({
    justification,
    deciding,
    onDecide,
}: {
    justification: string | null;
    deciding: boolean;
    onDecide: (accept: boolean, reason: string | null) => void;
}) {
    const [form, setForm] = useState<{ rejecting: boolean; reason: string } | null>(null);
    const field = useId();
    const written = form === null || form.reason.trim() === "" ? null : form.reason.trim();
    return (
        <div className="flex flex-col gap-2">
            {justification !== null && (
                <p className="text-sm">
                    <span className="text-muted-foreground">{words.justification}: </span>
                    {justification}
                </p>
            )}
            {form !== null && (
                <div className="flex flex-col gap-1 text-sm">
                    <label htmlFor={field} className="text-muted-foreground">
                        {form.rejecting ? words.rejectReason : words.yourReason}
                    </label>
                    <Textarea
                        id={field}
                        rows={2}
                        ref={focusOnce}
                        value={form.reason}
                        onChange={(event) => {
                            setForm({ ...form, reason: event.target.value });
                        }}
                    />
                </div>
            )}
            <div className="flex flex-wrap gap-2">
                <Button
                    type="button"
                    disabled={deciding}
                    onClick={() => {
                        onDecide(true, form?.rejecting === false ? (written ?? justification) : justification);
                    }}
                >
                    <ActionLabel action="accept" />
                </Button>
                <Button
                    type="button"
                    variant="outline"
                    disabled={deciding}
                    onClick={() => {
                        if (form === null) setForm({ rejecting: true, reason: "" });
                        else onDecide(false, written);
                    }}
                >
                    <ActionLabel action="reject" />
                </Button>
                {form === null && justification !== null && (
                    <Button
                        type="button"
                        variant="ghost"
                        onClick={() => {
                            setForm({ rejecting: false, reason: justification });
                        }}
                    >
                        {text.buttons.changeReason}
                    </Button>
                )}
                {form !== null && (
                    <Button
                        type="button"
                        variant="ghost"
                        onClick={() => {
                            setForm(null);
                        }}
                    >
                        {text.buttons.cancel}
                    </Button>
                )}
            </div>
        </div>
    );
}
