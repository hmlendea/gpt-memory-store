using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

using NUnit.Framework;

namespace GptMemoryStore.IntegrationTests
{
    [TestFixture]
    public sealed class MemoriesApiLimitsIntegrationTests : MemoriesApiTestBase
    {
        protected override IEnumerable<KeyValuePair<string, string>> SettingsOverrides =>
        [
            new("LimitsSettings:MaxContentLength", "50"),
            new("LimitsSettings:MaxSummaryLength", "20")
        ];

        [Test]
        public async Task GivenCustomSummaryAndContentLimitsInConfiguration_WhenCreatingBelowThem_ThenSuccessIsReturned()
        {
            using HttpResponseMessage response = await CreateMemoryAsync(
                new string('c', 50),
                "source",
                0.9m,
                new string('s', 20),
                string.Empty);

            await AssertResponseAsync(response, HttpStatusCode.OK);
        }

        [Test]
        public async Task GivenCustomSummaryAndContentLimitsInConfiguration_WhenCreatingAboveThem_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage summaryResponse = await CreateMemoryAsync(
                "Content",
                "source",
                0.9m,
                new string('s', 21),
                string.Empty);
            using HttpResponseMessage contentResponse = await CreateMemoryAsync(
                new string('c', 51),
                "source",
                0.9m,
                "Summary",
                string.Empty);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(summaryResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(contentResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            }
        }
    }
}
