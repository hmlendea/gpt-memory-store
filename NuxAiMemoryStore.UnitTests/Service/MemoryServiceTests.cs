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
    public sealed class MemoryServiceTests
    {
        private Mock<IFileRepository<NuxAiMemoryDataObject>> repositoryMock = new();
        private Mock<ILogger> loggerMock = new();
        private MemoryService service;

        public MemoryServiceTests()
        {
            service = new(repositoryMock.Object, loggerMock.Object, new MemoryLimits());
        }

        [SetUp]
        public void SetUp()
        {
            repositoryMock = new();
            loggerMock = new();
            service = new(repositoryMock.Object, loggerMock.Object, new MemoryLimits());
        }

        [Test]
        public void GivenValidMemory_WhenCreating_ThenRepositoryAddIsCalledWithCorrectData()
        {
            NuxAiMemory memory = BuildTestMemory();
            memory.Tags = ["Project"];

            service.Create(memory);

            repositoryMock.Verify(
                repository => repository.Add(It.Is<NuxAiMemoryDataObject>(dataObject =>
                    Equals(dataObject.Id, memory.Id) &&
                    Equals(dataObject.Content, memory.Content) &&
                    Equals(dataObject.Summary, string.Empty) &&
                    dataObject.Tags.Count == 1 &&
                    dataObject.Tags[0] == "project" &&
                    Equals(dataObject.Source, memory.Source) &&
                    Equals(dataObject.Confidence, memory.Confidence) &&
                    Equals(dataObject.CreatedTimestamp, "2012-09-05T10:30:00.0000000+00:00") &&
                    Equals(dataObject.UpdatedTimestamp, null))),
                Times.Once);
        }

        [Test]
        public void GivenMemoryWithoutSummary_WhenCreating_ThenDataObjectSummaryIsEmpty()
        {
            service.Create(BuildTestMemory());

            repositoryMock.Verify(
                repository => repository.Add(It.Is<NuxAiMemoryDataObject>(dataObject =>
                    Equals(dataObject.Summary, string.Empty))),
                Times.Once);
        }

        [Test]
        public void GivenMemoryWithSummary_WhenMappingToDataObject_ThenSummaryRoundTrips()
        {
            NuxAiMemory memory = BuildTestMemory();
            memory.Summary = "Likes the sun";

            service.Create(memory);

            repositoryMock.Verify(
                repository => repository.Add(It.Is<NuxAiMemoryDataObject>(dataObject =>
                    Equals(dataObject.Summary, memory.Summary))),
                Times.Once);

            NuxAiMemoryDataObject persistedDataObject = BuildTestDataObject();
            persistedDataObject.Summary = memory.Summary;
            repositoryMock.Setup(repository => repository.Get(persistedDataObject.Id)).Returns(persistedDataObject);

            Assert.That(service.Get(persistedDataObject.Id).Summary, Is.EqualTo(memory.Summary));
        }

        [Test]
        public void GivenLegacyDataObjectWithoutSummary_WhenMappingToServiceModel_ThenSummaryIsEmpty()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            dataObject.Summary = null!;
            repositoryMock.Setup(repository => repository.Get(dataObject.Id)).Returns(dataObject);

            NuxAiMemory result = service.Get(dataObject.Id);

            Assert.That(result.Summary, Is.Empty);
        }

        [Test]
        public void GivenLegacyDataObjectWithoutTags_WhenMappingToServiceModel_ThenTagsAreEmpty()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            dataObject.Tags = null!;
            repositoryMock.Setup(repository => repository.Get(dataObject.Id)).Returns(dataObject);

            NuxAiMemory result = service.Get(dataObject.Id);

            Assert.That(result.Tags, Is.Empty);
        }

        [Test]
        public void GivenNullTags_WhenCreating_ThenDataObjectTagsAreEmpty()
        {
            NuxAiMemory memory = BuildTestMemory();
            memory.Tags = null!;

            service.Create(memory);

            repositoryMock.Verify(
                repository => repository.Add(It.Is<NuxAiMemoryDataObject>(dataObject => dataObject.Tags.Count == 0)),
                Times.Once);
        }

        [Test]
        public void GivenValidMemory_WhenCreating_ThenRepositorySaveChangesIsCalled()
        {
            service.Create(BuildTestMemory());

            repositoryMock.Verify(repository => repository.SaveChanges(), Times.Once);
        }

        [Test]
        public void GivenValidMemory_WhenCreating_ThenCreatedTimestampIsSetInDataObject()
        {
            NuxAiMemory memory = BuildTestMemory();

            service.Create(memory);

            repositoryMock.Verify(
                repository => repository.Add(It.Is<NuxAiMemoryDataObject>(dataObject =>
                    Equals(dataObject.CreatedTimestamp, "2012-09-05T10:30:00.0000000+00:00"))),
                Times.Once);
        }

        [Test]
        public void GivenRepositoryThrowsOnAdd_WhenCreating_ThenExceptionIsRethrown()
        {
            repositoryMock
                .Setup(repository => repository.Add(It.IsAny<NuxAiMemoryDataObject>()))
                .Throws<InvalidOperationException>();

            Assert.That(
                () => service.Create(BuildTestMemory()),
                Throws.TypeOf<InvalidOperationException>());
            repositoryMock.Verify(repository => repository.SaveChanges(), Times.Never);
        }

        [Test]
        public void GivenRepositoryThrowsOnSaveChanges_WhenCreating_ThenExceptionIsRethrown()
        {
            repositoryMock
                .Setup(repository => repository.SaveChanges())
                .Throws<InvalidOperationException>();

            Assert.That(
                () => service.Create(BuildTestMemory()),
                Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void GivenMemoryExists_WhenGettingById_ThenIdIsMappedCorrectly()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            repositoryMock.Setup(repository => repository.Get(dataObject.Id)).Returns(dataObject);

            NuxAiMemory result = service.Get(dataObject.Id);

            Assert.That(result.Id, Is.EqualTo(dataObject.Id));
        }

        [Test]
        public void GivenMemoryExists_WhenGettingById_ThenContentIsMappedCorrectly()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            repositoryMock.Setup(repository => repository.Get(dataObject.Id)).Returns(dataObject);

            NuxAiMemory result = service.Get(dataObject.Id);

            Assert.That(result.Content, Is.EqualTo(dataObject.Content));
        }

        [Test]
        public void GivenMemoryExists_WhenGettingById_ThenSourceIsMappedCorrectly()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            repositoryMock.Setup(repository => repository.Get(dataObject.Id)).Returns(dataObject);

            NuxAiMemory result = service.Get(dataObject.Id);

            Assert.That(result.Source, Is.EqualTo(dataObject.Source));
        }

        [Test]
        public void GivenMemoryExists_WhenGettingById_ThenConfidenceIsMappedCorrectly()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            repositoryMock.Setup(repository => repository.Get(dataObject.Id)).Returns(dataObject);

            NuxAiMemory result = service.Get(dataObject.Id);

            Assert.That(result.Confidence, Is.EqualTo(dataObject.Confidence));
        }

        [Test]
        public void GivenMemoryExists_WhenGettingById_ThenCreatedDateTimeIsMappedCorrectly()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            repositoryMock.Setup(repository => repository.Get(dataObject.Id)).Returns(dataObject);

            NuxAiMemory result = service.Get(dataObject.Id);

            DateTimeOffset expectedCreatedDateTime = DateTimeOffset.Parse(
                dataObject.CreatedTimestamp,
                CultureInfo.InvariantCulture);
            Assert.That(result.CreatedDateTime, Is.EqualTo(expectedCreatedDateTime));
        }

        [Test]
        public void GivenMemoryWithNullUpdatedTimestamp_WhenGettingById_ThenUpdatedDateTimeIsNull()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            repositoryMock.Setup(repository => repository.Get(dataObject.Id)).Returns(dataObject);

            NuxAiMemory result = service.Get(dataObject.Id);

            Assert.That(result.UpdatedDateTime, Is.Null);
        }

        [Test]
        public void GivenMemoryWithUpdatedTimestamp_WhenGettingById_ThenUpdatedDateTimeIsMappedCorrectly()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            dataObject.UpdatedTimestamp = "2012-09-05T12:00:00.0000000+00:00";
            repositoryMock.Setup(repository => repository.Get(dataObject.Id)).Returns(dataObject);

            NuxAiMemory result = service.Get(dataObject.Id);

            DateTimeOffset expectedUpdatedDateTime = DateTimeOffset.Parse(
                dataObject.UpdatedTimestamp,
                CultureInfo.InvariantCulture);
            Assert.That(result.UpdatedDateTime, Is.EqualTo(expectedUpdatedDateTime));
        }

        [Test]
        public void GivenRepositoryThrowsOnGet_WhenGettingById_ThenExceptionIsRethrown()
        {
            repositoryMock
                .Setup(repository => repository.Get(It.IsAny<string>()))
                .Throws<KeyNotFoundException>();

            Assert.That(
                () => service.Get("non-existent-id"),
                Throws.TypeOf<KeyNotFoundException>());
        }

        [Test]
        public void GivenKnownIdentifiers_WhenGettingByIds_ThenMemoriesAreReturnedInRequestOrder()
        {
            NuxAiMemoryDataObject first = BuildTestDataObject("id-613", "Ilarion Pintilie content");
            NuxAiMemoryDataObject second = BuildTestDataObject("id-873", "Vasile Ciupitu content");
            repositoryMock.Setup(repository => repository.Get(first.Id)).Returns(first);
            repositoryMock.Setup(repository => repository.Get(second.Id)).Returns(second);

            MemoryBatchResult result = service.Get([second.Id, first.Id]);

            Assert.That(result.Memories.Select(memory => memory.Id), Is.EqualTo([second.Id, first.Id]));
            Assert.That(result.MissingIds, Is.Empty);
            Assert.That(result.OmittedIds, Is.Empty);
        }

        [Test]
        public void GivenDuplicateIdentifiers_WhenGettingByIds_ThenResultContainsEachMemoryOnce()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            repositoryMock.Setup(repository => repository.Get(dataObject.Id)).Returns(dataObject);

            MemoryBatchResult result = service.Get([dataObject.Id, dataObject.Id]);

            Assert.That(result.Memories.Select(memory => memory.Id), Is.EqualTo([dataObject.Id]));
            repositoryMock.Verify(repository => repository.Get(dataObject.Id), Times.Once);
        }

        [Test]
        public void GivenDuplicateIdentifiersWithDifferentCase_WhenGettingByIds_ThenTheyAreTreatedAsOne()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject("test-memory-id", "Test memory content");
            repositoryMock.Setup(repository => repository.Get(dataObject.Id)).Returns(dataObject);

            MemoryBatchResult result = service.Get([" test-memory-id ", "TEST-MEMORY-ID"]);

            Assert.That(result.Memories.Select(memory => memory.Id), Is.EqualTo([dataObject.Id]));
            repositoryMock.Verify(repository => repository.Get("test-memory-id"), Times.Once);
        }

        [Test]
        public void GivenUnknownIdentifiers_WhenGettingByIds_ThenTheyAreReportedInMissingIdsInRequestOrder()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject("id-613", "Ilarion Pintilie content");
            repositoryMock.Setup(repository => repository.Get(dataObject.Id)).Returns(dataObject);
            repositoryMock.Setup(repository => repository.Get("id-unknown-a")).Throws<KeyNotFoundException>();
            repositoryMock.Setup(repository => repository.Get("id-unknown-b")).Throws<KeyNotFoundException>();

            MemoryBatchResult result = service.Get(["id-unknown-a", dataObject.Id, "id-unknown-b"]);

            Assert.That(result.MissingIds, Is.EqualTo(["id-unknown-a", "id-unknown-b"]));
            Assert.That(result.Memories.Select(memory => memory.Id), Is.EqualTo([dataObject.Id]));
        }

        [Test]
        public void GivenMixedKnownAndUnknownIdentifiers_WhenGettingByIds_ThenBothCollectionsAreCorrect()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject("id-613", "Ilarion Pintilie content");
            repositoryMock.Setup(repository => repository.Get(dataObject.Id)).Returns(dataObject);
            repositoryMock.Setup(repository => repository.Get("id-unknown")).Throws<KeyNotFoundException>();

            MemoryBatchResult result = service.Get([dataObject.Id, "id-unknown"]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Memories.Select(memory => memory.Id), Is.EqualTo([dataObject.Id]));
                Assert.That(result.MissingIds, Is.EqualTo(["id-unknown"]));
                Assert.That(result.OmittedIds, Is.Empty);
            }
        }

        [Test]
        public void GivenEmptyIdentifierCollection_WhenGettingByIds_ThenArgumentExceptionIsThrown()
        {
            Assert.That(() => service.Get([]), Throws.ArgumentException);
            repositoryMock.Verify(repository => repository.Get(It.IsAny<string>()), Times.Never);
        }

        [Test]
        public void GivenBlankIdentifier_WhenGettingByIds_ThenArgumentExceptionIsThrown()
        {
            Assert.That(() => service.Get(["  "]), Throws.ArgumentException);
            repositoryMock.Verify(repository => repository.Get(It.IsAny<string>()), Times.Never);
        }

        [Test]
        public void GivenIdentifiersAboveTheConfiguredMaximum_WhenGettingByIds_ThenArgumentExceptionIsThrown()
        {
            string[] ids = Enumerable.Range(0, 101).Select(index => $"id-{index}").ToArray();

            Assert.That(() => service.Get(ids), Throws.ArgumentException);
            repositoryMock.Verify(repository => repository.Get(It.IsAny<string>()), Times.Never);
        }

        [Test]
        public void GivenCustomMaximum_WhenGettingByIdsWithTooManyIdentifiers_ThenArgumentExceptionIsThrown()
        {
            service = new(repositoryMock.Object, loggerMock.Object, new MemoryLimits { MaxBatchIdentifiers = 2 });

            Assert.That(() => service.Get(["id-1", "id-2", "id-3"]), Throws.ArgumentException);
            repositoryMock.Verify(repository => repository.Get(It.IsAny<string>()), Times.Never);
        }

        [Test]
        public void GivenKnownIdentifiersWhoseRecordsExceedTheResponseBudget_WhenGettingByIds_ThenOnlyTheRecordsThatFitAreReturnedAndTheRestAreOmitted()
        {
            NuxAiMemoryDataObject first = BuildTestDataObject("id-1", new string('c', 90));
            NuxAiMemoryDataObject second = BuildTestDataObject("id-2", new string('c', 90));
            repositoryMock.Setup(repository => repository.Get(first.Id)).Returns(first);
            repositoryMock.Setup(repository => repository.Get(second.Id)).Returns(second);
            service = new(
                repositoryMock.Object,
                loggerMock.Object,
                new MemoryLimits { MaxResponseCharacters = 200, RecordMetadataReserveCharacters = 100 });

            MemoryBatchResult result = service.Get([first.Id, second.Id]);

            Assert.That(result.Memories.Select(memory => memory.Id), Is.EqualTo([first.Id]));
            Assert.That(result.OmittedIds, Is.EqualTo([second.Id]));
            Assert.That(result.MissingIds, Is.Empty);
        }

        [Test]
        public void GivenRepositoryFailure_WhenGettingByIds_ThenExceptionIsLoggedAndPropagated()
        {
            InvalidOperationException failure = new("repository failure");
            repositoryMock.Setup(repository => repository.Get("id-613")).Throws(failure);

            bool wasThrown = false;
            try
            {
                service.Get(["id-613"]);
            }
            catch (InvalidOperationException exception)
            {
                wasThrown = true;
                Assert.That(exception, Is.SameAs(failure));
            }

            Assert.That(wasThrown, Is.True);
            loggerMock.Verify(
                logger => logger.Error(
                    It.Is<Operation>(operation => operation.Name == nameof(NuxAiMemoryStoreOperation.GetMemoriesByIds)),
                    It.Is<OperationStatus>(status => status.Name == nameof(OperationStatus.Failure)),
                    It.IsAny<LogInfo[]>()),
                Times.Once);
        }

        [Test]
        public void GivenBatchResult_WhenGettingByIds_ThenCountsAreLoggedWithoutIdentifiers()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject("id-613", "Ilarion Pintilie content");
            repositoryMock.Setup(repository => repository.Get(dataObject.Id)).Returns(dataObject);
            repositoryMock.Setup(repository => repository.Get("id-unknown")).Throws<KeyNotFoundException>();

            service.Get([dataObject.Id, "id-unknown"]);

            loggerMock.Verify(
                logger => logger.Debug(
                    It.Is<Operation>(operation => operation.Name == nameof(NuxAiMemoryStoreOperation.GetMemoriesByIds)),
                    It.Is<OperationStatus>(status => status.Name == nameof(OperationStatus.Success)),
                    It.Is<LogInfo[]>(logInfos =>
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.RequestedCount) && logInfo.Value == "2") &&
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.FoundCount) && logInfo.Value == "1") &&
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.MissingCount) && logInfo.Value == "1") &&
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.OmittedCount) && logInfo.Value == "0") &&
                        logInfos.All(logInfo => logInfo.Value != dataObject.Id && logInfo.Value != "id-unknown"))),
                Times.Once);
        }

        [Test]
        public void GivenThreeMemoriesExist_WhenGettingAll_ThenThreeMemoriesAreReturned()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns(
            [
                BuildTestDataObject("id-613", "Ilarion Pintilie content"),
                BuildTestDataObject("id-873", "Vasile Ciupitu content"),
                BuildTestDataObject("id-1", "Solaire of Astora content")
            ]);

            IEnumerable<NuxAiMemory> result = service.Get();

            string[] expectedIdentifiers = ["id-613", "id-873", "id-1"];
            Assert.That(
                result.Select(memory => memory.Id),
                Is.EqualTo(expectedIdentifiers));
        }

        [Test]
        public void GivenMemoriesExist_WhenGettingAll_ThenEachMemoryDataIsMappedCorrectly()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            NuxAiMemory result = service.Get().Single();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Id, Is.EqualTo(dataObject.Id));
                Assert.That(result.Content, Is.EqualTo(dataObject.Content));
                Assert.That(result.Summary, Is.EqualTo(string.Empty));
                Assert.That(result.Tags, Is.Empty);
                Assert.That(result.Source, Is.EqualTo(dataObject.Source));
                Assert.That(result.Confidence, Is.EqualTo(dataObject.Confidence));
                Assert.That(
                    result.CreatedDateTime,
                    Is.EqualTo(DateTimeOffset.Parse(dataObject.CreatedTimestamp, CultureInfo.InvariantCulture)));
                Assert.That(result.UpdatedDateTime, Is.Null);
            }
        }

        [Test]
        public void GivenNoMemoriesExist_WhenGettingAll_ThenEmptyCollectionIsReturned()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([]);

            IEnumerable<NuxAiMemory> result = service.Get();

            Assert.That(result, Is.Empty);
        }

        [Test]
        public void GivenUnpagedGet_WhenCalled_ThenItStillReturnsEveryMemory()
        {
            IEnumerable<NuxAiMemoryDataObject> dataObjects = Enumerable
                .Range(0, 50)
                .Select(index => BuildTestDataObject($"id-{index}", new string('c', 1000)));

            repositoryMock.Setup(repository => repository.GetAll()).Returns(dataObjects);
            service = new(
                repositoryMock.Object,
                loggerMock.Object,
                new MemoryLimits { MaxFullMemoryPageCharacters = 100 });

            IEnumerable<NuxAiMemory> result = service.Get();

            Assert.That(result.Count(), Is.EqualTo(50));
        }

        [Test]
        public void GivenUnpagedGet_WhenCalled_ThenRepositoryFailureIsRethrown()
        {
            repositoryMock
                .Setup(repository => repository.GetAll())
                .Throws<InvalidOperationException>();

            Assert.That(
                () => service.Get(1, 50),
                Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void GivenRepositoryThrowsOnGetAll_WhenGettingAll_ThenExceptionIsRethrown()
        {
            repositoryMock
                .Setup(repository => repository.GetAll())
                .Throws<InvalidOperationException>();

            Assert.That(
                () => service.Get(),
                Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void GivenValidMemory_WhenUpdating_ThenRepositoryUpdateIsCalledWithCorrectData()
        {
            NuxAiMemoryDataObject existingDataObject = BuildTestDataObject();
            repositoryMock.Setup(repository => repository.Get(existingDataObject.Id)).Returns(existingDataObject);

            NuxAiMemory updatedMemory = new()
            {
                Id = existingDataObject.Id,
                Content = "Updated content by Vasile Ciupitu",
                Source = "nucilandia.ro",
                Confidence = 0.9m,
                UpdatedDateTime = BuildTestMemory().CreatedDateTime.AddHours(4)
            };

            service.Update(updatedMemory);

            repositoryMock.Verify(
                repository => repository.Update(It.Is<NuxAiMemoryDataObject>(dataObject =>
                    Equals(dataObject.Id, updatedMemory.Id) &&
                    Equals(dataObject.Content, updatedMemory.Content) &&
                    Equals(dataObject.Source, updatedMemory.Source) &&
                    Equals(dataObject.Confidence, updatedMemory.Confidence) &&
                    Equals(dataObject.CreatedTimestamp, existingDataObject.CreatedTimestamp) &&
                    Equals(dataObject.UpdatedTimestamp, "2012-09-05T14:30:00.0000000+00:00"))),
                Times.Once);
        }

        [Test]
        public void GivenValidMemory_WhenUpdating_ThenRepositorySaveChangesIsCalled()
        {
            NuxAiMemoryDataObject existingDataObject = BuildTestDataObject();
            repositoryMock.Setup(repository => repository.Get(existingDataObject.Id)).Returns(existingDataObject);

            service.Update(new()
            {
                Id = existingDataObject.Id,
                Content = "Updated content",
                Source = "nucilandia.ro",
                Confidence = 0.9m
            });

            repositoryMock.Verify(repository => repository.SaveChanges(), Times.Once);
        }

        [Test]
        public void GivenValidMemory_WhenUpdating_ThenCreatedDateTimeIsPreservedFromExistingRecord()
        {
            NuxAiMemoryDataObject existingDataObject = BuildTestDataObject();
            existingDataObject.CreatedTimestamp = "2012-09-05T10:30:00.0000000+00:00";
            repositoryMock.Setup(repository => repository.Get(existingDataObject.Id)).Returns(existingDataObject);

            service.Update(new()
            {
                Id = existingDataObject.Id,
                CreatedDateTime = BuildTestMemory().CreatedDateTime.AddDays(4),
                Content = "Updated content",
                Source = "nucilandia.ro",
                Confidence = 0.9m
            });

            repositoryMock.Verify(
                repository => repository.Update(It.Is<NuxAiMemoryDataObject>(dataObject =>
                    Equals(dataObject.CreatedTimestamp, "2012-09-05T10:30:00.0000000+00:00"))),
                Times.Once);
        }

        [Test]
        public void GivenValidMemory_WhenUpdating_ThenUpdatedTimestampIsSetInDataObject()
        {
            NuxAiMemoryDataObject existingDataObject = BuildTestDataObject();
            repositoryMock.Setup(repository => repository.Get(existingDataObject.Id)).Returns(existingDataObject);

            DateTimeOffset updatedAt = BuildTestMemory().CreatedDateTime.AddHours(4);

            service.Update(new()
            {
                Id = existingDataObject.Id,
                Content = "Updated content",
                Source = "nucilandia.ro",
                Confidence = 0.9m,
                UpdatedDateTime = updatedAt
            });

            repositoryMock.Verify(
                repository => repository.Update(It.Is<NuxAiMemoryDataObject>(dataObject =>
                    Equals(dataObject.UpdatedTimestamp, "2012-09-05T14:30:00.0000000+00:00"))),
                Times.Once);
        }

        [Test]
        public void GivenRepositoryThrowsOnUpdate_WhenUpdating_ThenExceptionIsRethrown()
        {
            NuxAiMemoryDataObject existingDataObject = BuildTestDataObject();
            repositoryMock.Setup(repository => repository.Get(existingDataObject.Id)).Returns(existingDataObject);
            repositoryMock
                .Setup(repository => repository.Update(It.IsAny<NuxAiMemoryDataObject>()))
                .Throws<InvalidOperationException>();

            Assert.That(
                () => service.Update(new()
                {
                    Id = existingDataObject.Id,
                    Content = "Updated content",
                    Source = "nucilandia.ro",
                    Confidence = 0.9m
                }),
                Throws.TypeOf<InvalidOperationException>());
            repositoryMock.Verify(repository => repository.SaveChanges(), Times.Never);
        }

        [Test]
        public void GivenRepositoryThrowsOnGetDuringUpdate_WhenUpdating_ThenExceptionIsRethrown()
        {
            repositoryMock
                .Setup(repository => repository.Get(It.IsAny<string>()))
                .Throws<KeyNotFoundException>();

            Assert.That(
                () => service.Update(new() { Id = "non-existent-id" }),
                Throws.TypeOf<KeyNotFoundException>());
            repositoryMock.Verify(repository => repository.Update(It.IsAny<NuxAiMemoryDataObject>()), Times.Never);
            repositoryMock.Verify(repository => repository.SaveChanges(), Times.Never);
        }

        [Test]
        public void GivenCustomLimits_WhenCreatingContentAboveTheConfiguredLimit_ThenArgumentExceptionIsThrownAndRepositoryIsNotCalled()
        {
            service = new(repositoryMock.Object, loggerMock.Object, new MemoryLimits { MaxContentLength = 100 });

            NuxAiMemory memory = BuildTestMemory();
            memory.Content = new string('c', 101);

            Assert.That(() => service.Create(memory), Throws.ArgumentException);
            repositoryMock.Verify(repository => repository.Add(It.IsAny<NuxAiMemoryDataObject>()), Times.Never);
            repositoryMock.Verify(repository => repository.SaveChanges(), Times.Never);
        }

        [Test]
        public void GivenCustomLimits_WhenCreatingSummaryAboveTheConfiguredLimit_ThenArgumentExceptionIsThrownAndRepositoryIsNotCalled()
        {
            service = new(repositoryMock.Object, loggerMock.Object, new MemoryLimits { MaxSummaryLength = 100 });

            NuxAiMemory memory = BuildTestMemory();
            memory.Summary = new string('s', 101);

            Assert.That(() => service.Create(memory), Throws.ArgumentException);
            repositoryMock.Verify(repository => repository.Add(It.IsAny<NuxAiMemoryDataObject>()), Times.Never);
            repositoryMock.Verify(repository => repository.SaveChanges(), Times.Never);
        }

        [TestCase(101, 0)]
        [TestCase(0, 101)]
        public void GivenInvalidContentOrSummary_WhenUpdating_ThenArgumentExceptionIsThrownAndUpdateIsNotCalled(
            int contentLength,
            int summaryLength)
        {
            service = new(repositoryMock.Object, loggerMock.Object, new MemoryLimits { MaxContentLength = 100, MaxSummaryLength = 100 });

            NuxAiMemory memory = BuildTestMemory();
            memory.Content = new string('c', contentLength);
            memory.Summary = new string('s', summaryLength);

            Assert.That(() => service.Update(memory), Throws.ArgumentException);
            repositoryMock.Verify(repository => repository.Get(It.IsAny<string>()), Times.Never);
            repositoryMock.Verify(repository => repository.Update(It.IsAny<NuxAiMemoryDataObject>()), Times.Never);
            repositoryMock.Verify(repository => repository.SaveChanges(), Times.Never);
        }

        [Test]
        public void GivenExistingRepositoryFailure_WhenCreating_ThenExceptionPropagatesUnchanged()
        {
            InvalidOperationException failure = new("repository failure");
            repositoryMock
                .Setup(repository => repository.Add(It.IsAny<NuxAiMemoryDataObject>()))
                .Throws(failure);

            bool wasThrown = false;
            try
            {
                service.Create(BuildTestMemory());
            }
            catch (InvalidOperationException exception)
            {
                wasThrown = true;
                Assert.That(exception, Is.SameAs(failure));
            }

            Assert.That(wasThrown, Is.True);
        }

        [Test]
        public void GivenExistingRepositoryFailure_WhenUpdating_ThenExceptionPropagatesUnchanged()
        {
            NuxAiMemoryDataObject existingDataObject = BuildTestDataObject();
            repositoryMock.Setup(repository => repository.Get(existingDataObject.Id)).Returns(existingDataObject);

            InvalidOperationException failure = new("repository failure");
            repositoryMock
                .Setup(repository => repository.Update(It.IsAny<NuxAiMemoryDataObject>()))
                .Throws(failure);

            NuxAiMemory memory = BuildTestMemory();
            memory.Id = existingDataObject.Id;

            bool wasThrown = false;
            try
            {
                service.Update(memory);
            }
            catch (InvalidOperationException exception)
            {
                wasThrown = true;
                Assert.That(exception, Is.SameAs(failure));
            }

            Assert.That(wasThrown, Is.True);
        }

        [Test]
        public void GivenTags_WhenCreating_ThenLogsContainTagCountButNotTagValues()
        {
            NuxAiMemory memory = BuildTestMemory();
            memory.Tags = ["preferences"];

            service.Create(memory);

            loggerMock.Verify(
                logger => logger.Info(
                    It.Is<Operation>(operation => operation.Name == nameof(NuxAiMemoryStoreOperation.CreateMemory)),
                    It.IsAny<OperationStatus>(),
                    It.IsAny<IEnumerable<LogInfo>>(),
                    It.Is<LogInfo[]>(logInfos =>
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.TagCount) && logInfo.Value == "1") &&
                        logInfos.All(logInfo => logInfo.Value != "preferences"))),
                Times.Once);
        }

        [Test]
        public void GivenValidMemory_WhenCreating_ThenLogsMetadataWithoutTextValues()
        {
            NuxAiMemory memory = BuildTestMemory();
            memory.Content = "Sensitive content";
            memory.Summary = "Sensitive summary";

            service.Create(memory);

            VerifyOperationLogged(nameof(NuxAiMemoryStoreOperation.CreateMemory), memory);
        }

        [Test]
        public void GivenValidMemory_WhenUpdating_ThenLogsMetadataWithoutTextValues()
        {
            NuxAiMemoryDataObject existingDataObject = BuildTestDataObject();
            repositoryMock.Setup(repository => repository.Get(existingDataObject.Id)).Returns(existingDataObject);

            NuxAiMemory memory = BuildTestMemory();
            memory.Id = existingDataObject.Id;
            memory.Content = "Sensitive content";
            memory.Summary = "Sensitive summary";

            service.Update(memory);

            VerifyOperationLogged(nameof(NuxAiMemoryStoreOperation.UpdateMemory), memory);
        }

        [Test]
        public void GivenSummariesRequested_WhenCompleted_ThenGetMemorySummariesOperationIsLoggedWithoutSummaryText()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            dataObject.Summary = "Sensitive summary";
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            service.GetSummaries(1, 50);

            loggerMock.Verify(
                logger => logger.Info(
                    It.Is<Operation>(operation => operation.Name == nameof(NuxAiMemoryStoreOperation.GetMemorySummaries)),
                    It.Is<OperationStatus>(status => status.Name == nameof(OperationStatus.Started)),
                    It.IsAny<IEnumerable<LogInfo>>(),
                    It.IsAny<LogInfo[]>()),
                Times.Once);
            loggerMock.Verify(
                logger => logger.Debug(
                    It.Is<Operation>(operation => operation.Name == nameof(NuxAiMemoryStoreOperation.GetMemorySummaries)),
                    It.Is<OperationStatus>(status => status.Name == nameof(OperationStatus.Success)),
                    It.IsAny<IEnumerable<LogInfo>>(),
                    It.Is<LogInfo[]>(logInfos => logInfos.All(
                        logInfo => logInfo.Value != dataObject.Summary && logInfo.Value != dataObject.Content))),
                Times.Once);
        }

        [Test]
        public void GivenNoMemories_WhenGettingFirstTagPage_ThenResultIsEmpty()
        {
            repositoryMock.Setup(repository => repository.GetAll()).Returns([]);

            PagedResult<string> result = service.GetTags(1, 50);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items, Is.Empty);
                Assert.That(result.TotalCount, Is.Zero);
                Assert.That(result.TotalPages, Is.Zero);
                Assert.That(result.HasMore, Is.False);
            }
        }

        [Test]
        public void GivenMemoriesWithOverlappingTags_WhenGettingTags_ThenEachTagAppearsOnce()
        {
            NuxAiMemoryDataObject first = BuildTestDataObject("id-613", "Ilarion Pintilie content");
            first.Tags = ["profile", "preferences"];
            NuxAiMemoryDataObject second = BuildTestDataObject("id-873", "Vasile Ciupitu content");
            second.Tags = ["preferences", "projects"];
            repositoryMock.Setup(repository => repository.GetAll()).Returns([first, second]);

            PagedResult<string> result = service.GetTags(1, 50);

            Assert.That(result.Items, Is.EqualTo(["preferences", "profile", "projects"]));
        }

        [Test]
        public void GivenMemoriesWithDifferentTags_WhenGettingTags_ThenTagsAreSortedOrdinallyAscending()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            dataObject.Tags = ["zeta", "alpha", "beta"];
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            Assert.That(service.GetTags(1, 50).Items, Is.EqualTo(["alpha", "beta", "zeta"]));
        }

        [Test]
        public void GivenStoredTagsDifferingOnlyByCase_WhenGettingTags_ThenOneNormalisedTagIsReturned()
        {
            NuxAiMemoryDataObject first = BuildTestDataObject("id-613", "Ilarion Pintilie content");
            first.Tags = ["Profile"];
            NuxAiMemoryDataObject second = BuildTestDataObject("id-873", "Vasile Ciupitu content");
            second.Tags = [" profile ", "PROFILE"];
            repositoryMock.Setup(repository => repository.GetAll()).Returns([first, second]);

            Assert.That(service.GetTags(1, 50).Items, Is.EqualTo(["profile"]));
        }

        [Test]
        public void GivenLegacyMemoriesWithoutTags_WhenGettingTags_ThenTheyContributeNothing()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            dataObject.Tags = null!;
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            Assert.That(service.GetTags(1, 50).Items, Is.Empty);
        }

        [Test]
        public void GivenManyTags_WhenGettingFirstTagPage_ThenThePageStopsAtTheCharacterBudget()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            dataObject.Tags = ["alpha", "bravo", "charlie"];
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);
            service = new(
                repositoryMock.Object,
                loggerMock.Object,
                new MemoryLimits { MaxSummaryPageCharacters = 26 });

            PagedResult<string> result = service.GetTags(1, 50);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Items, Is.EqualTo(["alpha", "bravo"]));
                Assert.That(result.TotalCount, Is.EqualTo(3));
                Assert.That(result.HasMore, Is.True);
            }
        }

        [Test]
        public void GivenManyTags_WhenConcatenatingAllPages_ThenEveryTagAppearsExactlyOnceInOrder()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            dataObject.Tags = ["zeta", "alpha", "beta", "gamma"];
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);
            service = new(
                repositoryMock.Object,
                loggerMock.Object,
                new MemoryLimits { MaxSummaryPageCharacters = 16 });

            List<string> tags = [];
            PagedResult<string> result = service.GetTags(1, 50);
            while (true)
            {
                tags.AddRange(result.Items);
                if (!result.HasMore)
                {
                    break;
                }

                result = service.GetTags(result.NextPage!.Value, 50);
            }

            Assert.That(tags, Is.EqualTo(["alpha", "beta", "gamma", "zeta"]));
            Assert.That(tags, Is.Unique);
        }

        [Test]
        public void GivenRepositoryFailure_WhenGettingTags_ThenExceptionIsLoggedAndPropagated()
        {
            InvalidOperationException failure = new("repository failure");
            repositoryMock.Setup(repository => repository.GetAll()).Throws(failure);

            Exception? thrown = null;
            try
            {
                service.GetTags(1, 50);
            }
            catch (InvalidOperationException exception)
            {
                thrown = exception;
            }

            Assert.That(thrown, Is.SameAs(failure));
            loggerMock.Verify(
                logger => logger.Error(
                    It.Is<Operation>(operation => operation.Name == nameof(NuxAiMemoryStoreOperation.GetTags)),
                    It.Is<OperationStatus>(status => status.Name == nameof(OperationStatus.Failure)),
                    It.IsAny<IEnumerable<LogInfo>>()),
                Times.Once);
        }

        [Test]
        public void GivenTags_WhenGettingTags_ThenDistinctTagCountAndPageMetadataAreLogged()
        {
            NuxAiMemoryDataObject dataObject = BuildTestDataObject();
            dataObject.Tags = ["alpha", "beta"];
            repositoryMock.Setup(repository => repository.GetAll()).Returns([dataObject]);

            service.GetTags(1, 50);

            loggerMock.Verify(
                logger => logger.Debug(
                    It.Is<Operation>(operation => operation.Name == nameof(NuxAiMemoryStoreOperation.GetTags)),
                    It.Is<OperationStatus>(status => status.Name == nameof(OperationStatus.Success)),
                    It.Is<IEnumerable<LogInfo>>(logInfos =>
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.Page) && logInfo.Value == "1") &&
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.PageSize) && logInfo.Value == "50")),
                    It.Is<LogInfo[]>(logInfos =>
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.TotalCount) && logInfo.Value == "2"))),
                Times.Once);
        }

        [Test]
        public void GivenValidId_WhenDeleting_ThenRepositoryRemoveIsCalledWithCorrectId()
        {
            service.Delete("test-memory-id");

            repositoryMock.Verify(repository => repository.Remove("test-memory-id"), Times.Once);
        }

        [Test]
        public void GivenValidId_WhenDeleting_ThenRepositorySaveChangesIsCalled()
        {
            service.Delete("test-memory-id");

            repositoryMock.Verify(repository => repository.SaveChanges(), Times.Once);
        }

        [Test]
        public void GivenRepositoryThrowsOnRemove_WhenDeleting_ThenExceptionIsRethrown()
        {
            repositoryMock
                .Setup(repository => repository.Remove(It.IsAny<string>()))
                .Throws<KeyNotFoundException>();

            Assert.That(
                () => service.Delete("non-existent-id"),
                Throws.TypeOf<KeyNotFoundException>());
            repositoryMock.Verify(repository => repository.SaveChanges(), Times.Never);
        }

        [Test]
        public void GivenRepositoryThrowsOnSaveChangesAfterRemove_WhenDeleting_ThenExceptionIsRethrown()
        {
            repositoryMock
                .Setup(repository => repository.SaveChanges())
                .Throws<InvalidOperationException>();

            Assert.That(
                () => service.Delete("test-memory-id"),
                Throws.TypeOf<InvalidOperationException>());
        }

        private void VerifyOperationLogged(string operationName, NuxAiMemory memory)
            => loggerMock.Verify(
                logger => logger.Info(
                    It.Is<Operation>(operation => operation.Name == operationName),
                    It.Is<OperationStatus>(status => status.Name == nameof(OperationStatus.Started)),
                    It.Is<IEnumerable<LogInfo>>(logInfos => logInfos.Any(
                        logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.Id) &&
                            logInfo.Value == memory.Id)),
                    It.Is<LogInfo[]>(logInfos =>
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.ContentLength) && logInfo.Value == memory.Content.Length.ToString()) &&
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.SummaryLength) && logInfo.Value == memory.Summary.Length.ToString()) &&
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.Source) && logInfo.Value == memory.Source) &&
                        logInfos.Any(logInfo => logInfo.Key.Name == nameof(NuxAiMemoryStoreLogInfoKey.Confidence)) &&
                        logInfos.All(logInfo => logInfo.Value != memory.Content && logInfo.Value != memory.Summary))),
                Times.Once);

        private static NuxAiMemory BuildTestMemory() => new()
        {
            Id = "test-memory-id",
            Content = "Solaire of Astora likes the sun.",
            Source = "nucilandia.ro",
            Confidence = 0.95m,
            CreatedDateTime = DateTimeOffset.Parse(
                "2012-09-05T10:30:00.0000000+00:00",
                CultureInfo.InvariantCulture)
        };

        private static NuxAiMemoryDataObject BuildTestDataObject()
            => BuildTestDataObject("test-memory-id", "Solaire of Astora likes the sun.");

        private static NuxAiMemoryDataObject BuildTestDataObject(
            string id,
            string content) => new()
        {
            Id = id,
            CreatedTimestamp = "2012-09-05T10:30:00.0000000+00:00",
            Content = content,
            Source = "nucilandia.ro",
            Confidence = 0.95m
        };
    }
}
