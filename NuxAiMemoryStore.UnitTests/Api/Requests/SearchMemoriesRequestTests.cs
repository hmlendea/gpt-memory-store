using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;

using Moq;

using NUnit.Framework;

using NuxAiMemoryStore.Api.Requests;
using NuxAiMemoryStore.Service;

namespace NuxAiMemoryStore.UnitTests.Api.Requests
{
    [TestFixture]
    public sealed class SearchMemoriesRequestTests
    {
        [TestCase("Solaire of Astora")]
        [TestCase("^User")]
        [TestCase("(prefers|likes)")]
        public void GivenValidRegex_WhenValidatingSearchRequest_ThenValidationSucceeds(string pattern)
        {
            SearchMemoriesRequest memoriesRequest = new() { Pattern = pattern };
            SearchMemorySummariesRequest summariesRequest = new() { Pattern = pattern };

            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    memoriesRequest.Validate(new ValidationContext(memoriesRequest)),
                    Is.Empty);
                Assert.That(
                    summariesRequest.Validate(new ValidationContext(summariesRequest)),
                    Is.Empty);
            }
        }

        [TestCase("(unclosed")]
        [TestCase("[a-")]
        [TestCase("*invalid")]
        public void GivenInvalidRegex_WhenValidatingSearchRequest_ThenValidationFails(string pattern)
        {
            SearchMemoriesRequest memoriesRequest = new() { Pattern = pattern };
            SearchMemorySummariesRequest summariesRequest = new() { Pattern = pattern };

            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    memoriesRequest.Validate(new ValidationContext(memoriesRequest)),
                    Is.Not.Empty);
                Assert.That(
                    summariesRequest.Validate(new ValidationContext(summariesRequest)),
                    Is.Not.Empty);
            }
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void GivenMissingPattern_WhenValidatingSearchRequest_ThenValidationFails(string? pattern)
        {
            SearchMemoriesRequest memoriesRequest = new() { Pattern = pattern };
            SearchMemorySummariesRequest summariesRequest = new() { Pattern = pattern };

            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    memoriesRequest.Validate(new ValidationContext(memoriesRequest)),
                    Is.Not.Empty);
                Assert.That(
                    summariesRequest.Validate(new ValidationContext(summariesRequest)),
                    Is.Not.Empty);
            }
        }

        [Test]
        public void GivenPatternAboveMaximumLength_WhenValidatingSearchRequest_ThenValidationFails()
        {
            SearchMemoriesRequest memoriesRequest = new() { Pattern = new string('a', 257) };
            SearchMemorySummariesRequest summariesRequest = new() { Pattern = new string('a', 257) };

            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    memoriesRequest.Validate(new ValidationContext(memoriesRequest)),
                    Is.Not.Empty);
                Assert.That(
                    summariesRequest.Validate(new ValidationContext(summariesRequest)),
                    Is.Not.Empty);
            }
        }

        [Test]
        public void GivenCustomMaximumLength_WhenValidatingSearchRequest_ThenTheConfiguredLimitIsApplied()
        {
            MemoryLimits limits = new() { MaxSearchPatternLength = 8 };
            SearchMemoriesRequest request = new() { Pattern = new string('a', 9) };

            IEnumerable<ValidationResult> results = request.Validate(
                new ValidationContext(request, BuildServiceProvider(limits), null));

            Assert.That(results, Is.Not.Empty);
        }

        [Test]
        public void GivenSearchRequest_WhenInspectingValidationAttributes_ThenNoFixedLengthLimitIsApplied()
        {
            IEnumerable<ValidationAttribute> attributes = new List<Type>
            {
                typeof(SearchMemoriesRequest),
                typeof(SearchMemorySummariesRequest)
            }
                .SelectMany(requestType => requestType
                    .GetProperties()
                    .SelectMany(property => property.GetCustomAttributes(typeof(ValidationAttribute), true))
                    .Cast<ValidationAttribute>());

            using (Assert.EnterMultipleScope())
            {
                Assert.That(attributes.OfType<StringLengthAttribute>(), Is.Empty);
                Assert.That(attributes.OfType<MaxLengthAttribute>(), Is.Empty);
                Assert.That(attributes.OfType<MinLengthAttribute>(), Is.Empty);
            }
        }

        private static IServiceProvider BuildServiceProvider(MemoryLimits limits)
        {
            Mock<IServiceProvider> providerMock = new();
            providerMock
                .Setup(provider => provider.GetService(typeof(MemoryLimits)))
                .Returns(limits);

            return providerMock.Object;
        }
    }
}