using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

using NuciAPI.Requests;

using NuxAiMemoryStore.Service;

namespace NuxAiMemoryStore.Api.Requests
{
    public sealed class CreateMemoryRequest : NuciApiRequest, IValidatableObject
    {
        public string Id { get; set; } = string.Empty;

        public required string Content { get; set; }

        public string? Summary { get; set; }

        public IEnumerable<string>? Tags { get; set; }

        public required string Source { get; set; }

        public required decimal Confidence { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
            => ValidateTags(Tags, validationContext);

        private static IEnumerable<ValidationResult> ValidateTags(
            IEnumerable<string>? tags,
            ValidationContext validationContext)
        {
            List<ValidationResult> results = [];

            MemoryLimits? resolvedLimits = validationContext.GetService(typeof(MemoryLimits)) as MemoryLimits;
            MemoryLimits limits = new();
            if (resolvedLimits is not null)
            {
                limits = resolvedLimits;
            }

            try
            {
                MemoryTagNormalizer.Normalise(tags, limits);
            }
            catch (ArgumentException exception)
            {
                results.Add(new ValidationResult(exception.Message, [nameof(Tags)]));
            }

            return results;
        }
    }
}
