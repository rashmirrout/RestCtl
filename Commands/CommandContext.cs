using System.Text.Json;
using RestCtl.Configuration;
using RestCtl.Discovery.Models;

namespace RestCtl.Commands;

/// <summary>
/// Execution context for a command, containing all runtime parameters and options.
/// </summary>
public class CommandContext
{
    /// <summary>
    /// The API endpoint being invoked.
    /// </summary>
    public ApiEndpoint Endpoint { get; set; } = null!;

    /// <summary>
    /// Path parameters extracted from command arguments.
    /// </summary>
    public Dictionary<string, string> PathParameters { get; set; } = new();

    /// <summary>
    /// Query parameters from command options.
    /// </summary>
    public Dictionary<string, string> QueryParameters { get; set; } = new();

    /// <summary>
    /// Header values from command options.
    /// </summary>
    public Dictionary<string, string> Headers { get; set; } = new();

    /// <summary>
    /// Request body content (for POST/PUT/PATCH).
    /// </summary>
    public string? RequestBody { get; set; }

    /// <summary>
    /// Output format override (table, json, json-pretty).
    /// </summary>
    public Configuration.OutputFormat? Format { get; set; }

    /// <summary>
    /// Whether to wait for async operations to complete.
    /// </summary>
    public bool Wait { get; set; }

    /// <summary>
    /// Custom poll interval in seconds (overrides config).
    /// </summary>
    public int? PollInterval { get; set; }

    /// <summary>
    /// Custom poll timeout in seconds (overrides config).
    /// </summary>
    public int? PollTimeout { get; set; }

    /// <summary>
    /// Base URL override.
    /// </summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// API key override.
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// Profile name to use.
    /// </summary>
    public string? Profile { get; set; }

    /// <summary>
    /// Whether to output verbose/debug information.
    /// </summary>
    public bool Verbose { get; set; }

    /// <summary>
    /// Whether to suppress all output except errors.
    /// </summary>
    public bool Quiet { get; set; }

    /// <summary>
    /// Whether to show summary view (collapse arrays to "[N items]" instead of expanding).
    /// Default is false (arrays are expanded to full tables).
    /// </summary>
    public bool Summary { get; set; }

    /// <summary>
    /// File path to read request body from.
    /// </summary>
    public string? BodyFile { get; set; }

    /// <summary>
    /// Cancellation token for the operation.
    /// </summary>
    public CancellationToken CancellationToken { get; set; }

    /// <summary>
    /// Gets the effective output format, considering defaults.
    /// </summary>
    public Configuration.OutputFormat GetEffectiveFormat(IConfigManager configManager)
    {
        if (Format.HasValue)
            return Format.Value;

        return configManager.Config.DefaultFormat;
    }

    /// <summary>
    /// Gets the effective poll interval in seconds.
    /// </summary>
    public int GetEffectivePollInterval(IConfigManager configManager)
    {
        return PollInterval ?? configManager.Config.PollIntervalSeconds;
    }

    /// <summary>
    /// Gets the effective poll timeout in seconds.
    /// </summary>
    public int GetEffectivePollTimeout(IConfigManager configManager)
    {
        return PollTimeout ?? configManager.Config.PollTimeoutSeconds;
    }

    /// <summary>
    /// Loads request body from file if BodyFile is specified.
    /// Also normalizes the body content to handle shell quoting differences.
    /// </summary>
    public async Task<string?> GetRequestBodyAsync()
    {
        string? body = null;
        
        if (!string.IsNullOrEmpty(RequestBody))
        {
            body = RequestBody;
        }
        else if (!string.IsNullOrEmpty(BodyFile))
        {
            if (!File.Exists(BodyFile))
                throw new FileNotFoundException($"Body file not found: {BodyFile}");

            body = await File.ReadAllTextAsync(BodyFile, CancellationToken);
        }

        // Normalize the body to handle shell quoting differences
        // In cmd.exe, single quotes are passed literally (not stripped like in PowerShell/bash)
        // So if user copies PowerShell example: --body '{"name": "value"}'
        // cmd.exe passes: '{"name": "value"}' (with literal single quotes)
        // We strip these surrounding single quotes to get valid JSON
        if (!string.IsNullOrEmpty(body))
        {
            body = NormalizeJsonBody(body);
            
            // Validate JSON and provide helpful error
            var validationError = ValidateJson(body);
            if (validationError != null)
            {
                throw new ArgumentException(validationError);
            }
        }

        return body;
    }

    /// <summary>
    /// Validates that the body is valid JSON and returns an error message if not.
    /// </summary>
    private static string? ValidateJson(string body)
    {
        try
        {
            JsonDocument.Parse(body);
            return null; // Valid JSON
        }
        catch (JsonException ex)
        {
            // Check for common issues
            var trimmed = body.Trim();
            if (trimmed.StartsWith('{') && !trimmed.Contains("\""))
            {
                // Looks like JavaScript object literal without quoted property names
                return "Invalid JSON: Property names must be enclosed in double quotes.\n\n" +
                       $"Your input: {body}\n\n" +
                       "JSON requires double quotes around property names AND string values:\n" +
                       "  {\"name\": \"value\", \"count\": 10, \"enabled\": true}\n\n" +
                       "Tips for different shells:\n" +
                       "  cmd.exe:     --body \"{\\\"name\\\": \\\"value\\\"}\"\n" +
                       "  PowerShell:  --body '{\"name\": \"value\"}'\n" +
                       "  Or use:      --body-file request.json";
            }
            
            return $"Invalid JSON: {ex.Message}\n\nMake sure property names and string values are enclosed in double quotes.";
        }
    }

    /// <summary>
    /// Normalizes JSON body by handling shell quoting differences.
    /// </summary>
    private static string NormalizeJsonBody(string body)
    {
        var trimmed = body.Trim();
        
        // Strip surrounding single quotes (cmd.exe literal quoting issue)
        // e.g., '{"name": "value"}' -> {"name": "value"}
        if (trimmed.StartsWith('\'') && trimmed.EndsWith('\'') && trimmed.Length >= 2)
        {
            trimmed = trimmed[1..^1];
        }
        
        // Strip surrounding double quotes if the inner content looks like JSON object/array
        // e.g., "{\"name\": \"value\"}" -> {"name": "value"} 
        // But be careful not to strip quotes from a JSON string value like "hello"
        if (trimmed.StartsWith('"') && trimmed.EndsWith('"') && trimmed.Length >= 2)
        {
            var inner = trimmed[1..^1];
            // Only strip if inner content starts with { or [ (JSON object/array)
            if (inner.TrimStart().StartsWith('{') || inner.TrimStart().StartsWith('['))
            {
                // Unescape the inner content (handle \" -> ")
                trimmed = inner.Replace("\\\"", "\"").Replace("\\\\", "\\");
            }
        }
        
        return trimmed;
    }
}
