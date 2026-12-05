namespace Suwstocks.Ontology.Actions;

internal static class AllowedActors
{
    public static readonly IReadOnlySet<Actor> Owner = new HashSet<Actor> { Actor.Owner, Actor.OwnerViaClaude };
}
