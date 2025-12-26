using System.CommandLine;
using System.Text;
using RestCtl.Discovery;

namespace RestCtl.Completion;

/// <summary>
/// Provides shell auto-completion scripts for Bash, Zsh, and PowerShell.
/// </summary>
public interface ICompletionProvider
{
    /// <summary>
    /// Generates shell completion script for the specified shell.
    /// </summary>
    string GenerateCompletionScript(ShellType shell);

    /// <summary>
    /// Builds the completion command for the CLI.
    /// </summary>
    Command BuildCompletionCommand();
}

public enum ShellType
{
    Bash,
    Zsh,
    PowerShell,
    Fish
}

public class CompletionProvider : ICompletionProvider
{
    private const string AppName = "restctl";
    private readonly IDiscoveryService _discoveryService;

    public CompletionProvider(IDiscoveryService discoveryService)
    {
        _discoveryService = discoveryService ?? throw new ArgumentNullException(nameof(discoveryService));
    }

    public string GenerateCompletionScript(ShellType shell)
    {
        return shell switch
        {
            ShellType.Bash => GenerateBashCompletion(),
            ShellType.Zsh => GenerateZshCompletion(),
            ShellType.PowerShell => GeneratePowerShellCompletion(),
            ShellType.Fish => GenerateFishCompletion(),
            _ => throw new ArgumentException($"Unsupported shell: {shell}")
        };
    }

    public Command BuildCompletionCommand()
    {
        var completionCommand = new Command("completion", "Generate shell completion scripts");

        // Subcommand for each shell
        var bashCommand = new Command("bash", "Generate Bash completion script");
        bashCommand.SetHandler(() =>
        {
            System.Console.WriteLine(GenerateCompletionScript(ShellType.Bash));
        });
        completionCommand.AddCommand(bashCommand);

        var zshCommand = new Command("zsh", "Generate Zsh completion script");
        zshCommand.SetHandler(() =>
        {
            System.Console.WriteLine(GenerateCompletionScript(ShellType.Zsh));
        });
        completionCommand.AddCommand(zshCommand);

        var powershellCommand = new Command("powershell", "Generate PowerShell completion script");
        powershellCommand.AddAlias("pwsh");
        powershellCommand.SetHandler(() =>
        {
            System.Console.WriteLine(GenerateCompletionScript(ShellType.PowerShell));
        });
        completionCommand.AddCommand(powershellCommand);

        var fishCommand = new Command("fish", "Generate Fish completion script");
        fishCommand.SetHandler(() =>
        {
            System.Console.WriteLine(GenerateCompletionScript(ShellType.Fish));
        });
        completionCommand.AddCommand(fishCommand);

        // Install subcommand
        var installCommand = new Command("install", "Install completion script to shell config");
        var shellArg = new Argument<string>("shell", "Shell type: bash, zsh, powershell, fish");
        installCommand.AddArgument(shellArg);
        installCommand.SetHandler((string shell) =>
        {
            try
            {
                InstallCompletion(shell);
                System.Console.WriteLine($"Completion script installed for {shell}.");
                System.Console.WriteLine("Restart your shell or source your profile to enable completions.");
            }
            catch (Exception ex)
            {
                System.Console.Error.WriteLine($"Failed to install completion: {ex.Message}");
            }
        }, shellArg);
        completionCommand.AddCommand(installCommand);

        return completionCommand;
    }

