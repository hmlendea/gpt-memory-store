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
    public sealed class MemoriesBatchBudgetIntegrationTests : MemoriesApiTestBase
    {
        private static int MaxResponseCharacters => 1000;

        private static string BulkContent => new('b', 250);

        protected override IEnumerable<KeyValuePair<string, string>> SettingsOverrides =>
        [
            new("LimitsSettings:MaxResponseCharacters", "1000"),
            new("LimitsSettings:MaxFullMemoryPageCharacters", "1000"),
            new("LimitsSettings:MaxSummaryPageCharacters", "1000"),
            new("LimitsSettings:MaxContentLength", "250")
        ];

        [Test]
        public async Task GivenBatchLargerThanTheResponseBudget_WhenGettingBatch_ThenIncludedRecordsAndOmittedIdsAreReturned()
        {
            string[] identifiers = await CreateIdentifiersAsync();

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories/batch?{BuildQuery(identifiers)}");
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("omittedIds").GetArrayLength(), Is.EqualTo(2));
                Assert.That(document.RootElement.GetProperty("missingIds").GetArrayLength(), Is.EqualTo(0));
                Assert.That(
                    document.RootElement.GetRawText().Length,
                    Is.LessThanOrEqualTo(MaxResponseCharacters),
                    "The batch response serialises above the maximum response size.");
            }
        }

        [Test]
        public async Task GivenOmittedIds_WhenGettingBatchInSmallerGroups_ThenTheOmittedRecordsAreRetrievable()
        {
            string[] identifiers = await CreateIdentifiersAsync();

            using HttpResponseMessage firstResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories/batch?{BuildQuery(identifiers)}");
            using JsonDocument firstDocument = await ReadJsonAsync(firstResponse);
            string[] omittedIds = [.. firstDocument.RootElement.GetProperty("omittedIds").EnumerateArray()
                .Select(id => id.GetString()!)];

            foreach (string omittedId in omittedIds)
            {
                using HttpResponseMessage secondResponse = await SendAuthenticatedAsync(
                    HttpMethod.Get,
                    $"/Memories/batch?ids={omittedId}");
                using JsonDocument secondDocument = await ReadJsonAsync(secondResponse);

                using (Assert.EnterMultipleScope())
                {
                    Assert.That(secondResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                    Assert.That(secondDocument.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(1));
                    Assert.That(secondDocument.RootElement.GetProperty("omittedIds").GetArrayLength(), Is.EqualTo(0));
                }
            }
        }

        private async Task<string[]> CreateIdentifiersAsync()
        {
            for (int index = 0; index < 3; index++)
            {
                using HttpResponseMessage createResponse = await CreateMemoryAsync(BulkContent, "budget", 0.5m);
                Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            }

            List<string> identifiers = [];
            int page = 1;
            bool hasMore;

            do
            {
                using HttpResponseMessage response = await SendAuthenticatedAsync(
                    HttpMethod.Get,
                    $"/Memories?page={page}");
                using JsonDocument document = await ReadJsonAsync(response);

                identifiers.AddRange(document.RootElement.GetProperty("memories").EnumerateArray()
                    .Select(memory => ReadRequiredString(memory, "id")));

                hasMore = document.RootElement.GetProperty("hasMore").GetBoolean();
                page++;
            }
            while (hasMore);

            return [.. identifiers];
        }

        private static string BuildQuery(IEnumerable<string> identifiers)
            => string.Join('&', identifiers.Select(id => $"ids={id}"));
    }
}
