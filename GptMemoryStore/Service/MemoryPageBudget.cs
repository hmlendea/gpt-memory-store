using System;
using System.Collections.Generic;
using System.Linq;

using GptMemoryStore.Service.Models;

namespace GptMemoryStore.Service
{
    public sealed class MemoryPageBudget(MemoryLimits limits)
    {
        public PagedResult<GptMemory> Create(
            IEnumerable<GptMemory> memories,
            int page,
            int pageSize)
        {
            List<GptMemory> orderedMemories = memories
                .OrderByDescending(memory => memory.UpdatedDateTime)
                .ThenByDescending(memory => memory.CreatedDateTime)
                .ToList();

            List<List<GptMemory>> pages = [];
            List<GptMemory> currentPage = [];
            int currentCharacters = 0;

            foreach (GptMemory memory in orderedMemories)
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

            IEnumerable<GptMemory> items = [];
            if (page <= pages.Count)
            {
                items = pages[page - 1];
            }

            return new PagedResult<GptMemory>(items, page, pageSize, orderedMemories.Count, pages.Count);
        }

        private static int GetRecordCharacters(GptMemory memory, MemoryLimits limits)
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
