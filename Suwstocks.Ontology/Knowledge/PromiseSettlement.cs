namespace Suwstocks.Ontology.Knowledge;

internal static class PromiseSettlement
{
    public static PromiseState Of(
        PromiseTarget target,
        DateOnly? deadline,
        IReadOnlyList<(string? Subject, Slot Slot)> slots,
        DateOnly today
    )
    {
        var settled = target.Stage is { } stage ? ByStage(target, stage, slots) : ByValue(target, slots);
        return settled ?? (deadline is { } due && due < today ? PromiseState.Overdue : PromiseState.Pending);
    }

    private static IEnumerable<Slot> Of(PromiseTarget target, IReadOnlyList<(string? Subject, Slot Slot)> slots) =>
        slots
            .Where(one =>
                one.Slot.Indicator == target.Indicator && string.Equals(one.Subject, target.Subject, StringComparison.OrdinalIgnoreCase)
            )
            .Select(one => one.Slot);

    private static PromiseState? ByValue(PromiseTarget target, IReadOnlyList<(string? Subject, Slot Slot)> slots)
    {
        var fact = Of(target, slots)
            .Where(slot => slot.Period == target.Period)
            .SelectMany(slot => slot.Observations)
            .FirstOrDefault(observation =>
                observation.Status == ObservationStatus.Current && observation.Sources.Any(source => source.Primary)
            );
        return fact?.Value is NumberValue { Number: var number }
            ? number > target.High
                ? PromiseState.Above
                : number < target.Low
                    ? PromiseState.Below
                    : PromiseState.Delivered
            : null;
    }

    private static PromiseState? ByStage(PromiseTarget target, InitiativeStage promised, IReadOnlyList<(string? Subject, Slot Slot)> slots)
    {
        var observations = Of(target, slots)
            .OrderBy(slot => slot.Period, StringComparer.Ordinal)
            .SelectMany(slot => slot.Observations)
            .ToList();
        var reached = observations
            .Where(observation => observation.Status == ObservationStatus.Current || observation.Sources.Any(source => source.Primary))
            .Select(observation => observation.Value)
            .OfType<StageValue>()
            .Any(value => value.Stage != InitiativeStage.Abandoned && value.Stage >= promised);
        var last = observations.LastOrDefault(observation => observation.Status == ObservationStatus.Current)?.Value;
        return reached ? PromiseState.Delivered
            : last is StageValue { Stage: InitiativeStage.Abandoned } ? PromiseState.NotDelivered
            : null;
    }
}
