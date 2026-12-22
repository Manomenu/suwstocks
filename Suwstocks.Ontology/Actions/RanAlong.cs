namespace Suwstocks.Ontology.Actions;

internal sealed record RanAlong(Actor Actor, ActionName Action, ActionEffect Effect, string? Reason);
