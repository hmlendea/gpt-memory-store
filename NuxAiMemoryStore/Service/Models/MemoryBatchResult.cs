using System.Collections.Generic;

namespace NuxAiMemoryStore.Service.Models
{
    public sealed class MemoryBatchResult
    {
        public IEnumerable<NuxAiMemory> Memories { get; set; } = [];

        public IEnumerable<string> MissingIds { get; set; } = [];

        public IEnumerable<string> OmittedIds { get; set; } = [];
    }
}
