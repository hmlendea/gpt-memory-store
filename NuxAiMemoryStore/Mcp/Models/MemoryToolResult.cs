using System;
using System.Collections.Generic;

namespace NuxAiMemoryStore.Mcp.Models
{
    public sealed class MemoryToolResult
    {
        public string Id { get; set; } = string.Empty;

        public DateTimeOffset CreatedDateTime { get; set; }

        public DateTimeOffset? UpdatedDateTime { get; set; }

        public string Content { get; set; } = string.Empty;

        public string Summary { get; set; } = string.Empty;

        public IEnumerable<string> Tags { get; set; } = [];

        public string Source { get; set; } = string.Empty;

        public decimal Confidence { get; set; }
    }
}
