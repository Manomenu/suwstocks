using System.Text.Json.Serialization;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Basics;

[JsonConverter(typeof(KebabCaseConverter<ReportForm>))]
public enum ReportForm
{
    AnnualReport,
    QuarterlyReport,
}
