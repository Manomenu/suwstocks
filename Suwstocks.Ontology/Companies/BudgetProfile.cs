using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Companies;

[JsonConverter(typeof(KebabCaseConverter<BudgetProfile>))]
public enum BudgetProfile
{
    Light,
    Recommended,
    Extended,
}
