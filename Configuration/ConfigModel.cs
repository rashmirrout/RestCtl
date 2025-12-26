namespace RestCtl.Configuration;

/// <summary>
/// Configuration model for RestCtl settings
/// </summary>
public class ConfigModel
{
    /// <summary>
    /// Default base URL for the API server
    /// </summary>
    public string? BaseUrl { get; set; }
    
    /// <summary>
    /// API key for authentication (if required)
    /// </summary>
    public string? ApiKey { get; set; }
    
    /// <summary>
    /// Default output format (table or json)
    /// </summary>
    public OutputFormat DefaultFormat { get; set; } = OutputFormat.Table;
    
    /// <summary>
    /// Whether to use colors in output
    /// </summary>
    public bool UseColors { get; set; } = true;
    
    /// <summary>
    /// Default poll interval in seconds for async operations
    /// </summary>
    public int PollIntervalSeconds { get; set; } = 2;
    
    /// <summary>
    /// Default poll timeout in seconds for async operations
    /// </summary>
    public int PollTimeoutSeconds { get; set; } = 60;
    
    /// <summary>
    /// HTTP request timeout in seconds
    /// </summary>
    public int RequestTimeoutSeconds { get; set; } = 30;
    
    /// <summary>
    /// Whether to show verbose/debug output
    /// </summary>
    public bool Verbose { get; set; } = false;
    
    /// <summary>
    /// Discovery cache expiry in hours
    /// </summary>
    public int CacheExpiryHours { get; set; } = 1;
    
    /// <summary>
    /// Named server profiles for quick switching
    /// </summary>
    public Dictionary<string, ServerProfile> Profiles { get; set; } = new();
    
    /// <summary>
    /// Currently active profile name
    /// </summary>
    public string? ActiveProfile { get; set; }
}

/// <summary>
/// Output format options
/// </summary>
public enum OutputFormat
{
    Table,
    Json,
    JsonPretty
}

/// <summary>
/// Server profile for storing connection settings
/// </summary>
public class ServerProfile
{
    /// <summary>
    /// Profile name
    /// </summary>
    public string Name { get; set; } = "";
    
    /// <summary>
    /// Base URL for this profile
    /// </summary>
    public string BaseUrl { get; set; } = "";
    
    /// <summary>
    /// API key for this profile
    /// </summary>
    public string? ApiKey { get; set; }
    
    /// <summary>
    /// Description of this profile
    /// </summary>
    public string? Description { get; set; }
}
