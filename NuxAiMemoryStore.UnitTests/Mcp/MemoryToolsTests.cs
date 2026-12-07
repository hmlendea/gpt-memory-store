using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

using ModelContextProtocol;

using Moq;

using NUnit.Framework;

using NuxAiMemoryStore.Mcp;
using NuxAiMemoryStore.Mcp.Models;
using NuxAiMemoryStore.Service;
using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.UnitTests.Mcp
{
    [TestFixture]
    public sealed class MemoryToolsTests
    {
        private static readonly JsonSerializerOptions serializerOptions = new(JsonSerializerDefaults.Web);
        private static readonly string[] expectedMemoryProperties =
        [
            "id", "createdDateTime", "updatedDateTime", "content", "summary", "tags", "source", "confidence"
        ];
        private static readonly string[] expectedCollectionProperties =
        [
            "memories", "count", "page", "pageSize", "totalCount", "totalPages", "hasMore", "nextPage"
        ];
        private static readonly string[] expectedSummaryProperties =
        [
            "id", "createdDateTime", "updatedDateTime", "summary", "tags"
        ];
        private static readonly string[] expectedSummaryCollectionProperties =
        [
            "summaries", "count", "page", "pageSize", "totalCount", "totalPages", "hasMore", "nextPage"
        ];
        private static readonly string[] expectedBatchProperties =
        [
            "memories", "count", "missingIds", "omittedIds"
        ];
        private static readonly string[] expectedTagsProperties =
        [
            "tags", "count", "page", "pageSize", "totalCount", "totalPages", "hasMore", "nextPage"
        ];
        private static readonly string[] expectedOrder =
        [
            "updated-newer-creation", "updated-older-creation", "older-update", "newer-creation", "older-creation"
        ];
        private Mock<IMemoryService> serviceMock = new(MockBehavior.Strict);
        private MemoryTools tools = new(new MemoryLimits());

        [SetUp]
        public void SetUp()
        {
            serviceMock = new(MockBehavior.Strict);
            tools = new MemoryTools(new MemoryLimits());
        }

        [Test]
        public void GivenAnEmptyStore_WhenGettingAll_ThenAnEmptyPageAndZeroTotalsAreReturned()
        {
            serviceMock.Setup(service => service.Get(1, 50))
                .Returns(new PagedResult<NuxAiMemory>([], 1, 50, 0, 0));

            MemoryCollectionToolResult result = tools.GetAll(serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Memories, Is.Empty);
                Assert.That(result.Count, Is.Zero);
                Assert.That(result.Page, Is.EqualTo(1));
                Assert.That(result.PageSize, Is.EqualTo(50));
                Assert.That(result.TotalCount, Is.Zero);
                Assert.That(result.TotalPages, Is.Zero);
                Assert.That(result.HasMore, Is.False);
                Assert.That(result.NextPage, Is.Null);
            }

            serviceMock.Verify(service => service.Get(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenUnorderedMemories_WhenGettingAll_ThenTheServicePageOrderAndCountArePreserved()
        {
            DateTimeOffset timestamp = new(2012, 9, 5, 10, 30, 0, TimeSpan.Zero);
            NuxAiMemory olderCreation = BuildMemory("older-creation");
            NuxAiMemory newerCreation = BuildMemory("newer-creation");
            newerCreation.CreatedDateTime = timestamp.AddDays(1);
            NuxAiMemory olderUpdate = BuildMemory("older-update");
            olderUpdate.UpdatedDateTime = timestamp.AddDays(2);
            NuxAiMemory updatedOlderCreation = BuildMemory("updated-older-creation");
            updatedOlderCreation.UpdatedDateTime = timestamp.AddDays(3);
            NuxAiMemory updatedNewerCreation = BuildMemory("updated-newer-creation");
            updatedNewerCreation.CreatedDateTime = timestamp.AddDays(1);
            updatedNewerCreation.UpdatedDateTime = timestamp.AddDays(3);

            NuxAiMemory[] orderedMemories =
            [
                updatedNewerCreation,
                updatedOlderCreation,
                olderUpdate,
                newerCreation,
                olderCreation
            ];

            serviceMock.Setup(service => service.Get(1, 50))
                .Returns(new PagedResult<NuxAiMemory>(orderedMemories, 1, 50, orderedMemories.Length, 1));

            MemoryCollectionToolResult result = tools.GetAll(serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Memories.Select(memory => memory.Id), Is.EqualTo(expectedOrder));
                Assert.That(result.Count, Is.EqualTo(expectedOrder.Length));
                Assert.That(result.TotalCount, Is.EqualTo(expectedOrder.Length));
            }

            serviceMock.Verify(service => service.Get(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenOmittedPagination_WhenCallingGetAll_ThenTheFirstBudgetSafePageAndMetadataAreReturned()
        {
            NuxAiMemory[] pageMemories = [BuildMemory("id-613"), BuildMemory("id-614")];
            serviceMock.Setup(service => service.Get(1, 50))
                .Returns(new PagedResult<NuxAiMemory>(pageMemories, 1, 50, 49, 2));

            MemoryCollectionToolResult result = tools.GetAll(serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Memories.Select(memory => memory.Id), Is.EqualTo(["id-613", "id-614"]));
                Assert.That(result.Count, Is.EqualTo(2));
                Assert.That(result.Page, Is.EqualTo(1));
                Assert.That(result.PageSize, Is.EqualTo(50));
                Assert.That(result.TotalCount, Is.EqualTo(49));
                Assert.That(result.TotalPages, Is.EqualTo(2));
                Assert.That(result.HasMore, Is.True);
                Assert.That(result.NextPage, Is.EqualTo(2));
            }

            serviceMock.Verify(service => service.Get(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenMoreRecordsThanOnePage_WhenCallingGetAll_ThenHasMoreIsTrueAndNextPagePointsToTheNextPage()
        {
            serviceMock.Setup(service => service.Get(1, 50))
                .Returns(new PagedResult<NuxAiMemory>([BuildMemory("id-613")], 1, 50, 2, 2));

            MemoryCollectionToolResult result = tools.GetAll(serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.HasMore, Is.True);
                Assert.That(result.NextPage, Is.EqualTo(2));
                Assert.That(result.TotalPages, Is.EqualTo(2));
            }

            serviceMock.Verify(service => service.Get(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenLastPage_WhenCallingGetAll_ThenHasMoreIsFalseAndNextPageIsNull()
        {
            serviceMock.Setup(service => service.Get(2, 50))
                .Returns(new PagedResult<NuxAiMemory>([BuildMemory("id-614")], 2, 50, 2, 2));

            MemoryCollectionToolResult result = tools.GetAll(serviceMock.Object, 2);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Page, Is.EqualTo(2));
                Assert.That(result.HasMore, Is.False);
                Assert.That(result.NextPage, Is.Null);
            }

            serviceMock.Verify(service => service.Get(2, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPageSizeAboveDefaultMaximum_WhenCallingGetAll_ThenTheToolFails()
        {
            Assert.That(
                () => tools.GetAll(serviceMock.Object, null, 201),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPageSizeAboveCustomMaximum_WhenCallingGetAll_ThenTheToolFails()
        {
            MemoryTools customTools = new(new MemoryLimits { DefaultPageSize = 2, MaxPageSize = 2 });

            Assert.That(
                () => customTools.GetAll(serviceMock.Object, null, 3),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenTheSeededFortyNineMemoryShape_WhenCallingGetAll_ThenTheSerialisedResponseIsWithinTheResponseBudget()
        {
            MemoryLimits limits = new();
            IEnumerable<NuxAiMemory> memories = BuildSeededMemories(49);
            PagedResult<NuxAiMemory> firstPage = new MemoryPageBudget(limits)
                .Create(memories, 1, limits.DefaultPageSize);
            serviceMock.Setup(service => service.Get(1, limits.DefaultPageSize)).Returns(firstPage);

            MemoryCollectionToolResult result = tools.GetAll(serviceMock.Object);
            string serialised = JsonSerializer.Serialize(result, serializerOptions);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Count, Is.LessThan(memories.Count()));
                Assert.That(result.HasMore, Is.True);
                Assert.That(serialised.Length, Is.LessThanOrEqualTo(limits.MaxResponseCharacters));
            }

            serviceMock.Verify(service => service.Get(1, limits.DefaultPageSize), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenEveryPage_WhenConcatenatingResults_ThenTheCompleteCollectionIsReturnedWithoutDuplicates()
        {
            MemoryLimits limits = new();
            IEnumerable<NuxAiMemory> memories = BuildSeededMemories(49);
            MemoryPageBudget budget = new(limits);
            serviceMock
                .Setup(service => service.Get(It.IsAny<int>(), It.IsAny<int>()))
                .Returns((int page, int pageSize) => budget.Create(memories, page, pageSize));

            List<string> identifiers = [];
            int page = 1;
            bool hasMore;

            do
            {
                MemoryCollectionToolResult result = tools.GetAll(serviceMock.Object, page);
                identifiers.AddRange(result.Memories.Select(memory => memory.Id));
                hasMore = result.HasMore;
                page++;
            }
            while (hasMore);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(identifiers, Has.Count.EqualTo(memories.Count()));
                Assert.That(identifiers.Distinct().Count(), Is.EqualTo(memories.Count()));
                Assert.That(identifiers, Is.EquivalentTo(memories.Select(memory => memory.Id)));
            }

            serviceMock.Verify(
                service => service.Get(It.IsAny<int>(), It.IsAny<int>()),
                Times.AtLeastOnce);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenCollectionResult_WhenSerialisingTheToolResult_ThenTheCamelCaseContractIncludesPaginationMetadata()
        {
            serviceMock.Setup(service => service.Get(1, 50))
                .Returns(new PagedResult<NuxAiMemory>([BuildMemory("id-613")], 1, 50, 1, 1));

            MemoryCollectionToolResult result = tools.GetAll(serviceMock.Object);
            JsonElement document = JsonSerializer.SerializeToElement(result, serializerOptions);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    document.EnumerateObject().Select(property => property.Name),
                    Is.EqualTo(expectedCollectionProperties));
                Assert.That(document.GetProperty("memories").GetArrayLength(), Is.EqualTo(1));
                Assert.That(document.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(document.GetProperty("pageSize").GetInt32(), Is.EqualTo(50));
                Assert.That(document.GetProperty("totalCount").GetInt32(), Is.EqualTo(1));
                Assert.That(document.GetProperty("totalPages").GetInt32(), Is.EqualTo(1));
                Assert.That(document.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(document.GetProperty("nextPage").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }

            serviceMock.Verify(service => service.Get(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenOmittedPagination_WhenCallingGetSummaries_ThenDefaultPageAndSizeAreUsed()
        {
            serviceMock.Setup(service => service.GetSummaries(1, 50))
                .Returns(new PagedResult<NuxAiMemorySummary>([BuildSummary("id-613")], 1, 50, 1, 1));

            MemorySummaryCollectionToolResult result = tools.GetSummaries(serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Page, Is.EqualTo(1));
                Assert.That(result.PageSize, Is.EqualTo(50));
                Assert.That(result.Count, Is.EqualTo(1));
                Assert.That(result.TotalCount, Is.EqualTo(1));
                Assert.That(result.TotalPages, Is.EqualTo(1));
                Assert.That(result.HasMore, Is.False);
                Assert.That(result.NextPage, Is.Null);
            }

            serviceMock.Verify(service => service.GetSummaries(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenExplicitPagination_WhenCallingGetSummaries_ThenSummariesAndMetadataAreReturned()
        {
            serviceMock.Setup(service => service.GetSummaries(2, 8))
                .Returns(new PagedResult<NuxAiMemorySummary>(
                    [BuildSummary("id-613"), BuildSummary("id-614")], 2, 8, 10, 2));

            MemorySummaryCollectionToolResult result = tools.GetSummaries(serviceMock.Object, 2, 8);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Summaries.Select(summary => summary.Id), Is.EqualTo(["id-613", "id-614"]));
                Assert.That(result.Page, Is.EqualTo(2));
                Assert.That(result.PageSize, Is.EqualTo(8));
                Assert.That(result.TotalCount, Is.EqualTo(10));
                Assert.That(result.TotalPages, Is.EqualTo(2));
                Assert.That(result.HasMore, Is.False);
                Assert.That(result.NextPage, Is.Null);
            }

            serviceMock.Verify(service => service.GetSummaries(2, 8), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenMemoryWithSummary_WhenCallingGetSummaries_ThenSummaryFieldsMatch()
        {
            NuxAiMemorySummary summary = BuildSummary("id-613");
            summary.Summary = "The sun-praising knight.";
            serviceMock.Setup(service => service.GetSummaries(1, 50))
                .Returns(new PagedResult<NuxAiMemorySummary>([summary], 1, 50, 1, 1));

            MemorySummaryCollectionToolResult result = tools.GetSummaries(serviceMock.Object);
            MemorySummaryToolResult item = result.Summaries.Single();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(item.Id, Is.EqualTo(summary.Id));
                Assert.That(item.CreatedDateTime, Is.EqualTo(summary.CreatedDateTime));
                Assert.That(item.UpdatedDateTime, Is.EqualTo(summary.UpdatedDateTime));
                Assert.That(item.Summary, Is.EqualTo(summary.Summary));
            }

            serviceMock.Verify(service => service.GetSummaries(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenLegacyMemoryWithoutSummary_WhenCallingGetSummaries_ThenEmptySummaryIsReturned()
        {
            NuxAiMemorySummary legacy = BuildSummary("id-613");
            legacy.Summary = string.Empty;
            serviceMock.Setup(service => service.GetSummaries(1, 50))
                .Returns(new PagedResult<NuxAiMemorySummary>([legacy], 1, 50, 1, 1));

            MemorySummaryCollectionToolResult result = tools.GetSummaries(serviceMock.Object);

            Assert.That(result.Summaries.Single().Summary, Is.Empty);
            serviceMock.Verify(service => service.GetSummaries(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenManyMemories_WhenCallingGetSummaries_ThenTheFirstBudgetSafePageIsReturnedWithHasMoreAndNextPage()
        {
            MemoryLimits limits = new();
            IEnumerable<NuxAiMemorySummary> summaries = BuildSummaries(49);
            MemorySummaryPageBudget budget = new(limits);
            serviceMock.Setup(service => service.GetSummaries(1, limits.DefaultPageSize))
                .Returns(budget.Create(summaries, 1, limits.DefaultPageSize));

            MemorySummaryCollectionToolResult result = tools.GetSummaries(serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Count, Is.LessThan(summaries.Count()));
                Assert.That(result.TotalCount, Is.EqualTo(summaries.Count()));
                Assert.That(result.TotalPages, Is.GreaterThan(1));
                Assert.That(result.HasMore, Is.True);
                Assert.That(result.NextPage, Is.EqualTo(2));
            }

            serviceMock.Verify(service => service.GetSummaries(1, limits.DefaultPageSize), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenEverySummaryPage_WhenCallingGetSummaries_ThenTheSerialisedResponseStaysWithinTheBudget()
        {
            MemoryLimits limits = new() { MaxSummaryPageCharacters = 600, RecordMetadataReserveCharacters = 100 };
            IEnumerable<NuxAiMemorySummary> summaries = BuildSummaries(49, 120);
            MemorySummaryPageBudget budget = new(limits);
            serviceMock
                .Setup(service => service.GetSummaries(It.IsAny<int>(), It.IsAny<int>()))
                .Returns((int page, int pageSize) => budget.Create(summaries, page, pageSize));

            List<string> identifiers = [];
            int page = 1;
            bool hasMore;

            do
            {
                MemorySummaryCollectionToolResult result =
                    tools.GetSummaries(serviceMock.Object, page, limits.DefaultPageSize);
                string serialised = JsonSerializer.Serialize(result, serializerOptions);

                Assert.That(
                    serialised.Length,
                    Is.LessThanOrEqualTo(limits.MaxResponseCharacters),
                    $"Summary page {page} serialises above the maximum response size.");

                identifiers.AddRange(result.Summaries.Select(summary => summary.Id));
                hasMore = result.HasMore;
                page++;
            }
            while (hasMore);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(identifiers, Has.Count.EqualTo(summaries.Count()));
                Assert.That(identifiers.Distinct().Count(), Is.EqualTo(summaries.Count()));
            }

            serviceMock.Verify(
                service => service.GetSummaries(It.IsAny<int>(), It.IsAny<int>()),
                Times.AtLeastOnce);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenSummaryCollectionResult_WhenSerialisingTheToolResult_ThenOnlySummaryFieldsArePresent()
        {
            NuxAiMemorySummary summary = BuildSummary("id-613");
            summary.Summary = "The sun-praising knight.";
            serviceMock.Setup(service => service.GetSummaries(1, 50))
                .Returns(new PagedResult<NuxAiMemorySummary>([summary], 1, 50, 1, 1));

            MemorySummaryCollectionToolResult result = tools.GetSummaries(serviceMock.Object);
            JsonElement document = JsonSerializer.SerializeToElement(result, serializerOptions);
            JsonElement item = document.GetProperty("summaries")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    document.EnumerateObject().Select(property => property.Name),
                    Is.EqualTo(expectedSummaryCollectionProperties));
                Assert.That(
                    item.EnumerateObject().Select(property => property.Name),
                    Is.EqualTo(expectedSummaryProperties));
                Assert.That(item.TryGetProperty("content", out _), Is.False);
                Assert.That(item.TryGetProperty("source", out _), Is.False);
                Assert.That(item.TryGetProperty("confidence", out _), Is.False);
            }

            serviceMock.Verify(service => service.GetSummaries(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPageZero_WhenCallingGetSummaries_ThenTheToolFails()
        {
            Assert.That(
                () => tools.GetSummaries(serviceMock.Object, 0),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPageSizeAboveDefaultMaximum_WhenCallingGetSummaries_ThenTheToolFails()
        {
            Assert.That(
                () => tools.GetSummaries(serviceMock.Object, null, 201),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPageSizeAboveCustomMaximum_WhenCallingGetSummaries_ThenTheToolFails()
        {
            MemoryTools customTools = new(new MemoryLimits { DefaultPageSize = 2, MaxPageSize = 2 });

            Assert.That(
                () => customTools.GetSummaries(serviceMock.Object, null, 3),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenASummaryRetrievalFailure_WhenCallingGetSummaries_ThenTheSdkReceivesTheOriginalException()
        {
            InvalidOperationException failure = new("Private persistence details.");
            serviceMock.Setup(service => service.GetSummaries(1, 50)).Throws(failure);

            Assert.That(
                () => tools.GetSummaries(serviceMock.Object),
                Throws.Exception.SameAs(failure).And.Not.InstanceOf<McpException>());
            serviceMock.Verify(service => service.GetSummaries(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GivenAMemory_WhenGettingById_ThenEveryFieldIsMapped(bool hasUpdate)
        {
            NuxAiMemory memory = BuildMemory("id-613");

            if (hasUpdate)
            {
                memory.UpdatedDateTime = memory.CreatedDateTime.AddDays(1);
            }

            serviceMock.Setup(service => service.Get(memory.Id)).Returns(memory);

            MemoryToolResult result = tools.Get(memory.Id, serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Id, Is.EqualTo(memory.Id));
                Assert.That(result.CreatedDateTime, Is.EqualTo(memory.CreatedDateTime));
                Assert.That(result.UpdatedDateTime, Is.EqualTo(memory.UpdatedDateTime));
                Assert.That(result.Content, Is.EqualTo(memory.Content));
                Assert.That(result.Summary, Is.EqualTo(memory.Summary));
                Assert.That(result.Source, Is.EqualTo(memory.Source));
                Assert.That(result.Confidence, Is.EqualTo(memory.Confidence));
            }

            serviceMock.Verify(service => service.Get(memory.Id), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenMemoryWithSummary_WhenGetting_ThenSummaryIsReturned()
        {
            NuxAiMemory memory = BuildMemory("id-613");
            memory.Summary = "The sun-praising knight.";
            serviceMock.Setup(service => service.Get(memory.Id)).Returns(memory);

            MemoryToolResult result = tools.Get(memory.Id, serviceMock.Object);

            Assert.That(result.Summary, Is.EqualTo("The sun-praising knight."));
            serviceMock.Verify(service => service.Get(memory.Id), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenMemoriesWithSummaries_WhenGettingAll_ThenEveryCollectionItemExposesSummary()
        {
            NuxAiMemory summarised = BuildMemory("id-613");
            summarised.Summary = "A summary.";
            NuxAiMemory empty = BuildMemory("id-614");
            serviceMock.Setup(service => service.Get(1, 50))
                .Returns(new PagedResult<NuxAiMemory>([summarised, empty], 1, 50, 2, 1));

            MemoryCollectionToolResult result = tools.GetAll(serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Memories.Select(memory => memory.Summary), Is.EqualTo(["A summary.", string.Empty]));
                Assert.That(result.Count, Is.EqualTo(2));
            }

            serviceMock.Verify(service => service.Get(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("\t\r\n")]
        public void GivenABlankIdentifier_WhenGetting_ThenValidationPreventsServiceCalls(string? id)
        {
            Assert.That(
                () => tools.Get(id!, serviceMock.Object),
                Throws.InstanceOf<ArgumentException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenAServiceFailure_WhenGetting_ThenTheSdkReceivesTheOriginalException()
        {
            KeyNotFoundException failure = new("Private persistence details.");
            serviceMock.Setup(service => service.Get("id-613")).Throws(failure);

            Assert.That(
                () => tools.Get("id-613", serviceMock.Object),
                Throws.Exception.SameAs(failure).And.Not.InstanceOf<McpException>());
            serviceMock.Verify(service => service.Get("id-613"), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenACollectionFailure_WhenGettingAll_ThenTheSdkReceivesTheOriginalException()
        {
            InvalidOperationException failure = new("Private persistence details.");
            serviceMock.Setup(service => service.Get(1, 50)).Throws(failure);

            Assert.That(
                () => tools.GetAll(serviceMock.Object),
                Throws.Exception.SameAs(failure).And.Not.InstanceOf<McpException>());
            serviceMock.Verify(service => service.Get(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenValidMemory_WhenAdding_ThenTheCreatedMemoryIsForwardedAndReturned()
        {
            serviceMock.Setup(service => service.Create(It.IsAny<NuxAiMemory>()));

            MemoryToolResult result = tools.Add("Content", "Source", 0.613m, serviceMock.Object);

            Assert.That(result.Content, Is.EqualTo("Content"));
            Assert.That(result.Summary, Is.Empty);
            Assert.That(result.Source, Is.EqualTo("Source"));
            Assert.That(result.Confidence, Is.EqualTo(0.613m));
            serviceMock.Verify(service => service.Create(It.Is<NuxAiMemory>(memory =>
                memory.Content == "Content" && memory.Summary == string.Empty &&
                memory.Source == "Source" && memory.Confidence == 0.613m)), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenSummary_WhenAdding_ThenSummaryIsPersistedAndReturned()
        {
            serviceMock.Setup(service => service.Create(It.IsAny<NuxAiMemory>()));

            MemoryToolResult result = tools.Add("Content", "Source", 0.613m, serviceMock.Object, "A summary.");

            Assert.That(result.Summary, Is.EqualTo("A summary."));
            serviceMock.Verify(service => service.Create(It.Is<NuxAiMemory>(memory =>
                memory.Summary == "A summary.")), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenNoSummary_WhenAdding_ThenEmptySummaryIsReturned()
        {
            serviceMock.Setup(service => service.Create(It.IsAny<NuxAiMemory>()));

            MemoryToolResult result = tools.Add("Content", "Source", 0.613m, serviceMock.Object, null);

            Assert.That(result.Summary, Is.Empty);
            serviceMock.Verify(service => service.Create(It.Is<NuxAiMemory>(memory =>
                memory.Summary == string.Empty)), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenSummaryAboveDefaultMaximum_WhenAddingOrUpdating_ThenValidationPreventsServiceCalls()
        {
            string summary = new('a', 513);

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => tools.Add("Content", "Source", 0.613m, serviceMock.Object, summary),
                    Throws.InstanceOf<ArgumentException>());
                Assert.That(
                    () => tools.Update("id-613", "Content", "Source", 0.613m, serviceMock.Object, summary),
                    Throws.InstanceOf<ArgumentException>());
            });
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenSummaryAboveCustomMaximum_WhenAddingOrUpdating_ThenValidationPreventsServiceCalls()
        {
            MemoryTools customTools = new(new MemoryLimits { MaxSummaryLength = 20 });
            string summary = new('a', 21);

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => customTools.Add("Content", "Source", 0.613m, serviceMock.Object, summary),
                    Throws.InstanceOf<ArgumentException>());
                Assert.That(
                    () => customTools.Update("id-613", "Content", "Source", 0.613m, serviceMock.Object, summary),
                    Throws.InstanceOf<ArgumentException>());
            });
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenCustomContentLimit_WhenAddingContentAboveIt_ThenValidationPreventsServiceCalls()
        {
            MemoryTools customTools = new(new MemoryLimits { MaxContentLength = 20 });
            string content = new('a', 21);

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => customTools.Add(content, "Source", 0.613m, serviceMock.Object),
                    Throws.InstanceOf<ArgumentException>());
                Assert.That(
                    () => customTools.Update("id-613", content, "Source", 0.613m, serviceMock.Object),
                    Throws.InstanceOf<ArgumentException>());
            });
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenSummary_WhenUpdating_ThenTheReplacementSummaryIsReturned()
        {
            NuxAiMemory updated = BuildMemory("id-613");
            updated.Content = "Updated";
            updated.Summary = "Replacement summary.";
            serviceMock.Setup(service => service.Update(It.IsAny<NuxAiMemory>()));
            serviceMock.Setup(service => service.Get("id-613")).Returns(updated);

            MemoryToolResult result = tools.Update(
                "id-613", "Updated", "Updated source", 0.9m, serviceMock.Object, "Replacement summary.");

            Assert.That(result.Summary, Is.EqualTo("Replacement summary."));
            serviceMock.Verify(service => service.Update(It.Is<NuxAiMemory>(memory =>
                memory.Summary == "Replacement summary.")), Times.Once);
            serviceMock.Verify(service => service.Get("id-613"), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenValidMemory_WhenUpdating_ThenValuesAreForwardedAndTheUpdatedRecordIsReturned()
        {
            NuxAiMemory updated = BuildMemory("id-613");
            updated.Content = "Updated";
            updated.Source = "Updated source";
            updated.Confidence = 0.9m;
            serviceMock.Setup(service => service.Update(It.IsAny<NuxAiMemory>()));
            serviceMock.Setup(service => service.Get("id-613")).Returns(updated);

            MemoryToolResult result = tools.Update("id-613", "Updated", "Updated source", 0.9m, serviceMock.Object);

            Assert.That(result.Content, Is.EqualTo("Updated"));
            Assert.That(result.Source, Is.EqualTo("Updated source"));
            Assert.That(result.Confidence, Is.EqualTo(0.9m));
            serviceMock.Verify(service => service.Update(It.Is<NuxAiMemory>(memory =>
                memory.Id == "id-613" && memory.Content == "Updated" && memory.Source == "Updated source" && memory.Confidence == 0.9m)), Times.Once);
            serviceMock.Verify(service => service.Get("id-613"), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenAnExistingMemory_WhenDeleting_ThenAConfirmationIsReturned()
        {
            serviceMock.Setup(service => service.Delete("id-613"));

            MemoryDeleteToolResult result = tools.Delete("id-613", serviceMock.Object);

            Assert.That(result.Id, Is.EqualTo("id-613"));
            Assert.That(result.Deleted, Is.True);
            serviceMock.Verify(service => service.Delete("id-613"), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [TestCase(-0.01)]
        [TestCase(1.01)]
        public void GivenInvalidConfidence_WhenWriting_ThenValidationPreventsServiceCalls(decimal confidence)
        {
            Assert.Multiple(() =>
            {
                Assert.That(() => tools.Add("Content", "Source", confidence, serviceMock.Object), Throws.InstanceOf<ArgumentOutOfRangeException>());
                Assert.That(() => tools.Update("id-613", "Content", "Source", confidence, serviceMock.Object), Throws.InstanceOf<ArgumentOutOfRangeException>());
            });
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenAnUnknownMemory_WhenDeleting_ThenAControlledErrorIsReturned()
        {
            serviceMock.Setup(service => service.Delete("missing")).Throws<KeyNotFoundException>();

            Assert.That(() => tools.Delete("missing", serviceMock.Object), Throws.InstanceOf<McpException>());
            serviceMock.Verify(service => service.Delete("missing"), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenABlankIdentifier_WhenUpdatingOrDeleting_ThenValidationPreventsServiceCalls()
        {
            Assert.Multiple(() =>
            {
                Assert.That(() => tools.Update(" ", "Content", "Source", 0.5m, serviceMock.Object), Throws.InstanceOf<ArgumentException>());
                Assert.That(() => tools.Delete(" ", serviceMock.Object), Throws.InstanceOf<ArgumentException>());
            });
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenAMemory_WhenSerialisingTheToolResult_ThenTheIndependentCamelCaseContractIsPreserved()
        {
            NuxAiMemory memory = BuildMemory("id-613");
            memory.Summary = "Sun-praising knight.";
            serviceMock.Setup(service => service.Get(memory.Id)).Returns(memory);

            MemoryToolResult result = tools.Get(memory.Id, serviceMock.Object);
            JsonElement document = JsonSerializer.SerializeToElement(result, serializerOptions);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    document.EnumerateObject().Select(property => property.Name),
                    Is.EqualTo(expectedMemoryProperties));
                Assert.That(document.GetProperty("id").GetString(), Is.EqualTo(memory.Id));
                Assert.That(document.GetProperty("summary").GetString(), Is.EqualTo("Sun-praising knight."));
                Assert.That(document.GetProperty("updatedDateTime").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }
        }

        [Test]
        public void GivenKnownIds_WhenCallingGetMany_ThenMemoriesAreReturnedInRequestOrder()
        {
            NuxAiMemory first = BuildMemory("id-613");
            NuxAiMemory second = BuildMemory("id-873");
            serviceMock.Setup(service => service.Get(It.Is<IEnumerable<string>>(ids =>
                    string.Join(',', ids) == "id-613,id-873")))
                .Returns(new MemoryBatchResult
                {
                    Memories = [first, second],
                    MissingIds = [],
                    OmittedIds = []
                });

            MemoryBatchToolResult result = tools.GetMany(serviceMock.Object, ["id-613", "id-873"]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Memories.Select(memory => memory.Id), Is.EqualTo(["id-613", "id-873"]));
                Assert.That(result.Count, Is.EqualTo(2));
                Assert.That(result.MissingIds, Is.Empty);
                Assert.That(result.OmittedIds, Is.Empty);
            }

            serviceMock.Verify(
                service => service.Get(It.Is<IEnumerable<string>>(ids =>
                    string.Join(',', ids) == "id-613,id-873")),
                Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenCommaSeparatedIds_WhenCallingGetMany_ThenTheyAreSplitAndTrimmed()
        {
            serviceMock.Setup(service => service.Get(It.Is<IEnumerable<string>>(ids =>
                    string.Join(',', ids) == "id-613,id-873,id-1024")))
                .Returns(new MemoryBatchResult());

            MemoryBatchToolResult result = tools.GetMany(serviceMock.Object, [" id-613, id-873 ", "id-1024"]);

            Assert.That(result.Count, Is.Zero);
            serviceMock.Verify(
                service => service.Get(It.Is<IEnumerable<string>>(ids =>
                    string.Join(',', ids) == "id-613,id-873,id-1024")),
                Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenDuplicateIds_WhenCallingGetMany_ThenEachMemoryAppearsOnce()
        {
            serviceMock.Setup(service => service.Get(It.Is<IEnumerable<string>>(ids =>
                    string.Join(',', ids) == "id-613,id-873")))
                .Returns(new MemoryBatchResult { Memories = [BuildMemory("id-613"), BuildMemory("id-873")] });

            MemoryBatchToolResult result = tools.GetMany(serviceMock.Object, ["id-613", " id-613 ", "id-873"]);

            Assert.That(result.Count, Is.EqualTo(2));
            serviceMock.Verify(
                service => service.Get(It.Is<IEnumerable<string>>(ids =>
                    string.Join(',', ids) == "id-613,id-873")),
                Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenUnknownIds_WhenCallingGetMany_ThenMissingIdsAreReturnedWithTheFoundMemories()
        {
            serviceMock.Setup(service => service.Get(It.IsAny<IEnumerable<string>>()))
                .Returns(new MemoryBatchResult
                {
                    Memories = [BuildMemory("id-613")],
                    MissingIds = ["unknown-id"],
                    OmittedIds = []
                });

            MemoryBatchToolResult result = tools.GetMany(serviceMock.Object, ["id-613", "unknown-id"]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Memories.Select(memory => memory.Id), Is.EqualTo(["id-613"]));
                Assert.That(result.MissingIds, Is.EqualTo(["unknown-id"]));
            }

            serviceMock.Verify(service => service.Get(It.IsAny<IEnumerable<string>>()), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [TestCaseSource(nameof(InvalidIds))]
        public void GivenEmptyOrBlankIds_WhenCallingGetMany_ThenTheToolFailsWithoutAControllerRoundTrip(
            IEnumerable<string> ids)
        {
            string[] identifierArray = [.. ids];

            Assert.That(
                () => tools.GetMany(serviceMock.Object, identifierArray),
                Throws.InstanceOf<ArgumentException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenIdsAboveDefaultMaximum_WhenCallingGetMany_ThenTheToolFails()
        {
            string[] ids = [.. Enumerable.Range(1, 101).Select(index => $"id-{index}")];

            Assert.That(
                () => tools.GetMany(serviceMock.Object, ids),
                Throws.InstanceOf<ArgumentException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenIdsAboveCustomMaximum_WhenCallingGetMany_ThenTheToolFails()
        {
            MemoryTools customTools = new(new MemoryLimits { MaxBatchIdentifiers = 2 });

            Assert.That(
                () => customTools.GetMany(serviceMock.Object, ["id-1", "id-2", "id-3"]),
                Throws.InstanceOf<ArgumentException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenKnownIdsWhoseRecordsExceedTheResponseBudget_WhenCallingGetMany_ThenOmittedIdsAreReturned()
        {
            serviceMock.Setup(service => service.Get(It.IsAny<IEnumerable<string>>()))
                .Returns(new MemoryBatchResult
                {
                    Memories = [BuildMemory("id-613")],
                    MissingIds = [],
                    OmittedIds = ["id-873"]
                });

            MemoryBatchToolResult result = tools.GetMany(serviceMock.Object, ["id-613", "id-873"]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Count, Is.EqualTo(1));
                Assert.That(result.OmittedIds, Is.EqualTo(["id-873"]));
            }

            serviceMock.Verify(service => service.Get(It.IsAny<IEnumerable<string>>()), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenBatchResult_WhenSerialisingTheToolResult_ThenTheCamelCaseContractIsPreserved()
        {
            serviceMock.Setup(service => service.Get(It.IsAny<IEnumerable<string>>()))
                .Returns(new MemoryBatchResult
                {
                    Memories = [BuildMemory("id-613")],
                    MissingIds = ["missing-id"],
                    OmittedIds = ["omitted-id"]
                });

            MemoryBatchToolResult result = tools.GetMany(serviceMock.Object, ["id-613"]);
            JsonElement document = JsonSerializer.SerializeToElement(result, serializerOptions);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    document.EnumerateObject().Select(property => property.Name),
                    Is.EqualTo(expectedBatchProperties));
                Assert.That(document.GetProperty("memories").GetArrayLength(), Is.EqualTo(1));
                Assert.That(document.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(document.GetProperty("missingIds").EnumerateArray().Single().GetString(), Is.EqualTo("missing-id"));
                Assert.That(document.GetProperty("omittedIds").EnumerateArray().Single().GetString(), Is.EqualTo("omitted-id"));
            }
        }

        [Test]
        public void GivenTags_WhenAdding_ThenTagsArePersistedAndReturnedNormalised()
        {
            serviceMock.Setup(service => service.Create(It.IsAny<NuxAiMemory>()));

            MemoryToolResult result = tools.Add(
                "Content", "Source", 0.613m, serviceMock.Object, null, ["Project", " MCP "]);
            string[] expectedTags = ["project", "mcp"];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Tags, Is.EqualTo(["project", "mcp"]));
            }

            serviceMock.Verify(service => service.Create(It.Is<NuxAiMemory>(memory =>
                memory.Tags.SequenceEqual(expectedTags))), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenNoTags_WhenAdding_ThenEmptyTagListIsReturned()
        {
            serviceMock.Setup(service => service.Create(It.IsAny<NuxAiMemory>()));

            MemoryToolResult result = tools.Add("Content", "Source", 0.613m, serviceMock.Object);

            Assert.That(result.Tags, Is.Empty);
            serviceMock.Verify(service => service.Create(It.Is<NuxAiMemory>(memory =>
                !memory.Tags.Any())), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenTooManyOrInvalidTags_WhenAddingOrUpdating_ThenValidationPreventsServiceCalls()
        {
            IEnumerable<string> tooMany = Enumerable.Range(1, 21).Select(index => $"tag-{index}");
            string[] invalid = ["invalid tag"];

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => tools.Add("Content", "Source", 0.613m, serviceMock.Object, null, [.. tooMany]),
                    Throws.InstanceOf<ArgumentException>());
                Assert.That(
                    () => tools.Update("id-613", "Content", "Source", 0.613m, serviceMock.Object, null, invalid),
                    Throws.InstanceOf<ArgumentException>());
            });
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenTagsAboveCustomLimits_WhenAddingOrUpdating_ThenValidationPreventsServiceCalls()
        {
            MemoryTools customTools = new(new MemoryLimits { MaxTagsPerMemory = 2, MaxTagLength = 8 });

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => customTools.Add("Content", "Source", 0.613m, serviceMock.Object, null, ["one", "two", "three"]),
                    Throws.InstanceOf<ArgumentException>());
                Assert.That(
                    () => customTools.Update("id-613", "Content", "Source", 0.613m, serviceMock.Object, null, ["toolongtag"]),
                    Throws.InstanceOf<ArgumentException>());
            });
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenTags_WhenUpdating_ThenTheEntireTagSetIsReplaced()
        {
            NuxAiMemory updated = BuildMemory("id-613");
            updated.Tags = ["replacement"];
            serviceMock.Setup(service => service.Update(It.IsAny<NuxAiMemory>()));
            serviceMock.Setup(service => service.Get("id-613")).Returns(updated);

            MemoryToolResult result = tools.Update(
                "id-613", "Content", "Source", 0.613m, serviceMock.Object, null, ["Replacement"]);
            string[] expectedTags = ["replacement"];

            Assert.That(result.Tags, Is.EqualTo(["replacement"]));
            serviceMock.Verify(service => service.Update(It.Is<NuxAiMemory>(memory =>
                memory.Tags.SequenceEqual(expectedTags))), Times.Once);
            serviceMock.Verify(service => service.Get("id-613"), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenMemoriesWithTags_WhenGettingOrGettingAll_ThenTagsAreReturned()
        {
            NuxAiMemory memory = BuildMemory("id-613");
            memory.Tags = ["project", "mcp"];
            serviceMock.Setup(service => service.Get("id-613")).Returns(memory);
            serviceMock.Setup(service => service.Get(1, 50))
                .Returns(new PagedResult<NuxAiMemory>([memory], 1, 50, 1, 1));

            MemoryToolResult byId = tools.Get("id-613", serviceMock.Object);
            MemoryCollectionToolResult collection = tools.GetAll(serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(byId.Tags, Is.EqualTo(["project", "mcp"]));
                Assert.That(collection.Memories.Single().Tags, Is.EqualTo(["project", "mcp"]));
            }

            serviceMock.Verify(service => service.Get("id-613"), Times.Once);
            serviceMock.Verify(service => service.Get(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenMemoriesWithTags_WhenGettingSummaries_ThenSummariesExposeTags()
        {
            NuxAiMemorySummary summary = BuildSummary("id-613");
            summary.Tags = ["project", "mcp"];
            serviceMock.Setup(service => service.GetSummaries(1, 50))
                .Returns(new PagedResult<NuxAiMemorySummary>([summary], 1, 50, 1, 1));

            MemorySummaryCollectionToolResult result = tools.GetSummaries(serviceMock.Object);

            Assert.That(result.Summaries.Single().Tags, Is.EqualTo(["project", "mcp"]));
            serviceMock.Verify(service => service.GetSummaries(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenMemoriesWithOverlappingTags_WhenCallingGetTags_ThenDistinctSortedTagsAreReturned()
        {
            serviceMock.Setup(service => service.GetTags(1, 50))
                .Returns(new PagedResult<string>(["alpha", "beta"], 1, 50, 2, 1));

            MemoryTagsToolResult result = tools.GetTags(serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Tags, Is.EqualTo(["alpha", "beta"]));
                Assert.That(result.Count, Is.EqualTo(2));
                Assert.That(result.Page, Is.EqualTo(1));
                Assert.That(result.PageSize, Is.EqualTo(50));
                Assert.That(result.TotalCount, Is.EqualTo(2));
                Assert.That(result.TotalPages, Is.EqualTo(1));
                Assert.That(result.HasMore, Is.False);
                Assert.That(result.NextPage, Is.Null);
            }

            serviceMock.Verify(service => service.GetTags(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenManyTags_WhenCallingGetTags_ThenTheFirstBudgetSafePageIsReturnedWithHasMoreAndNextPage()
        {
            MemoryLimits limits = new();
            MemoryTools tagsTools = new(limits);
            IEnumerable<string> tags = Enumerable.Range(0, 600).Select(index => $"tag{index:D4}");
            int totalPages = 3;
            serviceMock.Setup(service => service.GetTags(1, limits.DefaultPageSize))
                .Returns(new PagedResult<string>(tags.Take(200), 1, limits.DefaultPageSize, 600, totalPages));

            MemoryTagsToolResult result = tagsTools.GetTags(serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Count, Is.EqualTo(200));
                Assert.That(result.TotalCount, Is.EqualTo(600));
                Assert.That(result.TotalPages, Is.EqualTo(totalPages));
                Assert.That(result.HasMore, Is.True);
                Assert.That(result.NextPage, Is.EqualTo(2));
            }

            serviceMock.Verify(service => service.GetTags(1, limits.DefaultPageSize), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenTagsResult_WhenSerialisingTheToolResult_ThenTheCamelCaseContractIncludesPaginationMetadata()
        {
            serviceMock.Setup(service => service.GetTags(1, 50))
                .Returns(new PagedResult<string>(["alpha"], 1, 50, 1, 1));

            MemoryTagsToolResult result = tools.GetTags(serviceMock.Object);
            JsonElement document = JsonSerializer.SerializeToElement(result, serializerOptions);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    document.EnumerateObject().Select(property => property.Name),
                    Is.EqualTo(expectedTagsProperties));
                Assert.That(document.GetProperty("tags").EnumerateArray().Single().GetString(), Is.EqualTo("alpha"));
                Assert.That(document.GetProperty("count").GetInt32(), Is.EqualTo(1));
                Assert.That(document.GetProperty("page").GetInt32(), Is.EqualTo(1));
                Assert.That(document.GetProperty("pageSize").GetInt32(), Is.EqualTo(50));
                Assert.That(document.GetProperty("totalCount").GetInt32(), Is.EqualTo(1));
                Assert.That(document.GetProperty("totalPages").GetInt32(), Is.EqualTo(1));
                Assert.That(document.GetProperty("hasMore").GetBoolean(), Is.False);
                Assert.That(document.GetProperty("nextPage").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }

            serviceMock.Verify(service => service.GetTags(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPageZero_WhenCallingGetTags_ThenTheToolFails()
        {
            Assert.That(
                () => tools.GetTags(serviceMock.Object, 0),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPageSizeAboveConfiguredMaximum_WhenCallingGetTags_ThenTheToolFails()
        {
            Assert.That(
                () => tools.GetTags(serviceMock.Object, null, 201),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenTaggedMemory_WhenCallingGetByTag_ThenFullMemoryIsReturned()
        {
            NuxAiMemory memory = BuildMemory("id-701");
            memory.Tags = ["preferences", "project"];
            serviceMock.Setup(service => service.GetByTag("preferences", 1, 50))
                .Returns(new PagedResult<NuxAiMemory>([memory], 1, 50, 1, 1));

            MemoryCollectionToolResult result = tools.GetByTag("preferences", serviceMock.Object);

            MemoryToolResult item = result.Memories.Single();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(item.Id, Is.EqualTo("id-701"));
                Assert.That(item.Content, Is.EqualTo("Solaire of Astora enjoys Dark Souls."));
                Assert.That(item.Summary, Is.EqualTo(memory.Summary));
                Assert.That(item.Tags, Is.EqualTo(["preferences", "project"]));
                Assert.That(item.Source, Is.EqualTo("An explicit user request."));
                Assert.That(item.Confidence, Is.EqualTo(0.613m));
                Assert.That(result.Count, Is.EqualTo(1));
                Assert.That(result.TotalCount, Is.EqualTo(1));
                Assert.That(result.HasMore, Is.False);
            }

            serviceMock.Verify(service => service.GetByTag("preferences", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenUnknownTag_WhenCallingGetByTag_ThenAnEmptyPageIsReturned()
        {
            serviceMock.Setup(service => service.GetByTag("unknown", 1, 50))
                .Returns(new PagedResult<NuxAiMemory>([], 1, 50, 0, 0));

            MemoryCollectionToolResult result = tools.GetByTag("unknown", serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Memories, Is.Empty);
                Assert.That(result.Count, Is.Zero);
                Assert.That(result.Page, Is.EqualTo(1));
                Assert.That(result.PageSize, Is.EqualTo(50));
                Assert.That(result.TotalCount, Is.Zero);
                Assert.That(result.TotalPages, Is.Zero);
                Assert.That(result.HasMore, Is.False);
                Assert.That(result.NextPage, Is.Null);
            }

            serviceMock.Verify(service => service.GetByTag("unknown", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [TestCase("")]
        [TestCase(" ")]
        [TestCase("Workshop Tag")]
        [TestCase("UPPERCASE!")]
        public void GivenMalformedTag_WhenCallingGetByTag_ThenTheToolFailsWithoutAControllerRoundTrip(string tag)
        {
            Assert.That(
                () => tools.GetByTag(tag, serviceMock.Object),
                Throws.ArgumentException);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenMixedCaseTag_WhenCallingGetByTag_ThenTheTagIsLowerCasedBeforeTheServiceCall()
        {
            serviceMock.Setup(service => service.GetByTag("preferences", 1, 50))
                .Returns(new PagedResult<NuxAiMemory>([BuildMemory("id-702")], 1, 50, 1, 1));

            MemoryCollectionToolResult result = tools.GetByTag("  PreFerences ", serviceMock.Object);

            Assert.That(result.Count, Is.EqualTo(1));
            serviceMock.Verify(service => service.GetByTag("preferences", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenSubstringTag_WhenCallingGetByTag_ThenTheExactTagIsForwardedAndNoFalsePositiveIsReturned()
        {
            serviceMock.Setup(service => service.GetByTag("work", 1, 50))
                .Returns(new PagedResult<NuxAiMemory>([], 1, 50, 0, 0));

            MemoryCollectionToolResult result = tools.GetByTag("work", serviceMock.Object);

            Assert.That(result.Memories, Is.Empty);
            serviceMock.Verify(service => service.GetByTag("work", 1, 50), Times.Once);
            serviceMock.Verify(
                service => service.GetByTag(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()),
                Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenOmittedPagination_WhenCallingGetByTag_ThenDefaultsAreUsed()
        {
            MemoryLimits limits = new();
            MemoryTools tagTools = new(limits);
            serviceMock.Setup(service => service.GetByTag("preferences", 1, limits.DefaultPageSize))
                .Returns(new PagedResult<NuxAiMemory>([], 1, limits.DefaultPageSize, 0, 0));

            tagTools.GetByTag("preferences", serviceMock.Object);

            serviceMock.Verify(service => service.GetByTag("preferences", 1, limits.DefaultPageSize), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenExplicitPagination_WhenCallingGetByTag_ThenTheRequestedPageAndMetadataAreReturned()
        {
            NuxAiMemory memory = BuildMemory("id-703");
            serviceMock.Setup(service => service.GetByTag("preferences", 2, 1))
                .Returns(new PagedResult<NuxAiMemory>([memory], 2, 1, 3, 3));

            MemoryCollectionToolResult result = tools.GetByTag("preferences", serviceMock.Object, 2, 1);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Page, Is.EqualTo(2));
                Assert.That(result.PageSize, Is.EqualTo(1));
                Assert.That(result.TotalCount, Is.EqualTo(3));
                Assert.That(result.TotalPages, Is.EqualTo(3));
                Assert.That(result.HasMore, Is.True);
                Assert.That(result.NextPage, Is.EqualTo(3));
            }

            serviceMock.Verify(service => service.GetByTag("preferences", 2, 1), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPageZero_WhenCallingGetByTag_ThenTheToolFails()
        {
            Assert.That(
                () => tools.GetByTag("preferences", serviceMock.Object, 0),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPageSizeAboveCustomMaximum_WhenCallingGetByTag_ThenTheToolFails()
        {
            MemoryLimits limits = new() { MaxPageSize = 5 };
            MemoryTools tagTools = new(limits);

            Assert.That(
                () => tagTools.GetByTag("preferences", serviceMock.Object, null, 6),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenTaggedMemories_WhenCallingGetSummariesByTag_ThenSummariesExposeTagsAndNoContent()
        {
            NuxAiMemorySummary summary = BuildSummary("id-704");
            summary.Tags = ["project", "mcp"];
            serviceMock.Setup(service => service.GetSummariesByTag("project", 1, 50))
                .Returns(new PagedResult<NuxAiMemorySummary>([summary], 1, 50, 1, 1));

            MemorySummaryCollectionToolResult result = tools.GetSummariesByTag("project", serviceMock.Object);

            MemorySummaryToolResult item = result.Summaries.Single();
            JsonElement document = JsonSerializer.SerializeToElement(result, serializerOptions);
            JsonElement serialisedItem = document.GetProperty("summaries")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(item.Id, Is.EqualTo("id-704"));
                Assert.That(item.Summary, Is.EqualTo(summary.Summary));
                Assert.That(item.Tags, Is.EqualTo(["project", "mcp"]));
                Assert.That(
                    serialisedItem.EnumerateObject().Select(property => property.Name),
                    Is.EqualTo(expectedSummaryProperties));
                Assert.That(serialisedItem.TryGetProperty("content", out _), Is.False);
                Assert.That(serialisedItem.TryGetProperty("source", out _), Is.False);
                Assert.That(serialisedItem.TryGetProperty("confidence", out _), Is.False);
                Assert.That(result.Page, Is.EqualTo(1));
                Assert.That(result.PageSize, Is.EqualTo(50));
                Assert.That(result.TotalCount, Is.EqualTo(1));
            }

            serviceMock.Verify(service => service.GetSummariesByTag("project", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenUnknownTag_WhenCallingGetSummariesByTag_ThenAnEmptyPageIsReturned()
        {
            serviceMock.Setup(service => service.GetSummariesByTag("unknown", 1, 50))
                .Returns(new PagedResult<NuxAiMemorySummary>([], 1, 50, 0, 0));

            MemorySummaryCollectionToolResult result = tools.GetSummariesByTag("unknown", serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Summaries, Is.Empty);
                Assert.That(result.Count, Is.Zero);
                Assert.That(result.TotalCount, Is.Zero);
                Assert.That(result.TotalPages, Is.Zero);
                Assert.That(result.HasMore, Is.False);
            }

            serviceMock.Verify(service => service.GetSummariesByTag("unknown", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenMalformedTag_WhenCallingGetSummariesByTag_ThenTheToolFails()
        {
            Assert.That(
                () => tools.GetSummariesByTag("Not A Tag", serviceMock.Object),
                Throws.ArgumentException);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenOmittedPagination_WhenCallingGetSummariesByTag_ThenDefaultsAreUsed()
        {
            MemoryLimits limits = new();
            MemoryTools summaryTools = new(limits);
            serviceMock.Setup(service => service.GetSummariesByTag("project", 1, limits.DefaultPageSize))
                .Returns(new PagedResult<NuxAiMemorySummary>([], 1, limits.DefaultPageSize, 0, 0));

            summaryTools.GetSummariesByTag("project", serviceMock.Object);

            serviceMock.Verify(
                service => service.GetSummariesByTag("project", 1, limits.DefaultPageSize),
                Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenTagCollectionResult_WhenSerialisingTheToolResult_ThenTheCamelCaseContractMatchesTheRestShape()
        {
            NuxAiMemory memory = BuildMemory("id-705");
            memory.Tags = ["preferences"];
            serviceMock.Setup(service => service.GetByTag("preferences", 1, 50))
                .Returns(new PagedResult<NuxAiMemory>([memory], 1, 50, 1, 1));

            MemoryCollectionToolResult result = tools.GetByTag("preferences", serviceMock.Object);
            JsonElement document = JsonSerializer.SerializeToElement(result, serializerOptions);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    document.EnumerateObject().Select(property => property.Name),
                    Is.EqualTo(expectedCollectionProperties));
                Assert.That(
                    document.GetProperty("memories")[0].EnumerateObject().Select(property => property.Name),
                    Is.EqualTo(expectedMemoryProperties));
            }

            serviceMock.Verify(service => service.GetByTag("preferences", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenSummariesByTagResult_WhenSerialisingTheToolResult_ThenTheCamelCaseContractMatchesTheRestShape()
        {
            serviceMock.Setup(service => service.GetSummariesByTag("project", 1, 50))
                .Returns(new PagedResult<NuxAiMemorySummary>([BuildSummary("id-706")], 1, 50, 1, 1));

            MemorySummaryCollectionToolResult result = tools.GetSummariesByTag("project", serviceMock.Object);
            JsonElement document = JsonSerializer.SerializeToElement(result, serializerOptions);

            Assert.That(
                document.EnumerateObject().Select(property => property.Name),
                Is.EqualTo(expectedSummaryCollectionProperties));

            serviceMock.Verify(service => service.GetSummariesByTag("project", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenContentMatch_WhenCallingSearch_ThenMatchingMemoriesAreReturned()
        {
            NuxAiMemory memory = BuildMemory("id-801");
            serviceMock.Setup(service => service.Search("Solaire", 1, 50))
                .Returns(new PagedResult<NuxAiMemory>([memory], 1, 50, 1, 1));

            MemoryCollectionToolResult result = tools.Search("Solaire", serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Memories.Select(item => item.Id), Is.EqualTo(["id-801"]));
                Assert.That(result.Count, Is.EqualTo(1));
                Assert.That(result.TotalCount, Is.EqualTo(1));
                Assert.That(result.HasMore, Is.False);
            }

            serviceMock.Verify(service => service.Search("Solaire", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenSummaryMatch_WhenCallingSearch_ThenMatchingMemoriesAreReturned()
        {
            NuxAiMemory memory = BuildMemory("id-802");
            memory.Summary = "Sun-praising knight.";
            serviceMock.Setup(service => service.Search("praising", 1, 50))
                .Returns(new PagedResult<NuxAiMemory>([memory], 1, 50, 1, 1));

            MemoryCollectionToolResult result = tools.Search("praising", serviceMock.Object);

            Assert.That(result.Memories.Single().Summary, Is.EqualTo("Sun-praising knight."));
            serviceMock.Verify(service => service.Search("praising", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenTagMatch_WhenCallingSearch_ThenMatchingMemoriesAreReturned()
        {
            NuxAiMemory memory = BuildMemory("id-803");
            memory.Tags = ["preferences"];
            serviceMock.Setup(service => service.Search("pref", 1, 50))
                .Returns(new PagedResult<NuxAiMemory>([memory], 1, 50, 1, 1));

            MemoryCollectionToolResult result = tools.Search("pref", serviceMock.Object);

            Assert.That(result.Memories.Single().Tags, Is.EqualTo(["preferences"]));
            serviceMock.Verify(service => service.Search("pref", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenMixedCasePattern_WhenCallingSearch_ThenThePatternIsForwardedUnchanged()
        {
            serviceMock.Setup(service => service.Search("sOlAiRe", 1, 50))
                .Returns(new PagedResult<NuxAiMemory>([BuildMemory("id-804")], 1, 50, 1, 1));

            MemoryCollectionToolResult result = tools.Search("sOlAiRe", serviceMock.Object);

            Assert.That(result.Count, Is.EqualTo(1));
            serviceMock.Verify(service => service.Search("sOlAiRe", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenContentOnlyMatch_WhenCallingSearchSummaries_ThenNoResultIsReturned()
        {
            serviceMock.Setup(service => service.SearchSummaries("content-only", 1, 50))
                .Returns(new PagedResult<NuxAiMemorySummary>([], 1, 50, 0, 0));

            MemorySummaryCollectionToolResult result = tools.SearchSummaries("content-only", serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Summaries, Is.Empty);
                Assert.That(result.Count, Is.Zero);
                Assert.That(result.TotalCount, Is.Zero);
                Assert.That(result.HasMore, Is.False);
            }

            serviceMock.Verify(service => service.SearchSummaries("content-only", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenSummaryOrTagMatch_WhenCallingSearchSummaries_ThenMatchingSummariesAreReturned()
        {
            NuxAiMemorySummary summary = BuildSummary("id-805");
            summary.Tags = ["preferences"];
            serviceMock.Setup(service => service.SearchSummaries("pref", 1, 50))
                .Returns(new PagedResult<NuxAiMemorySummary>([summary], 1, 50, 1, 1));

            MemorySummaryCollectionToolResult result = tools.SearchSummaries("pref", serviceMock.Object);

            MemorySummaryToolResult item = result.Summaries.Single();
            JsonElement document = JsonSerializer.SerializeToElement(result, serializerOptions);
            JsonElement serialisedItem = document.GetProperty("summaries")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(item.Id, Is.EqualTo("id-805"));
                Assert.That(item.Summary, Is.EqualTo(summary.Summary));
                Assert.That(item.Tags, Is.EqualTo(["preferences"]));
                Assert.That(serialisedItem.TryGetProperty("content", out _), Is.False);
                Assert.That(serialisedItem.TryGetProperty("source", out _), Is.False);
                Assert.That(serialisedItem.TryGetProperty("confidence", out _), Is.False);
            }

            serviceMock.Verify(service => service.SearchSummaries("pref", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [TestCase("(")]
        [TestCase("[a-")]
        [TestCase("a{2,1}")]
        public void GivenInvalidRegex_WhenCallingSearchOrSearchSummaries_ThenTheToolFailsWithoutAServiceCall(
            string pattern)
        {
            Assert.Multiple(() =>
            {
                Assert.That(
                    () => tools.Search(pattern, serviceMock.Object),
                    Throws.InstanceOf<ArgumentException>());
                Assert.That(
                    () => tools.SearchSummaries(pattern, serviceMock.Object),
                    Throws.InstanceOf<ArgumentException>());
            });
            serviceMock.VerifyNoOtherCalls();
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        public void GivenEmptyOrBlankPattern_WhenCallingSearchOrSearchSummaries_ThenTheToolFails(
            string? pattern)
        {
            Assert.Multiple(() =>
            {
                Assert.That(
                    () => tools.Search(pattern!, serviceMock.Object),
                    Throws.InstanceOf<ArgumentException>());
                Assert.That(
                    () => tools.SearchSummaries(pattern!, serviceMock.Object),
                    Throws.InstanceOf<ArgumentException>());
            });
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPatternAtTheConfiguredMaximumLength_WhenCallingSearch_ThenTheToolAcceptsIt()
        {
            MemoryLimits limits = new();
            MemoryTools searchTools = new(limits);
            string pattern = new('a', limits.MaxSearchPatternLength);
            serviceMock.Setup(service => service.Search(pattern, 1, limits.DefaultPageSize))
                .Returns(new PagedResult<NuxAiMemory>([], 1, limits.DefaultPageSize, 0, 0));

            MemoryCollectionToolResult result = searchTools.Search(pattern, serviceMock.Object);

            Assert.That(result.Memories, Is.Empty);
            serviceMock.Verify(service => service.Search(pattern, 1, limits.DefaultPageSize), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPatternAboveDefaultMaximumLength_WhenCallingSearch_ThenTheToolFails()
        {
            string pattern = new('a', 257);

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => tools.Search(pattern, serviceMock.Object),
                    Throws.InstanceOf<ArgumentException>());
                Assert.That(
                    () => tools.SearchSummaries(pattern, serviceMock.Object),
                    Throws.InstanceOf<ArgumentException>());
            });
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPatternAboveCustomMaximumLength_WhenCallingSearch_ThenTheToolFails()
        {
            MemoryTools customTools = new(new MemoryLimits { MaxSearchPatternLength = 8 });
            string pattern = new('a', 9);

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => customTools.Search(pattern, serviceMock.Object),
                    Throws.InstanceOf<ArgumentException>());
                Assert.That(
                    () => customTools.SearchSummaries(pattern, serviceMock.Object),
                    Throws.InstanceOf<ArgumentException>());
            });
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenCatastrophicPattern_WhenCallingSearch_ThenTheToolFailsWithinTheTimeoutBudget()
        {
            string pattern = "(a+)+$";
            ArgumentException failure = new(
                "The search pattern is too expensive to evaluate within the configured match timeout.");
            serviceMock.Setup(service => service.Search(pattern, 1, 50)).Throws(failure);

            Assert.That(
                () => tools.Search(pattern, serviceMock.Object),
                Throws.InstanceOf<ArgumentException>());
            serviceMock.Verify(service => service.Search(pattern, 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenOmittedPagination_WhenCallingSearch_ThenDefaultsAreUsed()
        {
            MemoryLimits limits = new();
            MemoryTools searchTools = new(limits);
            serviceMock.Setup(service => service.Search("Solaire", 1, limits.DefaultPageSize))
                .Returns(new PagedResult<NuxAiMemory>([], 1, limits.DefaultPageSize, 0, 0));

            searchTools.Search("Solaire", serviceMock.Object);

            serviceMock.Verify(service => service.Search("Solaire", 1, limits.DefaultPageSize), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenExplicitPagination_WhenCallingSearch_ThenTheRequestedPageAndMetadataAreReturned()
        {
            NuxAiMemory memory = BuildMemory("id-806");
            serviceMock.Setup(service => service.Search("Solaire", 2, 1))
                .Returns(new PagedResult<NuxAiMemory>([memory], 2, 1, 3, 3));

            MemoryCollectionToolResult result = tools.Search("Solaire", serviceMock.Object, 2, 1);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Page, Is.EqualTo(2));
                Assert.That(result.PageSize, Is.EqualTo(1));
                Assert.That(result.TotalCount, Is.EqualTo(3));
                Assert.That(result.TotalPages, Is.EqualTo(3));
                Assert.That(result.HasMore, Is.True);
                Assert.That(result.NextPage, Is.EqualTo(3));
            }

            serviceMock.Verify(service => service.Search("Solaire", 2, 1), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPageZero_WhenCallingSearch_ThenTheToolFails()
        {
            Assert.That(
                () => tools.Search("Solaire", serviceMock.Object, 0),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPageSizeAboveConfiguredMaximum_WhenCallingSearch_ThenTheToolFails()
        {
            Assert.That(
                () => tools.Search("Solaire", serviceMock.Object, null, 201),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenPageSizeAboveCustomMaximum_WhenCallingSearchSummaries_ThenTheToolFails()
        {
            MemoryTools customTools = new(new MemoryLimits { MaxPageSize = 5 });

            Assert.That(
                () => customTools.SearchSummaries("Solaire", serviceMock.Object, null, 6),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenSearchResult_WhenSerialisingTheToolResult_ThenTheCamelCaseCollectionContractIsPreserved()
        {
            serviceMock.Setup(service => service.Search("Solaire", 1, 50))
                .Returns(new PagedResult<NuxAiMemory>([BuildMemory("id-807")], 1, 50, 1, 1));

            MemoryCollectionToolResult result = tools.Search("Solaire", serviceMock.Object);
            JsonElement document = JsonSerializer.SerializeToElement(result, serializerOptions);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    document.EnumerateObject().Select(property => property.Name),
                    Is.EqualTo(expectedCollectionProperties));
                Assert.That(
                    document.GetProperty("memories")[0].EnumerateObject().Select(property => property.Name),
                    Is.EqualTo(expectedMemoryProperties));
            }

            serviceMock.Verify(service => service.Search("Solaire", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenSearchSummariesResult_WhenSerialisingTheToolResult_ThenTheCamelCaseSummaryContractIsPreserved()
        {
            serviceMock.Setup(service => service.SearchSummaries("Solaire", 1, 50))
                .Returns(new PagedResult<NuxAiMemorySummary>([BuildSummary("id-808")], 1, 50, 1, 1));

            MemorySummaryCollectionToolResult result = tools.SearchSummaries("Solaire", serviceMock.Object);
            JsonElement document = JsonSerializer.SerializeToElement(result, serializerOptions);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    document.EnumerateObject().Select(property => property.Name),
                    Is.EqualTo(expectedSummaryCollectionProperties));
                Assert.That(
                    document.GetProperty("summaries")[0].EnumerateObject().Select(property => property.Name),
                    Is.EqualTo(expectedSummaryProperties));
            }

            serviceMock.Verify(service => service.SearchSummaries("Solaire", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenASearchFailure_WhenCallingSearch_ThenTheSdkReceivesTheOriginalException()
        {
            InvalidOperationException failure = new("Private persistence details.");
            serviceMock.Setup(service => service.Search("Solaire", 1, 50)).Throws(failure);

            Assert.That(
                () => tools.Search("Solaire", serviceMock.Object),
                Throws.Exception.SameAs(failure).And.Not.InstanceOf<McpException>());
            serviceMock.Verify(service => service.Search("Solaire", 1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenAnUnchangedGetAll_WhenCallingSearchTools_ThenBudgetPaginationIsUnaffected()
        {
            serviceMock.Setup(service => service.Get(1, 50))
                .Returns(new PagedResult<NuxAiMemory>([BuildMemory("id-809")], 1, 50, 2, 2));

            MemoryCollectionToolResult result = tools.GetAll(serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.HasMore, Is.True);
                Assert.That(result.NextPage, Is.EqualTo(2));
            }

            serviceMock.Verify(service => service.Get(1, 50), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        private static IEnumerable<IEnumerable<string>> InvalidIds =>
        [
            [],
            [""],
            [" "],
            [","]
        ];

        private static NuxAiMemory BuildMemory(string id) => new()
        {
            Id = id,
            CreatedDateTime = new(2012, 9, 5, 10, 30, 0, TimeSpan.Zero),
            Content = "Solaire of Astora enjoys Dark Souls.",
            Source = "An explicit user request.",
            Confidence = 0.613m
        };

        private static NuxAiMemorySummary BuildSummary(string id) => new()
        {            Id = id,
            CreatedDateTime = new(2012, 9, 5, 10, 30, 0, TimeSpan.Zero),
            Summary = "Solaire of Astora enjoys Dark Souls."
        };

        private static IEnumerable<NuxAiMemorySummary> BuildSummaries(int count)
            => BuildSummaries(count, 20);

        private static IEnumerable<NuxAiMemorySummary> BuildSummaries(
            int count,
            int summaryLength)
        {
            DateTimeOffset timestamp = new(2012, 9, 5, 10, 30, 0, TimeSpan.Zero);
            List<NuxAiMemorySummary> summaries = [];

            for (int index = 0; index < count; index++)
            {
                summaries.Add(new()
                {
                    Id = $"seeded-{index:D2}",
                    CreatedDateTime = timestamp.AddMinutes(-index),
                    Summary = new string('s', summaryLength)
                });
            }

            return summaries;
        }

        private static IEnumerable<NuxAiMemory> BuildSeededMemories(int count)
        {
            DateTimeOffset timestamp = new(2012, 9, 5, 10, 30, 0, TimeSpan.Zero);
            List<NuxAiMemory> memories = [];

            for (int index = 0; index < count; index++)
            {
                memories.Add(new()
                {
                    Id = $"seeded-{index:D2}",
                    CreatedDateTime = timestamp.AddMinutes(-index),
                    Content = new string('c', 400 + (index % 5) * 20),
                    Summary = string.Concat("Summary ", index),
                    Source = "Seeded store.",
                    Confidence = 0.613m
                });
            }

            return memories;
        }
    }
}
