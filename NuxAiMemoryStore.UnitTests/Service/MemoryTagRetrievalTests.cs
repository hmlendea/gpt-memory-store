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
    public sealed class MemoryTagRetrievalTests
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
        public void GivenMemoryWithTag_WhenGettingByTag_ThenMemoryIsReturnedInFull()
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject("id-1", "profile", "private content");
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            NuxAiMemory result = BuildService().GetByTag("profile", 1, 50).Items.Single();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Id, Is.EqualTo(dataObject.Id));
                Assert.That(result.Content, Is.EqualTo(dataObject.Content));
                Assert.That(result.Tags, Is.EqualTo(["profile"]));
            }
        }

        [Test]
        public void GivenMemoryWithMultipleTags_WhenGettingByEachTag_ThenItMatchesBoth()
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject("id-1", "profile", "private content");
            dataObject.Tags.Add("preferences");
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(BuildService().GetByTag("profile", 1, 50).Items.Single().Id, Is.EqualTo("id-1"));
                Assert.That(BuildService().GetByTag("preferences", 1, 50).Items.Single().Id, Is.EqualTo("id-1"));
            }
        }

        [Test]
        public void GivenTagWithDifferentCase_WhenGettingByTag_ThenMatchingIsCaseInsensitive()
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject("id-1", "Profile", "private content");
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            Assert.That(BuildService().GetByTag(" PROFILE ", 1, 50).Items.Single().Id, Is.EqualTo("id-1"));
        }

        [Test]
        public void GivenTagWithSurroundingWhitespace_WhenGettingByTag_ThenItIsTrimmedAndMatched()
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject("id-1", "profile", "private content");
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            Assert.That(BuildService().GetByTag("  profile  ", 1, 50).TotalCount, Is.EqualTo(1));
        }

        [Test]
        public void GivenTagThatIsASubstringOfAnotherTag_WhenGettingByTag_ThenNoFalsePositiveOccurs()
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject("id-1", "workshop", "private content");
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            Assert.That(BuildService().GetByTag("work", 1, 50).Items, Is.Empty);
        }

        [Test]
        public void GivenUnknownTag_WhenGettingByTag_ThenEmptyPageWithZeroTotalsIsReturned()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([BuildDataObject("id-1", "profile", "private content")]);

            PagedResult<NuxAiMemory> result = BuildService().GetByTag("unknown", 1, 50);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items, Is.Empty);
                Assert.That(result.TotalCount, Is.Zero);
                Assert.That(result.TotalPages, Is.Zero);
                Assert.That(result.HasMore, Is.False);
            }
        }

        [Test]
        public void GivenInvalidTag_WhenGettingByTag_ThenArgumentExceptionIsThrown()
            => Assert.That(() => BuildService().GetByTag("invalid tag", 1, 50), Throws.ArgumentException);

        [Test]
        public void GivenManyTaggedMemories_WhenGettingSecondPage_ThenCorrectSliceAndTotalsAreReturned()
        {
            NuxAiMemoryDataObject first = BuildDataObject("id-1", "profile", "one");
            first.UpdatedTimestamp = "2012-09-05T10:33:00.0000000+00:00";
            NuxAiMemoryDataObject second = BuildDataObject("id-2", "profile", "two");
            second.UpdatedTimestamp = "2012-09-05T10:32:00.0000000+00:00";
            NuxAiMemoryDataObject third = BuildDataObject("id-3", "profile", "three");
            third.UpdatedTimestamp = "2012-09-05T10:31:00.0000000+00:00";
            repositoryMock.Setup(repository => repository.GetAll()).Returns([first, second, third]);

            PagedResult<NuxAiMemory> result = BuildService().GetByTag("profile", 2, 2);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items.Select(memory => memory.Id), Is.EqualTo(["id-3"]));
                Assert.That(result.TotalCount, Is.EqualTo(3));
                Assert.That(result.TotalPages, Is.EqualTo(2));
                Assert.That(result.HasMore, Is.False);
            }
        }

        [Test]
        public void GivenMemoriesTaggedInDifferentOrders_WhenGettingByTag_ThenCanonicalRevisionOrderingIsUsed()
        {
            NuxAiMemoryDataObject older = BuildDataObject("id-1", "profile", "older");
            NuxAiMemoryDataObject newer = BuildDataObject("id-2", "profile", "newer");
            newer.UpdatedTimestamp = "2012-09-05T10:31:00.0000000+00:00";
            repositoryMock.Setup(repository => repository.GetAll()).Returns([older, newer]);

            Assert.That(BuildService().GetByTag("profile", 1, 50).Items.Select(memory => memory.Id), Is.EqualTo(["id-2", "id-1"]));
        }

        [Test]
        public void GivenTaggedMemories_WhenGettingSummariesByTag_ThenOnlySummaryFieldsAreProjected()
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject("id-1", "profile", "private content");
            dataObject.Summary = "A concise summary";
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            NuxAiMemorySummary result = BuildService().GetSummariesByTag("profile", 1, 50).Items.Single();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(typeof(NuxAiMemorySummary).GetProperty("Content"), Is.Null);
                Assert.That(result.Summary, Is.EqualTo(dataObject.Summary));
                Assert.That(result.Tags, Is.EqualTo(["profile"]));
            }
        }

        [Test]
        public void GivenLegacyMemoriesWithoutTags_WhenGettingByTag_ThenTheyNeverMatch()
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject("id-1", "profile", "private content");
            dataObject.Tags = null!;
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            Assert.That(BuildService().GetByTag("profile", 1, 50).Items, Is.Empty);
        }

        [Test]
        public void GivenInvalidPagination_WhenGettingByTag_ThenArgumentOutOfRangeExceptionIsThrown()
            => Assert.That(() => BuildService().GetByTag("profile", 0, 50), Throws.TypeOf<ArgumentOutOfRangeException>());

        [Test]
        public void GivenTaggedMemories_WhenGettingByTag_ThenTagAndMatchCountAreLogged()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([BuildDataObject("id-1", "profile", "private content")]);

            BuildService().GetByTag("profile", 1, 50);

            loggerMock.Verify(
                logger => logger.Debug(
                    It.Is<Operation>(operation => operation.Name == nameof(NuxAiMemoryStoreOperation.GetMemoriesByTag)),
                    It.Is<OperationStatus>(status => status.Name == nameof(OperationStatus.Success)),
                    It.Is<IEnumerable<LogInfo>>(logInfos => logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.Tag) && logInfo.Value == "profile")),
                    It.Is<LogInfo[]>(logInfos => logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.TotalCount) && logInfo.Value == "1"))),
                Times.Once);
        }

        private MemoryService BuildService()
            => new(repositoryMock.Object, loggerMock.Object, new MemoryLimits());

        private static NuxAiMemoryDataObject BuildDataObject(
            string id,
            string tag,
            string content)
            => new()
            {
                Id = id,
                CreatedTimestamp = "2012-09-05T10:30:00.0000000+00:00",
                Content = content,
                Summary = "summary",
                Tags = [tag],
                Source = "example.com",
                Confidence = 0.95m
            };
    }
}
