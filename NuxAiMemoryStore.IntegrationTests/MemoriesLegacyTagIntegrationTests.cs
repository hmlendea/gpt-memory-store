using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

using NUnit.Framework;

namespace NuxAiMemoryStore.IntegrationTests
{
    [TestFixture]
    public sealed class MemoriesLegacyTagIntegrationTests : MemoriesApiTestBase
    {
        protected override string? InitialStoreContent =>
            "[{\"id\":\"legacy-one\",\"createdTimestamp\":\"2024-01-15T10:30:00.0000000+00:00\",\"updatedTimestamp\":null,\"content\":\"First legacy content\",\"summary\":\"\",\"tags\":[\"Profile\"],\"source\":\"legacy\",\"confidence\":0.5}," +
            "{\"id\":\"legacy-two\",\"createdTimestamp\":\"2024-01-15T11:30:00.0000000+00:00\",\"updatedTimestamp\":null,\"content\":\"Second legacy content\",\"summary\":\"\",\"tags\":[\"profile\",\"MCP\"],\"source\":\"legacy\",\"confidence\":0.5}]";

        [Test]
        public async Task GivenTagsDifferingOnlyByCase_WhenGettingTags_ThenOneNormalisedTagIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories/tags");

            await AssertResponseAsync(response, HttpStatusCode.OK);
            using JsonDocument document = await ReadJsonAsync(response);

            Assert.That(
                document.RootElement.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()),
                Is.EqualTo(["mcp", "profile"]));
            Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(2));
        }
    }
}