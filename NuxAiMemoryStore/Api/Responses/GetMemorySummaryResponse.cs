using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

using NuciAPI.Responses;
using NuciSecurity.HMAC;

using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.Api.Responses
{
    public sealed class GetMemorySummaryResponse(NuxAiMemorySummary summary) : NuciApiResponseContent
    {
        [HmacOrder(1)]
        [JsonPropertyName("id")]
        public string Identifier { get; set; } = summary.Id;

        [HmacOrder(2)]
        public DateTimeOffset CreatedDateTime { get; set; } = summary.CreatedDateTime;

        [HmacOrder(3)]
        public DateTimeOffset? UpdatedDateTime { get; set; } = summary.UpdatedDateTime;

        [HmacOrder(4)]
        public string Summary { get; set; } = summary.Summary;

        [HmacOrder(5)]
        public IEnumerable<string> Tags { get; set; } = summary.Tags;
    }
}
