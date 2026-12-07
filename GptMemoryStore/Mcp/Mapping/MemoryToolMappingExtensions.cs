using System.Linq;

using GptMemoryStore.Mcp.Models;
using GptMemoryStore.Service.Models;

namespace GptMemoryStore.Mcp.Mapping
{
    internal static class MemoryToolMappingExtensions
    {
        internal static MemoryToolResult ToDataObject(this GptMemory memory) => new()
        {
            Id = memory.Id,
            CreatedDateTime = memory.CreatedDateTime,
            UpdatedDateTime = memory.UpdatedDateTime,
            Content = memory.Content,
            Summary = memory.Summary,
            Tags = memory.Tags,
            Source = memory.Source,
            Confidence = memory.Confidence
        };

        internal static MemoryCollectionToolResult ToDataObject(this PagedResult<GptMemory> pagedMemories)
        {
            MemoryToolResult[] memories = [.. pagedMemories.Items.Select(memory => memory.ToDataObject())];

            return new()
            {
                Memories = memories,
                Count = memories.Length,
                Page = pagedMemories.Page,
                PageSize = pagedMemories.PageSize,
                TotalCount = pagedMemories.TotalCount,
                TotalPages = pagedMemories.TotalPages,
                HasMore = pagedMemories.HasMore,
                NextPage = pagedMemories.NextPage
            };
        }

        internal static MemoryTagsToolResult ToDataObject(this PagedResult<string> pagedTags)
        {
            string[] tags = [.. pagedTags.Items];

            return new()
            {
                Tags = tags,
                Count = tags.Length,
                Page = pagedTags.Page,
                PageSize = pagedTags.PageSize,
                TotalCount = pagedTags.TotalCount,
                TotalPages = pagedTags.TotalPages,
                HasMore = pagedTags.HasMore,
                NextPage = pagedTags.NextPage
            };
        }
    }
}
