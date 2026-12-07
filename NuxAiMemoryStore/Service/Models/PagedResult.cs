using System.Collections.Generic;

namespace NuxAiMemoryStore.Service.Models
{
    public sealed class PagedResult<T>
    {
        public IEnumerable<T> Items { get; }

        public int Page { get; }

        public int PageSize { get; }

        public int TotalCount { get; }

        public int TotalPages { get; }

        public bool HasMore { get; }

        public int? NextPage { get; }

        public PagedResult(
            IEnumerable<T> items,
            int page,
            int pageSize,
            int totalCount,
            int totalPages)
        {
            Items = items;
            Page = page;
            PageSize = pageSize;
            TotalCount = totalCount;
            TotalPages = totalPages;
            HasMore = page < totalPages;
            if (HasMore)
            {
                NextPage = page + 1;
            }
        }
    }
}
