using System.Text.Json;

namespace Suwstocks.Ontology.Actions;

public static class KebabCase
{
    public static string Of<TEnum>(TEnum value)
        where TEnum : struct, Enum => JsonNamingPolicy.KebabCaseLower.ConvertName(value.ToString());

    public static TEnum Parse<TEnum>(string text)
        where TEnum : struct, Enum => Enum.GetValues<TEnum>().Single(value => Of(value) == text);
}
