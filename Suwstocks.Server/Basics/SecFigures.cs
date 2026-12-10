using Suwstocks.Ontology.Basics;
using Suwstocks.Server.Research;

namespace Suwstocks.Server.Basics;

internal sealed record SecFigures(BasicsFiling? Filing, SecCompanyFacts? Facts, BasicsGap Gap);
