using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

internal static class SourceCheck
{
    private static readonly string[] Forums =
    [
        "reddit.com",
        "stocktwits.com",
        "x.com",
        "twitter.com",
        "facebook.com",
        "threads.net",
        "t.me",
        "discord.com",
        "4chan.org",
        "hotcopper.com.au",
        "investorshub.advfn.com",
        "boards.fool.com",
    ];

    public static ActionRefusal? RefusalOf(SourceInput source)
    {
        if (
            source.Url is not { IsAbsoluteUri: true } url
            || url.Scheme is not ("https" or "http")
            || string.IsNullOrWhiteSpace(source.Title)
            || source.PublishedOn == default
        )
        {
            return ActionRefusal.SourceInvalid;
        }
        return IsForum(url) ? ActionRefusal.SourceNotAccepted : null;
    }

    private static bool IsForum(Uri url) =>
        Forums.Any(forum => url.Host == forum || url.Host.EndsWith($".{forum}", StringComparison.Ordinal))
        || url.Host.StartsWith("forum.", StringComparison.Ordinal)
        || url.Host.StartsWith("forums.", StringComparison.Ordinal)
        || url.AbsolutePath.Contains("/forum", StringComparison.OrdinalIgnoreCase);
}
