using System.Collections.Generic;
using System.Linq;

using NuciAPI.Responses;
using NuciSecurity.HMAC;

using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.Api.Responses
{
    public sealed class GetMemorySummariesResponse : NuciApiResponseContent
    {
        [HmacOrder(1)]
        public IEnumerable<GetMemorySummaryResponse> Summaries { get; set; }

        [HmacIgnore]
        public int Count
        {
            get
            {
                if (Summaries is null)
                {
                    return 0;
                }

                return Summaries.Count();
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

        public GetMemorySummariesResponse()
        {
        }

        public GetMemorySummariesResponse(PagedResult<NuxAiMemorySummary> pagedSummaries)
        {
            Summaries = pagedSummaries.Items.Select(summary => new GetMemorySummaryResponse(summary));
            Page = pagedSummaries.Page;
            PageSize = pagedSummaries.PageSize;
            TotalCount = pagedSummaries.TotalCount;
            TotalPages = pagedSummaries.TotalPages;
            HasMore = pagedSummaries.HasMore;
            NextPage = pagedSummaries.NextPage;
        }
    }
}
