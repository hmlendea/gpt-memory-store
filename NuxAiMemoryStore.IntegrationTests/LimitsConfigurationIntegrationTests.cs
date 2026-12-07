using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using NUnit.Framework;

using NuxAiMemoryStore.Service;

namespace NuxAiMemoryStore.IntegrationTests
{
    [TestFixture]
    public sealed class LimitsConfigurationIntegrationTests
    {
        private string temporaryDirectory = string.Empty;

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(temporaryDirectory))
            {
                Directory.Delete(temporaryDirectory, true);
            }
        }

        [Test]
        public void GivenOverriddenResponseBudgetsInConfiguration_WhenValidatingLimits_ThenTheRelationshipsAreRecomputed()
        {
            temporaryDirectory = Path.Combine(Path.GetTempPath(), $"nuxai-memory-store-{Guid.NewGuid():N}");
            string memoryStorePath = Path.Combine(temporaryDirectory, "memories.json");
            Dictionary<string, string> settingsOverrides = new()
            {
                ["LimitsSettings:MaxContentLength"] = "21000"
            };

            using IntegrationTestApplicationFactory applicationFactory = new(
                memoryStorePath,
                "integration-test-api-key",
                settingsOverrides);

            Assert.That(
                () => applicationFactory.CreateClient(new() { BaseAddress = new("https://127.0.0.1") }),
                Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void GivenCustomLimitsInConfiguration_WhenStarting_ThenTheCustomValuesAreUsed()
        {
            temporaryDirectory = Path.Combine(Path.GetTempPath(), $"nuxai-memory-store-{Guid.NewGuid():N}");
            string memoryStorePath = Path.Combine(temporaryDirectory, "memories.json");

            Dictionary<string, string> settingsOverrides = new()
            {
                ["LimitsSettings:MaxContentLength"] = "22000",
                ["LimitsSettings:MaxSummaryLength"] = "400",
                ["LimitsSettings:MaxResponseCharacters"] = "30000",
                ["LimitsSettings:MaxFullMemoryPageCharacters"] = "25000",
                ["LimitsSettings:MaxSummaryPageCharacters"] = "10000",
                ["LimitsSettings:RecordMetadataReserveCharacters"] = "128",
                ["LimitsSettings:MaxTagsPerMemory"] = "15",
                ["LimitsSettings:MaxTagLength"] = "48",
                ["LimitsSettings:DefaultPageSize"] = "10",
                ["LimitsSettings:MaxPageSize"] = "25",
                ["LimitsSettings:MaxBatchIdentifiers"] = "50",
                ["LimitsSettings:MaxSearchPatternLength"] = "128",
                ["LimitsSettings:SearchTimeoutMilliseconds"] = "500"
            };

            using IntegrationTestApplicationFactory applicationFactory = new(
                memoryStorePath,
                "integration-test-api-key",
                settingsOverrides);
            WebApplicationFactoryClientOptions clientOptions = new()
            {
                BaseAddress = new("https://127.0.0.1")
            };
            using HttpClient client = applicationFactory.CreateClient(clientOptions);

            MemoryLimits limits = applicationFactory.Services.GetRequiredService<MemoryLimits>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(limits.MaxContentLength, Is.EqualTo(22000));
                Assert.That(limits.MaxSummaryLength, Is.EqualTo(400));
                Assert.That(limits.MaxResponseCharacters, Is.EqualTo(30000));
                Assert.That(limits.MaxFullMemoryPageCharacters, Is.EqualTo(25000));
                Assert.That(limits.MaxSummaryPageCharacters, Is.EqualTo(10000));
                Assert.That(limits.RecordMetadataReserveCharacters, Is.EqualTo(128));
                Assert.That(limits.MaxTagsPerMemory, Is.EqualTo(15));
                Assert.That(limits.MaxTagLength, Is.EqualTo(48));
                Assert.That(limits.DefaultPageSize, Is.EqualTo(10));
                Assert.That(limits.MaxPageSize, Is.EqualTo(25));
                Assert.That(limits.MaxBatchIdentifiers, Is.EqualTo(50));
                Assert.That(limits.MaxSearchPatternLength, Is.EqualTo(128));
                Assert.That(limits.SearchTimeoutMilliseconds, Is.EqualTo(500));
            }
        }
    }
}