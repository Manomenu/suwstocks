using System.Text.Json.Serialization;

namespace Suwstocks.Ontology.Knowledge;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(TextValue), "text")]
[JsonDerivedType(typeof(NumberValue), "number")]
[JsonDerivedType(typeof(FlagValue), "flag")]
[JsonDerivedType(typeof(StageValue), "stage")]
public abstract record ObservationValue;
