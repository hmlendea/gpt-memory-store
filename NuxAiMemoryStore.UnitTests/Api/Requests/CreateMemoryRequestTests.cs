using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Runtime.CompilerServices;

using NUnit.Framework;

using NuxAiMemoryStore.Api.Requests;

namespace NuxAiMemoryStore.UnitTests.Api.Requests
{
    [TestFixture]
    public sealed class CreateMemoryRequestTests
    {
        [Test]
        public void GivenCreateMemoryRequest_WhenInspectingValidationAttributes_ThenNoFixedLengthLimitIsApplied()
        {
            IEnumerable<ValidationAttribute> attributes = typeof(CreateMemoryRequest)
                .GetProperties()
                .SelectMany(property => property.GetCustomAttributes(typeof(ValidationAttribute), true))
                .Cast<ValidationAttribute>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(attributes.OfType<StringLengthAttribute>(), Is.Empty);
                Assert.That(attributes.OfType<MaxLengthAttribute>(), Is.Empty);
                Assert.That(attributes.OfType<MinLengthAttribute>(), Is.Empty);
            }
        }

        [Test]
        public void GivenCreateMemoryRequest_WhenInspectingRequiredFields_ThenOnlyContentSourceAndConfidenceAreRequired()
        {
            Type requestType = typeof(CreateMemoryRequest);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(requestType.GetProperty(nameof(CreateMemoryRequest.Content))!.GetCustomAttributes(typeof(RequiredMemberAttribute), true), Is.Not.Empty);
                Assert.That(requestType.GetProperty(nameof(CreateMemoryRequest.Source))!.GetCustomAttributes(typeof(RequiredMemberAttribute), true), Is.Not.Empty);
                Assert.That(requestType.GetProperty(nameof(CreateMemoryRequest.Confidence))!.GetCustomAttributes(typeof(RequiredMemberAttribute), true), Is.Not.Empty);
                Assert.That(requestType.GetProperty(nameof(CreateMemoryRequest.Summary))!.GetCustomAttributes(typeof(RequiredMemberAttribute), true), Is.Empty);
            }
        }

        [Test]
        public void GivenValidTags_WhenValidatingCreateRequest_ThenValidationSucceeds()
        {
            CreateMemoryRequest request = BuildCreateRequest(["project", "mcp"]);

            Assert.That(request.Validate(new ValidationContext(request)), Is.Empty);
        }

        [Test]
        public void GivenDuplicateOrMixedCaseTags_WhenValidating_ThenValidationSucceeds()
        {
            CreateMemoryRequest request = BuildCreateRequest(["Project", " project "]);

            Assert.That(request.Validate(new ValidationContext(request)), Is.Empty);
        }

        [Test]
        public void GivenTooManyTags_WhenValidatingCreateRequest_ThenValidationFails()
        {
            CreateMemoryRequest request = BuildCreateRequest(
                Enumerable.Range(1, 21).Select(index => $"tag-{index}"));

            Assert.That(request.Validate(new ValidationContext(request)), Is.Not.Empty);
        }

        [Test]
        public void GivenOverlongOrInvalidTag_WhenValidatingCreateRequest_ThenValidationFails()
        {
            CreateMemoryRequest overlongRequest = BuildCreateRequest([new string('a', 65)]);
            CreateMemoryRequest invalidRequest = BuildCreateRequest(["invalid tag"]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(overlongRequest.Validate(new ValidationContext(overlongRequest)), Is.Not.Empty);
                Assert.That(invalidRequest.Validate(new ValidationContext(invalidRequest)), Is.Not.Empty);
            }
        }

        private static CreateMemoryRequest BuildCreateRequest(IEnumerable<string> tags)
            => new()
            {
                Content = "Solaire of Astora likes the sun.",
                Tags = tags,
                Source = "nucilandia.ro",
                Confidence = 0.95m
            };
    }
}
