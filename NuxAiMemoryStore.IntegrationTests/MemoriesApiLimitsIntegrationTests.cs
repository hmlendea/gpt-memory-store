using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

using NUnit.Framework;

namespace NuxAiMemoryStore.IntegrationTests
{
    [TestFixture]
    public sealed class MemoriesApiLimitsIntegrationTests : MemoriesApiTestBase
    {
        protected override IEnumerable<KeyValuePair<string, string>> SettingsOverrides =>
        [
            new("LimitsSettings:MaxContentLength", "50"),
            new("LimitsSettings:MaxSummaryLength", "20"),
            new("LimitsSettings:MaxTagLength", "8"),
            new("LimitsSettings:MaxTagsPerMemory", "2")
        ];

        [Test]
        public async Task GivenCustomTagLimitsInConfiguration_WhenCreatingWithinThem_ThenSuccessIsReturned()
        {
            using HttpResponseMessage response = await CreateMemoryWithTagsAsync(
                "Content",
                "source",
                0.9m,
                ["tag-one", "tag-two"]);

            await AssertResponseAsync(response, HttpStatusCode.OK);
        }

        [Test]
        public async Task GivenCustomTagLimitsInConfiguration_WhenCreatingAboveThem_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage tooManyTagsResponse = await CreateMemoryWithTagsAsync(
                "Content",
                "source",
                0.9m,
                ["tag-one", "tag-two", "tag-three"]);
            using HttpResponseMessage overlongTagResponse = await CreateMemoryWithTagsAsync(
                "Content",
                "source",
                0.9m,
                ["toolongtag"]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(tooManyTagsResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(overlongTagResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            }
        }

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
