import { queryOptions } from "@tanstack/react-query";

export type ReadingEntry = never;

export const readingListQuery = queryOptions({
    queryKey: ["reading-list"],
    queryFn: (): Promise<ReadingEntry[]> => Promise.resolve([]),
});
