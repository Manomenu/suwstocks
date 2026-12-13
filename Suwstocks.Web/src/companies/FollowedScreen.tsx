import { Anchor, Page } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";

import { basicsListQuery, type Company, companiesQuery } from "./api";
import { BasicsMark } from "./Basics";
import { CompanyLogo } from "./CompanyLogo";
import { Bone, ScreenState } from "../screen/ScreenState";
import { companyPath } from "../screen/screens";
import { text } from "../text/text";

const { followed } = text;

function byName(left: Company, right: Company): number {
    return left.name.localeCompare(right.name, text.locale);
}

export function FollowedScreen() {
    const companies = useQuery({ ...companiesQuery, select: (all) => all.filter((company) => company.followed).sort(byName) });
    const basics = useQuery(basicsListQuery).data ?? [];
    return (
        <Page title={followed.title}>
            <ScreenState
                query={companies}
                skeleton={<Bone className="h-6 w-1/2" />}
                isEmpty={(companies): companies is [] => companies.length === 0}
                empty={<p className="text-muted-foreground">{followed.empty}</p>}
            >
                {(companies) => (
                    <ul aria-label={followed.title} className="flex flex-col">
                        {companies.map((company) => (
                            <li key={company.ticker} className="border-b border-border last:border-b-0">
                                <Anchor href={companyPath(company.ticker)} className="flex items-center gap-3 py-2">
                                    <CompanyLogo ticker={company.ticker} size="small" />
                                    <span className="font-medium">{company.name}</span>
                                    <span className="text-muted-foreground">{company.ticker}</span>
                                    <BasicsMark summary={basics.find((summary) => summary.ticker === company.ticker)} />
                                </Anchor>
                            </li>
                        ))}
                    </ul>
                )}
            </ScreenState>
        </Page>
    );
}
