using System.Diagnostics;

namespace Suwstocks.Ontology.Actions;

public static class RefusalDetail
{
    public static string Of(ActionRefusal reason) =>
        reason switch
        {
            ActionRefusal.ActorNotAllowed =>
                "This actor may not run this action: GET /api/actions lists who may run each one; an owner-only action runs only on the owner's word.",
            ActionRefusal.TickerInvalid =>
                "Send the ticker of a US-listed company: 1 to 5 letters, optionally a class suffix such as BRK.B.",
            ActionRefusal.CompanyNameMissing => "No company has this ticker yet: send its name with the ticker.",
            ActionRefusal.CompanyUnknown => "No company has this ticker: start following it first, with its name.",
            ActionRefusal.CompanyAlreadyFollowed => "The company is already followed: there is nothing to change.",
            ActionRefusal.CompanyNotFollowed => "The company is not followed: there is nothing to change.",
            _ => throw new UnreachableException($"The refusal {reason} has no detail: add its sentence here."),
        };
}
