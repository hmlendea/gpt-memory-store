[![Donate](https://img.shields.io/badge/-%E2%99%A5%20Donate-%23ff69b4)](https://hmlendea.go.ro/funding)
[![Latest Release](https://img.shields.io/github/v/release/hmlendea/nuxai-memory-store)](https://github.com/hmlendea/nuxai-memory-store/releases/latest)
[![Build Status](https://github.com/hmlendea/nuxai-memory-store/actions/workflows/dotnet.yml/badge.svg)](https://github.com/hmlendea/nuxai-memory-store/actions/workflows/dotnet.yml)
[![Security Scan](https://github.com/hmlendea/nuxai-memory-store/actions/workflows/security.yml/badge.svg)](https://github.com/hmlendea/nuxai-memory-store/actions/workflows/security.yml)
[![License](https://img.shields.io/github/license/hmlendea/nuxai-memory-store)](https://github.com/hmlendea/nuxai-memory-store/blob/master/LICENSE)

# NuxAI Memory Store

NuxAI Memory Store is an ASP.NET Core REST API that persists shared memories for GPT Actions and other API clients in a local JSON file.

## 📑 Table of Contents

- [Table of Contents](#table-of-contents)
- [Capabilities](#capabilities)
- [Use Cases](#use-cases)
- [Usage](#usage)
- [Known Limitations](#known-limitations)
- [Installation](#installation)
  - [Manual Installation](#manual-installation)
- [Configuration](#configuration)
  - [Configuration Files](#configuration-files)
  - [Settings](#settings)
  - [Reload Behaviour](#reload-behaviour)
  - [Secret Management](#secret-management)
- [Compatibility](#compatibility)
- [Authentication and Authorisation](#authentication-and-authorisation)
- [Privacy and Data](#privacy-and-data)
  - [Data Locations](#data-locations)
- [Development](#development)
  - [Requirements](#requirements)
  - [Setup](#setup)
  - [Build](#build)
  - [Run](#run)
  - [Test](#test)
  - [Continuous Integration](#continuous-integration)
  - [Release](#release)
- [GitHub Actions](#github-actions)
- [Project Structure](#project-structure)
  - [Projects and Packages](#projects-and-packages)
  - [Directories](#directories)
  - [Architecture](#architecture)
- [Deployment](#deployment)
  - [Backup and Restore](#backup-and-restore)
- [Contributing](#contributing)
- [Security Policy](#security-policy)
- [Project Engagement](#project-engagement)
- [License](#license)

## ✨ Capabilities

- Create, retrieve, revise, and delete memory records through REST endpoints.
- Persist records without a database by using a configurable JSON store.
- Initialise an absent store and its parent directory during application startup.
- Retrieve memories ordered by their latest revision or creation time.
- Retrieve budget-safe summary pages without returning memory content.
- Retrieve multiple memories by identifier in a single request, reporting unknown identifiers separately from records withheld by the response budget.
- Store an optional summary and normalized tags alongside each memory and expose them through both the REST API and the MCP tools.
- Protect every memory endpoint with a shared API key.
- Expose an optional OAuth-protected MCP endpoint for ChatGPT and other MCP clients.
- Record structured lifecycle events for memory operations.

## 🎯 Use Cases

- **GPT Actions:** Retain shared contextual records beyond an individual conversation.
- **API clients and agents:** Maintain a compact persistent memory collection through a language-neutral HTTP contract.

## 🚀 Usage

After configuring the API key and starting the service at `http://127.0.0.1:5081`, create a memory with:

```bash
curl --request POST \
  --url "http://127.0.0.1:5081/Memories" \
  --header "Authorization: Bearer ${NUXAI_MEMORY_STORE_API_KEY}" \
  --header "Content-Type: application/json" \
  --data '{
    "content": "The user prefers concise technical responses.",
    "summary": "Prefers concise responses.",
    "source": "profile-sync",
    "confidence": 0.95
  }'
```

The API exposes the subsequent operations:

| Method | Route | Request | Result |
|--------|-------|---------|--------|
| `POST` | `/Memories` | JSON body containing `content`, optional `summary` and `tags`, `source`, and `confidence` | Creates a record with a generated identifier and creation timestamp; tags are trimmed, lower-cased and de-duplicated |
| `GET` | `/Memories` | Optional `page` (default `1`) and `pageSize` (default `limitsSettings.defaultPageSize`, `50`) query parameters; `pageSize` must not exceed `limitsSettings.maxPageSize` (`200`) | Returns a page bounded by the character budget (`limitsSettings.maxFullMemoryPageCharacters`, default `21000`) with `count`, `page`, `pageSize`, `totalCount`, `totalPages`, `hasMore` and `nextPage`; records are ordered by revision time, then creation time; invalid pagination returns `400 Bad Request` |
| `GET` | `/Memories/summaries` | Optional `page` and `pageSize` query parameters using the collection defaults and limits | Returns a page bounded by `limitsSettings.maxSummaryPageCharacters` (default `9000`) containing only `id`, timestamps, `summary` and `tags`; follow `nextPage` while `hasMore` is true |
| `GET` | `/Memories/batch` | One or more `ids` query parameters, repeated or comma-separated | Returns the requested full memories in request order with `count`, `missingIds` and `omittedIds`; unknown identifiers are reported separately from records withheld by the response budget |
| `GET` | `/Memories/tags` | Optional `page` and `pageSize` query parameters using the collection defaults and limits | Returns a budget-safe page of distinct normalised tags in ordinal order; follow `nextPage` while `hasMore` is true |
| `GET` | `/Memories/by-tag/{tag}` | Tag route segment plus optional `page` and `pageSize` query parameters | Returns a budget-safe page of full memories carrying the exact tag; matching is trimmed, lower-cased and case-insensitive, never substring-based |
| `GET` | `/Memories/summaries/by-tag/{tag}` | Tag route segment plus optional `page` and `pageSize` query parameters | Returns a budget-safe page of summaries carrying the exact tag, without `content`, `source` or `confidence` |
| `GET` | `/Memories/search` | Required `pattern` query parameter plus optional `page` and `pageSize` | Returns a budget-safe page of full memories whose content, summary or tags match the case-insensitive regular expression; invalid, over-length (`maxSearchPatternLength`, default `256`) or timed-out (`searchTimeoutMilliseconds`, default `200`) patterns return `400 Bad Request` |
| `GET` | `/Memories/summaries/search` | Required `pattern` query parameter plus optional `page` and `pageSize` | Returns a budget-safe page of summaries whose summary or tags match the pattern, never inspecting content |
| `GET` | `/Memories/{id}` | Memory identifier in the route | Returns `id`, timestamps, `content`, `summary`, `tags`, `source`, and `confidence` |
| `PUT` | `/Memories` | JSON body containing `id`, `content`, optional `summary` and `tags`, `source`, and `confidence` | Preserves the creation timestamp and replaces the complete normalized tag set |
| `DELETE` | `/Memories/{id}` | Memory identifier in the route | Deletes the corresponding record |

Write operations return the standard NuciAPI success response. The `POST` request model accepts an `id` property, but the controller intentionally ignores it and generates a new identifier.

The optional MCP tools expose the same summaries and tags: `memory_add` and `memory_update` accept an optional `summary` and optional `tags`, and every returned record includes both. `memory_get_all` accepts optional `page` and `pageSize` arguments and returns one budget-safe page with `count`, `page`, `pageSize`, `totalCount`, `totalPages`, `hasMore` and `nextPage`; clients must keep requesting `nextPage` while `hasMore` is `true`, one page per tool call, to read the complete collection. `memory_get_summaries` returns a budget-safe page of summaries without content and shares the same pagination and limits. `memory_get_tags` returns a budget-safe page of distinct normalised tags in ordinal order, sharing the same pagination and limits. `memory_get_by_tag` and `memory_get_summaries_by_tag` return the equivalent budget-safe pages filtered by an exact tag, matching the REST `by-tag` endpoints. `memory_search` and `memory_search_summaries` return the equivalent budget-safe pages whose content, summary or tags (or, for summaries, summary and tags only) match a case-insensitive regular expression, bounded by `maxSearchPatternLength` and `searchTimeoutMilliseconds`, matching the REST search endpoints. `memory_get_many` retrieves several full records by identifier, accepting repeated or comma-separated `ids` and reporting unknown identifiers in `missingIds` and budget-withheld records in `omittedIds`. See the [MCP Interface Reference](docs/mcp.md).

## ⚠️ Known Limitations

- Records reside in one local JSON file; deployments require durable, writable storage for persistence across application replacements.
- `POST /Memories` does not return the generated memory identifier. Retrieve the collection after creation to obtain it.
- Size, page, batch and search ceilings are configurable through `limitsSettings` and validated at startup; invalid values prevent the application from starting.
- The collection endpoint, tags endpoint, tag-filtered endpoints, search endpoints and their MCP equivalents page by configurable character budgets (`maxFullMemoryPageCharacters`/`maxSummaryPageCharacters`/`maxResponseCharacters`) and record count (`defaultPageSize`/`maxPageSize`); follow `nextPage` while `hasMore` is `true`, one page per tool call, because a single request never returns the whole store when it exceeds the budget. The summaries and tags endpoints provide budget-safe metadata-only alternatives. The `by-tag` endpoints and the `memory_get_by_tag`/`memory_get_summaries_by_tag` tools filter by exact tag tokens. The `search` endpoints (`/Memories/search` and `/Memories/summaries/search`) and the `memory_search`/`memory_search_summaries` tools provide case-insensitive regular-expression matching over content, summary and tags, bounded by `maxSearchPatternLength` and `searchTimeoutMilliseconds`; matching is a full scan, so the pattern timeout protects against expensive expressions.

## 📦 Installation

[![Obtain it from GitHub](https://raw.githubusercontent.com/hmlendea/readme-assets/master/badges/stores/github.png)](https://github.com/hmlendea/nuxai-memory-store/releases)

### Manual Installation

1. Download the archive corresponding to your operating system and processor from the [latest release](https://github.com/hmlendea/nuxai-memory-store/releases/latest).
2. Extract the archive into its permanent directory.
3. Configure the API key through a trusted secret source as described below.
4. Start the included `NuxAiMemoryStore` executable from the extracted directory.

Release archives are published for Linux (`arm`, `arm64`, and `x64`), macOS (`arm64` and `x64`), and Windows (`arm64` and `x64`).

## ⚙️ Configuration

The application binds its settings during startup through the standard ASP.NET Core configuration providers.

### Configuration Files

| File | Scope | Purpose |
|------|-------|---------|
| `NuxAiMemoryStore/appsettings.json` | Application | Defines authorisation, JSON persistence, limits, and file logging settings |

### Settings

The subsequent settings are recognised:

| Section | Key | Type | Default | Required | Description |
|---------|-----|------|---------|----------|-------------|
| `mcpSettings` | `isEnabled` | `boolean` | `false` | No | Enables the OAuth-protected `/mcp` endpoint |
| `mcpSettings` | `authority` | `string` | Empty | When MCP is enabled | HTTPS OAuth issuer used to validate MCP tokens |
| `mcpSettings` | `resource` | `string` | Empty | When MCP is enabled | HTTPS MCP resource URL and token audience |
| `mcpSettings` | `requiredScope` | `string` | `memories` | When MCP is enabled | Required token scope for MCP access |
| `securitySettings` | `apiKey` | `string` | No usable default | Yes | Shared secret presented by REST clients through the `Authorization` header |
| `dataStoreSettings` | `memoryStorePath` | `string` | `Data/memories.json` | Yes | JSON memory-store path, relative to the application working directory when not absolute |
| `memorySettings` | `language` | `string` | `British English` | When language enforcement is active | Language every stored memory field, tag input and search term must use |
| `memorySettings` | `isLanguageEnforced` | `boolean` | `true` | No | Requires the write, search and tag-filtered retrieval tool descriptions to demand the configured memory language |
| `limitsSettings` | `maxContentLength` | `integer` | `20000` | No | Maximum content length accepted on writes |
| `limitsSettings` | `maxSummaryLength` | `integer` | `512` | No | Maximum summary length accepted on writes |
| `limitsSettings` | `maxResponseCharacters` | `integer` | `24000` | No | Maximum response character budget |
| `limitsSettings` | `maxFullMemoryPageCharacters` | `integer` | `21000` | No | Full-memory page character budget |
| `limitsSettings` | `maxSummaryPageCharacters` | `integer` | `9000` | No | Summary page character budget |
| `limitsSettings` | `recordMetadataReserveCharacters` | `integer` | `256` | No | Per-record metadata reserve for page budgeting |
| `limitsSettings` | `maxTagsPerMemory` | `integer` | `20` | No | Maximum tags per memory |
| `limitsSettings` | `maxTagLength` | `integer` | `64` | No | Maximum tag length |
| `limitsSettings` | `defaultPageSize` | `integer` | `50` | No | Default collection page size |
| `limitsSettings` | `maxPageSize` | `integer` | `200` | No | Maximum collection page size |
| `limitsSettings` | `maxBatchIdentifiers` | `integer` | `100` | No | Maximum batch identifiers |
| `limitsSettings` | `maxSearchPatternLength` | `integer` | `256` | No | Maximum search pattern length |
| `limitsSettings` | `searchTimeoutMilliseconds` | `integer` | `200` | No | Regex match timeout |
| `nuciLoggerSettings` | `logFilePath` | `string` | `logfile.log` | When file output is active | Structured log destination, relative to the application working directory when not absolute |
| `nuciLoggerSettings` | `isFileOutputEnabled` | `boolean` | `true` | Yes | Activates or deactivates file log output |

When the configured memory-store file is absent, the application creates its parent directory and initialises the file with an empty JSON array.

### Reload Behaviour

Configuration is bound to singleton settings during startup. Restart the application after revising settings.

### Secret Management

The committed configuration contains non-secret template values. Provide the genuine REST API key and OAuth provider settings through trusted configuration. ASP.NET Core environment configuration maps `SecuritySettings__ApiKey` to `securitySettings.apiKey`, maps MCP values through `McpSettings__IsEnabled`, `McpSettings__Authority`, `McpSettings__Resource`, and `McpSettings__RequiredScope`, maps the stored memory language through `MemorySettings__Language` and `MemorySettings__IsLanguageEnforced`, and maps every ceiling through the `LimitsSettings__` prefix, for example `LimitsSettings__MaxSummaryLength`.

## 🧩 Compatibility

| Component | Supported Versions | Notes |
|-----------|--------------------|-------|
| .NET SDK | 10.0 | Required when compiling or running from source |
| Linux | `arm`, `arm64`, `x64` | Published release archives |
| macOS | `arm64`, `x64` | Published release archives |
| Windows | `arm64`, `x64` | Published release archives |

## 🔐 Authentication and Authorisation

Every `/Memories` endpoint compares the `Authorization` header with `securitySettings.apiKey`. Clients may provide the raw API key or prefix it with `Bearer`; NuciAPI removes that prefix case-insensitively before comparison.

The configured API key grants access to every REST CRUD operation. The REST service defines no additional roles or scopes.

When enabled, `/mcp` uses OAuth 2.1 bearer tokens from the configured external authority. Tokens must have a valid signature, issuer, audience, expiry and `memories` scope (or the configured required scope). Missing or invalid tokens receive `401`; authenticated tokens without the scope receive `403`. MCP clients cannot use the REST API key. See [MCP Interface Reference](docs/mcp.md).

## 🛡️ Privacy and Data

See [PRIVACY.md](PRIVACY.md) for a complete description of data handling, storage, retention, security, and operator responsibilities.

| Data | Purpose | Storage | Retention | Optional |
|------|---------|---------|-----------|----------|
| Memory identifiers, timestamps, content, summaries, tags, source, and confidence | Persistent memory operations | Configured JSON memory store | Until deleted through the API or from storage | No |
| Operation status and context | Diagnostics and operational records | Configured log file when file output is active | No retention policy is configured by this project | File output is optional |
| OAuth token claims used for MCP authentication | Authorise MCP requests; tokens are validated by the application and not persisted by it | Process memory only | Request lifetime | Required only when MCP is enabled |

Structured log context can include memory identifiers, content, source, confidence, and collection counts. Memory summaries and tag values are never written to logs; create and update operations record only their lengths and tag counts. Do not store sensitive personal data unless the deployment protects both the memory store and logs appropriately.- The configured OAuth authority receives authentication requests according to its own policy. NuxAI Memory Store validates tokens as a resource server and does not issue tokens or persist token claims.
### Data Locations

| Platform or Scope | Location | Contents |
|-------------------|----------|----------|
| Default application working directory | `Data/memories.json` | Persisted memory records |
| Default application working directory | `logfile.log` | Structured application logs when file output is active |

Both locations can be revised through configuration.

## 🛠️ Development

### Requirements

- [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Setup

```bash
git clone https://github.com/hmlendea/nuxai-memory-store.git
cd nuxai-memory-store
dotnet restore
```

### Build

```bash
dotnet build --no-restore
```

### Run

MCP remains disabled unless explicitly enabled with an HTTPS OAuth authority and resource; see [MCP Interface Reference](docs/mcp.md).

Set `SecuritySettings__ApiKey` in the process environment, then execute:

```bash
dotnet run --project NuxAiMemoryStore -- --urls "http://127.0.0.1:5081"
```

### Test

Compile the solution first, then execute:

```bash
dotnet test --no-build --verbosity normal
```

The integration suite starts the API with an isolated temporary JSON store and exercises the HTTP contract:

```bash
dotnet test NuxAiMemoryStore.IntegrationTests/NuxAiMemoryStore.IntegrationTests.csproj
```

### Continuous Integration

The `.github/workflows/dotnet.yml` workflow restores dependencies, compiles the solution, and executes the test suite on Ubuntu for pushes and pull requests associated with `master`. The `.github/workflows/security.yml` workflow derives the .NET SDK version from `NuxAiMemoryStore/NuxAiMemoryStore.csproj`, checks vulnerable NuGet packages, and performs CodeQL analysis on the same triggers plus a weekly schedule. The setup, build, and test commands above reproduce the build checks locally.

### Release

Maintainers publish a GitHub Release to trigger the release workflow. The workflow reads the release tag, builds self-contained archives for supported runtimes, and attaches them to the published release.

The workflow downloads and executes the external release helper from `https://raw.githubusercontent.com/hmlendea/dotnet-release-scripts/refs/heads/master/dotnet/10.0.sh`; review the script before publishing a release.

## ⚙️ GitHub Actions

| Workflow | Purpose | What it does |
|----------|---------|--------------|
| [ .NET ](https://github.com/hmlendea/nuxai-memory-store/blob/master/.github/workflows/dotnet.yml) | Continuous integration | Restores dependencies, builds the solution, and runs tests for pushes and pull requests to `master`. |
| [ GitHub Release ](https://github.com/hmlendea/nuxai-memory-store/blob/master/.github/workflows/github-release.yml) | Release packaging | Builds runtime archives when a release is published and uploads them as release assets. |
| [ Security ](https://github.com/hmlendea/nuxai-memory-store/blob/master/.github/workflows/security.yml) | Security analysis | Derives the .NET SDK version from the primary project, scans NuGet dependencies for known vulnerabilities, and runs CodeQL analysis for pushes, pull requests, and the scheduled scan. |

## 🗂️ Project Structure

The solution separates the ASP.NET Core service from its NUnit test project. Within the service, controllers translate HTTP requests, the service layer manages memory operations, and NuciDAL persists mapped data objects.

### Projects and Packages

| Project | Type | Purpose |
|---------|------|---------|
| `NuxAiMemoryStore/NuxAiMemoryStore.csproj` | ASP.NET Core web API | Hosts the memory endpoints, application services, persistence, and logging configuration |
| `NuxAiMemoryStore.UnitTests/NuxAiMemoryStore.UnitTests.csproj` | NUnit test project | Verifies memory-service and API-response behaviour |
| `NuxAiMemoryStore.IntegrationTests/NuxAiMemoryStore.IntegrationTests.csproj` | NUnit integration-test project | Verifies the hosted HTTP API, authorisation, persistence, and CRUD paths |

### Directories

| Directory | Purpose |
|-----------|---------|
| `NuxAiMemoryStore/Api` | Controllers and HTTP request/response contracts |
| `NuxAiMemoryStore/Configuration` | Strongly typed MCP, persistence, limits and security settings |
| `NuxAiMemoryStore/Mcp` | MCP tools, transport registration and OAuth resource protection |
| `NuxAiMemoryStore/DataAccess` | File-persistence data objects |
| `NuxAiMemoryStore/Service` | Memory operations, domain models, and mappings |
| `NuxAiMemoryStore/Logging` | Structured operation and context identifiers |
| `NuxAiMemoryStore.UnitTests` | Unit tests for service and response behaviour |
| `NuxAiMemoryStore.IntegrationTests` | HTTP integration tests using an isolated application host and JSON store |

## 🏛️ Architecture

[ARCHITECTURE.md](ARCHITECTURE.md) documents the current system context, REST and MCP inbound boundaries, component relationships, runtime and CRUD flows, OAuth boundary, data model, operational constraints, compatibility contracts, and verification coverage.

## 🚢 Deployment

NuxAI Memory Store is a self-hosted service. Supply the API key through the deployment platform's secret provider, grant the process write access to the configured data and log locations, and place the HTTP endpoint behind appropriately configured HTTPS transport.

Persist the configured JSON store independently of the release directory so replacing the application does not discard memory records.

### Backup and Restore

To create a consistent backup, suspend writes to the service and copy the configured JSON memory-store file. To restore records, place a valid copy at the configured path before starting the service.

## 🤝 Contributing

You are welcome to submit any suggestion, feedback, or modification to this project.

When doing so, please:
- Maintain cross-platform compatibility
- Preserve the existing public contract unless a breaking change is intentional
- Submit focused pull requests that conform to the existing code style
- Maintain your branch synchronised with `master`
- Revise the documentation when functionality changes
- Properly test all modifications, including edge cases and error conditions
- Add tests for additional or modified functionality

See [CONTRIBUTING.md](CONTRIBUTING.md) for detailed guidelines on reporting issues, suggesting enhancements, and submitting code changes.

## 📜 Code of Conduct

See the [Code of Conduct](CODE_OF_CONDUCT.md) for the standards of conduct expected in all project spaces.

## 🛡️ Security Policy

Report vulnerabilities according to the [security policy](SECURITY.md). Please refrain from public disclosure until maintainers have had an opportunity to validate and remediate the issue.

## 💝 Project Engagement

Discovered a problem or have a suggestion? [Open an issue](https://github.com/hmlendea/nuxai-memory-store/issues)!

If you find this project useful, consider [funding it](https://hmlendea.go.ro/funding) or starring ⭐️ it on GitHub!

[![Donate](https://raw.githubusercontent.com/hmlendea/readme-assets/master/donate_generic.png)](https://hmlendea.go.ro/funding)

## 📄 License

This project is being distributed under the `GNU General Public License v3.0`.
See [LICENSE](./LICENSE) for further information.
