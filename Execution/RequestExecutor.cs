using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Web;
using Microsoft.Extensions.Logging;
using RestCtl.Configuration;
using RestCtl.Core;
using RestCtl.Discovery.Models;

namespace RestCtl.Execution;

/// <summary>
/// Executes HTTP requests to API endpoints
/// </summary>
public class RequestExecutor : IRequestExecutor
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<RequestExecutor> _logger;
    private readonly IConfigManager _configManager;
    
    public RequestExecutor(
        HttpClient httpClient,
        ILogger<RequestExecutor> logger,
        IConfigManager configManager)
    {
        _httpClient = httpClient;
        _logger = logger;
        _configManager = configManager;
    }
    
    public async Task<ExecutionResult> ExecuteAsync(
        string baseUrl,
        ApiEndpoint endpoint,
        Dictionary<string, string> parameters,
        string? body = null,
        CancellationToken cancellationToken = default)
    {
        var result = new ExecutionResult();
        var stopwatch = Stopwatch.StartNew();
        
        try
        {
            var url = BuildUrl(baseUrl, endpoint, parameters);
            result.RequestUrl = url;
            
            _logger.LogDebug("Executing {Method} {Url}", endpoint.Method, url);
            
            var request = CreateRequest(endpoint.Method, url, body);
            AddHeaders(request, parameters);
            
            var response = await _httpClient.SendAsync(request, cancellationToken);
            
            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;
            result.StatusCode = (int)response.StatusCode;
            result.Success = response.IsSuccessStatusCode;
            
            // Capture response headers
            foreach (var header in response.Headers)
            {
                result.Headers[header.Key] = string.Join(", ", header.Value);
            }
            
            result.Content = await response.Content.ReadAsStringAsync(cancellationToken);
            
            if (!response.IsSuccessStatusCode)
            {
                result.ErrorMessage = $"HTTP {result.StatusCode}: {response.ReasonPhrase}";
                _logger.LogWarning("Request failed: {StatusCode} {Reason}", 
                    result.StatusCode, response.ReasonPhrase);
            }
            
            _logger.LogDebug("Request completed in {Duration}ms", stopwatch.ElapsedMilliseconds);
        }
        catch (HttpRequestException ex)
        {
            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;
            result.Success = false;
            result.ErrorMessage = $"Connection error: {ex.Message}";
            _logger.LogError(ex, "HTTP request failed");
        }
        catch (TaskCanceledException ex) when (ex.CancellationToken == cancellationToken)
        {
            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;
            result.Success = false;
            result.ErrorMessage = "Request was cancelled";
            _logger.LogWarning("Request cancelled");
        }
        catch (TaskCanceledException)
        {
            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;
            result.Success = false;
            result.ErrorMessage = "Request timed out";
            _logger.LogWarning("Request timed out");
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;
            result.Success = false;
            result.ErrorMessage = $"Unexpected error: {ex.Message}";
            _logger.LogError(ex, "Unexpected error during request");
        }
        
        return result;
    }
    
    private string BuildUrl(string baseUrl, ApiEndpoint endpoint, Dictionary<string, string> parameters)
    {
        var path = endpoint.Path;
        
        // Replace path parameters
        foreach (var param in endpoint.Parameters.Where(p => p.Location == ParameterLocation.Path))
        {
            if (parameters.TryGetValue(param.Name, out var value))
            {
                path = path.Replace($"{{{param.Name}}}", Uri.EscapeDataString(value));
            }
        }
        
        // Build query string
        var queryParams = new List<string>();
        foreach (var param in endpoint.Parameters.Where(p => p.Location == ParameterLocation.Query))
        {
            if (parameters.TryGetValue(param.Name, out var value))
            {
                queryParams.Add($"{Uri.EscapeDataString(param.Name)}={Uri.EscapeDataString(value)}");
            }
        }
        
        // Also add any extra parameters that might be query params
        foreach (var kvp in parameters)
        {
            var isKnownParam = endpoint.Parameters.Any(p => 
                p.Name.Equals(kvp.Key, StringComparison.OrdinalIgnoreCase));
            
            if (!isKnownParam && !path.Contains($"{{{kvp.Key}}}"))
            {
                queryParams.Add($"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}");
            }
        }
        
        var url = $"{baseUrl.TrimEnd('/')}{path}";
        if (queryParams.Any())
        {
            url += "?" + string.Join("&", queryParams);
        }
        
        return url;
    }
    
    private HttpRequestMessage CreateRequest(string method, string url, string? body)
    {
        var httpMethod = method.ToUpperInvariant() switch
        {
            Constants.HttpMethods.Get => HttpMethod.Get,
            Constants.HttpMethods.Post => HttpMethod.Post,
            Constants.HttpMethods.Put => HttpMethod.Put,
            Constants.HttpMethods.Delete => HttpMethod.Delete,
            Constants.HttpMethods.Patch => HttpMethod.Patch,
            _ => HttpMethod.Get
        };
        
        var request = new HttpRequestMessage(httpMethod, url);
        
        // For POST/PUT/PATCH, always set Content-Type header
        // If body is provided, use it; otherwise send empty JSON object
        if (httpMethod == HttpMethod.Post || httpMethod == HttpMethod.Put || httpMethod == HttpMethod.Patch)
        {
            var effectiveBody = !string.IsNullOrEmpty(body) ? body : "{}";
            request.Content = new StringContent(effectiveBody, Encoding.UTF8, "application/json");
        }
        
        return request;
    }
    
    private void AddHeaders(HttpRequestMessage request, Dictionary<string, string> parameters)
    {
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        
        // Add API key if configured
        var apiKey = _configManager.GetEffectiveApiKey();
        if (!string.IsNullOrEmpty(apiKey))
        {
            request.Headers.Add("X-API-Key", apiKey);
        }
        
        // Add any header parameters from the endpoint
        foreach (var kvp in parameters.Where(p => p.Key.StartsWith("header:", StringComparison.OrdinalIgnoreCase)))
        {
            var headerName = kvp.Key.Substring("header:".Length);
            request.Headers.TryAddWithoutValidation(headerName, kvp.Value);
        }
    }
    
    /// <summary>
    /// Executes a raw HTTP request to the specified URL
    /// </summary>
    public async Task<ExecutionResult> ExecuteRawAsync(
        string fullUrl,
        string method,
        string? body = null,
        Dictionary<string, string>? headers = null,
        CancellationToken cancellationToken = default)
    {
        var result = new ExecutionResult();
        var stopwatch = Stopwatch.StartNew();
        
        try
        {
            result.RequestUrl = fullUrl;
            
            _logger.LogDebug("Executing raw {Method} {Url}", method, fullUrl);
            
            var request = CreateRequest(method, fullUrl, body);
            
            // Add standard headers
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            
            // Add API key if configured
            var apiKey = _configManager.GetEffectiveApiKey();
            if (!string.IsNullOrEmpty(apiKey))
            {
                request.Headers.Add("X-API-Key", apiKey);
            }
            
            // Add custom headers
            if (headers != null)
            {
                foreach (var header in headers)
                {
                    request.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }
            }
            
            var response = await _httpClient.SendAsync(request, cancellationToken);
            
            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;
            result.StatusCode = (int)response.StatusCode;
            result.Success = response.IsSuccessStatusCode;
            
            // Capture response headers
            foreach (var header in response.Headers)
            {
                result.Headers[header.Key] = string.Join(", ", header.Value);
            }
            
            result.Content = await response.Content.ReadAsStringAsync(cancellationToken);
            
            if (!response.IsSuccessStatusCode)
            {
                result.ErrorMessage = $"HTTP {result.StatusCode}: {response.ReasonPhrase}";
                _logger.LogWarning("Raw request failed: {StatusCode} {Reason}", 
                    result.StatusCode, response.ReasonPhrase);
            }
            
            _logger.LogDebug("Raw request completed in {Duration}ms", stopwatch.ElapsedMilliseconds);
        }
        catch (HttpRequestException ex)
        {
            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;
            result.Success = false;
            result.ErrorMessage = $"Connection error: {ex.Message}";
            _logger.LogError(ex, "Raw HTTP request failed");
        }
        catch (TaskCanceledException ex) when (ex.CancellationToken == cancellationToken)
        {
            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;
            result.Success = false;
            result.ErrorMessage = "Request was cancelled";
            _logger.LogWarning("Raw request cancelled");
        }
        catch (TaskCanceledException)
        {
            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;
            result.Success = false;
            result.ErrorMessage = "Request timed out";
            _logger.LogWarning("Raw request timed out");
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;
            result.Success = false;
            result.ErrorMessage = $"Unexpected error: {ex.Message}";
            _logger.LogError(ex, "Unexpected error during raw request");
        }
        
        return result;
    }
}
