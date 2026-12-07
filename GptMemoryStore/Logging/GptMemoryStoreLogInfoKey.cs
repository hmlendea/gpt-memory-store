using NuciLog.Core;

namespace GptMemoryStore.Logging
{
    public sealed class GptMemoryStoreLogInfoKey : LogInfoKey
    {
        private GptMemoryStoreLogInfoKey(string name) : base(name)
        {
        }

        public static LogInfoKey Id => new GptMemoryStoreLogInfoKey(nameof(Id));

        public static LogInfoKey Content => new GptMemoryStoreLogInfoKey(nameof(Content));

        public static LogInfoKey ContentLength => new GptMemoryStoreLogInfoKey(nameof(ContentLength));

        public static LogInfoKey SummaryLength => new GptMemoryStoreLogInfoKey(nameof(SummaryLength));

        public static LogInfoKey TagCount => new GptMemoryStoreLogInfoKey(nameof(TagCount));

        public static LogInfoKey Tag => new GptMemoryStoreLogInfoKey(nameof(Tag));

        public static LogInfoKey MaxContentLength => new GptMemoryStoreLogInfoKey(nameof(MaxContentLength));

        public static LogInfoKey MaxSummaryLength => new GptMemoryStoreLogInfoKey(nameof(MaxSummaryLength));

        public static LogInfoKey Count => new GptMemoryStoreLogInfoKey(nameof(Count));

        public static LogInfoKey FoundCount => new GptMemoryStoreLogInfoKey(nameof(FoundCount));

        public static LogInfoKey MissingCount => new GptMemoryStoreLogInfoKey(nameof(MissingCount));

        public static LogInfoKey OmittedCount => new GptMemoryStoreLogInfoKey(nameof(OmittedCount));

        public static LogInfoKey Page => new GptMemoryStoreLogInfoKey(nameof(Page));

        public static LogInfoKey RequestedCount => new GptMemoryStoreLogInfoKey(nameof(RequestedCount));

        public static LogInfoKey PageSize => new GptMemoryStoreLogInfoKey(nameof(PageSize));

        public static LogInfoKey TotalCount => new GptMemoryStoreLogInfoKey(nameof(TotalCount));

        public static LogInfoKey TotalPages => new GptMemoryStoreLogInfoKey(nameof(TotalPages));

        public static LogInfoKey MaxFullMemoryPageCharacters
            => new GptMemoryStoreLogInfoKey(nameof(MaxFullMemoryPageCharacters));

        public static LogInfoKey MaxSummaryPageCharacters
            => new GptMemoryStoreLogInfoKey(nameof(MaxSummaryPageCharacters));

        public static LogInfoKey PatternLength => new GptMemoryStoreLogInfoKey(nameof(PatternLength));

        public static LogInfoKey NewContent => new GptMemoryStoreLogInfoKey(nameof(NewContent));

        public static LogInfoKey OldContent => new GptMemoryStoreLogInfoKey(nameof(OldContent));

        public static LogInfoKey Source => new GptMemoryStoreLogInfoKey(nameof(Source));

        public static LogInfoKey Confidence => new GptMemoryStoreLogInfoKey(nameof(Confidence));
    }
}
