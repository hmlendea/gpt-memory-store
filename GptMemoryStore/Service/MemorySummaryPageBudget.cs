using System.Collections.Generic;
using System.Linq;

using GptMemoryStore.Service.Models;

namespace GptMemoryStore.Service
{
    public sealed class MemorySummaryPageBudget(MemoryLimits limits)
    {
        public PagedResult<GptMemorySummary> Create(
            IEnumerable<GptMemorySummary> summaries,
            int page,
            int pageSize)
        {
            List<GptMemorySummary> orderedSummaries = summaries
                .OrderByDescending(summary => summary.UpdatedDateTime)
                .ThenByDescending(summary => summary.CreatedDateTime)
                .ToList();

            List<List<GptMemorySummary>> pages = [];
            List<GptMemorySummary> currentPage = [];
            int currentCharacters = 0;

            foreach (GptMemorySummary summary in orderedSummaries)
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

            IEnumerable<GptMemorySummary> items = [];
            if (page <= pages.Count)
            {
                items = pages[page - 1];
            }

            return new PagedResult<GptMemorySummary>(items, page, pageSize, orderedSummaries.Count, pages.Count);
        }

        private static int GetRecordCharacters(GptMemorySummary summary, MemoryLimits limits)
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
