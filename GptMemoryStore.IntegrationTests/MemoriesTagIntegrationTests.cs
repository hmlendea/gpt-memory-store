using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

using NUnit.Framework;

namespace GptMemoryStore.IntegrationTests
{
    [TestFixture]
    public sealed class MemoriesTagIntegrationTests : MemoriesApiTestBase
    {
        private static int MaxResponseCharacters => 2000;

        protected override IEnumerable<KeyValuePair<string, string>> SettingsOverrides =>
        [
            new("LimitsSettings:MaxSummaryPageCharacters", "80"),
            new("LimitsSettings:RecordMetadataReserveCharacters", "8"),
            new("LimitsSettings:MaxResponseCharacters", "2000"),
            new("LimitsSettings:MaxFullMemoryPageCharacters", "2000"),
            new("LimitsSettings:MaxContentLength", "1000")
        ];

        [Test]
        public async Task GivenNoMemories_WhenGettingTags_ThenEmptySuccessResponseIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories/tags");

            await AssertResponseAsync(response, HttpStatusCode.OK);
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("tags").GetArrayLength(), Is.Zero);
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.Zero);
                Assert.That(document.RootElement.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.Zero);
                Assert.That(document.RootElement.GetProperty("totalPages").GetInt32(), Is.Zero);
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(document.RootElement.GetProperty("nextPage").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }
        }

        [Test]
        public async Task GivenMemoriesWithTags_WhenGettingTags_ThenDistinctSortedTagsAreReturned()
        {
            using HttpResponseMessage firstResponse = await CreateMemoryWithTagsAsync(
                "First",
                "tags",
                0.5m,
                ["Profile", "mcp", "profile"]);
            using HttpResponseMessage secondResponse = await CreateMemoryWithTagsAsync(
                "Second",
                "tags",
                0.5m,
                ["preferences", "MCP"]);

            Assert.That(firstResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(secondResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories/tags");
            await AssertResponseAsync(response, HttpStatusCode.OK);
            using JsonDocument document = await ReadJsonAsync(response);

            Assert.That(
                document.RootElement.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()),
                Is.EqualTo(["mcp", "preferences", "profile"]));
            Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(3));
        }

        [Test]
        public async Task GivenManyTags_WhenGettingTagsWithoutPagination_ThenThePageStopsAtTheCharacterBudget()
        {
            await CreateTaggedRecordsAsync();

            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories/tags");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.LessThan(8));
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.True);
                Assert.That(document.RootElement.GetProperty("nextPage").GetInt32(), Is.EqualTo(2));
            }
        }

        [Test]
        public async Task GivenSecondTagPage_WhenGettingTags_ThenTheRemainderIsReturnedAndHasMoreIsFalse()
        {
            await CreateTaggedRecordsAsync();

            using HttpResponseMessage firstResponse = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories/tags");
            using HttpResponseMessage secondResponse = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories/tags?page=2");
            Assert.That(firstResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(secondResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using JsonDocument firstDocument = await ReadJsonAsync(firstResponse);
            using JsonDocument secondDocument = await ReadJsonAsync(secondResponse);

            IEnumerable<string?> firstPageTags = firstDocument.RootElement
                .GetProperty("tags")
                .EnumerateArray()
                .Select(tag => tag.GetString());
            IEnumerable<string?> secondPageTags = secondDocument.RootElement
                .GetProperty("tags")
                .EnumerateArray()
                .Select(tag => tag.GetString());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(secondDocument.RootElement.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(secondDocument.RootElement.GetProperty("nextPage").ValueKind, Is.EqualTo(JsonValueKind.Null));
                Assert.That(firstPageTags.Concat(secondPageTags).Distinct().Count(), Is.EqualTo(8));
            }
        }

        [Test]
        public async Task GivenInvalidPagination_WhenGettingTags_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage pageZeroResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/tags?page=0");
            using HttpResponseMessage pageSizeZeroResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/tags?pageSize=0");
            using HttpResponseMessage pageSizeAboveMaximumResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/tags?pageSize=201");
            using HttpResponseMessage nonNumericResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/tags?page=first");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(pageZeroResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(pageSizeZeroResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(pageSizeAboveMaximumResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(nonNumericResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            }
        }

        [Test]
        public async Task GivenNoAuthorisationHeader_WhenGettingTags_ThenServerErrorIsReturned()
        {
            using HttpResponseMessage response = await Client.GetAsync("/Memories/tags");

            await AssertResponseAsync(response, HttpStatusCode.InternalServerError);
        }

        [Test]
        public async Task GivenTagsResponse_WhenSerialising_ThenItStaysWithinTheResponseBudget()
        {
            await CreateTaggedRecordsAsync();

            int page = 1;
            bool hasMore;

            do
            {
                using HttpResponseMessage response = await SendAuthenticatedAsync(
                    HttpMethod.Get,
                    $"/Memories/tags?page={page}");
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

                using JsonDocument document = await ReadJsonAsync(response);
                using (Assert.EnterMultipleScope())
                {
                    Assert.That(
                        document.RootElement.GetRawText().Length,
                        Is.LessThanOrEqualTo(MaxResponseCharacters),
                        $"Tag page {page} serialises above the maximum response size.");
                    Assert.That(document.RootElement.TryGetProperty("memories", out _), Is.False);
                    Assert.That(document.RootElement.TryGetProperty("content", out _), Is.False);
                }

                hasMore = document.RootElement.GetProperty("hasMore").GetBoolean();
                page++;
            }
            while (hasMore);
        }

        private async Task CreateTaggedRecordsAsync()
        {
            for (int index = 0; index < 8; index++)
            {
                using HttpResponseMessage createResponse = await CreateMemoryWithTagsAsync(
                    $"Content {index}",
                    "tags",
                    0.5m,
                    [$"tag-{index:00}"]);
                Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            }
        }
    }
}
