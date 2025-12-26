using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Invocation;
using System.CommandLine.Parsing;
using RestCtl.Configuration;
using RestCtl.Discovery;
using RestCtl.Discovery.Models;
using RestCtl.Execution;
using RestCtl.Rendering;

namespace RestCtl.Commands;

/// <summary>
/// Builds System.CommandLine commands dynamically from discovered API endpoints.
/// </summary>
public class CommandBuilder
{
    private readonly IDiscoveryService _discoveryService;
    private readonly IRequestExecutor _requestExecutor;
    private readonly IAsyncTaskHandler _asyncHandler;
    private readonly IResponseRenderer _renderer;
    private readonly IConfigManager _configManager;
    private readonly ICommandMappingStrategy _mappingStrategy;

    // Global options shared across all commands
    private readonly Option<string?> _baseUrlOption;
    private readonly Option<string?> _apiKeyOption;
    private readonly Option<string?> _profileOption;
    private readonly Option<string?> _formatOption;
    private readonly Option<bool> _verboseOption;
    private readonly Option<bool> _quietOption;
    private readonly Option<bool> _summaryOption;

    public CommandBuilder(
        IDiscoveryService discoveryService,
        IRequestExecutor requestExecutor,
        IAsyncTaskHandler asyncHandler,
        IResponseRenderer renderer,
        IConfigManager configManager,
        ICommandMappingStrategy? mappingStrategy = null)
    {
        _discoveryService = discoveryService ?? throw new ArgumentNullException(nameof(discoveryService));
        _requestExecutor = requestExecutor ?? throw new ArgumentNullException(nameof(requestExecutor));
        _asyncHandler = asyncHandler ?? throw new ArgumentNullException(nameof(asyncHandler));
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        _configManager = configManager ?? throw new ArgumentNullException(nameof(configManager));
        _mappingStrategy = mappingStrategy ?? new RestToCliMappingStrategy();

        // Initialize global options
        _baseUrlOption = new Option<string?>(
            aliases: new[] { "--base-url", "-u" },
            description: "Base URL of the API server");

        _apiKeyOption = new Option<string?>(
            aliases: new[] { "--api-key", "-k" },
            description: "API key for authentication");

        _profileOption = new Option<string?>(
            aliases: new[] { "--profile", "-p" },
            description: "Configuration profile to use");

        _formatOption = new Option<string?>(
            aliases: new[] { "--format", "-f" },
            description: "Output format: table, json, or json-pretty")
            .FromAmong("table", "json", "json-pretty");

        _verboseOption = new Option<bool>(
            aliases: new[] { "--verbose", "-v" },
            description: "Enable verbose output");

        _quietOption = new Option<bool>(
            aliases: new[] { "--quiet", "-q" },
            description: "Suppress all output except errors");

        _summaryOption = new Option<bool>(
            aliases: new[] { "--summary", "-s" },
            description: "Show summary view (collapse arrays to \"[N items]\" instead of expanding to tables)");
    }

    /// <summary>
    /// Builds the root command with all discovered API endpoints as subcommands.
    /// </summary>
    public async Task<RootCommand> BuildRootCommandAsync(string? baseUrl = null, CancellationToken cancellationToken = default)
    {
        var rootCommand = new RootCommand("RestCtl - REST API Control Command Line Tool");

        // Add global options
        rootCommand.AddGlobalOption(_baseUrlOption);
        rootCommand.AddGlobalOption(_apiKeyOption);
        rootCommand.AddGlobalOption(_profileOption);
        rootCommand.AddGlobalOption(_formatOption);
        rootCommand.AddGlobalOption(_verboseOption);
        rootCommand.AddGlobalOption(_quietOption);
        rootCommand.AddGlobalOption(_summaryOption);

        // Add built-in commands
        rootCommand.AddCommand(BuildConfigCommand());
        rootCommand.AddCommand(BuildDiscoverCommand());
        rootCommand.AddCommand(BuildRawCommand());

        // Discover and add API commands
        var effectiveBaseUrl = baseUrl ?? _configManager.GetEffectiveBaseUrl();
        if (!string.IsNullOrEmpty(effectiveBaseUrl))
        {
            try
            {
                var endpoints = await _discoveryService.DiscoverEndpointsAsync(effectiveBaseUrl, false, cancellationToken);
                var treeBuilder = new CommandTreeBuilder(_mappingStrategy);
                var commandTree = treeBuilder.BuildTree(endpoints);

                foreach (var child in commandTree.Children.Values)
                {
                    var command = BuildCommandFromNode(child);
                    rootCommand.AddCommand(command);
                }
            }
            catch (Exception ex)
            {
                // If discovery fails, still return root with built-in commands
                System.Console.Error.WriteLine($"Warning: Failed to discover API endpoints: {ex.Message}");
                System.Console.Error.WriteLine("Run 'restctl discover' to refresh the API schema.");
            }
        }

        return rootCommand;
    }