    private string GenerateBashCompletion()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Bash completion for {AppName}");
        sb.AppendLine($"# Add this to ~/.bashrc or ~/.bash_completion");
        sb.AppendLine();
        sb.AppendLine($"_{AppName}_completions()");
        sb.AppendLine("{");
        sb.AppendLine("    local cur prev words cword");
        sb.AppendLine("    _init_completion || return");
        sb.AppendLine();
        sb.AppendLine($"    # Get completions from {AppName}");
        sb.AppendLine($"    local completions=$({AppName} --completion-data \"${{COMP_WORDS[@]:1}}\" 2>/dev/null)");
        sb.AppendLine();
        sb.AppendLine("    if [[ -n \"$completions\" ]]; then");
        sb.AppendLine("        COMPREPLY=($(compgen -W \"$completions\" -- \"$cur\"))");
        sb.AppendLine("    fi");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine($"complete -F _{AppName}_completions {AppName}");
        sb.AppendLine();
        sb.AppendLine("# Fallback static completions");
        sb.AppendLine($"_{AppName}_static_completions()");
        sb.AppendLine("{");
        sb.AppendLine("    local cur prev");
        sb.AppendLine("    cur=\"${COMP_WORDS[COMP_CWORD]}\"");
        sb.AppendLine("    prev=\"${COMP_WORDS[COMP_CWORD-1]}\"");
        sb.AppendLine();
        sb.AppendLine("    # Top-level commands");
        sb.AppendLine($"    local commands=\"config discover completion\"");
        sb.AppendLine();
        sb.AppendLine("    # Global options");
        sb.AppendLine("    local global_opts=\"--base-url -u --api-key -k --profile -p --format -f --verbose -v --quiet -q --help -h\"");
        sb.AppendLine();
        sb.AppendLine("    case \"$prev\" in");
        sb.AppendLine("        --format|-f)");
        sb.AppendLine("            COMPREPLY=($(compgen -W \"table json json-pretty\" -- \"$cur\"))");
        sb.AppendLine("            return;;");
        sb.AppendLine("        --profile|-p)");
        sb.AppendLine("            # Could list profiles here");
        sb.AppendLine("            return;;");
        sb.AppendLine("        config)");
        sb.AppendLine("            COMPREPLY=($(compgen -W \"show set profile\" -- \"$cur\"))");
        sb.AppendLine("            return;;");
        sb.AppendLine("        completion)");
        sb.AppendLine("            COMPREPLY=($(compgen -W \"bash zsh powershell fish install\" -- \"$cur\"))");
        sb.AppendLine("            return;;");
        sb.AppendLine("    esac");
        sb.AppendLine();
        sb.AppendLine("    if [[ \"$cur\" == -* ]]; then");
        sb.AppendLine("        COMPREPLY=($(compgen -W \"$global_opts\" -- \"$cur\"))");
        sb.AppendLine("    else");
        sb.AppendLine("        COMPREPLY=($(compgen -W \"$commands\" -- \"$cur\"))");
        sb.AppendLine("    fi");
        sb.AppendLine("}");

