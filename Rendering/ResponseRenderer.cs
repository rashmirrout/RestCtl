using Microsoft.Extensions.Logging;
using RestCtl.Configuration;
using RestCtl.Execution;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Spectre.Console;

namespace RestCtl.Rendering;

/// <summary>
/// Orchestrates response rendering based on format and content
/// </summary>
public class ResponseRenderer : IResponseRenderer
{
    private readonly ILogger<ResponseRenderer> _logger;
    private readonly IConfigManager _configManager;
    private readonly TableRenderer _tableRenderer;
    private readonly TestResultsRenderer _testResultsRenderer;
    
    public ResponseRenderer(
        ILogger<ResponseRenderer> logger,
        IConfigManager configManager)
    {
        _logger = logger;
        _configManager = configManager;
        _tableRenderer = new TableRenderer(_configManager.Config.UseColors);
        _testResultsRenderer = new TestResultsRenderer(_configManager.Config.UseColors);
    }
    
    public void Render(string content, OutputFormat format, string? title = null, bool summary = false)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            AnsiConsole.MarkupLine("[grey]No content[/]");
            return;
        }
        
        try
        {
            switch (format)
            {
                case OutputFormat.Json:
                    RenderJson(content, pretty: false);
                    break;
                    
                case OutputFormat.JsonPretty:
                    RenderJson(content, pretty: true);
                    break;
                    
                case OutputFormat.Table:
                default:
                    RenderTable(content, title, summary);
                    break;
            }
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse response as JSON");
            // Fallback to raw output
            System.Console.WriteLine(content);
        }
    }
    
    private void RenderJson(string content, bool pretty)
    {
        try
        {
            var json = JToken.Parse(content);
            var formatted = pretty 
                ? json.ToString(Formatting.Indented) 
                : json.ToString(Formatting.None);
            
            if (_configManager.Config.UseColors && pretty)
            {
                // Syntax highlight JSON
                RenderColoredJson(formatted);
            }
            else
            {
                System.Console.WriteLine(formatted);
            }
        }
        catch
        {
            System.Console.WriteLine(content);
        }
    }
    
    private void RenderColoredJson(string json)
    {
        // Simple JSON syntax highlighting
        var lines = json.Split('\n');
        foreach (var line in lines)
        {
            try
            {
                var coloredLine = line;
                
                // First escape all literal brackets from JSON arrays/objects to prevent Spectre.Console markup issues
                // Replace [ and ] with escaped versions before applying color markup
                coloredLine = coloredLine.Replace("[", "[[").Replace("]", "]]");
                
                // Color property names (now with escaped brackets)
                coloredLine = System.Text.RegularExpressions.Regex.Replace(
                    coloredLine,
                    @"""([^""]+)"":",
                    m => $"[cyan]\"{m.Groups[1].Value}\"[/]:");
                
                // Color string values
                coloredLine = System.Text.RegularExpressions.Regex.Replace(
                    coloredLine,
                    @": ""([^""]+)""",
                    m => $": [yellow]\"{m.Groups[1].Value}\"[/]");
                
                // Color numbers (handle comma at end)
                coloredLine = System.Text.RegularExpressions.Regex.Replace(
                    coloredLine,
                    @": (\d+\.?\d*)(,?)$",
                    m => $": [green]{m.Groups[1].Value}[/]{m.Groups[2].Value}");
                
                // Color booleans and null
                coloredLine = coloredLine
                    .Replace(": true", ": [green]true[/]")
                    .Replace(": false", ": [red]false[/]")
                    .Replace(": null", ": [grey]null[/]");
                
                AnsiConsole.MarkupLine(coloredLine);
            }
            catch
            {
                // If markup fails, output the raw line
                System.Console.WriteLine(line);
            }
        }
    }
    
    private void RenderTable(string content, string? title, bool summary)
    {
        try
        {
            var json = JToken.Parse(content);
            
            // Check if this is a test results response
            if (json is JObject obj && _testResultsRenderer.IsTestResultsResponse(obj))
            {
                _testResultsRenderer.Render(obj);
                return;
            }
            
            if (TableDetector.CanRenderAsTable(json))
            {
                _tableRenderer.Render(json, title, summary);
            }
            else
            {
                // Fall back to pretty JSON for non-tabular data
                RenderJson(content, pretty: true);
            }
        }
        catch
        {
            System.Console.WriteLine(content);
        }
    }
    
    public void RenderError(string message, string? details = null)
    {
        AnsiConsole.MarkupLine($"[red]✗ Error:[/] {Markup.Escape(message)}");
        
        if (!string.IsNullOrEmpty(details))
        {
            AnsiConsole.MarkupLine($"[grey]{Markup.Escape(details)}[/]");
        }
    }
    
    public void RenderSuccess(string message)
    {
        AnsiConsole.MarkupLine($"[green]✓[/] {Markup.Escape(message)}");
    }
    
    public void RenderWarning(string message)
    {
        AnsiConsole.MarkupLine($"[yellow]⚠[/] {Markup.Escape(message)}");
    }
    
    public void RenderRequestDebugInfo(ExecutionResult result, string method, string? requestBody = null)
    {
        var useColors = _configManager.Config.UseColors;
        
        // Calculate timestamps
        var endTime = DateTime.Now;
        var startTime = endTime - result.Duration;
        
        // Format status with color
        var statusText = result.StatusCode.ToString();
        var statusDescription = GetHttpStatusDescription(result.StatusCode);
        var statusColor = result.StatusCode switch
        {
            >= 200 and < 300 => "green",
            >= 300 and < 400 => "yellow",
            >= 400 and < 500 => "red",
            >= 500 => "red bold",
            _ => "grey"
        };
        
        // Response size
        var responseSize = result.Content?.Length ?? 0;
        var sizeText = responseSize switch
        {
            0 => "0 bytes",
            < 1024 => $"{responseSize} bytes",
            < 1024 * 1024 => $"{responseSize / 1024.0:F1} KB",
            _ => $"{responseSize / (1024.0 * 1024.0):F2} MB"
        };
        
        // Build the debug output
        AnsiConsole.WriteLine();
        
        if (useColors)
        {
            AnsiConsole.MarkupLine("[dim]──────────────────────────────────────────────────[/]");
            AnsiConsole.MarkupLine("[cyan bold]REST API Request Debug Info[/]");
            AnsiConsole.MarkupLine("[dim]──────────────────────────────────────────────────[/]");
            AnsiConsole.MarkupLine($"  [grey]Method:[/]     [cyan]{Markup.Escape(method)}[/]");
            AnsiConsole.MarkupLine($"  [grey]Endpoint:[/]   [blue]{Markup.Escape(result.RequestUrl ?? "unknown")}[/]");
            AnsiConsole.MarkupLine($"  [grey]Sent:[/]       {Markup.Escape(startTime.ToString("yyyy-MM-ddTHH:mm:ss.fff"))}");
            AnsiConsole.MarkupLine($"  [grey]Received:[/]   {Markup.Escape(endTime.ToString("yyyy-MM-ddTHH:mm:ss.fff"))}");
            AnsiConsole.MarkupLine($"  [grey]Duration:[/]   [yellow]{result.Duration.TotalMilliseconds:F0}ms[/]");
            AnsiConsole.MarkupLine($"  [grey]Status:[/]     [{statusColor}]{statusText} {Markup.Escape(statusDescription)}[/]");
            AnsiConsole.MarkupLine($"  [grey]Response:[/]   {Markup.Escape(sizeText)}");
            
            // Show request body if provided (truncated for readability)
            if (!string.IsNullOrEmpty(requestBody))
            {
                var truncatedBody = requestBody.Length > 200 
                    ? requestBody.Substring(0, 200) + "..." 
                    : requestBody;
                AnsiConsole.MarkupLine($"  [grey]Body:[/]       [dim]{Markup.Escape(truncatedBody.Replace("\n", " ").Replace("\r", ""))}[/]");
            }
            
            AnsiConsole.MarkupLine("[dim]──────────────────────────────────────────────────[/]");
        }
        else
        {
            System.Console.WriteLine("──────────────────────────────────────────────────");
            System.Console.WriteLine("REST API Request Debug Info");
            System.Console.WriteLine("──────────────────────────────────────────────────");
            System.Console.WriteLine($"  Method:     {method}");
            System.Console.WriteLine($"  Endpoint:   {result.RequestUrl ?? "unknown"}");
            System.Console.WriteLine($"  Sent:       {startTime:yyyy-MM-ddTHH:mm:ss.fff}");
            System.Console.WriteLine($"  Received:   {endTime:yyyy-MM-ddTHH:mm:ss.fff}");
            System.Console.WriteLine($"  Duration:   {result.Duration.TotalMilliseconds:F0}ms");
            System.Console.WriteLine($"  Status:     {statusText} {statusDescription}");
            System.Console.WriteLine($"  Response:   {sizeText}");
            
            if (!string.IsNullOrEmpty(requestBody))
            {
                var truncatedBody = requestBody.Length > 200 
                    ? requestBody.Substring(0, 200) + "..." 
                    : requestBody;
                System.Console.WriteLine($"  Body:       {truncatedBody.Replace("\n", " ").Replace("\r", "")}");
            }
            
            System.Console.WriteLine("──────────────────────────────────────────────────");
        }
        
        AnsiConsole.WriteLine();
    }
    
    private static string GetHttpStatusDescription(int statusCode)
    {
        return statusCode switch
        {
            200 => "OK",
            201 => "Created",
            202 => "Accepted",
            204 => "No Content",
            301 => "Moved Permanently",
            302 => "Found",
            304 => "Not Modified",
            400 => "Bad Request",
            401 => "Unauthorized",
            403 => "Forbidden",
            404 => "Not Found",
            405 => "Method Not Allowed",
            408 => "Request Timeout",
            409 => "Conflict",
            422 => "Unprocessable Entity",
            429 => "Too Many Requests",
            500 => "Internal Server Error",
            501 => "Not Implemented",
            502 => "Bad Gateway",
            503 => "Service Unavailable",
            504 => "Gateway Timeout",
            _ => ""
        };
    }
}
