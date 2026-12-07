using System;
using System.Globalization;
using System.Linq;

using NUnit.Framework;

using NuxAiMemoryStore.Api.Responses;
using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.UnitTests.Api.Responses
{
    [TestFixture]
    public sealed class GetMemoriesBatchResponseTests
    {
        [Test]
        public void GivenBatchResult_WhenConstructingResponse_ThenCountMissingIdsAndOmittedIdsAreMapped()
        {
            MemoryBatchResult result = new()
            {
                Memories = [BuildTestMemory("id-1")],
                MissingIds = ["missing-id"],
                OmittedIds = ["omitted-id"]
            };

            GetMemoriesBatchResponse response = new(result);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.Count, Is.EqualTo(1));
                Assert.That(response.Memories.Single().Identifier, Is.EqualTo("id-1"));
                Assert.That(response.MissingIds, Is.EqualTo(["missing-id"]));
                Assert.That(response.OmittedIds, Is.EqualTo(["omitted-id"]));
            }
        }

        private static NuxAiMemory BuildTestMemory(string identifier) => new()
        {
            Id = identifier,
            CreatedDateTime = DateTimeOffset.Parse(
                "2012-09-05T10:30:00.0000000+00:00",
                CultureInfo.InvariantCulture),
            Content = "Solaire of Astora likes the sun.",
            Source = "example.org",
            Confidence = 0.95m
        };
    }
}
