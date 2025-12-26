using RestCtl.Discovery.Models;

namespace RestCtl.Discovery;

/// <summary>
/// Interface for API discovery from OpenAPI/Swagger specifications
/// </summary>
public interface IDiscoveryService
{
    /// <summary>
    /// Discovers all API endpoints from the server's OpenAPI specification
    /// </summary>
    /// <param name="baseUrl">Base URL of the API server</param>
    /// <param name="forceRefresh">Force refresh even if cached</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of discovered API endpoints</returns>
    Task<List<ApiEndpoint>> DiscoverEndpointsAsync(
        string baseUrl, 
        bool forceRefresh = false,
        CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Gets cached endpoints if available
    /// </summary>
    /// <param name="baseUrl">Base URL of the API server</param>
    /// <returns>Cached endpoints or null if not available</returns>
    List<ApiEndpoint>? GetCachedEndpoints(string baseUrl);
    
    /// <summary>
    /// Clears the discovery cache
    /// </summary>
    /// <param name="baseUrl">Optional base URL to clear specific cache</param>
    void ClearCache(string? baseUrl = null);
    
    /// <summary>
    /// Gets the last discovery time for a base URL
    /// </summary>
    /// <param name="baseUrl">Base URL of the API server</param>
    /// <returns>Last discovery time or null</returns>
    DateTime? GetLastDiscoveryTime(string baseUrl);
}
