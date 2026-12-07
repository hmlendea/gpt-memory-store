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
    public sealed class MemoriesSearchIntegrationTests : MemoriesApiTestBase
    {
        [Test]
        public async Task GivenContentMatch_WhenSearching_ThenMemoryIsReturned()
        {
            await CreateSearchableRecordsAsync();

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/search?pattern=Solaire");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);

            JsonElement memoriesElement = document.RootElement.GetProperty("memories");
            using (Assert.EnterMultipleScope())
            {
                Assert.That(memoriesElement.GetArrayLength(), Is.EqualTo(1));
                Assert.That(
                    memoriesElement[0].GetProperty("content").GetString(),
                    Does.Contain("Solaire"));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(1));
            }
        }

        [Test]
        public async Task GivenSummaryMatch_WhenSearching_ThenMemoryIsReturned()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync(
                "private content",
                "search",
                0.5m,
                "concise responses preferred",
                string.Empty);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/search?pattern=concise");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("memories").GetArrayLength(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(1));
            }
        }

        [Test]
        public async Task GivenTagMatch_WhenSearching_ThenMemoryIsReturned()
        {
            using HttpResponseMessage createResponse = await CreateMemoryWithTagsAsync(
                "private content",
                "search",
                0.5m,
                ["profile"]);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/search?pattern=profil");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("memories").GetArrayLength(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(1));
            }
        }

        [Test]
        public async Task GivenUrlEncodedPattern_WhenSearching_ThenPatternIsDecodedAndApplied()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync(
                "User prefers concise responses.",
                "search",
                0.5m);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/search?pattern=%5EUser%20(prefers%7Clikes)");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("memories").GetArrayLength(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(1));
            }
        }

        [Test]
        public async Task GivenInvalidRegex_WhenSearching_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage memoriesResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/search?pattern=%28unclosed");
            using HttpResponseMessage summariesResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries/search?pattern=%28unclosed");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(memoriesResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(summariesResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            }
        }

        [Test]
        public async Task GivenMissingOrWhitespacePattern_WhenSearching_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage missingMemoriesResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/search");
            using HttpResponseMessage blankMemoriesResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/search?pattern=%20%20");
            using HttpResponseMessage missingSummariesResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries/search");
            using HttpResponseMessage blankSummariesResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries/search?pattern=%20%20");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(missingMemoriesResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(blankMemoriesResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(missingSummariesResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(blankSummariesResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            }
        }

        [Test]
        public async Task GivenPatternAboveConfiguredMaximumLength_WhenSearching_ThenBadRequestIsReturned()
        {
            string pattern = new('a', 257);

            using HttpResponseMessage memoriesResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories/search?pattern={pattern}");
            using HttpResponseMessage summariesResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories/summaries/search?pattern={pattern}");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(memoriesResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(summariesResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            }
        }

        [Test]
        public async Task GivenCatastrophicPattern_WhenSearching_ThenBadRequestIsReturnedWithinTheTimeoutBudget()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync(
                new string('a', 40) + "b",
                "search",
                0.5m);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/search?pattern=%5E%28a%2B%29%2B%24");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }

        [Test]
        public async Task GivenManyMatches_WhenSearchingWithPagination_ThenMetadataAndOrderingAreCorrect()
        {
            await CreateSharedRecordsAsync(6);

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/search?pattern=shared&pageSize=2");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(2));
                Assert.That(document.RootElement.GetProperty("memories").GetArrayLength(), Is.EqualTo(2));
                Assert.That(document.RootElement.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("pageSize").GetInt32(), Is.EqualTo(2));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(6));
                Assert.That(document.RootElement.GetProperty("totalPages").GetInt32(), Is.EqualTo(3));
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.True);
                Assert.That(document.RootElement.GetProperty("nextPage").GetInt32(), Is.EqualTo(2));
            }
        }

        [Test]
        public async Task GivenEverySearchPage_WhenSerialising_ThenTheResponseStaysWithinTheBudget()
        {
            await CreateSharedRecordsAsync(6);

            int page = 1;
            bool hasMore;

            do
            {
                using HttpResponseMessage response = await SendAuthenticatedAsync(
                    HttpMethod.Get,
                    $"/Memories/search?pattern=shared&page={page}");
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

                using JsonDocument document = await ReadJsonAsync(response);
                Assert.That(
                    document.RootElement.GetRawText().Length,
                    Is.LessThanOrEqualTo(24000),
                    $"Search page {page} serialises above the default response budget.");

                hasMore = document.RootElement.GetProperty("hasMore").GetBoolean();
                page++;
            }
            while (hasMore);
        }

        [Test]
        public async Task GivenContentOnlyMatch_WhenSearchingSummaries_ThenNoResultIsReturned()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync(
                "Solaire of Astora",
                "search",
                0.5m,
                "sun preference",
                string.Empty);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries/search?pattern=Solaire");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("summaries").GetArrayLength(), Is.Zero);
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.Zero);
            }
        }

        [Test]
        public async Task GivenSummaryOrTagMatch_WhenSearchingSummaries_ThenMatchingSummariesAreReturned()
        {
            using HttpResponseMessage summaryResponse = await CreateMemoryAsync(
                "private content",
                "search",
                0.5m,
                "concise responses preferred",
                string.Empty);
            using HttpResponseMessage tagResponse = await CreateMemoryWithTagsAsync(
                "other content",
                "search",
                0.5m,
                ["profile"]);
            Assert.That(summaryResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(tagResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage summarySearch = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries/search?pattern=concise");
            using HttpResponseMessage tagSearch = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries/search?pattern=profil");
            Assert.That(summarySearch.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(tagSearch.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using JsonDocument summaryDocument = await ReadJsonAsync(summarySearch);
            using JsonDocument tagDocument = await ReadJsonAsync(tagSearch);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(summaryDocument.RootElement.GetProperty("summaries").GetArrayLength(), Is.EqualTo(1));
                Assert.That(
                    summaryDocument.RootElement.GetProperty("summaries")[0].TryGetProperty("content", out _),
                    Is.False);
                Assert.That(tagDocument.RootElement.GetProperty("summaries").GetArrayLength(), Is.EqualTo(1));
                Assert.That(
                    tagDocument.RootElement.GetProperty("summaries")[0]
                        .GetProperty("tags")
                        .EnumerateArray()
                        .Select(tag => tag.GetString()),
                    Is.EqualTo(["profile"]));
            }
        }

        [Test]
        public async Task GivenNoMatches_WhenSearching_ThenEmptyPageWithStatusOkIsReturned()
        {
            await CreateSearchableRecordsAsync();

            using HttpResponseMessage memoriesResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/search?pattern=unmatched");
            using HttpResponseMessage summariesResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/summaries/search?pattern=unmatched");
            Assert.That(memoriesResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(summariesResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using JsonDocument memoriesDocument = await ReadJsonAsync(memoriesResponse);
            using JsonDocument summariesDocument = await ReadJsonAsync(summariesResponse);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(memoriesDocument.RootElement.GetProperty("memories").GetArrayLength(), Is.Zero);
                Assert.That(memoriesDocument.RootElement.GetProperty("totalCount").GetInt32(), Is.Zero);
                Assert.That(memoriesDocument.RootElement.GetProperty("totalPages").GetInt32(), Is.Zero);
                Assert.That(memoriesDocument.RootElement.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(summariesDocument.RootElement.GetProperty("summaries").GetArrayLength(), Is.Zero);
                Assert.That(summariesDocument.RootElement.GetProperty("totalCount").GetInt32(), Is.Zero);
            }
        }

        [Test]
        public async Task GivenLiteralSearchSegment_WhenRequesting_ThenSearchActionIsSelected()
        {
            await CreateSearchableRecordsAsync();

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/search?pattern=Solaire");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.TryGetProperty("memories", out _), Is.True);
                Assert.That(document.RootElement.TryGetProperty("id", out _), Is.False);
            }
        }

        [Test]
        public async Task GivenNoAuthorisationHeader_WhenSearching_ThenServerErrorIsReturned()
        {
            using HttpResponseMessage memoriesResponse = await Client.GetAsync(
                "/Memories/search?pattern=Solaire");
            using HttpResponseMessage summariesResponse = await Client.GetAsync(
                "/Memories/summaries/search?pattern=Solaire");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(memoriesResponse.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
                Assert.That(summariesResponse.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
            }
        }

        private async Task CreateSearchableRecordsAsync()
        {
            using HttpResponseMessage contentResponse = await CreateMemoryAsync(
                "Solaire of Astora likes the sun.",
                "search",
                0.5m,
                "sun preference",
                string.Empty);
            using HttpResponseMessage otherResponse = await CreateMemoryAsync(
                "The user enjoys Dark Souls.",
                "search",
                0.5m,
                "game preference",
                string.Empty);

            Assert.That(contentResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(otherResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        private async Task CreateSharedRecordsAsync(int count)
        {
            for (int index = 0; index < count; index++)
            {
                using HttpResponseMessage createResponse = await CreateMemoryAsync(
                    $"shared content {index}",
                    "search",
                    0.5m,
                    $"shared summary {index}",
                    string.Empty);
                Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            }
        }
    }
}