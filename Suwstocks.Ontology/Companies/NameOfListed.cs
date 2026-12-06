namespace Suwstocks.Ontology.Companies;

public delegate Task<string?> NameOfListed(Ticker ticker, CancellationToken cancellationToken);
