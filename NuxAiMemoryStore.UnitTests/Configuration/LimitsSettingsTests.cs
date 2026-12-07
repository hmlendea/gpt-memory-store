using System;
using System.Collections.Generic;
using System.Globalization;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using NUnit.Framework;

using NuxAiMemoryStore.Configuration;
using NuxAiMemoryStore.Service;

namespace NuxAiMemoryStore.UnitTests.Configuration
{
    [TestFixture]
    public sealed class LimitsSettingsTests
    {
        [Test]
        public void GivenNoLimitsConfiguration_WhenBinding_ThenDocumentedDefaultsAreUsed()
        {
            LimitsSettings settings = BindLimits([]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(settings.MaxContentLength, Is.EqualTo(20000));
                Assert.That(settings.MaxSummaryLength, Is.EqualTo(512));
                Assert.That(settings.MaxResponseCharacters, Is.EqualTo(24000));
                Assert.That(settings.MaxFullMemoryPageCharacters, Is.EqualTo(21000));
                Assert.That(settings.MaxSummaryPageCharacters, Is.EqualTo(9000));
                Assert.That(settings.RecordMetadataReserveCharacters, Is.EqualTo(256));
                Assert.That(settings.MaxTagsPerMemory, Is.EqualTo(20));
                Assert.That(settings.MaxTagLength, Is.EqualTo(64));
                Assert.That(settings.DefaultPageSize, Is.EqualTo(50));
                Assert.That(settings.MaxPageSize, Is.EqualTo(200));
                Assert.That(settings.MaxBatchIdentifiers, Is.EqualTo(100));
                Assert.That(settings.MaxSearchPatternLength, Is.EqualTo(256));
                Assert.That(settings.SearchTimeoutMilliseconds, Is.EqualTo(200));
            }
        }

        [Test]
        public void GivenOverriddenLimitsConfiguration_WhenBinding_ThenOverridesAreApplied()
        {
            Dictionary<string, string?> overrides = new()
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

            LimitsSettings settings = BindLimits(overrides);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(settings.MaxContentLength, Is.EqualTo(22000));
                Assert.That(settings.MaxSummaryLength, Is.EqualTo(400));
                Assert.That(settings.MaxResponseCharacters, Is.EqualTo(30000));
                Assert.That(settings.MaxFullMemoryPageCharacters, Is.EqualTo(25000));
                Assert.That(settings.MaxSummaryPageCharacters, Is.EqualTo(10000));
                Assert.That(settings.RecordMetadataReserveCharacters, Is.EqualTo(128));
                Assert.That(settings.MaxTagsPerMemory, Is.EqualTo(15));
                Assert.That(settings.MaxTagLength, Is.EqualTo(48));
                Assert.That(settings.DefaultPageSize, Is.EqualTo(10));
                Assert.That(settings.MaxPageSize, Is.EqualTo(25));
                Assert.That(settings.MaxBatchIdentifiers, Is.EqualTo(50));
                Assert.That(settings.MaxSearchPatternLength, Is.EqualTo(128));
                Assert.That(settings.SearchTimeoutMilliseconds, Is.EqualTo(500));
            }
        }

        [Test]
        [TestCase("LimitsSettings:MaxContentLength")]
        [TestCase("LimitsSettings:MaxSummaryLength")]
        [TestCase("LimitsSettings:MaxResponseCharacters")]
        [TestCase("LimitsSettings:MaxFullMemoryPageCharacters")]
        [TestCase("LimitsSettings:MaxSummaryPageCharacters")]
        [TestCase("LimitsSettings:RecordMetadataReserveCharacters")]
        [TestCase("LimitsSettings:MaxTagsPerMemory")]
        [TestCase("LimitsSettings:MaxTagLength")]
        [TestCase("LimitsSettings:DefaultPageSize")]
        [TestCase("LimitsSettings:MaxPageSize")]
        [TestCase("LimitsSettings:MaxBatchIdentifiers")]
        [TestCase("LimitsSettings:MaxSearchPatternLength")]
        public void GivenNonPositiveLimit_WhenStarting_ThenInvalidOperationExceptionIsThrown(string key)
        {
            Dictionary<string, string?> settings = new()
            {
                [key] = "0"
            };

            AssertConfigurationRejected(settings);
        }

        [Test]
        public void GivenDefaultPageSizeAboveMaxPageSize_WhenStarting_ThenInvalidOperationExceptionIsThrown()
        {
            Dictionary<string, string?> settings = new()
            {
                ["LimitsSettings:DefaultPageSize"] = "400",
                ["LimitsSettings:MaxPageSize"] = "200"
            };

            AssertConfigurationRejected(settings);
        }

        [Test]
        [TestCase(0)]
        [TestCase(5001)]
        public void GivenSearchTimeoutOutsideTheAllowedRange_WhenStarting_ThenInvalidOperationExceptionIsThrown(
            int timeoutMilliseconds)
        {
            Dictionary<string, string?> settings = new()
            {
                ["LimitsSettings:SearchTimeoutMilliseconds"] = timeoutMilliseconds.ToString(CultureInfo.InvariantCulture)
            };

            AssertConfigurationRejected(settings);
        }

        [Test]
        [TestCase("LimitsSettings:MaxFullMemoryPageCharacters")]
        [TestCase("LimitsSettings:MaxSummaryPageCharacters")]
        public void GivenPageOrSummaryBudgetAboveResponseBudget_WhenStarting_ThenInvalidOperationExceptionIsThrown(
            string key)
        {
            Dictionary<string, string?> settings = new()
            {
                [key] = "24001"
            };

            AssertConfigurationRejected(settings);
        }

        [Test]
        public void GivenContentLimitThatCannotFitAPage_WhenStarting_ThenInvalidOperationExceptionIsThrown()
        {
            LimitsSettings defaults = BindLimits([]);
            Dictionary<string, string?> settings = new()
            {
                ["LimitsSettings:MaxContentLength"] = "30000"
            };

            Assert.That(
                defaults.MaxContentLength + defaults.RecordMetadataReserveCharacters,
                Is.LessThanOrEqualTo(defaults.MaxFullMemoryPageCharacters));
            AssertConfigurationRejected(settings);
        }

        [Test]
        public void GivenValidLimitsConfiguration_WhenResolvingServices_ThenASingleMemoryLimitsSnapshotIsResolved()
        {
            IServiceCollection services = new ServiceCollection();
            services.AddConfigurations(BuildConfiguration([]));
            using ServiceProvider provider = services.BuildServiceProvider();

            MemoryLimits first = provider.GetRequiredService<MemoryLimits>();
            MemoryLimits second = provider.GetRequiredService<MemoryLimits>();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(first, Is.SameAs(second));
                Assert.That(provider.GetServices<MemoryLimits>(), Has.Exactly(1).Items);
            }
        }

        private static LimitsSettings BindLimits(IEnumerable<KeyValuePair<string, string?>> settings)
        {
            IConfiguration configuration = BuildConfiguration(settings);
            LimitsSettings limits = new();
            configuration.Bind(nameof(LimitsSettings), limits);

            return limits;
        }

        private static IConfiguration BuildConfiguration(IEnumerable<KeyValuePair<string, string?>> settings) => new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        private static void AssertConfigurationRejected(IEnumerable<KeyValuePair<string, string?>> settings)
        {
            IServiceCollection services = new ServiceCollection();

            Assert.That(
                () => services.AddConfigurations(BuildConfiguration(settings)),
                Throws.TypeOf<InvalidOperationException>());
        }
    }
}