    private Command BuildCommandFromNode(CommandNode node)
    {
        var command = new Command(node.Name, node.Description);

        // If this is a leaf node with an endpoint, add the handler
        if (node.IsLeaf && node.Endpoint != null)
        {
            AddEndpointHandler(command, node.Endpoint);
        }

        // Add child commands recursively
        foreach (var child in node.Children.Values)
        {
            command.AddCommand(BuildCommandFromNode(child));
        }

        return command;
    }

    private void AddEndpointHandler(Command command, ApiEndpoint endpoint)
    {
        // Add custom help builder to show request body schema at the BOTTOM (after Options)
        // This keeps the command description clean for parent command listings
        if (endpoint.RequestBody != null)
        {
            AddRequestBodyHelpFooter(command, endpoint);
        }

        // Add path parameters as arguments
        foreach (var param in endpoint.Parameters.Where(p => p.Location == ParameterLocation.Path))
        {
            var argument = new Argument<string>(param.Name, param.Description ?? $"The {param.Name}");
            if (!param.Required && param.DefaultValue != null)
            {
                argument.SetDefaultValue(param.DefaultValue);
            }
            command.AddArgument(argument);
        }

        // Add query parameters as options
        foreach (var param in endpoint.Parameters.Where(p => p.Location == ParameterLocation.Query))
        {
            var option = CreateOptionFromParameter(param);
            command.AddOption(option);
        }

        // Add header parameters as options
        foreach (var param in endpoint.Parameters.Where(p => p.Location == ParameterLocation.Header))
        {
            var option = CreateOptionFromParameter(param, $"--header-{param.Name.ToLowerInvariant()}");
            command.AddOption(option);
        }

        // Add body options for POST/PUT/PATCH
        if (endpoint.RequestBody != null)
        {
            var bodyOption = new Option<string?>(
                aliases: new[] { "--body", "-b" },
                description: "Request body as JSON string");
            command.AddOption(bodyOption);

            var bodyFileOption = new Option<string?>(
                aliases: new[] { "--body-file", "-B" },
                description: "Path to file containing request body");
            command.AddOption(bodyFileOption);
        }

        // Add --wait option for async endpoints
        if (endpoint.IsAsync)
        {
            var waitOption = new Option<bool>(
                aliases: new[] { "--wait", "-w" },
                description: "Wait for async operation to complete");
            command.AddOption(waitOption);

            var pollIntervalOption = new Option<int?>(
                aliases: new[] { "--poll-interval" },
                description: "Polling interval in seconds (default: 2)");
            command.AddOption(pollIntervalOption);

            var pollTimeoutOption = new Option<int?>(
                aliases: new[] { "--poll-timeout" },
                description: "Polling timeout in seconds (default: 60)");
            command.AddOption(pollTimeoutOption);
        }

        // Set the handler
        command.SetHandler(async (InvocationContext context) =>
        {
            await ExecuteEndpointAsync(context, endpoint);
        });
    }

    private static Option CreateOptionFromParameter(ApiParameter param, string? aliasOverride = null)
    {
        var aliases = aliasOverride != null
            ? new[] { aliasOverride }
            : new[] { $"--{param.Name.ToLowerInvariant().Replace("_", "-")}" };

        var paramType = param.Schema?.Type;
        Option option = paramType?.ToLowerInvariant() switch
        {
            "integer" or "int" or "int32" or "int64" => new Option<int?>(aliases, param.Description),
            "boolean" or "bool" => new Option<bool>(aliases, param.Description),
            "number" or "double" or "float" => new Option<double?>(aliases, param.Description),
            "array" => new Option<string[]?>(aliases, param.Description),
            _ => new Option<string?>(aliases, param.Description)
            {
                Arity = ArgumentArity.ExactlyOne // Ensures string options properly handle quoted values with spaces
            }
        };

        if (param.Required)
        {
            option.IsRequired = true;
        }

        return option;
    }

