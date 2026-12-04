using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

using ModelContextProtocol;

using Moq;

using NUnit.Framework;

using GptMemoryStore.Mcp;
using GptMemoryStore.Mcp.Models;
using GptMemoryStore.Service;
using GptMemoryStore.Service.Models;

namespace GptMemoryStore.UnitTests.Mcp
{
    [TestFixture]
    public sealed class MemoryToolsTests
    {
        private static readonly JsonSerializerOptions serializerOptions = new(JsonSerializerDefaults.Web);
        private static readonly string[] expectedMemoryProperties =
        [
            "id", "createdDateTime", "updatedDateTime", "content", "summary", "source", "confidence"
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
        public void GivenAnEmptyStore_WhenGettingAll_ThenAnEmptyCollectionAndZeroCountAreReturned()
        {
            serviceMock.Setup(service => service.Get()).Returns([]);

            MemoryCollectionToolResult result = tools.GetAll(serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Memories, Is.Empty);
                Assert.That(result.Count, Is.Zero);
            }

            serviceMock.Verify(service => service.Get(), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenUnorderedMemories_WhenGettingAll_ThenRestOrderingAndCountArePreserved()
        {
            DateTimeOffset timestamp = new(2012, 9, 5, 10, 30, 0, TimeSpan.Zero);
            GptMemory olderCreation = BuildMemory("older-creation");
            GptMemory newerCreation = BuildMemory("newer-creation");
            newerCreation.CreatedDateTime = timestamp.AddDays(1);
            GptMemory olderUpdate = BuildMemory("older-update");
            olderUpdate.UpdatedDateTime = timestamp.AddDays(2);
            GptMemory updatedOlderCreation = BuildMemory("updated-older-creation");
            updatedOlderCreation.UpdatedDateTime = timestamp.AddDays(3);
            GptMemory updatedNewerCreation = BuildMemory("updated-newer-creation");
            updatedNewerCreation.CreatedDateTime = timestamp.AddDays(1);
            updatedNewerCreation.UpdatedDateTime = timestamp.AddDays(3);
            serviceMock.Setup(service => service.Get()).Returns(
            [
                olderCreation, updatedOlderCreation, newerCreation, updatedNewerCreation, olderUpdate
            ]);

            MemoryCollectionToolResult result = tools.GetAll(serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Memories.Select(memory => memory.Id), Is.EqualTo(expectedOrder));
                Assert.That(result.Count, Is.EqualTo(expectedOrder.Length));
            }

            serviceMock.Verify(service => service.Get(), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GivenAMemory_WhenGettingById_ThenEveryFieldIsMapped(bool hasUpdate)
        {
            GptMemory memory = BuildMemory("id-613");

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
            GptMemory memory = BuildMemory("id-613");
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
            GptMemory summarised = BuildMemory("id-613");
            summarised.Summary = "A summary.";
            GptMemory empty = BuildMemory("id-614");
            serviceMock.Setup(service => service.Get()).Returns([summarised, empty]);

            MemoryCollectionToolResult result = tools.GetAll(serviceMock.Object);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(result.Memories.Select(memory => memory.Summary), Is.EqualTo(["A summary.", string.Empty]));
                Assert.That(result.Count, Is.EqualTo(2));
            }

            serviceMock.Verify(service => service.Get(), Times.Once);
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
            serviceMock.Setup(service => service.Get()).Throws(failure);

            Assert.That(
                () => tools.GetAll(serviceMock.Object),
                Throws.Exception.SameAs(failure).And.Not.InstanceOf<McpException>());
            serviceMock.Verify(service => service.Get(), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenValidMemory_WhenAdding_ThenTheCreatedMemoryIsForwardedAndReturned()
        {
            serviceMock.Setup(service => service.Create(It.IsAny<GptMemory>()));

            MemoryToolResult result = tools.Add("Content", "Source", 0.613m, serviceMock.Object);

            Assert.That(result.Content, Is.EqualTo("Content"));
            Assert.That(result.Summary, Is.Empty);
            Assert.That(result.Source, Is.EqualTo("Source"));
            Assert.That(result.Confidence, Is.EqualTo(0.613m));
            serviceMock.Verify(service => service.Create(It.Is<GptMemory>(memory =>
                memory.Content == "Content" && memory.Summary == string.Empty &&
                memory.Source == "Source" && memory.Confidence == 0.613m)), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenSummary_WhenAdding_ThenSummaryIsPersistedAndReturned()
        {
            serviceMock.Setup(service => service.Create(It.IsAny<GptMemory>()));

            MemoryToolResult result = tools.Add("Content", "Source", 0.613m, serviceMock.Object, "A summary.");

            Assert.That(result.Summary, Is.EqualTo("A summary."));
            serviceMock.Verify(service => service.Create(It.Is<GptMemory>(memory =>
                memory.Summary == "A summary.")), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenNoSummary_WhenAdding_ThenEmptySummaryIsReturned()
        {
            serviceMock.Setup(service => service.Create(It.IsAny<GptMemory>()));

            MemoryToolResult result = tools.Add("Content", "Source", 0.613m, serviceMock.Object, null);

            Assert.That(result.Summary, Is.Empty);
            serviceMock.Verify(service => service.Create(It.Is<GptMemory>(memory =>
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
            GptMemory updated = BuildMemory("id-613");
            updated.Content = "Updated";
            updated.Summary = "Replacement summary.";
            serviceMock.Setup(service => service.Update(It.IsAny<GptMemory>()));
            serviceMock.Setup(service => service.Get("id-613")).Returns(updated);

            MemoryToolResult result = tools.Update(
                "id-613", "Updated", "Updated source", 0.9m, serviceMock.Object, "Replacement summary.");

            Assert.That(result.Summary, Is.EqualTo("Replacement summary."));
            serviceMock.Verify(service => service.Update(It.Is<GptMemory>(memory =>
                memory.Summary == "Replacement summary.")), Times.Once);
            serviceMock.Verify(service => service.Get("id-613"), Times.Once);
            serviceMock.VerifyNoOtherCalls();
        }

        [Test]
        public void GivenValidMemory_WhenUpdating_ThenValuesAreForwardedAndTheUpdatedRecordIsReturned()
        {
            GptMemory updated = BuildMemory("id-613");
            updated.Content = "Updated";
            updated.Source = "Updated source";
            updated.Confidence = 0.9m;
            serviceMock.Setup(service => service.Update(It.IsAny<GptMemory>()));
            serviceMock.Setup(service => service.Get("id-613")).Returns(updated);

            MemoryToolResult result = tools.Update("id-613", "Updated", "Updated source", 0.9m, serviceMock.Object);

            Assert.That(result.Content, Is.EqualTo("Updated"));
            Assert.That(result.Source, Is.EqualTo("Updated source"));
            Assert.That(result.Confidence, Is.EqualTo(0.9m));
            serviceMock.Verify(service => service.Update(It.Is<GptMemory>(memory =>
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
            GptMemory memory = BuildMemory("id-613");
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

        private static GptMemory BuildMemory(string id) => new()
        {
            Id = id,
            CreatedDateTime = new(2012, 9, 5, 10, 30, 0, TimeSpan.Zero),
            Content = "Solaire of Astora enjoys Dark Souls.",
            Source = "An explicit user request.",
            Confidence = 0.613m
        };
    }
}
