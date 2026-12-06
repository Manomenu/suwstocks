namespace Suwstocks.Ontology.Companies;

public delegate Task<ListedName> NameOfListed(Ticker ticker, CancellationToken cancellationToken);
