using System;
using System.Linq;

using NUnit.Framework;

using NuxAiMemoryStore.Service;

namespace NuxAiMemoryStore.UnitTests.Service
{
    [TestFixture]
    public sealed class MemoryTagNormalizationTests
    {
        [Test]
        public void GivenMixedCaseTags_WhenNormalising_ThenTagsAreLowerCased()
            => Assert.That(
                MemoryTagNormalizer.Normalise(["Project", "MCP"], new MemoryLimits()),
                Is.EqualTo(["project", "mcp"]));

        [Test]
        public void GivenTagsWithSurroundingWhitespace_WhenNormalising_ThenTagsAreTrimmed()
            => Assert.That(
                MemoryTagNormalizer.Normalise([" project "], new MemoryLimits()),
                Is.EqualTo(["project"]));

        [Test]
        public void GivenDuplicateTagsAfterNormalisation_WhenNormalising_ThenDuplicatesAreRemovedAndOrderIsPreserved()
            => Assert.That(
                MemoryTagNormalizer.Normalise(["Project", " project ", "MCP"], new MemoryLimits()),
                Is.EqualTo(["project", "mcp"]));

        [Test]
        public void GivenNullTags_WhenNormalising_ThenEmptyTagsAreReturned()
            => Assert.That(MemoryTagNormalizer.Normalise(null, new MemoryLimits()), Is.Empty);

        [Test]
        public void GivenTagsAtTheConfiguredMaximum_WhenNormalising_ThenAccepted()
            => Assert.That(
                MemoryTagNormalizer.Normalise(Enumerable.Range(0, 20).Select(index => $"tag{index}"), new MemoryLimits()),
                Has.Exactly(20).Items);

        [Test]
        public void GivenTagsAboveTheConfiguredMaximum_WhenNormalising_ThenArgumentExceptionIsThrown()
            => Assert.That(
                () => MemoryTagNormalizer.Normalise(Enumerable.Range(0, 21).Select(index => $"tag{index}"), new MemoryLimits()).ToList(),
                Throws.ArgumentException);

        [Test]
        public void GivenTagAtTheConfiguredMaximumLength_WhenNormalising_ThenAccepted()
            => Assert.That(
                MemoryTagNormalizer.Normalise([new string('a', 64)], new MemoryLimits()),
                Is.EqualTo([new string('a', 64)]));

        [Test]
        public void GivenTagAboveTheConfiguredMaximumLength_WhenNormalising_ThenArgumentExceptionIsThrown()
            => Assert.That(
                () => MemoryTagNormalizer.Normalise([new string('a', 65)], new MemoryLimits()).ToList(),
                Throws.ArgumentException);

        [Test]
        public void GivenBlankTag_WhenNormalising_ThenArgumentExceptionIsThrown()
            => Assert.That(
                () => MemoryTagNormalizer.Normalise(["  "], new MemoryLimits()).ToList(),
                Throws.ArgumentException);

        [TestCase("work shop")]
        [TestCase("work/shop")]
        [TestCase("-work")]
        [TestCase("worké")]
        public void GivenTagWithInvalidCharacters_WhenNormalising_ThenArgumentExceptionIsThrown(string tag)
            => Assert.That(
                () => MemoryTagNormalizer.Normalise([tag], new MemoryLimits()).ToList(),
                Throws.ArgumentException);

        [Test]
        public void GivenCustomTagLimits_WhenNormalising_ThenConfiguredLimitsAreUsed()
            => Assert.That(
                () => MemoryTagNormalizer.Normalise(["longtag", "two"], new MemoryLimits { MaxTagsPerMemory = 1, MaxTagLength = 6 }).ToList(),
                Throws.ArgumentException);
    }
}
