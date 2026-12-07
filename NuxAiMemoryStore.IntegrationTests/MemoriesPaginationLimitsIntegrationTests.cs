using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

using NUnit.Framework;

namespace NuxAiMemoryStore.IntegrationTests
{
    [TestFixture]
    public sealed class MemoriesPaginationLimitsIntegrationTests : MemoriesApiTestBase
    {
        protected override IEnumerable<KeyValuePair<string, string>> SettingsOverrides =>
        [
            new("LimitsSettings:DefaultPageSize", "2"),
            new("LimitsSettings:MaxPageSize", "2")
        ];

        [Test]
        public async Task GivenPageSizeAboveCustomMaximum_WhenGettingAll_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories?pageSize=3");

            await AssertResponseAsync(response, HttpStatusCode.BadRequest);
        }

        [Test]
        public async Task GivenPageSizeAtCustomMaximum_WhenGettingAll_ThenSuccessIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories?pageSize=2");

            await AssertResponseAsync(response, HttpStatusCode.OK);
        }
    }
}
