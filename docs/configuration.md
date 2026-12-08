# Configuration Reference

This document provides complete reference for all configuration settings in NuxAI Memory Store.

## Configuration Sources

Settings are loaded through ASP.NET Core configuration providers in standard precedence order:
1. `appsettings.json` (application defaults)
2. `appsettings.{Environment}.json` (environment-specific)
3. Environment variables
4. Command-line arguments
5. User secrets (development)
6. Azure Key Vault, HashiCorp Vault, etc. (if configured)

## Settings Classes

### McpSettings

**Configuration Section:** `mcpSettings`

MCP is disabled by default. When enabled, `/mcp` requires signed bearer access tokens from an external OAuth authorization server. REST authentication remains unchanged.

| Property | Default | Description |
|----------|---------|-------------|
| IsEnabled | `false` | Enables the protected MCP endpoint |
| Authority | Empty | HTTPS issuer URL with OpenID Connect discovery and signing keys |
| Resource | Empty | Public HTTPS MCP resource URL, also the required token audience |
| RequiredScope | `memories` | Required space-delimited `scope` or `scp` claim value |

Environment variables are `McpSettings__IsEnabled`, `McpSettings__Authority`, `McpSettings__Resource`, and `McpSettings__RequiredScope`. HTTPS authority/resource URLs and a non-blank scope are required when enabled. Invalid configuration prevents startup.

Tokens must have a valid issuer, audience, signature and expiration. Missing or invalid tokens receive HTTP 401 with protected-resource discovery; authenticated tokens without the required scope receive HTTP 403. Discovery is public at `/.well-known/oauth-protected-resource/mcp`.

This application is a resource server, not an authorization server. Configure the external provider and ChatGPT client separately. All authorized clients share the same memory store; there is no per-user isolation. Provider onboarding and deployed ChatGPT verification remain pending.

### SecuritySettings

**Configuration Section:** `securitySettings`

| Property | Type | Default | Required | Description |
|----------|------|---------|----------|-------------|
| ApiKey | string | None (template: `[[NUXAI_MEMORY_STORE_API_KEY]]`) | Yes | Shared secret for API authentication |

**Environment Variable:** `SecuritySettings__ApiKey`

**Notes:**
- The template value in `appsettings.json` is not a usable key
- Must be provided via environment variable or secret provider in production
- Used by all `/Memories` endpoints for authorization
- No roles, scopes, or multiple keys supported

---

### DataStoreSettings

**Configuration Section:** `dataStoreSettings`

| Property | Type | Default | Required | Description |
|----------|------|---------|----------|-------------|
| MemoryStorePath | string | `Data/memories.json` | Yes | Path to JSON memory store file |

**Environment Variable:** `DataStoreSettings__MemoryStorePath`

**Path Resolution:**
- Relative paths are resolved from the application working directory
- Absolute paths are used as-is
- Parent directory is created automatically at startup if missing
- File is initialized with `[]` (empty JSON array) if missing

**Example Values:**
```json
"Data/memories.json"                    // Relative to working directory
"/var/lib/nuxai-memory-store/memories.json"  // Absolute Linux path
"C:\\Data\\nuxai-memory-store\\memories.json"  // Absolute Windows path
```

---

### LimitsSettings

**Configuration Section:** `limitsSettings`

Bounds the size, count and timing ceilings applied to memory payloads, pages, batches and search inputs. Defaults are derived from ChatGPT response budgets (an 8,000-token response cap, with a conservative 3 characters per token), so a full-memory page fits inside a single response.