    private async Task ExecuteEndpointAsync(InvocationContext context, ApiEndpoint endpoint)
    {
        var parseResult = context.ParseResult;
        var cancellationToken = context.GetCancellationToken();

        // Build command context
        var cmdContext = new CommandContext
        {
            Endpoint = endpoint,
            CancellationToken = cancellationToken,
            BaseUrl = parseResult.GetValueForOption(_baseUrlOption),
            ApiKey = parseResult.GetValueForOption(_apiKeyOption),
            Profile = parseResult.GetValueForOption(_profileOption),
            Verbose = parseResult.GetValueForOption(_verboseOption),
            Quiet = parseResult.GetValueForOption(_quietOption),
            Summary = parseResult.GetValueForOption(_summaryOption)
        };

        // Parse format option
        var formatStr = parseResult.GetValueForOption(_formatOption);
        if (!string.IsNullOrEmpty(formatStr))
        {
            cmdContext.Format = formatStr.ToLowerInvariant() switch
            {
                "json" => OutputFormat.Json,
                "json-pretty" => OutputFormat.JsonPretty,
                _ => OutputFormat.Table
            };
        }

        // Extract path parameters from arguments
        foreach (var param in endpoint.Parameters.Where(p => p.Location == ParameterLocation.Path))
        {
            var argument = context.ParseResult.CommandResult.Command.Arguments
                .FirstOrDefault(a => a.Name == param.Name);
            if (argument != null)
            {
                var value = parseResult.GetValueForArgument(argument as Argument<string>);
                if (value != null)
                {
                    cmdContext.PathParameters[param.Name] = value;
                }
            }
        }

        // Extract query parameters from options
        foreach (var param in endpoint.Parameters.Where(p => p.Location == ParameterLocation.Query))
        {
            var optionName = $"--{param.Name.ToLowerInvariant().Replace("_", "-")}";
            var option = context.ParseResult.CommandResult.Command.Options
                .FirstOrDefault(o => o.Aliases.Contains(optionName));
            if (option != null)
            {
                var value = GetOptionValue(parseResult, option, param.Schema?.Type);
                if (value != null)
                {
                    cmdContext.QueryParameters[param.Name] = value;
                }
            }
        }

        // Extract header parameters
        foreach (var param in endpoint.Parameters.Where(p => p.Location == ParameterLocation.Header))
        {
            var optionName = $"--header-{param.Name.ToLowerInvariant()}";
            var option = context.ParseResult.CommandResult.Command.Options
                .FirstOrDefault(o => o.Aliases.Contains(optionName));
            if (option != null)
            {
                var value = GetOptionValue(parseResult, option, param.Schema?.Type);
                if (value != null)
                {
                    cmdContext.Headers[param.Name] = value;
                }
            }
        }

        // Handle request body
        if (endpoint.RequestBody != null)
        {
            var bodyOption = context.ParseResult.CommandResult.Command.Options
                .FirstOrDefault(o => o.Aliases.Contains("--body"));
            var bodyFileOption = context.ParseResult.CommandResult.Command.Options
                .FirstOrDefault(o => o.Aliases.Contains("--body-file"));

            if (bodyOption != null)
            {
                cmdContext.RequestBody = parseResult.GetValueForOption(bodyOption as Option<string?>);
            }
            if (bodyFileOption != null)
            {
                cmdContext.BodyFile = parseResult.GetValueForOption(bodyFileOption as Option<string?>);
            }

            // Validate required body
            var hasBody = !string.IsNullOrEmpty(cmdContext.RequestBody) || !string.IsNullOrEmpty(cmdContext.BodyFile);
            if (endpoint.RequestBody.Required && !hasBody)
            {
                var errorMessage = BuildMissingBodyErrorMessage(endpoint);
                if (!cmdContext.Quiet)
                {
                    _renderer.RenderError(errorMessage);
                }
                context.ExitCode = 1;
                return;
            }
        }

        // Handle async options
        if (endpoint.IsAsync)
        {
            var waitOption = context.ParseResult.CommandResult.Command.Options
                .FirstOrDefault(o => o.Aliases.Contains("--wait"));
            var pollIntervalOption = context.ParseResult.CommandResult.Command.Options
                .FirstOrDefault(o => o.Aliases.Contains("--poll-interval"));
            var pollTimeoutOption = context.ParseResult.CommandResult.Command.Options
                .FirstOrDefault(o => o.Aliases.Contains("--poll-timeout"));

            if (waitOption != null)
            {
                cmdContext.Wait = parseResult.GetValueForOption(waitOption as Option<bool>);
            }
            if (pollIntervalOption != null)
            {
                cmdContext.PollInterval = parseResult.GetValueForOption(pollIntervalOption as Option<int?>);
            }
            if (pollTimeoutOption != null)
            {
                cmdContext.PollTimeout = parseResult.GetValueForOption(pollTimeoutOption as Option<int?>);
            }
        }

        // Apply profile if specified
        if (!string.IsNullOrEmpty(cmdContext.Profile))
        {
            _configManager.SetActiveProfile(cmdContext.Profile);
        }

        // Execute the request
        try
        {
            var body = await cmdContext.GetRequestBodyAsync();
            var effectiveBaseUrl = cmdContext.BaseUrl ?? _configManager.GetEffectiveBaseUrl();
            if (string.IsNullOrEmpty(effectiveBaseUrl))
            {
                throw new InvalidOperationException("Base URL is not configured. Use --base-url or 'restctl config set base-url <url>'");
            }
            
            // Build parameters dictionary
            var parameters = new Dictionary<string, string>();
            foreach (var kvp in cmdContext.PathParameters)
            {
                parameters[kvp.Key] = kvp.Value;
            }
            foreach (var kvp in cmdContext.QueryParameters)
            {
                parameters[kvp.Key] = kvp.Value;
            }
            foreach (var kvp in cmdContext.Headers)
            {
                parameters[$"header:{kvp.Key}"] = kvp.Value;
            }
            
            var result = await _requestExecutor.ExecuteAsync(effectiveBaseUrl, endpoint, parameters, body, cancellationToken);

            // Show verbose REST API debug info if requested
            if (cmdContext.Verbose)
            {
                _renderer.RenderRequestDebugInfo(result, endpoint.Method, body);
            }

            // Handle async waiting
            if (cmdContext.Wait && endpoint.IsAsync && result.Success)
            {
                result = await _asyncHandler.WaitForCompletionAsync(result, endpoint, cmdContext, cancellationToken);
            }

            // Render the response
            if (!cmdContext.Quiet)
            {
                var format = cmdContext.GetEffectiveFormat(_configManager);

                if (result.Success)
                {
                    _renderer.Render(result.Content ?? "", format, null, cmdContext.Summary);
                }
                else
                {
                    _renderer.RenderError(result.ErrorMessage ?? "Request failed", result.Content);
                    context.ExitCode = 1;
                }
            }

            if (!result.Success)
            {
                context.ExitCode = 1;
            }
        }
        catch (Exception ex)
        {
            if (!cmdContext.Quiet)
            {
                _renderer.RenderError(ex.Message);
            }
            context.ExitCode = 1;
        }
    }

