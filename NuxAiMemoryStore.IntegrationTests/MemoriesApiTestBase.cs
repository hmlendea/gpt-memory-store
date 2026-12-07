using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Mvc.Testing;

using NUnit.Framework;

namespace NuxAiMemoryStore.IntegrationTests
{
    public abstract class MemoriesApiTestBase
    {
        private string temporaryDirectory = string.Empty;
        private IntegrationTestApplicationFactory? applicationFactory;
        private HttpClient? client;

        protected static string ApiKey => "integration-test-api-key";

        protected static string JsonMediaType => "application/json";

        protected virtual IEnumerable<KeyValuePair<string, string>> SettingsOverrides => [];

        protected virtual string? InitialStoreContent => null;

        protected IntegrationTestApplicationFactory ApplicationFactory
        {
            get
            {
                if (applicationFactory is null)
                {
                    throw new InvalidOperationException("The applicationFactory field must be initialised by SetUp.");
                }

                return applicationFactory;
            }
        }

        protected HttpClient Client
        {
            get
            {
                if (client is null)
                {
                    throw new InvalidOperationException("The client field must be initialised by SetUp.");
                }

                return client;
            }
        }

        [SetUp]
        public void SetUp()
        {
            temporaryDirectory = Path.Combine(Path.GetTempPath(), $"nuxai-memory-store-{Guid.NewGuid():N}");
            string memoryStorePath = Path.Combine(temporaryDirectory, "nested", "memories.json");

            if (InitialStoreContent is not null)
            {
                string storeDirectory = Path.GetDirectoryName(memoryStorePath)!;
                Directory.CreateDirectory(storeDirectory);
                File.WriteAllText(memoryStorePath, InitialStoreContent);
            }

            applicationFactory = new(memoryStorePath, ApiKey, SettingsOverrides);
            WebApplicationFactoryClientOptions clientOptions = new()
            {
                BaseAddress = new("https://127.0.0.1")
            };
            client = applicationFactory.CreateClient(clientOptions);
        }

        [TearDown]
        public void TearDown()
        {
            client?.Dispose();
            applicationFactory?.Dispose();

            if (Directory.Exists(temporaryDirectory))
            {
                Directory.Delete(temporaryDirectory, true);
            }
        }

        protected Task<HttpResponseMessage> CreateMemoryAsync(
            string content,
            string source,
            decimal confidence)
            => CreateMemoryAsync(content, source, confidence, string.Empty, string.Empty);

        protected Task<HttpResponseMessage> CreateMemoryAsync(
            string content,
            string source,
            decimal confidence,
            string identifier)
            => CreateMemoryAsync(content, source, confidence, string.Empty, identifier, []);

        protected Task<HttpResponseMessage> CreateMemoryWithTagsAsync(
            string content,
            string source,
            decimal confidence,
            IEnumerable<string> tags)
            => CreateMemoryAsync(content, source, confidence, string.Empty, string.Empty, tags);

        protected async Task<HttpResponseMessage> CreateMemoryAsync(
            string content,
            string source,
            decimal confidence,
            string summary,
            string identifier)
            => await CreateMemoryAsync(content, source, confidence, summary, identifier, []);

        private async Task<HttpResponseMessage> CreateMemoryAsync(
            string content,
            string source,
            decimal confidence,
            string summary,
            string identifier,
            IEnumerable<string> tags)
        {
            string requestJson = JsonSerializer.Serialize(new
            {
                id = identifier,
                content,
                summary,
                tags,
                source,
                confidence
            });

            using HttpRequestMessage request = CreateRequest(HttpMethod.Post, "/Memories");
            StringContent requestContent = new(requestJson, Encoding.UTF8, JsonMediaType);
            request.Content = requestContent;
            AddAuthorisation(request);

            return await Client.SendAsync(request);
        }

        protected Task<HttpResponseMessage> UpdateMemoryAsync(
            string identifier,
            string content,
            string source,
            decimal confidence)
            => UpdateMemoryAsync(identifier, content, source, confidence, string.Empty);

        protected Task<HttpResponseMessage> UpdateMemoryWithTagsAsync(
            string identifier,
            string content,
            string source,
            decimal confidence,
            IEnumerable<string> tags)
            => UpdateMemoryAsync(identifier, content, source, confidence, string.Empty, tags);

