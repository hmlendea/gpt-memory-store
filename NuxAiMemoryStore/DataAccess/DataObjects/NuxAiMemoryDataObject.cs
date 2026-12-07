using System.Collections.Generic;

using NuciDAL.DataObjects;

namespace NuxAiMemoryStore.DataAccess.DataObjects
{
    public sealed class NuxAiMemoryDataObject : EntityBase
    {
        public string CreatedTimestamp { get; set; }

        public string UpdatedTimestamp { get; set; }

        public string Content { get; set; }

        public string Summary { get; set; }

        public List<string> Tags { get; set; } = [];

        public string Source { get; set; }

        public decimal Confidence { get; set; }
    }
}
