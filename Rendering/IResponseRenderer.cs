using RestCtl.Configuration;
using RestCtl.Execution;

namespace RestCtl.Rendering;

/// <summary>
/// Interface for rendering API responses
/// </summary>
public interface IResponseRenderer
{
    /// <summary>
    /// Renders an API response
    /// </summary>
    /// <param name="content">Response content (JSON string)</param>
    /// <param name="format">Output format</param>
    /// <param name="title">Optional title</param>
    /// <param name="summary">If true, collapse arrays to "[N items]" instead of expanding</param>
    void Render(string content, OutputFormat format, string? title = null, bool summary = false);
    
    /// <summary>
    /// Renders an error response
    /// </summary>
    /// <param name="message">Error message</param>
    /// <param name="details">Optional error details</param>
    void RenderError(string message, string? details = null);
    
    /// <summary>
    /// Renders a success message
    /// </summary>
    /// <param name="message">Success message</param>
    void RenderSuccess(string message);
    
    /// <summary>
    /// Renders a warning message
    /// </summary>
    /// <param name="message">Warning message</param>
    void RenderWarning(string message);
    
    /// <summary>
    /// Renders REST API debug information for verbose mode
    /// </summary>
    /// <param name="result">Execution result containing timing and status info</param>
    /// <param name="method">HTTP method used</param>
    /// <param name="requestBody">Optional request body that was sent</param>
    void RenderRequestDebugInfo(ExecutionResult result, string method, string? requestBody = null);
}
