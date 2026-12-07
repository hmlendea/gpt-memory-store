using System.Collections.Generic;

using NuciAPI.Requests;

namespace GptMemoryStore.Api.Requests
{
    public sealed class UpdateMemoryRequest : NuciApiRequest
    {
        public required string Id { get; set; }

        public required string Content { get; set; }

        public string? Summary { get; set; }

        public IEnumerable<string>? Tags { get; set; }

        public required string Source { get; set; }

        public required decimal Confidence { get; set; }
    }
}
