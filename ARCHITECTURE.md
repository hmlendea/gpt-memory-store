# NuxAI Memory Store Architecture

This document records the verified current architecture of NuxAI Memory Store: a self-hosted ASP.NET Core REST service that persists shared memory records in a local JSON file. It covers the runtime application and unit-test projects; it does not prescribe a future architecture or deployment topology.

## 📑 Table of Contents

- [Table of Contents](#table-of-contents)
- [Purpose](#purpose)
- [System Context](#system-context)
- [Architectural Style](#architectural-style)
- [Runtime Flow](#runtime-flow)
- [Components](#components)
- [Architectural Areas](#architectural-areas)
  - [HTTP API](#http-api)
  - [Application Service](#application-service)
  - [MCP Interface and Authentication](#mcp-interface-and-authentication)
  - [Persistence and Configuration](#persistence-and-configuration)
- [Data Architecture](#data-architecture)
- [Interfaces and Integrations](#interfaces-and-integrations)
- [Key Flows](#key-flows)
  - [Create Memory](#create-memory)
  - [Revise Memory](#revise-memory)
- [Cross-Cutting Concerns](#cross-cutting-concerns)
  - [Security and Privacy](#security-and-privacy)
  - [Error Handling](#error-handling)
  - [Observability](#observability)
  - [Configuration](#configuration)
  - [Concurrency and Resource Use](#concurrency-and-resource-use)
- [Dependency Direction and Rules](#dependency-direction-and-rules)
- [External Dependencies](#external-dependencies)
- [Deployment and Operations](#deployment-and-operations)
- [Compatibility Contracts](#compatibility-contracts)
- [Testing and Verification](#testing-and-verification)
- [Design Constraints](#design-constraints)
- [Extension Points](#extension-points)
  - [Memory Service and Repository](#memory-service-and-repository)
- [Architecture Decisions](#architecture-decisions)
- [Source Map](#source-map)
- [Related Documentation](#related-documentation)

## 🎯 Purpose

NuxAI Memory Store provides authenticated REST and MCP CRUD operations for a shared collection of memory records. This document identifies the inbound interfaces, OAuth and API-key trust boundaries, owning layers, persistence boundary, and contracts that contributors must preserve when changing the API, service logic, or operational configuration.

## 🌐 System Context

REST clients, including GPT Actions, issue HTTP requests to the service with the configured API key. When enabled, ChatGPT and other MCP clients issue Streamable HTTP requests to `/mcp` with OAuth bearer tokens from an external authority. The service validates the MCP token, authorises the required scope, records operation events, and uses the configured local filesystem for JSON persistence and optional file logging. The host, OAuth authority, and filesystem are separate trust boundaries: deployment personnel supply configuration and control access to persisted records and logs.

```mermaid
flowchart LR
    RestClient[REST client or GPT Action] -->|HTTPS /Memories and API key| Service[NuxAI Memory Store]
    McpClient[ChatGPT or MCP client] -->|HTTPS /mcp and OAuth bearer token| Service
    Service -->|OAuth discovery and token keys| Authority[External OAuth authority]
    Service -->|CRUD records| Store[(Configured JSON memory store)]
    Service -->|Structured operation events| Log[(Optional log file)]
    Operator[Deployment operator] -->|Configuration and API key| Service
```

The principal external boundaries are:
- **REST clients:** Invoke the `/Memories` HTTP contract and supply the shared API key; clients own request initiation and result handling.
- **MCP clients:** Invoke `/mcp` only when enabled and supply an OAuth bearer token with the required scope; the external authority owns token issuance.
- **OAuth authority:** Supplies OpenID Connect discovery and signing keys; the application validates tokens but does not issue them.
- **Local filesystem:** Stores the JSON collection and optional logs at configured paths; the deployment environment owns durability and access permissions.
- **Configuration and secret source:** ASP.NET Core configuration supplies store, logger, and API-key settings; deployment personnel own the genuine secret value.

## 🏗️ Architectural Style

The application is a layered ASP.NET Core HTTP service with REST and MCP inbound adapters. Controllers and MCP tools translate their respective contracts to the `IMemoryService` application boundary, `MemoryService` maps domain records and orchestrates repository operations, and NuciDAL's JSON repository owns file persistence. Composition occurs in the host startup path, which registers each application collaborator as a singleton and conditionally maps the OAuth-protected MCP endpoint.

```mermaid
flowchart TB
    Api[REST Controllers and DTOs] --> Service[IMemoryService / MemoryService]
    Mcp[MCP Tools and Results] --> Auth[OAuth resource protection]
    Auth --> Service
    Service --> Mapping[Memory Mapping]
    Service --> Repository[IFileRepository of NuxAiMemoryDataObject]
    Repository --> Json[JsonRepository and JSON file]
    Service --> Logger[ILogger / NuciLogger]
    Startup[Program, Startup, Service Collection] --> Api
    Startup --> Service
    Startup --> Repository
    Startup --> Logger
```

The principal architecture boundaries are:
- **REST API:** Depends on API request and response contracts, settings, and the service interface; it does not operate directly on the JSON repository.
- **MCP boundary:** Depends on MCP result models, `IMemoryService`, and OAuth resource-server configuration; it does not operate directly on the JSON repository.
- **Application service:** Depends on the repository and logger abstractions; it owns memory mapping and CRUD orchestration.
- **Persistence:** Receives `NuxAiMemoryDataObject` instances through `IFileRepository`; JSON file representation remains behind the repository interface.
- **Composition:** Binds configuration, configures middleware, creates an absent store, and selects concrete singleton implementations.

## 🔄 Runtime Flow

```mermaid
sequenceDiagram
    participant Host as ASP.NET Core Host
    participant Startup
    participant Controller as MemoriesController
    participant Service as MemoryService
    participant Repository as JSON Repository

    Host->>Startup: ConfigureServices
    Startup->>Startup: Bind settings and register singletons
    Host->>Startup: Configure
    Startup->>Startup: Create JSON store when absent
    Host->>Boundary: Route authenticated REST or MCP request
    Boundary->>Controller: Invoke REST action when applicable
    Boundary->>Service: Invoke CRUD operation
    Service->>Repository: Read or mutate data object
    Service->>Repository: SaveChanges for mutations
    Service-->>Controller: Return result or propagate exception
    Controller-->>Host: NuciAPI response
```

The principal runtime sequence is:
1. `Program` constructs and runs the default ASP.NET Core host with `Startup`.
2. `Startup` binds configuration, registers singleton services, creates the configured store when missing, and orders request logging and exception handling before endpoint routing.
3. A controller action delegates the authorised request to `IMemoryService`, which maps records, persists mutations through `IFileRepository`, and emits operation logs.

## 🧩 Components

| Component | Responsibility | Principal Dependencies | Lifetime or Ownership |
|-----------|----------------|------------------------|-----------------------|
| `Program` and `Startup` | Create and configure the web host, middleware pipeline, data-store initialisation, and routes. | ASP.NET Core, configuration, DI container | Host-owned for process lifetime |
| `MemoriesController` | Define `/Memories` operations, construct request/response DTOs, and pass API-key authorisation to NuciAPI. | `IMemoryService`, `SecuritySettings`, NuciAPI controller base | Controller activation is owned by ASP.NET Core |
| `MemoryService` | Log, map, and execute create, full-record and summary-only retrieve, revise, and delete operations. | `IFileRepository<NuxAiMemoryDataObject>`, `ILogger` | Singleton |
| `JsonRepository<NuxAiMemoryDataObject>` | Persist memory data objects at the configured JSON path. | NuciDAL, `DataStoreSettings` path | Singleton |
| `NuciLogger` | Emit structured lifecycle events for memory operations. | `NuciLoggerSettings` | Singleton |
| `MemoryTools` | Expose structured MCP read/write operations through `IMemoryService`. | MCP SDK, `IMemoryService` | SDK-created instances |
| `McpAuthenticationExtensions` | Conditionally configure JWT bearer validation, required scope and protected-resource metadata. | ASP.NET Core authentication, external OAuth authority | Composition-owned |
| `MemoryLanguageFilter` | Append the configured memory language requirement to the write tool descriptions when tools are listed. | MCP SDK request filters, `MemorySettings` | Composition-owned |
| `McpSettings` | Bind MCP enablement, authority, resource and required scope. | ASP.NET Core configuration | Singleton |
| `MemorySettings` | Bind the stored memory language and whether the write tool descriptions must demand it. | ASP.NET Core configuration | Singleton |

## 🗂️ Architectural Areas

### HTTP API

Paths:
- `NuxAiMemoryStore/Api/Controllers`
- `NuxAiMemoryStore/Api/Requests`
- `NuxAiMemoryStore/Api/Responses`

Responsibilities:
- Accept routes, request bodies, and collection pagination query parameters for memory CRUD operations, tag discovery, tag-filtered retrieval and regular-expression search.
- Convert domain models into the collection, individual read-response, batch read-response and tag-discovery contracts, including the transport paging metadata.

Boundary rules:
- Controllers invoke `IMemoryService`; persistence is not accessed directly.
- API-key authorisation is supplied to every controller action through the NuciAPI controller base.
- Collection reads bind `page` and `pageSize` from the query string, normalise omitted values from `MemoryLimits`, and reject values outside the configured range with HTTP 400.
- Batch reads flatten repeated and comma-separated `ids` query values, reject empty, blank or over-limit identifier lists with HTTP 400, and return the records with `count`, `missingIds` and `omittedIds`.
- Tag discovery binds the shared pagination query contract, rejects invalid page values with HTTP 400, and returns distinct tags with `count`, page metadata and continuation fields.
- Tag-filtered reads bind the tag from the route and the pagination query contract, reject malformed tags with HTTP 400, and reuse the full-memory and summary collection responses without introducing new response types.
- Search reads bind the required `pattern` and the pagination query contract, materialise the matching page inside the action before building the response, and reject blank, over-length, invalid or timed-out patterns with HTTP 400; they reuse the full-memory and summary collection responses without introducing new response types.

### Application Service

Paths:
- `NuxAiMemoryStore/Service`
- `NuxAiMemoryStore/Logging`

Responsibilities:
- Own CRUD orchestration, domain model representation, data-object mapping, and structured operation logging.
- Preserve the existing record's creation timestamp during revision.
- Return budget-aware pages for full records, summary-only projections, distinct tag discovery,
  exact tag-filtered retrieval and regular-expression search; summary, tag and summary-search pages
  charge the `maxSummaryPageCharacters` budget and never expose record content.
- Retrieve multiple records by identifier in request order, separating unknown identifiers from
  records omitted by the response budget.
- Evaluate regular-expression search eagerly inside the service over one store snapshot, matching
  full records against content, summary or tags and summary projections against summary or tags only;
  the pattern's length and match timeout are bounded by `maxSearchPatternLength` and
  `searchTimeoutMilliseconds`, and invalid or timed-out patterns surface as argument failures.

Boundary rules:
- `MemoryService` uses repository and logger interfaces, not a concrete JSON store.
- Mapping between `NuxAiMemory` and `NuxAiMemoryDataObject` is internal to the service area.

### MCP Interface and Authentication

Paths:
- `NuxAiMemoryStore/Mcp`
- `NuxAiMemoryStore/Configuration/McpSettings.cs`

Responsibilities:
- Expose ten structured tools over stateless Streamable HTTP at `/mcp`.
- Validate OAuth bearer tokens and the configured scope, and publish protected-resource metadata.

Boundary rules:
- The endpoint is mapped only when `McpSettings:IsEnabled` is true.
- MCP uses the external OAuth authority; the application does not issue tokens or accept the REST API key.
- Tools depend on `IMemoryService`, not repositories.
- A list-tools request filter appends the configured memory language requirement to the `memory_add` and `memory_update` descriptions; it names content, summary, tags and source. It also requires the configured language for tag inputs on `memory_get_by_tag` and `memory_get_summaries_by_tag`, and search terms on `memory_search` and `memory_search_summaries`. All requirements are withdrawn when `MemorySettings:IsLanguageEnforced` is false.
- Read tools, including the summary-only `memory_get_summaries` and `memory_get_summaries_by_tag`, the tag-only `memory_get_tags`, and the tag-filtered `memory_get_by_tag`, return budget-aware pages and never expose fields beyond their documented contract.

### Persistence and Configuration

Paths:
- `NuxAiMemoryStore/DataAccess`
- `NuxAiMemoryStore/Configuration`
- `NuxAiMemoryStore/ServiceCollectionExtensions.cs`

Responsibilities:
- Define the persisted data object and bind security, data-store, memory-language, and logger settings.
- Select NuciDAL JSON persistence and logging implementations during composition.

Boundary rules:
- The configured store path is consumed when registering the JSON repository.
- Settings are bound and registered once during startup; the application does not implement runtime configuration reload.

## 💾 Data Architecture

`NuxAiMemory` is the domain representation used by the service and read responses. `NuxAiMemoryDataObject` is the persistence representation used by NuciDAL. The mapping serialises timestamps in an explicit round-trip date-time format, retaining a nullable updated timestamp, and normalises a missing summary to an empty string. Creation assigns a generated GUID string and current local timestamp through the domain-model defaults; revision obtains the existing record to retain its creation timestamp, while the controller supplies the current local revision timestamp. The service validates content and summary lengths against the configured limits before persisting; the checks are write-time only, so lowering a limit never makes stored records unreadable.

The application creates a missing store directory and an empty JSON array during startup. It owns neither file retention nor migration; those remain deployment responsibilities and no schema-version mechanism is implemented.

```mermaid
flowchart LR
    Request[Create or revise request] --> Domain[NuxAiMemory]
    Domain --> Mapping[Mapping extensions]
    Mapping --> DataObject[NuxAiMemoryDataObject]
    DataObject --> Repository[NuciDAL JsonRepository]
    Repository --> File[(JSON array)]
    File --> Repository
    Repository --> Mapping
    Mapping --> Response[Read response]
```

| Data or Store | Owner | Representation and Storage | Lifecycle or Consistency |
|---------------|-------|----------------------------|--------------------------|
| `NuxAiMemory` | Application service | In-memory domain model with identifier, timestamps, content, summary, source, and decimal confidence | Created with default identifier and creation time; revision preserves creation time |
| `NuxAiMemoryDataObject` | Persistence boundary | NuciDAL entity with string timestamps in the configured JSON file | Written on each create, revise, or delete through `SaveChanges` |
| Memory-store file | Deployment environment | JSON array at `dataStoreSettings.memoryStorePath` | Initialised when absent; retained until deleted or replaced externally |
| MCP token claims | Authentication middleware | Process memory during request validation; never persisted by this application | Request lifetime |

## 🔌 Interfaces and Integrations

| Interface or Integration | Direction | Contract | Owner | Failure Semantics |
|--------------------------|-----------|----------|-------|-------------------|
| Memory REST API | Inbound | `POST`, `GET`, `PUT`, and `DELETE` routes beneath `/Memories`, including budget-paginated tag discovery; shared API key | `MemoriesController` | NuciAPI request processing handles the controller boundary; service exceptions propagate to exception-handling middleware |
| MCP Streamable HTTP | Inbound | Stateless JSON-RPC at `/mcp`; OAuth bearer token and required scope | `MemoryTools` and MCP SDK | Missing/invalid tokens receive 401; insufficient scope receives 403; tool/service failures become protocol errors |
| OAuth authority | Outbound | OpenID Connect discovery and signing keys | `McpAuthenticationExtensions` | Startup/token validation fails when required HTTPS provider configuration is invalid or unavailable |
| `IFileRepository<NuxAiMemoryDataObject>` | Outbound | NuciDAL repository operations: add, get, get all, update, remove, save changes | `MemoryService` | Repository exceptions are logged and rethrown by the service |
| JSON file persistence | Outbound | NuciDAL `JsonRepository` at the configured path | Composition and repository | File creation occurs at startup; later repository failures are propagated |
| Structured logging | Outbound | NuciLog operation/status events with optional file output | `MemoryService` | Logging occurs before and after service operations; logger failure handling is not defined by this repository |
| MCP SDK | Inbound adapter | Tool discovery, JSON-RPC dispatch and stateless Streamable HTTP | `ServiceCollectionExtensions`, `Startup` and `MemoryTools` | Protocol errors and transport responses are SDK-owned; integration tests verify authentication and client connection behavior |

## 🔀 Key Flows

### Create Memory

```mermaid
sequenceDiagram
    participant Client
    participant Controller as MemoriesController
    participant Service as MemoryService
    participant Repository
    participant Log as ILogger

    Client->>Controller: POST /Memories
    Controller->>Service: Create(new NuxAiMemory)
    Service->>Log: CreateMemory started
    Service->>Repository: Add(mapped data object)
    Service->>Repository: SaveChanges
    Service->>Log: CreateMemory success
    Service-->>Controller: Complete
    Controller-->>Client: NuciAPI success response
```

The controller deliberately constructs a fresh domain model rather than transferring a request identifier. The domain model supplies the identifier and creation time, and the service commits the mapped record in the same operation. A repository exception is recorded as a failure and rethrown.

### Revise Memory

```mermaid
sequenceDiagram
    participant Client
    participant Controller as MemoriesController
    participant Service as MemoryService
    participant Repository

    Client->>Controller: PUT /Memories
    Controller->>Service: Update(memory with current revision time)
    Service->>Repository: Get(existing identifier)
    Repository-->>Service: Existing data object
    Service->>Service: Preserve creation time
    Service->>Repository: Update(mapped data object)
    Service->>Repository: SaveChanges
    Service-->>Client: NuciAPI success response
```

Revision is ordered as retrieval, creation-time preservation, update, then save. An unknown identifier or any persistence failure interrupts the flow; the service logs it and rethrows it to the middleware boundary.

## 🧵 Cross-Cutting Concerns

### Security and Privacy

REST actions use the shared API key. The optional MCP boundary uses OAuth bearer validation for issuer, audience, expiration, signature and the configured scope. Protected-resource metadata is public so clients can discover the external authorization server. The application is a resource server, not an authorization server, and does not provide per-user memory isolation.

Every memory action creates `NuciApiAuthorisation.ApiKey` from `SecuritySettings.ApiKey` and gives it to `ProcessRequest`. The API key is a shared secret supplied through the application configuration contract. Memory content, source, confidence, identifiers, and operation counts may reach the JSON store and structured logs; deployment personnel must restrict filesystem access and provide secrets outside source control.

### Error Handling

`MemoryService` catches exceptions around each repository operation, writes a failure log event, and rethrows the original exception. `Startup` installs NuciAPI exception handling before routing, so translated HTTP failures are owned by that middleware rather than service code. The repository has no retry, fallback, transaction, or compensation logic in this project.

### Observability

`MemoryService` emits started, success, and failure events using `NuxAiMemoryStoreOperation` and `NuxAiMemoryStoreLogInfoKey`. Logged context includes operation identifiers and, for several operations, content, source, confidence, or result count. NuciLogger file output is controlled by configuration. No metrics, traces, health checks, or retention policy are implemented by this repository.

### Configuration

| Configuration Area | Source | Responsibility | Override or Secret Policy |
|--------------------|--------|----------------|---------------------------|
| `mcpSettings` | ASP.NET Core configuration, with disabled defaults in `appsettings.json` | MCP endpoint enablement, OAuth authority, resource audience and scope | Enable only with HTTPS authority/resource values; provider setup is external |
| `securitySettings` | ASP.NET Core configuration, with a template in `appsettings.json` | Shared API key for controller authorisation | Provide the genuine value from a trusted deployment secret source; do not commit it |
| `memorySettings` | ASP.NET Core configuration, defaulting to British English | Language stored memories must use and whether the write tool descriptions demand it | Bound once at startup; advisory only and not enforced in code |
| `dataStoreSettings` | ASP.NET Core configuration | JSON memory-store path | Bound once at startup; path may be relative to the process working directory |
| `nuciLoggerSettings` | ASP.NET Core configuration | NuciLogger file destination and file-output activation | Bound once at startup; log location must be writable when file output is active |

### Concurrency and Resource Use

The repository, service, settings, and logger are registered as singletons. The application defines no explicit locking, request queue, transaction boundary, cache, or resource limit around its shared file repository. Concurrent write behaviour is therefore an integration property of NuciDAL's JSON repository and requires verification before relying on multi-writer deployment behaviour.

## 🧭 Dependency Direction and Rules

Dependencies proceed from HTTP contracts to the service abstraction, then from the service to logging and repository abstractions, and finally to concrete infrastructure selected in composition. The domain model and mapping do not depend on controller implementation; API response models depend on the domain model.

```mermaid
flowchart LR
    Api[API] --> Contract[IMemoryService]
    Contract --> Service[MemoryService]
    Service --> RepositoryContract[IFileRepository]
    Service --> LoggingContract[ILogger]
    Composition[Composition Root] --> Service
    Composition --> RepositoryImplementation[JsonRepository]
    Composition --> LoggingImplementation[NuciLogger]
    RepositoryImplementation --> RepositoryContract
    LoggingImplementation --> LoggingContract
```

The principal dependency rules are:
- Controllers may depend on `IMemoryService`, settings, and HTTP DTOs; direct repository use is prohibited by the current layering.
- `MemoryService` may depend on `IFileRepository<NuxAiMemoryDataObject>` and `ILogger`, while concrete infrastructure is registered only in the composition root.
- `NuxAiMemoryDataObject` remains the persistence boundary; API request and response DTOs must not become repository entities.

## 📦 External Dependencies

| Dependency | Responsibility | Integration Boundary | Architectural Consequence |
|------------|----------------|----------------------|---------------------------|
| ASP.NET Core | Process hosting, routing, controllers, configuration, middleware, and DI | `Program` and `Startup` | Service lifecycle and HTTP pipeline follow the ASP.NET Core hosting model |
| NuciAPI packages | Controller processing, API-key authorisation, request logging, exception handling, and success responses | `MemoriesController` and `Startup` | HTTP behaviour and error translation depend on NuciAPI contracts |
| NuciDAL | File repository abstraction and JSON-backed repository implementation | `ServiceCollectionExtensions` and `MemoryService` | Persistent state is a local JSON file accessed through `IFileRepository` |
| NuciLog | Logging abstractions, configuration, statuses, and concrete logger | `MemoryService` and `ServiceCollectionExtensions` | Service operations emit structured lifecycle records |

## 🚀 Deployment and Operations

NuxAI Memory Store runs as one self-hosted ASP.NET Core process. It requires a reachable HTTP endpoint, a configured API key, and write access to the directory holding the JSON store; optional log output additionally requires write access to its configured log path. The process creates a missing store at startup but does not manage backups, replication, high availability, or cross-instance synchronisation.

| Concern | Current Design | Architectural Consequence |
|---------|----------------|---------------------------|
| Process topology | One ASP.NET Core web host | Availability and scaling are controlled outside this repository |
| Persistent state | Single local JSON file | Deployments must preserve the configured file separately from application replacement |
| Store initialisation | Startup creates missing directory and writes `[]` for an absent file | The process identity requires filesystem create and write permission at startup |
| Release automation | Published GitHub Releases trigger `.github/workflows/github-release.yml`, which downloads and executes an external .NET release helper | Maintainers must review the referenced deployment helper before publishing a release |

## 🛡️ Compatibility Contracts

| Contract | Owner | Invariant | Verification | Change Policy |
|----------|-------|-----------|--------------|---------------|
| Memory HTTP routes | `MemoriesController` | CRUD operations remain exposed under `/Memories`; `GET /Memories` returns a budget-safe page with `count`, `page`, `pageSize`, `totalCount`, `totalPages`, `hasMore` and `nextPage`, ordered by revision time then creation time; `GET /Memories/batch` returns the requested records with `count`, `missingIds` and `omittedIds`; `GET /Memories/tags` returns budget-paginated distinct tags | API-response unit tests cover response shape and paging metadata; service pagination tests cover page budgets; integration tests cover query binding, validation, batch retrieval, tag discovery and cross-page ordering | Treat route and response changes as public API changes |
| Persisted timestamp format | Service mapping | Timestamps use `yyyy-MM-ddTHH:mm:ss.fffffffK`; the updated timestamp may be null | `MemoryServiceTests` verifies domain mapping of timestamps | Preserve readability of existing JSON records or provide an explicit data migration |
| Revision semantics | `MemoryService` | Revision retains the existing creation timestamp and stores the supplied revision timestamp | `MemoryServiceTests` verifies creation-time preservation | Maintain this invariant for any alternative repository or service implementation |
| Shared API-key authorisation | `MemoriesController` | Every action passes the configured API-key authorisation to NuciAPI | Manual authenticated and unauthenticated endpoint verification | Treat a change in credential shape or scope as an API security change |

## ✅ Testing and Verification

`NuxAiMemoryStore.UnitTests` uses NUnit and Moq to verify `MemoryService` calls and mapping, timestamp preservation, repository exception propagation, page budgets, and API response fields. `NuxAiMemoryStore.IntegrationTests` hosts the service with `WebApplicationFactory` to verify real HTTP behaviour: authentication, CRUD persistence through NuciDAL, configured limits, legacy store compatibility, pagination budgets and validation. `NuxAiMemoryStore.ArchitectureTests` enforces the layer and source conventions. This repository contains no concurrent-write or large-dataset performance tests.

Execute the principal automated verification with:

```bash
dotnet test --verbosity normal
```

The GitHub Actions workflow performs `dotnet restore`, `dotnet build --no-restore`, and a no-build test command for pushes and pull requests to `master`.

## ⚠️ Design Constraints

- **Single local store:** All records reside in one configured JSON file; durability, backup, and deployment replacement procedures are external operational responsibilities.
- **Shared-secret authorisation:** One API key controls every memory operation; no roles, tenants, or scoped permissions are implemented.
- **Budgeted collection reads:** The collection route returns one budget-safe page (`maxFullMemoryPageCharacters`, `defaultPageSize`, `maxPageSize`) with paging metadata and provides no filtering parameters. The tags route returns distinct tags in pages bounded by `maxSummaryPageCharacters`. The batch route is unpaginated but bounded by `maxBatchIdentifiers` and `maxResponseCharacters`, returning existing records withheld by the budget in `omittedIds`. The search routes return budget-safe pages bounded by `maxSearchPatternLength` and `searchTimeoutMilliseconds`.
- **No configured retention:** Memory records remain until deletion, and logger retention is external to the application.
- **Singleton file infrastructure:** Shared services rely on the repository implementation for concurrent file access semantics; the application adds no coordination.
- **Immutable startup settings:** Settings are bound into singleton instances during startup, so configuration changes require a process restart.

## 🔧 Extension Points

### Memory Service and Repository

1. Implement or revise `IMemoryService` or `IFileRepository<NuxAiMemoryDataObject>` as appropriate.
2. Register the concrete implementation in `AddCustomServices` within `ServiceCollectionExtensions`.
3. Add unit and integration verification for CRUD, timestamp, persistence, and error-propagation contracts.

Alternative repository implementations must preserve the data-object identifier and timestamp contract, and alternative service implementations must preserve the CRUD behaviour exposed by `MemoriesController`. The registered lifetime must be selected deliberately because the current implementations are singletons.

## 📝 Architecture Decisions

| Decision | Rationale | Consequence | Record |
|----------|-----------|-------------|--------|
| Use a JSON-backed file repository | The service persists shared memories without a database dependency. | Durable state is local-file dependent and operationally managed. | Documented here |
| Use a layered controller-service-repository structure | HTTP processing, memory operations, and persistence are separated through explicit interfaces. | Controllers do not directly own persistence, and infrastructure can be replaced at composition. | Documented here |
| Preserve creation time on revision | A revision represents a modification of the existing memory rather than a new record. | `Update` must retrieve the existing record before saving. | Documented here |

## 🗺️ Source Map

| Area | Path |
|------|------|
| Host composition and middleware | [NuxAiMemoryStore/Program.cs](NuxAiMemoryStore/Program.cs), [NuxAiMemoryStore/Startup.cs](NuxAiMemoryStore/Startup.cs), [NuxAiMemoryStore/ServiceCollectionExtensions.cs](NuxAiMemoryStore/ServiceCollectionExtensions.cs) |
| HTTP contracts | [NuxAiMemoryStore/Api](NuxAiMemoryStore/Api) |
| Application service and domain mapping | [NuxAiMemoryStore/Service](NuxAiMemoryStore/Service) |
| Persistence model and settings | [NuxAiMemoryStore/DataAccess](NuxAiMemoryStore/DataAccess), [NuxAiMemoryStore/Configuration](NuxAiMemoryStore/Configuration) |
| Service and response tests | [NuxAiMemoryStore.UnitTests](NuxAiMemoryStore.UnitTests) |
| Continuous integration | [.github/workflows/dotnet.yml](.github/workflows/dotnet.yml) |
| Release packaging | [.github/workflows/github-release.yml](.github/workflows/github-release.yml) |

## 📚 Related Documentation

- [README.md](README.md) contains installation, configuration, HTTP usage, privacy, deployment, and release guidance.
- [LICENSE](LICENSE) defines the GNU General Public License v3.0 terms for the repository.
