using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

using NUnit.Framework;

namespace NuxAiMemoryStore.IntegrationTests
{
    [TestFixture]
    public sealed class MemoriesSummariesIntegrationTests : MemoriesApiTestBase
    {
        [Test]
        public async Task GivenEmptyStore_WhenGettingSummaries_ThenEmptySuccessResponseIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories/summaries");

            await AssertResponseAsync(response, HttpStatusCode.OK);
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(0));
                Assert.That(document.RootElement.GetProperty("summaries").GetArrayLength(), Is.EqualTo(0));
                Assert.That(document.RootElement.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("pageSize").GetInt32(), Is.EqualTo(50));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(0));
                Assert.That(document.RootElement.GetProperty("totalPages").GetInt32(), Is.EqualTo(0));
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(document.RootElement.GetProperty("nextPage").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }
        }

        [Test]
        public async Task GivenSeveralMemories_WhenGettingSummaries_ThenOnlySummaryFieldsAreReturned()
        {
            using HttpResponseMessage firstResponse = await CreateMemoryAsync(
                "The user prefers concise technical responses.",
                "profile",
                0.95m,
                "Prefers concise responses.",
                string.Empty);
            using HttpResponseMessage secondResponse = await CreateMemoryAsync(
                "The user enjoys Dark Souls.",
                "profile",
                0.5m,
                "Enjoys Dark Souls.",
                string.Empty);
            using HttpResponseMessage thirdResponse = await CreateMemoryAsync(
                "The user is located in Nucilandia.",
                "profile",
                0.7m,
                "Located in Nucilandia.",
                string.Empty);

            await AssertResponseAsync(firstResponse, HttpStatusCode.OK);
            await AssertResponseAsync(secondResponse, HttpStatusCode.OK);
            await AssertResponseAsync(thirdResponse, HttpStatusCode.OK);

            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories/summaries");
            await AssertResponseAsync(response, HttpStatusCode.OK);
            using JsonDocument document = await ReadJsonAsync(response);
            JsonElement summariesElement = document.RootElement.GetProperty("summaries");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(3));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(3));
                Assert.That(summariesElement.GetArrayLength(), Is.EqualTo(3));
            }

            foreach (JsonElement summary in summariesElement.EnumerateArray())
            {
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(summary.TryGetProperty("id", out JsonElement id), Is.True);
                    Assert.That(Guid.TryParse(id.GetString(), out _), Is.True);
                    Assert.That(summary.TryGetProperty("createdDateTime", out _), Is.True);
                    Assert.That(summary.TryGetProperty("updatedDateTime", out _), Is.True);
                    Assert.That(summary.TryGetProperty("summary", out _), Is.True);
                    Assert.That(summary.TryGetProperty("content", out _), Is.False);
                    Assert.That(summary.TryGetProperty("source", out _), Is.False);
                    Assert.That(summary.TryGetProperty("confidence", out _), Is.False);
                }
            }

            string[] expectedSummaries = ["Enjoys Dark Souls.", "Located in Nucilandia.", "Prefers concise responses."];
            Assert.That(
                summariesElement.EnumerateArray().Select(summary => summary.GetProperty("summary").GetString()),
                Is.EquivalentTo(expectedSummaries));
        }

        [Test]
        public async Task GivenInvalidPagination_WhenGettingSummaries_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage pageZeroResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries?page=0");
            using HttpResponseMessage pageSizeZeroResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries?pageSize=0");
            using HttpResponseMessage pageSizeAboveMaximumResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries?pageSize=201");
            using HttpResponseMessage nonNumericResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries?page=first");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(pageZeroResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(pageSizeZeroResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(pageSizeAboveMaximumResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(nonNumericResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            }
        }

        [Test]
        public async Task GivenLiteralSummariesSegment_WhenRequesting_ThenSummariesActionIsSelected()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync(
                "The user prefers concise responses.",
                "profile",
                0.9m,
                "Prefers concise responses.",
                string.Empty);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories/summaries");
            await AssertResponseAsync(response, HttpStatusCode.OK);
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.TryGetProperty("summaries", out _), Is.True);
                Assert.That(document.RootElement.TryGetProperty("memories", out _), Is.False);
                Assert.That(document.RootElement.TryGetProperty("content", out _), Is.False);
            }
        }

        [Test]
        public async Task GivenGuidIdentifier_WhenRequestingSingleMemory_ThenByIdActionIsStillSelected()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync(
                "Solaire of Astora likes the sun.",
                "profile",
                0.9m,
                "Likes the sun.",
                string.Empty);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using JsonDocument collectionDocument = await GetMemoriesDocumentAsync();
            string identifier = ReadRequiredString(
                collectionDocument.RootElement.GetProperty("memories")[0],
                "id");

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories/{identifier}");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("id").GetString(), Is.EqualTo(identifier));
                Assert.That(document.RootElement.GetProperty("content").GetString(), Is.EqualTo("Solaire of Astora likes the sun."));
                Assert.That(document.RootElement.TryGetProperty("summaries", out _), Is.False);
            }
        }

        [Test]
        public async Task GivenNoAuthorisationHeader_WhenGettingSummaries_ThenServerErrorIsReturned()
        {
            using HttpResponseMessage response = await Client.GetAsync("/Memories/summaries");

            await AssertResponseAsync(response, HttpStatusCode.InternalServerError);
        }
    }
}
