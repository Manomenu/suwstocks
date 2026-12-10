using System.Diagnostics;

namespace Suwstocks.Ontology.Basics;

public static class ReportForms
{
    public static string SecForm(ReportForm form) =>
        form switch
        {
            ReportForm.AnnualReport => "10-K",
            ReportForm.QuarterlyReport => "10-Q",
            _ => throw new UnreachableException($"The report form {form} has no SEC form: name it."),
        };

    public static ReportForm? Of(string? secForm) =>
        Enum.GetValues<ReportForm>().Where(form => SecForm(form) == secForm).Select(form => (ReportForm?)form).FirstOrDefault();
}
