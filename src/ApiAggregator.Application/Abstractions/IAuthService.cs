using ApiAggregator.Application.Models;

namespace ApiAggregator.Application.Abstractions;

public interface IAuthService
{
    /// <summary>Returns a token for valid credentials, or null if they're wrong.</summary>
    Task<AuthToken?> LoginAsync(string username, string password, CancellationToken cancellationToken);
}