using System;
using System.Collections.Generic;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace NuxAiMemoryStore.IntegrationTests
{
    public sealed class IntegrationTestApplicationFactory(
        string memoryStorePath,
        string apiKey) : WebApplicationFactory<Program>
    {
        private readonly Dictionary<string, string> settingsOverrides = new(StringComparer.OrdinalIgnoreCase);

        public IntegrationTestApplicationFactory(
            string memoryStorePath,
            string apiKey,
            IEnumerable<KeyValuePair<string, string>> settingsOverrides)
            : this(memoryStorePath, apiKey)
        {
            foreach (KeyValuePair<string, string> setting in settingsOverrides)
            {
                this.settingsOverrides[setting.Key] = setting.Value;
            }
        }

        public string MemoryStorePath { get; } = memoryStorePath;

        public string ApiKey { get; } = apiKey;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services => services
                .AddSingleton<IStartupFilter, TestServerRemoteIpStartupFilter>());

            builder.ConfigureAppConfiguration((_, configurationBuilder) => configurationBuilder
                .AddInMemoryCollection(CreateSettings()));
        }

        private IEnumerable<KeyValuePair<string, string>> CreateSettings()
        {
            Dictionary<string, string> settings = new(StringComparer.OrdinalIgnoreCase)
            {
                ["SecuritySettings:ApiKey"] = ApiKey,
                ["DataStoreSettings:MemoryStorePath"] = MemoryStorePath,
                ["NuciLoggerSettings:IsFileOutputEnabled"] = "false"
            };

            foreach (KeyValuePair<string, string> setting in settingsOverrides)
            {
                settings[setting.Key] = setting.Value;
            }

            return settings;
        }
    }
}