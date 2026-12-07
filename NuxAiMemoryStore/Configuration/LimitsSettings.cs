namespace NuxAiMemoryStore.Configuration
{
    public sealed class LimitsSettings
    {
        public int MaxContentLength { get; set; } = 20000;

        public int MaxSummaryLength { get; set; } = 512;

        public int MaxResponseCharacters { get; set; } = 24000;

        public int MaxFullMemoryPageCharacters { get; set; } = 21000;

        public int MaxSummaryPageCharacters { get; set; } = 9000;

        public int RecordMetadataReserveCharacters { get; set; } = 256;

        public int MaxTagsPerMemory { get; set; } = 20;

        public int MaxTagLength { get; set; } = 64;

        public int DefaultPageSize { get; set; } = 50;

        public int MaxPageSize { get; set; } = 200;

        public int MaxBatchIdentifiers { get; set; } = 100;

        public int MaxSearchPatternLength { get; set; } = 256;

        public int SearchTimeoutMilliseconds { get; set; } = 200;
    }
}
