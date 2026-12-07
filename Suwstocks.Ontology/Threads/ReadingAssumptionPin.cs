using Suwstocks.Ontology.Thesis;

namespace Suwstocks.Ontology.Threads;

public sealed record ReadingAssumptionPin(long Assumption, string Claim, AssumptionState State) : ReadingPin;
