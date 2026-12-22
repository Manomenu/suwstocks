using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Tests.Research;

internal static class ResearchRunChecks
{
    public static bool Finished(this ResearchRun run) => run.State is ResearchFinished;

    public static ResearchFailure? Failure(this ResearchRun run) => (run.State as ResearchFailed)?.Failure;

    public static LookedBack? LookedBack(this ResearchRun run) => (run.State as ResearchFinished)?.LookedBack;
}
