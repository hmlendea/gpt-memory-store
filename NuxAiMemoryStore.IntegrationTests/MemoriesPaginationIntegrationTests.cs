using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

using NUnit.Framework;

namespace NuxAiMemoryStore.IntegrationTests
{
    [TestFixture]
    public sealed class MemoriesPaginationIntegrationTests : MemoriesApiTestBase
    {
        [Test]
        public async Task GivenDefaultBudget_WhenGettingAllWithoutPagination_ThenThePageStopsAtTheCharacterBudget()
        {
            await CreateRecordsAsync(60, 700);

            using JsonDocument document = await GetMemoriesDocumentAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(21));
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.LessThan(50));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(60));
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.True);
                Assert.That(document.RootElement.GetProperty("nextPage").GetInt32(), Is.EqualTo(2));
            }
        }

        [Test]
        public async Task GivenMoreRecordsThanOnePage_WhenGettingAll_ThenHasMoreIsTrueAndNextPageIsTwo()
        {
            await CreateRecordsAsync(5, 10);

            using JsonDocument document = await GetMemoriesPageDocumentAsync("?page=1&pageSize=2");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(2));
                Assert.That(document.RootElement.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("pageSize").GetInt32(), Is.EqualTo(2));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(5));
                Assert.That(document.RootElement.GetProperty("totalPages").GetInt32(), Is.EqualTo(3));
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.True);
                Assert.That(document.RootElement.GetProperty("nextPage").GetInt32(), Is.EqualTo(2));
            }
        }

        [Test]
        public async Task GivenSecondPage_WhenGettingAll_ThenTheRemainderIsReturnedAndHasMoreIsFalse()
        {
            await CreateRecordsAsync(3, 10);

            using JsonDocument document = await GetMemoriesPageDocumentAsync("?page=2&pageSize=2");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(3));
                Assert.That(document.RootElement.GetProperty("totalPages").GetInt32(), Is.EqualTo(2));
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(document.RootElement.GetProperty("nextPage").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }
        }

        [Test]
        public async Task GivenQueryPageZero_WhenGettingAll_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories?page=0");

            await AssertResponseAsync(response, HttpStatusCode.BadRequest);
        }

        [Test]
        public async Task GivenQueryPageSizeZero_WhenGettingAll_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories?pageSize=0");

            await AssertResponseAsync(response, HttpStatusCode.BadRequest);
        }

        [Test]
        public async Task GivenQueryPageSizeAboveConfiguredMaximum_WhenGettingAll_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories?pageSize=201");

            await AssertResponseAsync(response, HttpStatusCode.BadRequest);
        }

        [Test]
        public async Task GivenNonNumericPaginationValue_WhenGettingAll_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage pageResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories?page=first");
            using HttpResponseMessage pageSizeResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                "/Memories?pageSize=all");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(pageResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(pageSizeResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            }
        }

        [Test]
        public async Task GivenPageBeyondRange_WhenGettingAll_ThenEmptyCollectionTotalsAndHasMoreFalseAreReturned()
        {
            await CreateRecordsAsync(3, 10);

            using JsonDocument document = await GetMemoriesPageDocumentAsync("?page=99");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(0));
                Assert.That(document.RootElement.GetProperty("memories").GetArrayLength(), Is.EqualTo(0));
                Assert.That(document.RootElement.GetProperty("page").GetInt32(), Is.EqualTo(99));
                Assert.That(document.RootElement.GetProperty("totalCount").GetInt32(), Is.EqualTo(3));
                Assert.That(document.RootElement.GetProperty("totalPages").GetInt32(), Is.EqualTo(1));
                Assert.That(document.RootElement.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(document.RootElement.GetProperty("nextPage").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }
        }

        private async Task<JsonDocument> GetMemoriesPageDocumentAsync(string query)
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories{query}");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            return await ReadJsonAsync(response);
        }

        private async Task CreateRecordsAsync(int count, int contentLength)
        {
            for (int index = 0; index < count; index++)
            {
                using HttpResponseMessage response = await CreateMemoryAsync(
                    new string('c', contentLength),
                    "pagination",
                    0.5m);

                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            }
        }
    }
}
