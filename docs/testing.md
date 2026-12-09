# Testing Reference

This document describes the testing strategy, structure, and conventions for NuxAI Memory Store.

## Test Projects

| Project | Framework | Purpose |
|---------|-----------|---------|
| `NuxAiMemoryStore.UnitTests` | NUnit 5.0 + Moq | Unit tests for service logic and response DTOs |
| `NuxAiMemoryStore.IntegrationTests` | NUnit 5.0 + WebApplicationFactory | End-to-end HTTP API tests with real middleware |

---

## Unit Tests

### Structure

```
NuxAiMemoryStore.UnitTests/
├── Api/
│   ├── Requests/
│   │   ├── CreateMemoryRequestTests.cs  # Dynamic request length and tag validation guard
│   │   ├── GetMemoriesBatchRequestTests.cs # Batch identifier splitting, trimming and validation
│   │   ├── SearchMemoriesRequestTests.cs # Search pattern validation for full and summary search
│   │   └── UpdateMemoryRequestTests.cs # Update tag validation
│   └── Responses/
│       ├── GetMemoryResponseTests.cs      # Single memory response DTO, including tags
│       ├── GetMemoriesResponseTests.cs    # Collection response DTO (ordering, count, paging metadata)
│       ├── GetMemoriesBatchResponseTests.cs # Batch response DTO (count, missingIds, omittedIds)
│       ├── GetMemorySummariesResponseTests.cs # Summary collection response DTO
│       ├── GetMemorySummaryResponseTests.cs # Single summary response DTO, including tags
│       └── GetTagsResponseTests.cs         # Tag collection response DTO and pagination metadata
├── Configuration/
│   └── LimitsSettingsTests.cs         # Limits binding and startup validation
├── Mcp/
│   └── MemoryToolsTests.cs            # MCP tool behaviour, summary, tag, tag-filtered, batch and search validation, pagination, retrieval and serialisation contract
└── Service/
    ├── MemoryPaginationTests.cs       # Service page budgets and metadata
    ├── MemorySearchTests.cs           # Regex search over content, summary and tags, and summary-only search
    ├── MemoryServiceTests.cs          # MemoryService CRUD, mapping, error propagation and operation logging
    ├── MemorySummaryRetrievalTests.cs # Summary projection, budget paging and legacy records
    └── MemoryTagRetrievalTests.cs     # Tag-filtered full and summary retrieval
```

### Test Patterns

#### Given/When/Then Naming

```csharp
[Test]
public void GivenValidMemory_WhenCreating_ThenRepositoryAddIsCalledWithCorrectData()
```

#### Arrange/Act/Assert with Moq

```csharp
[Test]
public void GivenValidMemory_WhenCreating_ThenRepositorySaveChangesIsCalled()
{
    // Arrange
    service.Create(BuildTestMemory());

    // Assert
    repositoryMock.Verify(r => r.SaveChanges(), Times.Once);
}
```

#### Exception Propagation Tests

```csharp
[Test]
public void GivenRepositoryThrowsOnAdd_WhenCreating_ThenExceptionIsRethrown()
{
    repositoryMock
        .Setup(r => r.Add(It.IsAny<NuxAiMemoryDataObject>()))
        .Throws<InvalidOperationException>();

    Assert.That(
        () => service.Create(BuildTestMemory()),
        Throws.TypeOf<InvalidOperationException>());
}
```

### Key Test Coverage Areas

#### MemoryServiceTests.cs

| Category | Tests |
|----------|-------|
| **Create** | Repository Add called with correct data, Summary defaults to empty, SaveChanges called, CreatedTimestamp set, configurable content/summary length validation before repository access, exception rethrow on Add, exception rethrow on SaveChanges |
| **Get(id)** | Id mapped, Content mapped, Summary mapped and legacy-null normalisation, Source mapped, Confidence mapped, CreatedDateTime mapped, UpdatedDateTime null handling, UpdatedDateTime mapped, exception rethrow |
| **Get(ids)** | Request-order results, duplicate and case-insensitive de-duplication, missing IDs, blank and empty validation, configured identifier limit, response-budget omissions, failure logging and bounded count logging |
| **Get()** | Count correct, each memory mapped, empty collection, unpaged call still returns every memory, exception rethrow |
| **GetTags** | Distinct ordinal tag discovery, legacy empty tags, budget and page-size grouping, continuation metadata, repository failure logging and bounded count/page metadata logging |
| **GetByTag / GetSummariesByTag** | Exact-token matching, normalisation, substring exclusion, canonical ordering, pagination totals, summary-only projection, legacy empty tags and bounded tag/count logging |
| **Search / SearchSummaries** | Content, summary and tag matches for full search; summary and tag matches only for summary search with content exclusion; case-insensitive matching; regex metacharacters; canonical ordering and pagination totals; blank, over-length and invalid patterns rejected; match timeout enforced with default and custom timeouts; legacy empty summaries excluded; bounded pattern-length/count logging without content |
| **Update** | Repository Update called with correct data, SaveChanges called, CreatedDateTime preserved, UpdatedTimestamp set, exception rethrow on Update, exception rethrow on Get during update |
| **Delete** | Repository Remove called with correct ID, SaveChanges called, exception rethrow on Remove, exception rethrow on SaveChanges after Remove |

#### GetMemoryResponseTests.cs

| Category | Tests |
|----------|-------|
| **Constructor** | Id set, CreatedDateTime formatted, UpdatedDateTime formatted (with value), UpdatedDateTime null handling, Content set, Summary set/default, Tags mapped, Source set, Confidence set, Confidence boundary values (0.0, 0.5, 1.0), Empty Content, Empty Source |

#### GetMemorySummariesResponseTests.cs

| Category | Tests |
|----------|-------|
| **Constructor** | Summary fields, tags and pagination metadata map correctly |
| **Serialisation** | Summary records exclude `content`, `source` and `confidence` |
| **Empty result** | Empty summaries have zero count and totals |

#### GetMemorySummaryResponseTests.cs

| Category | Tests |
|----------|-------|
| **Constructor** | Summary fields, tags and empty-tag defaults map correctly |

#### GetTagsResponseTests.cs

| Category | Tests |
|----------|-------|
| **Constructor** | Tags and pagination metadata map correctly; empty results have zero count and totals |

#### GetMemoriesResponseTests.cs

| Category | Tests |
|----------|-------|
| **Constructor/Count** | Empty count zero, Empty list empty, Three memories count three, Single memory contains that memory, Count equals memories count |
| **Ordering** | Different UpdatedDateTime → descending, Null UpdatedDateTime → CreatedDateTime descending, Mixed → UpdatedDateTime takes priority |
| **Pagination metadata** | `PagedResult` maps page, page size, total count, total pages, `hasMore` and `nextPage`; last page has `nextPage = null`; empty result has zero totals and `count` |

#### GetMemoriesBatchRequestTests.cs

| Category | Tests |
|----------|-------|
| **Normalisation** | Comma-separated and repeated identifiers are split, trimmed and de-duplicated case-insensitively |
| **Validation** | Empty and blank identifier collections fail; more than one hundred identifiers fail |

#### GetMemoriesBatchResponseTests.cs

| Category | Tests |
|----------|-------|
| **Constructor** | Batch result maps `count`, memories, `missingIds` and `omittedIds` |

