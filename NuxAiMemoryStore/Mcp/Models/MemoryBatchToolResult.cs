using System.Collections.Generic;

namespace NuxAiMemoryStore.Mcp.Models
{
    public sealed class MemoryBatchToolResult
    {
        public IEnumerable<MemoryToolResult> Memories { get; set; } = [];

        public int Count { get; set; }

        public IEnumerable<string> MissingIds { get; set; } = [];

        public IEnumerable<string> OmittedIds { get; set; } = [];
    }
}
