using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record ObservationRow(long Id, long Slot, string? Text, decimal? Number, bool? Flag, string? Stage, DateTime RecordedAt)
{
    internal const string Columns = "o.id, o.slot, o.text, o.number, o.flag, o.stage, o.recorded_at AS RecordedAt";

    internal ObservationValue Value => new(Text, Number, Flag, Stage is null ? null : KebabCase.Parse<InitiativeStage>(Stage));
}
