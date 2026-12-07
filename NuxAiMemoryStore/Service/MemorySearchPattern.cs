using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NuxAiMemoryStore.Service
{
    public sealed class MemorySearchPattern
    {
        private readonly Regex regex;

        public MemorySearchPattern(
            string pattern,
            MemoryLimits limits)
        {
            if (pattern is null)
            {
                throw new ArgumentNullException(nameof(pattern));
            }

            if (string.IsNullOrWhiteSpace(pattern))
            {
                throw new ArgumentException("The search pattern must not be blank.", nameof(pattern));
            }

            if (pattern.Length > limits.MaxSearchPatternLength)
            {
                throw new ArgumentException(
                    $"The search pattern length ({pattern.Length}) must not exceed {limits.MaxSearchPatternLength} characters.",
                    nameof(pattern));
            }

            regex = Compile(pattern, limits);
            Length = pattern.Length;
        }

        public int Length { get; }

        public bool IsMatch(string value)
        {
            if (value is null)
            {
                return false;
            }

            try
            {
                return regex.IsMatch(value);
            }
            catch (RegexMatchTimeoutException exception)
            {
                throw new ArgumentException(
                    "The search pattern is too expensive to evaluate within the configured match timeout.",
                    exception);
            }
        }

        public bool IsMatchAny(IEnumerable<string> values)
        {
            if (values is null)
            {
                return false;
            }

            foreach (string value in values)
            {
                if (IsMatch(value))
                {
                    return true;
                }
            }

            return false;
        }

        private static Regex Compile(string pattern, MemoryLimits limits)
        {
            try
            {
                return new Regex(
                    pattern,
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
                    TimeSpan.FromMilliseconds(limits.SearchTimeoutMilliseconds));
            }
            catch (ArgumentException exception)
            {
                throw new ArgumentException(
                    $"The search pattern is not a valid regular expression: {exception.Message}",
                    nameof(pattern),
                    exception);
            }
        }
    }
}