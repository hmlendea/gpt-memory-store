using System.Collections.Generic;
using System.Linq;

using NuciAPI.Responses;
using NuciSecurity.HMAC;

using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.Api.Responses
{
    public sealed class GetMemoriesBatchResponse : NuciApiResponseContent
    {
        [HmacOrder(1)]
        public IEnumerable<GetMemoryResponse> Memories { get; set; } = [];

        [HmacIgnore]
        public int Count
        {
            get
            {
                return Memories.Count();
            }
        }

        [HmacOrder(2)]
        public IEnumerable<string> MissingIds { get; set; } = [];

        [HmacOrder(3)]
        public IEnumerable<string> OmittedIds { get; set; } = [];

        public GetMemoriesBatchResponse()
        {
        }

        public GetMemoriesBatchResponse(MemoryBatchResult result)
        {
            Memories = result.Memories.Select(memory => new GetMemoryResponse(memory));
            MissingIds = result.MissingIds;
            OmittedIds = result.OmittedIds;
        }
    }
}
