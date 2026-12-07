using System.ComponentModel.DataAnnotations;

using NuciAPI.Requests;

namespace GptMemoryStore.Api.Requests
{
    public sealed class GetMemorySummariesRequest : NuciApiRequest
    {
        [Range(1, int.MaxValue)]
        public int? Page { get; set; }

        public int? PageSize { get; set; }
    }
}
