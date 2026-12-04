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
                Is.EquivalentTo(["memory_get_all", "memory_get", "memory_add", "memory_update", "memory_delete"]));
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
                Assert.That(FindTool(tools, "memory_get").ProtocolTool.Annotations!.ReadOnlyHint, Is.True);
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
        public async Task GivenStoredMemories_WhenGettingAll_ThenTheCompleteCollectionStillIncludesSummaries()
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
