using NuciLog.Core;

namespace NuxAiMemoryStore.Logging
{
    public sealed class NuxAiMemoryStoreOperation : Operation
    {
        private NuxAiMemoryStoreOperation(string name) : base(name)
        {
        }

        public static Operation CreateMemory => new NuxAiMemoryStoreOperation(nameof(CreateMemory));

        public static Operation GetMemories => new NuxAiMemoryStoreOperation(nameof(GetMemories));

        public static Operation GetMemoriesByIds => new NuxAiMemoryStoreOperation(nameof(GetMemoriesByIds));

        public static Operation GetMemory => new NuxAiMemoryStoreOperation(nameof(GetMemory));

        public static Operation GetMemorySummaries => new NuxAiMemoryStoreOperation(nameof(GetMemorySummaries));

        public static Operation GetMemoriesByTag => new NuxAiMemoryStoreOperation(nameof(GetMemoriesByTag));

        public static Operation GetMemorySummariesByTag => new NuxAiMemoryStoreOperation(nameof(GetMemorySummariesByTag));

        public static Operation GetTags => new NuxAiMemoryStoreOperation(nameof(GetTags));

        public static Operation SearchMemories => new NuxAiMemoryStoreOperation(nameof(SearchMemories));

        public static Operation SearchMemorySummaries => new NuxAiMemoryStoreOperation(nameof(SearchMemorySummaries));

        public static Operation UpdateMemory => new NuxAiMemoryStoreOperation(nameof(UpdateMemory));

        public static Operation DeleteMemory => new NuxAiMemoryStoreOperation(nameof(DeleteMemory));
    }
}
