namespace Suwstocks.Server.Research;

internal sealed record ModelRefusal(ModelFailure Failure, TokenUsage? Paid = null);
