using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Thesis;

public sealed class ThresholdFollower : ActionFollower
{
    private static readonly ActionName[] Moving = [ActionName.RecordObservation, ActionName.ChangeThesis, ActionName.AcceptProposal];

    internal override Task FollowAsync(ActionName action, ActionEffect effect, ActionScope scope, CancellationToken cancellationToken) =>
        Moving.Contains(action) ? ThresholdCheck.RunAsync(scope, effect.Company, cancellationToken) : Task.CompletedTask;
}
