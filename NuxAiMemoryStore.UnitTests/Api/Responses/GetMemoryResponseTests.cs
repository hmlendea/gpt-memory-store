using System;
using System.Globalization;

using NUnit.Framework;

using NuxAiMemoryStore.Api.Responses;
using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.UnitTests.Api.Responses
{
    [TestFixture]
    public sealed class GetMemoryResponseTests
    {
        [Test]
        public void GivenMemory_WhenConstructing_ThenIdIsSet()
        {
            NuxAiMemory memory = BuildTestMemory();

            GetMemoryResponse response = new(memory);

            Assert.That(response.Identifier, Is.EqualTo(memory.Id));
        }

        [Test]
        public void GivenMemory_WhenConstructing_ThenCreatedDateTimeIsFormattedCorrectly()
        {
            NuxAiMemory memory = BuildTestMemory();

            GetMemoryResponse response = new(memory);

            Assert.That(response.CreatedDateTime, Is.EqualTo(memory.CreatedDateTime));
        }

        [Test]
        public void GivenMemoryWithUpdatedDateTime_WhenConstructing_ThenUpdatedDateTimeIsFormattedCorrectly()
        {
            DateTimeOffset updatedAt = DateTimeOffset.Parse(
                "2012-09-05T12:00:00.0000000+00:00",
                CultureInfo.InvariantCulture);
            NuxAiMemory memory = BuildTestMemory();
            memory.UpdatedDateTime = updatedAt;

            GetMemoryResponse response = new(memory);

            Assert.That(response.UpdatedDateTime, Is.EqualTo(updatedAt));
        }

        [Test]
        public void GivenMemoryWithNullUpdatedDateTime_WhenConstructing_ThenUpdatedDateTimeIsNull()
        {
            NuxAiMemory memory = BuildTestMemory();
            memory.UpdatedDateTime = null;

            GetMemoryResponse response = new(memory);

            Assert.That(response.UpdatedDateTime, Is.Null);
        }

        [Test]
        public void GivenMemory_WhenConstructing_ThenContentIsSet()
        {
            NuxAiMemory memory = BuildTestMemory();

            GetMemoryResponse response = new(memory);

            Assert.That(response.Content, Is.EqualTo(memory.Content));
        }

        [Test]
        public void GivenMemoryWithSummary_WhenConstructingResponse_ThenSummaryIsMapped()
        {
            NuxAiMemory memory = BuildTestMemory();
            memory.Summary = "Prefers concise responses.";

            GetMemoryResponse response = new(memory);

            Assert.That(response.Summary, Is.EqualTo("Prefers concise responses."));
        }

        [Test]
        public void GivenMemoryWithoutSummary_WhenConstructingResponse_ThenSummaryIsEmpty()
        {
            NuxAiMemory memory = BuildTestMemory();

            GetMemoryResponse response = new(memory);

            Assert.That(response.Summary, Is.Empty);
        }

        [Test]
        public void GivenTags_WhenConstructingMemoryResponse_ThenTagsAreMapped()
        {
            NuxAiMemory memory = BuildTestMemory();
            memory.Tags = ["project", "mcp"];

            GetMemoryResponse response = new(memory);

            Assert.That(response.Tags, Is.EqualTo(["project", "mcp"]));
        }

        [Test]
        public void GivenMemory_WhenConstructing_ThenSourceIsSet()
        {
            NuxAiMemory memory = BuildTestMemory();

            GetMemoryResponse response = new(memory);

            Assert.That(response.Source, Is.EqualTo(memory.Source));
        }

        [Test]
        public void GivenMemory_WhenConstructing_ThenConfidenceIsSet()
        {
            NuxAiMemory memory = BuildTestMemory();

            GetMemoryResponse response = new(memory);

            Assert.That(response.Confidence, Is.EqualTo(memory.Confidence));
        }

        [TestCase(0.0)]
        [TestCase(0.5)]
        [TestCase(1.0)]
        public void GivenMemoryWithGivenConfidence_WhenConstructing_ThenConfidenceMatchesInput(
            double confidenceAsDouble)
        {
            decimal confidence = (decimal)confidenceAsDouble;
            NuxAiMemory memory = BuildTestMemory();
            memory.Confidence = confidence;

            GetMemoryResponse response = new(memory);

            Assert.That(response.Confidence, Is.EqualTo(confidence));
        }

        [Test]
        public void GivenMemoryWithEmptyContent_WhenConstructing_ThenContentIsEmpty()
        {
            NuxAiMemory memory = BuildTestMemory();
            memory.Content = string.Empty;

            GetMemoryResponse response = new(memory);

            Assert.That(response.Content, Is.Empty);
        }

        [Test]
        public void GivenMemoryWithEmptySource_WhenConstructing_ThenSourceIsEmpty()
        {
            NuxAiMemory memory = BuildTestMemory();
            memory.Source = string.Empty;

            GetMemoryResponse response = new(memory);

            Assert.That(response.Source, Is.Empty);
        }

        private static NuxAiMemory BuildTestMemory() => new()
        {
            Id = "test-memory-id",
            CreatedDateTime = DateTimeOffset.Parse(
                "2012-09-05T10:30:00.0000000+00:00",
                CultureInfo.InvariantCulture),
            UpdatedDateTime = null,
            Content = "Solaire of Astora likes the sun.",
            Source = "nucilandia.ro",
            Confidence = 0.95m
        };
    }
}
