using System.Collections.Generic;
using System.Linq;

using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.Service
{
    public sealed class MemorySummaryPageBudget(MemoryLimits limits)
    {
        public PagedResult<NuxAiMemorySummary> Create(
            IEnumerable<NuxAiMemorySummary> summaries,
            int page,
            int pageSize)
        {
            List<NuxAiMemorySummary> orderedSummaries = summaries
                .OrderByDescending(summary => summary.UpdatedDateTime)
                .ThenByDescending(summary => summary.CreatedDateTime)
                .ToList();

            List<List<NuxAiMemorySummary>> pages = [];
            List<NuxAiMemorySummary> currentPage = [];
            int currentCharacters = 0;

            foreach (NuxAiMemorySummary summary in orderedSummaries)
            {
                int recordCharacters = GetRecordCharacters(summary, limits);
                if (currentPage.Count > 0 &&
                    (currentPage.Count >= pageSize ||
                    currentCharacters + recordCharacters > limits.MaxSummaryPageCharacters))
                {
                    pages.Add(currentPage);
                    currentPage = [];
                    currentCharacters = 0;
                }

                currentPage.Add(summary);
                currentCharacters += recordCharacters;
            }

            if (currentPage.Count > 0)
            {
                pages.Add(currentPage);
            }

            IEnumerable<NuxAiMemorySummary> items = [];
            if (page <= pages.Count)
            {
                items = pages[page - 1];
            }

            return new PagedResult<NuxAiMemorySummary>(items, page, pageSize, orderedSummaries.Count, pages.Count);
        }

        private static int GetRecordCharacters(NuxAiMemorySummary summary, MemoryLimits limits)
        {
            int summaryLength = 0;
            if (summary.Summary is not null)
            {
                summaryLength = summary.Summary.Length;
            }

            return summaryLength + limits.RecordMetadataReserveCharacters;
        }
    }
}
