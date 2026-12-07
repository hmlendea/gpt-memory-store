using System;

namespace GptMemoryStore.Service.Models
{
    public sealed class GptMemorySummary
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        public DateTimeOffset CreatedDateTime { get; set; } = DateTimeOffset.Now;

        public DateTimeOffset? UpdatedDateTime { get; set; }

        public string Summary { get; set; } = string.Empty;
    }
}
