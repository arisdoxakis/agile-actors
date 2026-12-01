namespace ApiAggregator.Application.Exceptions;

public sealed class InvalidQueryException(IReadOnlyDictionary<string, string[]> errors) : Exception("One or more query parameters are invalid!")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}