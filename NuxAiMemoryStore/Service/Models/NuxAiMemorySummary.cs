using System;
using System.Collections.Generic;

namespace NuxAiMemoryStore.Service.Models
{
    public sealed class NuxAiMemorySummary
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        public DateTimeOffset CreatedDateTime { get; set; } = DateTimeOffset.Now;

        public DateTimeOffset? UpdatedDateTime { get; set; }

        public string Summary { get; set; } = string.Empty;

        public IEnumerable<string> Tags { get; set; } = [];
    }
}
