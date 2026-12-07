using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;

using NUnit.Framework;

using NuxAiMemoryStore.Api.Responses;
using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.UnitTests.Api.Responses
{
    [TestFixture]
    public sealed class GetMemorySummariesResponseTests
    {
        private static readonly JsonSerializerOptions serialiserOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        [Test]
        public void GivenSummaryPagedResult_WhenConstructingResponse_ThenEveryFieldIsMapped()
        {
            NuxAiMemorySummary summary = BuildTestSummary("id-1", "A concise summary");
            PagedResult<NuxAiMemorySummary> pagedResult = new([summary], 1, 2, 3, 2);

            GetMemorySummariesResponse response = new(pagedResult);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.Page, Is.EqualTo(1));
                Assert.That(response.PageSize, Is.EqualTo(2));
                Assert.That(response.TotalCount, Is.EqualTo(3));
                Assert.That(response.TotalPages, Is.EqualTo(2));
                Assert.That(response.HasMore, Is.True);
                Assert.That(response.NextPage, Is.EqualTo(2));
                Assert.That(response.Count, Is.EqualTo(1));
            }

            GetMemorySummaryResponse item = response.Summaries.Single();
            using (Assert.EnterMultipleScope())
            {
                Assert.That(item.Identifier, Is.EqualTo(summary.Id));
                Assert.That(item.CreatedDateTime, Is.EqualTo(summary.CreatedDateTime));
                Assert.That(item.UpdatedDateTime, Is.EqualTo(summary.UpdatedDateTime));
                Assert.That(item.Summary, Is.EqualTo(summary.Summary));
            }
        }

        [Test]
        public void GivenTags_WhenConstructingSummaryItem_ThenTagsAreMapped()
        {
            NuxAiMemorySummary summary = BuildTestSummary("id-1", "A concise summary");
            summary.Tags = ["project", "mcp"];

            GetMemorySummaryResponse item = new(summary);

            Assert.That(item.Tags, Is.EqualTo(["project", "mcp"]));
        }

        [Test]
        public void GivenSummaryResponse_WhenSerialised_ThenNoContentFieldIsPresent()
        {
            GetMemorySummaryResponse response = new(BuildTestSummary("id-1", "A concise summary"));

            string json = JsonSerializer.Serialize(response, serialiserOptions);
            using JsonDocument document = JsonDocument.Parse(json);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.TryGetProperty("content", out _), Is.False);
                Assert.That(document.RootElement.TryGetProperty("source", out _), Is.False);
                Assert.That(document.RootElement.TryGetProperty("confidence", out _), Is.False);
                Assert.That(document.RootElement.TryGetProperty("summary", out _), Is.True);
            }
        }

        [Test]
        public void GivenEmptySummaryPagedResult_WhenConstructingResponse_ThenCountsAndTotalsAreZero()
        {
            GetMemorySummariesResponse response = new(new PagedResult<NuxAiMemorySummary>([], 1, 50, 0, 0));

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.Count, Is.Zero);
                Assert.That(response.TotalCount, Is.Zero);
                Assert.That(response.TotalPages, Is.Zero);
                Assert.That(response.HasMore, Is.False);
                Assert.That(response.NextPage, Is.Null);
            }
        }

        [Test]
        public void GivenNoSummaries_WhenConstructingDefaultResponse_ThenCountIsZeroAndSummariesAreNull()
        {
            GetMemorySummariesResponse response = new();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.Count, Is.Zero);
                Assert.That(response.Summaries, Is.Null);
            }
        }

        private static NuxAiMemorySummary BuildTestSummary(string identifier, string summary)
            => new()
            {
                Id = identifier,
                CreatedDateTime = DateTimeOffset.Parse(
                    "2012-09-05T10:30:00.0000000+00:00",
                    CultureInfo.InvariantCulture),
                UpdatedDateTime = null,
                Summary = summary
            };
    }
}