    /// <summary>
    /// Stores endpoint metadata for commands that have request bodies.
    /// Used by the custom help builder to add request body info at the bottom.
    /// </summary>
    private static readonly Dictionary<Command, ApiEndpoint> _commandEndpoints = new();

    /// <summary>
    /// Adds a custom help footer to display request body schema at the bottom of help output.
    /// This keeps the command description clean for parent command listings while showing
    /// detailed request body information when viewing the leaf command's help directly.
    /// </summary>
    private static void AddRequestBodyHelpFooter(Command command, ApiEndpoint endpoint)
    {
        // Store the endpoint for this command so we can access it when customizing help
        _commandEndpoints[command] = endpoint;
    }

    /// <summary>
    /// Writes request body help section to the output.
    /// This is a HelpSectionDelegate that can be added to the help layout.
    /// </summary>
    public static void WriteRequestBodyHelpSection(HelpContext context)
    {
        // Check if this command has an associated endpoint with request body
        if (_commandEndpoints.TryGetValue(context.Command, out var endpoint) && endpoint.RequestBody != null)
        {
            // Add request body info at the bottom
            var helpText = BuildRequestBodyHelpText(endpoint);
            if (!string.IsNullOrEmpty(helpText))
            {
                context.Output.WriteLine(helpText);
            }
        }
    }

