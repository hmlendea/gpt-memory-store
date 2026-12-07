using System;
using System.Collections.Generic;

namespace NuxAiMemoryStore.Mcp.Models
{
    public sealed class MemorySummaryToolResult
    {
        public string Id { get; set; } = string.Empty;

        public DateTimeOffset CreatedDateTime { get; set; }

        public DateTimeOffset? UpdatedDateTime { get; set; }

        public string Summary { get; set; } = string.Empty;

        public IEnumerable<string> Tags { get; set; } = [];
    }
}