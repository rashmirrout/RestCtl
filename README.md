# RestCtl

A discovery-driven command line interface (CLI) for REST APIs. RestCtl dynamically generates commands from OpenAPI/Swagger specifications, making it easy to interact with any REST API server from the command line.

## Purpose

RestCtl is a **generic command-line interface for ANY REST API server**—similar to how `kubectl` works for Kubernetes APIs.

Point RestCtl at any OpenAPI/Swagger-compliant API server, and it automatically discovers endpoints and generates intuitive CLI commands. No custom client code needed, no SDK required—just a universal CLI that adapts to your API's structure dynamically.

**Think of it as "kubectl for REST APIs":**
- `kubectl` discovers Kubernetes resources and generates commands dynamically
- `restctl` discovers REST API endpoints and generates commands dynamically

This makes RestCtl ideal for:
- Rapid API exploration and testing
- DevOps automation without writing custom scripts
- Uniform CLI experience across multiple API servers
- Quick prototyping and debugging

## Features

- **Auto-Discovery**: Automatically discovers API endpoints from OpenAPI/Swagger specifications
- **Dynamic Commands**: Generates CLI commands from REST API metadata
- **Rich Output**: Beautiful console rendering with tables and syntax highlighting
- **Shell Completion**: Tab completion support for bash, zsh, PowerShell, and fish
- **Configuration Management**: Save and manage API configurations

## Installation

### Build from Source

```bash
# Clone the repository
git clone https://github.com/rashmirrout/RestCtl.git
cd RestCtl

# Build the project
dotnet build

# Run the tool
dotnet run
```

### Publish as Single Executable

```bash
# Publish as self-contained single file
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Usage

### Basic Commands

```bash
# Show help
restctl --help

# Show version
restctl --version

# Configure API endpoint
restctl config set --base-url https://api.example.com

# Discover available endpoints
restctl discover

# Execute API commands (auto-generated from OpenAPI spec)
restctl <resource> <action> [options]
```

### Configuration

RestCtl stores configuration in `~/.restctl/config.json`. You can configure:

- Base URL for the API server
- Authentication settings
- Output format preferences

### Verbose Mode

Use the `-v` or `--verbose` flag to see detailed HTTP request/response information:

```bash
restctl <resource> <action> -v
```

## Development

### Prerequisites

- .NET 8.0 SDK
- Visual Studio Code (recommended) or Visual Studio

### Project Structure

```
RestCtl/
├── Commands/           # Command building and mapping
├── Completion/         # Shell completion support
├── Configuration/      # Configuration management
├── Console/            # Console rendering utilities
├── Core/               # Constants and core types
├── Discovery/          # API discovery services
├── Execution/          # HTTP request execution
├── Rendering/          # Response rendering
└── docs/               # Documentation
```

### Building

```bash
dotnet build
```

### Running Tests

```bash
dotnet test
```

## Documentation

For detailed technical documentation, architecture, and design principles:

- **[Complete Specification](docs/SPECIFICATION.md)** - Comprehensive technical documentation including architecture, design principles, component details, and future roadmap

## License

MIT License - see [LICENSE](LICENSE) file for details.

## Contributing

We welcome contributions from the community! RestCtl is an open-source project, and we'd love your help making it better.

### How to Contribute

- **🐛 Report Bugs**: Found an issue? [Open a bug report](https://github.com/rashmirrout/RestCtl/issues/new)
- **💡 Suggest Features**: Have ideas? We'd love to hear them
- **🔧 Submit PRs**: Code contributions are always welcome
- **📖 Improve Docs**: Help us make documentation clearer

### Areas We Need Help With

| Area | Description |
|------|-------------|
| Cross-platform | Linux and macOS support |
| Authentication | OAuth2, JWT, SAML support |
| Output Templates | Customizable output formatting |
| Plugin System | Extensible architecture for custom commands |
| Test Coverage | Unit and integration tests |
| CI/CD Integration | GitHub Actions, Azure DevOps plugins |

### Getting Started

1. Fork the repository
2. Check out [open issues](https://github.com/rashmirrout/RestCtl/issues) for tasks to work on
3. Read the [Specification](docs/SPECIFICATION.md) to understand the architecture
4. Submit a pull request!

All contributions, no matter how small, are valued and appreciated! 🙏
