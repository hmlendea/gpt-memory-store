using System.ComponentModel.DataAnnotations;

using NuciAPI.Requests;

namespace NuxAiMemoryStore.Api.Requests
{
    public sealed class GetMemoriesRequest : NuciApiRequest
    {
        [Range(1, int.MaxValue)]
        public int? Page { get; set; }

        public int? PageSize { get; set; }
    }
}