    /// <summary>
    /// Builds the request body help text for display as a footer in help output.
    /// </summary>
    private static string BuildRequestBodyHelpText(ApiEndpoint endpoint)
    {
        var sb = new System.Text.StringBuilder();

        if (endpoint.RequestBody == null)
        {
            return string.Empty;
        }

        // Get the schema from the request body
        ApiSchema? schema = null;
        if (endpoint.RequestBody.ContentTypes.TryGetValue("application/json", out var jsonSchema))
        {
            schema = jsonSchema;
        }
        else if (endpoint.RequestBody.ContentTypes.Count > 0)
        {
            schema = endpoint.RequestBody.ContentTypes.Values.First();
        }

        if (schema != null)
        {
            sb.AppendLine();
            sb.AppendLine("Request Body" + (endpoint.RequestBody.Required ? " (required):" : " (optional):"));
            
            var properties = schema.Properties ?? new Dictionary<string, ApiSchema>();
            var requiredProps = schema.RequiredProperties ?? new List<string>();
            
            if (properties.Count > 0)
            {
                foreach (var prop in properties)
                {
                    var required = requiredProps.Contains(prop.Key) ? "*" : "";
                    var typeStr = prop.Value.Type ?? "string";
                    var enumValues = prop.Value.EnumValues ?? new List<string>();
                    var enumStr = enumValues.Count > 0 ? $" [{string.Join("|", enumValues)}]" : "";
                    sb.AppendLine($"  {prop.Key}{required}: {typeStr}{enumStr}");
                }
                
                if (requiredProps.Count > 0)
                {
                    sb.AppendLine("  (* = required field)");
                }
            }
            else if (!string.IsNullOrEmpty(schema.Type))
            {
                sb.AppendLine($"  Type: {schema.Type}");
            }

            // Add examples
            var exampleJson = GenerateExampleJson(schema);
            var escapedJson = exampleJson.Replace("\"", "\\\"");
            sb.AppendLine();
            sb.AppendLine("Example (PowerShell):");
            sb.AppendLine($"  --body '{exampleJson}'");
            sb.AppendLine($"  --body '{escapedJson}'");
            sb.AppendLine();
            sb.AppendLine("Example (cmd/bash with escaping):");
            sb.AppendLine($"  --body \"{escapedJson}\"");
        }

        return sb.ToString();
    }

    /// <summary>
    /// Generates an example JSON string from a schema.
    /// </summary>
    private static string GenerateExampleJson(ApiSchema schema)
    {
        var properties = schema.Properties ?? new Dictionary<string, ApiSchema>();
        
        if (properties.Count == 0)
        {
            return schema.Type?.ToLowerInvariant() switch
            {
                "array" => "[]",
                "object" => "{}",
                "string" => "\"value\"",
                "integer" or "number" => "0",
                "boolean" => "true",
                _ => "{}"
            };
        }

        var parts = new List<string>();
        foreach (var prop in properties)
        {
            var exampleValue = GenerateExampleValue(prop.Value);
            parts.Add($"\"{prop.Key}\": {exampleValue}");
        }
        
        return "{" + string.Join(", ", parts) + "}";
    }

    /// <summary>
    /// Generates an example value for a schema property.
    /// </summary>
    private static string GenerateExampleValue(ApiSchema schema)
    {
        // Use enum value if available
        var enumValues = schema.EnumValues ?? new List<string>();
        if (enumValues.Count > 0)
        {
            return $"\"{enumValues.First()}\"";
        }

        return schema.Type?.ToLowerInvariant() switch
        {
            "string" => "\"value\"",
            "integer" or "int32" or "int64" => "0",
            "number" or "double" or "float" => "0.0",
            "boolean" => "true",
            "array" => "[]",
            "object" => "{}",
            _ => "\"value\""
        };
    }

    /// <summary>
    /// Normalizes JSON body by handling shell quoting differences.
    /// In cmd.exe, single quotes are passed literally (not stripped like in PowerShell/bash).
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

