import { Page } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";

import { Bone, ScreenState } from "../screen/ScreenState";
import { text } from "../text/text";
import { readingListQuery } from "./readingList";

export function ReadingListScreen() {
    const entries = useQuery(readingListQuery);
    return (
        <Page title={text.reading.title} width="reading">
            <ScreenState
                query={entries}
                skeleton={<Bone className="h-6 w-2/3" />}
                isEmpty={(entries): entries is [] => entries.length === 0}
                empty={<p className="text-muted-foreground">{text.reading.empty}</p>}
            >
                {() => null}
            </ScreenState>
        </Page>
    );
}
