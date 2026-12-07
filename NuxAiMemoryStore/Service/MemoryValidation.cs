using System;

namespace NuxAiMemoryStore.Service
{
    public static class MemoryValidation
    {
        public static void ValidateContent(string content, MemoryLimits limits)
            => ValidateLength(content, limits.MaxContentLength, "content");

        public static void ValidateSummary(string summary, MemoryLimits limits)
            => ValidateLength(summary, limits.MaxSummaryLength, "summary");

        private static void ValidateLength(string value, int maximumLength, string fieldName)
        {
            int length = 0;
            if (value is not null)
            {
                length = value.Length;
            }

            if (length > maximumLength)
            {
                throw new ArgumentException(
                    $"The {fieldName} length ({length}) must not exceed {maximumLength} characters.",
                    fieldName);
            }
        }
    }
}
