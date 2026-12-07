using System.Text.Json;
using System.Threading.Tasks;

using NUnit.Framework;

namespace NuxAiMemoryStore.IntegrationTests
{
    [TestFixture]
    public sealed class MemoriesApiLegacyStoreIntegrationTests : MemoriesApiTestBase
    {
        protected override string? InitialStoreContent =>
            "[{\"id\":\"legacy-id\",\"createdTimestamp\":\"2024-01-15T10:30:00.0000000+00:00\",\"updatedTimestamp\":null,\"content\":\"Legacy content\",\"source\":\"legacy\",\"confidence\":0.5}]";

        [Test]
        public async Task GivenLegacyRecordWithoutTags_WhenGettingAll_ThenEmptyTagArrayIsReturned()
        {
            using JsonDocument document = await GetMemoriesDocumentAsync();
            JsonElement memory = document.RootElement.GetProperty("memories")[0];

            Assert.That(memory.GetProperty("tags").GetArrayLength(), Is.Zero);
        }

        [Test]
        public async Task GivenStoreSeededWithLegacyRecordWithoutSummary_WhenGettingAll_ThenRecordLoadsWithEmptySummary()
        {
            using JsonDocument document = await GetMemoriesDocumentAsync();
            JsonElement memory = document.RootElement.GetProperty("memories")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(memory.TryGetProperty("summary", out JsonElement summary), Is.True);
                Assert.That(summary.GetString(), Is.Empty);
            }
        }
    }
}