#### SearchMemoriesRequestTests.cs

| Category | Tests |
|----------|-------|
| **Validation** | Valid, invalid, missing, blank and over-length (default and custom) patterns validated for both full and summary search; no fixed length attribute is applied |

#### MemorySummaryRetrievalTests.cs

| Category | Tests |
|----------|-------|
| **Projection** | IDs, timestamps and summaries map correctly; summary models expose no content; legacy null summaries become empty |
| **Paging** | Empty totals, summary character budget, continuation across every page, out-of-range page totals |
| **Validation** | Invalid page and page-size values are rejected |

#### MemoryPaginationTests.cs

| Category | Tests |
|----------|-------|
| **Budget** | Empty result totals, character budget stops a page before the count ceiling, page-size ceiling with tiny records, no page exceeds the budget, custom budget returns fewer records, serialised page stays within the response budget |
| **Paging** | Concatenated pages contain every record exactly once in order, tied timestamps stay stable across pages, page echoed, page beyond the last page keeps totals |
| **Validation** | Page or page size zero rejected, page size above the configured maximum rejected |
| **Metadata** | Page, page size and total count logged without content values |

#### MemoryTagRetrievalTests.cs

| Category | Tests |
|----------|-------|
| **Matching** | Full records match exact tags, multiple tags, case-insensitive and trimmed inputs; substrings do not match |
| **Paging** | Unknown tags return zero totals, tagged records use canonical ordering and preserve page totals |
| **Summaries** | Summary retrieval projects only summary fields and retains tags |
| **Validation** | Invalid tags and pagination values are rejected; legacy records without tags never match |
| **Logging** | Tag, page, page size and bounded match count are logged without memory contents |

#### MemorySearchTests.cs

| Category | Tests |
|----------|-------|
| **Matching** | Full search matches content, summary or any tag; summary search matches summary or tags and excludes content-only matches; matching is case-insensitive; regex metacharacters apply |
| **Validation** | Blank, over-length (default and custom) and invalid patterns are rejected; match timeouts raised with default and custom `searchTimeoutMilliseconds` |
| **Paging** | No matches return zero totals; matches across records use canonical ordering and preserve page totals |
| **Legacy** | Legacy records without a summary never match a non-empty summary search |
| **Logging** | Pattern length, page, page size and bounded counts are logged without memory contents |

#### LimitsSettingsTests.cs

| Category | Tests |
|----------|-------|
| **Binding** | Documented defaults for all thirteen limits, overrides for all thirteen limits |
| **Validation** | Non-positive limit (per limit), default page size above maximum page size, search timeout outside the `1`–`5000` range, page or summary budget above the response budget, content that cannot fit a page, default content-fit relationship |
| **Resolution** | A single `MemoryLimits` snapshot is resolved from the container |

#### MemorySettingsTests.cs

| Category | Tests |
|----------|-------|
| **Binding** | British English enforced by default, language and enforcement overrides applied |
| **Validation** | Enforcement without a language prevents startup; disabled enforcement with a blank language is accepted |

#### MemoryLanguageFilterTests.cs

| Category | Tests |
|----------|-------|
| **Application** | Write tools receive the language requirement, search and tag-filtered tools receive their input requirement, the configured language replaces the default, disabled enforcement leaves descriptions unchanged, a blank language falls back to British English, read tools are untouched |
| **Idempotency** | Re-applying does not duplicate the requirement, disabling enforcement removes a previously applied requirement, the requirement follows the existing description |

#### MemoryToolsTests.cs

| Category | Tests |
|----------|-------|
| **Read tools** | Empty collection page and zero totals, service page order and count preservation, per-field mapping including summary, summary on collection items, service failure identity |
| **Summary tool** | Default and explicit pagination, per-field summary mapping, legacy empty summary, first budget-safe page with `hasMore`/`nextPage`, concatenated pages within the response budget, serialisation contract with no `content`/`source`/`confidence`, page and page-size validation before the service call, retrieval failure identity |
| **Tag tool** | Distinct sorted tag discovery with metadata, first budget-safe page with `hasMore`/`nextPage`, camel-case tags contract (`tags`, `count`, `page`, `pageSize`, `totalCount`, `totalPages`, `hasMore`, `nextPage`), page and page-size validation before the service call |
| **Tag-filtered tools** | Full records by exact tag with every field, empty page for an unknown tag, malformed-tag rejection before the service call, mixed-case and surrounding-whitespace normalisation, exact-token matching without substring false positives, omitted pagination defaults, explicit pagination metadata, page and custom page-size rejection, summaries by tag with `tags` and without `content`/`source`/`confidence`, empty summary page, and both camel-case collection contracts |
| **Paging** | Omitted pagination maps the first budget-safe page and metadata, `hasMore`/`nextPage` on continuation pages, last page has `nextPage = null`, default and custom maximum page size rejected before the service call, a seeded 49-record collection serialises within the response budget, concatenated pages return every record exactly once |
| **Batch tool** | Request-order results, comma-separated splitting and trimming, duplicate collapsing, missing identifiers alongside found records, empty/blank and over-limit identifier validation before the service call, response-budget omissions, camel-case batch contract (`memories`, `count`, `missingIds`, `omittedIds`) |
| **Search tools** | Content, summary and tag matches for full search; summary and tag matches only for summary search without content; mixed-case forwarding; invalid, empty and over-length (default and custom) pattern rejection before any service call; timeouts propagated; omitted and explicit pagination; page and custom page-size rejection; camel-case collection and summary collection contracts; unchanged `memory_get_all` budget pagination |
| **Write tools** | Created/updated record forwarding, summary persistence, omitted and explicit `null` summary normalisation, replacement summary on update, tag normalisation and replacement, omitted tags, default and custom tag count/length validation, confidence and identifier validation |
| **Limits** | Default and custom summary limits, custom content limit, default and custom tag limits, validation before any service call |
| **Serialisation** | Memory contract (`id`, `createdDateTime`, `updatedDateTime`, `content`, `summary`, `tags`, `source`, `confidence`), collection contract (`memories`, `count`, `page`, `pageSize`, `totalCount`, `totalPages`, `hasMore`, `nextPage`), summary contract (`id`, `createdDateTime`, `updatedDateTime`, `summary`, `tags`), summary collection contract (`summaries`, `count`, `page`, `pageSize`, `totalCount`, `totalPages`, `hasMore`, `nextPage`) and tags contract (`tags`, `count`, `page`, `pageSize`, `totalCount`, `totalPages`, `hasMore`, `nextPage`) camel-case contracts |

### Test Helpers

```csharp
// MemoryServiceTests.cs
static NuxAiMemory BuildTestMemory() => new()
{
    Id = "test-memory-id",
    CreatedDateTime = DateTimeOffset.Parse("2012-09-05T10:30:00.0000000+00:00"),
    UpdatedDateTime = null,
    Content = "Solaire of Astora likes the sun.",
    Source = "nucilandia.ro",
    Confidence = 0.95m
};

static NuxAiMemoryDataObject BuildTestDataObject(string id = "test-id", string content = "Test content") => new()
{
    Id = id,
    CreatedTimestamp = "2012-09-05T10:30:00.0000000+00:00",
    UpdatedTimestamp = null,
    Content = content,
    Source = "nucilandia.ro",
    Confidence = 0.95m
};
```

