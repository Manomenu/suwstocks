using Suwstocks.Ontology.Companies;

namespace Suwstocks.Server.Research;

internal sealed record ResearchEnd(ResearchFailure? Failure, string? Summary = null)
{
    public static ResearchEnd Failed(ResearchFailure failure) => new(failure);

    public static ResearchEnd Finished(string? summary) => new(null, summary);
}
