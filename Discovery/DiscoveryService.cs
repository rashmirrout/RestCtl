using Microsoft.Extensions.Logging;
using Microsoft.OpenApi.Models;
using Microsoft.OpenApi.Readers;
using RestCtl.Core;
using RestCtl.Discovery.Models;

namespace RestCtl.Discovery;

/// <summary>
/// Service for discovering API endpoints from OpenAPI/Swagger specifications
/// </summary>
public class DiscoveryService : IDiscoveryService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<DiscoveryService> _logger;
    private readonly DiscoveryCache _cache;
    
    public DiscoveryService(
        HttpClient httpClient,
        ILogger<DiscoveryService> logger,
        DiscoveryCache cache)
    {
        _httpClient = httpClient;
        _logger = logger;
        _cache = cache;
    }
    
    public async Task<List<ApiEndpoint>> DiscoverEndpointsAsync(
        string baseUrl,
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        baseUrl = baseUrl.TrimEnd('/');
        
        // Check cache first
        if (!forceRefresh)
        {
            var cached = _cache.Get(baseUrl);
            if (cached != null)
            {
                _logger.LogDebug("Using cached discovery for {BaseUrl}", baseUrl);
                return cached;
            }
        }
        
        var swaggerUrl = $"{baseUrl}{Constants.SwaggerEndpoint}";
        _logger.LogInformation("Fetching OpenAPI spec from {SwaggerUrl}", swaggerUrl);
        
        try
        {
            using var response = await _httpClient.GetAsync(swaggerUrl, cancellationToken);
            response.EnsureSuccessStatusCode();
            
            using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var openApiDocument = new OpenApiStreamReader().Read(stream, out var diagnostic);
            
            if (diagnostic.Errors.Any())
            {
                foreach (var error in diagnostic.Errors)
                {
                    _logger.LogWarning("OpenAPI parsing warning: {Error}", error.Message);
                }
            }
            
            var endpoints = ParseEndpoints(openApiDocument);
            _cache.Set(baseUrl, endpoints);
            
            _logger.LogInformation("Discovered {Count} endpoints from {BaseUrl}", endpoints.Count, baseUrl);
            return endpoints;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to fetch OpenAPI spec from {SwaggerUrl}", swaggerUrl);
            throw new DiscoveryException($"Failed to connect to API server at {baseUrl}", ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to parse OpenAPI spec from {SwaggerUrl}", swaggerUrl);
            throw new DiscoveryException($"Failed to parse OpenAPI specification", ex);
        }
    }
    
    public List<ApiEndpoint>? GetCachedEndpoints(string baseUrl)
    {
        return _cache.Get(baseUrl.TrimEnd('/'));
    }
    
    public void ClearCache(string? baseUrl = null)
    {
        if (baseUrl != null)
        {
            _cache.Remove(baseUrl.TrimEnd('/'));
        }
        else
        {
            _cache.Clear();
        }
    }
    
    public DateTime? GetLastDiscoveryTime(string baseUrl)
    {
        return _cache.GetTimestamp(baseUrl.TrimEnd('/'));
    }
    
    private List<ApiEndpoint> ParseEndpoints(OpenApiDocument document)
    {
        var endpoints = new List<ApiEndpoint>();
        
        foreach (var pathItem in document.Paths)
        {
            var path = pathItem.Key;
            
            foreach (var operation in pathItem.Value.Operations)
            {
                var endpoint = new ApiEndpoint
                {
                    Path = path,
                    Method = operation.Key.ToString().ToUpperInvariant(),
                    OperationId = operation.Value.OperationId,
                    Summary = operation.Value.Summary,
                    Description = operation.Value.Description,
                    Tags = operation.Value.Tags?.Select(t => t.Name).ToList() ?? new List<string>()
                };
                
                // Parse parameters
                endpoint.Parameters = ParseParameters(operation.Value.Parameters, pathItem.Value.Parameters);
                
                // Parse request body
                if (operation.Value.RequestBody != null)
                {
                    endpoint.RequestBody = ParseRequestBody(operation.Value.RequestBody);
                }
                
                // Parse x-response-path extension
                if (operation.Value.Extensions.TryGetValue(Constants.XResponsePathExtension, out var extension))
                {
                    endpoint.XResponsePath = GetExtensionStringValue(extension);
                }
                
                // Parse response info
                ParseResponseInfo(operation.Value, endpoint);
                
                endpoints.Add(endpoint);
            }
        }
        
        return endpoints;
    }
    
    private List<ApiParameter> ParseParameters(
        IList<OpenApiParameter>? operationParams,
        IList<OpenApiParameter>? pathParams)
    {
        var parameters = new List<ApiParameter>();
        
        // Combine path-level and operation-level parameters
        var allParams = new List<OpenApiParameter>();
        if (pathParams != null) allParams.AddRange(pathParams);
        if (operationParams != null) allParams.AddRange(operationParams);
        
        foreach (var param in allParams)
        {
            var apiParam = new ApiParameter
            {
                Name = param.Name,
                Location = MapParameterLocation(param.In),
                Required = param.Required,
                Description = param.Description,
                Schema = ParseSchema(param.Schema),
                DefaultValue = param.Schema?.Default?.ToString()
            };
            
            if (param.Schema?.Enum?.Any() == true)
            {
                apiParam.AllowedValues = param.Schema.Enum
                    .Select(e => e.ToString() ?? "")
                    .Where(s => !string.IsNullOrEmpty(s))
                    .ToList();
            }
            
            parameters.Add(apiParam);
        }
        
        return parameters;
    }
    
    private static Models.ParameterLocation MapParameterLocation(Microsoft.OpenApi.Models.ParameterLocation? location)
    {
        return location switch
        {
            Microsoft.OpenApi.Models.ParameterLocation.Path => Models.ParameterLocation.Path,
            Microsoft.OpenApi.Models.ParameterLocation.Query => Models.ParameterLocation.Query,
            Microsoft.OpenApi.Models.ParameterLocation.Header => Models.ParameterLocation.Header,
            Microsoft.OpenApi.Models.ParameterLocation.Cookie => Models.ParameterLocation.Cookie,
            _ => Models.ParameterLocation.Query
        };
    }
    
    private ApiRequestBody ParseRequestBody(OpenApiRequestBody requestBody)
    {
        var body = new ApiRequestBody
        {
            Required = requestBody.Required,
            Description = requestBody.Description
        };
        
        foreach (var content in requestBody.Content)
        {
            body.ContentTypes[content.Key] = ParseSchema(content.Value.Schema);
        }
        
        return body;
    }
    
    private ApiSchema ParseSchema(OpenApiSchema? schema)
    {
        if (schema == null)
        {
            return new ApiSchema { Type = "string" };
        }
        
        var apiSchema = new ApiSchema
        {
            Type = schema.Type ?? "object",
            Format = schema.Format
        };
        
        if (schema.Reference != null)
        {
            apiSchema.Reference = schema.Reference.Id;
        }
        
        if (schema.Items != null)
        {
            apiSchema.Items = ParseSchema(schema.Items);
        }
        
        if (schema.Properties?.Any() == true)
        {
            apiSchema.Properties = schema.Properties
                .ToDictionary(p => p.Key, p => ParseSchema(p.Value));
        }
        
        if (schema.Required?.Any() == true)
        {
            apiSchema.RequiredProperties = schema.Required.ToList();
        }
        
        if (schema.Enum?.Any() == true)
        {
            apiSchema.EnumValues = schema.Enum
                .Select(e => e.ToString() ?? "")
                .Where(s => !string.IsNullOrEmpty(s))
                .ToList();
        }
        
        return apiSchema;
    }
    
    private void ParseResponseInfo(OpenApiOperation operation, ApiEndpoint endpoint)
    {
        // Look for 200 or 201 response
        var successResponse = operation.Responses
            .FirstOrDefault(r => r.Key == "200" || r.Key == "201");
        
        if (successResponse.Value?.Content != null)
        {
            endpoint.ResponseContentTypes = successResponse.Value.Content.Keys.ToList();
            
            var jsonContent = successResponse.Value.Content
                .FirstOrDefault(c => c.Key.Contains("json", StringComparison.OrdinalIgnoreCase));
            
            if (jsonContent.Value?.Schema != null)
            {
                endpoint.ResponseSchema = ParseSchema(jsonContent.Value.Schema);
            }
        }
    }
    
    private static string? GetExtensionStringValue(Microsoft.OpenApi.Interfaces.IOpenApiExtension extension)
    {
        // Handle OpenAPI extension value extraction
        if (extension is Microsoft.OpenApi.Any.OpenApiString stringValue)
        {
            return stringValue.Value;
        }
        return extension?.ToString();
    }
}

/// <summary>
/// Exception thrown when API discovery fails
/// </summary>
public class DiscoveryException : Exception
{
    public DiscoveryException(string message) : base(message) { }
    public DiscoveryException(string message, Exception innerException) : base(message, innerException) { }
}
