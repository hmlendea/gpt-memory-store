using System;

using NUnit.Framework;

using NuxAiMemoryStore.Service;

namespace NuxAiMemoryStore.UnitTests.Service
{
    [TestFixture]
    public sealed class MemoryValidationTests
    {
        [Test]
        public void GivenDefaultLimits_WhenValidatingSummaryAtMaximum_ThenAccepted()
            => Assert.That(() => MemoryValidation.ValidateSummary(new string('s', 512), new MemoryLimits()), Throws.Nothing);

        [Test]
        public void GivenDefaultLimits_WhenValidatingSummaryAboveMaximum_ThenRejected()
            => Assert.That(
                () => MemoryValidation.ValidateSummary(new string('s', 513), new MemoryLimits()),
                Throws.ArgumentException);

        [Test]
        public void GivenDefaultLimits_WhenValidatingContentAtMaximum_ThenAccepted()
            => Assert.That(() => MemoryValidation.ValidateContent(new string('c', 20000), new MemoryLimits()), Throws.Nothing);

        [Test]
        public void GivenDefaultLimits_WhenValidatingContentAboveMaximum_ThenRejected()
            => Assert.That(
                () => MemoryValidation.ValidateContent(new string('c', 20001), new MemoryLimits()),
                Throws.ArgumentException);

        [Test]
        public void GivenNullContentOrSummary_WhenValidating_ThenAcceptedAsEmpty()
        {
            MemoryLimits limits = new();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(() => MemoryValidation.ValidateContent(null!, limits), Throws.Nothing);
                Assert.That(() => MemoryValidation.ValidateSummary(null!, limits), Throws.Nothing);
            }
        }
    }
}
