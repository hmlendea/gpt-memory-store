using NuciLog.Core;

namespace NuxAiMemoryStore.Logging
{
    public sealed class NuxAiMemoryStoreLogInfoKey : LogInfoKey
    {
        private NuxAiMemoryStoreLogInfoKey(string name) : base(name)
        {
        }

        public static LogInfoKey Id => new NuxAiMemoryStoreLogInfoKey(nameof(Id));

        public static LogInfoKey Content => new NuxAiMemoryStoreLogInfoKey(nameof(Content));

        public static LogInfoKey ContentLength => new NuxAiMemoryStoreLogInfoKey(nameof(ContentLength));

        public static LogInfoKey SummaryLength => new NuxAiMemoryStoreLogInfoKey(nameof(SummaryLength));

        public static LogInfoKey TagCount => new NuxAiMemoryStoreLogInfoKey(nameof(TagCount));

        public static LogInfoKey Tag => new NuxAiMemoryStoreLogInfoKey(nameof(Tag));

        public static LogInfoKey MaxContentLength => new NuxAiMemoryStoreLogInfoKey(nameof(MaxContentLength));

        public static LogInfoKey MaxSummaryLength => new NuxAiMemoryStoreLogInfoKey(nameof(MaxSummaryLength));

        public static LogInfoKey Count => new NuxAiMemoryStoreLogInfoKey(nameof(Count));

        public static LogInfoKey FoundCount => new NuxAiMemoryStoreLogInfoKey(nameof(FoundCount));

        public static LogInfoKey MissingCount => new NuxAiMemoryStoreLogInfoKey(nameof(MissingCount));

        public static LogInfoKey OmittedCount => new NuxAiMemoryStoreLogInfoKey(nameof(OmittedCount));

        public static LogInfoKey Page => new NuxAiMemoryStoreLogInfoKey(nameof(Page));

        public static LogInfoKey RequestedCount => new NuxAiMemoryStoreLogInfoKey(nameof(RequestedCount));

        public static LogInfoKey PageSize => new NuxAiMemoryStoreLogInfoKey(nameof(PageSize));

        public static LogInfoKey TotalCount => new NuxAiMemoryStoreLogInfoKey(nameof(TotalCount));

        public static LogInfoKey TotalPages => new NuxAiMemoryStoreLogInfoKey(nameof(TotalPages));

        public static LogInfoKey MaxFullMemoryPageCharacters
            => new NuxAiMemoryStoreLogInfoKey(nameof(MaxFullMemoryPageCharacters));

        public static LogInfoKey MaxSummaryPageCharacters
            => new NuxAiMemoryStoreLogInfoKey(nameof(MaxSummaryPageCharacters));

        public static LogInfoKey PatternLength => new NuxAiMemoryStoreLogInfoKey(nameof(PatternLength));

        public static LogInfoKey NewContent => new NuxAiMemoryStoreLogInfoKey(nameof(NewContent));

        public static LogInfoKey OldContent => new NuxAiMemoryStoreLogInfoKey(nameof(OldContent));

        public static LogInfoKey Source => new NuxAiMemoryStoreLogInfoKey(nameof(Source));

        public static LogInfoKey Confidence => new NuxAiMemoryStoreLogInfoKey(nameof(Confidence));
    }
}
