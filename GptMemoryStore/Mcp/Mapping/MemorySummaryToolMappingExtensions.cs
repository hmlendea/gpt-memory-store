using System.Linq;

using GptMemoryStore.Mcp.Models;
using GptMemoryStore.Service.Models;

namespace GptMemoryStore.Mcp.Mapping
{
    internal static class MemorySummaryToolMappingExtensions
    {
        internal static MemorySummaryToolResult ToDataObject(this GptMemorySummary summary) => new()
        {
            Id = summary.Id,
            CreatedDateTime = summary.CreatedDateTime,
            UpdatedDateTime = summary.UpdatedDateTime,
            Summary = summary.Summary,
            Tags = summary.Tags
        };

        internal static MemorySummaryCollectionToolResult ToDataObject(
            this PagedResult<GptMemorySummary> pagedSummaries)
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