| Property | Type | Default | Description |
|----------|------|---------|-------------|
| MaxContentLength | integer | `20000` | Maximum characters accepted for a memory `content` |
| MaxSummaryLength | integer | `512` | Maximum characters accepted for a memory `summary` |
| MaxResponseCharacters | integer | `24000` | Maximum estimated characters returned by any single response |
| MaxFullMemoryPageCharacters | integer | `21000` | Estimated character budget for one page of full memories |
| MaxSummaryPageCharacters | integer | `9000` | Estimated character budget for one page of summaries |
| RecordMetadataReserveCharacters | integer | `256` | Estimated metadata overhead added per record when budgeting pages |
| MaxTagsPerMemory | integer | `20` | Maximum tags accepted on a memory |
| MaxTagLength | integer | `64` | Maximum characters in a single tag |
| DefaultPageSize | integer | `50` | Page size used when a request does not specify one |
| MaxPageSize | integer | `200` | Largest accepted page size |
| MaxBatchIdentifiers | integer | `100` | Maximum identifiers accepted in one batch request, after de-duplication |
| MaxSearchPatternLength | integer | `256` | Maximum characters accepted in a regular-expression search pattern |
| SearchTimeoutMilliseconds | integer | `200` | Regular-expression match timeout |

**Environment Variables:** every property maps through the `LimitsSettings__` prefix, for example `LimitsSettings__MaxSummaryLength` and `LimitsSettings__MaxPageSize`.

**Validation Rules:**
- Every limit must be greater than zero
- `DefaultPageSize` must not exceed `MaxPageSize`
- `MaxFullMemoryPageCharacters` and `MaxSummaryPageCharacters` must not exceed `MaxResponseCharacters`
- `MaxContentLength + RecordMetadataReserveCharacters` must not exceed `MaxFullMemoryPageCharacters`, so a single memory always fits inside one page
- `SearchTimeoutMilliseconds` must be between `1` and `5000` inclusive

Invalid values throw `InvalidOperationException` during startup and the application does not start. Raising `MaxContentLength` therefore requires raising the page and response budgets in step. The limits are read once at startup; changing them requires an application restart.

**Enforcement:**
- Limits are enforced when memories are written; reads never reject a stored record for exceeding a limit
- Lowering a limit is safe for existing data: records stored under an earlier configuration remain readable
- Over-limit values are rejected rather than truncated

---

### MemorySettings

**Configuration Section:** `memorySettings`

Controls the language in which stored memories must be written. The requirement is advisory: the server appends it to the `memory_add` and `memory_update` tool descriptions when listing MCP tools, and nothing is enforced in code.

| Property | Type | Default | Description |
|----------|------|---------|-------------|
| Language | string | `British English` | Language named in the write tool descriptions; content, summary, tags and source must all use it |
| IsLanguageEnforced | boolean | `true` | Appends the language requirement to the `memory_add` and `memory_update` descriptions |

**Environment Variables:** `MemorySettings__Language` and `MemorySettings__IsLanguageEnforced`.

When `IsLanguageEnforced` is `true`, `Language` must be non-blank; a blank value prevents startup. When enforcement is `false`, the language requirement is withdrawn from the tool descriptions and `Language` may be blank.

---

### NuciLoggerSettings

**Configuration Section:** `nuciLoggerSettings`

| Property | Type | Default | Required | Description |
|----------|------|---------|----------|-------------|
| LogFilePath | string | `logfile.log` | When file output enabled | Path to structured log file |
| IsFileOutputEnabled | boolean | `true` | Yes | Enable/disable file logging |

**Environment Variables:**
- `NuciLoggerSettings__LogFilePath`
- `NuciLoggerSettings__IsFileOutputEnabled`

**Path Resolution:**
- Same rules as `MemoryStorePath` (relative to working directory or absolute)
- File is created automatically when logging occurs
- No automatic log rotation or retention

**Log Format:**
Structured log entries include:
- Operation name (CreateMemory, GetMemory, GetMemories, GetMemoriesByIds, GetMemorySummaries, GetMemoriesByTag, GetMemorySummariesByTag, GetTags, SearchMemories, SearchMemorySummaries, UpdateMemory, DeleteMemory)
- Status (Started, Success, Failure)
- Context: memory ID, content, source, confidence, count
- Exception details on failure

---

## Complete appsettings.json Example

