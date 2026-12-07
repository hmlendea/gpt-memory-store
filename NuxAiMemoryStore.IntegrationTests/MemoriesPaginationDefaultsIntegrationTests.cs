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
    public sealed class MemoriesPaginationDefaultsIntegrationTests : MemoriesApiTestBase
    {
        private static readonly JsonSerializerOptions serialiserOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        protected override IEnumerable<KeyValuePair<string, string>> SettingsOverrides =>
        [
            new("LimitsSettings:DefaultPageSize", "2"),
            new("LimitsSettings:MaxFullMemoryPageCharacters", "1000"),
            new("LimitsSettings:RecordMetadataReserveCharacters", "256"),
            new("LimitsSettings:MaxContentLength", "700")
        ];

        protected override string? InitialStoreContent => BuildSeededStore();

        [Test]
        public async Task GivenCustomDefaultPageSizeAndBudgetInConfiguration_WhenGettingAll_ThenTheConfiguredValuesAreUsed()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("pageSize").GetInt32(), Is.EqualTo(2));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(5));
                Assert.That(document.RootElement.GetProperty("totalPages").GetInt32(), Is.EqualTo(5));
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.True);
                Assert.That(document.RootElement.GetProperty("nextPage").GetInt32(), Is.EqualTo(2));
            }
        }

        private static string BuildSeededStore()
            => JsonSerializer.Serialize(
                Enumerable.Range(0, 5).Select(index => new
                {
                    Id = $"seeded-id-{index}",
                    CreatedTimestamp = $"2024-01-15T0{index}:00:00.0000000+00:00",
                    UpdatedTimestamp = $"2024-01-15T1{index}:00:00.0000000+00:00",
                    Content = new string('c', 300),
                    Summary = string.Empty,
                    Source = "seeded",
                    Confidence = 0.5m
                }),
                serialiserOptions);
    }
}
