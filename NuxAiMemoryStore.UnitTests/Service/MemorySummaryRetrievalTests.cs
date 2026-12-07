using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Moq;

using NuciDAL.Repositories;
using NuciLog.Core;
using NUnit.Framework;

using NuxAiMemoryStore.DataAccess.DataObjects;
using NuxAiMemoryStore.Service;
using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.UnitTests.Service
{
    [TestFixture]
    public sealed class MemorySummaryRetrievalTests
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
        public void GivenMemories_WhenGettingSummaries_ThenIdTimestampsAndSummaryMatch()
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject("id-1", "A concise summary", 2);
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            NuxAiMemorySummary result = BuildService().GetSummaries(1, 50).Items.Single();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Id, Is.EqualTo(dataObject.Id));
                Assert.That(result.Summary, Is.EqualTo(dataObject.Summary));
                Assert.That(result.Tags, Is.Empty);
                Assert.That(result.CreatedDateTime, Is.EqualTo(DateTimeOffset.Parse(dataObject.CreatedTimestamp, CultureInfo.InvariantCulture)));
                Assert.That(result.UpdatedDateTime, Is.EqualTo(DateTimeOffset.Parse(dataObject.UpdatedTimestamp, CultureInfo.InvariantCulture)));
            }
        }

        [Test]
        public void GivenMemories_WhenGettingSummaries_ThenSummaryModelsExposeNoContent()
            => Assert.That(typeof(NuxAiMemorySummary).GetProperty("Content"), Is.Null);

        [Test]
        public void GivenLegacyMemoryWithoutSummary_WhenGettingSummaries_ThenSummaryIsEmpty()
        {
            NuxAiMemoryDataObject dataObject = BuildDataObject("id-1", null!, 0);
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            Assert.That(BuildService().GetSummaries(1, 50).Items.Single().Summary, Is.Empty);
        }

        [Test]
        public void GivenEmptyRepository_WhenGettingSummaries_ThenEmptyPageAndZeroTotals()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([]);

            PagedResult<NuxAiMemorySummary> result = BuildService().GetSummaries(1, 50);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items, Is.Empty);
                Assert.That(result.TotalCount, Is.Zero);
                Assert.That(result.TotalPages, Is.Zero);
                Assert.That(result.HasMore, Is.False);
                Assert.That(result.NextPage, Is.Null);
            }
        }

        [Test]
        public void GivenManyMemories_WhenGettingFirstSummaryPage_ThenThePageStopsAtTheSummaryCharacterBudget()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
                Enumerable.Range(1, 5).Select(index => BuildDataObject($"id-{index}", new string('s', 80), index)));
            MemoryLimits limits = new() { MaxSummaryPageCharacters = 300, RecordMetadataReserveCharacters = 20 };

            PagedResult<NuxAiMemorySummary> result = BuildService(limits).GetSummaries(1, 50);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items.Count(), Is.EqualTo(3));
                Assert.That(result.TotalCount, Is.EqualTo(5));
                Assert.That(result.HasMore, Is.True);
                Assert.That(result.NextPage, Is.EqualTo(2));
            }
        }

        [Test]
        public void GivenManyMemories_WhenConcatenatingAllSummaryPages_ThenEverySummaryAppearsOnceInOrder()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
                Enumerable.Range(1, 5).Select(index => BuildDataObject($"id-{index}", $"summary-{index}", index)));
            MemoryLimits limits = new() { MaxSummaryPageCharacters = 100, RecordMetadataReserveCharacters = 10 };
            MemoryService service = BuildService(limits);
            List<string> actual = [];

            PagedResult<NuxAiMemorySummary> result = service.GetSummaries(1, 50);
            while (true)
            {
                actual.AddRange(result.Items.Select(summary => summary.Id));
                if (!result.HasMore)
                {
                    break;
                }

                result = service.GetSummaries(result.NextPage!.Value, 50);
            }

            Assert.That(actual, Is.EqualTo(["id-5", "id-4", "id-3", "id-2", "id-1"]));
            Assert.That(actual, Is.Unique);
        }

        [Test]
        public void GivenPageBeyondRange_WhenGettingSummaries_ThenEmptyItemsAndPreservedTotals()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([BuildDataObject("id-1", "summary", 1)]);

            PagedResult<NuxAiMemorySummary> result = BuildService().GetSummaries(5, 50);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items, Is.Empty);
                Assert.That(result.TotalCount, Is.EqualTo(1));
                Assert.That(result.TotalPages, Is.EqualTo(1));
                Assert.That(result.HasMore, Is.False);
            }
        }

        [TestCase(0, 50)]
        [TestCase(1, 0)]
        [TestCase(1, 201)]
        public void GivenInvalidPagination_WhenGettingSummaries_ThenArgumentOutOfRangeExceptionIsThrown(
            int page,
            int pageSize)
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([]);

            Assert.That(
                () => BuildService().GetSummaries(page, pageSize),
                Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        private MemoryService BuildService(MemoryLimits limits)
            => new(repositoryMock.Object, loggerMock.Object, limits);

        private MemoryService BuildService() => BuildService(new MemoryLimits());

        private static NuxAiMemoryDataObject BuildDataObject(
            string id,
            string summary,
            int minutesOffset)
            => new()
            {
                Id = id,
                CreatedTimestamp = "2012-09-05T10:30:00.0000000+00:00",
                UpdatedTimestamp = DateTimeOffset.Parse(
                    "2012-09-05T10:30:00.0000000+00:00",
                    CultureInfo.InvariantCulture).AddMinutes(minutesOffset).ToString("yyyy'-'MM'-'dd'T'HH':'mm':'ss'.'fffffffK"),
                Content = "private content",
                Summary = summary
            };
    }
}
