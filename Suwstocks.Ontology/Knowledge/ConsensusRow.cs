using System.Text.Json;

namespace Suwstocks.Ontology.Knowledge;

public sealed record ConsensusRow(long Id, string Company, DateOnly ReadOn, string Location, string Periods)
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal Consensus ToConsensus() =>
        new(Company, ReadOn, new Uri(Location), JsonSerializer.Deserialize<IReadOnlyList<ConsensusPeriod>>(Periods, Json) ?? []);
}