    /// <summary>
    /// Builds a helpful error message when required body is missing.
    /// </summary>
    private static string BuildMissingBodyErrorMessage(ApiEndpoint endpoint)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Error: Request body is required but not provided.");
        sb.AppendLine();
        sb.AppendLine("Use --body or --body-file to provide the request body.");
        
        // Get the schema
        ApiSchema? schema = null;
        if (endpoint.RequestBody?.ContentTypes.TryGetValue("application/json", out var jsonSchema) == true)
        {
            schema = jsonSchema;
        }
        else if (endpoint.RequestBody?.ContentTypes.Count > 0)
        {
            schema = endpoint.RequestBody.ContentTypes.Values.First();
        }

        var properties = schema?.Properties ?? new Dictionary<string, ApiSchema>();
        var requiredProps = schema?.RequiredProperties ?? new List<string>();

        if (properties.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Required fields:");
            foreach (var prop in properties)
            {
                var required = requiredProps.Contains(prop.Key) ? " (required)" : "";
                var typeStr = prop.Value.Type ?? "string";
                sb.AppendLine($"  - {prop.Key}: {typeStr}{required}");
            }

            var exampleJson = GenerateExampleJson(schema!);
            var escapedJson = exampleJson.Replace("\"", "\\\"");
            sb.AppendLine();
            sb.AppendLine("Example (PowerShell):");
            sb.AppendLine($"  --body '{exampleJson}'");
            sb.AppendLine($"  --body '{escapedJson}'");
            sb.AppendLine();
            sb.AppendLine("Example (cmd/bash with escaping):");
            sb.AppendLine($"  --body \"{escapedJson}\"");
        }

