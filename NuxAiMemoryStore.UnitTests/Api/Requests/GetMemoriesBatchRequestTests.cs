using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;

using NUnit.Framework;

using NuxAiMemoryStore.Api.Requests;

namespace NuxAiMemoryStore.UnitTests.Api.Requests
{
    [TestFixture]
    public sealed class GetMemoriesBatchRequestTests
    {
        [Test]
        public void GivenIdsWithCommaSeparatedValues_WhenValidating_ThenTheyAreSplitAndTrimmed()
        {
            GetMemoriesBatchRequest request = new() { Ids = [" id-1, id-2 ", "id-3"] };

            List<ValidationResult> results = [.. request.Validate(new ValidationContext(request))];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(results, Is.Empty);
                Assert.That(request.Ids, Is.EqualTo(["id-1", "id-2", "id-3"]));
            }
        }

        [TestCaseSource(nameof(InvalidIds))]
        public void GivenEmptyOrBlankIds_WhenValidating_ThenValidationFails(IEnumerable<string> ids)
        {
            GetMemoriesBatchRequest request = new() { Ids = ids };

            Assert.That(request.Validate(new ValidationContext(request)), Is.Not.Empty);
        }

        [Test]
        public void GivenMoreThanOneHundredIds_WhenValidating_ThenValidationFails()
        {
            GetMemoriesBatchRequest request = new() { Ids = Enumerable.Range(1, 101).Select(index => $"id-{index}") };

            Assert.That(request.Validate(new ValidationContext(request)), Is.Not.Empty);
        }

        private static IEnumerable<IEnumerable<string>> InvalidIds =>
        [
            [],
            [""],
            [" ", ","]
        ];
    }
}
