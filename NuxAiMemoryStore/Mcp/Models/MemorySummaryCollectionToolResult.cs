using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace NuxAiMemoryStore.Mcp.Models
{
    public sealed class MemorySummaryCollectionToolResult
    {
        public IEnumerable<MemorySummaryToolResult> Summaries { get; set; } = [];

        public int Count { get; set; }

        public int Page { get; set; }

        public int PageSize { get; set; }

        public int TotalCount { get; set; }

        public int TotalPages { get; set; }

        public bool HasMore { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public int? NextPage { get; set; }
    }
}