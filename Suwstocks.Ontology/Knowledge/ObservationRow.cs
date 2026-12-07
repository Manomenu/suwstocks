using System.Diagnostics;
using Suwstocks.Ontology.Actions;

namespace Suwstocks.Ontology.Knowledge;

public sealed record ObservationRow(long Id, long Slot, string? Text, decimal? Number, bool? Flag, string? Stage, DateTime RecordedAt)
{
    internal const string Columns = "o.id, o.slot, o.text, o.number, o.flag, o.stage, o.recorded_at AS RecordedAt";

    internal ObservationValue Value =>
        (Text, Number, Flag, Stage) switch
        {
            ({ } text, null, null, null) => new TextValue(text),
            (null, { } number, null, null) => new NumberValue(number),
            (null, null, { } flag, null) => new FlagValue(flag),
            (null, null, null, { } stage) => new StageValue(KebabCase.Parse<InitiativeStage>(stage)),
            _ => throw new UnreachableException($"The observation {Id} holds not exactly one value."),
        };
}
