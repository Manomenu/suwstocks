namespace Suwstocks.Ontology.Knowledge;

public static class EventKinds
{
    public static bool CollectedByCode(this EventKind kind) => kind == EventKind.InsiderTrade;
}
