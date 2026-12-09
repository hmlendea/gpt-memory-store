using System;
using System.Collections.Generic;

using Microsoft.Extensions.DependencyInjection;

using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

using NuxAiMemoryStore.Configuration;

namespace NuxAiMemoryStore.Mcp
{
    public static class MemoryLanguageFilter
    {
        internal static string LanguageMarker => " Always write the stored memory in ";

        public static McpRequestFilter<ListToolsRequestParams, ListToolsResult> CreateFilter()
            => next => async (request, cancellationToken) =>
            {
                ListToolsResult result = await next(request, cancellationToken);

                if (result.Tools is not null &&
                    request.Services?.GetService(typeof(MemorySettings)) is MemorySettings settings)
                {
                    ApplyLanguage(result.Tools, settings);
                }

                return result;
            };

        public static void ApplyLanguage(IEnumerable<Tool> tools, MemorySettings settings)
        {
            foreach (Tool tool in tools)
            {
                if (!IsLanguageSensitiveTool(tool.Name))
                {
                    continue;
                }

                string description = StripLanguage(tool.Description);

                if (settings.IsLanguageEnforced)
                {
                    description += BuildLanguageSentence(tool.Name, settings);
                }

                tool.Description = description;
            }
        }

        private static bool IsLanguageSensitiveTool(string name)
            => string.Equals(name, "memory_add", StringComparison.Ordinal) ||
                string.Equals(name, "memory_get_by_tag", StringComparison.Ordinal) ||
                string.Equals(name, "memory_get_summaries_by_tag", StringComparison.Ordinal) ||
                string.Equals(name, "memory_search", StringComparison.Ordinal) ||
                string.Equals(name, "memory_search_summaries", StringComparison.Ordinal) ||
                string.Equals(name, "memory_update", StringComparison.Ordinal);

        private static string StripLanguage(string? description)
        {
            if (description is null)
            {
                return string.Empty;
            }

            int markerIndex = description.IndexOf(LanguageMarker, StringComparison.Ordinal);

            if (markerIndex < 0)
            {
                return description;
            }

            return description[..markerIndex];
        }

        private static string BuildLanguageSentence(string toolName, MemorySettings settings)
        {
            string language = ResolveLanguage(settings);

            if (string.Equals(toolName, "memory_search", StringComparison.Ordinal) ||
                string.Equals(toolName, "memory_search_summaries", StringComparison.Ordinal))
            {
                return $"{LanguageMarker}{language}, whatever language the user wrote in: search terms must use it.";
            }

            if (string.Equals(toolName, "memory_get_by_tag", StringComparison.Ordinal) ||
                string.Equals(toolName, "memory_get_summaries_by_tag", StringComparison.Ordinal))
            {
                return $"{LanguageMarker}{language}, whatever language the user wrote in: the tag must use it.";
            }

            return $"{LanguageMarker}{language}, whatever language the user wrote in: content, summary, tags and source must all be in it.";
        }

        private static string ResolveLanguage(MemorySettings settings)
        {
            if (string.IsNullOrWhiteSpace(settings.Language))
            {
                return "British English";
            }

            return settings.Language;
        }
    }
}
