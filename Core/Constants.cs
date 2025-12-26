namespace RestCtl.Core;

/// <summary>
/// Application-wide constants for RestCtl
/// </summary>
public static class Constants
{
    /// <summary>
    /// Application name
    /// </summary>
    public const string AppName = "restctl";
    
    /// <summary>
    /// Application version
    /// </summary>
    public const string Version = "1.0.0";
    
    /// <summary>
    /// Default configuration directory name
    /// </summary>
    public const string ConfigDirectoryName = ".restctl";
    
    /// <summary>
    /// Configuration file name
    /// </summary>
    public const string ConfigFileName = "config.json";
    
    /// <summary>
    /// Discovery cache file name
    /// </summary>
    public const string CacheFileName = "discovery-cache.json";
    
    /// <summary>
    /// Swagger/OpenAPI endpoint path
    /// </summary>
    public const string SwaggerEndpoint = "/swagger/v1/swagger.json";
    
    /// <summary>
    /// OpenAPI extension for async response path
    /// </summary>
    public const string XResponsePathExtension = "x-response-path";
    
    /// <summary>
    /// Default polling interval in seconds for async operations
    /// </summary>
    public const int DefaultPollIntervalSeconds = 2;
    
    /// <summary>
    /// Default polling timeout in seconds for async operations
    /// </summary>
    public const int DefaultPollTimeoutSeconds = 60;
    
    /// <summary>
    /// Spinner animation refresh rate in milliseconds
    /// </summary>
    public const int SpinnerRefreshMs = 100;
    
    /// <summary>
    /// Spinner animation frames
    /// </summary>
    public static readonly string[] SpinnerFrames = { "|", "/", "-", "\\" };
    
    /// <summary>
    /// Result status values for coloring
    /// </summary>
    public static class ResultStatus
    {
        public const string Pass = "PASS";
        public const string Fail = "FAIL";
        public const string Warn = "WARN";
        public const string Warning = "WARNING";
        public const string Success = "SUCCESS";
        public const string Error = "ERROR";
    }
    
    /// <summary>
    /// HTTP methods
    /// </summary>
    public static class HttpMethods
    {
        public const string Get = "GET";
        public const string Post = "POST";
        public const string Put = "PUT";
        public const string Delete = "DELETE";
        public const string Patch = "PATCH";
    }
    
    /// <summary>
    /// Environment variable names
    /// </summary>
    public static class EnvVars
    {
        public const string BaseUrl = "RESTCTL_BASE_URL";
        public const string ApiKey = "RESTCTL_API_KEY";
        public const string Debug = "RESTCTL_DEBUG";
    }
}
