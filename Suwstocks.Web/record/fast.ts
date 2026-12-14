import { execFileSync } from "node:child_process";
import { rename } from "node:fs/promises";

export interface Span {
    from: number;
    to: number;
}

const SHOWN_WAIT_S = 2;

export function segments(spans: readonly Span[], length: number): { from: number; to: number; factor: number }[] {
    const parts: { from: number; to: number; factor: number }[] = [];
    let at = 0;
    for (const { from, to } of spans) {
        if (to - from <= SHOWN_WAIT_S || from < at) continue;
        if (from > at) parts.push({ from: at, to: from, factor: 1 });
        parts.push({ from, to, factor: SHOWN_WAIT_S / (to - from) });
        at = to;
    }
    if (length > at) parts.push({ from: at, to: length, factor: 1 });
    return parts;
}

export async function speedUpWaits(file: string, spans: readonly Span[]): Promise<void> {
    if (spans.length === 0) return;
    const length = Number(
        execFileSync("ffprobe", ["-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", file], { encoding: "utf8" }).trim(),
    );
    const parts = segments(spans, length);
    if (parts.every((part) => part.factor === 1)) return;
    const filter = [
        ...parts.map(
            ({ from, to, factor }, index) =>
                `[0:v]trim=start=${from.toFixed(3)}:end=${to.toFixed(3)},setpts=(PTS-STARTPTS)*${factor.toFixed(6)}[v${index}]`,
        ),
        `${parts.map((_, index) => `[v${index}]`).join("")}concat=n=${parts.length}:v=1:a=0[out]`,
    ].join(";");
    const sped = file.replace(/\.webm$/u, ".sped.webm");
    execFileSync(
        "ffmpeg",
        [
            "-v",
            "error",
            "-y",
            "-i",
            file,
            "-filter_complex",
            filter,
            "-map",
            "[out]",
            "-c:v",
            "libvpx-vp9",
            "-deadline",
            "realtime",
            "-cpu-used",
            "8",
            "-crf",
            "34",
            "-b:v",
            "0",
            sped,
        ],
        { stdio: "inherit" },
    );
    await rename(sped, file);
}
