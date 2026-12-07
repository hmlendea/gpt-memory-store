using System;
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
    public sealed class MemoriesBatchIntegrationTests : MemoriesApiTestBase
    {
        [Test]
        public async Task GivenRepeatedIdsQueryParameters_WhenGettingBatch_ThenRequestedMemoriesAreReturned()
        {
            string firstId = await CreateAndGetIdentifierAsync("First batch memory");
            string secondId = await CreateAndGetIdentifierAsync("Second batch memory");

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories/batch?ids={firstId}&ids={secondId}");
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(2));
                Assert.That(document.RootElement.GetProperty("memories").EnumerateArray().Select(memory =>
                    memory.GetProperty("id").GetString()), Is.EqualTo([firstId, secondId]));
            }
        }

        [Test]
        public async Task GivenCommaSeparatedIds_WhenGettingBatch_ThenRequestedMemoriesAreReturned()
        {
            string firstId = await CreateAndGetIdentifierAsync("First comma memory");
            string secondId = await CreateAndGetIdentifierAsync("Second comma memory");

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories/batch?ids=%20{firstId}%2C%20{secondId}%20");
            using JsonDocument document = await ReadJsonAsync(response);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(2));
        }

        [Test]
        public async Task GivenMixedQueryForms_WhenGettingBatch_ThenBothFormatsAreAccepted()
        {
            string firstId = await CreateAndGetIdentifierAsync("First mixed memory");
            string secondId = await CreateAndGetIdentifierAsync("Second mixed memory");
            string thirdId = await CreateAndGetIdentifierAsync("Third mixed memory");

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories/batch?ids={firstId}%2C{secondId}&ids={thirdId}");
            using JsonDocument document = await ReadJsonAsync(response);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(3));
        }

        [Test]
        public async Task GivenDuplicateIds_WhenGettingBatch_ThenEachMemoryIsReturnedOnce()
        {
            string identifier = await CreateAndGetIdentifierAsync("Duplicate batch memory");

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories/batch?ids={identifier}&ids=%20{identifier}%20");
            using JsonDocument document = await ReadJsonAsync(response);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(1));
        }

        [Test]
        public async Task GivenUnknownIds_WhenGettingBatch_ThenMissingIdsAreReturnedWithStatusOk()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/batch?ids=unknown-id");
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(0));
                Assert.That(document.RootElement.GetProperty("missingIds").EnumerateArray().Single().GetString(), Is.EqualTo("unknown-id"));
            }
        }

        [Test]
        public async Task GivenNoIds_WhenGettingBatch_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories/batch");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }

        [Test]
        public async Task GivenBlankIdSegment_WhenGettingBatch_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/batch?ids=first-id%2C%20");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }

        [Test]
        public async Task GivenOneHundredAndOneIds_WhenGettingBatch_ThenBadRequestIsReturned()
        {
            string query = string.Join('&', Enumerable.Range(1, 101).Select(index => $"ids=id-{index}"));

            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, $"/Memories/batch?{query}");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }

        [Test]
        public async Task GivenUrlEncodedIds_WhenGettingBatch_ThenMemoriesAreReturned()
        {
            string identifier = await CreateAndGetIdentifierAsync("Encoded batch memory");

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories/batch?ids={Uri.EscapeDataString(identifier)}");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        [Test]
        public async Task GivenNoAuthorisationHeader_WhenGettingBatch_ThenServerErrorIsReturned()
        {
            using HttpResponseMessage response = await Client.GetAsync("/Memories/batch?ids=unknown-id");

            await AssertResponseAsync(response, HttpStatusCode.InternalServerError);
        }

        [Test]
        public async Task GivenBatchResponse_WhenInspectingTheContract_ThenSummaryIsIncludedAndPagingMetadataIsAbsent()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync(
                "The user prefers concise responses.",
                "batch",
                0.5m,
                "Prefers concise responses.",
                string.Empty);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using JsonDocument collection = await GetMemoriesDocumentAsync();
            string identifier = ReadRequiredString(collection.RootElement.GetProperty("memories")[0], "id");

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories/batch?ids={identifier}&ids=missing-id");
            using JsonDocument document = await ReadJsonAsync(response);
            JsonElement memory = document.RootElement.GetProperty("memories")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(memory.GetProperty("summary").GetString(), Is.EqualTo("Prefers concise responses."));
                Assert.That(document.RootElement.TryGetProperty("page", out _), Is.False);
                Assert.That(document.RootElement.TryGetProperty("pageSize", out _), Is.False);
                Assert.That(document.RootElement.TryGetProperty("totalCount", out _), Is.False);
                Assert.That(document.RootElement.TryGetProperty("nextPage", out _), Is.False);
                Assert.That(document.RootElement.GetProperty("missingIds").GetArrayLength(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("omittedIds").GetArrayLength(), Is.EqualTo(0));
            }
        }

        private async Task<string> CreateAndGetIdentifierAsync(string content)
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync(content, "batch", 0.5m);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using JsonDocument document = await GetMemoriesDocumentAsync();
            return ReadRequiredString(document.RootElement.GetProperty("memories")[0], "id");
        }
    }
}
