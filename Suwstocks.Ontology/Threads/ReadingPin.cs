using System.Text.Json.Serialization;

namespace Suwstocks.Ontology.Threads;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(ReadingAssumptionPin), "assumption")]
[JsonDerivedType(typeof(ReadingProposalPin), "proposal")]
public abstract record ReadingPin;
