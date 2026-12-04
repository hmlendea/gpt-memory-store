using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Runtime.CompilerServices;

using NUnit.Framework;

using GptMemoryStore.Api.Requests;

namespace GptMemoryStore.UnitTests.Api.Requests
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
    }
}
