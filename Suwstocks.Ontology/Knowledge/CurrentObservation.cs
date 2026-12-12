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

    public static ObservationStatus StatusOf((long Id, bool Primary) claim, IReadOnlyCollection<(long Id, bool Primary)> claims)
    {
        if (Of(claims) is not { } current || claim.Id == current)
        {
            return ObservationStatus.Current;
        }
        var currentIsPrimary = claims.Any(one => one.Id == current && one.Primary);
        return claim.Id < current && (claim.Primary || !currentIsPrimary) ? ObservationStatus.Superseded : ObservationStatus.Disputed;
    }
}
