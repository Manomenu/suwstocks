import { dataOf } from "@maniumek/suwfrontkit";
import { queryOptions, useQuery } from "@tanstack/react-query";

import { api } from "./client";

const clockQuery = queryOptions({
    queryKey: ["clock"],
    queryFn: () => dataOf(api.GET("/api/clock")),
});

export function useNow(): Date | undefined {
    const now = useQuery(clockQuery).data?.now;
    return now === undefined ? undefined : new Date(now);
}
