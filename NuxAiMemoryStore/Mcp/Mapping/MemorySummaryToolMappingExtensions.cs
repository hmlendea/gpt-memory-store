using System.Linq;

using NuxAiMemoryStore.Mcp.Models;
using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.Mcp.Mapping
{
    internal static class MemorySummaryToolMappingExtensions
    {
        internal static MemorySummaryToolResult ToDataObject(this NuxAiMemorySummary summary) => new()
        {
            Id = summary.Id,
            CreatedDateTime = summary.CreatedDateTime,
            UpdatedDateTime = summary.UpdatedDateTime,
            Summary = summary.Summary,
            Tags = summary.Tags
        };

        internal static MemorySummaryCollectionToolResult ToDataObject(
            this PagedResult<NuxAiMemorySummary> pagedSummaries)
        {
            MemorySummaryToolResult[] summaries =
                [.. pagedSummaries.Items.Select(summary => summary.ToDataObject())];

            return new()
            {
                Summaries = summaries,
                Count = summaries.Length,
                Page = pagedSummaries.Page,
                PageSize = pagedSummaries.PageSize,
                TotalCount = pagedSummaries.TotalCount,
                TotalPages = pagedSummaries.TotalPages,
                HasMore = pagedSummaries.HasMore,
                NextPage = pagedSummaries.NextPage
            };
        }
    }
}