using System;
using System.Collections.Generic;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using NUnit.Framework;

using NuxAiMemoryStore.Configuration;

namespace NuxAiMemoryStore.UnitTests.Configuration
{
    [TestFixture]
    public sealed class MemorySettingsTests
    {
        [Test]
        public void GivenNoMemoryConfiguration_WhenBinding_ThenBritishEnglishIsEnforcedByDefault()
        {
            MemorySettings settings = BindMemory([]);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(settings.Language, Is.EqualTo("British English"));
                Assert.That(settings.IsLanguageEnforced, Is.True);
            }
        }

        [Test]
        public void GivenOverriddenMemoryConfiguration_WhenBinding_ThenOverridesAreApplied()
        {
            Dictionary<string, string?> overrides = new()
            {
                ["MemorySettings:Language"] = "American English",
                ["MemorySettings:IsLanguageEnforced"] = "false"
            };

            MemorySettings settings = BindMemory(overrides);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(settings.Language, Is.EqualTo("American English"));
                Assert.That(settings.IsLanguageEnforced, Is.False);
            }
        }

        [Test]
        public void GivenEnforcementWithoutLanguage_WhenStarting_ThenInvalidOperationExceptionIsThrown()
        {
            Dictionary<string, string?> settings = new()
            {
                ["MemorySettings:IsLanguageEnforced"] = "true",
                ["MemorySettings:Language"] = ""
            };

            Assert.That(
                () => new ServiceCollection().AddConfigurations(BuildConfiguration(settings)),
                Throws.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void GivenDisabledEnforcementWithoutLanguage_WhenStarting_ThenConfigurationIsAccepted()
        {
            Dictionary<string, string?> settings = new()
            {
                ["MemorySettings:IsLanguageEnforced"] = "false",
                ["MemorySettings:Language"] = ""
            };

            IServiceCollection services = new ServiceCollection();

            Assert.That(
                () => services.AddConfigurations(BuildConfiguration(settings)),
                Throws.Nothing);
        }

        private static MemorySettings BindMemory(IEnumerable<KeyValuePair<string, string?>> settings)
        {
            IConfiguration configuration = BuildConfiguration(settings);
            MemorySettings memory = new();
            configuration.Bind(nameof(MemorySettings), memory);

            return memory;
        }

        private static IConfiguration BuildConfiguration(IEnumerable<KeyValuePair<string, string?>> settings) => new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();
    }
}