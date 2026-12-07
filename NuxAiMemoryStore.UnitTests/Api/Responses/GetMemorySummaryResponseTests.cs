using System;
using System.Globalization;

using NUnit.Framework;

using NuxAiMemoryStore.Api.Responses;
using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.UnitTests.Api.Responses
{
    [TestFixture]
    public sealed class GetMemorySummaryResponseTests
    {
        [Test]
        public void GivenSummary_WhenConstructingResponse_ThenSummaryFieldsAreMapped()
        {
            NuxAiMemorySummary summary = BuildTestSummary();

            GetMemorySummaryResponse response = new(summary);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.Identifier, Is.EqualTo(summary.Id));
                Assert.That(response.CreatedDateTime, Is.EqualTo(summary.CreatedDateTime));
                Assert.That(response.UpdatedDateTime, Is.EqualTo(summary.UpdatedDateTime));
                Assert.That(response.Summary, Is.EqualTo(summary.Summary));
            }
        }

        [Test]
        public void GivenTags_WhenConstructingSummaryResponse_ThenTagsAreMapped()
        {
            NuxAiMemorySummary summary = BuildTestSummary();
            summary.Tags = ["project", "mcp"];

            GetMemorySummaryResponse response = new(summary);

            Assert.That(response.Tags, Is.EqualTo(["project", "mcp"]));
        }

        [Test]
        public void GivenNoTags_WhenConstructingSummaryResponse_ThenTagsAreEmpty()
        {
            NuxAiMemorySummary summary = BuildTestSummary();

            GetMemorySummaryResponse response = new(summary);

            Assert.That(response.Tags, Is.Empty);
        }

        private static NuxAiMemorySummary BuildTestSummary()
            => new()
            {
                Id = "test-memory-id",
                CreatedDateTime = DateTimeOffset.Parse(
                    "2012-09-05T10:30:00.0000000+00:00",
                    CultureInfo.InvariantCulture),
                UpdatedDateTime = null,
                Summary = "Solaire of Astora likes the sun."
            };
    }
}