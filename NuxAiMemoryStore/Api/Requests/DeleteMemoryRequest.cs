using NuciAPI.Requests;

namespace NuxAiMemoryStore.Api.Requests
{
    public sealed class DeleteMemoryRequest : NuciApiRequest
    {
        public string Id { get; set; }
    }
}
