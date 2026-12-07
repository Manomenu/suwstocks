using System.Text.Json.Serialization;

namespace Suwstocks.Ontology.Thesis;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(NoThesisYet), "none")]
[JsonDerivedType(typeof(NoThesisSeen), "not-seen")]
[JsonDerivedType(typeof(AcceptedThesis), "accepted")]
public abstract record ThesisStatus;
