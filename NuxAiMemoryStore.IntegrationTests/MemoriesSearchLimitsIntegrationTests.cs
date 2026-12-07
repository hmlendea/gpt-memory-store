using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

using NUnit.Framework;

namespace NuxAiMemoryStore.IntegrationTests
{
    [TestFixture]
    public sealed class MemoriesSearchLimitsIntegrationTests : MemoriesApiTestBase
    {
        protected override IEnumerable<KeyValuePair<string, string>> SettingsOverrides =>
        [
            new("LimitsSettings:MaxSearchPatternLength", "8"),
            new("LimitsSettings:SearchTimeoutMilliseconds", "1")
        ];

        [Test]
        public async Task GivenPatternWithinACustomMaximumLength_WhenSearching_ThenSuccessIsReturned()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync(
                "Solaire of Astora",
                "search",
                0.5m);
            Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories/search?pattern=Solaire");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        [Test]
        public async Task GivenPatternAboveACustomMaximumLength_WhenSearching_ThenBadRequestIsReturned()
        {
            string pattern = "Solaris-of-Astora";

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
        public async Task GivenCustomSearchTimeoutInConfiguration_WhenSearchingACatastrophicPattern_ThenTheConfiguredBudgetApplies()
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
    }
}