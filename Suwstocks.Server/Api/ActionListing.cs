using Suwstocks.Ontology.Actions;

namespace Suwstocks.Server.Api;

internal sealed record ActionListing(ActionName Name, IReadOnlyList<Actor> Actors);
