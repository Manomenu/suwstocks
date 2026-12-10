namespace Suwstocks.Ontology.Actions;

internal static class AllowedActors
{
    public static readonly IReadOnlySet<Actor> Owner = new HashSet<Actor> { Actor.Owner, Actor.OwnerViaClaude };

    public static readonly IReadOnlySet<Actor> OwnerOnScreen = new HashSet<Actor> { Actor.Owner };

    public static readonly IReadOnlySet<Actor> Agents = new HashSet<Actor> { Actor.Agent, Actor.Claude };

    public static readonly IReadOnlySet<Actor> AgentsOrOnOwnersBehalf = new HashSet<Actor>
    {
        Actor.Agent,
        Actor.Claude,
        Actor.OwnerViaAgent,
    };

    public static readonly IReadOnlySet<Actor> ResearchStarters = new HashSet<Actor>
    {
        Actor.Owner,
        Actor.OwnerViaClaude,
        Actor.OwnerViaAgent,
        Actor.MorningRun,
        Actor.OwnerInDebug,
    };

    public static readonly IReadOnlySet<Actor> BasicsCheck = new HashSet<Actor> { Actor.BasicsCheck };

    public static readonly IReadOnlySet<Actor> Researcher = new HashSet<Actor> { Actor.Agent };

    public static readonly IReadOnlySet<Actor> Everyone = new HashSet<Actor>
    {
        Actor.Owner,
        Actor.OwnerViaClaude,
        Actor.Agent,
        Actor.Claude,
    };

    public static readonly IReadOnlySet<Actor> OwnerAndAgents = new HashSet<Actor> { Actor.Owner, Actor.Agent, Actor.Claude };
}
