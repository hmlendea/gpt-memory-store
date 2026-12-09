using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using NUnit.Framework;

namespace NuxAiMemoryStore.IntegrationTests
{
    [TestFixture]
    public sealed class MemoriesApiContractIntegrationTests : MemoriesApiTestBase
    {
        [Test]
        public async Task GivenSummaryAndTags_WhenUpdating_ThenBothAreReplacedAndCreationTimeIsPreserved()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync(
                "Original content",
                "original-source",
                0.4m,
                "Original summary",
                string.Empty);
            using JsonDocument initial = await GetMemoriesDocumentAsync();
            JsonElement initialMemory = initial.RootElement.GetProperty("memories")[0];
            string identifier = ReadRequiredString(initialMemory, "id");
            string createdDateTime = ReadRequiredString(initialMemory, "createdDateTime");

            using HttpResponseMessage updateResponse = await UpdateMemoryWithTagsAsync(
                identifier,
                "Revised content",
                "revised-source",
                0.8m,
                ["Replacement"]);
            using HttpResponseMessage getResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories/{identifier}");
            using JsonDocument revised = await ReadJsonAsync(getResponse);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(revised.RootElement.GetProperty("createdDateTime").GetString(), Is.EqualTo(createdDateTime));
                Assert.That(revised.RootElement.GetProperty("summary").GetString(), Is.Empty);
                Assert.That(revised.RootElement.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()), Is.EqualTo(["replacement"]));
            }
        }

        [Test]
        public async Task GivenSummaryOnlyEndpoint_WhenGettingSummaries_ThenPrivateMemoryFieldsAreExcluded()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync(
                "Private content",
                "private-source",
                0.7m,
                "Public summary",
                string.Empty);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories/summaries");
            using JsonDocument document = await ReadJsonAsync(response);
            JsonElement summary = document.RootElement.GetProperty("summaries")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(summary.GetProperty("summary").GetString(), Is.EqualTo("Public summary"));
                Assert.That(summary.TryGetProperty("content", out _), Is.False);
                Assert.That(summary.TryGetProperty("source", out _), Is.False);
                Assert.That(summary.TryGetProperty("confidence", out _), Is.False);
            }
        }

        [Test]
        public async Task GivenNoSummary_WhenUpdating_ThenExistingSummaryIsCleared()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync(
                "Original content",
                "source",
                0.5m,
                "Existing summary",
                string.Empty);
            using JsonDocument initial = await GetMemoriesDocumentAsync();
            string identifier = ReadRequiredString(initial.RootElement.GetProperty("memories")[0], "id");

            using HttpResponseMessage updateResponse = await UpdateMemoryAsync(
                identifier,
                "Updated content",
                "source",
                0.6m);
            using JsonDocument current = await GetMemoryDocumentAsync(identifier);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(current.RootElement.GetProperty("summary").GetString(), Is.Empty);
            }
        }

        [TestCase("POST", "/Memories", true)]
        [TestCase("DELETE", "/Memories/unknown-id", false)]
        public async Task GivenNoAuthorisationHeader_WhenMutatingMemories_ThenServerErrorResponseIsReturned(
            string method,
            string requestUri,
            bool hasBody)
        {
            using HttpRequestMessage request = CreateRequest(new(method), requestUri);
            if (hasBody)
            {
                request.Content = new StringContent(
                    "{\"content\":\"Content\",\"source\":\"source\",\"confidence\":0.5}",
                    Encoding.UTF8,
                    JsonMediaType);
            }

            using HttpResponseMessage response = await Client.SendAsync(request);

            await AssertResponseAsync(response, HttpStatusCode.InternalServerError);
        }

        [Test]
        public async Task GivenAnUnknownRoute_WhenRequestingIt_ThenNotFoundResponseIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories/not-a-route/extra");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }

        private async Task<JsonDocument> GetMemoryDocumentAsync(string identifier)
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, $"/Memories/{identifier}");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            return await ReadJsonAsync(response);
        }
    }
}
