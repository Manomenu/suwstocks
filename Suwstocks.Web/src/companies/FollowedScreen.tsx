import { Anchor, Page } from "@maniumek/suwfrontkit";
import { useQuery } from "@tanstack/react-query";

import { type Company, companiesQuery } from "./api";
import { CompanyLogo } from "./CompanyLogo";
import { Bone, ScreenState } from "../screen/ScreenState";
import { companyPath } from "../screen/screens";
import { text } from "../text/text";

const { followed } = text;

function byName(left: Company, right: Company): number {
    return left.name.localeCompare(right.name, "pl");
}

export function FollowedScreen() {
    const companies = useQuery({ ...companiesQuery, select: (all) => all.filter((company) => company.followed).sort(byName) });
    return (
        <Page title={followed.title} width="reading">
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
                                </Anchor>
                            </li>
                        ))}
                    </ul>
                )}
            </ScreenState>
        </Page>
    );
}
