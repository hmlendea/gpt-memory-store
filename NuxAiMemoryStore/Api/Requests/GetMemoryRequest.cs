using NuciAPI.Requests;

namespace NuxAiMemoryStore.Api.Requests
{
    public sealed class GetMemoryRequest : NuciApiRequest
    {
        public required string Id { get; set; }
    }
}
