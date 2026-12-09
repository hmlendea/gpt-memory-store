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

using NuxAiMemoryStore.Service;

namespace NuxAiMemoryStore.IntegrationTests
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
            => ReconfigureWithSettings(limits);

        private void ReconfigureWithSettings(IEnumerable<KeyValuePair<string, string>> settingsOverrides)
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

                    foreach (KeyValuePair<string, string> setting in settingsOverrides)
                    {
                        settings[setting.Key] = setting.Value;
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
                Is.EquivalentTo(["memory_get_all", "memory_get", "memory_get_many", "memory_get_summaries", "memory_get_by_tag", "memory_get_summaries_by_tag", "memory_get_tags", "memory_search", "memory_search_summaries", "memory_add", "memory_update", "memory_delete"]));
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
                Assert.That(FindTool(tools, "memory_get_many").ProtocolTool.Annotations!.ReadOnlyHint, Is.True);
                Assert.That(FindTool(tools, "memory_get_many").ProtocolTool.Annotations!.IdempotentHint, Is.True);
                Assert.That(FindTool(tools, "memory_get_summaries").ProtocolTool.Annotations!.ReadOnlyHint, Is.True);
                Assert.That(FindTool(tools, "memory_get_summaries").ProtocolTool.Annotations!.IdempotentHint, Is.True);
                Assert.That(FindTool(tools, "memory_get_tags").ProtocolTool.Annotations!.ReadOnlyHint, Is.True);
                Assert.That(FindTool(tools, "memory_get_tags").ProtocolTool.Annotations!.IdempotentHint, Is.True);
                Assert.That(FindTool(tools, "memory_get_by_tag").ProtocolTool.Annotations!.ReadOnlyHint, Is.True);
                Assert.That(FindTool(tools, "memory_get_by_tag").ProtocolTool.Annotations!.IdempotentHint, Is.True);
                Assert.That(FindTool(tools, "memory_get_by_tag").ProtocolTool.Annotations!.OpenWorldHint, Is.Not.True);
                Assert.That(FindTool(tools, "memory_get_summaries_by_tag").ProtocolTool.Annotations!.ReadOnlyHint, Is.True);
                Assert.That(FindTool(tools, "memory_get_summaries_by_tag").ProtocolTool.Annotations!.IdempotentHint, Is.True);
                Assert.That(FindTool(tools, "memory_get_summaries_by_tag").ProtocolTool.Annotations!.OpenWorldHint, Is.Not.True);
                Assert.That(FindTool(tools, "memory_search").ProtocolTool.Annotations!.ReadOnlyHint, Is.True);
                Assert.That(FindTool(tools, "memory_search").ProtocolTool.Annotations!.IdempotentHint, Is.True);
                Assert.That(FindTool(tools, "memory_search").ProtocolTool.Annotations!.OpenWorldHint, Is.Not.True);
                Assert.That(FindTool(tools, "memory_search_summaries").ProtocolTool.Annotations!.ReadOnlyHint, Is.True);
                Assert.That(FindTool(tools, "memory_search_summaries").ProtocolTool.Annotations!.IdempotentHint, Is.True);
                Assert.That(FindTool(tools, "memory_search_summaries").ProtocolTool.Annotations!.OpenWorldHint, Is.Not.True);
                Assert.That(FindTool(tools, "memory_add").ProtocolTool.Annotations!.ReadOnlyHint, Is.Not.True);
                Assert.That(FindTool(tools, "memory_add").ProtocolTool.Annotations!.IdempotentHint, Is.Not.True);
                Assert.That(FindTool(tools, "memory_update").ProtocolTool.Annotations!.DestructiveHint, Is.True);
                Assert.That(FindTool(tools, "memory_delete").ProtocolTool.Annotations!.DestructiveHint, Is.True);
            }
        }

        [Test]
        public async Task GivenAnAuthenticatedProtocolClient_WhenListingTools_ThenWriteToolDescriptionsRequireBritishEnglish()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();
            string addDescription = FindTool(tools, "memory_add").ProtocolTool.Description!;
            string updateDescription = FindTool(tools, "memory_update").ProtocolTool.Description!;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(addDescription, Does.Contain("British English"));
                Assert.That(addDescription, Does.Contain("content, summary, tags and source"));
                Assert.That(updateDescription, Does.Contain("British English"));
                Assert.That(updateDescription, Does.Contain("content, summary, tags and source"));
            }
        }

        [Test]
        public async Task GivenAConfiguredLanguage_WhenListingTools_ThenWriteToolDescriptionsUseTheConfiguredLanguage()
        {
            ReconfigureWithSettings(new Dictionary<string, string>
            {
                ["MemorySettings:Language"] = "Norwegian"
            });

            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(FindTool(tools, "memory_add").ProtocolTool.Description, Does.Contain("Norwegian"));
                Assert.That(FindTool(tools, "memory_update").ProtocolTool.Description, Does.Contain("Norwegian"));
                Assert.That(FindTool(tools, "memory_add").ProtocolTool.Description, Does.Not.Contain("British English"));
            }
        }

        [Test]
        public async Task GivenAConfiguredLanguage_WhenListingSearchAndTagTools_ThenTheirInputsUseTheConfiguredLanguage()
        {
            ReconfigureWithSettings(new Dictionary<string, string>
            {
                ["MemorySettings:Language"] = "Norwegian"
            });

            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(FindTool(tools, "memory_get_by_tag").ProtocolTool.Description, Does.Contain("Norwegian").And.Contain("the tag must use it"));
                Assert.That(FindTool(tools, "memory_get_summaries_by_tag").ProtocolTool.Description, Does.Contain("Norwegian").And.Contain("the tag must use it"));
                Assert.That(FindTool(tools, "memory_search").ProtocolTool.Description, Does.Contain("Norwegian").And.Contain("search terms must use it"));
                Assert.That(FindTool(tools, "memory_search_summaries").ProtocolTool.Description, Does.Contain("Norwegian").And.Contain("search terms must use it"));
            }
        }

        [Test]
        public async Task GivenLanguageEnforcementDisabled_WhenListingTools_ThenWriteToolDescriptionsOmitTheLanguageRequirement()
        {
            ReconfigureWithSettings(new Dictionary<string, string>
            {
                ["MemorySettings:IsLanguageEnforced"] = "false"
            });

            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();

            Assert.That(FindTool(tools, "memory_add").ProtocolTool.Description, Does.Not.Contain("British English"));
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

        [Test]
        public async Task GivenAnAuthenticatedProtocolClient_WhenInspectingGetManySchema_ThenIdsIsARequiredArray()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();
            JsonElement schema = FindTool(tools, "memory_get_many").ProtocolTool.InputSchema;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(schema.GetProperty("properties").TryGetProperty("ids", out JsonElement ids), Is.True);
                Assert.That(ids.GetProperty("type").GetString(), Is.EqualTo("array"));
                Assert.That(
                    schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()),
                    Has.Member("ids"));
            }
        }

        [Test]
        public async Task GivenAnAuthenticatedProtocolClient_WhenInspectingGetManyAnnotations_ThenItIsReadOnlyAndIdempotent()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();
            McpClientTool tool = FindTool(tools, "memory_get_many");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(tool.ProtocolTool.Annotations, Is.Not.Null);
                Assert.That(tool.ProtocolTool.Annotations!.ReadOnlyHint, Is.True);
                Assert.That(tool.ProtocolTool.Annotations!.IdempotentHint, Is.True);
                Assert.That(tool.ProtocolTool.Annotations!.OpenWorldHint, Is.Not.True);
            }
        }

        [Test]
        public async Task GivenKnownIds_WhenCallingGetMany_ThenMemoriesAreReturnedInRequestOrder()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string firstId = await AddMemoryAsync(mcpClient, "First content.", "First summary.");
            string secondId = await AddMemoryAsync(mcpClient, "Second content.", "Second summary.");

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_many",
                new Dictionary<string, object?> { ["ids"] = new List<string> { secondId, firstId } });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(
                    structured.GetProperty("memories").EnumerateArray().Select(memory =>
                        memory.GetProperty("id").GetString()),
                    Is.EqualTo([secondId, firstId]));
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(2));
                Assert.That(structured.GetProperty("missingIds").GetArrayLength(), Is.EqualTo(0));
                Assert.That(structured.GetProperty("omittedIds").GetArrayLength(), Is.EqualTo(0));
            }
        }

        [Test]
        public async Task GivenCommaSeparatedIds_WhenCallingGetMany_ThenTheyAreSplitAndTrimmed()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string firstId = await AddMemoryAsync(mcpClient, "First content.", "First summary.");
            string secondId = await AddMemoryAsync(mcpClient, "Second content.", "Second summary.");

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_many",
                new Dictionary<string, object?> { ["ids"] = new List<string> { $" {firstId}, {secondId} " } });
            JsonElement structured = result.StructuredContent!.Value;

            Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(2));
        }

        [Test]
        public async Task GivenDuplicateIds_WhenCallingGetMany_ThenEachMemoryAppearsOnce()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string identifier = await AddMemoryAsync(mcpClient, "Duplicate content.", "Duplicate summary.");

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_many",
                new Dictionary<string, object?> { ["ids"] = new List<string> { identifier, $" {identifier} ", identifier } });
            JsonElement structured = result.StructuredContent!.Value;

            Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(1));
        }

        [Test]
        public async Task GivenUnknownIds_WhenCallingGetMany_ThenMissingIdsAreReturnedWithTheFoundMemories()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string identifier = await AddMemoryAsync(mcpClient, "Known content.", "Known summary.");

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_many",
                new Dictionary<string, object?> { ["ids"] = new List<string> { identifier, "unknown-id" } });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(
                    structured.GetProperty("missingIds").EnumerateArray().Single().GetString(),
                    Is.EqualTo("unknown-id"));
            }
        }

        [TestCaseSource(nameof(InvalidIdCollections))]
        public async Task GivenEmptyOrBlankIds_WhenCallingGetMany_ThenTheToolFails(IEnumerable<string> ids)
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_many",
                new Dictionary<string, object?> { ["ids"] = ids });

            Assert.That(result.IsError, Is.True);
        }

        [Test]
        public async Task GivenIdsAboveConfiguredMaximum_WhenCallingGetMany_ThenTheToolFails()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string[] ids = [.. Enumerable.Range(1, 101).Select(index => $"id-{index}")];

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_many",
                new Dictionary<string, object?> { ["ids"] = ids });

            Assert.That(result.IsError, Is.True);
        }

        [Test]
        public async Task GivenKnownIdsWhoseRecordsExceedTheResponseBudget_WhenCallingGetMany_ThenOmittedIdsAreReturned()
        {
            ReconfigureLimits(
                new Dictionary<string, string>
                {
                    ["LimitsSettings:MaxResponseCharacters"] = "1000",
                    ["LimitsSettings:MaxFullMemoryPageCharacters"] = "1000",
                    ["LimitsSettings:MaxSummaryPageCharacters"] = "1000",
                    ["LimitsSettings:MaxContentLength"] = "250"
                });

            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string content = new('b', 250);
            string firstId = await AddMemoryAsync(mcpClient, content, "First summary.");
            string secondId = await AddMemoryAsync(mcpClient, content, "Second summary.");
            string thirdId = await AddMemoryAsync(mcpClient, content, "Third summary.");

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_many",
                new Dictionary<string, object?> { ["ids"] = new List<string> { firstId, secondId, thirdId } });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("omittedIds").GetArrayLength(), Is.EqualTo(2));
                Assert.That(structured.GetProperty("missingIds").GetArrayLength(), Is.EqualTo(0));
                Assert.That(
                    structured.GetRawText().Length,
                    Is.LessThanOrEqualTo(1000),
                    "The batch response serialises above the maximum response size.");
            }
        }

        [Test]
        public async Task GivenBatchResult_WhenInspectingStructuredContent_ThenSummaryAndIdentifierCollectionsArePresent()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string identifier = await AddMemoryAsync(mcpClient, "Content.", "Summary.");

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_many",
                new Dictionary<string, object?> { ["ids"] = new List<string> { identifier, "missing-id" } });
            JsonElement memory = result.StructuredContent!.Value.GetProperty("memories")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(memory.GetProperty("summary").GetString(), Is.EqualTo("Summary."));
                Assert.That(result.StructuredContent!.Value.TryGetProperty("missingIds", out _), Is.True);
                Assert.That(result.StructuredContent!.Value.TryGetProperty("omittedIds", out _), Is.True);
                Assert.That(result.StructuredContent!.Value.TryGetProperty("page", out _), Is.False);
            }
        }

        [TestCase("memory_add")]
        [TestCase("memory_update")]
        public async Task GivenAnAuthenticatedProtocolClient_WhenInspectingWriteToolSchemas_ThenTagsIsOptionalAndNullable(
            string toolName)
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();
            JsonElement schema = FindTool(tools, toolName).ProtocolTool.InputSchema;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(schema.GetProperty("properties").TryGetProperty("tags", out JsonElement tags), Is.True);
                Assert.That(
                    tags.GetProperty("type").EnumerateArray().Select(item => item.GetString()),
                    Is.EqualTo(["array", "null"]));
                Assert.That(
                    schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()),
                    Has.No.Member("tags"));
            }
        }

        [Test]
        public async Task GivenTags_WhenAdding_ThenStructuredContentAndStoredRecordIncludeNormalisedTags()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string id = await AddMemoryAsync(
                mcpClient,
                "Solaire of Astora enjoys Dark Souls.",
                "Solaire enjoys Dark Souls.",
                ["Project", " MCP ", "project"]);

            CallToolResult retrieved = await mcpClient.CallToolAsync(
                "memory_get",
                new Dictionary<string, object?> { ["id"] = id });

            Assert.That(
                retrieved.StructuredContent!.Value.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()),
                Is.EqualTo(["project", "mcp"]));
        }

        [Test]
        public async Task GivenNoTags_WhenAdding_ThenEmptyTagsArrayIsReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string id = await AddMemoryAsync(mcpClient, "Content.", "Summary.");

            CallToolResult retrieved = await mcpClient.CallToolAsync(
                "memory_get",
                new Dictionary<string, object?> { ["id"] = id });

            Assert.That(retrieved.StructuredContent!.Value.GetProperty("tags").GetArrayLength(), Is.Zero);
        }

        [TestCase(21, "tag")]
        [TestCase(1, "invalid tag")]
        public async Task GivenInvalidTags_WhenAddingOrUpdating_ThenTheToolFails(
            int tagCount,
            string tagValue)
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string id = await AddMemoryAsync(mcpClient, "Content.", "Summary.");
            List<string> tags = Enumerable.Range(1, tagCount).Select(index => $"{tagValue}-{index}").ToList();

            CallToolResult added = await mcpClient.CallToolAsync(
                "memory_add",
                new Dictionary<string, object?>
                {
                    ["content"] = "Content.",
                    ["source"] = "An explicit user request.",
                    ["confidence"] = 0.613m,
                    ["tags"] = tags
                });
            CallToolResult updated = await mcpClient.CallToolAsync(
                "memory_update",
                new Dictionary<string, object?>
                {
                    ["id"] = id,
                    ["content"] = "Content.",
                    ["source"] = "An explicit user request.",
                    ["confidence"] = 0.613m,
                    ["tags"] = tags
                });

            using (Assert.EnterMultipleScope())
            {
                Assert.That(added.IsError, Is.True);
                Assert.That(updated.IsError, Is.True);
            }
        }

        [Test]
        public async Task GivenTags_WhenUpdating_ThenTheEntireTagSetIsReplaced()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string id = await AddMemoryAsync(
                mcpClient,
                "Content.",
                "Summary.",
                ["project", "mcp"]);

            CallToolResult updated = await mcpClient.CallToolAsync(
                "memory_update",
                new Dictionary<string, object?>
                {
                    ["id"] = id,
                    ["content"] = "Content.",
                    ["source"] = "An explicit user request.",
                    ["confidence"] = 0.613m,
                    ["tags"] = new List<string> { "replacement" }
                });

            Assert.That(
                updated.StructuredContent!.Value.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()),
                Is.EqualTo(["replacement"]));
        }

        [Test]
        public async Task GivenMemoriesWithTags_WhenGettingSummaries_ThenSummariesExposeTags()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "Content.", "Summary.", ["project", "mcp"]);

            CallToolResult summaries = await mcpClient.CallToolAsync("memory_get_summaries", null);
            JsonElement item = summaries.StructuredContent!.Value.GetProperty("summaries")[0];

            Assert.That(
                item.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()),
                Is.EqualTo(["project", "mcp"]));
        }

        [Test]
        public async Task GivenAnAuthenticatedProtocolClient_WhenInspectingGetTagsSchema_ThenPaginationParametersAreOptionalNullableIntegers()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();
            JsonElement schema = FindTool(tools, "memory_get_tags").ProtocolTool.InputSchema;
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
        public async Task GivenAnAuthenticatedProtocolClient_WhenInspectingGetTagsAnnotations_ThenItIsReadOnlyAndIdempotent()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();
            McpClientTool tool = FindTool(tools, "memory_get_tags");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(tool.ProtocolTool.Annotations, Is.Not.Null);
                Assert.That(tool.ProtocolTool.Annotations!.ReadOnlyHint, Is.True);
                Assert.That(tool.ProtocolTool.Annotations!.IdempotentHint, Is.True);
                Assert.That(tool.ProtocolTool.Annotations!.OpenWorldHint, Is.Not.True);
            }
        }

        [Test]
        public async Task GivenMemoriesWithOverlappingTags_WhenCallingGetTags_ThenDistinctSortedTagsAreReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "First content.", "First summary.", ["zeta", "alpha"]);
            await AddMemoryAsync(mcpClient, "Second content.", "Second summary.", ["alpha", "beta"]);

            CallToolResult tags = await mcpClient.CallToolAsync("memory_get_tags", null);
            JsonElement structured = tags.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(tags.IsError, Is.Not.True);
                Assert.That(
                    structured.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()),
                    Is.EqualTo(["alpha", "beta", "zeta"]));
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(3));
                Assert.That(structured.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("pageSize").GetInt32(), Is.EqualTo(50));
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.EqualTo(3));
                Assert.That(structured.GetProperty("totalPages").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(structured.GetProperty("nextPage").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }
        }

        [Test]
        public async Task GivenNoMemories_WhenCallingGetTags_ThenAnEmptyPageIsReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            CallToolResult tags = await mcpClient.CallToolAsync("memory_get_tags", null);
            JsonElement structured = tags.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(structured.GetProperty("tags").GetArrayLength(), Is.Zero);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.Zero);
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.Zero);
                Assert.That(structured.GetProperty("totalPages").GetInt32(), Is.Zero);
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.False);
            }
        }

        [Test]
        public async Task GivenManyTags_WhenCallingGetTags_ThenTheFirstBudgetSafePageIsReturnedWithHasMoreAndNextPage()
        {
            ReconfigureLimits(
                new Dictionary<string, string>
                {
                    ["LimitsSettings:MaxSummaryPageCharacters"] = "100",
                    ["LimitsSettings:MaxResponseCharacters"] = "2000",
                    ["LimitsSettings:MaxFullMemoryPageCharacters"] = "2000",
                    ["LimitsSettings:MaxContentLength"] = "1000"
                });

            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string[] tags = [.. Enumerable.Range(0, 12).Select(index => $"tag{index:D2}")];
            await AddMemoryAsync(mcpClient, "Content.", "Summary.", tags);

            CallToolResult firstPage = await mcpClient.CallToolAsync("memory_get_tags", null);
            JsonElement structured = firstPage.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.EqualTo(tags.Length));
                Assert.That(structured.GetProperty("count").GetInt32(), Is.LessThan(tags.Length));
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.True);
                Assert.That(structured.GetProperty("nextPage").GetInt32(), Is.EqualTo(2));
            }
        }

        [Test]
        public async Task GivenEveryTagPage_WhenCallingGetTags_ThenEveryTagAppearsOnceAndTheResponseStaysWithinTheBudget()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string[] expectedTags = [.. Enumerable.Range(0, 12).Select(index => $"tag{index:D2}")];
            await AddMemoryAsync(mcpClient, "Content.", "Summary.", expectedTags);

            List<string> actualTags = [];
            int page = 1;
            bool hasMore;

            do
            {
                CallToolResult result = await mcpClient.CallToolAsync(
                    "memory_get_tags",
                    new Dictionary<string, object?> { ["page"] = page, ["pageSize"] = 5 });
                JsonElement structured = result.StructuredContent!.Value;
                actualTags.AddRange(structured
                    .GetProperty("tags")
                    .EnumerateArray()
                    .Select(tag => tag.GetString()!));

                Assert.That(
                    structured.GetRawText().Length,
                    Is.LessThanOrEqualTo(new MemoryLimits().MaxResponseCharacters),
                    $"Tag page {page} serialises above the maximum response size.");

                hasMore = structured.GetProperty("hasMore").GetBoolean();
                page++;
            }
            while (hasMore);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(actualTags, Is.EqualTo(expectedTags));
                Assert.That(actualTags, Is.Unique);
            }
        }

        [Test]
        public async Task GivenPageSizeAboveConfiguredMaximum_WhenCallingGetTags_ThenTheToolFails()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_tags",
                new Dictionary<string, object?> { ["pageSize"] = 201 });

            Assert.That(result.IsError, Is.True);
        }

        [TestCase("memory_get_by_tag")]
        [TestCase("memory_get_summaries_by_tag")]
        public async Task GivenAnAuthenticatedProtocolClient_WhenInspectingTagRetrievalSchemas_ThenTagIsRequiredAndPaginationIsOptional(
            string toolName)
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();
            JsonElement schema = FindTool(tools, toolName).ProtocolTool.InputSchema;
            JsonElement properties = schema.GetProperty("properties");
            string[] optionalParameters = ["page", "pageSize"];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(properties.TryGetProperty("tag", out JsonElement tag), Is.True);
                Assert.That(tag.GetProperty("type").GetString(), Is.EqualTo("string"));
                Assert.That(
                    schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()),
                    Does.Contain("tag"));

                foreach (string parameter in optionalParameters)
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
        public async Task GivenTaggedMemory_WhenCallingGetByTag_ThenFullMemoryIsReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string identifier = await AddMemoryAsync(
                mcpClient,
                "Solaire of Astora enjoys Dark Souls.",
                "Solaire enjoys Dark Souls.",
                ["preferences", "project"]);

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_by_tag",
                new Dictionary<string, object?> { ["tag"] = "preferences" });
            JsonElement structured = result.StructuredContent!.Value;
            JsonElement memory = structured.GetProperty("memories")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(memory.GetProperty("id").GetString(), Is.EqualTo(identifier));
                Assert.That(
                    memory.GetProperty("content").GetString(),
                    Is.EqualTo("Solaire of Astora enjoys Dark Souls."));
                Assert.That(memory.GetProperty("summary").GetString(), Is.EqualTo("Solaire enjoys Dark Souls."));
                Assert.That(
                    memory.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()),
                    Is.EqualTo(["preferences", "project"]));
                Assert.That(memory.TryGetProperty("source", out _), Is.True);
                Assert.That(memory.TryGetProperty("confidence", out _), Is.True);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("pageSize").GetInt32(), Is.EqualTo(50));
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("totalPages").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(structured.GetProperty("nextPage").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }
        }

        [Test]
        public async Task GivenUnknownTag_WhenCallingGetByTag_ThenAnEmptyPageIsReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "Content.", "Summary.", ["preferences"]);

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_by_tag",
                new Dictionary<string, object?> { ["tag"] = "unknown" });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(structured.GetProperty("memories").GetArrayLength(), Is.Zero);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.Zero);
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.Zero);
                Assert.That(structured.GetProperty("totalPages").GetInt32(), Is.Zero);
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.False);
            }
        }

        [TestCase("Not A Tag")]
        [TestCase("UPPERCASE!")]
        [TestCase(" ")]
        public async Task GivenMalformedTag_WhenCallingGetByTag_ThenTheToolFails(string tag)
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_by_tag",
                new Dictionary<string, object?> { ["tag"] = tag });

            Assert.That(result.IsError, Is.True);
        }

        [Test]
        public async Task GivenMixedCaseTag_WhenCallingGetByTag_ThenMatchingIsCaseInsensitive()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "Content.", "Summary.", ["preferences"]);

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_by_tag",
                new Dictionary<string, object?> { ["tag"] = "  PreFerences " });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(1));
            }
        }

        [Test]
        public async Task GivenSubstringTag_WhenCallingGetByTag_ThenNoFalsePositiveIsReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "Workshop content.", "Workshop summary.", ["workshop"]);

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_by_tag",
                new Dictionary<string, object?> { ["tag"] = "work" });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(structured.GetProperty("memories").GetArrayLength(), Is.Zero);
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.Zero);
            }
        }

        [Test]
        public async Task GivenOmittedPagination_WhenCallingGetByTag_ThenDefaultsAreUsed()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "Content.", "Summary.", ["preferences"]);

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_by_tag",
                new Dictionary<string, object?> { ["tag"] = "preferences" });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(structured.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(
                    structured.GetProperty("pageSize").GetInt32(),
                    Is.EqualTo(new MemoryLimits().DefaultPageSize));
            }
        }

        [Test]
        public async Task GivenManyTaggedMemories_WhenCallingGetByTag_ThenThePageStaysWithinTheResponseBudget()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            for (int index = 0; index < 22; index++)
            {
                await AddMemoryAsync(
                    mcpClient,
                    new string('c', 1000),
                    $"Summary {index}.",
                    ["preferences"]);
            }

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_by_tag",
                new Dictionary<string, object?> { ["tag"] = "preferences" });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.EqualTo(22));
                Assert.That(
                    structured.GetProperty("count").GetInt32(),
                    Is.LessThanOrEqualTo(new MemoryLimits().MaxPageSize));
                Assert.That(
                    structured.GetRawText().Length,
                    Is.LessThanOrEqualTo(new MemoryLimits().MaxResponseCharacters));
            }
        }

        [Test]
        public async Task GivenTaggedMemories_WhenCallingGetSummariesByTag_ThenSummariesExposeTagsAndNoContent()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string identifier = await AddMemoryAsync(
                mcpClient,
                "Solaire of Astora enjoys Dark Souls.",
                "Solaire enjoys Dark Souls.",
                ["preferences", "project"]);

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_summaries_by_tag",
                new Dictionary<string, object?> { ["tag"] = "project" });
            JsonElement structured = result.StructuredContent!.Value;
            JsonElement summary = structured.GetProperty("summaries")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(summary.GetProperty("id").GetString(), Is.EqualTo(identifier));
                Assert.That(summary.GetProperty("summary").GetString(), Is.EqualTo("Solaire enjoys Dark Souls."));
                Assert.That(
                    summary.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()),
                    Is.EqualTo(["preferences", "project"]));
                Assert.That(summary.TryGetProperty("content", out _), Is.False);
                Assert.That(summary.TryGetProperty("source", out _), Is.False);
                Assert.That(summary.TryGetProperty("confidence", out _), Is.False);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.False);
            }
        }

        [Test]
        public async Task GivenUnknownTag_WhenCallingGetSummariesByTag_ThenAnEmptyPageIsReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "Content.", "Summary.", ["preferences"]);

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_get_summaries_by_tag",
                new Dictionary<string, object?> { ["tag"] = "unknown" });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(structured.GetProperty("summaries").GetArrayLength(), Is.Zero);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.Zero);
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.Zero);
                Assert.That(structured.GetProperty("totalPages").GetInt32(), Is.Zero);
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.False);
            }
        }

        [Test]
        public async Task GivenTheSameTag_WhenCallingMcpAndRest_ThenEquivalentRecordsAreReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string identifier = await AddMemoryAsync(
                mcpClient,
                "Equivalent content.",
                "Equivalent summary.",
                ["preferences"]);

            CallToolResult mcpResult = await mcpClient.CallToolAsync(
                "memory_get_by_tag",
                new Dictionary<string, object?> { ["tag"] = "preferences" });
            JsonElement mcpMemory = mcpResult.StructuredContent!.Value.GetProperty("memories")[0];

            using HttpRequestMessage request = CreateAuthenticatedRequest(
                HttpMethod.Get,
                "/Memories/by-tag/preferences");
            using HttpResponseMessage restResponse = await client.SendAsync(request);
            using JsonDocument restDocument = JsonDocument.Parse(await restResponse.Content.ReadAsStringAsync());
            JsonElement restMemory = restDocument.RootElement.GetProperty("content").GetProperty("memories")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(mcpResult.IsError, Is.Not.True);
                Assert.That(restResponse.IsSuccessStatusCode, Is.True);
                Assert.That(mcpMemory.GetProperty("id").GetString(), Is.EqualTo(identifier));
                Assert.That(mcpMemory.GetProperty("id").GetString(), Is.EqualTo(restMemory.GetProperty("id").GetString()));
                Assert.That(mcpMemory.GetProperty("content").GetString(), Is.EqualTo(restMemory.GetProperty("content").GetString()));
                Assert.That(mcpMemory.GetProperty("summary").GetString(), Is.EqualTo(restMemory.GetProperty("summary").GetString()));
                Assert.That(
                    mcpMemory.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()),
                    Is.EqualTo(restMemory.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString())));
            }
        }

        [TestCase("memory_search")]
        [TestCase("memory_search_summaries")]
        public async Task GivenAnAuthenticatedProtocolClient_WhenInspectingSearchSchemas_ThenPatternIsRequiredAndPaginationIsOptional(
            string toolName)
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            IList<McpClientTool> tools = await mcpClient.ListToolsAsync();
            JsonElement schema = FindTool(tools, toolName).ProtocolTool.InputSchema;
            JsonElement properties = schema.GetProperty("properties");
            string[] optionalParameters = ["page", "pageSize"];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(properties.TryGetProperty("pattern", out JsonElement pattern), Is.True);
                Assert.That(pattern.GetProperty("type").GetString(), Is.EqualTo("string"));
                Assert.That(
                    schema.GetProperty("required").EnumerateArray().Select(item => item.GetString()),
                    Does.Contain("pattern"));

                foreach (string parameter in optionalParameters)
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
        public async Task GivenContentMatch_WhenCallingSearch_ThenMatchingMemoriesAreReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string identifier = await AddMemoryAsync(mcpClient, "Solaire of Astora enjoys Dark Souls.", "A summary.");

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_search",
                new Dictionary<string, object?> { ["pattern"] = "Solaire" });
            JsonElement structured = result.StructuredContent!.Value;
            JsonElement memory = structured.GetProperty("memories")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(memory.GetProperty("id").GetString(), Is.EqualTo(identifier));
                Assert.That(
                    memory.GetProperty("content").GetString(),
                    Is.EqualTo("Solaire of Astora enjoys Dark Souls."));
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("page").GetInt32(), Is.EqualTo(1));
            }
        }

        [Test]
        public async Task GivenSummaryMatch_WhenCallingSearch_ThenMatchingMemoriesAreReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "Neutral content.", "Solaire enjoys Dark Souls.");

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_search",
                new Dictionary<string, object?> { ["pattern"] = "Solaire" });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(
                    structured.GetProperty("memories")[0].GetProperty("summary").GetString(),
                    Is.EqualTo("Solaire enjoys Dark Souls."));
            }
        }

        [Test]
        public async Task GivenTagMatch_WhenCallingSearch_ThenMatchingMemoriesAreReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "Neutral content.", "Neutral summary.", ["solaire"]);

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_search",
                new Dictionary<string, object?> { ["pattern"] = "solaire" });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(
                    structured.GetProperty("memories")[0].GetProperty("tags").EnumerateArray().Single().GetString(),
                    Is.EqualTo("solaire"));
            }
        }

        [Test]
        public async Task GivenMixedCasePattern_WhenCallingSearch_ThenMatchingIsCaseInsensitive()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "Solaire of Astora enjoys Dark Souls.", "A summary.");

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_search",
                new Dictionary<string, object?> { ["pattern"] = "sOlAiRe" });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(1));
            }
        }

        [Test]
        public async Task GivenContentOnlyMatch_WhenCallingSearchSummaries_ThenNoResultIsReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "Solaire of Astora enjoys Dark Souls.", "Neutral summary.");

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_search_summaries",
                new Dictionary<string, object?> { ["pattern"] = "Solaire" });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(structured.GetProperty("summaries").GetArrayLength(), Is.Zero);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.Zero);
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.Zero);
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.False);
            }
        }

        [Test]
        public async Task GivenSummaryOrTagMatch_WhenCallingSearchSummaries_ThenMatchingSummariesAreReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string identifier = await AddMemoryAsync(
                mcpClient,
                "Neutral content.",
                "Solaire enjoys Dark Souls.",
                ["preferences"]);

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_search_summaries",
                new Dictionary<string, object?> { ["pattern"] = "solaire" });
            JsonElement structured = result.StructuredContent!.Value;
            JsonElement summary = structured.GetProperty("summaries")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(summary.GetProperty("id").GetString(), Is.EqualTo(identifier));
                Assert.That(summary.GetProperty("summary").GetString(), Is.EqualTo("Solaire enjoys Dark Souls."));
                Assert.That(
                    summary.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()),
                    Is.EqualTo(["preferences"]));
                Assert.That(summary.TryGetProperty("content", out _), Is.False);
                Assert.That(summary.TryGetProperty("source", out _), Is.False);
                Assert.That(summary.TryGetProperty("confidence", out _), Is.False);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(1));
            }
        }

        [TestCase("memory_search")]
        [TestCase("memory_search_summaries")]
        public async Task GivenInvalidRegex_WhenCallingSearchOrSearchSummaries_ThenTheToolFails(string toolName)
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            CallToolResult result = await mcpClient.CallToolAsync(
                toolName,
                new Dictionary<string, object?> { ["pattern"] = "(" });

            Assert.That(result.IsError, Is.True);
        }

        [TestCase("memory_search", null)]
        [TestCase("memory_search", "")]
        [TestCase("memory_search", " ")]
        [TestCase("memory_search_summaries", null)]
        [TestCase("memory_search_summaries", "")]
        [TestCase("memory_search_summaries", " ")]
        public async Task GivenEmptyOrBlankPattern_WhenCallingSearch_ThenTheToolFails(
            string toolName,
            string? pattern)
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            CallToolResult result = await mcpClient.CallToolAsync(
                toolName,
                new Dictionary<string, object?> { ["pattern"] = pattern });

            Assert.That(result.IsError, Is.True);
        }

        [Test]
        public async Task GivenPatternAboveDefaultMaximumLength_WhenCallingSearch_ThenTheToolFails()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string pattern = new('a', new MemoryLimits().MaxSearchPatternLength + 1);

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_search",
                new Dictionary<string, object?> { ["pattern"] = pattern });

            Assert.That(result.IsError, Is.True);
        }

        [Test]
        public async Task GivenCatastrophicPattern_WhenCallingSearch_ThenTheToolFailsWithinTheTimeoutBudget()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, string.Concat(new string('a', 5000), "b"), "A summary.");

            DateTime start = DateTime.UtcNow;
            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_search",
                new Dictionary<string, object?> { ["pattern"] = "(a+)+$" });
            TimeSpan elapsed = DateTime.UtcNow - start;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.True);
                Assert.That(elapsed, Is.LessThan(TimeSpan.FromSeconds(30)));
            }
        }

        [Test]
        public async Task GivenOmittedPagination_WhenCallingSearch_ThenDefaultsAreUsed()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "Solaire of Astora enjoys Dark Souls.", "A summary.");

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_search",
                new Dictionary<string, object?> { ["pattern"] = "Solaire" });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(structured.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(
                    structured.GetProperty("pageSize").GetInt32(),
                    Is.EqualTo(new MemoryLimits().DefaultPageSize));
            }
        }

        [Test]
        public async Task GivenExplicitPagination_WhenCallingSearch_ThenTheRequestedPageAndMetadataAreReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "Solaire of Astora enjoys Dark Souls.", "A summary.");
            await AddMemoryAsync(mcpClient, "Solaire praises the sun.", "Another summary.");

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_search",
                new Dictionary<string, object?> { ["pattern"] = "Solaire", ["page"] = 1, ["pageSize"] = 1 });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(structured.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("pageSize").GetInt32(), Is.EqualTo(1));
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.EqualTo(2));
                Assert.That(structured.GetProperty("totalPages").GetInt32(), Is.EqualTo(2));
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.True);
                Assert.That(structured.GetProperty("nextPage").GetInt32(), Is.EqualTo(2));
            }
        }

        [Test]
        public async Task GivenPageSizeAboveConfiguredMaximum_WhenCallingSearch_ThenTheToolFails()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_search",
                new Dictionary<string, object?> { ["pattern"] = "Solaire", ["pageSize"] = 201 });

            Assert.That(result.IsError, Is.True);
        }

        [Test]
        public async Task GivenNoMatches_WhenCallingSearch_ThenAnEmptyPageIsReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            await AddMemoryAsync(mcpClient, "Solaire of Astora enjoys Dark Souls.", "A summary.");

            CallToolResult result = await mcpClient.CallToolAsync(
                "memory_search",
                new Dictionary<string, object?> { ["pattern"] = "Arkantos" });
            JsonElement structured = result.StructuredContent!.Value;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.IsError, Is.Not.True);
                Assert.That(structured.GetProperty("memories").GetArrayLength(), Is.Zero);
                Assert.That(structured.GetProperty("count").GetInt32(), Is.Zero);
                Assert.That(structured.GetProperty("totalCount").GetInt32(), Is.Zero);
                Assert.That(structured.GetProperty("totalPages").GetInt32(), Is.Zero);
                Assert.That(structured.GetProperty("hasMore").GetBoolean(), Is.False);
            }
        }

        [Test]
        public async Task GivenTheSamePattern_WhenCallingSearchMcpAndRest_ThenEquivalentRecordsAreReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string identifier = await AddMemoryAsync(
                mcpClient,
                "Solaire of Astora enjoys Dark Souls.",
                "Solaire enjoys Dark Souls.");

            CallToolResult mcpResult = await mcpClient.CallToolAsync(
                "memory_search",
                new Dictionary<string, object?> { ["pattern"] = "Solaire" });
            JsonElement mcpMemory = mcpResult.StructuredContent!.Value.GetProperty("memories")[0];

            using HttpRequestMessage request = CreateAuthenticatedRequest(
                HttpMethod.Get,
                "/Memories/search?pattern=Solaire");
            using HttpResponseMessage restResponse = await client.SendAsync(request);
            using JsonDocument restDocument = JsonDocument.Parse(await restResponse.Content.ReadAsStringAsync());
            JsonElement restMemory = restDocument.RootElement.GetProperty("content").GetProperty("memories")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(mcpResult.IsError, Is.Not.True);
                Assert.That(restResponse.IsSuccessStatusCode, Is.True);
                Assert.That(mcpMemory.GetProperty("id").GetString(), Is.EqualTo(identifier));
                Assert.That(mcpMemory.GetProperty("id").GetString(), Is.EqualTo(restMemory.GetProperty("id").GetString()));
                Assert.That(mcpMemory.GetProperty("content").GetString(), Is.EqualTo(restMemory.GetProperty("content").GetString()));
                Assert.That(mcpMemory.GetProperty("summary").GetString(), Is.EqualTo(restMemory.GetProperty("summary").GetString()));
            }
        }

        private static IEnumerable<IEnumerable<string>> InvalidIdCollections =>
        [
            [],
            [""],
            [" "],
            [","]
        ];

        [Test]
        public async Task GivenTheSameIds_WhenCallingBatchMcpAndRest_ThenEquivalentRecordsAreReturned()
        {
            await using McpClient mcpClient = await CreateAuthenticatedClientAsync();
            string identifier = await AddMemoryAsync(mcpClient, "Equivalent content.", "Equivalent summary.");

            CallToolResult mcpResult = await mcpClient.CallToolAsync(
                "memory_get_many",
                new Dictionary<string, object?> { ["ids"] = new List<string> { identifier } });
            JsonElement mcpMemory = mcpResult.StructuredContent!.Value.GetProperty("memories")[0];

            using HttpRequestMessage request = CreateAuthenticatedRequest(
                HttpMethod.Get,
                $"/Memories/batch?ids={identifier}");
            using HttpResponseMessage restResponse = await client.SendAsync(request);
            using JsonDocument restDocument = JsonDocument.Parse(await restResponse.Content.ReadAsStringAsync());
            JsonElement restMemory = restDocument.RootElement.GetProperty("content").GetProperty("memories")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(mcpResult.IsError, Is.Not.True);
                Assert.That(restResponse.IsSuccessStatusCode, Is.True);
                Assert.That(mcpMemory.GetProperty("id").GetString(), Is.EqualTo(restMemory.GetProperty("id").GetString()));
                Assert.That(mcpMemory.GetProperty("content").GetString(), Is.EqualTo(restMemory.GetProperty("content").GetString()));
                Assert.That(mcpMemory.GetProperty("summary").GetString(), Is.EqualTo(restMemory.GetProperty("summary").GetString()));
            }
        }

        private HttpRequestMessage CreateAuthenticatedRequest(
            HttpMethod method,
            string requestUri)
        {
            HttpRequestMessage request = new(method, requestUri);
            request.Headers.Authorization = new("Bearer", "test-api-key");
            return request;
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
            => await AddMemoryAsync(mcpClient, content, summary, null);

        private static async Task<string> AddMemoryAsync(
            McpClient mcpClient,
            string content,
            string summary,
            IEnumerable<string>? tags)
        {
            Dictionary<string, object?> arguments = new()
            {
                ["content"] = content,
                ["source"] = "An explicit user request.",
                ["confidence"] = 0.613m,
                ["summary"] = summary
            };

            if (tags is not null)
            {
                arguments["tags"] = tags;
            }

            CallToolResult result = await mcpClient.CallToolAsync("memory_add", arguments);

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
