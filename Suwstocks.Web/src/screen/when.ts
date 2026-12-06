import { formatTime } from "@maniumek/suwfrontkit";

import { text } from "../text/text";

const DAY = new Intl.DateTimeFormat(text.locale, { day: "numeric", month: "long" });

function dayOf(date: Date): string {
    return date.toDateString();
}

export function when(at: Date | string): string {
    const now = new Date();
    const date = new Date(at);
    const time = formatTime(date);
    if (dayOf(date) === dayOf(now)) return text.reading.today(time);
    const tomorrow = new Date(now);
    tomorrow.setDate(now.getDate() + 1);
    if (dayOf(date) === dayOf(tomorrow)) return text.reading.tomorrow(time);
    return text.reading.onDay(DAY.format(date), time);
}
