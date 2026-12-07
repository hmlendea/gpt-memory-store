using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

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
    public sealed class MemoryPaginationTests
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
        public void GivenEmptyRepository_WhenGettingFirstPage_ThenResultIsEmptyAndTotalsAreZero()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([]);

            PagedResult<NuxAiMemory> result = BuildService().Get(1, 50);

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
        public void GivenRecordsThatExceedTheCharacterBudgetBeforeTheCountCeiling_WhenGettingPageOne_ThenThePageStopsAtTheBudget()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
            [
                BuildDataObject("id-1", new string('c', 900), 3),
                BuildDataObject("id-2", new string('c', 900), 2),
                BuildDataObject("id-3", new string('c', 900), 1)
            ]);

            MemoryLimits limits = new()
            {
                MaxFullMemoryPageCharacters = 2100,
                RecordMetadataReserveCharacters = 100
            };

            PagedResult<NuxAiMemory> result = BuildService(limits).Get(1, limits.DefaultPageSize);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items.Count(), Is.EqualTo(2));
                Assert.That(result.TotalCount, Is.EqualTo(3));
                Assert.That(result.TotalPages, Is.EqualTo(2));
                Assert.That(result.HasMore, Is.True);
                Assert.That(result.NextPage, Is.EqualTo(2));
            }
        }

        [Test]
        public void GivenManyTinyRecords_WhenGettingPageOne_ThenThePageSizeCeilingApplies()
        {
            IEnumerable<NuxAiMemoryDataObject> dataObjects = Enumerable
                .Range(0, 60)
                .Select(index => BuildDataObject($"id-{index}", new string('c', 10), index));

            repositoryMock.Setup(repository => repository.GetAll()).Returns(dataObjects);

            MemoryLimits limits = new();
            PagedResult<NuxAiMemory> result = BuildService(limits).Get(1, limits.DefaultPageSize);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items.Count(), Is.EqualTo(50));
                Assert.That(result.TotalPages, Is.EqualTo(2));
                Assert.That(result.HasMore, Is.True);
            }
        }

        [Test]
        public void GivenDefaultBudgetAndFiftyMemories_WhenGettingEveryPage_ThenNoPageExceedsTheCharacterBudget()
        {
            IEnumerable<NuxAiMemoryDataObject> dataObjects = Enumerable
                .Range(0, 50)
                .Select(index => BuildDataObject($"id-{index}", new string('c', 1000), index));

            repositoryMock.Setup(repository => repository.GetAll()).Returns(dataObjects);

            MemoryLimits limits = new();
            MemoryService service = BuildService(limits);

            int totalPages = service.Get(1, limits.DefaultPageSize).TotalPages;
            Assert.That(totalPages, Is.GreaterThan(1));

            for (int page = 1; page <= totalPages; page++)
            {
                PagedResult<NuxAiMemory> result = service.Get(page, limits.DefaultPageSize);
                int estimatedCharacters = result.Items.Sum(
                    memory => memory.Content.Length + limits.RecordMetadataReserveCharacters);

                Assert.That(
                    estimatedCharacters,
                    Is.LessThanOrEqualTo(limits.MaxFullMemoryPageCharacters),
                    $"Page {page} exceeds the character budget.");
                Assert.That(result.Items.Count(), Is.LessThanOrEqualTo(limits.DefaultPageSize));
            }
        }

        [Test]
        public void GivenDefaultBudgetAndFiftyMemories_WhenConcatenatingAllPages_ThenEveryRecordAppearsExactlyOnceInOrder()
        {
            IEnumerable<NuxAiMemoryDataObject> dataObjects = Enumerable
                .Range(0, 50)
                .Select(index => BuildDataObject($"id-{index}", new string('c', 1000), index));

            repositoryMock.Setup(repository => repository.GetAll()).Returns(dataObjects);

            MemoryLimits limits = new();
            MemoryService service = BuildService(limits);

            List<string> expectedIdentifiers = service
                .Get()
                .OrderByDescending(memory => memory.UpdatedDateTime)
                .ThenByDescending(memory => memory.CreatedDateTime)
                .Select(memory => memory.Id)
                .ToList();

            List<string> actualIdentifiers = [];
            int page = 1;
            while (true)
            {
                PagedResult<NuxAiMemory> result = service.Get(page, limits.DefaultPageSize);
                actualIdentifiers.AddRange(result.Items.Select(memory => memory.Id));

                if (!result.HasMore)
                {
                    break;
                }

                page = result.NextPage!.Value;
            }

            Assert.That(actualIdentifiers, Is.EqualTo(expectedIdentifiers));
            Assert.That(actualIdentifiers, Is.Unique);
        }

        [Test]
        public void GivenMemoriesWithTiedTimestamps_WhenPaging_ThenOrderingIsStableAcrossPages()
        {
            IEnumerable<NuxAiMemoryDataObject> dataObjects = Enumerable
                .Range(0, 10)
                .Select(index => BuildDataObject($"id-{index}", new string('c', 1000), 0));

            repositoryMock.Setup(repository => repository.GetAll()).Returns(dataObjects);

            MemoryLimits limits = new() { DefaultPageSize = 3, MaxFullMemoryPageCharacters = 2100 };

            List<string> expectedIdentifiers = dataObjects
                .Select(dataObject => dataObject.Id)
                .ToList();

            List<string> actualIdentifiers = [];
            int page = 1;
            while (true)
            {
                PagedResult<NuxAiMemory> result = BuildService(limits).Get(page, limits.DefaultPageSize);
                actualIdentifiers.AddRange(result.Items.Select(memory => memory.Id));

                if (!result.HasMore)
                {
                    break;
                }

                page = result.NextPage!.Value;
            }

            Assert.That(actualIdentifiers, Is.EqualTo(expectedIdentifiers));
        }

        [Test]
        public void GivenPageBeyondLastPage_WhenGetting_ThenItemsAreEmptyAndTotalsArePreserved()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
            [
                BuildDataObject("id-1", new string('c', 1000), 2),
                BuildDataObject("id-2", new string('c', 1000), 1)
            ]);

            MemoryLimits limits = new() { MaxFullMemoryPageCharacters = 2100, RecordMetadataReserveCharacters = 100 };

            PagedResult<NuxAiMemory> result = BuildService(limits).Get(5, limits.DefaultPageSize);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items, Is.Empty);
                Assert.That(result.Page, Is.EqualTo(5));
                Assert.That(result.TotalCount, Is.EqualTo(2));
                Assert.That(result.TotalPages, Is.EqualTo(2));
                Assert.That(result.HasMore, Is.False);
                Assert.That(result.NextPage, Is.Null);
            }
        }

        [TestCase(0, 50)]
        [TestCase(1, 0)]
        public void GivenPageZeroOrPageSizeZero_WhenGetting_ThenArgumentOutOfRangeExceptionIsThrown(
            int page,
            int pageSize)
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([]);

            Assert.That(
                () => BuildService().Get(page, pageSize),
                Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void GivenPageSizeAboveTheConfiguredMaximum_WhenGetting_ThenArgumentOutOfRangeExceptionIsThrown()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([]);

            MemoryLimits limits = new() { MaxPageSize = 2 };

            Assert.That(
                () => BuildService(limits).Get(1, 3),
                Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void GivenCustomPageBudget_WhenGetting_ThenFewerRecordsAreReturnedPerPage()
        {
            IEnumerable<NuxAiMemoryDataObject> dataObjects = Enumerable
                .Range(0, 10)
                .Select(index => BuildDataObject($"id-{index}", new string('c', 50), index));

            repositoryMock.Setup(repository => repository.GetAll()).Returns(dataObjects);

            MemoryLimits limits = new()
            {
                MaxFullMemoryPageCharacters = 500,
                RecordMetadataReserveCharacters = 100
            };

            PagedResult<NuxAiMemory> customResult = BuildService(limits).Get(1, limits.DefaultPageSize);
            PagedResult<NuxAiMemory> defaultResult = BuildService().Get(1, 50);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(customResult.Items.Count(), Is.EqualTo(3));
                Assert.That(customResult.TotalPages, Is.EqualTo(4));
                Assert.That(customResult.Items.Count(), Is.LessThan(defaultResult.Items.Count()));
            }
        }

        [Test]
        public void GivenEveryPage_WhenEstimatingTheSerialisedPayload_ThenItStaysWithinMaxResponseCharacters()
        {
            IEnumerable<NuxAiMemoryDataObject> dataObjects = Enumerable
                .Range(0, 40)
                .Select(index => BuildDataObject($"id-{index}", new string('c', 800), index));

            repositoryMock.Setup(repository => repository.GetAll()).Returns(dataObjects);

            MemoryLimits limits = new();
            MemoryService service = BuildService(limits);

            int totalPages = service.Get(1, limits.DefaultPageSize).TotalPages;

            for (int page = 1; page <= totalPages; page++)
            {
                PagedResult<NuxAiMemory> result = service.Get(page, limits.DefaultPageSize);
                string serialisedPage = JsonSerializer.Serialize(result.Items);

                Assert.That(
                    serialisedPage.Length,
                    Is.LessThanOrEqualTo(limits.MaxResponseCharacters),
                    $"Page {page} serialises above the maximum response size.");
            }
        }

        [Test]
        public void GivenMemories_WhenGettingAPage_ThenPageAndPageSizeAreEchoed()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
            [
                BuildDataObject("id-1", "content", 1)
            ]);

            PagedResult<NuxAiMemory> result = BuildService().Get(1, 25);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Page, Is.EqualTo(1));
                Assert.That(result.PageSize, Is.EqualTo(25));
            }
        }

        [Test]
        public void GivenMemories_WhenGettingAPage_ThenMetadataIsLoggedWithoutContentValues()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
            [
                BuildDataObject("id-1", new string('c', 1000), 2),
                BuildDataObject("id-2", new string('c', 1000), 1)
            ]);

            PagedResult<NuxAiMemory> result = BuildService().Get(1, 50);

            loggerMock.Verify(
                logger => logger.Info(
                    It.Is<Operation>(operation => operation.Name == nameof(NuxAiMemoryStoreOperation.GetMemories)),
                    It.Is<OperationStatus>(status => status.Name == nameof(OperationStatus.Started)),
                    It.Is<IEnumerable<LogInfo>>(logInfos =>
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.Page) &&
                            logInfo.Value == "1") &&
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.PageSize) &&
                            logInfo.Value == "50")),
                    It.Is<LogInfo[]>(logInfos => logInfos.Any(
                        logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.MaxFullMemoryPageCharacters)))), 
                Times.Once);

            loggerMock.Verify(
                logger => logger.Debug(
                    It.Is<Operation>(operation => operation.Name == nameof(NuxAiMemoryStoreOperation.GetMemories)),
                    It.Is<OperationStatus>(status => status.Name == nameof(OperationStatus.Success)),
                    It.IsAny<IEnumerable<LogInfo>>(),
                    It.Is<LogInfo[]>(logInfos =>
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.TotalCount) &&
                            logInfo.Value == result.TotalCount.ToString(CultureInfo.InvariantCulture)) &&
                        logInfos.All(logInfo => !logInfo.Value!.Contains('c')))),
                Times.Once);
        }

        private MemoryService BuildService(MemoryLimits limits)
            => new(repositoryMock.Object, loggerMock.Object, limits);

        private MemoryService BuildService() => BuildService(new MemoryLimits());

        private static NuxAiMemoryDataObject BuildDataObject(
            string id,
            string content,
            int minutesOffset)
            => new()
            {
                Id = id,
                CreatedTimestamp = DateTimeOffset.Parse(
                    "2012-09-05T10:30:00.0000000+00:00",
                    CultureInfo.InvariantCulture).ToUniversalTime().ToString(DateTimeFormat),
                UpdatedTimestamp = DateTimeOffset.Parse(
                    "2012-09-05T10:30:00.0000000+00:00",
                    CultureInfo.InvariantCulture).AddMinutes(minutesOffset).ToUniversalTime().ToString(DateTimeFormat),
                Content = content,
                Source = "nucilandia.ro",
                Confidence = 0.95m
            };

        private static string DateTimeFormat => "yyyy'-'MM'-'dd'T'HH':'mm':'ss'.'fffffffK";
    }
}
