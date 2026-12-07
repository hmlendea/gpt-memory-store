using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

using NUnit.Framework;

using GptMemoryStore.Service;

namespace GptMemoryStore.IntegrationTests
{
    [TestFixture]
    public sealed class McpProtocolIntegrationTests
    {
        private static readonly SymmetricSecurityKey signingKey = new(
            RandomNumberGenerator.GetBytes(32));
        private string temporaryDirectory = string.Empty;
        private IntegrationTestApplicationFactory baseFactory = null!;
        private WebApplicationFactory<Program> applicationFactory = null!;
        private HttpClient client = null!;

        [SetUp]
        public void SetUp()
        {
            temporaryDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            baseFactory = new(Path.Combine(temporaryDirectory, "memories.json"), "test-api-key");
            applicationFactory = baseFactory.WithWebHostBuilder(builder => builder
                .ConfigureAppConfiguration((context, configuration) => configuration
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["McpSettings:IsEnabled"] = "true",
                        ["McpSettings:Authority"] = "https://issuer.example",
                        ["McpSettings:Resource"] = "https://memory.example/mcp"
                    })));
            applicationFactory = applicationFactory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
                services.PostConfigure<JwtBearerOptions>("McpBearer", options =>
                    options.TokenValidationParameters.IssuerSigningKey = signingKey)));
            client = applicationFactory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new("https://127.0.0.1")
            });
        }

        private void ReconfigureLimits(IEnumerable<KeyValuePair<string, string>> limits)
        {
            client.Dispose();
            applicationFactory.Dispose();

            applicationFactory = baseFactory.WithWebHostBuilder(builder => builder
                .ConfigureAppConfiguration((context, configuration) =>
                {
                    Dictionary<string, string?> settings =
                        new()
                        {
                            ["McpSettings:IsEnabled"] = "true",
                            ["McpSettings:Authority"] = "https://issuer.example",
                            ["McpSettings:Resource"] = "https://memory.example/mcp"
                        };

                    foreach (KeyValuePair<string, string> limit in limits)
                    {
                        settings[limit.Key] = limit.Value;
                    }

                    configuration.AddInMemoryCollection(settings);
                }));
            applicationFactory = applicationFactory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
                services.PostConfigure<JwtBearerOptions>("McpBearer", options =>
                    options.TokenValidationParameters.IssuerSigningKey = signingKey)));
            client = applicationFactory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new("https://127.0.0.1")
            });
        }

        [TearDown]
        public void TearDown()
        {
            client.Dispose();
            applicationFactory.Dispose();
            baseFactory.Dispose();

            if (Directory.Exists(temporaryDirectory))
            {
                Directory.Delete(temporaryDirectory, true);
            }
        }

        [Test]
        public async Task GivenAnUnauthenticatedProtocolClient_WhenConnecting_ThenTheServerChallengesIt()
        {
            HttpClientTransport transport = CreateTransport();

            Assert.That(
                async () => await McpClient.CreateAsync(transport),
                Throws.Exception);
        }

        [Test]
        public async Task GivenAnAuthenticatedProtocolClient_WhenListingTools_ThenAllMemoryToolsAreDiscovered()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();

            Assert.That(
                tools.Select(tool => tool.Name),
                Is.EquivalentTo(["memory_get_all", "memory_get", "memory_get_summaries", "memory_add", "memory_update", "memory_delete"]));
        }

        [Test]
        public async Task GivenAnAuthenticatedProtocolClient_WhenListingTools_ThenAnnotationsAreUnchanged()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(FindTool(tools, "memory_get_all").ProtocolTool.Annotations, Is.Not.Null);
                Assert.That(FindTool(tools, "memory_get_all").ProtocolTool.Annotations!.ReadOnlyHint, Is.True);
                Assert.That(FindTool(tools, "memory_get_all").ProtocolTool.Annotations!.IdempotentHint, Is.True);
                Assert.That(FindTool(tools, "memory_get").ProtocolTool.Annotations!.ReadOnlyHint, Is.True);
                Assert.That(FindTool(tools, "memory_get_summaries").ProtocolTool.Annotations!.ReadOnlyHint, Is.True);
                Assert.That(FindTool(tools, "memory_get_summaries").ProtocolTool.Annotations!.IdempotentHint, Is.True);
                Assert.That(FindTool(tools, "memory_add").ProtocolTool.Annotations!.ReadOnlyHint, Is.Not.True);
                Assert.That(FindTool(tools, "memory_add").ProtocolTool.Annotations!.IdempotentHint, Is.Not.True);
                Assert.That(FindTool(tools, "memory_update").ProtocolTool.Annotations!.DestructiveHint, Is.True);
                Assert.That(FindTool(tools, "memory_delete").ProtocolTool.Annotations!.DestructiveHint, Is.True);
            }
        }

        [TestCase("memory_add")]
        [TestCase("memory_update")]
        public async Task GivenAnAuthenticatedProtocolClient_WhenInspectingWriteToolSchemas_ThenSummaryIsOptionalAndNullable(
            string toolName)
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();
            JsonElement schema = FindTool(tools, toolName).ProtocolTool.InputSchema;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(schema.GetProperty("properties").TryGetProperty("summary", out JsonElement summary), Is.True);
                Assert.That(
                    summary.GetProperty("type").EnumerateArray().Select(item => item.GetString()),
                    Is.EqualTo(["string", "null"]));
                Assert.That(
                    schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()),
                    Has.No.Member("summary"));
            }
        }

        [Test]
        public async Task GivenSummary_WhenAdding_ThenStructuredContentAndStoredRecordIncludeSummary()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            CallToolResult added = await mcpClient.CallToolAsync(
                "memory_add",
                new Dictionary<string, object?>
                {
                    ["content"] = "Solaire of Astora enjoys Dark Souls.",
                    ["source"] = "An explicit user request.",
                    ["confidence"] = 0.613m,
                    ["summary"] = "Solaire enjoys Dark Souls."
                });

            string id = added.StructuredContent!.Value.GetProperty("id").GetString()!;
            CallToolResult retrieved = await mcpClient.CallToolAsync(
                "memory_get",
                new Dictionary<string, object?> { ["id"] = id });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(added.IsError, Is.Not.True);
                Assert.That(
                    added.StructuredContent!.Value.GetProperty("summary").GetString(),
                    Is.EqualTo("Solaire enjoys Dark Souls."));
                Assert.That(
                    retrieved.StructuredContent!.Value.GetProperty("summary").GetString(),
                    Is.EqualTo("Solaire enjoys Dark Souls."));
            }
        }

        [Test]
        public async Task GivenNoSummary_WhenAdding_ThenStructuredContentIncludesEmptySummary()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            CallToolResult added = await mcpClient.CallToolAsync(
                "memory_add",
                new Dictionary<string, object?>
                {
                    ["content"] = "Solaire of Astora enjoys Dark Souls.",
                    ["source"] = "An explicit user request.",
                    ["confidence"] = 0.613m,
                    ["summary"] = null
                });

            Assert.That(
                added.StructuredContent!.Value.GetProperty("summary").GetString(),
                Is.EqualTo(string.Empty));
        }

        [Test]
        public async Task GivenSummary_WhenUpdating_ThenStructuredContentIncludesTheReplacementSummary()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string id = await AddMemoryAsync(mcpClient, "Original content.", "Original summary.");

            CallToolResult updated = await mcpClient.CallToolAsync(
                "memory_update",
                new Dictionary<string, object?>
                {
                    ["id"] = id,
                    ["content"] = "Replacement content.",
                    ["source"] = "An explicit user request.",
                    ["confidence"] = 0.613m,
                    ["summary"] = "Replacement summary."
                });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(updated.IsError, Is.Not.True);
                Assert.That(
                    updated.StructuredContent!.Value.GetProperty("summary").GetString(),
                    Is.EqualTo("Replacement summary."));
                Assert.That(
                    updated.StructuredContent!.Value.GetProperty("content").GetString(),
                    Is.EqualTo("Replacement content."));
            }
        }

        [Test]
        public async Task GivenAnAuthenticatedProtocolClient_WhenInspectingGetAllSchema_ThenPaginationParametersAreOptionalNullableIntegers()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();
            JsonElement schema = FindTool(tools, "memory_get_all").ProtocolTool.InputSchema;
            JsonElement properties = schema.GetProperty("properties");
            string[] parameters = ["page", "pageSize"];

            using (Assert.EnterMultipleScope())
            {
                foreach (string parameter in parameters)
                {
                    Assert.That(properties.TryGetProperty(parameter, out JsonElement property), Is.True);
                    Assert.That(
                        property.GetProperty("type").EnumerateArray().Select(item => item.GetString()),
                        Is.EqualTo(["integer", "null"]));

                    bool isRequired = schema.TryGetProperty("required", out JsonElement required) &&
                        required.EnumerateArray().Select(item => item.GetString()).Contains(parameter);
                    Assert.That(isRequired, Is.False);
                }
            }
        }

        [Test]
        public async Task GivenOmittedPagination_WhenCallingGetAll_ThenTheFirstPageAndMetadataAreReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "First content.", "First summary.");
            await AddMemoryAsync(mcpClient, "Second content.", "Second summary.");

            CallToolResult all = await mcpClient.CallToolAsync("memory_get_all", null);
            JsonElement structured = all.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(all.IsError, Is.Not.True);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(2));
                Assert.That(structured.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("pageSize").GetInt32(), Is.EqualTo(50));
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.EqualTo(2));
                Assert.That(structured.GetProperty("totalPages").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(structured.GetProperty("nextPage").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }
        }

        [Test]
        public async Task GivenMoreRecordsThanOnePage_WhenCallingGetAll_ThenHasMoreIsTrueAndNextPagePointsToTheNextPage()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            List<string> identifiers = await AddLargeMemoryCollectionAsync(mcpClient);

            CallToolResult all = await mcpClient.CallToolAsync("memory_get_all", null);
            JsonElement structured = all.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(structured.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.EqualTo(identifiers.Count));
                Assert.That(structured.GetProperty("count").GetInt32(), Is.LessThan(identifiers.Count));
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.True);
                Assert.That(structured.GetProperty("nextPage").GetInt32(), Is.EqualTo(2));
            }
        }

        [Test]
        public async Task GivenLastPage_WhenCallingGetAll_ThenHasMoreIsFalseAndNextPageIsNull()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            List<string> identifiers = await AddLargeMemoryCollectionAsync(mcpClient);

            CallToolResult firstPage = await mcpClient.CallToolAsync("memory_get_all", null);
            int totalPages = firstPage.StructuredContent!.Value.GetProperty("totalPages").GetInt32();

            CallToolResult lastPage = await mcpClient.CallToolAsync(
                "memory_get_all",
                new Dictionary<string, object?> { ["page"] = totalPages });
            JsonElement structured = lastPage.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(structured.GetProperty("page").GetInt32(), Is.EqualTo(totalPages));
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.EqualTo(identifiers.Count));
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(structured.GetProperty("nextPage").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }
        }

        [Test]
        public async Task GivenEveryPage_WhenConcatenatingResults_ThenTheCompleteCollectionIsReturnedWithoutDuplicates()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            List<string> expectedIdentifiers = await AddLargeMemoryCollectionAsync(mcpClient);

            List<string> actualIdentifiers = [];
            int page = 1;
            bool hasMore;

            do
            {
                CallToolResult result = await mcpClient.CallToolAsync(
                    "memory_get_all",
                    new Dictionary<string, object?> { ["page"] = page });
                JsonElement structured = result.StructuredContent!.Value;
                actualIdentifiers.AddRange(structured
                    .GetProperty("memories")
                    .EnumerateArray()
                    .Select(memory => memory.GetProperty("id").GetString()!));
                hasMore = structured.GetProperty("hasMore").GetBoolean();
                page++;
            }
            while (hasMore);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(actualIdentifiers, Has.Count.EqualTo(expectedIdentifiers.Count));
                Assert.That(actualIdentifiers.Distinct().Count(), Is.EqualTo(expectedIdentifiers.Count));
                Assert.That(actualIdentifiers, Is.EquivalentTo(expectedIdentifiers));
            }
        }

        [Test]
        public async Task GivenTheSeededCollection_WhenSerialisingEveryPage_ThenTheResponseStaysWithinTheResponseBudget()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddLargeMemoryCollectionAsync(mcpClient);

            int page = 1;
            bool hasMore;

            do
            {
                CallToolResult result = await mcpClient.CallToolAsync(
                    "memory_get_all",
                    new Dictionary<string, object?> { ["page"] = page });
                string serialised = result.StructuredContent!.Value.GetRawText();

                Assert.That(
                    serialised.Length,
                    Is.LessThanOrEqualTo(new MemoryLimits().MaxResponseCharacters),
                    $"Page {page} serialises above the maximum response size.");

                hasMore = result.StructuredContent!.Value.GetProperty("hasMore").GetBoolean();
                page++;
            }
            while (hasMore);
        }

        [Test]
        public async Task GivenPageSizeAboveConfiguredMaximum_WhenCallingGetAll_ThenTheToolFails()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_all",
                new Dictionary<string, object?> { ["pageSize"] = 201 });

            Assert.That(result.IsError, Is.True);
        }

        [Test]
        public async Task GivenStoredMemories_WhenGettingAll_ThenTheFirstPageIncludesSummaries()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "First content.", "First summary.");
            await AddMemoryAsync(mcpClient, "Second content.", "Second summary.");

            CallToolResult all = await mcpClient.CallToolAsync("memory_get_all", null);

            JsonElement memories = all.StructuredContent!.Value.GetProperty("memories");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(memories.GetArrayLength(), Is.EqualTo(2));
                Assert.That(all.StructuredContent!.Value.GetProperty("count").GetInt32(), Is.EqualTo(2));
                Assert.That(
                    memories.EnumerateArray().Select(memory => memory.GetProperty("summary").GetString()),
                    Is.EquivalentTo(["First summary.", "Second summary."]));
            }
        }

        [Test]
        public async Task GivenAnAuthenticatedProtocolClient_WhenInspectingGetSummariesSchema_ThenPaginationParametersAreOptionalNullableIntegers()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();
            JsonElement schema = FindTool(tools, "memory_get_summaries").ProtocolTool.InputSchema;
            JsonElement properties = schema.GetProperty("properties");
            string[] parameters = ["page", "pageSize"];

            using (Assert.EnterMultipleScope())
            {
                foreach (string parameter in parameters)
                {
                    Assert.That(properties.TryGetProperty(parameter, out JsonElement property), Is.True);
                    Assert.That(
                        property.GetProperty("type").EnumerateArray().Select(item => item.GetString()),
                        Is.EqualTo(["integer", "null"]));

                    bool isRequired = schema.TryGetProperty("required", out JsonElement required) &&
                        required.EnumerateArray().Select(item => item.GetString()).Contains(parameter);
                    Assert.That(isRequired, Is.False);
                }
            }
        }

        [Test]
        public async Task GivenAnAuthenticatedProtocolClient_WhenInspectingGetSummariesAnnotations_ThenItIsReadOnlyAndIdempotent()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();
            McpClientTool tool = FindTool(tools, "memory_get_summaries");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(tool.ProtocolTool.Annotations, Is.Not.Null);
                Assert.That(tool.ProtocolTool.Annotations!.ReadOnlyHint, Is.True);
                Assert.That(tool.ProtocolTool.Annotations!.IdempotentHint, Is.True);
                Assert.That(tool.ProtocolTool.Annotations!.OpenWorldHint, Is.Not.True);
            }
        }

        [Test]
        public async Task GivenOmittedPagination_WhenCallingGetSummaries_ThenDefaultPageAndSizeAreUsed()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "First content.", "First summary.");
            await AddMemoryAsync(mcpClient, "Second content.", "Second summary.");

            CallToolResult summaries = await mcpClient.CallToolAsync("memory_get_summaries", null);
            JsonElement structured = summaries.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(summaries.IsError, Is.Not.True);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(2));
                Assert.That(structured.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("pageSize").GetInt32(), Is.EqualTo(50));
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.EqualTo(2));
                Assert.That(structured.GetProperty("totalPages").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(structured.GetProperty("nextPage").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }
        }

        [Test]
        public async Task GivenExplicitPagination_WhenCallingGetSummaries_ThenSummariesAndMetadataAreReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "First content.", "First summary.");
            await AddMemoryAsync(mcpClient, "Second content.", "Second summary.");

            CallToolResult summaries = await mcpClient.CallToolAsync(
                "memory_get_summaries",
                new Dictionary<string, object?> { ["page"] = 1, ["pageSize"] = 1 });
            JsonElement structured = summaries.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(structured.GetProperty("summaries").GetArrayLength(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("pageSize").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.EqualTo(2));
                Assert.That(structured.GetProperty("totalPages").GetInt32(), Is.EqualTo(2));
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.True);
                Assert.That(structured.GetProperty("nextPage").GetInt32(), Is.EqualTo(2));
            }
        }

        [Test]
        public async Task GivenMemoryWithSummary_WhenCallingGetSummaries_ThenSummaryFieldsMatch()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string id = await AddMemoryAsync(mcpClient, "Content.", "Summary.");

            CallToolResult summaries = await mcpClient.CallToolAsync("memory_get_summaries", null);
            JsonElement item = summaries.StructuredContent!.Value.GetProperty("summaries")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(item.GetProperty("id").GetString(), Is.EqualTo(id));
                Assert.That(item.GetProperty("summary").GetString(), Is.EqualTo("Summary."));
                Assert.That(item.TryGetProperty("content", out _), Is.False);
                Assert.That(item.TryGetProperty("source", out _), Is.False);
                Assert.That(item.TryGetProperty("confidence", out _), Is.False);
            }
        }

        [Test]
        public async Task GivenLegacyMemoryWithoutSummary_WhenCallingGetSummaries_ThenEmptySummaryIsReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "Content.", string.Empty);

            CallToolResult summaries = await mcpClient.CallToolAsync("memory_get_summaries", null);
            JsonElement item = summaries.StructuredContent!.Value.GetProperty("summaries")[0];

            Assert.That(item.GetProperty("summary").GetString(), Is.EqualTo(string.Empty));
        }

        [Test]
        public async Task GivenManyMemories_WhenCallingGetSummaries_ThenTheFirstBudgetSafePageIsReturnedWithHasMoreAndNextPage()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            List<string> identifiers = await AddLargeSummaryCollectionAsync(mcpClient);

            CallToolResult summaries = await mcpClient.CallToolAsync("memory_get_summaries", null);
            JsonElement structured = summaries.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.EqualTo(identifiers.Count));
                Assert.That(structured.GetProperty("count").GetInt32(), Is.LessThan(identifiers.Count));
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.True);
                Assert.That(structured.GetProperty("nextPage").GetInt32(), Is.EqualTo(2));
            }
        }

        [Test]
        public async Task GivenEverySummaryPage_WhenCallingGetSummaries_ThenTheSerialisedResponseStaysWithinTheBudget()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddLargeSummaryCollectionAsync(mcpClient);

            int page = 1;
            bool hasMore;

            do
            {
                CallToolResult result = await mcpClient.CallToolAsync(
                    "memory_get_summaries",
                    new Dictionary<string, object?> { ["page"] = page });
                string serialised = result.StructuredContent!.Value.GetRawText();

                Assert.That(
                    serialised.Length,
                    Is.LessThanOrEqualTo(new MemoryLimits().MaxResponseCharacters),
                    $"Summary page {page} serialises above the maximum response size.");

                hasMore = result.StructuredContent!.Value.GetProperty("hasMore").GetBoolean();
                page++;
            }
            while (hasMore);
        }

        [Test]
        public async Task GivenPageSizeAboveConfiguredMaximum_WhenCallingGetSummaries_ThenTheToolFails()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_summaries",
                new Dictionary<string, object?> { ["pageSize"] = 201 });

            Assert.That(result.IsError, Is.True);
        }

        [Test]
        public async Task GivenALoweredSummaryBudget_WhenCallingGetSummaries_ThenThePageStopsAtTheBudgetAndContinues()
        {
            ReconfigureLimits(
                new Dictionary<string, string>
                {
                    ["LimitsSettings:MaxSummaryPageCharacters"] = "600",
                    ["LimitsSettings:RecordMetadataReserveCharacters"] = "100",
                    ["LimitsSettings:MaxResponseCharacters"] = "2000",
                    ["LimitsSettings:MaxFullMemoryPageCharacters"] = "2000",
                    ["LimitsSettings:MaxContentLength"] = "1000"
                });

            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            List<string> identifiers = await AddLargeMemoryCollectionAsync(mcpClient);

            CallToolResult firstPage = await mcpClient.CallToolAsync("memory_get_summaries", null);
            JsonElement structured = firstPage.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.EqualTo(identifiers.Count));
                Assert.That(structured.GetProperty("count").GetInt32(), Is.LessThan(identifiers.Count));
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.True);
                Assert.That(structured.GetProperty("nextPage").GetInt32(), Is.EqualTo(2));
            }
        }

        [Test]
        public async Task GivenAnAuthenticatedProtocolClient_WhenCallingGetById_ThenTheSingleMemoryContractIsUnchanged()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string id = await AddMemoryAsync(mcpClient, "Content.", "Summary.");

            CallToolResult retrieved = await mcpClient.CallToolAsync(
                "memory_get",
                new Dictionary<string, object?> { ["id"] = id });
            JsonElement structured = retrieved.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(structured.GetProperty("id").GetString(), Is.EqualTo(id));
                Assert.That(structured.GetProperty("content").GetString(), Is.EqualTo("Content."));
                Assert.That(structured.GetProperty("summary").GetString(), Is.EqualTo("Summary."));
                Assert.That(structured.GetProperty("source").GetString(), Is.EqualTo("An explicit user request."));
                Assert.That(structured.GetProperty("confidence").GetDecimal(), Is.EqualTo(0.613m));
                Assert.That(structured.TryGetProperty("page", out _), Is.False);
                Assert.That(structured.TryGetProperty("hasMore", out _), Is.False);
            }
        }

        private static async Task<List<string>> AddLargeMemoryCollectionAsync(McpClient mcpClient)
        {
            List<string> identifiers = [];
            string content = new('c', 1000);

            for (int index = 0; index < 22; index++)
            {
                identifiers.Add(await AddMemoryAsync(mcpClient, content, $"Summary {index}."));
            }

            return identifiers;
        }

        private static async Task<List<string>> AddLargeSummaryCollectionAsync(McpClient mcpClient)
        {
            List<string> identifiers = [];
            string summary = new('s', 500);

            for (int index = 0; index < 20; index++)
            {
                identifiers.Add(await AddMemoryAsync(mcpClient, "Content.", summary));
            }

            return identifiers;
        }

        private async Task<McpClient> CreateAuthenticatedClientAsync()
        {
            client.DefaultRequestHeaders.Authorization = new(
                "Bearer",
                CreateToken("memories"));

            return await McpClient.CreateAsync(CreateTransport());
        }

        private static McpClientTool FindTool(IEnumerable<McpClientTool> tools, string name)
            => tools.Single(tool => string.Equals(tool.Name, name, StringComparison.Ordinal));

        private static async Task<string> AddMemoryAsync(
            McpClient mcpClient,
            string content,
            string summary)
        {
            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_add",
                new Dictionary<string, object?>
                {
                    ["content"] = content,
                    ["source"] = "An explicit user request.",
                    ["confidence"] = 0.613m,
                    ["summary"] = summary
                });

            return result.StructuredContent!.Value.GetProperty("id").GetString()!;
        }

        private HttpClientTransport CreateTransport()
        {
            HttpClientTransportOptions transportOptions = new()
            {
                Endpoint = new Uri("https://127.0.0.1/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp
            };

            return new(transportOptions, client, null, false);
        }

        private static string CreateToken(string scope)
        {
            SecurityTokenDescriptor descriptor = new()
            {
                Issuer = "https://issuer.example",
                Audience = "https://memory.example/mcp",
                Claims = new Dictionary<string, object> { ["scope"] = scope },
                SigningCredentials = new(signingKey, SecurityAlgorithms.HmacSha256),
                Expires = DateTime.UtcNow.AddMinutes(5)
            };

            return new JsonWebTokenHandler().CreateToken(descriptor);
        }
    }
}