---

## Integration Tests

### Structure

```
NuxAiMemoryStore.IntegrationTests/
├── IntegrationTestApplicationFactory.cs    # Custom WebApplicationFactory and configuration overrides
├── LimitsConfigurationIntegrationTests.cs  # Custom limits startup binding
├── McpAuthenticationTests.cs               # MCP endpoint authentication and discovery
├── McpProtocolIntegrationTests.cs          # MCP tool discovery, schemas, annotations, pagination, summaries, tags, tag-filtered retrieval, batch retrieval, search and structured content
├── MemoriesApiTestBase.cs                 # Shared factory, client, request and JSON helpers
├── MemoriesApiContractIntegrationTests.cs # REST contract, authorisation and field-shape tests
├── MemoriesApiIntegrationTests.cs          # Existing HTTP endpoint regression tests
├── MemoriesApiLimitsIntegrationTests.cs   # Configured content/summary limits
├── MemoriesApiLegacyStoreIntegrationTests.cs # Legacy summary compatibility
├── MemoriesBatchIntegrationTests.cs       # Batch retrieval query forms, validation and missing identifiers
├── MemoriesBatchBudgetIntegrationTests.cs # Batch response budget and omitted-identifier round trip
├── MemoriesPaginationIntegrationTests.cs  # REST page budgets, metadata and validation
├── MemoriesPaginationOrderingIntegrationTests.cs # Global ordering across pages
├── MemoriesPaginationBudgetIntegrationTests.cs # Serialised pages within a lowered response budget
├── MemoriesPaginationLimitsIntegrationTests.cs # Custom maxPageSize rejection
├── MemoriesPaginationDefaultsIntegrationTests.cs # Configured default page size and page budget
├── MemoriesSummariesIntegrationTests.cs    # Summary endpoint shape, routing and validation
├── MemoriesSummariesBudgetIntegrationTests.cs # Summary page budget and response size
├── MemoriesSummariesOrderingIntegrationTests.cs # Summary ordering across pages
├── MemoriesTagIntegrationTests.cs          # Tag discovery, tag-filtered retrieval, paging and budget
├── MemoriesSearchIntegrationTests.cs       # Regex search over content, summary and tags, pagination and validation
├── MemoriesSearchLimitsIntegrationTests.cs # Custom search pattern length and match timeout
├── MemoriesLegacyTagIntegrationTests.cs    # Legacy tag normalisation
└── TestServerRemoteIpStartupFilter.cs      # Test server configuration
```

### Test Infrastructure

#### IntegrationTestApplicationFactory

```csharp
public sealed class IntegrationTestApplicationFactory(
    string memoryStorePath,
    string apiKey) : WebApplicationFactory<Program>
{
    private readonly Dictionary<string, string> settingsOverrides = new(StringComparer.OrdinalIgnoreCase);

    public IntegrationTestApplicationFactory(
        string memoryStorePath,
        string apiKey,
        IEnumerable<KeyValuePair<string, string>> settingsOverrides)
        : this(memoryStorePath, apiKey)
    {
        foreach (KeyValuePair<string, string> setting in settingsOverrides)
        {
            this.settingsOverrides[setting.Key] = setting.Value;
        }
    }

    public string MemoryStorePath { get; } = memoryStorePath;

    public string ApiKey { get; } = apiKey;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services => services
            .AddSingleton<IStartupFilter, TestServerRemoteIpStartupFilter>());

        builder.ConfigureAppConfiguration((_, configurationBuilder) => configurationBuilder
            .AddInMemoryCollection(CreateSettings()));
    }

    private IEnumerable<KeyValuePair<string, string>> CreateSettings()
    {
        Dictionary<string, string> settings = new(StringComparer.OrdinalIgnoreCase)
        {
            ["SecuritySettings:ApiKey"] = ApiKey,
            ["DataStoreSettings:MemoryStorePath"] = MemoryStorePath,
            ["NuciLoggerSettings:IsFileOutputEnabled"] = "false"
        };

        foreach (KeyValuePair<string, string> setting in settingsOverrides)
        {
            settings[setting.Key] = setting.Value;
        }

        return settings;
    }
}
```

**Key features:**
- Isolated temporary directory per test run
- In-memory configuration (no file dependencies)
- Optional per-fixture configuration overrides through the second constructor, used to exercise custom `limitsSettings` values
- File logging disabled for speed/cleanliness
- Custom `TestServerRemoteIpStartupFilter` for test server

#### Test Lifecycle

```csharp
[SetUp]
public void SetUp()
{
    temporaryDirectory = Path.Combine(Path.GetTempPath(), $"nuxai-memory-store-{Guid.NewGuid():N}");
    string memoryStorePath = Path.Combine(temporaryDirectory, "nested", "memories.json");
    applicationFactory = new IntegrationTestApplicationFactory(memoryStorePath, ApiKey);
    client = applicationFactory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://127.0.0.1")
    });
}

[TearDown]
public void TearDown()
{
    client.Dispose();
    applicationFactory.Dispose();
    if (Directory.Exists(temporaryDirectory))
    {
        Directory.Delete(temporaryDirectory, true);
    }
}
```

### Test Coverage

#### Configuration

| Test | Description |
|------|-------------|
| `GivenCustomLimitsInConfiguration_WhenStarting_ThenTheCustomValuesAreUsed` | Overridden `limitsSettings` values reach the resolved `MemoryLimits` snapshot |
| `GivenOverriddenResponseBudgetsInConfiguration_WhenValidatingLimits_ThenTheRelationshipsAreRecomputed` | Invalid content/page relationship fails startup |

#### Configured Limits and Legacy Compatibility

| Test | Description |
|------|-------------|
| `GivenCustomSummaryAndContentLimitsInConfiguration_WhenCreatingBelowThem_ThenSuccessIsReturned` | Custom 50/20 character limits accept values at the boundary |
| `GivenCustomSummaryAndContentLimitsInConfiguration_WhenCreatingAboveThem_ThenBadRequestIsReturned` | Custom limits reject over-limit values |
| `GivenStoreSeededWithLegacyRecordWithoutSummary_WhenGettingAll_ThenRecordLoadsWithEmptySummary` | Records without a stored summary read back as empty |

#### Authentication

| Test | Description |
|------|-------------|
| `GivenNoAuthorisationHeader_WhenGettingMemories_ThenServerErrorResponseIsReturned` | Missing auth → 500 |
| `GivenIncorrectApiKey_WhenGettingMemories_ThenServerErrorResponseIsReturned` | Wrong key → 500 |
| `GivenBearerApiKey_WhenGettingMemories_ThenRequestIsAccepted` | Bearer prefix → 200 |
| `GivenRawApiKey_WhenGettingMemories_ThenRequestIsAccepted` | Raw key → 200 |

#### Create (POST /Memories)

