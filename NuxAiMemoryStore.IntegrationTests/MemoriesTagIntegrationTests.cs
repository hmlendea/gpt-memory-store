using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

using NUnit.Framework;

namespace NuxAiMemoryStore.IntegrationTests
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

        [Test]
        public async Task GivenTaggedMemory_WhenGettingByTag_ThenFullMemoryIsReturned()
        {
            using HttpResponseMessage createResponse = await CreateMemoryWithTagsAsync(
                "Solaire of Astora likes the sun.",
                "profile",
                0.9m,
                ["profile", "dark-souls"]);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/by-tag/dark-souls");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);
            JsonElement memoriesElement = document.RootElement.GetProperty("memories");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(memoriesElement.GetArrayLength(), Is.EqualTo(1));
                Assert.That(
                    memoriesElement[0].GetProperty("content").GetString(),
                    Is.EqualTo("Solaire of Astora likes the sun."));
                Assert.That(
                    memoriesElement[0].GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()),
                    Is.EqualTo(["profile", "dark-souls"]));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.False);
            }
        }

        [Test]
        public async Task GivenUnknownTag_WhenGettingByTag_ThenEmptyPageWithStatusOkIsReturned()
        {
            using HttpResponseMessage createResponse = await CreateMemoryWithTagsAsync(
                "Content",
                "tags",
                0.5m,
                ["profile"]);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/by-tag/unknown-tag");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("memories").GetArrayLength(), Is.Zero);
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.Zero);
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.Zero);
                Assert.That(document.RootElement.GetProperty("totalPages").GetInt32(), Is.Zero);
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(document.RootElement.GetProperty("nextPage").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }
        }

        [Test]
        public async Task GivenMalformedTag_WhenGettingByTag_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage spaceResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/by-tag/invalid%20tag");
            using HttpResponseMessage leadingHyphenResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/by-tag/-invalid");
            using HttpResponseMessage blankResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/by-tag/%20%20");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(spaceResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(leadingHyphenResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(blankResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            }
        }

        [Test]
        public async Task GivenUrlEncodedTag_WhenGettingByTag_ThenMatchingSucceeds()
        {
            using HttpResponseMessage createResponse = await CreateMemoryWithTagsAsync(
                "Configuration notes.",
                "tags",
                0.5m,
                ["config.v1"]);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/by-tag/config%2Ev1");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("memories").GetArrayLength(), Is.EqualTo(1));
                Assert.That(
                    document.RootElement.GetProperty("memories")[0]
                        .GetProperty("tags")
                        .EnumerateArray()
                        .Select(tag => tag.GetString()),
                    Is.EqualTo(["config.v1"]));
            }
        }

        [Test]
        public async Task GivenInvalidPagination_WhenGettingByTag_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage memoriesPageZeroResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/by-tag/profile?page=0");
            using HttpResponseMessage memoriesPageSizeResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/by-tag/profile?pageSize=201");
            using HttpResponseMessage summariesPageZeroResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries/by-tag/profile?page=0");
            using HttpResponseMessage summariesPageSizeResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries/by-tag/profile?pageSize=201");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(memoriesPageZeroResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(memoriesPageSizeResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(summariesPageZeroResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(summariesPageSizeResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            }
        }

        [Test]
        public async Task GivenManyTaggedMemories_WhenGettingByTagWithPagination_ThenMetadataIncludingHasMoreAndNextPageIsCorrect()
        {
            await CreateCommonTagRecordsAsync();

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/by-tag/shared?page=1&pageSize=2");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(2));
                Assert.That(document.RootElement.GetProperty("memories").GetArrayLength(), Is.EqualTo(2));
                Assert.That(document.RootElement.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("pageSize").GetInt32(), Is.EqualTo(2));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(8));
                Assert.That(document.RootElement.GetProperty("totalPages").GetInt32(), Is.EqualTo(4));
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.True);
                Assert.That(document.RootElement.GetProperty("nextPage").GetInt32(), Is.EqualTo(2));
            }
        }

        [Test]
        public async Task GivenLastTagPage_WhenGettingByTag_ThenContinuationEnds()
        {
            await CreateCommonTagRecordsAsync();

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/by-tag/shared?page=4&pageSize=2");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(2));
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(document.RootElement.GetProperty("nextPage").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }
        }

        [Test]
        public async Task GivenTaggedMemories_WhenGettingByTag_ThenTheSerialisedResponseStaysWithinTheBudget()
        {
            await CreateCommonTagRecordsAsync();

            int page = 1;
            bool hasMore;

            do
            {
                using HttpResponseMessage response = await SendAuthenticatedAsync(
                    HttpMethod.Get,
                    $"/Memories/by-tag/shared?page={page}");
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

                using JsonDocument document = await ReadJsonAsync(response);
                Assert.That(
                    document.RootElement.GetRawText().Length,
                    Is.LessThanOrEqualTo(MaxResponseCharacters),
                    $"Tag-filtered page {page} serialises above the maximum response size.");

                hasMore = document.RootElement.GetProperty("hasMore").GetBoolean();
                page++;
            }
            while (hasMore);
        }

        [Test]
        public async Task GivenTaggedMemories_WhenGettingSummariesByTag_ThenNoContentFieldIsPresent()
        {
            using HttpResponseMessage createResponse = await CreateMemoryWithTagsAsync(
                "The user prefers concise technical responses.",
                "profile",
                0.9m,
                ["preferences"]);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries/by-tag/preferences");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);
            JsonElement summariesElement = document.RootElement.GetProperty("summaries");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(summariesElement.GetArrayLength(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(1));
                Assert.That(summariesElement[0].TryGetProperty("id", out _), Is.True);
                Assert.That(summariesElement[0].TryGetProperty("createdDateTime", out _), Is.True);
                Assert.That(summariesElement[0].TryGetProperty("updatedDateTime", out _), Is.True);
                Assert.That(summariesElement[0].TryGetProperty("summary", out _), Is.True);
                Assert.That(summariesElement[0].TryGetProperty("tags", out _), Is.True);
                Assert.That(summariesElement[0].TryGetProperty("content", out _), Is.False);
                Assert.That(summariesElement[0].TryGetProperty("source", out _), Is.False);
                Assert.That(summariesElement[0].TryGetProperty("confidence", out _), Is.False);
            }
        }

        [Test]
        public async Task GivenNoMatches_WhenGettingSummariesByTag_ThenEmptyPageWithStatusOkIsReturned()
        {
            using HttpResponseMessage createResponse = await CreateMemoryWithTagsAsync(
                "Content",
                "tags",
                0.5m,
                ["profile"]);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries/by-tag/unknown-tag");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("summaries").GetArrayLength(), Is.Zero);
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.Zero);
                Assert.That(document.RootElement.GetProperty("totalPages").GetInt32(), Is.Zero);
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.False);
            }
        }

        [Test]
        public async Task GivenTagRouteSegment_WhenRequesting_ThenLiteralRouteWinsOverByIdRoute()
        {
            using HttpResponseMessage createResponse = await CreateMemoryWithTagsAsync(
                "Content",
                "tags",
                0.5m,
                ["profile"]);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage memoriesResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/by-tag/profile");
            using HttpResponseMessage summariesResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries/by-tag/profile");
            Assert.That(memoriesResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(summariesResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using JsonDocument memoriesDocument = await ReadJsonAsync(memoriesResponse);
            using JsonDocument summariesDocument = await ReadJsonAsync(summariesResponse);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(memoriesDocument.RootElement.TryGetProperty("memories", out _), Is.True);
                Assert.That(memoriesDocument.RootElement.TryGetProperty("id", out _), Is.False);
                Assert.That(summariesDocument.RootElement.TryGetProperty("summaries", out _), Is.True);
                Assert.That(summariesDocument.RootElement.TryGetProperty("id", out _), Is.False);
            }
        }

        [Test]
        public async Task GivenNoAuthorisationHeader_WhenGettingByTag_ThenServerErrorIsReturned()
        {
            using HttpResponseMessage memoriesResponse = await Client.GetAsync("/Memories/by-tag/profile");
            using HttpResponseMessage summariesResponse = await Client.GetAsync(
                "/Memories/summaries/by-tag/profile");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(memoriesResponse.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
                Assert.That(summariesResponse.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
            }
        }

        [Test]
        public async Task GivenSubstringTag_WhenGettingByTag_ThenNoFalsePositiveIsReturned()
        {
            using HttpResponseMessage createResponse = await CreateMemoryWithTagsAsync(
                "Content",
                "tags",
                0.5m,
                ["workshop"]);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/by-tag/work");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);

            Assert.That(document.RootElement.GetProperty("memories").GetArrayLength(), Is.Zero);
            Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.Zero);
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

        private async Task CreateCommonTagRecordsAsync()
        {
            for (int index = 0; index < 8; index++)
            {
                using HttpResponseMessage createResponse = await CreateMemoryWithTagsAsync(
                    $"Content {index}",
                    "tags",
                    0.5m,
                    ["shared", $"extra-{index:00}"]);
                Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            }
        }
    }
}
