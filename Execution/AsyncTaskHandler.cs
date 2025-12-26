using System.Net;
using RestCtl.Commands;
using RestCtl.Configuration;
using RestCtl.Console;
using RestCtl.Discovery.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace RestCtl.Execution;

/// <summary>
/// Handles async task polling for endpoints with x-response-path extension.
/// Provides spinner animation and dynamic status updates during polling.
/// </summary>
public interface IAsyncTaskHandler
{
    /// <summary>
    /// Executes an async operation and polls for completion.
    /// </summary>
    /// <param name="initialResult">The initial response from the async endpoint</param>
    /// <param name="endpoint">The endpoint definition with x-response-path</param>
    /// <param name="context">Optional command context with custom poll settings</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The final result after polling completes</returns>
    Task<ExecutionResult> WaitForCompletionAsync(
        ExecutionResult initialResult,
        ApiEndpoint endpoint,
        CommandContext? context = null,
        CancellationToken cancellationToken = default);
}

public class AsyncTaskHandler : IAsyncTaskHandler
{
    private readonly HttpClient _httpClient;
    private readonly IConfigManager _configManager;
    private readonly SpinnerRenderer _spinner;
    private readonly DynamicLineRenderer _lineRenderer;

    private static readonly HashSet<string> CompletedStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "completed", "complete", "finished", "done", "success", "succeeded",
        "failed", "error", "cancelled", "canceled", "timeout", "timedout"
    };

    private static readonly HashSet<string> SuccessStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "completed", "complete", "finished", "done", "success", "succeeded"
    };

    private static readonly HashSet<string> FailedStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "failed", "error", "cancelled", "canceled", "timeout", "timedout"
    };

    public AsyncTaskHandler(
        HttpClient httpClient,
        IConfigManager configManager)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _configManager = configManager ?? throw new ArgumentNullException(nameof(configManager));
        _spinner = new SpinnerRenderer();
        _lineRenderer = new DynamicLineRenderer();
    }

    public async Task<ExecutionResult> WaitForCompletionAsync(
        ExecutionResult initialResult,
        ApiEndpoint endpoint,
        CommandContext? context = null,
        CancellationToken cancellationToken = default)
    {
        if (!initialResult.Success || string.IsNullOrEmpty(endpoint.XResponsePath))
        {
            return initialResult;
        }

        // Extract the task/operation ID from the initial response
        var taskId = ExtractTaskId(initialResult.Content);
        if (string.IsNullOrEmpty(taskId))
        {
            // If we can't extract a task ID, return the initial result
            return initialResult;
        }

        var pollPath = BuildPollPath(endpoint.XResponsePath, taskId);
        var baseUrl = context?.BaseUrl ?? _configManager.GetEffectiveBaseUrl();
        
        if (string.IsNullOrEmpty(baseUrl))
        {
            return ExecutionResult.Failure("Base URL not configured for polling");
        }

        var pollUrl = $"{baseUrl.TrimEnd('/')}{pollPath}";
        
        // Use context values if provided, otherwise fall back to config
        var pollIntervalSeconds = context?.PollInterval ?? _configManager.Config.PollIntervalSeconds;
        var pollTimeoutSeconds = context?.PollTimeout ?? _configManager.Config.PollTimeoutSeconds;
        var pollInterval = TimeSpan.FromSeconds(pollIntervalSeconds);
        var pollTimeout = TimeSpan.FromSeconds(pollTimeoutSeconds);

        _spinner.Start("Waiting for operation to complete...");

        try
        {
            using var timeoutCts = new CancellationTokenSource(pollTimeout);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken, timeoutCts.Token);

            var startTime = DateTime.UtcNow;
            ExecutionResult? lastResult = null;

            while (!linkedCts.Token.IsCancellationRequested)
            {
                try
                {
                    lastResult = await PollOnceAsync(pollUrl, linkedCts.Token);

                    if (!lastResult.Success)
                    {
                        _spinner.Stop();
                        return lastResult;
                    }

                    var status = ExtractStatus(lastResult.Content);
                    var progress = ExtractProgress(lastResult.Content);
                    var message = ExtractMessage(lastResult.Content);

                    // Update spinner with current status
                    var elapsed = DateTime.UtcNow - startTime;
                    var statusMessage = BuildStatusMessage(status, progress, message, elapsed);
                    _spinner.UpdateMessage(statusMessage);

                    // Check if operation is complete
                    if (IsCompleted(status))
                    {
                        if (IsSuccess(status))
                        {
                            _spinner.Complete($"Operation completed successfully ({elapsed.TotalSeconds:F1}s)");
                        }
                        else
                        {
                            _spinner.Stop();
                            ConsoleHelper.WriteColored(
                                $"Operation failed: {message ?? status ?? "Unknown error"}\n",
                                System.ConsoleColor.Red);
                        }

                        return lastResult;
                    }

                    // Wait before next poll
                    await Task.Delay(pollInterval, linkedCts.Token);
                }
                catch (OperationCanceledException) when (timeoutCts.Token.IsCancellationRequested)
                {
                    _spinner.Stop();
                    ConsoleHelper.WriteColored(
                        $"Operation timed out after {pollTimeout.TotalSeconds}s\n",
                        System.ConsoleColor.Yellow);
                    
                    return lastResult ?? ExecutionResult.Failure($"Operation timed out after {pollTimeout.TotalSeconds}s");
                }
            }

            _spinner.Stop();
            return lastResult ?? ExecutionResult.Failure("Operation was cancelled");
        }
        catch (Exception ex)
        {
            _spinner.Stop();
            return ExecutionResult.Failure($"Polling failed: {ex.Message}");
        }
    }

    private async Task<ExecutionResult> PollOnceAsync(string url, CancellationToken cancellationToken)
    {
        var startTime = DateTime.UtcNow;
        
        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            
            // Add API key if configured
            var apiKey = _configManager.GetEffectiveApiKey();
            if (!string.IsNullOrEmpty(apiKey))
            {
                request.Headers.Add("X-API-Key", apiKey);
            }

            var response = await _httpClient.SendAsync(request, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var duration = DateTime.UtcNow - startTime;

            if (response.IsSuccessStatusCode)
            {
                return new ExecutionResult
                {
                    Success = true,
                    StatusCode = (int)response.StatusCode,
                    Content = content,
                    Duration = duration,
                    Headers = response.Headers.ToDictionary(
                        h => h.Key,
                        h => string.Join(", ", h.Value))
                };
            }

            return new ExecutionResult
            {
                Success = false,
                StatusCode = (int)response.StatusCode,
                Content = content,
                ErrorMessage = $"Poll request failed with status {response.StatusCode}",
                Duration = duration
            };
        }
        catch (Exception ex)
        {
            return ExecutionResult.Failure($"Poll request error: {ex.Message}");
        }
    }

    private static string? ExtractTaskId(string? content)
    {
        if (string.IsNullOrEmpty(content))
            return null;

        try
        {
            var json = JObject.Parse(content);
            
            // Try common task/operation ID field names
            var idFields = new[] { "taskId", "operationId", "id", "requestId", "jobId", "runId" };
            
            foreach (var field in idFields)
            {
                var value = json.SelectToken(field)?.ToString();
                if (!string.IsNullOrEmpty(value))
                    return value;
            }

            // Try nested paths
            var nestedPaths = new[] { "data.id", "result.id", "response.id" };
            foreach (var path in nestedPaths)
            {
                var value = json.SelectToken(path)?.ToString();
                if (!string.IsNullOrEmpty(value))
                    return value;
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    private static string BuildPollPath(string xResponsePath, string taskId)
    {
        // Replace {id} or similar placeholders with actual task ID
        var path = xResponsePath
            .Replace("{id}", taskId)
            .Replace("{taskId}", taskId)
            .Replace("{operationId}", taskId)
            .Replace("{jobId}", taskId);

        // If no placeholder was found, append the task ID
        if (path == xResponsePath && !path.EndsWith(taskId))
        {
            path = path.TrimEnd('/') + "/" + taskId;
        }

        return path;
    }

    private static string? ExtractStatus(string? content)
    {
        if (string.IsNullOrEmpty(content))
            return null;

        try
        {
            var json = JObject.Parse(content);
            
            var statusFields = new[] { "status", "state", "taskStatus", "operationStatus", "jobStatus" };
            
            foreach (var field in statusFields)
            {
                var value = json.SelectToken(field)?.ToString();
                if (!string.IsNullOrEmpty(value))
                    return value;
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    private static int? ExtractProgress(string? content)
    {
        if (string.IsNullOrEmpty(content))
            return null;

        try
        {
            var json = JObject.Parse(content);
            
            var progressFields = new[] { "progress", "percentComplete", "percent", "completion" };
            
            foreach (var field in progressFields)
            {
                var token = json.SelectToken(field);
                if (token != null && int.TryParse(token.ToString(), out var progress))
                    return progress;
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    private static string? ExtractMessage(string? content)
    {
        if (string.IsNullOrEmpty(content))
            return null;

        try
        {
            var json = JObject.Parse(content);
            
            var messageFields = new[] { "message", "statusMessage", "description", "error", "errorMessage" };
            
            foreach (var field in messageFields)
            {
                var value = json.SelectToken(field)?.ToString();
                if (!string.IsNullOrEmpty(value))
                    return value;
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    private static string BuildStatusMessage(string? status, int? progress, string? message, TimeSpan elapsed)
    {
        var parts = new List<string>();

        if (!string.IsNullOrEmpty(status))
        {
            parts.Add($"Status: {status}");
        }

        if (progress.HasValue)
        {
            parts.Add($"{progress}%");
        }

        if (!string.IsNullOrEmpty(message))
        {
            // Truncate long messages
            var truncatedMessage = message.Length > 50 
                ? message.Substring(0, 47) + "..." 
                : message;
            parts.Add(truncatedMessage);
        }

        parts.Add($"[{elapsed.TotalSeconds:F0}s]");

        return string.Join(" | ", parts);
    }

    private static bool IsCompleted(string? status)
    {
        return !string.IsNullOrEmpty(status) && CompletedStatuses.Contains(status);
    }

    private static bool IsSuccess(string? status)
    {
        return !string.IsNullOrEmpty(status) && SuccessStatuses.Contains(status);
    }
}
