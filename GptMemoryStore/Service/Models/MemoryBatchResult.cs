using System.Collections.Generic;

namespace GptMemoryStore.Service.Models
{
    public sealed class MemoryBatchResult
    {
        public IEnumerable<GptMemory> Memories { get; set; } = [];

        public IEnumerable<string> MissingIds { get; set; } = [];

        public IEnumerable<string> OmittedIds { get; set; } = [];
    }
}