        return sb.ToString();
    }

    private string GenerateZshCompletion()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"#compdef {AppName}");
        sb.AppendLine($"# Zsh completion for {AppName}");
        sb.AppendLine($"# Add this to ~/.zshrc or place in fpath as _{AppName}");
        sb.AppendLine();
        sb.AppendLine($"_{AppName}() {{");
        sb.AppendLine("    local -a commands");
        sb.AppendLine("    local -a global_options");
        sb.AppendLine();
        sb.AppendLine("    global_options=(");
        sb.AppendLine("        '(-u --base-url)'{-u,--base-url}'[Base URL of the API server]:url'");
        sb.AppendLine("        '(-k --api-key)'{-k,--api-key}'[API key for authentication]:key'");
        sb.AppendLine("        '(-p --profile)'{-p,--profile}'[Configuration profile to use]:profile'");
        sb.AppendLine("        '(-f --format)'{-f,--format}'[Output format]:format:(table json json-pretty)'");
        sb.AppendLine("        '(-v --verbose)'{-v,--verbose}'[Enable verbose output]'");
        sb.AppendLine("        '(-q --quiet)'{-q,--quiet}'[Suppress all output except errors]'");
        sb.AppendLine("        '(-h --help)'{-h,--help}'[Show help]'");
        sb.AppendLine("    )");
        sb.AppendLine();
        sb.AppendLine("    commands=(");
        sb.AppendLine("        'config:Manage configuration'");
        sb.AppendLine("        'discover:Discover API endpoints'");
        sb.AppendLine("        'completion:Generate shell completions'");
        sb.AppendLine("    )");
        sb.AppendLine();
        sb.AppendLine("    _arguments -C \\");
        sb.AppendLine("        $global_options \\");
        sb.AppendLine("        '1:command:->command' \\");
        sb.AppendLine("        '*::arg:->args'");
        sb.AppendLine();
        sb.AppendLine("    case $state in");
        sb.AppendLine("        command)");
        sb.AppendLine("            _describe -t commands 'commands' commands");
        sb.AppendLine("            ;;");
        sb.AppendLine("        args)");
        sb.AppendLine("            case $words[1] in");
        sb.AppendLine("                config)");
        sb.AppendLine("                    local -a config_commands");
        sb.AppendLine("                    config_commands=(");
        sb.AppendLine("                        'show:Display current configuration'");
        sb.AppendLine("                        'set:Set a configuration value'");
        sb.AppendLine("                        'profile:Manage profiles'");
        sb.AppendLine("                    )");
        sb.AppendLine("                    _describe -t commands 'config commands' config_commands");
        sb.AppendLine("                    ;;");
        sb.AppendLine("                discover)");
        sb.AppendLine("                    _arguments \\");
        sb.AppendLine("                        '(-r --refresh)'{-r,--refresh}'[Force refresh cached schema]'");
        sb.AppendLine("                    ;;");
        sb.AppendLine("                completion)");
        sb.AppendLine("                    local -a shells");
        sb.AppendLine("                    shells=(bash zsh powershell fish install)");
        sb.AppendLine("                    _describe -t shells 'shell' shells");
        sb.AppendLine("                    ;;");
        sb.AppendLine("            esac");
        sb.AppendLine("            ;;");
        sb.AppendLine("    esac");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine($"_{AppName} \"$@\"");

        return sb.ToString();
    }

    private string GeneratePowerShellCompletion()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# PowerShell completion for {AppName}");
        sb.AppendLine("# Add this to your PowerShell profile ($PROFILE)");
        sb.AppendLine();
        sb.AppendLine($"Register-ArgumentCompleter -Native -CommandName {AppName} -ScriptBlock {{");
        sb.AppendLine("    param($wordToComplete, $commandAst, $cursorPosition)");
        sb.AppendLine();
        sb.AppendLine("    $commands = @(");
        sb.AppendLine("        @{ Name = 'config'; Description = 'Manage configuration' }");
        sb.AppendLine("        @{ Name = 'discover'; Description = 'Discover API endpoints' }");
        sb.AppendLine("        @{ Name = 'completion'; Description = 'Generate shell completions' }");
        sb.AppendLine("    )");
        sb.AppendLine();
        sb.AppendLine("    $globalOptions = @(");
        sb.AppendLine("        @{ Name = '--base-url'; Alias = '-u'; Description = 'Base URL of the API server' }");
        sb.AppendLine("        @{ Name = '--api-key'; Alias = '-k'; Description = 'API key for authentication' }");
        sb.AppendLine("        @{ Name = '--profile'; Alias = '-p'; Description = 'Configuration profile to use' }");
        sb.AppendLine("        @{ Name = '--format'; Alias = '-f'; Description = 'Output format' }");
        sb.AppendLine("        @{ Name = '--verbose'; Alias = '-v'; Description = 'Enable verbose output' }");
        sb.AppendLine("        @{ Name = '--quiet'; Alias = '-q'; Description = 'Suppress output' }");
        sb.AppendLine("        @{ Name = '--help'; Alias = '-h'; Description = 'Show help' }");
        sb.AppendLine("    )");
        sb.AppendLine();
        sb.AppendLine("    $elements = $commandAst.CommandElements");
        sb.AppendLine("    $command = $null");
        sb.AppendLine();
        sb.AppendLine("    # Find the subcommand");
        sb.AppendLine("    for ($i = 1; $i -lt $elements.Count; $i++) {");
        sb.AppendLine("        $element = $elements[$i].ToString()");
        sb.AppendLine("        if ($element -notmatch '^-') {");
        sb.AppendLine("            $command = $element");
        sb.AppendLine("            break");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    # Provide completions based on context");
        sb.AppendLine("    if ($wordToComplete -match '^-') {");
        sb.AppendLine("        # Complete options");
        sb.AppendLine("        $globalOptions | Where-Object {");
        sb.AppendLine("            $_.Name -like \"$wordToComplete*\" -or $_.Alias -like \"$wordToComplete*\"");
        sb.AppendLine("        } | ForEach-Object {");
        sb.AppendLine("            [System.Management.Automation.CompletionResult]::new(");
        sb.AppendLine("                $_.Name, $_.Name, 'ParameterValue', $_.Description)");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine("    elseif (-not $command) {");
        sb.AppendLine("        # Complete top-level commands");
        sb.AppendLine("        $commands | Where-Object { $_.Name -like \"$wordToComplete*\" } | ForEach-Object {");
        sb.AppendLine("            [System.Management.Automation.CompletionResult]::new(");
        sb.AppendLine("                $_.Name, $_.Name, 'Command', $_.Description)");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine("    else {");
        sb.AppendLine("        # Complete subcommands based on the current command");
        sb.AppendLine("        switch ($command) {");
        sb.AppendLine("            'config' {");
        sb.AppendLine("                @('show', 'set', 'profile') | Where-Object { $_ -like \"$wordToComplete*\" } |");
        sb.AppendLine("                ForEach-Object { [System.Management.Automation.CompletionResult]::new($_, $_, 'Command', $_) }");
        sb.AppendLine("            }");
        sb.AppendLine("            'completion' {");
        sb.AppendLine("                @('bash', 'zsh', 'powershell', 'fish', 'install') | Where-Object { $_ -like \"$wordToComplete*\" } |");
        sb.AppendLine("                ForEach-Object { [System.Management.Automation.CompletionResult]::new($_, $_, 'ParameterValue', $_) }");
        sb.AppendLine("            }");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine("}");

        return sb.ToString();
    }

    private string GenerateFishCompletion()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Fish completion for {AppName}");
        sb.AppendLine($"# Save to ~/.config/fish/completions/{AppName}.fish");
        sb.AppendLine();
        sb.AppendLine($"# Disable file completion by default");
        sb.AppendLine($"complete -c {AppName} -f");
        sb.AppendLine();
        sb.AppendLine("# Global options");
        sb.AppendLine($"complete -c {AppName} -s u -l base-url -d 'Base URL of the API server' -r");
        sb.AppendLine($"complete -c {AppName} -s k -l api-key -d 'API key for authentication' -r");
        sb.AppendLine($"complete -c {AppName} -s p -l profile -d 'Configuration profile to use' -r");
        sb.AppendLine($"complete -c {AppName} -s f -l format -d 'Output format' -r -a 'table json json-pretty'");
        sb.AppendLine($"complete -c {AppName} -s v -l verbose -d 'Enable verbose output'");
        sb.AppendLine($"complete -c {AppName} -s q -l quiet -d 'Suppress all output except errors'");
        sb.AppendLine($"complete -c {AppName} -s h -l help -d 'Show help'");
        sb.AppendLine();
        sb.AppendLine("# Top-level commands");
        sb.AppendLine($"complete -c {AppName} -n '__fish_use_subcommand' -a 'config' -d 'Manage configuration'");
        sb.AppendLine($"complete -c {AppName} -n '__fish_use_subcommand' -a 'discover' -d 'Discover API endpoints'");
        sb.AppendLine($"complete -c {AppName} -n '__fish_use_subcommand' -a 'completion' -d 'Generate shell completions'");
        sb.AppendLine();
        sb.AppendLine("# config subcommands");
        sb.AppendLine($"complete -c {AppName} -n '__fish_seen_subcommand_from config' -a 'show' -d 'Display current configuration'");
        sb.AppendLine($"complete -c {AppName} -n '__fish_seen_subcommand_from config' -a 'set' -d 'Set a configuration value'");
        sb.AppendLine($"complete -c {AppName} -n '__fish_seen_subcommand_from config' -a 'profile' -d 'Manage profiles'");
        sb.AppendLine();
        sb.AppendLine("# discover options");
        sb.AppendLine($"complete -c {AppName} -n '__fish_seen_subcommand_from discover' -s r -l refresh -d 'Force refresh cached schema'");
        sb.AppendLine();
        sb.AppendLine("# completion subcommands");
        sb.AppendLine($"complete -c {AppName} -n '__fish_seen_subcommand_from completion' -a 'bash' -d 'Generate Bash completion'");
        sb.AppendLine($"complete -c {AppName} -n '__fish_seen_subcommand_from completion' -a 'zsh' -d 'Generate Zsh completion'");
        sb.AppendLine($"complete -c {AppName} -n '__fish_seen_subcommand_from completion' -a 'powershell' -d 'Generate PowerShell completion'");
        sb.AppendLine($"complete -c {AppName} -n '__fish_seen_subcommand_from completion' -a 'fish' -d 'Generate Fish completion'");
        sb.AppendLine($"complete -c {AppName} -n '__fish_seen_subcommand_from completion' -a 'install' -d 'Install completion script'");

        return sb.ToString();
    }

    private void InstallCompletion(string shellName)
    {
        var shell = shellName.ToLowerInvariant() switch
        {
            "bash" => ShellType.Bash,
            "zsh" => ShellType.Zsh,
            "powershell" or "pwsh" => ShellType.PowerShell,
            "fish" => ShellType.Fish,
            _ => throw new ArgumentException($"Unknown shell: {shellName}")
        };

        var script = GenerateCompletionScript(shell);
        var installPath = GetCompletionInstallPath(shell);

        // Create directory if needed
        var dir = Path.GetDirectoryName(installPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        // Write the script
        File.WriteAllText(installPath, script);
        System.Console.WriteLine($"Completion script written to: {installPath}");

        // Provide shell-specific instructions
        switch (shell)
        {
            case ShellType.Bash:
                System.Console.WriteLine("\nTo enable, add to your ~/.bashrc:");
                System.Console.WriteLine($"  source {installPath}");
                break;
            case ShellType.Zsh:
                System.Console.WriteLine("\nTo enable, add to your ~/.zshrc:");
                System.Console.WriteLine($"  source {installPath}");
                System.Console.WriteLine("Or add the directory to your fpath and run compinit");
                break;
            case ShellType.PowerShell:
                System.Console.WriteLine("\nTo enable, add to your $PROFILE:");
                System.Console.WriteLine($"  . '{installPath}'");
                break;
            case ShellType.Fish:
                System.Console.WriteLine("\nCompletions will be loaded automatically.");
                break;
        }
    }

    private static string GetCompletionInstallPath(ShellType shell)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        return shell switch
        {
            ShellType.Bash => Path.Combine(home, ".local", "share", "bash-completion", "completions", AppName),
            ShellType.Zsh => Path.Combine(home, ".zsh", "completions", $"_{AppName}"),
            ShellType.PowerShell => Path.Combine(home, ".config", "powershell", $"{AppName}-completion.ps1"),
            ShellType.Fish => Path.Combine(home, ".config", "fish", "completions", $"{AppName}.fish"),
            _ => throw new ArgumentException($"Unknown shell: {shell}")
        };
    }
}
