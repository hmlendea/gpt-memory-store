using System;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using ModelContextProtocol.AspNetCore;

using NuciDAL.DependencyInjection;

using NuciLog;
using NuciLog.Configuration;
using NuciLog.Core;

using NuxAiMemoryStore.Configuration;
using NuxAiMemoryStore.DataAccess.DataObjects;
using NuxAiMemoryStore.Mcp;
using NuxAiMemoryStore.Service;

namespace NuxAiMemoryStore
{
    public static class ServiceCollectionExtensions
    {
        private static string memoryStorePath = string.Empty;

        public static IServiceCollection AddConfigurations(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            DataStoreSettings dataStoreSettings = new();
            SecuritySettings securitySettings = new();
            LimitsSettings limitsSettings = new();
            MemorySettings memorySettings = new();
            NuciLoggerSettings loggingSettings = new();

            configuration.Bind(nameof(DataStoreSettings), dataStoreSettings);
            configuration.Bind(nameof(SecuritySettings), securitySettings);
            configuration.Bind(nameof(LimitsSettings), limitsSettings);
            configuration.Bind(nameof(MemorySettings), memorySettings);
            configuration.Bind(nameof(NuciLoggerSettings), loggingSettings);

            ValidateLimits(limitsSettings);
            ValidateMemorySettings(memorySettings);

            memoryStorePath = dataStoreSettings.MemoryStorePath;

            services.AddSingleton(dataStoreSettings);
            services.AddSingleton(securitySettings);
            services.AddSingleton(memorySettings);
            services.AddSingleton(loggingSettings);
            services.AddSingleton(CreateMemoryLimits(limitsSettings));

            return services;
        }

        public static IServiceCollection AddCustomServices(this IServiceCollection services)
        {
            services
                .AddSingleton<IMemoryService, MemoryService>()
                .AddJsonRepository<NuxAiMemoryDataObject>(() => memoryStorePath)
                .AddSingleton<ILogger, NuciLogger>();

            services.AddMcpServer()
                .WithHttpTransport()
                .WithTools<MemoryTools>()
                .WithRequestFilters(filters => filters.AddListToolsFilter(MemoryLanguageFilter.CreateFilter()));

            return services;
        }

        private static void ValidateLimits(LimitsSettings limits)
        {
            EnsurePositive(limits.MaxContentLength, nameof(LimitsSettings.MaxContentLength));
            EnsurePositive(limits.MaxSummaryLength, nameof(LimitsSettings.MaxSummaryLength));
            EnsurePositive(limits.MaxResponseCharacters, nameof(LimitsSettings.MaxResponseCharacters));
            EnsurePositive(limits.MaxFullMemoryPageCharacters, nameof(LimitsSettings.MaxFullMemoryPageCharacters));
            EnsurePositive(limits.MaxSummaryPageCharacters, nameof(LimitsSettings.MaxSummaryPageCharacters));
            EnsurePositive(limits.RecordMetadataReserveCharacters, nameof(LimitsSettings.RecordMetadataReserveCharacters));
            EnsurePositive(limits.MaxTagsPerMemory, nameof(LimitsSettings.MaxTagsPerMemory));
            EnsurePositive(limits.MaxTagLength, nameof(LimitsSettings.MaxTagLength));
            EnsurePositive(limits.DefaultPageSize, nameof(LimitsSettings.DefaultPageSize));
            EnsurePositive(limits.MaxPageSize, nameof(LimitsSettings.MaxPageSize));
            EnsurePositive(limits.MaxBatchIdentifiers, nameof(LimitsSettings.MaxBatchIdentifiers));
            EnsurePositive(limits.MaxSearchPatternLength, nameof(LimitsSettings.MaxSearchPatternLength));

            if (limits.DefaultPageSize > limits.MaxPageSize)
            {
                throw new InvalidOperationException(
                    "The limitsSettings:DefaultPageSize limit must not exceed limitsSettings:MaxPageSize.");
            }

            if (limits.MaxFullMemoryPageCharacters > limits.MaxResponseCharacters)
            {
                throw new InvalidOperationException(
                    "The limitsSettings:MaxFullMemoryPageCharacters limit must not exceed limitsSettings:MaxResponseCharacters.");
            }

            if (limits.MaxSummaryPageCharacters > limits.MaxResponseCharacters)
            {
                throw new InvalidOperationException(
                    "The limitsSettings:MaxSummaryPageCharacters limit must not exceed limitsSettings:MaxResponseCharacters.");
            }

            if (limits.MaxContentLength + limits.RecordMetadataReserveCharacters > limits.MaxFullMemoryPageCharacters)
            {
                throw new InvalidOperationException(
                    "The limitsSettings:MaxContentLength and limitsSettings:RecordMetadataReserveCharacters limits must fit within limitsSettings:MaxFullMemoryPageCharacters.");
            }

            if (limits.SearchTimeoutMilliseconds < 1 || limits.SearchTimeoutMilliseconds > 5000)
            {
                throw new InvalidOperationException(
                    "The limitsSettings:SearchTimeoutMilliseconds limit must be between 1 and 5000 inclusive.");
            }
        }

        private static void ValidateMemorySettings(MemorySettings settings)
        {
            if (settings.IsLanguageEnforced && string.IsNullOrWhiteSpace(settings.Language))
            {
                throw new InvalidOperationException(
                    "The memorySettings:Language value is required when memorySettings:IsLanguageEnforced is true.");
            }
        }

        private static void EnsurePositive(int value, string name)
        {
            if (value <= 0)
            {
                throw new InvalidOperationException($"The limitsSettings:{name} limit must be greater than zero.");
            }
        }

        private static MemoryLimits CreateMemoryLimits(LimitsSettings settings) => new()
        {
            MaxContentLength = settings.MaxContentLength,
            MaxSummaryLength = settings.MaxSummaryLength,
            MaxResponseCharacters = settings.MaxResponseCharacters,
            MaxFullMemoryPageCharacters = settings.MaxFullMemoryPageCharacters,
            MaxSummaryPageCharacters = settings.MaxSummaryPageCharacters,
            RecordMetadataReserveCharacters = settings.RecordMetadataReserveCharacters,
            MaxTagsPerMemory = settings.MaxTagsPerMemory,
            MaxTagLength = settings.MaxTagLength,
            DefaultPageSize = settings.DefaultPageSize,
            MaxPageSize = settings.MaxPageSize,
            MaxBatchIdentifiers = settings.MaxBatchIdentifiers,
            MaxSearchPatternLength = settings.MaxSearchPatternLength,
            SearchTimeoutMilliseconds = settings.SearchTimeoutMilliseconds
        };
    }
}