| Test | Description |
|------|-------------|
| `GivenValidMemory_WhenCreating_ThenSuccessResponseIsReturned` | 200 OK |
| `GivenValidMemory_WhenCreating_ThenMemoryIsPersistedAndReturned` | All fields persisted, ID generated, UpdatedDateTime null |
| `GivenClientSuppliedIdentifier_WhenCreating_ThenGeneratedIdentifierIsUsed` | Client ID ignored |
| `GivenBoundaryConfidence_WhenCreating_ThenConfidenceIsPreserved` | 0, 0.5, 1.0 preserved |
| `GivenEmptyTextFields_WhenCreating_ThenValuesArePersisted` | Empty strings allowed |
| `GivenSummary_WhenCreatingAndGetting_ThenSummaryIsReturned` | Summary round-trips through HTTP |
| `GivenNoSummary_WhenCreating_ThenSummaryIsEmpty` | Missing summary defaults to empty |
| `GivenSummaryAtDefaultMaximum_WhenCreating_ThenSuccessIsReturned` / `GivenSummaryAboveDefaultMaximum_WhenCreating_ThenBadRequestIsReturned` | Summary boundary enforcement |
| `GivenContentAtDefaultMaximum_WhenCreating_ThenSuccessIsReturned` / `GivenContentAboveDefaultMaximum_WhenCreating_ThenBadRequestIsReturned` | Content boundary enforcement |
| `GivenMalformedJson_WhenCreating_ThenBadRequestIsReturned` | 400 Bad Request |
| `GivenMissingRequestBody_WhenCreating_ThenUnsupportedMediaTypeIsReturned` | 415 Unsupported Media Type |

#### Read (GET /Memories, GET /Memories/{id})

| Test | Description |
|------|-------------|
| `GivenEmptyStore_WhenGettingMemories_ThenEmptySuccessResponseIsReturned` | Count=0, empty array |
| `GivenSeveralMemories_WhenGettingAll_ThenCountAndAllRecordsAreReturned` | Count matches, all returned |
| `GivenExistingMemory_WhenGettingByIdentifier_ThenAllFieldsAreReturned` | Single record with all fields |
| `GivenUnknownIdentifier_WhenGettingByIdentifier_ThenServerErrorResponseIsReturned` | 500 for missing |

#### Tag discovery (GET /Memories/tags)

| Test | Description |
|------|-------------|
| `GivenNoMemories_WhenGettingTags_ThenEmptySuccessResponseIsReturned` | Empty tags page has zero totals and no continuation |
| `GivenMemoriesWithTags_WhenGettingTags_ThenDistinctSortedTagsAreReturned` | Tags are returned once in ordinal order |
| `GivenTagsDifferingOnlyByCase_WhenGettingTags_ThenOneNormalisedTagIsReturned` | Legacy mixed-case tags are normalised during discovery |
| `GivenManyTags_WhenGettingTagsWithoutPagination_ThenThePageStopsAtTheCharacterBudget` | Tag page obeys the configured summary budget |
| `GivenSecondTagPage_WhenGettingTags_ThenTheRemainderIsReturnedAndHasMoreIsFalse` | Continuation returns the remaining tags exactly once |
| `GivenInvalidPagination_WhenGettingTags_ThenBadRequestIsReturned` | Invalid page values are rejected |
| `GivenNoAuthorisationHeader_WhenGettingTags_ThenServerErrorIsReturned` | Tag retrieval keeps API-key authorisation |
| `GivenTagsResponse_WhenSerialising_ThenItStaysWithinTheResponseBudget` | Every serialised tag page stays within the response budget |

#### Tag-filtered retrieval (GET /Memories/by-tag/{tag}, GET /Memories/summaries/by-tag/{tag})

| Test | Description |
|------|-------------|
| `GivenTaggedMemory_WhenGettingByTag_ThenFullMemoryIsReturned` | Exact tag returns a complete memory page |
| `GivenUnknownTag_WhenGettingByTag_ThenEmptyPageWithStatusOkIsReturned` | Unknown tag returns 200 with zero totals |
| `GivenMalformedTag_WhenGettingByTag_ThenBadRequestIsReturned` | Invalid route tags return 400 |
| `GivenInvalidPagination_WhenGettingByTag_ThenBadRequestIsReturned` | Invalid pagination returns 400 on both filtered endpoints |
| `GivenUrlEncodedTag_WhenGettingByTag_ThenMatchingSucceeds` | Encoded punctuation in a tag is decoded and matched |
| `GivenManyTaggedMemories_WhenGettingByTagWithPagination_ThenMetadataIncludingHasMoreAndNextPageIsCorrect` | Filtered full-memory pages preserve metadata and continuation |
| `GivenLastTagPage_WhenGettingByTag_ThenContinuationEnds` | Final filtered page ends continuation |
| `GivenTaggedMemories_WhenGettingByTag_ThenTheSerialisedResponseStaysWithinTheBudget` | Every filtered full-memory page stays within the response budget |
| `GivenTaggedMemories_WhenGettingSummariesByTag_ThenNoContentFieldIsPresent` | Filtered summaries expose tags but no full-memory fields |
| `GivenNoMatches_WhenGettingSummariesByTag_ThenEmptyPageWithStatusOkIsReturned` | No summary matches return 200 with zero totals |
| `GivenTagRouteSegment_WhenRequesting_ThenLiteralRouteWinsOverByIdRoute` | Literal filtered routes are selected instead of the ID action |
| `GivenNoAuthorisationHeader_WhenGettingByTag_ThenServerErrorIsReturned` | Both filtered endpoints preserve API-key authorisation |
| `GivenSubstringTag_WhenGettingByTag_ThenNoFalsePositiveIsReturned` | Exact token matching excludes substring tags |

#### Regex search (GET /Memories/search, GET /Memories/summaries/search)

| Test | Description |
|------|-------------|
| `GivenContentMatch_WhenSearching_ThenMemoryIsReturned` | Full search matches content |
| `GivenSummaryMatch_WhenSearching_ThenMemoryIsReturned` | Full search matches summary |
| `GivenTagMatch_WhenSearching_ThenMemoryIsReturned` | Full search matches tags |
| `GivenUrlEncodedPattern_WhenSearching_ThenPatternIsDecodedAndApplied` | Percent-encoded patterns are decoded before matching |
| `GivenInvalidRegex_WhenSearching_ThenBadRequestIsReturned` | Invalid syntax returns 400 on both search endpoints |
| `GivenMissingOrWhitespacePattern_WhenSearching_ThenBadRequestIsReturned` | Missing and blank patterns return 400 on both search endpoints |
| `GivenPatternAboveConfiguredMaximumLength_WhenSearching_ThenBadRequestIsReturned` | Default `maxSearchPatternLength` exceeded returns 400 |
| `GivenCatastrophicPattern_WhenSearching_ThenBadRequestIsReturnedWithinTheTimeoutBudget` | Catastrophic backtracking returns 400 under the configured timeout |
| `GivenManyMatches_WhenSearchingWithPagination_ThenMetadataAndOrderingAreCorrect` | Search pages preserve metadata and continuation |
| `GivenEverySearchPage_WhenSerialising_ThenTheResponseStaysWithinTheBudget` | Every serialised search page stays within the response budget |
| `GivenContentOnlyMatch_WhenSearchingSummaries_ThenNoResultIsReturned` | Summary search never inspects content |
| `GivenSummaryOrTagMatch_WhenSearchingSummaries_ThenMatchingSummariesAreReturned` | Summary search matches summary or tags and returns summary records without content |
| `GivenNoMatches_WhenSearching_ThenEmptyPageWithStatusOkIsReturned` | No matches return 200 with zero totals on both endpoints |
| `GivenLiteralSearchSegment_WhenRequesting_ThenSearchActionIsSelected` | Literal `search` route is selected instead of the ID action |
| `GivenNoAuthorisationHeader_WhenSearching_ThenServerErrorIsReturned` | Both search endpoints preserve API-key authorisation |
| `GivenPatternWithinACustomMaximumLength_WhenSearching_ThenSuccessIsReturned` | A lowered `maxSearchPatternLength` accepts patterns within it |
| `GivenPatternAboveACustomMaximumLength_WhenSearching_ThenBadRequestIsReturned` | A lowered `maxSearchPatternLength` rejects longer patterns |
| `GivenCustomSearchTimeoutInConfiguration_WhenSearchingACatastrophicPattern_ThenTheConfiguredBudgetApplies` | A lowered `searchTimeoutMilliseconds` still rejects catastrophic patterns |

