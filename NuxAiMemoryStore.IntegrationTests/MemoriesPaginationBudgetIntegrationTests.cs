using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

using NUnit.Framework;

namespace NuxAiMemoryStore.IntegrationTests
{
    [TestFixture]
    public sealed class MemoriesPaginationBudgetIntegrationTests : MemoriesApiTestBase
    {
        private static int MaxResponseCharacters => 2500;

        protected override IEnumerable<KeyValuePair<string, string>> SettingsOverrides =>
        [
            new("LimitsSettings:MaxResponseCharacters", "2500"),
            new("LimitsSettings:MaxFullMemoryPageCharacters", "2500"),
            new("LimitsSettings:MaxSummaryPageCharacters", "2000"),
            new("LimitsSettings:MaxContentLength", "2000")
        ];

        [Test]
        public async Task GivenEveryPage_WhenSerialisingTheResponse_ThenItStaysWithinConfiguredMaxResponseCharacters()
        {
            for (int index = 0; index < 20; index++)
            {
                using HttpResponseMessage createResponse = await CreateMemoryAsync(
                    new string('c', 400),
                    "budget",
                    0.5m);

                Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            }

            int page = 1;
            bool hasMore;

            do
            {
                using HttpResponseMessage response = await SendAuthenticatedAsync(
                    HttpMethod.Get,
                    $"/Memories?page={page}");
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

                using JsonDocument document = await ReadJsonAsync(response);
                string serialisedPage = document.RootElement.GetRawText();

                Assert.That(
                    serialisedPage.Length,
                    Is.LessThanOrEqualTo(MaxResponseCharacters),
                    $"Page {page} serialises above the maximum response size.");

                hasMore = document.RootElement.GetProperty("hasMore").GetBoolean();
                page++;
            }
            while (hasMore);
        }
    }
}
