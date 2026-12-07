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
    public sealed class MemoriesSummariesOrderingIntegrationTests : MemoriesApiTestBase
    {
        private static readonly JsonSerializerOptions serialiserOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        protected override string? InitialStoreContent => BuildSeededStore();

        [Test]
        public async Task GivenMemoriesWithDifferentRevisionTimes_WhenGettingSummaries_ThenGlobalOrderingIsPreserved()
        {
            string[] expectedIdentifiers = ["id-newest", "id-newer", "id-middle", "id-older", "id-oldest"];
            List<string> identifiers = [];

            for (int page = 1; page <= 3; page++)
            {
                using HttpResponseMessage response = await SendAuthenticatedAsync(
                    HttpMethod.Get,
                    $"/Memories/summaries?page={page}&pageSize=2");
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

                using JsonDocument document = await ReadJsonAsync(response);
                identifiers.AddRange(document.RootElement
                    .GetProperty("summaries")
                    .EnumerateArray()
                    .Select(summary => summary.GetProperty("id").GetString()!));
            }

            Assert.That(identifiers, Is.EqualTo(expectedIdentifiers));
        }

        private static string BuildSeededStore()
        {
            string[] records =
            [
                BuildSeededRecord("id-oldest", "2024-01-15T08:00:00.0000000+00:00"),
                BuildSeededRecord("id-newest", "2024-01-15T12:00:00.0000000+00:00"),
                BuildSeededRecord("id-middle", "2024-01-15T10:00:00.0000000+00:00"),
                BuildSeededRecord("id-older", "2024-01-15T09:00:00.0000000+00:00"),
                BuildSeededRecord("id-newer", "2024-01-15T11:00:00.0000000+00:00")
            ];

            return "[" + string.Join(",", records) + "]";
        }

        private static string BuildSeededRecord(string id, string updatedTimestamp)
            => JsonSerializer.Serialize(
                new
                {
                    Id = id,
                    CreatedTimestamp = "2024-01-15T07:00:00.0000000+00:00",
                    UpdatedTimestamp = updatedTimestamp,
                    Content = id + " content",
                    Summary = id + " summary",
                    Source = "seeded",
                    Confidence = 0.5m
                },
                serialiserOptions);
    }
}