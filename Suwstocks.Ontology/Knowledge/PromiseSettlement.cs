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
        var stages = Of(target, slots)
            .OrderBy(slot => slot.Period, StringComparer.Ordinal)
            .SelectMany(slot => slot.Observations.Where(observation => observation.Status == ObservationStatus.Current))
            .Select(observation => observation.Value)
            .OfType<StageValue>()
            .Select(value => value.Stage)
            .ToList();
        return stages.Count == 0 ? null
            : stages[^1] == InitiativeStage.Abandoned ? PromiseState.NotDelivered
            : stages.Any(stage => stage != InitiativeStage.Abandoned && stage >= promised) ? PromiseState.Delivered
            : null;
    }
}
