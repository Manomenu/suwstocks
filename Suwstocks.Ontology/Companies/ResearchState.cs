using System.Text.Json.Serialization;

namespace Suwstocks.Ontology.Companies;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(ResearchRunning), "running")]
[JsonDerivedType(typeof(ResearchFinished), "finished")]
[JsonDerivedType(typeof(ResearchFailed), "failed")]
public abstract record ResearchState;