#### Summary retrieval (GET /Memories/summaries)

| Test | Description |
|------|-------------|
| `GivenEmptyStore_WhenGettingSummaries_ThenEmptySuccessResponseIsReturned` | Empty summary page has zero totals |
| `GivenSeveralMemories_WhenGettingSummaries_ThenOnlySummaryFieldsAreReturned` | Summary response excludes full-memory fields |
| `GivenManyMemories_WhenGettingSummariesWithoutPagination_ThenThePageStopsAtTheSummaryCharacterBudget` | Summary page obeys the configured character budget |
| `GivenMemoriesWithDifferentRevisionTimes_WhenGettingSummaries_ThenGlobalOrderingIsPreserved` | Summary pages preserve global revision ordering |
| `GivenInvalidPagination_WhenGettingSummaries_ThenBadRequestIsReturned` | Invalid pagination is rejected |
| `GivenLiteralSummariesSegment_WhenRequesting_ThenSummariesActionIsSelected` | Literal route selects the summary action |
| `GivenGuidIdentifier_WhenRequestingSingleMemory_ThenByIdActionIsStillSelected` | Identifier route remains selected for single records |
| `GivenNoAuthorisationHeader_WhenGettingSummaries_ThenServerErrorIsReturned` | Summary retrieval keeps API-key authorisation |

#### Pagination (GET /Memories)

| Test | Description |
|------|-------------|
| `GivenDefaultBudget_WhenGettingAllWithoutPagination_ThenThePageStopsAtTheCharacterBudget` | Default page stops at `maxFullMemoryPageCharacters` before `defaultPageSize` |
| `GivenMoreRecordsThanOnePage_WhenGettingAll_ThenHasMoreIsTrueAndNextPageIsTwo` | `page`, `pageSize`, `totalCount`, `totalPages`, `hasMore`, `nextPage` mapped |
| `GivenSecondPage_WhenGettingAll_ThenTheRemainderIsReturnedAndHasMoreIsFalse` | Last page ends continuation |
| `GivenEveryPage_WhenSerialisingTheResponse_ThenItStaysWithinConfiguredMaxResponseCharacters` | Lowered `maxResponseCharacters` still holds on every page |
| `GivenQueryPageZero_WhenGettingAll_ThenBadRequestIsReturned` | `page=0` → 400 |
| `GivenQueryPageSizeZero_WhenGettingAll_ThenBadRequestIsReturned` | `pageSize=0` → 400 |
| `GivenQueryPageSizeAboveConfiguredMaximum_WhenGettingAll_ThenBadRequestIsReturned` | Default `maxPageSize` exceeded → 400 |
| `GivenPageSizeAboveCustomMaximum_WhenGettingAll_ThenBadRequestIsReturned` | Custom `maxPageSize = 2` rejects 3 → 400 |
| `GivenPageSizeAtCustomMaximum_WhenGettingAll_ThenSuccessIsReturned` | Custom `maxPageSize = 2` accepts 2 |
| `GivenNonNumericPaginationValue_WhenGettingAll_ThenBadRequestIsReturned` | Non-numeric query values → 400 |
| `GivenPageBeyondRange_WhenGettingAll_ThenEmptyCollectionTotalsAndHasMoreFalseAreReturned` | Empty items with preserved totals |
| `GivenTwoPages_WhenConcatenatingResults_ThenGlobalOrderingIsPreserved` | Page concatenation matches the full ordering |
| `GivenCustomDefaultPageSizeAndBudgetInConfiguration_WhenGettingAll_ThenTheConfiguredValuesAreUsed` | Configured default and budget drive the page |

#### Batch retrieval (GET /Memories/batch)

| Test | Description |
|------|-------------|
| `GivenRepeatedIdsQueryParameters_WhenGettingBatch_ThenRequestedMemoriesAreReturned` | Repeated `ids` parameters return the requested records in order |
| `GivenCommaSeparatedIds_WhenGettingBatch_ThenRequestedMemoriesAreReturned` | A single comma-separated `ids` value is split and trimmed |
| `GivenMixedQueryForms_WhenGettingBatch_ThenBothFormatsAreAccepted` | Repeated and comma-separated forms combine |
| `GivenDuplicateIds_WhenGettingBatch_ThenEachMemoryIsReturnedOnce` | Duplicates are collapsed |
| `GivenUnknownIds_WhenGettingBatch_ThenMissingIdsAreReturnedWithStatusOk` | Unknown identifiers are reported in `missingIds` with 200 |
| `GivenNoIds_WhenGettingBatch_ThenBadRequestIsReturned` | No identifiers returns 400 |
| `GivenBlankIdSegment_WhenGettingBatch_ThenBadRequestIsReturned` | A blank identifier segment returns 400 |
| `GivenOneHundredAndOneIds_WhenGettingBatch_ThenBadRequestIsReturned` | More than the configured identifier maximum returns 400 |
| `GivenUrlEncodedIds_WhenGettingBatch_ThenMemoriesAreReturned` | Percent-encoded identifiers are decoded |
| `GivenNoAuthorisationHeader_WhenGettingBatch_ThenServerErrorIsReturned` | Batch retrieval keeps API-key authorisation |
| `GivenBatchLargerThanTheResponseBudget_WhenGettingBatch_ThenIncludedRecordsAndOmittedIdsAreReturned` | Lowered `maxResponseCharacters` fills included records up to the budget and reports the rest in `omittedIds`; the serialised response stays within the budget |
| `GivenOmittedIds_WhenGettingBatchInSmallerGroups_ThenTheOmittedRecordsAreRetrievable` | Re-requesting each omitted identifier retrieves it |
| `GivenBatchResponse_WhenInspectingTheContract_ThenSummaryIsIncludedAndPagingMetadataIsAbsent` | Batch records include `summary`; the response has no pagination metadata and keeps `missingIds` distinct from `omittedIds` |

#### Update (PUT /Memories)

| Test | Description |
|------|-------------|
| `GivenExistingMemory_WhenUpdating_ThenAllMutableFieldsAreRevised` | Content, Source, Confidence updated; CreatedDateTime preserved; UpdatedDateTime set |
| `GivenSummaryAboveMaximum_WhenUpdating_ThenBadRequestIsReturnedAndRecordIsUnchanged` | 400 and stored record unchanged |
| `GivenUnknownIdentifier_WhenUpdating_ThenServerErrorResponseIsReturned` | 500 for missing |

#### Delete (DELETE /Memories/{id})

