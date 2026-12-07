using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

using NuciAPI.Responses;
using NuciSecurity.HMAC;

using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.Api.Responses
{
    public sealed class GetMemoryResponse(NuxAiMemory memory) : NuciApiResponseContent
    {
        [HmacOrder(1)]
        [JsonPropertyName("id")]
        public string Identifier { get; set; } = memory.Id;

        [HmacOrder(2)]
        public DateTimeOffset CreatedDateTime { get; set; } = memory.CreatedDateTime;

        [HmacOrder(3)]
        public DateTimeOffset? UpdatedDateTime { get; set; } = memory.UpdatedDateTime;

        [HmacOrder(4)]
        public string Content { get; set; } = memory.Content;

        [HmacOrder(5)]
        public string Summary { get; set; } = memory.Summary;

        [HmacOrder(6)]
        public IEnumerable<string> Tags { get; set; } = memory.Tags;

        [HmacOrder(7)]
        public string Source { get; set; } = memory.Source;

        [HmacOrder(8)]
        public decimal Confidence { get; set; } = memory.Confidence;
    }
}