        protected async Task<HttpResponseMessage> UpdateMemoryAsync(
            string identifier,
            string content,
            string source,
            decimal confidence,
            string summary)
            => await UpdateMemoryAsync(identifier, content, source, confidence, summary, []);

        private async Task<HttpResponseMessage> UpdateMemoryAsync(
            string identifier,
            string content,
            string source,
            decimal confidence,
            string summary,
            IEnumerable<string> tags)
        {
            string requestJson = JsonSerializer.Serialize(new
            {
                id = identifier,
                content,
                summary,
                tags,
                source,
                confidence
            });

            using HttpRequestMessage request = CreateRequest(HttpMethod.Put, "/Memories");
            StringContent requestContent = new(requestJson, Encoding.UTF8, JsonMediaType);
            request.Content = requestContent;
            AddAuthorisation(request);

            return await Client.SendAsync(request);
        }

        protected async Task<JsonDocument> GetMemoriesDocumentAsync()
        {
            using HttpResponseMessage response = await SendAuthenticatedAsync(HttpMethod.Get, "/Memories");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

            return await ReadJsonAsync(response);
        }

        protected async Task<HttpResponseMessage> SendAuthenticatedAsync(
            HttpMethod method,
            string requestUri)
        {
            using HttpRequestMessage request = CreateRequest(method, requestUri);
            AddAuthorisation(request);

            return await Client.SendAsync(request);
        }

        protected static HttpRequestMessage CreateRequest(HttpMethod method, string requestUri)
            => new(method, requestUri);

        protected static void AddAuthorisation(HttpRequestMessage request)
            => request.Headers.Authorization = new("Bearer", ApiKey);

        protected static string ReadRequiredString(JsonElement element, string propertyName)
        {
            string value = element.GetProperty(propertyName).GetString()!;
            Assert.That(value, Is.Not.Null.And.Not.Empty, $"The {propertyName} field must contain text.");

            if (value is null)
            {
                throw new InvalidDataException($"The JSON property '{propertyName}' must not be null.");
            }

            return value;
        }

        protected static void AssertUpdatedMemory(
            JsonElement memory,
            string identifier,
            string createdDateTime)
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(memory.GetProperty("id").GetString(), Is.EqualTo(identifier));
                Assert.That(memory.GetProperty("createdDateTime").GetString(), Is.EqualTo(createdDateTime));
                Assert.That(
                    DateTimeOffset.TryParse(
                        ReadRequiredString(memory, "updatedDateTime"),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out _));
                Assert.That(memory.GetProperty("content").GetString(), Is.EqualTo("Revised"));
                Assert.That(memory.GetProperty("source").GetString(), Is.EqualTo("revised-source"));
                Assert.That(memory.GetProperty("confidence").GetDecimal(), Is.EqualTo(0.9m));
            }
        }

        protected static async Task AssertResponseAsync(
            HttpResponseMessage response,
            HttpStatusCode expectedStatusCode)
        {
            Assert.That(response.StatusCode, Is.EqualTo(expectedStatusCode));
            string responseContent = await response.Content.ReadAsStringAsync();

            if (Equals(expectedStatusCode, HttpStatusCode.MethodNotAllowed))
            {
                Assert.That(responseContent, Is.Empty);

                return;
            }

            Assert.That(responseContent, Is.Not.Empty);

            if (Equals(response.Content.Headers.ContentType?.MediaType, JsonMediaType) ||
                Equals(response.Content.Headers.ContentType?.MediaType, "application/problem+json"))
            {
                using JsonDocument document = JsonDocument.Parse(responseContent);
                Assert.That(document.RootElement.ValueKind, Is.EqualTo(JsonValueKind.Object));
            }
        }

        protected static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response)
        {
            string responseContent = await response.Content.ReadAsStringAsync();
            using JsonDocument responseDocument = JsonDocument.Parse(responseContent);

            if (responseDocument.RootElement.TryGetProperty("content", out JsonElement contentElement))
            {
                return JsonDocument.Parse(contentElement.GetRawText());
            }

            return JsonDocument.Parse(responseContent);
        }
    }
}
