using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Mvc.Testing;

using NUnit.Framework;

namespace NuxAiMemoryStore.IntegrationTests
{
    [TestFixture]
    public sealed class MemoriesApiIntegrationTests : MemoriesApiTestBase
    {
        [Test]
        public void GivenMissingStore_WhenStartingApplication_ThenParentDirectoryAndEmptyStoreAreCreated()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(Directory.Exists(Path.GetDirectoryName(ApplicationFactory.MemoryStorePath)));
                Assert.That(File.Exists(ApplicationFactory.MemoryStorePath));
                Assert.That(File.ReadAllText(ApplicationFactory.MemoryStorePath), Is.EqualTo("[]"));
            }
        }

        [Test]
        public async Task GivenNoAuthorisationHeader_WhenGettingMemories_ThenServerErrorResponseIsReturned()
        {
            using HttpResponseMessage response = await Client.GetAsync("/Memories");

            await AssertResponseAsync(response, HttpStatusCode.InternalServerError);
        }

        [Test]
        public async Task GivenIncorrectApiKey_WhenGettingMemories_ThenServerErrorResponseIsReturned()
        {
            using HttpRequestMessage request = CreateRequest(HttpMethod.Get, "/Memories");
            request.Headers.Authorization = new("Bearer", "incorrect-api-key");

            using HttpResponseMessage response = await Client.SendAsync(request);

            await AssertResponseAsync(response, HttpStatusCode.InternalServerError);
        }

        [Test]
        public async Task GivenBearerApiKey_WhenGettingMemories_ThenRequestIsAccepted()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories");

            await AssertResponseAsync(response, HttpStatusCode.OK);
        }

        [Test]
        public async Task GivenRawApiKey_WhenGettingMemories_ThenRequestIsAccepted()
        {
            using HttpRequestMessage request = CreateRequest(HttpMethod.Get, "/Memories");
            request.Headers.TryAddWithoutValidation("Authorization", ApiKey);

            using HttpResponseMessage response = await Client.SendAsync(request);

            await AssertResponseAsync(response, HttpStatusCode.OK);
        }

        [Test]
        public async Task GivenEmptyStore_WhenGettingMemories_ThenEmptySuccessResponseIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories");
            using JsonDocument document = await ReadJsonAsync(response);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(0));
                Assert.That(document.RootElement.GetProperty("memories").GetArrayLength(), Is.EqualTo(0));
            }
        }

        [Test]
        public async Task GivenValidMemory_WhenCreating_ThenSuccessResponseIsReturned()
        {
            using HttpResponseMessage response = await CreateMemoryAsync(
                "The user prefers concise responses.",
                "profile",
                0.95m);

            await AssertResponseAsync(response, HttpStatusCode.OK);
        }

        [Test]
        public async Task GivenValidMemory_WhenCreating_ThenMemoryIsPersistedAndReturned()
        {
            using HttpResponseMessage response = await CreateMemoryAsync("Persistent content", "integration", 0.75m);

            using JsonDocument document = await GetMemoriesDocumentAsync();
            JsonElement memory = document.RootElement.GetProperty("memories")[0];

            await AssertResponseAsync(response, HttpStatusCode.OK);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(memory.GetProperty("content").GetString(), Is.EqualTo("Persistent content"));
                Assert.That(memory.GetProperty("source").GetString(), Is.EqualTo("integration"));
                Assert.That(memory.GetProperty("confidence").GetDecimal(), Is.EqualTo(0.75m));
                Assert.That(Guid.TryParse(ReadRequiredString(memory, "id"), out _));
                Assert.That(
                    DateTimeOffset.TryParse(
                        ReadRequiredString(memory, "createdDateTime"),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out _));
                Assert.That(memory.GetProperty("updatedDateTime").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }
        }

        [Test]
        public async Task GivenClientSuppliedIdentifier_WhenCreating_ThenGeneratedIdentifierIsUsed()
        {
            using HttpResponseMessage response = await CreateMemoryAsync(
                "Generated identifier content",
                "integration",
                0.5m,
                "client-supplied-id");

            using JsonDocument document = await GetMemoriesDocumentAsync();
            string identifier = ReadRequiredString(document.RootElement.GetProperty("memories")[0], "id");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(Guid.TryParse(identifier, out _));
                Assert.That(identifier, Is.Not.EqualTo("client-supplied-id"));
            }
        }

        [TestCase(0)]
        [TestCase(0.5)]
        [TestCase(1)]
        public async Task GivenBoundaryConfidence_WhenCreating_ThenConfidenceIsPreserved(double confidenceAsDouble)
        {
            decimal confidence = (decimal)confidenceAsDouble;

            using HttpResponseMessage response = await CreateMemoryAsync("Boundary content", "boundary", confidence);

            using JsonDocument document = await GetMemoriesDocumentAsync();

            await AssertResponseAsync(response, HttpStatusCode.OK);
            Assert.That(
                document.RootElement.GetProperty("memories")[0].GetProperty("confidence").GetDecimal(),
                Is.EqualTo(confidence));
        }

        [Test]
        public async Task GivenEmptyTextFields_WhenCreating_ThenValuesArePersisted()
        {
            using HttpResponseMessage response = await CreateMemoryAsync(string.Empty, string.Empty, 0m);

            using JsonDocument document = await GetMemoriesDocumentAsync();
            JsonElement memory = document.RootElement.GetProperty("memories")[0];

            await AssertResponseAsync(response, HttpStatusCode.OK);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(memory.GetProperty("content").GetString(), Is.Empty);
                Assert.That(memory.GetProperty("source").GetString(), Is.Empty);
                Assert.That(memory.GetProperty("confidence").GetDecimal(), Is.EqualTo(0m));
            }
        }

        [Test]
        public async Task GivenSeveralMemories_WhenGettingAll_ThenCountAndAllRecordsAreReturned()
        {
            using HttpResponseMessage firstResponse = await CreateMemoryAsync("First", "one", 0.1m);
            using HttpResponseMessage secondResponse = await CreateMemoryAsync("Second", "two", 0.2m);
            using HttpResponseMessage thirdResponse = await CreateMemoryAsync("Third", "three", 0.3m);

            using JsonDocument document = await GetMemoriesDocumentAsync();

            await AssertResponseAsync(firstResponse, HttpStatusCode.OK);
            await AssertResponseAsync(secondResponse, HttpStatusCode.OK);
            await AssertResponseAsync(thirdResponse, HttpStatusCode.OK);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(document.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(3));
                Assert.That(document.RootElement.GetProperty("memories").GetArrayLength(), Is.EqualTo(3));
            }

            string[] expectedContents = ["First", "Second", "Third"];
            Assert.That(
                document.RootElement.GetProperty("memories").EnumerateArray()
                    .Select(memory => ReadRequiredString(memory, "content")),
                Is.EquivalentTo(expectedContents));
        }

        [Test]
        public async Task GivenExistingMemory_WhenGettingByIdentifier_ThenAllFieldsAreReturned()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync("Find me", "lookup", 0.8m);
            using JsonDocument collection = await GetMemoriesDocumentAsync();
            JsonElement originalMemory = collection.RootElement.GetProperty("memories")[0];
            string identifier = ReadRequiredString(originalMemory, "id");

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories/{identifier}");
            using JsonDocument document = await ReadJsonAsync(response);
            JsonElement memory = document.RootElement;

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(memory.GetProperty("id").GetString(), Is.EqualTo(identifier));
                Assert.That(memory.GetProperty("content").GetString(), Is.EqualTo("Find me"));
                Assert.That(memory.GetProperty("source").GetString(), Is.EqualTo("lookup"));
                Assert.That(memory.GetProperty("confidence").GetDecimal(), Is.EqualTo(0.8m));
                Assert.That(
                    memory.GetProperty("createdDateTime").GetString(),
                    Is.EqualTo(ReadRequiredString(originalMemory, "createdDateTime")));
                Assert.That(memory.GetProperty("updatedDateTime").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }
        }

        [Test]
        public async Task GivenUnknownIdentifier_WhenGettingByIdentifier_ThenServerErrorResponseIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories/unknown-id");

            await AssertResponseAsync(response, HttpStatusCode.InternalServerError);
        }

        [Test]
        public async Task GivenExistingMemory_WhenUpdating_ThenAllMutableFieldsAreRevised()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync("Original", "original-source", 0.2m);
            using JsonDocument initialCollection = await GetMemoriesDocumentAsync();
            JsonElement initialMemory = initialCollection.RootElement.GetProperty("memories")[0];
            string identifier = ReadRequiredString(initialMemory, "id");
            string createdDateTime = ReadRequiredString(initialMemory, "createdDateTime");

            using HttpResponseMessage response = await UpdateMemoryAsync(identifier, "Revised", "revised-source", 0.9m);
            using HttpResponseMessage getResponse = await SendAuthenticatedAsync(
                HttpMethod.Get,
                $"/Memories/{identifier}");
            using JsonDocument revisedDocument = await ReadJsonAsync(getResponse);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            }

            AssertUpdatedMemory(revisedDocument.RootElement, identifier, createdDateTime);
        }

        [Test]
        public async Task GivenUnknownIdentifier_WhenUpdating_ThenServerErrorResponseIsReturned()
        {
            using HttpResponseMessage response = await UpdateMemoryAsync("unknown-id", "Revised", "source", 0.5m);

            await AssertResponseAsync(response, HttpStatusCode.InternalServerError);
        }

        [Test]
        public async Task GivenTags_WhenUpdating_ThenPreviousTagsAreReplaced()
        {
            using HttpResponseMessage createResponse = await CreateMemoryWithTagsAsync("Original", "source", 0.9m, ["old", "shared"]);
            using JsonDocument initial = await GetMemoriesDocumentAsync();
            string identifier = ReadRequiredString(initial.RootElement.GetProperty("memories")[0], "id");

            using HttpResponseMessage updateResponse = await UpdateMemoryWithTagsAsync(identifier, "Revised", "source", 0.8m, ["New", "shared"]);
            using HttpResponseMessage getResponse = await SendAuthenticatedAsync(HttpMethod.Get, $"/Memories/{identifier}");
            using JsonDocument document = await ReadJsonAsync(getResponse);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(document.RootElement.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()), Is.EqualTo(["new", "shared"]));
            }
        }

        [Test]
        public async Task GivenTwentyOneTags_WhenCreating_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage response = await CreateMemoryWithTagsAsync(
                "Content",
                "source",
                0.9m,
                Enumerable.Range(1, 21).Select(index => $"tag-{index}"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }

        [Test]
        public async Task GivenOverlongTag_WhenCreating_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage response = await CreateMemoryWithTagsAsync(
                "Content",
                "source",
                0.9m,
                [new string('a', 65)]);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }

        [Test]
        public async Task GivenInvalidTagCharacter_WhenUpdating_ThenBadRequestIsReturnedAndRecordIsUnchanged()
        {
            using HttpResponseMessage createResponse = await CreateMemoryWithTagsAsync("Original", "source", 0.9m, ["valid"]);
            using JsonDocument initial = await GetMemoriesDocumentAsync();
            string identifier = ReadRequiredString(initial.RootElement.GetProperty("memories")[0], "id");

            using HttpResponseMessage updateResponse = await UpdateMemoryWithTagsAsync(identifier, "Changed", "changed", 0.8m, ["invalid tag"]);
            using HttpResponseMessage getResponse = await SendAuthenticatedAsync(HttpMethod.Get, $"/Memories/{identifier}");
            using JsonDocument document = await ReadJsonAsync(getResponse);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(document.RootElement.GetProperty("content").GetString(), Is.EqualTo("Original"));
                Assert.That(document.RootElement.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()), Is.EqualTo(["valid"]));
            }
        }

        [Test]
        public async Task GivenExistingMemory_WhenDeleting_ThenSuccessResponseIsReturnedAndMemoryIsAbsent()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync("Delete me", "delete", 0.4m);
            using JsonDocument collection = await GetMemoriesDocumentAsync();
            string identifier = ReadRequiredString(collection.RootElement.GetProperty("memories")[0], "id");

            using HttpResponseMessage response = await SendAuthenticatedAsync(
                HttpMethod.Delete,
                $"/Memories/{identifier}");
            using JsonDocument remaining = await GetMemoriesDocumentAsync();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(remaining.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(0));
                Assert.That(remaining.RootElement.GetProperty("memories").GetArrayLength(), Is.EqualTo(0));
            }
        }

        [Test]
        public async Task GivenUnknownIdentifier_WhenDeleting_ThenServerErrorResponseIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Delete, "/Memories/unknown-id");

            await AssertResponseAsync(response, HttpStatusCode.InternalServerError);
        }

        [Test]
        public async Task GivenUpdatedAndNeverUpdatedMemories_WhenGettingAll_ThenMostRecentlyUpdatedIsFirst()
        {
            using HttpResponseMessage firstResponse = await CreateMemoryAsync("First", "one", 0.1m);
            using HttpResponseMessage secondResponse = await CreateMemoryAsync("Second", "two", 0.2m);
            using JsonDocument collection = await GetMemoriesDocumentAsync();
            JsonElement firstMemory = collection.RootElement.GetProperty("memories").EnumerateArray()
                .Single(memory => Equals(ReadRequiredString(memory, "content"), "First"));
            string firstIdentifier = ReadRequiredString(firstMemory, "id");

            using HttpResponseMessage updateResponse = await UpdateMemoryAsync(
                firstIdentifier,
                "First revised",
                "one-revised",
                0.3m);

            using JsonDocument revisedCollection = await GetMemoriesDocumentAsync();

            await AssertResponseAsync(updateResponse, HttpStatusCode.OK);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(revisedCollection.RootElement.GetProperty("count").GetInt32(), Is.EqualTo(2));
                Assert.That(
                    revisedCollection.RootElement.GetProperty("memories")[0].GetProperty("id").GetString(),
                    Is.EqualTo(firstIdentifier));
            }
        }

        [Test]
        public async Task GivenMalformedJson_WhenCreating_ThenBadRequestIsReturned()
        {
            using HttpRequestMessage request = CreateRequest(HttpMethod.Post, "/Memories");
            StringContent requestContent = new("{ invalid", Encoding.UTF8, JsonMediaType);
            request.Content = requestContent;
            AddAuthorisation(request);

            using HttpResponseMessage response = await Client.SendAsync(request);

            await AssertResponseAsync(response, HttpStatusCode.BadRequest);
        }

        [Test]
        public async Task GivenMissingRequestBody_WhenCreating_ThenUnsupportedMediaTypeIsReturned()
        {
            using HttpRequestMessage request = CreateRequest(HttpMethod.Post, "/Memories");
            AddAuthorisation(request);

            using HttpResponseMessage response = await Client.SendAsync(request);

            await AssertResponseAsync(response, HttpStatusCode.UnsupportedMediaType);
        }

        [Test]
        public async Task GivenUnsupportedMethod_WhenAccessingMemories_ThenMethodNotAllowedIsReturned()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Patch, "/Memories");

            await AssertResponseAsync(response, HttpStatusCode.MethodNotAllowed);
        }

        [Test]
        public async Task GivenTrailingSlash_WhenGettingMemories_ThenRequestIsAccepted()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories/");

            await AssertResponseAsync(response, HttpStatusCode.OK);
        }

        [Test]
        public async Task GivenSummary_WhenCreatingAndGetting_ThenSummaryIsReturned()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync(
                "Content",
                "source",
                0.9m,
                "A short summary.",
                string.Empty);
            using JsonDocument document = await GetMemoriesDocumentAsync();

            await AssertResponseAsync(createResponse, HttpStatusCode.OK);
            Assert.That(document.RootElement.GetProperty("memories")[0].GetProperty("summary").GetString(), Is.EqualTo("A short summary."));
        }

        [Test]
        public async Task GivenNoSummary_WhenCreating_ThenSummaryIsEmpty()
        {
            using HttpResponseMessage response = await CreateMemoryAsync("Content", "source", 0.9m);
            using JsonDocument document = await GetMemoriesDocumentAsync();

            await AssertResponseAsync(response, HttpStatusCode.OK);
            Assert.That(document.RootElement.GetProperty("memories")[0].GetProperty("summary").GetString(), Is.Empty);
        }

        [Test]
        public async Task GivenTags_WhenCreatingAndGettingById_ThenTagsAreReturnedNormalised()
        {
            using HttpResponseMessage createResponse = await CreateMemoryWithTagsAsync(
                "Tagged content",
                "source",
                0.9m,
                ["Project", " project ", "MCP"]);
            using JsonDocument collection = await GetMemoriesDocumentAsync();
            string identifier = ReadRequiredString(collection.RootElement.GetProperty("memories")[0], "id");
            using HttpResponseMessage getResponse = await SendAuthenticatedAsync(HttpMethod.Get, $"/Memories/{identifier}");
            using JsonDocument document = await ReadJsonAsync(getResponse);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(createResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(getResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(document.RootElement.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()), Is.EqualTo(["project", "mcp"]));
            }
        }

        [Test]
        public async Task GivenNoTags_WhenCreating_ThenEmptyTagArrayIsReturned()
        {
            using HttpResponseMessage response = await CreateMemoryAsync("Content", "source", 0.9m);
            using JsonDocument document = await GetMemoriesDocumentAsync();

            await AssertResponseAsync(response, HttpStatusCode.OK);
            Assert.That(document.RootElement.GetProperty("memories")[0].GetProperty("tags").GetArrayLength(), Is.Zero);
        }

        [Test]
        public async Task GivenSummaryAtDefaultMaximum_WhenCreating_ThenSuccessIsReturned()
        {
            using HttpResponseMessage response = await CreateMemoryAsync("Content", "source", 0.9m, new string('s', 512), string.Empty);

            await AssertResponseAsync(response, HttpStatusCode.OK);
        }

        [Test]
        public async Task GivenSummaryAboveDefaultMaximum_WhenCreating_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage response = await CreateMemoryAsync("Content", "source", 0.9m, new string('s', 513), string.Empty);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }

        [Test]
        public async Task GivenContentAtDefaultMaximum_WhenCreating_ThenSuccessIsReturned()
        {
            using HttpResponseMessage response = await CreateMemoryAsync(new string('c', 20000), "source", 0.9m);

            await AssertResponseAsync(response, HttpStatusCode.OK);
        }

        [Test]
        public async Task GivenContentAboveDefaultMaximum_WhenCreating_ThenBadRequestIsReturned()
        {
            using HttpResponseMessage response = await CreateMemoryAsync(new string('c', 20001), "source", 0.9m);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }

        [Test]
        public async Task GivenSummaryAboveMaximum_WhenUpdating_ThenBadRequestIsReturnedAndRecordIsUnchanged()
        {
            using HttpResponseMessage createResponse = await CreateMemoryAsync("Original", "source", 0.9m, "Original summary.", string.Empty);
            using JsonDocument initial = await GetMemoriesDocumentAsync();
            string identifier = ReadRequiredString(initial.RootElement.GetProperty("memories")[0], "id");

            using HttpResponseMessage updateResponse = await UpdateMemoryAsync(identifier, "Changed", "changed", 0.8m, new string('s', 513));
            using JsonDocument current = await GetMemoriesDocumentAsync();
            JsonElement memory = current.RootElement.GetProperty("memories")[0];

            using (Assert.EnterMultipleScope())
            {
                Assert.That(updateResponse.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(memory.GetProperty("content").GetString(), Is.EqualTo("Original"));
                Assert.That(memory.GetProperty("summary").GetString(), Is.EqualTo("Original summary."));
            }
        }
    }
}
