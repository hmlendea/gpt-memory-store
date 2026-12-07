using System.Collections.Generic;

using GptMemoryStore.Service.Models;

namespace GptMemoryStore.Service
{
    public interface IMemoryService
    {
        public void Create(GptMemory memory);

        public GptMemory Get(string id);

        public MemoryBatchResult Get(IEnumerable<string> ids);

        public IEnumerable<GptMemory> Get();

        public PagedResult<GptMemory> Get(int page, int pageSize);

        public PagedResult<GptMemorySummary> GetSummaries(int page, int pageSize);

        public PagedResult<GptMemory> GetByTag(string tag, int page, int pageSize);

        public PagedResult<GptMemorySummary> GetSummariesByTag(
            string tag,
            int page,
            int pageSize);

        public PagedResult<string> GetTags(int page, int pageSize);

        public PagedResult<GptMemory> Search(string pattern, int page, int pageSize);

        public PagedResult<GptMemorySummary> SearchSummaries(
            string pattern,
            int page,
            int pageSize);

        public void Update(GptMemory memory);

        public void Delete(string id);
    }
}