        return sb.ToString().TrimEnd();
    }

    private static string? GetOptionValue(ParseResult parseResult, Option option, string? type)
    {
        try
        {
            return type?.ToLowerInvariant() switch
            {
                "integer" or "int" or "int32" or "int64" => 
                    parseResult.GetValueForOption(option as Option<int?>)?.ToString(),
                "boolean" or "bool" => 
                    parseResult.GetValueForOption(option as Option<bool>).ToString().ToLowerInvariant(),
                "number" or "double" or "float" => 
                    parseResult.GetValueForOption(option as Option<double?>)?.ToString(),
                _ => parseResult.GetValueForOption(option as Option<string?>)
            };
        }
        catch
        {
            return null;
        }
    }

    private Command BuildConfigCommand()
    {
        var configCommand = new Command("config", "Manage RestCtl configuration");

        // config show
        var showCommand = new Command("show", "Display current configuration");
        showCommand.SetHandler(() =>
        {
            var config = _configManager.Config;
            System.Console.WriteLine($"Base URL: {config.BaseUrl ?? "(not set)"}");
            System.Console.WriteLine($"API Key: {(string.IsNullOrEmpty(config.ApiKey) ? "(not set)" : "****")}");
            System.Console.WriteLine($"Default Format: {config.DefaultFormat}");
            System.Console.WriteLine($"Poll Interval: {config.PollIntervalSeconds}s");
            System.Console.WriteLine($"Poll Timeout: {config.PollTimeoutSeconds}s");
            System.Console.WriteLine($"Active Profile: {config.ActiveProfile ?? "(default)"}");
            
            if (config.Profiles.Count > 0)
            {
                System.Console.WriteLine($"Profiles: {string.Join(", ", config.Profiles.Keys)}");
            }
        });
        configCommand.AddCommand(showCommand);

        // config set
        var setCommand = new Command("set", "Set a configuration value");
        var keyArg = new Argument<string>("key", "Configuration key (base-url, api-key, format, poll-interval, poll-timeout)");
        var valueArg = new Argument<string>("value", "Configuration value");
        setCommand.AddArgument(keyArg);
        setCommand.AddArgument(valueArg);
        setCommand.SetHandler((string key, string value) =>
        {
            _configManager.SetValue(key, value);
            System.Console.WriteLine($"Set {key} = {value}");
        }, keyArg, valueArg);
        configCommand.AddCommand(setCommand);

        // config profile
        var profileCommand = new Command("profile", "Manage configuration profiles");
        
        var profileListCommand = new Command("list", "List all profiles");
        profileListCommand.SetHandler(() =>
        {
            var profiles = _configManager.Config.Profiles;
            if (profiles.Count == 0)
            {
                System.Console.WriteLine("No profiles configured.");
                return;
            }
            foreach (var profile in profiles)
            {
                var active = profile.Key == _configManager.Config.ActiveProfile ? " (active)" : "";
                System.Console.WriteLine($"  {profile.Key}{active}");
            }
        });
        profileCommand.AddCommand(profileListCommand);

        var profileUseCommand = new Command("use", "Set active profile");
        var profileNameArg = new Argument<string>("name", "Profile name");
        profileUseCommand.AddArgument(profileNameArg);
        profileUseCommand.SetHandler((string name) =>
        {
            _configManager.SetActiveProfile(name);
            System.Console.WriteLine($"Active profile: {name}");
        }, profileNameArg);
        profileCommand.AddCommand(profileUseCommand);

        configCommand.AddCommand(profileCommand);

        return configCommand;
    }

    private Command BuildDiscoverCommand()
    {
        var discoverCommand = new Command("discover", "Discover and cache API endpoints from the server");
        
        var refreshOption = new Option<bool>(
            aliases: new[] { "--refresh", "-r" },
            description: "Force refresh of cached schema");
        discoverCommand.AddOption(refreshOption);

        discoverCommand.SetHandler(async (InvocationContext context) =>
        {
            var refresh = context.ParseResult.GetValueForOption(refreshOption);
            var baseUrl = context.ParseResult.GetValueForOption(_baseUrlOption) ?? _configManager.GetEffectiveBaseUrl();
            
            if (string.IsNullOrEmpty(baseUrl))
            {
                System.Console.Error.WriteLine("Error: Base URL is not configured. Use --base-url or 'restctl config set base-url <url>'");
                context.ExitCode = 1;
                return;
            }
            
            if (refresh)
            {
                _discoveryService.ClearCache(baseUrl);
            }

            try
            {
                var endpoints = await _discoveryService.DiscoverEndpointsAsync(baseUrl, refresh);
                System.Console.WriteLine($"Discovered {endpoints.Count} API endpoints from {baseUrl}:");
                
                var grouped = endpoints.GroupBy(e => e.Path.Split('/').Skip(1).FirstOrDefault() ?? "root");
                foreach (var group in grouped.OrderBy(g => g.Key))
                {
                    System.Console.WriteLine($"\n  {group.Key}:");
                    foreach (var ep in group.OrderBy(e => e.Path))
                    {
                        var asyncTag = ep.IsAsync ? " [async]" : "";
                        System.Console.WriteLine($"    {ep.Method,-7} {ep.Path}{asyncTag}");
                    }
                }
            }
            catch (Exception ex)
            {
                System.Console.Error.WriteLine($"Discovery failed: {ex.Message}");
                context.ExitCode = 1;
            }
        });

        return discoverCommand;
    }

    private Command BuildRawCommand()
    {
        var rawCommand = new Command("raw", "Execute raw HTTP API requests directly");
        rawCommand.AddAlias("api");

        // Method argument
        var methodArg = new Argument<string>("method", "HTTP method (GET, POST, PUT, PATCH, DELETE)")
        {
            Arity = ArgumentArity.ExactlyOne
        };
        rawCommand.AddArgument(methodArg);

        // Path argument
        var pathArg = new Argument<string>("path", "API path (e.g., /api/NetworkDiag/GetTestResults/taskId)")
        {
            Arity = ArgumentArity.ExactlyOne
        };
        rawCommand.AddArgument(pathArg);

        // Body option
        var bodyOption = new Option<string?>(
            aliases: new[] { "--body", "-b", "-d" },
            description: "Request body as JSON string");
        rawCommand.AddOption(bodyOption);

        // Body file option
        var bodyFileOption = new Option<string?>(
            aliases: new[] { "--body-file", "-B" },
            description: "Path to file containing request body");
        rawCommand.AddOption(bodyFileOption);

        // Headers option
        var headerOption = new Option<string[]?>(
            aliases: new[] { "--header", "-H" },
            description: "HTTP header in 'Name: Value' format (can be specified multiple times)");
        rawCommand.AddOption(headerOption);

        // Query parameters option
        var queryOption = new Option<string[]?>(
            aliases: new[] { "--query", "-Q" },
            description: "Query parameter in 'name=value' format (can be specified multiple times)");
        rawCommand.AddOption(queryOption);

        rawCommand.SetHandler(async (InvocationContext context) =>
        {
            var parseResult = context.ParseResult;
            var cancellationToken = context.GetCancellationToken();

            var method = parseResult.GetValueForArgument(methodArg).ToUpperInvariant();
            var path = parseResult.GetValueForArgument(pathArg);
            var body = parseResult.GetValueForOption(bodyOption);
            var bodyFile = parseResult.GetValueForOption(bodyFileOption);
            var headers = parseResult.GetValueForOption(headerOption);
            var queryParams = parseResult.GetValueForOption(queryOption);
            var baseUrl = parseResult.GetValueForOption(_baseUrlOption) ?? _configManager.GetEffectiveBaseUrl();
            var format = parseResult.GetValueForOption(_formatOption);
            var verbose = parseResult.GetValueForOption(_verboseOption);
            var quiet = parseResult.GetValueForOption(_quietOption);
            var summary = parseResult.GetValueForOption(_summaryOption);

            if (string.IsNullOrEmpty(baseUrl))
            {
                System.Console.Error.WriteLine("Error: Base URL is not configured. Use --base-url or 'restctl config set base-url <url>'");
                context.ExitCode = 1;
                return;
            }

            // Validate method
            var validMethods = new[] { "GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS" };
            if (!validMethods.Contains(method))
            {
                System.Console.Error.WriteLine($"Error: Invalid HTTP method '{method}'. Valid methods: {string.Join(", ", validMethods)}");
                context.ExitCode = 1;
                return;
            }

            try
            {
                // Build request body
                string? requestBody = null;
                if (!string.IsNullOrEmpty(bodyFile))
                {
                    if (!File.Exists(bodyFile))
                    {
                        System.Console.Error.WriteLine($"Error: Body file not found: {bodyFile}");
                        context.ExitCode = 1;
                        return;
                    }
                    requestBody = await File.ReadAllTextAsync(bodyFile, cancellationToken);
                }
                else if (!string.IsNullOrEmpty(body))
                {
                    requestBody = body;
                }
                
                // Normalize the body to handle shell quoting differences
                if (!string.IsNullOrEmpty(requestBody))
                {
                    requestBody = NormalizeJsonBody(requestBody);
                }

                // Build full URL with query parameters
                var fullPath = path.StartsWith("/") ? path : "/" + path;
                if (queryParams != null && queryParams.Length > 0)
                {
                    var queryString = string.Join("&", queryParams);
                    fullPath = fullPath.Contains("?") ? $"{fullPath}&{queryString}" : $"{fullPath}?{queryString}";
                }

                var fullUrl = baseUrl.TrimEnd('/') + fullPath;

                // Execute using RequestExecutor
                var result = await _requestExecutor.ExecuteRawAsync(fullUrl, method, requestBody, 
                    headers?.Select(h => {
                        var parts = h.Split(':', 2);
                        return parts.Length == 2 
                            ? new KeyValuePair<string, string>(parts[0].Trim(), parts[1].Trim())
                            : new KeyValuePair<string, string>(h, "");
                    }).Where(h => !string.IsNullOrEmpty(h.Key)).ToDictionary(h => h.Key, h => h.Value),
                    cancellationToken);

                // Show verbose REST API debug info if requested
                if (verbose)
                {
                    _renderer.RenderRequestDebugInfo(result, method, requestBody);
                }

                // Render the response
                if (!quiet)
                {
                    var outputFormat = format?.ToLowerInvariant() switch
                    {
                        "json" => OutputFormat.Json,
                        "json-pretty" => OutputFormat.JsonPretty,
                        _ => OutputFormat.Table
                    };

                    if (result.Success)
                    {
                        _renderer.Render(result.Content ?? "", outputFormat, null, summary);
                    }
                    else
                    {
                        _renderer.RenderError(result.ErrorMessage ?? "Request failed", result.Content);
                        context.ExitCode = 1;
                    }
                }

                if (!result.Success)
                {
                    context.ExitCode = 1;
                }
            }
            catch (Exception ex)
            {
                if (!quiet)
                {
                    _renderer.RenderError(ex.Message);
                }
                context.ExitCode = 1;
            }
        });

        return rawCommand;
    }
}