```json
{
  "securitySettings": {
    "apiKey": "your-secure-api-key-here"
  },
  "dataStoreSettings": {
    "memoryStorePath": "Data/memories.json"
  },
  "memorySettings": {
    "language": "British English",
    "isLanguageEnforced": true
  },
  "limitsSettings": {
    "maxContentLength": 20000,
    "maxSummaryLength": 512,
    "maxResponseCharacters": 24000,
    "maxFullMemoryPageCharacters": 21000,
    "maxSummaryPageCharacters": 9000,
    "recordMetadataReserveCharacters": 256,
    "maxTagsPerMemory": 20,
    "maxTagLength": 64,
    "defaultPageSize": 50,
    "maxPageSize": 200,
    "maxBatchIdentifiers": 100,
    "maxSearchPatternLength": 256,
    "searchTimeoutMilliseconds": 200
  },
  "nuciLoggerSettings": {
    "logFilePath": "logfile.log",
    "isFileOutputEnabled": true
  }
}
```

---

## Environment Variable Reference

| Environment Variable | Maps To | Example |
|---------------------|---------|---------|
| `SecuritySettings__ApiKey` | `securitySettings.apiKey` | `sk-abc123...` |
| `DataStoreSettings__MemoryStorePath` | `dataStoreSettings.memoryStorePath` | `/data/memories.json` |
| `MemorySettings__Language` | `memorySettings.language` | `British English` |
| `MemorySettings__IsLanguageEnforced` | `memorySettings.isLanguageEnforced` | `true` |
| `LimitsSettings__MaxContentLength` | `limitsSettings.maxContentLength` | `20000` |
| `LimitsSettings__MaxSummaryLength` | `limitsSettings.maxSummaryLength` | `512` |
| `LimitsSettings__MaxPageSize` | `limitsSettings.maxPageSize` | `200` |
| `NuciLoggerSettings__LogFilePath` | `nuciLoggerSettings.logFilePath` | `/var/log/nuxai-memory-store.log` |
| `NuciLoggerSettings__IsFileOutputEnabled` | `nuciLoggerSettings.isFileOutputEnabled` | `false` |

Every other `limitsSettings` property maps the same way through the `LimitsSettings__` prefix.

---

## Configuration Binding Behavior

- Settings are bound **once at startup** to singleton instances
- Changes to configuration files or environment variables **require application restart**
- No hot-reload or `IOptionsMonitor` is implemented
- Binding uses `configuration.Bind()` which is case-insensitive for keys

---

## Secret Management

### Development
```bash
# User secrets (recommended for development)
dotnet user-secrets set "SecuritySettings__ApiKey" "dev-api-key"
dotnet user-secrets set "DataStoreSettings__MemoryStorePath" "Data/dev-memories.json"
```

### Production
Use your platform's secret management:
- **Docker:** `--env SecuritySettings__ApiKey=$(cat /run/secrets/api_key)`
- **Kubernetes:** Secret mounted as environment variable
- **systemd:** `Environment=SecuritySettings__ApiKey=...` in service unit
- **Azure App Service:** Application Settings
- **AWS:** Parameter Store / Secrets Manager

### Never Commit Secrets
- The committed `appsettings.json` contains only template values
- Add `appsettings.*.json` to `.gitignore` if using local overrides
- Rotate keys if accidentally committed

---

## Validation

TheMemorySettings`: Throws `InvalidOperationException` when `IsLanguageEnforced` is `true` and `Language` is blank
- ` application performs minimal validation at startup:
- `MemoryStorePath`: Throws `ArgumentException` if null/whitespace
- `LimitsSettings`: Throws `InvalidOperationException` when a limit is not positive or when a page, response-budget or content-fit relationship is violated
- `ApiKey`: No validation; empty key allows unauthenticated access
- `LogFilePath`: No validation; failures surface on first log write

---

## Configuration for Testing

Integration tests use in-memory configuration:
```csharp
configurationBuilder.AddInMemoryCollection(new Dictionary<string, string>
{
    ["SecuritySettings:ApiKey"] = "integration-test-api-key",
    ["DataStoreSettings:MemoryStorePath"] = "/tmp/test/memories.json",
    ["LimitsSettings:MaxSummaryLength"] = "512",
    ["NuciLoggerSettings:IsFileOutputEnabled"] = "false"
});
```

Unit tests mock `IFileRepository` and `ILogger` directly, bypassing configuration.