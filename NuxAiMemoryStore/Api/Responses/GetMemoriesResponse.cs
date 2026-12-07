using System.Collections.Generic;
using System.Linq;

using NuciAPI.Responses;
using NuciSecurity.HMAC;

using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.Api.Responses
{
    public sealed class GetMemoriesResponse : NuciApiResponseContent
    {
        [HmacOrder(1)]
        public IEnumerable<GetMemoryResponse> Memories { get; set; }

        [HmacIgnore]
        public int Count
        {
            get
            {
                if (Memories is null)
                {
                    return 0;
                }

                return Memories.Count();
            }
        }

        [HmacIgnore]
        public int Page { get; set; }

        [HmacIgnore]
        public int PageSize { get; set; }

        [HmacIgnore]
        public int TotalCount { get; set; }

        [HmacIgnore]
        public int TotalPages { get; set; }

        [HmacIgnore]
        public bool HasMore { get; set; }

        [HmacIgnore]
        public int? NextPage { get; set; }

        public GetMemoriesResponse()
        {
        }

        public GetMemoriesResponse(IEnumerable<NuxAiMemory> memories)
        {
            Memories = memories
                .OrderByDescending(memory => memory.UpdatedDateTime)
                .ThenByDescending(memory => memory.CreatedDateTime)
                .Select(memory => new GetMemoryResponse(memory));
        }

        public GetMemoriesResponse(PagedResult<NuxAiMemory> pagedMemories)
        {
            Memories = pagedMemories.Items.Select(memory => new GetMemoryResponse(memory));
            Page = pagedMemories.Page;
            PageSize = pagedMemories.PageSize;
            TotalCount = pagedMemories.TotalCount;
            TotalPages = pagedMemories.TotalPages;
            HasMore = pagedMemories.HasMore;
            NextPage = pagedMemories.NextPage;
        }
    }
}
