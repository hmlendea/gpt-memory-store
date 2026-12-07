using System.Collections.Generic;
using System.Linq;

using NuciAPI.Responses;
using NuciSecurity.HMAC;

using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.Api.Responses
{
    public sealed class GetTagsResponse : NuciApiResponseContent
    {
        [HmacOrder(1)]
        public IEnumerable<string> Tags { get; set; }

        [HmacIgnore]
        public int Count
        {
            get
            {
                if (Tags is null)
                {
                    return 0;
                }

                return Tags.Count();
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

        public GetTagsResponse()
        {
        }

        public GetTagsResponse(PagedResult<string> pagedTags)
        {
            Tags = pagedTags.Items;
            Page = pagedTags.Page;
            PageSize = pagedTags.PageSize;
            TotalCount = pagedTags.TotalCount;
            TotalPages = pagedTags.TotalPages;
            HasMore = pagedTags.HasMore;
            NextPage = pagedTags.NextPage;
        }
    }
}
