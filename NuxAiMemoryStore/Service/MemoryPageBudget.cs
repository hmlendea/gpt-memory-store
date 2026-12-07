using System;
using System.Collections.Generic;
using System.Linq;

using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.Service
{
    public sealed class MemoryPageBudget(MemoryLimits limits)
    {
        public PagedResult<NuxAiMemory> Create(
            IEnumerable<NuxAiMemory> memories,
            int page,
            int pageSize)
        {
            List<NuxAiMemory> orderedMemories = memories
                .OrderByDescending(memory => memory.UpdatedDateTime)
                .ThenByDescending(memory => memory.CreatedDateTime)
                .ToList();

            List<List<NuxAiMemory>> pages = [];
            List<NuxAiMemory> currentPage = [];
            int currentCharacters = 0;

            foreach (NuxAiMemory memory in orderedMemories)
            {
                int recordCharacters = GetRecordCharacters(memory, limits);
                if (currentPage.Count > 0 &&
                    (currentPage.Count >= pageSize ||
                    currentCharacters + recordCharacters > limits.MaxFullMemoryPageCharacters))
                {
                    pages.Add(currentPage);
                    currentPage = [];
                    currentCharacters = 0;
                }

                currentPage.Add(memory);
                currentCharacters += recordCharacters;
            }

            if (currentPage.Count > 0)
            {
                pages.Add(currentPage);
            }

            IEnumerable<NuxAiMemory> items = [];
            if (page <= pages.Count)
            {
                items = pages[page - 1];
            }

            return new PagedResult<NuxAiMemory>(items, page, pageSize, orderedMemories.Count, pages.Count);
        }

        private static int GetRecordCharacters(NuxAiMemory memory, MemoryLimits limits)
        {
            int contentLength = 0;
            if (memory.Content is not null)
            {
                contentLength = memory.Content.Length;
            }

            return contentLength + limits.RecordMetadataReserveCharacters;
        }
    }
}
