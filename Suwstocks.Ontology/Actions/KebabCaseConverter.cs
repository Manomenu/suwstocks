using System.Text.Json;
using System.Text.Json.Serialization;

namespace Suwstocks.Ontology.Actions;

public sealed class KebabCaseConverter<TEnum>() : JsonStringEnumConverter<TEnum>(JsonNamingPolicy.KebabCaseLower, allowIntegerValues: false)
    where TEnum : struct, Enum;
