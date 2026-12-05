namespace Suwstocks.Ontology.Knowledge;

internal static class SourceCheck
{
    public static bool IsValid(SourceInput source) =>
        source.Url is { IsAbsoluteUri: true, Scheme: "https" or "http" }
        && !string.IsNullOrWhiteSpace(source.Title)
        && source.PublishedOn != default;
}
