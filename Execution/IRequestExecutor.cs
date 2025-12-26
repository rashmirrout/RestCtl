using RestCtl.Discovery.Models;

namespace RestCtl.Execution;

/// <summary>
/// Interface for executing API requests
/// </summary>
public interface IRequestExecutor
{
    /// <summary>
    /// Executes an API request
    /// </summary>
    /// <param name="baseUrl">Base URL of the API</param>
    /// <param name="endpoint">Endpoint to call</param>
    /// <param name="parameters">Parameters for the request</param>
    /// <param name="body">Request body (for POST/PUT)</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Response content</returns>
    Task<ExecutionResult> ExecuteAsync(
        string baseUrl,
        ApiEndpoint endpoint,
        Dictionary<string, string> parameters,
        string? body = null,
        CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Executes a raw HTTP request directly to a URL
    /// </summary>
    /// <param name="fullUrl">Full URL to call</param>
    /// <param name="method">HTTP method</param>
    /// <param name="body">Request body</param>
    /// <param name="headers">Additional headers</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Execution result</returns>
    Task<ExecutionResult> ExecuteRawAsync(
        string fullUrl,
        string method,
        string? body = null,
        Dictionary<string, string>? headers = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Result of an API execution
/// </summary>
public class ExecutionResult
{
    /// <summary>
    /// Whether the request was successful (2xx status)
    /// </summary>
    public bool Success { get; set; }
    
    /// <summary>
    /// HTTP status code
    /// </summary>
    public int StatusCode { get; set; }
    
    /// <summary>
    /// Response content
    /// </summary>
    public string Content { get; set; } = "";
    
    /// <summary>
    /// Error message if failed
    /// </summary>
    public string? ErrorMessage { get; set; }
    
    /// <summary>
    /// Response headers
    /// </summary>
    public Dictionary<string, string> Headers { get; set; } = new();
    
    /// <summary>
    /// Time taken for the request
    /// </summary>
    public TimeSpan Duration { get; set; }
    
    /// <summary>
    /// The final URL that was called
    /// </summary>
    public string? RequestUrl { get; set; }
    
    /// <summary>
    /// Creates a successful result
    /// </summary>
    public static ExecutionResult SuccessResult(string content, int statusCode = 200)
    {
        return new ExecutionResult
        {
            Success = true,
            StatusCode = statusCode,
            Content = content
        };
    }
    
    /// <summary>
    /// Creates a failure result
    /// </summary>
    public static ExecutionResult Failure(string errorMessage, int statusCode = 0)
    {
        return new ExecutionResult
        {
            Success = false,
            StatusCode = statusCode,
            ErrorMessage = errorMessage
        };
    }
}
