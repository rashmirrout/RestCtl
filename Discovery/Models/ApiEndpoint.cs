namespace RestCtl.Discovery.Models;

/// <summary>
/// Represents an API endpoint discovered from OpenAPI specification
/// </summary>
public class ApiEndpoint
{
    /// <summary>
    /// The URL path of the endpoint (e.g., "/api/diag/run")
    /// </summary>
    public string Path { get; set; } = "";
    
    /// <summary>
    /// HTTP method (GET, POST, PUT, DELETE, PATCH)
    /// </summary>
    public string Method { get; set; } = "";
    
    /// <summary>
    /// Operation ID from OpenAPI spec
    /// </summary>
    public string? OperationId { get; set; }
    
    /// <summary>
    /// Summary description of the endpoint
    /// </summary>
    public string? Summary { get; set; }
    
    /// <summary>
    /// Detailed description of the endpoint
    /// </summary>
    public string? Description { get; set; }
    
    /// <summary>
    /// Parameters for this endpoint (path, query, header)
    /// </summary>
    public List<ApiParameter> Parameters { get; set; } = new();
    
    /// <summary>
    /// Request body specification if applicable
    /// </summary>
    public ApiRequestBody? RequestBody { get; set; }
    
    /// <summary>
    /// Tags/categories for this endpoint
    /// </summary>
    public List<string> Tags { get; set; } = new();
    
    /// <summary>
    /// x-response-path extension value for async polling
    /// </summary>
    public string? XResponsePath { get; set; }
    
    /// <summary>
    /// Whether this endpoint supports async operations (has x-response-path)
    /// </summary>
    public bool IsAsync => !string.IsNullOrEmpty(XResponsePath);
    
    /// <summary>
    /// Response content types supported
    /// </summary>
    public List<string> ResponseContentTypes { get; set; } = new();
    
    /// <summary>
    /// Expected response schema (simplified)
    /// </summary>
    public ApiSchema? ResponseSchema { get; set; }
}

/// <summary>
/// Represents a parameter for an API endpoint
/// </summary>
public class ApiParameter
{
    /// <summary>
    /// Parameter name
    /// </summary>
    public string Name { get; set; } = "";
    
    /// <summary>
    /// Where the parameter is located (path, query, header)
    /// </summary>
    public ParameterLocation Location { get; set; }
    
    /// <summary>
    /// Whether the parameter is required
    /// </summary>
    public bool Required { get; set; }
    
    /// <summary>
    /// Description of the parameter
    /// </summary>
    public string? Description { get; set; }
    
    /// <summary>
    /// Parameter schema/type information
    /// </summary>
    public ApiSchema? Schema { get; set; }
    
    /// <summary>
    /// Default value if any
    /// </summary>
    public object? DefaultValue { get; set; }
    
    /// <summary>
    /// Allowed values (enum)
    /// </summary>
    public List<string>? AllowedValues { get; set; }
}

/// <summary>
/// Parameter location types
/// </summary>
public enum ParameterLocation
{
    Path,
    Query,
    Header,
    Cookie
}

/// <summary>
/// Represents a request body specification
/// </summary>
public class ApiRequestBody
{
    /// <summary>
    /// Whether request body is required
    /// </summary>
    public bool Required { get; set; }
    
    /// <summary>
    /// Description of the request body
    /// </summary>
    public string? Description { get; set; }
    
    /// <summary>
    /// Content types supported (e.g., application/json)
    /// </summary>
    public Dictionary<string, ApiSchema> ContentTypes { get; set; } = new();
}

/// <summary>
/// Simplified schema representation
/// </summary>
public class ApiSchema
{
    /// <summary>
    /// Schema type (string, integer, boolean, array, object)
    /// </summary>
    public string Type { get; set; } = "string";
    
    /// <summary>
    /// Format hint (e.g., date-time, uuid)
    /// </summary>
    public string? Format { get; set; }
    
    /// <summary>
    /// For arrays, the item schema
    /// </summary>
    public ApiSchema? Items { get; set; }
    
    /// <summary>
    /// For objects, the property schemas
    /// </summary>
    public Dictionary<string, ApiSchema>? Properties { get; set; }
    
    /// <summary>
    /// Required properties for objects
    /// </summary>
    public List<string>? RequiredProperties { get; set; }
    
    /// <summary>
    /// Enum values if applicable
    /// </summary>
    public List<string>? EnumValues { get; set; }
    
    /// <summary>
    /// Reference to another schema
    /// </summary>
    public string? Reference { get; set; }
}
