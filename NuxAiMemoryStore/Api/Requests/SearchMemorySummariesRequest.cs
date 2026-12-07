using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

using NuciAPI.Requests;

using NuxAiMemoryStore.Service;

namespace NuxAiMemoryStore.Api.Requests
{
    public sealed class SearchMemorySummariesRequest : NuciApiRequest, IValidatableObject
    {
        [Required]
        public string? Pattern { get; set; }

        [Range(1, int.MaxValue)]
        public int? Page { get; set; }

        public int? PageSize { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
            => ValidateSearchPattern(Pattern, validationContext);

        private static IEnumerable<ValidationResult> ValidateSearchPattern(
            string? pattern,
            ValidationContext validationContext)
        {
            List<ValidationResult> results = [];

            if (string.IsNullOrWhiteSpace(pattern))
            {
                results.Add(new ValidationResult("The search pattern must not be blank.", [nameof(Pattern)]));

                return results;
            }

            MemoryLimits? resolvedLimits = validationContext.GetService(typeof(MemoryLimits)) as MemoryLimits;
            MemoryLimits limits = new();
            if (resolvedLimits is not null)
            {
                limits = resolvedLimits;
            }

            try
            {
                _ = new MemorySearchPattern(pattern, limits);
            }
            catch (ArgumentException exception)
            {
                results.Add(new ValidationResult(exception.Message, [nameof(Pattern)]));
            }

            return results;
        }
    }
}
