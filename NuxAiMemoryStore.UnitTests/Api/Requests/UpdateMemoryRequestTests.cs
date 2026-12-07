using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;

using NUnit.Framework;

using NuxAiMemoryStore.Api.Requests;

namespace NuxAiMemoryStore.UnitTests.Api.Requests
{
    [TestFixture]
    public sealed class UpdateMemoryRequestTests
    {
        [Test]
        public void GivenValidTags_WhenValidatingUpdateRequest_ThenValidationSucceeds()
        {
            UpdateMemoryRequest request = BuildUpdateRequest(["project", "mcp"]);

            Assert.That(request.Validate(new ValidationContext(request)), Is.Empty);
        }

        [Test]
        public void GivenTooManyTags_WhenValidatingUpdateRequest_ThenValidationFails()
        {
            UpdateMemoryRequest request = BuildUpdateRequest(
                Enumerable.Range(1, 21).Select(index => $"tag-{index}"));

            Assert.That(request.Validate(new ValidationContext(request)), Is.Not.Empty);
        }

        [Test]
        public void GivenInvalidTag_WhenValidatingUpdateRequest_ThenValidationFails()
        {
            UpdateMemoryRequest request = BuildUpdateRequest(["invalid tag"]);

            Assert.That(request.Validate(new ValidationContext(request)), Is.Not.Empty);
        }

        private static UpdateMemoryRequest BuildUpdateRequest(IEnumerable<string> tags)
            => new()
            {
                Id = "test-memory-id",
                Content = "Solaire of Astora likes the sun.",
                Tags = tags,
                Source = "nucilandia.ro",
                Confidence = 0.95m
            };
    }
}