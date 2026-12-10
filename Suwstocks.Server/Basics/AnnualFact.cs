namespace Suwstocks.Server.Basics;

internal sealed record AnnualFact(DateOnly End, decimal Value, string Accession, DateOnly Filed)
{
    public const int YearEndToleranceDays = 40;
}
