# RestCtl - Complete Specification Document

> **REST API Control Command Line Tool**  
> A discovery-driven CLI that dynamically generates commands from REST API metadata.

**Version:** 1.0.0  
**Repository:** https://github.com/rashmirrout/RestCtl.git  
**Platform:** Windows (win-x64), .NET 8.0

---

## Table of Contents

1. [Overview](#1-overview)
2. [Architecture](#2-architecture)
3. [Design Principles](#3-design-principles)
4. [Core Components](#4-core-components)
5. [Features](#5-features)
6. [Operation Flow](#6-operation-flow)
7. [Configuration](#7-configuration)
8. [Commands Reference](#8-commands-reference)
9. [User Guide](#9-user-guide)
10. [API Integration](#10-api-integration)
11. [Future Enhancements](#11-future-enhancements)

---

## 1. Overview

### 1.1 What is RestCtl?

RestCtl is a discovery-driven command-line interface (CLI) tool that dynamically generates commands from OpenAPI/Swagger specifications. Unlike traditional CLI tools with hardcoded commands, RestCtl automatically discovers available API endpoints and creates corresponding CLI commands at runtime.

### 1.2 Key Value Proposition

- **Zero Configuration for New APIs**: Point RestCtl to any OpenAPI-compliant server and immediately get CLI commands
- **Self-Documenting**: Commands include help text derived directly from API documentation
- **Consistent Experience**: Uniform command patterns across different API servers
- **Rich Output**: Intelligent response rendering with tables, syntax highlighting, and format options

### 1.3 Target Use Cases

- Network diagnostics and monitoring
- API testing and exploration
- DevOps automation scripts
- System administration tasks
- CI/CD pipeline integration

---

## 2. Architecture

### 2.1 High-Level Architecture

```
┌─────────────────────────────────────────────────────────────────┐
│                         RestCtl CLI                              │
├─────────────────────────────────────────────────────────────────┤
│                                                                  │
│  ┌──────────────┐    ┌──────────────┐    ┌──────────────────┐   │
│  │   Command    │    │   Discovery  │    │    Execution     │   │
│  │   Builder    │◄───│   Service    │───►│    Engine        │   │
│  └──────┬───────┘    └──────────────┘    └────────┬─────────┘   │
│         │                                          │             │
│         ▼                                          ▼             │
│  ┌──────────────┐    ┌──────────────┐    ┌──────────────────┐   │
│  │   Mapping    │    │Configuration │    │    Response      │   │
│  │   Strategy   │    │   Manager    │    │    Renderer      │   │
│  └──────────────┘    └──────────────┘    └──────────────────┘   │
│                                                                  │
├─────────────────────────────────────────────────────────────────┤
│                    System.CommandLine Framework                  │
└─────────────────────────────────────────────────────────────────┘
                              │
                              ▼
                    ┌──────────────────┐
                    │   REST API       │
                    │   Server         │
                    │   (OpenAPI)      │
                    └──────────────────┘
```

### 2.2 Project Structure

```
RestCtl/
├── Program.cs                 # Entry point and DI configuration
├── RestCtl.csproj            # Project configuration
│
├── Commands/                  # Command building and mapping
│   ├── CommandBuilder.cs     # Dynamic command tree construction
│   ├── CommandContext.cs     # Runtime command execution context
│   └── CommandMappingStrategy.cs  # REST to CLI mapping logic
│
├── Completion/               # Shell completion support
│   └── CompletionProvider.cs # Bash, Zsh, PowerShell, Fish
│
├── Configuration/            # Configuration management
│   ├── ConfigManager.cs      # Persistence and profile management
│   ├── ConfigModel.cs        # Configuration data models
│   └── IConfigManager.cs     # Configuration interface
│
├── Console/                  # Console rendering utilities
│   ├── ConsoleHelper.cs      # Color output helpers
│   ├── DynamicLineRenderer.cs # In-place line updates
│   └── SpinnerRenderer.cs    # Async operation spinner
│
├── Core/                     # Constants and shared types
│   └── Constants.cs          # Application-wide constants
│
├── Discovery/                # API discovery services
│   ├── DiscoveryCache.cs     # Endpoint caching
│   ├── DiscoveryService.cs   # OpenAPI parsing
│   ├── IDiscoveryService.cs  # Discovery interface
│   └── Models/
│       └── ApiEndpoint.cs    # API endpoint models
│
├── Execution/                # HTTP request execution
│   ├── AsyncTaskHandler.cs   # Async operation polling
│   ├── IRequestExecutor.cs   # Executor interface
│   └── RequestExecutor.cs    # HTTP request execution
│
├── Rendering/                # Response rendering
│   ├── ColorProvider.cs      # Status-based coloring
│   ├── IResponseRenderer.cs  # Renderer interface
│   ├── ResponseRenderer.cs   # Output orchestration
│   ├── TableDetector.cs      # JSON to table detection
│   ├── TableRenderer.cs      # Table output
│   └── TestResultsRenderer.cs # Specialized test output
│
└── docs/                     # Documentation
    ├── commandlist.md        # Command reference
    └── SPECIFICATION.md      # This document
```

### 2.3 Technology Stack

| Component | Technology |
|-----------|------------|
| Runtime | .NET 8.0 |
| CLI Framework | System.CommandLine 2.0 |
| OpenAPI Parsing | Microsoft.OpenApi 1.6.14 |
| JSON Handling | Newtonsoft.Json 13.0.3 |
| Console Rendering | Spectre.Console 0.49.1 |
| HTTP Client | Microsoft.Extensions.Http 8.0 |
| Dependency Injection | Microsoft.Extensions.DependencyInjection 8.0 |

### 2.4 Dependencies

```xml
<PackageReference Include="System.CommandLine" Version="2.0.0-beta4.22272.1" />
<PackageReference Include="Microsoft.OpenApi" Version="1.6.14" />
<PackageReference Include="Microsoft.OpenApi.Readers" Version="1.6.14" />
<PackageReference Include="Newtonsoft.Json" Version="13.0.3" />
<PackageReference Include="Spectre.Console" Version="0.49.1" />
<PackageReference Include="Microsoft.Extensions.Http" Version="8.0.0" />
<PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="8.0.0" />
<PackageReference Include="Microsoft.Extensions.Logging" Version="8.0.0" />
<PackageReference Include="Microsoft.Extensions.Logging.Console" Version="8.0.0" />
```

---

## 3. Design Principles

### 3.1 Discovery-Driven Design

RestCtl follows a **discovery-first** approach:

1. **No Hardcoded Commands**: API commands are generated dynamically
2. **Schema as Source of Truth**: OpenAPI specification drives command generation
3. **Cache for Performance**: Discovered schemas are cached to avoid repeated fetches
4. **Graceful Degradation**: Built-in commands work even when discovery fails

### 3.2 Convention over Configuration

REST paths are automatically mapped to CLI commands using intelligent conventions:

| REST Endpoint | CLI Command |
|--------------|-------------|
| `GET /api/diag/hosts` | `restctl diag hosts list` |
| `GET /api/diag/hosts/{id}` | `restctl diag hosts get <id>` |
| `POST /api/diag/test` | `restctl diag test create` |
| `PUT /api/diag/config` | `restctl diag config update` |
| `DELETE /api/diag/task/{id}` | `restctl diag task delete <id>` |

### 3.3 SOLID Principles

- **Single Responsibility**: Each class has one clear purpose
- **Open/Closed**: Strategy pattern for mapping, rendering extensible
- **Liskov Substitution**: Interfaces used throughout
- **Interface Segregation**: Small, focused interfaces
- **Dependency Inversion**: All dependencies injected via DI container

### 3.4 User Experience Principles

1. **Progressive Disclosure**: Simple commands with optional complexity
2. **Consistent Patterns**: Same options work across all commands
3. **Rich Feedback**: Colored output, progress indicators, clear errors
4. **Shell Integration**: Tab completion for all major shells

---

## 4. Core Components

### 4.1 Command Builder (`Commands/CommandBuilder.cs`)

The Command Builder is responsible for constructing the CLI command tree from discovered API endpoints.

**Key Responsibilities:**
- Build root command with global options
- Create hierarchical command structure from endpoints
- Map parameters to arguments and options
- Wire up command handlers

**Global Options:**
```
--base-url, -u    Base URL of the API server
--api-key, -k     API key for authentication
--profile, -p     Configuration profile to use
--format, -f      Output format (table, json, json-pretty)
--verbose, -v     Enable verbose output
--quiet, -q       Suppress all output except errors
--summary, -s     Show summary view
```

### 4.2 Command Mapping Strategy (`Commands/CommandMappingStrategy.cs`)

Implements intelligent REST-to-CLI mapping:

**Mapping Rules:**
1. API prefixes (`/api`, `/v1`, `/v2`) are stripped
2. Path segments become command hierarchy
3. HTTP methods map to verbs:
   - `GET` → `list` (collections) or `get` (items)
   - `POST` → `create`
   - `PUT` → `update`
   - `PATCH` → `patch`
   - `DELETE` → `delete`
4. Path parameters become arguments
5. Query parameters become options

**Verb Overrides:**
Certain path segments are recognized as verbs and used directly:
`list`, `search`, `find`, `count`, `export`, `import`, `start`, `stop`, `restart`, `enable`, `disable`, `run`, `execute`, `trigger`, `test`, `validate`, `check`

### 4.3 Discovery Service (`Discovery/DiscoveryService.cs`)

Discovers and parses OpenAPI specifications from REST API servers.

**Features:**
- Fetches OpenAPI/Swagger JSON from `/swagger/v1/swagger.json`
- Parses endpoints, parameters, request bodies, and responses
- Extracts custom extensions (e.g., `x-response-path` for async)
- Caches discovered schemas for performance

**Discovery Cache:**
- In-memory cache with configurable expiry
- Persisted to `~/.restctl/discovery-cache.json`
- Manual refresh via `--refresh` flag

### 4.4 Request Executor (`Execution/RequestExecutor.cs`)

Executes HTTP requests to API endpoints.

**Features:**
- URL building with path/query parameter substitution
- Request body handling (inline JSON or file)
- JSON body normalization (handles shell quoting differences)
- Response capture with timing metrics
- Error handling and timeout management

### 4.5 Async Task Handler (`Execution/AsyncTaskHandler.cs`)

Handles asynchronous operations with polling.

**Features:**
- Extracts task ID from initial response
- Polls status endpoint based on `x-response-path`
- Animated spinner with status updates
- Configurable poll interval and timeout
- Recognizes completion statuses:
  - Success: `completed`, `complete`, `finished`, `done`, `success`, `succeeded`
  - Failure: `failed`, `error`, `cancelled`, `canceled`, `timeout`, `timedout`

### 4.6 Response Renderer (`Rendering/ResponseRenderer.cs`)

Orchestrates output rendering based on format and content type.

**Output Formats:**
1. **Table**: Auto-detects tabular data, renders with Spectre.Console
2. **JSON**: Compact JSON output
3. **JSON-Pretty**: Indented JSON with syntax highlighting

**Smart Rendering:**
- Detects array of objects → renders as table
- Single object → property/value table
- Test results → specialized renderer with pass/fail coloring
- Nested arrays → collapsible with `--summary` flag

### 4.7 Configuration Manager (`Configuration/ConfigManager.cs`)

Manages persistent configuration with profile support.

**Configuration Hierarchy (highest to lowest priority):**
1. Command-line arguments
2. Environment variables (`RESTCTL_BASE_URL`, `RESTCTL_API_KEY`)
3. Active profile settings
4. Default configuration

**Configuration File:** `~/.restctl/config.json`

```json
{
  "BaseUrl": "http://localhost:5124",
  "ApiKey": null,
  "DefaultFormat": "Table",
  "UseColors": true,
  "PollIntervalSeconds": 2,
  "PollTimeoutSeconds": 60,
  "RequestTimeoutSeconds": 30,
  "Verbose": false,
  "CacheExpiryHours": 1,
  "Profiles": {
    "production": {
      "Name": "production",
      "BaseUrl": "https://api.example.com",
      "ApiKey": "prod-key"
    }
  },
  "ActiveProfile": null
}
```

---

## 5. Features

### 5.1 Auto-Discovery

RestCtl automatically discovers API endpoints from OpenAPI/Swagger specifications:

```bash
# Discover endpoints from configured base URL
restctl discover

# Discover from specific URL
restctl discover --base-url http://localhost:5124

# Force refresh cached schema
restctl discover --refresh
```

### 5.2 Dynamic Command Generation

Commands are generated at runtime based on discovered endpoints:

```bash
# GET /api/diag/hosts becomes:
restctl diag hosts list

# GET /api/diag/test-status/{taskId} becomes:
restctl diag test-status <taskId>

# POST /api/diag/test becomes:
restctl diag test create --body '{"testName":"connectivity"}'
```

### 5.3 Rich Output Rendering

**Table Format (default):**
```
┌────────────┬────────────┬──────────┐
│ Name       │ Status     │ Region   │
├────────────┼────────────┼──────────┤
│ server-01  │ ✓          │ eastus   │
│ server-02  │ ✓          │ westus   │
│ server-03  │ ✗          │ eastus   │
└────────────┴────────────┴──────────┘
```

**JSON Format:**
```bash
restctl diag hosts list --format json
restctl diag hosts list --format json-pretty
```

### 5.4 Verbose Debug Output

```bash
restctl diag hosts list --verbose

# Shows:
# ──────────────────────────────────────────────────
# REST API Request Debug Info
# ──────────────────────────────────────────────────
#   Method:     GET
#   Endpoint:   http://localhost:5124/Diag/hosts
#   Sent:       2025-12-26T21:45:00.123
#   Received:   2025-12-26T21:45:00.456
#   Duration:   333ms
#   Status:     200 OK
#   Response:   1.2 KB
# ──────────────────────────────────────────────────
```

### 5.5 Async Operation Support

For endpoints with `x-response-path` extension:

```bash
# Start async operation and wait for completion
restctl diag test create --body '{"testName":"connectivity"}' --wait

# Custom poll settings
restctl diag test create --body '{"testName":"connectivity"}' --wait --poll-interval 5 --poll-timeout 120
```

### 5.6 Raw API Access

Direct API calls bypassing dynamic command generation:

```bash
# GET request
restctl raw GET /Diag/self

# POST with body
restctl raw POST /Diag/test --body '{"testName":"connectivity"}'

# With headers
restctl raw GET /Diag/hosts --header "X-Custom-Header: value"

# With query parameters
restctl raw GET /Diag/targets --query "region=eastus"
```

### 5.7 Shell Completion

Auto-completion support for major shells:

```bash
# Generate completion script
restctl completion bash
restctl completion zsh
restctl completion powershell
restctl completion fish

# Install completion
restctl completion install bash
restctl completion install powershell
```

### 5.8 Profile Management

Manage multiple server configurations:

```bash
# Create/update profile
restctl config set base-url http://localhost:5124

# List profiles
restctl config profile list

# Switch profiles
restctl config profile use production

# Use profile for single command
restctl diag hosts list --profile production
```

---

## 6. Operation Flow

### 6.1 Startup Sequence

```
1. Program.Main()
   │
   ├── 2. Configure DI Container
   │      ├── Register ConfigManager
   │      ├── Register HttpClient
   │      ├── Register DiscoveryService
   │      ├── Register RequestExecutor
   │      ├── Register ResponseRenderer
   │      └── Register CommandBuilder
   │
   ├── 3. Build Command Tree
   │      ├── Create root command
   │      ├── Add global options
   │      ├── Add built-in commands (config, discover, raw, completion)
   │      └── Discover and add API commands
   │           ├── Fetch OpenAPI spec
   │           ├── Parse endpoints
   │           ├── Map to command segments
   │           └── Build command hierarchy
   │
   └── 4. Execute Command
          ├── Parse arguments
          ├── Build CommandContext
          ├── Execute HTTP request
          └── Render response
```

### 6.2 Command Execution Flow

```
User Input: restctl diag hosts list --format json
                    │
                    ▼
┌─────────────────────────────────────────┐
│         System.CommandLine              │
│         Parse & Route                   │
└─────────────────────────────────────────┘
                    │
                    ▼
┌─────────────────────────────────────────┐
│         CommandBuilder                  │
│         Build CommandContext            │
│         - Extract path parameters       │
│         - Extract query parameters      │
│         - Extract options               │
└─────────────────────────────────────────┘
                    │
                    ▼
┌─────────────────────────────────────────┐
│         RequestExecutor                 │
│         Execute HTTP Request            │
│         - Build URL                     │
│         - Add headers                   │
│         - Send request                  │
│         - Capture response              │
└─────────────────────────────────────────┘
                    │
                    ▼
┌─────────────────────────────────────────┐
│         ResponseRenderer                │
│         Render Output                   │
│         - Detect format                 │
│         - Apply coloring                │
│         - Write to console              │
└─────────────────────────────────────────┘
```

### 6.3 Discovery Flow

```
restctl discover --base-url http://localhost:5124
                    │
                    ▼
┌─────────────────────────────────────────┐
│         Check Cache                     │
│         Is valid cached schema?         │
└─────────────────────────────────────────┘
            │                │
       No   │                │  Yes
            ▼                ▼
┌──────────────────┐   ┌──────────────────┐
│  Fetch OpenAPI   │   │  Return Cached   │
│  /swagger/v1/    │   │  Endpoints       │
│  swagger.json    │   │                  │
└──────────────────┘   └──────────────────┘
            │
            ▼
┌─────────────────────────────────────────┐
│         Parse OpenAPI Document          │
│         - Extract paths                 │
│         - Extract operations            │
│         - Extract parameters            │
│         - Extract request bodies        │
│         - Extract responses             │
└─────────────────────────────────────────┘
            │
            ▼
┌─────────────────────────────────────────┐
│         Cache & Return Endpoints        │
└─────────────────────────────────────────┘
```

---

## 7. Configuration

### 7.1 Configuration File

**Location:** `~/.restctl/config.json`

**Full Schema:**
```json
{
  "BaseUrl": "string",
  "ApiKey": "string | null",
  "DefaultFormat": "Table | Json | JsonPretty",
  "UseColors": "boolean",
  "PollIntervalSeconds": "integer",
  "PollTimeoutSeconds": "integer",
  "RequestTimeoutSeconds": "integer",
  "Verbose": "boolean",
  "CacheExpiryHours": "integer",
  "Profiles": {
    "<profile-name>": {
      "Name": "string",
      "BaseUrl": "string",
      "ApiKey": "string | null",
      "Description": "string | null"
    }
  },
  "ActiveProfile": "string | null"
}
```

### 7.2 Environment Variables

| Variable | Description |
|----------|-------------|
| `RESTCTL_BASE_URL` | Default base URL |
| `RESTCTL_API_KEY` | Default API key |
| `RESTCTL_DEBUG` | Enable debug output |

### 7.3 Configuration Commands

```bash
# Show current configuration
restctl config show

# Set values
restctl config set base-url http://localhost:5124
restctl config set api-key YOUR_API_KEY
restctl config set format json-pretty
restctl config set poll-interval 5
restctl config set poll-timeout 120

# Profile management
restctl config profile list
restctl config profile use production
```

---

## 8. Commands Reference

### 8.1 Built-in Commands

| Command | Description |
|---------|-------------|
| `config show` | Display current configuration |
| `config set <key> <value>` | Set configuration value |
| `config profile list` | List all profiles |
| `config profile use <name>` | Set active profile |
| `discover` | Discover API endpoints |
| `raw <method> <path>` | Execute raw HTTP request |
| `completion <shell>` | Generate shell completion script |

### 8.2 Global Options

| Option | Short | Description |
|--------|-------|-------------|
| `--base-url <url>` | `-u` | Base URL of the API server |
| `--api-key <key>` | `-k` | API key for authentication |
| `--profile <name>` | `-p` | Configuration profile to use |
| `--format <fmt>` | `-f` | Output format: table, json, json-pretty |
| `--verbose` | `-v` | Enable verbose output |
| `--quiet` | `-q` | Suppress all output except errors |
| `--summary` | `-s` | Show summary view |
| `--help` | `-h` | Show help |

### 8.3 Dynamic Commands

Dynamic commands are generated based on discovered API endpoints. See [commandlist.md](commandlist.md) for a complete reference of available commands when connected to a Network Diagnostics server.

---

## 9. User Guide

### 9.1 Installation

**Build from Source:**
```bash
# Clone the repository
git clone https://github.com/rashmirrout/RestCtl.git
cd RestCtl

# Build the project
dotnet build

# Run the tool
dotnet run
```

**Publish as Single Executable:**
```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

### 9.2 Quick Start

```bash
# 1. Configure the API server
restctl config set base-url http://localhost:5124

# 2. Discover available endpoints
restctl discover

# 3. Run a command
restctl diag self list
```

### 9.3 Common Workflows

**Check System Status:**
```bash
restctl diag self list
restctl diag monitor-status list
restctl diag background-task-status list
```

**Run Diagnostics:**
```bash
# List available tests
restctl diag nma-tests-sync list

# Run a specific test
restctl diag test create --body '{"testName":"connectivity"}'

# Check test status
restctl diag test-status <taskId>
```

**Export Data:**
```bash
# Export hosts to JSON
restctl diag hosts list --format json > hosts.json

# Export all monitoring data
restctl diag monitor-data-all list --format json-pretty > monitoring.json
```

### 9.4 Shell Integration

**PowerShell:**
```powershell
# Add to $PROFILE
restctl completion powershell >> $PROFILE
. $PROFILE
```

**Bash:**
```bash
# Add to ~/.bashrc
restctl completion bash >> ~/.bashrc
source ~/.bashrc
```

### 9.5 Troubleshooting

**Discovery fails:**
```bash
# Check connectivity
restctl raw GET /swagger/v1/swagger.json --base-url http://localhost:5124

# Force refresh
restctl discover --refresh
```

**JSON body parsing issues:**
```bash
# PowerShell - use single quotes
restctl diag test create --body '{"testName":"connectivity"}'

# cmd.exe - use escaped double quotes
restctl diag test create --body "{\"testName\":\"connectivity\"}"

# Use file instead
restctl diag test create --body-file request.json
```

---

## 10. API Integration

### 10.1 OpenAPI Requirements

RestCtl requires the API server to expose an OpenAPI/Swagger specification at:
```
/swagger/v1/swagger.json
```

### 10.2 Custom Extensions

**x-response-path:**
Defines the polling endpoint for async operations:
```yaml
paths:
  /api/diag/test:
    post:
      x-response-path: /api/diag/test-status/{taskId}
```

### 10.3 Authentication

RestCtl supports API key authentication via the `X-API-Key` header:
```bash
restctl diag hosts list --api-key YOUR_API_KEY
```

Or configure globally:
```bash
restctl config set api-key YOUR_API_KEY
```

---

## 11. Future Enhancements

### 11.1 Planned Features

| Feature | Priority | Description |
|---------|----------|-------------|
| OAuth2 Support | High | Support for OAuth2 authentication flows |
| Plugin System | High | Extensible plugin architecture for custom commands |
| Output Templates | Medium | Customizable output formatting templates |
| Batch Operations | Medium | Execute multiple commands from a script file |
| WebSocket Support | Medium | Real-time streaming for long-running operations |
| Cross-platform | Medium | Linux and macOS support |
| Interactive Mode | Low | REPL-style interactive shell |
| API Mocking | Low | Local mock server for testing |

### 11.2 Architecture Improvements

1. **Modular Discovery**: Support for multiple discovery protocols (OpenAPI 3.1, GraphQL)
2. **Response Caching**: Cache GET responses with configurable TTL
3. **Request History**: Log and replay previous requests
4. **Diff Support**: Compare responses between environments

### 11.3 User Experience Improvements

1. **Auto-Update**: Self-update mechanism for the CLI
2. **Fuzzy Matching**: Fuzzy command name matching for typo correction
3. **Contextual Help**: More detailed help with examples
4. **Progress Bars**: Visual progress for file uploads/downloads

### 11.4 Integration Improvements

1. **CI/CD Plugins**: GitHub Actions, Azure DevOps integrations
2. **IDE Extensions**: VS Code extension for RestCtl
3. **Scripting API**: PowerShell module wrapper
4. **Metrics Export**: Prometheus/OpenTelemetry integration

---

## Appendix A: Glossary

| Term | Definition |
|------|------------|
| **Discovery** | Process of fetching and parsing OpenAPI specification |
| **Endpoint** | A single API path + method combination |
| **Profile** | Named configuration set for a specific environment |
| **Mapping Strategy** | Rules for converting REST paths to CLI commands |
| **x-response-path** | OpenAPI extension for async operation polling |

## Appendix B: Error Codes

| Code | Description |
|------|-------------|
| 0 | Success |
| 1 | General error (command failed, HTTP error, etc.) |

## Appendix C: File Locations

| File | Location |
|------|----------|
| Configuration | `~/.restctl/config.json` |
| Discovery Cache | `~/.restctl/discovery-cache.json` |
| Logs | Console output only (no file logging) |

---

*Document Version: 1.0.0*  
*Last Updated: December 26, 2025*  
*Copyright © 2025 RestCtl Contributors*
