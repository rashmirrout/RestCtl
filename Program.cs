using System.CommandLine;
using System.CommandLine.Builder;
using System.CommandLine.Help;
using System.CommandLine.Parsing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RestCtl.Commands;
using RestCtl.Completion;
using RestCtl.Configuration;
using RestCtl.Discovery;
using RestCtl.Execution;
using RestCtl.Rendering;

namespace RestCtl;

/// <summary>
/// RestCtl - REST API Control Command Line Tool
/// A discovery-driven CLI that dynamically generates commands from REST API metadata.
/// </summary>
public class Program
{
    public static async Task<int> Main(string[] args)
    {
        try
        {
            // Build the service provider
            var services = ConfigureServices();
            var serviceProvider = services.BuildServiceProvider();

            // Build the command tree
            var commandBuilder = serviceProvider.GetRequiredService<CommandBuilder>();
            var completionProvider = serviceProvider.GetRequiredService<ICompletionProvider>();

            // Build root command with discovered endpoints
            var rootCommand = await commandBuilder.BuildRootCommandAsync();

            // Add completion command
            rootCommand.AddCommand(completionProvider.BuildCompletionCommand());

            // Handle version before invoking (System.CommandLine handles --version automatically)
            if (args.Length == 1 && (args[0] == "--version" || args[0] == "-V"))
            {
                PrintVersion();
                return 0;
            }

            // Build command line with custom help layout that shows request body at bottom
            var parser = new CommandLineBuilder(rootCommand)
                .UseDefaults()
                .UseHelp(ctx =>
                {
                    // Use custom help layout that adds request body info at the bottom
                    ctx.HelpBuilder.CustomizeLayout(GetCustomHelpLayout);
                })
                .Build();

            // Execute the command
            return await parser.InvokeAsync(args);
        }
        catch (Exception ex)
        {
            System.Console.Error.WriteLine($"Fatal error: {ex.Message}");
            if (Environment.GetEnvironmentVariable("RESTCTL_DEBUG") == "1")
            {
                System.Console.Error.WriteLine(ex.StackTrace);
            }
            return 1;
        }
    }

    private static ServiceCollection ConfigureServices()
    {
        var services = new ServiceCollection();

        // Logging
        services.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Warning);
            builder.AddConsole();
        });

        // Configuration
        services.AddSingleton<IConfigManager, ConfigManager>();

        // HTTP Client
        services.AddHttpClient("RestCtl", (sp, client) =>
        {
            var configManager = sp.GetRequiredService<IConfigManager>();
            var baseUrl = configManager.GetEffectiveBaseUrl();
            if (!string.IsNullOrEmpty(baseUrl))
            {
                client.BaseAddress = new Uri(baseUrl);
            }
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        // Discovery
        services.AddSingleton<DiscoveryCache>();
        services.AddSingleton<IDiscoveryService>(sp =>
        {
            var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();
            var cache = sp.GetRequiredService<DiscoveryCache>();
            var logger = sp.GetRequiredService<ILogger<DiscoveryService>>();
            return new DiscoveryService(httpClientFactory.CreateClient("RestCtl"), logger, cache);
        });

        // Execution
        services.AddSingleton<IRequestExecutor>(sp =>
        {
            var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();
            var configManager = sp.GetRequiredService<IConfigManager>();
            var logger = sp.GetRequiredService<ILogger<RequestExecutor>>();
            return new RequestExecutor(httpClientFactory.CreateClient("RestCtl"), logger, configManager);
        });

        services.AddSingleton<IAsyncTaskHandler>(sp =>
        {
            var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();
            var configManager = sp.GetRequiredService<IConfigManager>();
            return new AsyncTaskHandler(httpClientFactory.CreateClient("RestCtl"), configManager);
        });

        // Rendering
        services.AddSingleton<IResponseRenderer, ResponseRenderer>();

        // Completion
        services.AddSingleton<ICompletionProvider, CompletionProvider>();

        // Command Building
        services.AddSingleton<ICommandMappingStrategy, RestToCliMappingStrategy>();
        services.AddSingleton<CommandBuilder>();

        return services;
    }

    /// <summary>
    /// Gets the custom help layout that includes request body info at the bottom.
    /// </summary>
    private static IEnumerable<HelpSectionDelegate> GetCustomHelpLayout(HelpContext context)
    {
        // Return default layout sections plus our custom footer
        return HelpBuilder.Default.GetLayout()
            .Concat(new HelpSectionDelegate[]
            {
                // Custom section for request body info (added at the bottom)
                CommandBuilder.WriteRequestBodyHelpSection
            });
    }

    private static void PrintVersion()
    {
        var version = typeof(Program).Assembly.GetName().Version?.ToString() ?? "1.0.0";
        System.Console.WriteLine($"restctl version {version}");
        System.Console.WriteLine("REST API Control Command Line Tool");
        System.Console.WriteLine();
        System.Console.WriteLine("A discovery-driven CLI for REST APIs.");
        System.Console.WriteLine("https://github.com/microsoft/restctl");
    }
}
