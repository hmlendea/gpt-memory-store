using System;
using System.Collections.Generic;

using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.Service
{
    public static class MemoryTagNormalizer
    {
        public static IEnumerable<string> Normalise(
            IEnumerable<string>? tags,
            MemoryLimits limits)
        {
            if (tags is null)
            {
                return [];
            }

            List<string> normalisedTags = [];
            HashSet<string> seenTags = new(StringComparer.Ordinal);

            foreach (string? tag in tags)
            {
                if (tag is null)
                {
                    throw new ArgumentException("Tags must not be blank.", nameof(tags));
                }

                string normalisedTag = tag.Trim().ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(normalisedTag))
                {
                    throw new ArgumentException("Tags must not be blank.", nameof(tags));
                }

                if (normalisedTag.Length > limits.MaxTagLength)
                {
                    throw new ArgumentException(
                        $"The tag length ({normalisedTag.Length}) must not exceed {limits.MaxTagLength} characters.",
                        nameof(tags));
                }

                if (!IsValidTag(normalisedTag))
                {
                    throw new ArgumentException(
                        "Tags may contain only lowercase letters, digits, periods, underscores and hyphens, and must start with a letter or digit.",
                        nameof(tags));
                }

                if (seenTags.Add(normalisedTag))
                {
                    normalisedTags.Add(normalisedTag);
                }
            }

            if (normalisedTags.Count > limits.MaxTagsPerMemory)
            {
                throw new ArgumentException(
                    $"A memory must not contain more than {limits.MaxTagsPerMemory} tags.",
                    nameof(tags));
            }

            return normalisedTags;
        }

        public static string NormaliseTag(string tag, MemoryLimits limits)
        {
            if (tag is null)
            {
                throw new ArgumentException("The tag must not be blank.", nameof(tag));
            }

            string normalisedTag = tag.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(normalisedTag))
            {
                throw new ArgumentException("The tag must not be blank.", nameof(tag));
            }

            if (normalisedTag.Length > limits.MaxTagLength)
            {
                throw new ArgumentException(
                    $"The tag length ({normalisedTag.Length}) must not exceed {limits.MaxTagLength} characters.",
                    nameof(tag));
            }

            if (!IsValidTag(normalisedTag))
            {
                throw new ArgumentException(
                    "Tags may contain only lowercase letters, digits, periods, underscores and hyphens, and must start with a letter or digit.",
                    nameof(tag));
            }

            return normalisedTag;
        }

        public static IEnumerable<string> NormaliseStored(IEnumerable<string>? tags)
        {
            if (tags is null)
            {
                return [];
            }

            List<string> normalisedTags = [];
            HashSet<string> seenTags = new(StringComparer.Ordinal);
            foreach (string? tag in tags)
            {
                if (string.IsNullOrWhiteSpace(tag))
                {
                    continue;
                }

                string normalisedTag = tag.Trim().ToLowerInvariant();
                if (seenTags.Add(normalisedTag))
                {
                    normalisedTags.Add(normalisedTag);
                }
            }

            return normalisedTags;
        }

        private static bool IsValidTag(string tag)
        {
            if (!IsAlphaNumeric(tag[0]))
            {
                return false;
            }

            foreach (char character in tag)
            {
                if (!IsAlphaNumeric(character) && character is not '.' and not '_' and not '-')
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsAlphaNumeric(char character)
            => character is >= 'a' and <= 'z' or >= '0' and <= '9';
    }
}
