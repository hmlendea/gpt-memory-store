using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Moq;

using NuciDAL.Repositories;
using NuciLog.Core;
using NUnit.Framework;

using NuxAiMemoryStore.DataAccess.DataObjects;
using NuxAiMemoryStore.Logging;
using NuxAiMemoryStore.Service;
using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.UnitTests.Service
{
    [TestFixture]
    public sealed class MemorySearchTests
    {
        private Mock<IFileRepository<NuxAiMemoryDataObject>> repositoryMock = new();
        private Mock<ILogger> loggerMock = new();

        [SetUp]
        public void SetUp()
        {
            repositoryMock = new();
            loggerMock = new();
        }

        [Test]
        public void GivenPatternMatchingContent_WhenSearching_ThenMemoryIsReturned()
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject(
                "id-1",
                "Solaire of Astora likes the sun",
                "sun preference",
                ["profile"],
                1);
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            NuxAiMemory result = BuildService().Search("likes the sun", 1, 50).Items.Single();

            Assert.That(result.Id, Is.EqualTo("id-1"));
        }

        [Test]
        public void GivenPatternMatchingSummaryOnly_WhenSearching_ThenMemoryIsReturned()
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject(
                "id-1",
                "private content",
                "concise responses preferred",
                [],
                1);
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            Assert.That(BuildService().Search("concise responses", 1, 50).Items.Single().Id, Is.EqualTo("id-1"));
        }

        [Test]
        public void GivenPatternMatchingTagOnly_WhenSearching_ThenMemoryIsReturned()
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject(
                "id-1",
                "private content",
                "private summary",
                ["profile"],
                1);
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            Assert.That(BuildService().Search("profil", 1, 50).Items.Single().Id, Is.EqualTo("id-1"));
        }

        [Test]
        public void GivenLowercasePattern_WhenSearchingUpperAndLowercaseValues_ThenMatchingIsCaseInsensitive()
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject(
                "id-1",
                "Solaire of Astora",
                "Sun Preference",
                ["ProFile"],
                1);
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);
            MemoryService service = BuildService();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(service.Search("solaire", 1, 50).TotalCount, Is.EqualTo(1));
                Assert.That(service.Search("SUN PREFERENCE", 1, 50).TotalCount, Is.EqualTo(1));
                Assert.That(service.Search("profile", 1, 50).TotalCount, Is.EqualTo(1));
            }
        }

        [TestCase("^Solaire", "Solaire of Astora")]
        [TestCase("\\d{4}", "Established in 1990")]
        [TestCase("a|b", "a value")]
        public void GivenRegexMetacharacters_WhenSearching_ThenRegexSemanticsApply(
            string pattern,
            string content)
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject("id-1", content, string.Empty, [], 1);
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            Assert.That(BuildService().Search(pattern, 1, 50).TotalCount, Is.EqualTo(1));
        }

        [Test]
        public void GivenNoMatch_WhenSearching_ThenEmptyPageWithZeroTotalsIsReturned()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
            [
                BuildDataObject("id-1", "private content", "private summary", ["profile"], 1)
            ]);

            PagedResult<NuxAiMemory> result = BuildService().Search("unmatched", 1, 50);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items, Is.Empty);
                Assert.That(result.TotalCount, Is.Zero);
                Assert.That(result.TotalPages, Is.Zero);
                Assert.That(result.HasMore, Is.False);
            }
        }

        [Test]
        public void GivenPatternMatchingContentOnly_WhenSearchingSummaries_ThenMemoryIsExcluded()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
            [
                BuildDataObject("id-1", "Solaire of Astora", "sun preference", ["profile"], 1)
            ]);

            PagedResult<NuxAiMemorySummary> result = BuildService().SearchSummaries("Solaire", 1, 50);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items, Is.Empty);
                Assert.That(result.TotalCount, Is.Zero);
            }
        }

        [Test]
        public void GivenPatternMatchingSummary_WhenSearchingSummaries_ThenMemoryIsReturned()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
            [
                BuildDataObject("id-1", "private content", "sun preference", ["profile"], 1)
            ]);

            NuxAiMemorySummary result = BuildService().SearchSummaries("sun", 1, 50).Items.Single();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Id, Is.EqualTo("id-1"));
                Assert.That(result.Summary, Is.EqualTo("sun preference"));
                Assert.That(typeof(NuxAiMemorySummary).GetProperty("Content"), Is.Null);
            }
        }

        [Test]
        public void GivenPatternMatchingTag_WhenSearchingSummaries_ThenMemoryIsReturned()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
            [
                BuildDataObject("id-1", "private content", "private summary", ["profile"], 1)
            ]);

            Assert.That(BuildService().SearchSummaries("profile", 1, 50).Items.Single().Id, Is.EqualTo("id-1"));
        }

        [Test]
        public void GivenInvalidRegex_WhenSearching_ThenArgumentExceptionIsThrown()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([]);

            Assert.That(() => BuildService().Search("(unclosed", 1, 50), Throws.ArgumentException);
        }

        [Test]
        public void GivenPatternAtTheConfiguredMaximumLength_WhenSearching_ThenAccepted()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([]);

            PagedResult<NuxAiMemory> result = BuildService().Search(new string('a', 256), 1, 50);

            Assert.That(result.Items, Is.Empty);
        }

        [Test]
        public void GivenPatternAboveTheConfiguredMaximumLength_WhenSearching_ThenRejected()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([]);

            Assert.That(() => BuildService().Search(new string('a', 257), 1, 50), Throws.ArgumentException);
        }

        [Test]
        public void GivenPatternAboveACustomMaximumLength_WhenSearching_ThenRejected()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([]);
            MemoryLimits limits = new() { MaxSearchPatternLength = 8 };

            Assert.That(() => BuildService(limits).Search(new string('a', 9), 1, 50), Throws.ArgumentException);
        }

        [TestCase("")]
        [TestCase("   ")]
        public void GivenEmptyOrWhitespacePattern_WhenSearching_ThenArgumentExceptionIsThrown(string pattern)
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([]);

            Assert.That(() => BuildService().Search(pattern, 1, 50), Throws.ArgumentException);
        }

        [Test]
        public void GivenCatastrophicBacktrackingPattern_WhenSearching_ThenMatchTimeoutIsEnforced()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
            [
                BuildDataObject("id-1", new string('a', 40) + "b", string.Empty, [], 1)
            ]);

            Assert.That(() => BuildService().Search("^(a+)+$", 1, 50), Throws.ArgumentException);
        }

        [Test]
        public void GivenCustomSearchTimeout_WhenSearchingACatastrophicPattern_ThenTheConfiguredTimeoutIsApplied()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
            [
                BuildDataObject("id-1", new string('a', 30) + "b", string.Empty, [], 1)
            ]);
            MemoryLimits limits = new() { SearchTimeoutMilliseconds = 1 };

            Assert.That(() => BuildService(limits).Search("^(a+)+$", 1, 50), Throws.ArgumentException);
        }

        [Test]
        public void GivenMatchesAcrossManyRecords_WhenSearchingSecondPage_ThenOrderingAndTotalsAreCorrect()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
            [
                BuildDataObject("id-1", "profile one", string.Empty, [], 3),
                BuildDataObject("id-2", "profile two", string.Empty, [], 2),
                BuildDataObject("id-3", "profile three", string.Empty, [], 1)
            ]);

            PagedResult<NuxAiMemory> result = BuildService().Search("profile", 2, 2);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items.Select(memory => memory.Id), Is.EqualTo(["id-3"]));
                Assert.That(result.TotalCount, Is.EqualTo(3));
                Assert.That(result.TotalPages, Is.EqualTo(2));
                Assert.That(result.HasMore, Is.False);
            }
        }

        [Test]
        public void GivenLegacyEmptySummary_WhenSearchingSummariesForNonEmptyPattern_ThenItDoesNotMatch()
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject("id-1", "private content", string.Empty, [], 1);
            dataObject.Summary = null!;
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            Assert.That(BuildService().SearchSummaries("concise", 1, 50).Items, Is.Empty);
        }

        [Test]
        public void GivenMatchingMemories_WhenSearching_ThenPatternLengthAndCountsAreLoggedWithoutContent()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
            [
                BuildDataObject("id-1", "concise answers", string.Empty, [], 1)
            ]);

            BuildService().Search("concise", 1, 50);

            loggerMock.Verify(
                logger => logger.Info(
                    It.Is<Operation>(operation => operation.Name == nameof(NuxAiMemoryStoreOperation.SearchMemories)),
                    It.Is<OperationStatus>(status => status.Name == nameof(OperationStatus.Started)),
                    It.Is<IEnumerable<LogInfo>>(logInfos =>
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.PatternLength) &&
                            logInfo.Value == "7") &&
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.Page) &&
                            logInfo.Value == "1"))),
                Times.Once);

            loggerMock.Verify(
                logger => logger.Debug(
                    It.Is<Operation>(operation => operation.Name == nameof(NuxAiMemoryStoreOperation.SearchMemories)),
                    It.Is<OperationStatus>(status => status.Name == nameof(OperationStatus.Success)),
                    It.IsAny<IEnumerable<LogInfo>>(),
                    It.Is<LogInfo[]>(logInfos =>
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.TotalCount) &&
                            logInfo.Value == "1") &&
                        logInfos.All(logInfo => !logInfo.Value!.Contains("concise", StringComparison.Ordinal)))),
                Times.Once);
        }

        private MemoryService BuildService(MemoryLimits limits)
            => new(repositoryMock.Object, loggerMock.Object, limits);

        private MemoryService BuildService() => BuildService(new MemoryLimits());

        private static NuxAiMemoryDataObject BuildDataObject(
            string id,
            string content,
            string summary,
            IEnumerable<string> tags,
            int minutesOffset)
            => new()
            {
                Id = id,
                CreatedTimestamp = Timestamp(minutesOffset),
                UpdatedTimestamp = Timestamp(minutesOffset),
                Content = content,
                Summary = summary,
                Tags = tags.ToList(),
                Source = "example.com",
                Confidence = 0.95m
            };

        private static string Timestamp(int minutesOffset)
            => DateTimeOffset.Parse(
                "2012-09-05T10:30:00.0000000+00:00",
                CultureInfo.InvariantCulture).AddMinutes(minutesOffset).ToUniversalTime().ToString(DateTimeFormat);

        private static string DateTimeFormat => "yyyy'-'MM'-'dd'T'HH':'mm':'ss'.'fffffffK";
    }
}