namespace Suwstocks.Ontology.Basics;

public sealed record ForecastInput(DateOnly FiscalYearEnd, DateOnly KnownOn, decimal Eps);
