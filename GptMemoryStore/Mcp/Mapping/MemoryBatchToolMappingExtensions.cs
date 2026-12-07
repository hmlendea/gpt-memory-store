using System.Linq;

using GptMemoryStore.Mcp.Models;
using GptMemoryStore.Service.Models;

namespace GptMemoryStore.Mcp.Mapping
{
    internal static class MemoryBatchToolMappingExtensions
    {
        internal static MemoryBatchToolResult ToDataObject(this MemoryBatchResult result)
        {
            MemoryToolResult[] memories = [.. result.Memories.Select(memory => memory.ToDataObject())];

            return new()
            {
                Memories = memories,
                Count = memories.Length,
                MissingIds = result.MissingIds,
                OmittedIds = result.OmittedIds
            };
        }
    }
}
