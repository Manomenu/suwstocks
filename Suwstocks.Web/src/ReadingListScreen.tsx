import { Page } from "@maniumek/suwfrontkit";

import { FollowedCompanies } from "./companies/FollowedCompanies";
import { text } from "./text/text";

export function ReadingListScreen() {
    return (
        <Page title={text.reading.title} width="reading">
            <p className="text-muted-foreground">{text.reading.empty}</p>
            <FollowedCompanies />
        </Page>
    );
}