| Test | Description |
|------|-------------|
| `GivenExistingMemory_WhenDeleting_ThenSuccessResponseIsReturnedAndMemoryIsAbsent` | 200, count decrements |
| `GivenUnknownIdentifier_WhenDeleting_ThenServerErrorResponseIsReturned` | 500 for missing |

#### Ordering

| Test | Description |
|------|-------------|
| `GivenUpdatedAndNeverUpdatedMemories_WhenGettingAll_ThenMostRecentlyUpdatedIsFirst` | Updated records sort first |

#### MCP Protocol

| Test | Description |
|------|-------------|
| `GivenAnUnauthenticatedProtocolClient_WhenConnecting_ThenTheServerChallengesIt` | Unauthenticated connection is rejected |
| `GivenAnAuthenticatedProtocolClient_WhenListingTools_ThenAllMemoryToolsAreDiscovered` | Exact tool set discovery |
| `GivenAnAuthenticatedProtocolClient_WhenListingTools_ThenAnnotationsAreUnchanged` | Read, idempotent and destructive hints preserved |
| `GivenAnAuthenticatedProtocolClient_WhenListingTools_ThenWriteToolDescriptionsRequireBritishEnglish` | `memory_add` and `memory_update` descriptions demand British English for content, summary, tags and source |
| `GivenAConfiguredLanguage_WhenListingTools_ThenWriteToolDescriptionsUseTheConfiguredLanguage` | `memorySettings.language` drives the requirement the write tool descriptions carry |
| `GivenAConfiguredLanguage_WhenListingSearchAndTagTools_ThenTheirInputsUseTheConfiguredLanguage` | `memorySettings.language` drives the tag and search requirement the tag-filtered and search tool descriptions carry |
| `GivenLanguageEnforcementDisabled_WhenListingTools_ThenWriteToolDescriptionsOmitTheLanguageRequirement` | `memorySettings.isLanguageEnforced` set to `false` withdraws the language requirement |
| `GivenAnAuthenticatedProtocolClient_WhenInspectingWriteToolSchemas_ThenSummaryIsOptionalAndNullable` | `summary` in `memory_add` and `memory_update` schemas is a nullable string absent from `required` |
| `GivenSummary_WhenAdding_ThenStructuredContentAndStoredRecordIncludeSummary` | Summary round-trips through `memory_add` and `memory_get` |
| `GivenNoSummary_WhenAdding_ThenStructuredContentIncludesEmptySummary` | Explicit `null` summary stores and returns an empty string |
| `GivenSummary_WhenUpdating_ThenStructuredContentIncludesTheReplacementSummary` | Summary is replaced on update |
| `GivenAnAuthenticatedProtocolClient_WhenInspectingGetAllSchema_ThenPaginationParametersAreOptionalNullableIntegers` | `memory_get_all` exposes `page` and `pageSize` as optional nullable integers |
| `GivenOmittedPagination_WhenCallingGetAll_ThenTheFirstPageAndMetadataAreReturned` | Omitted pagination returns the first page with `page`, `pageSize`, `totalCount`, `totalPages`, `hasMore` and `nextPage` |
| `GivenMoreRecordsThanOnePage_WhenCallingGetAll_ThenHasMoreIsTrueAndNextPagePointsToTheNextPage` | Continuation metadata is present when the store exceeds one page |
| `GivenLastPage_WhenCallingGetAll_ThenHasMoreIsFalseAndNextPageIsNull` | The final page ends the continuation |
| `GivenEveryPage_WhenConcatenatingResults_ThenTheCompleteCollectionIsReturnedWithoutDuplicates` | Following `nextPage` reads every record exactly once |
| `GivenTheSeededCollection_WhenSerialisingEveryPage_ThenTheResponseStaysWithinTheResponseBudget` | Structured content stays within `maxResponseCharacters` on every page |
| `GivenPageSizeAboveConfiguredMaximum_WhenCallingGetAll_ThenTheToolFails` | Page size above the configured maximum produces a tool error |
| `GivenAnAuthenticatedProtocolClient_WhenCallingGetById_ThenTheSingleMemoryContractIsUnchanged` | `memory_get` keeps its non-paged record shape |
| `GivenStoredMemories_WhenGettingAll_ThenTheFirstPageIncludesSummaries` | `memory_get_all` returns summaries in the paged result |
| `GivenAnAuthenticatedProtocolClient_WhenInspectingGetSummariesSchema_ThenPaginationParametersAreOptionalNullableIntegers` | `memory_get_summaries` exposes `page` and `pageSize` as optional nullable integers |
| `GivenAnAuthenticatedProtocolClient_WhenInspectingGetSummariesAnnotations_ThenItIsReadOnlyAndIdempotent` | `memory_get_summaries` is read-only and idempotent |
| `GivenOmittedPagination_WhenCallingGetSummaries_ThenDefaultPageAndSizeAreUsed` | Omitted pagination returns the first summary page with defaults |
| `GivenExplicitPagination_WhenCallingGetSummaries_ThenSummariesAndMetadataAreReturned` | Explicit pagination returns the requested summary page and metadata |
| `GivenMemoryWithSummary_WhenCallingGetSummaries_ThenSummaryFieldsMatch` | Summary records carry `id`, timestamps and `summary`, never `content`, `source` or `confidence` |
| `GivenLegacyMemoryWithoutSummary_WhenCallingGetSummaries_ThenEmptySummaryIsReturned` | Records without a summary return an empty summary |
| `GivenManyMemories_WhenCallingGetSummaries_ThenTheFirstBudgetSafePageIsReturnedWithHasMoreAndNextPage` | Summary pages obey the character budget and expose continuation metadata |
| `GivenEverySummaryPage_WhenCallingGetSummaries_ThenTheSerialisedResponseStaysWithinTheBudget` | Every summary page serialises within `maxResponseCharacters` |
| `GivenPageSizeAboveConfiguredMaximum_WhenCallingGetSummaries_ThenTheToolFails` | Page size above the configured maximum produces a tool error |
| `GivenAnAuthenticatedProtocolClient_WhenInspectingWriteToolSchemas_ThenTagsIsOptionalAndNullable` | `tags` in `memory_add` and `memory_update` schemas is a nullable array absent from `required` |
| `GivenTags_WhenAdding_ThenStructuredContentAndStoredRecordIncludeNormalisedTags` | Tags are trimmed, lower-cased and de-duplicated on add |
| `GivenNoTags_WhenAdding_ThenEmptyTagsArrayIsReturned` | Omitting tags stores and returns an empty array |
| `GivenInvalidTags_WhenAddingOrUpdating_ThenTheToolFails` | Over-limit counts and invalid characters produce a tool error on add and update |
| `GivenTags_WhenUpdating_ThenTheEntireTagSetIsReplaced` | Update replaces the complete stored tag set |
| `GivenMemoriesWithTags_WhenGettingSummaries_ThenSummariesExposeTags` | Summary records expose tags |
| `GivenAnAuthenticatedProtocolClient_WhenInspectingGetTagsSchema_ThenPaginationParametersAreOptionalNullableIntegers` | `memory_get_tags` exposes `page` and `pageSize` as optional nullable integers |
| `GivenAnAuthenticatedProtocolClient_WhenInspectingGetTagsAnnotations_ThenItIsReadOnlyAndIdempotent` | `memory_get_tags` is read-only and idempotent |
| `GivenMemoriesWithOverlappingTags_WhenCallingGetTags_ThenDistinctSortedTagsAreReturned` | Distinct tags are returned once in ordinal order with pagination metadata |
| `GivenNoMemories_WhenCallingGetTags_ThenAnEmptyPageIsReturned` | An empty store returns an empty tag page with zero totals |
| `GivenManyTags_WhenCallingGetTags_ThenTheFirstBudgetSafePageIsReturnedWithHasMoreAndNextPage` | Tag pages obey the character budget and expose continuation metadata |
| `GivenEveryTagPage_WhenCallingGetTags_ThenEveryTagAppearsOnceAndTheResponseStaysWithinTheBudget` | Following `nextPage` returns every tag exactly once within the response budget |
| `GivenPageSizeAboveConfiguredMaximum_WhenCallingGetTags_ThenTheToolFails` | Page size above the configured maximum produces a tool error |
| `GivenAnAuthenticatedProtocolClient_WhenInspectingTagRetrievalSchemas_ThenTagIsRequiredAndPaginationIsOptional` | `memory_get_by_tag` and `memory_get_summaries_by_tag` expose a required `tag` and optional nullable `page`/`pageSize` |
| `GivenTaggedMemory_WhenCallingGetByTag_ThenFullMemoryIsReturned` | Exact-tag retrieval returns the complete record with pagination metadata |
| `GivenUnknownTag_WhenCallingGetByTag_ThenAnEmptyPageIsReturned` | An unknown tag returns an empty page with zero totals and no error |
| `GivenMalformedTag_WhenCallingGetByTag_ThenTheToolFails` | Malformed tags produce a tool error without reaching the service |
| `GivenMixedCaseTag_WhenCallingGetByTag_ThenMatchingIsCaseInsensitive` | Tags are trimmed and lower-cased before matching |
| `GivenSubstringTag_WhenCallingGetByTag_ThenNoFalsePositiveIsReturned` | `work` does not match `workshop` |
| `GivenOmittedPagination_WhenCallingGetByTag_ThenDefaultsAreUsed` | Omitted pagination uses the configured defaults |
| `GivenManyTaggedMemories_WhenCallingGetByTag_ThenThePageStaysWithinTheResponseBudget` | Tag-filtered pages stay within the response character budget |
| `GivenTaggedMemories_WhenCallingGetSummariesByTag_ThenSummariesExposeTagsAndNoContent` | Summaries by tag expose `tags` and never `content`, `source` or `confidence` |
| `GivenUnknownTag_WhenCallingGetSummariesByTag_ThenAnEmptyPageIsReturned` | An unknown tag returns an empty summary page with zero totals |
| `GivenTheSameTag_WhenCallingMcpAndRest_ThenEquivalentRecordsAreReturned` | MCP and REST tag-filtered results are equivalent for the same input |
| `GivenAnAuthenticatedProtocolClient_WhenInspectingGetManySchema_ThenIdsIsARequiredArray` | `memory_get_many` exposes a required `ids` array in its schema |
| `GivenAnAuthenticatedProtocolClient_WhenInspectingGetManyAnnotations_ThenItIsReadOnlyAndIdempotent` | `memory_get_many` is read-only and idempotent |
| `GivenKnownIds_WhenCallingGetMany_ThenMemoriesAreReturnedInRequestOrder` | Requested records are returned in request order with count and identifier collections |
| `GivenCommaSeparatedIds_WhenCallingGetMany_ThenTheyAreSplitAndTrimmed` | A comma-separated `ids` value is split and trimmed |
| `GivenDuplicateIds_WhenCallingGetMany_ThenEachMemoryAppearsOnce` | Duplicates are collapsed |
| `GivenUnknownIds_WhenCallingGetMany_ThenMissingIdsAreReturnedWithTheFoundMemories` | Unknown identifiers are reported in `missingIds` |
| `GivenEmptyOrBlankIds_WhenCallingGetMany_ThenTheToolFails` | Empty or blank identifier collections produce a tool error |
| `GivenIdsAboveConfiguredMaximum_WhenCallingGetMany_ThenTheToolFails` | More than the configured identifier maximum produces a tool error |
| `GivenKnownIdsWhoseRecordsExceedTheResponseBudget_WhenCallingGetMany_ThenOmittedIdsAreReturned` | Records beyond the response budget are reported in `omittedIds` and the response stays within the budget |
| `GivenBatchResult_WhenInspectingStructuredContent_ThenSummaryAndIdentifierCollectionsArePresent` | Batch records include `summary`; the response carries `missingIds` and `omittedIds` and no pagination metadata |
| `GivenTheSameIds_WhenCallingBatchMcpAndRest_ThenEquivalentRecordsAreReturned` | Batch MCP and REST results are equivalent for the same input |
| `GivenAnAuthenticatedProtocolClient_WhenInspectingSearchSchemas_ThenPatternIsRequiredAndPaginationIsOptional` | `memory_search` and `memory_search_summaries` expose a required `pattern` and optional nullable `page`/`pageSize` |
| `GivenContentMatch_WhenCallingSearch_ThenMatchingMemoriesAreReturned` | Full search matches content through MCP |
| `GivenSummaryMatch_WhenCallingSearch_ThenMatchingMemoriesAreReturned` | Full search matches summary through MCP |
| `GivenTagMatch_WhenCallingSearch_ThenMatchingMemoriesAreReturned` | Full search matches tags through MCP |
| `GivenMixedCasePattern_WhenCallingSearch_ThenMatchingIsCaseInsensitive` | Matching is case-insensitive |
| `GivenContentOnlyMatch_WhenCallingSearchSummaries_ThenNoResultIsReturned` | Summary search never inspects content |
| `GivenSummaryOrTagMatch_WhenCallingSearchSummaries_ThenMatchingSummariesAreReturned` | Summary search matches summary or tags and returns summary records without content |
| `GivenInvalidRegex_WhenCallingSearchOrSearchSummaries_ThenTheToolFails` | Invalid regex syntax produces a tool error without reaching the service |
| `GivenEmptyOrBlankPattern_WhenCallingSearch_ThenTheToolFails` | Empty and blank patterns produce a tool error |
| `GivenPatternAboveDefaultMaximumLength_WhenCallingSearch_ThenTheToolFails` | Patterns above `maxSearchPatternLength` produce a tool error |
| `GivenCatastrophicPattern_WhenCallingSearch_ThenTheToolFailsWithinTheTimeoutBudget` | Catastrophic backtracking produces a tool error within the timeout budget |
| `GivenOmittedPagination_WhenCallingSearch_ThenDefaultsAreUsed` | Omitted pagination uses the configured defaults |
| `GivenExplicitPagination_WhenCallingSearch_ThenTheRequestedPageAndMetadataAreReturned` | Explicit pagination returns the requested page and metadata |
| `GivenPageSizeAboveConfiguredMaximum_WhenCallingSearch_ThenTheToolFails` | Page size above the configured maximum produces a tool error |
| `GivenNoMatches_WhenCallingSearch_ThenAnEmptyPageIsReturned` | No matches return an empty page with zero totals and no error |
| `GivenTheSamePattern_WhenCallingSearchMcpAndRest_ThenEquivalentRecordsAreReturned` | MCP and REST search results are equivalent for the same input |

