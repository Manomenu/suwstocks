using System.Text.Json.Serialization;

namespace Suwstocks.Ontology.Threads;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(AssumptionPin), "assumption")]
[JsonDerivedType(typeof(ProposalPin), "proposal")]
public abstract record ThreadPin;
