using System.Text.RegularExpressions;
using RestCtl.Discovery.Models;

namespace RestCtl.Commands;

/// <summary>
/// Strategies for mapping API paths to CLI command names.
/// </summary>
public interface ICommandMappingStrategy
{
    /// <summary>
    /// Maps an API endpoint to command name segments.
    /// </summary>
    /// <param name="endpoint">The API endpoint</param>
    /// <returns>Array of command name segments (e.g., ["network", "adapters", "list"])</returns>
    string[] MapToCommandSegments(ApiEndpoint endpoint);

    /// <summary>
    /// Gets the command description from the endpoint.
    /// </summary>
    string GetDescription(ApiEndpoint endpoint);

    /// <summary>
    /// Determines if the endpoint should be included in the CLI.
    /// </summary>
    bool ShouldInclude(ApiEndpoint endpoint);
}

/// <summary>
/// Default strategy that maps REST paths to hierarchical commands.
/// Example: GET /api/network/adapters/{id} -> restctl network adapters get {id}
/// </summary>
public class RestToCliMappingStrategy : ICommandMappingStrategy
{
    private static readonly Regex PathParameterPattern = new(@"\{([^}]+)\}", RegexOptions.Compiled);
    private static readonly HashSet<string> IgnoredPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "api", "v1", "v2", "v3"
    };

    private static readonly Dictionary<string, string> HttpMethodToVerb = new(StringComparer.OrdinalIgnoreCase)
    {
        ["GET"] = "get",
        ["POST"] = "create",
        ["PUT"] = "update",
        ["PATCH"] = "patch",
        ["DELETE"] = "delete"
    };

    private static readonly Dictionary<string, string> PathVerbOverrides = new(StringComparer.OrdinalIgnoreCase)
    {
        ["list"] = "list",
        ["search"] = "search",
        ["find"] = "find",
        ["count"] = "count",
        ["export"] = "export",
        ["import"] = "import",
        ["start"] = "start",
        ["stop"] = "stop",
        ["restart"] = "restart",
        ["enable"] = "enable",
        ["disable"] = "disable",
        ["run"] = "run",
        ["execute"] = "execute",
        ["trigger"] = "trigger",
        ["test"] = "test",
        ["validate"] = "validate",
        ["check"] = "check"
    };

    public string[] MapToCommandSegments(ApiEndpoint endpoint)
    {
        var segments = new List<string>();
        var pathParts = endpoint.Path
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !IsIgnoredSegment(p) && !IsPathParameter(p))
            .ToList();

        // Add path segments as command hierarchy
        foreach (var part in pathParts)
        {
            var normalized = NormalizeSegment(part);
            if (!string.IsNullOrEmpty(normalized))
            {
                segments.Add(normalized);
            }
        }

        // Determine the action verb
        var verb = DetermineVerb(endpoint, pathParts);
        
        // If we have segments and the last one isn't already a verb, add the verb
        if (segments.Count > 0)
        {
            var lastSegment = segments[^1];
            
            // Don't add verb if the last segment is already a recognized verb
            if (!PathVerbOverrides.ContainsKey(lastSegment))
            {
                if (endpoint.Method.Equals("GET", StringComparison.OrdinalIgnoreCase))
                {
                    // Check if this is an action endpoint (has query parameters)
                    // Action endpoints like exec-cmd?command=... should NOT get "list" appended
                    bool hasQueryParams = endpoint.Parameters
                        .Any(p => p.Location == ParameterLocation.Query);
                    
                    if (!hasQueryParams && !endpoint.Path.Contains('{'))
                    {
                        // This is a true collection list endpoint (no query params, no path params)
                        segments.Add("list");
                    }
                    // For GET action endpoints with query params, don't add any verb
                    // The path segment itself (e.g., "exec-cmd") is the command
                }
                else
                {
                    segments.Add(verb);
                }
            }
        }
        else
        {
            segments.Add(verb);
        }

        return segments.ToArray();
    }

    public string GetDescription(ApiEndpoint endpoint)
    {
        if (!string.IsNullOrEmpty(endpoint.Description))
            return endpoint.Description;

        if (!string.IsNullOrEmpty(endpoint.Summary))
            return endpoint.Summary;

        // Generate a description from the method and path
        var resource = GetResourceName(endpoint.Path);
        
        // For GET endpoints, distinguish between collection (list) and item (get) endpoints
        if (endpoint.Method.Equals("GET", StringComparison.OrdinalIgnoreCase))
        {
            bool hasPathParams = endpoint.Path.Contains('{');
            
            if (hasPathParams)
            {
                // Item endpoint with path parameter - use "Get"
                return $"Get {resource}";
            }
            else
            {
                // Collection endpoint - use "List"
                return $"List {resource}";
            }
        }
        
        // For other HTTP methods, use standard verb mapping
        var verb = HttpMethodToVerb.GetValueOrDefault(endpoint.Method, endpoint.Method.ToLower());
        return $"{char.ToUpper(verb[0])}{verb[1..]} {resource}";
    }

    public bool ShouldInclude(ApiEndpoint endpoint)
    {
        // Skip swagger/openapi metadata endpoints
        if (endpoint.Path.Contains("swagger", StringComparison.OrdinalIgnoreCase) ||
            endpoint.Path.Contains("openapi", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Skip health check endpoints by default
        if (endpoint.Path.Equals("/health", StringComparison.OrdinalIgnoreCase) ||
            endpoint.Path.Equals("/healthz", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private static bool IsIgnoredSegment(string segment)
    {
        return IgnoredPrefixes.Contains(segment);
    }

    private static bool IsPathParameter(string segment)
    {
        return segment.StartsWith('{') && segment.EndsWith('}');
    }

    private static string NormalizeSegment(string segment)
    {
        // Convert PascalCase or camelCase to kebab-case
        var result = Regex.Replace(segment, @"([a-z])([A-Z])", "$1-$2").ToLowerInvariant();
        
        // Remove any special characters
        result = Regex.Replace(result, @"[^a-z0-9-]", "");
        
        return result;
    }

    private static string DetermineVerb(ApiEndpoint endpoint, List<string> pathParts)
    {
        // Check if the last path segment is a known verb
        if (pathParts.Count > 0)
        {
            var lastPart = pathParts[^1].ToLowerInvariant();
            if (PathVerbOverrides.TryGetValue(lastPart, out var overrideVerb))
            {
                return overrideVerb;
            }
        }

        // Check operation ID for verb hints
        if (!string.IsNullOrEmpty(endpoint.OperationId))
        {
            var opIdLower = endpoint.OperationId.ToLowerInvariant();
            foreach (var (key, verb) in PathVerbOverrides)
            {
                if (opIdLower.StartsWith(key) || opIdLower.Contains($"_{key}") || opIdLower.Contains($"-{key}"))
                {
                    return verb;
                }
            }
        }

        // Default to HTTP method mapping
        return HttpMethodToVerb.GetValueOrDefault(endpoint.Method, endpoint.Method.ToLowerInvariant());
    }

    private static string GetResourceName(string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(s => !IsIgnoredSegment(s) && !IsPathParameter(s))
            .ToList();

        if (segments.Count == 0)
            return "resource";

        // Return the last non-parameter segment as the resource name
        return NormalizeSegment(segments[^1]);
    }
}

/// <summary>
/// Represents the command tree structure built from API endpoints.
/// </summary>
public class CommandNode
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ApiEndpoint? Endpoint { get; set; }
    public Dictionary<string, CommandNode> Children { get; } = new(StringComparer.OrdinalIgnoreCase);
    public bool IsLeaf => Endpoint != null;

    public CommandNode GetOrAddChild(string name)
    {
        if (!Children.TryGetValue(name, out var child))
        {
            child = new CommandNode { Name = name };
            Children[name] = child;
        }
        return child;
    }

    public void AddEndpoint(string[] segments, ApiEndpoint endpoint, string description)
    {
        if (segments.Length == 0)
        {
            Endpoint = endpoint;
            Description = description;
            return;
        }

        var child = GetOrAddChild(segments[0]);
        child.AddEndpoint(segments[1..], endpoint, description);
    }

    public IEnumerable<(string[] Path, ApiEndpoint Endpoint)> GetAllEndpoints()
    {
        if (Endpoint != null)
        {
            yield return (new[] { Name }, Endpoint);
        }

        foreach (var child in Children.Values)
        {
            foreach (var (path, ep) in child.GetAllEndpoints())
            {
                var fullPath = string.IsNullOrEmpty(Name) 
                    ? path 
                    : new[] { Name }.Concat(path).ToArray();
                yield return (fullPath, ep);
            }
        }
    }
}

/// <summary>
/// Builds a command tree from discovered API endpoints.
/// </summary>
public class CommandTreeBuilder
{
    private readonly ICommandMappingStrategy _strategy;

    public CommandTreeBuilder(ICommandMappingStrategy? strategy = null)
    {
        _strategy = strategy ?? new RestToCliMappingStrategy();
    }

    public CommandNode BuildTree(IEnumerable<ApiEndpoint> endpoints)
    {
        var root = new CommandNode { Name = string.Empty, Description = "RestCtl - REST API Control CLI" };

        foreach (var endpoint in endpoints)
        {
            if (!_strategy.ShouldInclude(endpoint))
                continue;

            var segments = _strategy.MapToCommandSegments(endpoint);
            var description = _strategy.GetDescription(endpoint);

            root.AddEndpoint(segments, endpoint, description);
        }

        // Set descriptions for intermediate nodes
        SetIntermediateDescriptions(root);

        return root;
    }

    private static void SetIntermediateDescriptions(CommandNode node)
    {
        foreach (var child in node.Children.Values)
        {
            if (child.Description == null && child.Children.Count > 0)
            {
                child.Description = $"Commands for {child.Name}";
            }
            SetIntermediateDescriptions(child);
        }
    }
}