---

## Running Tests

### All Tests

```bash
dotnet test --verbosity normal
```

### Unit Tests Only

```bash
dotnet test NuxAiMemoryStore.UnitTests/NuxAiMemoryStore.UnitTests.csproj --verbosity normal
```

### Integration Tests Only

```bash
dotnet test NuxAiMemoryStore.IntegrationTests/NuxAiMemoryStore.IntegrationTests.csproj --verbosity normal
```

### Filter by Name

```bash
# Specific test class
dotnet test --filter "FullyQualifiedName~MemoryServiceTests"

# Specific test method
dotnet test --filter "FullyQualifiedName~GivenValidMemory_WhenCreating_ThenRepositoryAddIsCalledWithCorrectData"

# Namespace filter
dotnet test --filter "FullyQualifiedName~NuxAiMemoryStore.UnitTests.Service"
```

### With Coverage

```bash
dotnet test --collect:"XPlat Code Coverage" --results-directory ./coverage
```

---

## Test Conventions

### Naming

- **Test class:** `{ClassUnderTest}Tests` (e.g., `MemoryServiceTests`)
- **Test method:** `Given{Context}_When{Action}_Then{Outcome}`
- **Test fixture:** `[TestFixture]` attribute on class
- **Test method:** `[Test]` attribute

