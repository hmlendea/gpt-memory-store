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
    public sealed class MemoriesSummariesBudgetIntegrationTests : MemoriesApiTestBase
    {
        private static int MaxResponseCharacters => 2000;

        protected override IEnumerable<KeyValuePair<string, string>> SettingsOverrides =>
        [
            new("LimitsSettings:MaxSummaryPageCharacters", "600"),
            new("LimitsSettings:RecordMetadataReserveCharacters", "100"),
            new("LimitsSettings:MaxResponseCharacters", "2000"),
            new("LimitsSettings:MaxFullMemoryPageCharacters", "2000"),
            new("LimitsSettings:MaxContentLength", "1000"),
            new("LimitsSettings:MaxSummaryLength", "200")
        ];

        [Test]
        public async Task GivenManyMemories_WhenGettingSummariesWithoutPagination_ThenThePageStopsAtTheSummaryCharacterBudget()
        {
            await CreateRecordsAsync(10, 120);

            using JsonDocument document = await GetSummariesDocumentAsync("/Memories/summaries");

            int count = document.RootElement.GetProperty("count").GetInt32();
            using (Assert.EnterMultipleScope())
            {
                Assert.That(count, Is.LessThan(10));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(10));
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.True);
                Assert.That(document.RootElement.GetProperty("nextPage").GetInt32(), Is.EqualTo(2));
            }
        }

        [Test]
        public async Task GivenEverySummaryPage_WhenSerialising_ThenTheResponseStaysWithinTheBudget()
        {
            await CreateRecordsAsync(20, 120);

            int page = 1;
            bool hasMore;

            do
            {
                using HttpResponseMessage response = await SendAuthenticatedAsync(
                    HttpMethod.Get,
                    $"/Memories/summaries?page={page}");
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

                using JsonDocument document = await ReadJsonAsync(response);
                string serialisedPage = document.RootElement.GetRawText();

                Assert.That(
                    serialisedPage.Length,
                    Is.LessThanOrEqualTo(MaxResponseCharacters),
                    $"Summary page {page} serialises above the maximum response size.");

                hasMore = document.RootElement.GetProperty("hasMore").GetBoolean();
                page++;
            }
            while (hasMore);
        }

        private async Task<JsonDocument> GetSummariesDocumentAsync(string requestUri)
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, requestUri);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            return await ReadJsonAsync(response);
        }

        private async Task CreateRecordsAsync(int count, int summaryLength)
        {
            for (int index = 0; index < count; index++)
            {
                using HttpResponseMessage response = await CreateMemoryAsync(
                    "Content",
                    "summaries",
                    0.5m,
                    new string('s', summaryLength),
                    string.Empty);

                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            }
        }
    }
}