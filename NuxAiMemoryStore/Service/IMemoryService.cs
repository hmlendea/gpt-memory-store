using System.Collections.Generic;

using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.Service
{
    public interface IMemoryService
    {
        public void Create(NuxAiMemory memory);

        public NuxAiMemory Get(string id);

        public MemoryBatchResult Get(IEnumerable<string> ids);

        public IEnumerable<NuxAiMemory> Get();

        public PagedResult<NuxAiMemory> Get(int page, int pageSize);

        public PagedResult<NuxAiMemorySummary> GetSummaries(int page, int pageSize);

        public PagedResult<NuxAiMemory> GetByTag(string tag, int page, int pageSize);

        public PagedResult<NuxAiMemorySummary> GetSummariesByTag(
            string tag,
            int page,
            int pageSize);

        public PagedResult<string> GetTags(int page, int pageSize);

        public PagedResult<NuxAiMemory> Search(string pattern, int page, int pageSize);

        public PagedResult<NuxAiMemorySummary> SearchSummaries(
            string pattern,
            int page,
            int pageSize);

        public void Update(NuxAiMemory memory);

        public void Delete(string id);
    }
}