### Assertions

Use NUnit 4 constraint syntax:

```csharp
Assert.That(result, Is.EqualTo(expected));
Assert.That(result, Is.Null);
Assert.That(result, Has.Exactly(3).Items);
Assert.That(() => service.Delete("id"), Throws.TypeOf<KeyNotFoundException>());
Assert.That(collection, Is.Empty);
Assert.That(stringValue, Is.Not.Empty);
```

### Mocking

- Use `Mock<T>` from Moq
- `Setup` for return values
- `Verify` for interaction assertions
- `It.Is<T>(predicate)` for argument matching
- `Times.Once`, `Times.Never`, `Times.Exactly(n)` for call counts

### Async Tests

```csharp
[Test]
public async Task GivenValidMemory_WhenCreating_ThenSuccessResponseIsReturned()
{
    using HttpResponseMessage response = await CreateMemoryAsync(...);
    Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
}
```

---

## Test Data Builders

### Unit Tests

```csharp
// MemoryServiceTests.cs
static NuxAiMemory BuildTestMemory() => new()
{
    Id = "test-memory-id",
    CreatedDateTime = DateTimeOffset.Parse("2012-09-05T10:30:00.0000000+00:00"),
    UpdatedDateTime = null,
    Content = "Solaire of Astora likes the sun.",
    Source = "nucilandia.ro",
    Confidence = 0.95m
};

static NuxAiMemoryDataObject BuildTestDataObject(string id = "test-id", string content = "Test content") => new()
{
    Id = id,
    CreatedTimestamp = "2012-09-05T10:30:00.0000000+00:00",
    UpdatedTimestamp = null,
    Content = content,
    Source = "nucilandia.ro",
    Confidence = 0.95m
};
```

### Integration Tests

```csharp
// MemoriesApiTestBase.cs
protected async Task<HttpResponseMessage> CreateMemoryAsync(
    string content,
    string source,
    decimal confidence,
    string summary,
    string identifier)
{
    string requestJson = JsonSerializer.Serialize(new
    {
        id = identifier,
        content,
        summary,
        source,
        confidence
    });

    using HttpRequestMessage request = CreateRequest(HttpMethod.Post, "/Memories");
    request.Content = new StringContent(requestJson, Encoding.UTF8, JsonMediaType);
    AddAuthorisation(request);

    return await Client.SendAsync(request);
}

protected async Task<JsonDocument> GetMemoriesDocumentAsync()
{
    using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories");
    Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

    return await ReadJsonAsync(response);
}

protected async Task<HttpResponseMessage> SendAuthenticatedAsync(HttpMethod method, string requestUri)
{
    using HttpRequestMessage request = CreateRequest(method, requestUri);
    AddAuthorisation(request);

    return await Client.SendAsync(request);
}
```

Pagination fixtures call `SendAuthenticatedAsync(HttpMethod.Get, "/Memories?page=2&pageSize=2")` and read
the unwrapped collection document with `ReadJsonAsync`.

---

## CI Integration

### GitHub Actions Workflow

```yaml
# .github/workflows/dotnet.yml
- name: Test
  run: dotnet test --no-build --verbosity normal
```

Runs on:
- Push to `master`
- Pull requests to `master`
- Ubuntu latest
- .NET version derived from `NuxAiMemoryStore/NuxAiMemoryStore.csproj`

### Local CI Reproduction

```bash
dotnet restore
dotnet build --no-restore
dotnet test --no-build --verbosity normal
```

---

## Test Gaps (Known)

The following areas are **not** covered by automated tests:

| Area | Reason |
|------|--------|
| End-to-end HTTP with real NuciAPI middleware | Integration tests use test server but some middleware paths untested |
| Authorization middleware behavior | Tested indirectly via integration tests |
| JSON file persistence (real NuciDAL) | Unit tests mock repository; integration tests use real repo but limited scenarios |
| Concurrent write behavior | No concurrency tests |
| File system initialization edge cases | Tested manually |
| Configuration binding/validation | Not tested |
| Log output verification | Not tested |
| Large dataset performance | Not tested |
| Store migration/upgrade | Not applicable (no migration) |
| TLS/HTTPS termination | Infrastructure concern |

---

## Adding New Tests

### Unit Test for New Service Method

1. Add test method to `MemoryServiceTests.cs`
2. Follow `Given/When/Then` naming
3. Mock `IFileRepository` and `ILogger`
4. Verify repository interactions and logging
5. Test exception propagation

### Integration Test for New Endpoint

1. Add test method to `MemoriesApiIntegrationTests.cs`
2. Use `CreateMemoryAsync`, `SendAuthenticatedAsync` helpers
3. Test success path, error paths, edge cases
4. Verify response structure and persistence

### Response DTO Test

1. Add to appropriate `*ResponseTests.cs`
2. Test constructor with various inputs
3. Test serialization (implicit via property assertions)

---

## Debugging Tests

### Run Single Test with Output

```bash
dotnet test --filter "FullyQualifiedName~GivenValidMemory_WhenCreating_ThenRepositoryAddIsCalledWithCorrectData" --logger "console;verbosity=detailed"
```

### Debug in VS Code

```json
// launch.json
{
  "type": "coreclr",
  "request": "launch",
  "name": "Debug Unit Tests",
  "program": "${workspaceFolder}/NuxAiMemoryStore.UnitTests/bin/Debug/net10.0/NuxAiMemoryStore.UnitTests.dll",
  "args": ["--filter", "FullyQualifiedName~MemoryServiceTests.GivenValidMemory_WhenCreating_ThenRepositoryAddIsCalledWithCorrectData"],
  "cwd": "${workspaceFolder}/NuxAiMemoryStore.UnitTests"
}
```

### Inspect Test Store

Integration tests clean up automatically, but you can inspect during test by adding breakpoint in `TearDown` or modifying to not delete on failure.

---

## Performance Considerations

- Unit tests: Fast (~100ms total), no I/O
- Integration tests: Slower (~2-5s total), create temp directories, start test server
- Run unit tests frequently during development
- Run integration tests before commit/PR
- Full test suite in CI