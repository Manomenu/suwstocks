namespace Suwstocks.Ontology.Knowledge;

internal static class CurrentObservation
{
    public static long? Of(IEnumerable<(long Id, bool Primary)> claimsInOrder)
    {
        var claims = claimsInOrder.ToList();
        return claims.LastOrDefault(claim => claim.Primary) is { Id: > 0 } primary ? primary.Id
            : claims.Count > 0 ? claims[^1].Id
            : null;
    }

    public static ObservationStatus StatusOf(long observation, long current) =>
        observation == current ? ObservationStatus.Current
        : observation < current ? ObservationStatus.Superseded
        : ObservationStatus.Disputed;
}
