using NuciLog.Core;

namespace GptMemoryStore.Logging
{
    public sealed class GptMemoryStoreOperation : Operation
    {
        private GptMemoryStoreOperation(string name) : base(name)
        {
        }

        public static Operation CreateMemory => new GptMemoryStoreOperation(nameof(CreateMemory));

        public static Operation GetMemories => new GptMemoryStoreOperation(nameof(GetMemories));

        public static Operation GetMemoriesByIds => new GptMemoryStoreOperation(nameof(GetMemoriesByIds));

        public static Operation GetMemory => new GptMemoryStoreOperation(nameof(GetMemory));

        public static Operation GetMemorySummaries => new GptMemoryStoreOperation(nameof(GetMemorySummaries));

        public static Operation GetMemoriesByTag => new GptMemoryStoreOperation(nameof(GetMemoriesByTag));

        public static Operation GetMemorySummariesByTag => new GptMemoryStoreOperation(nameof(GetMemorySummariesByTag));

        public static Operation GetTags => new GptMemoryStoreOperation(nameof(GetTags));

        public static Operation SearchMemories => new GptMemoryStoreOperation(nameof(SearchMemories));

        public static Operation SearchMemorySummaries => new GptMemoryStoreOperation(nameof(SearchMemorySummaries));

        public static Operation UpdateMemory => new GptMemoryStoreOperation(nameof(UpdateMemory));

        public static Operation DeleteMemory => new GptMemoryStoreOperation(nameof(DeleteMemory));
    }
}
