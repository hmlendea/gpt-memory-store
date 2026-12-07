using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;

using NuciAPI.Requests;

namespace NuxAiMemoryStore.Api.Requests
{
    public sealed class GetMemoriesBatchRequest : NuciApiRequest, IValidatableObject
    {
        public IEnumerable<string> Ids { get; set; } = [];

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            Ids = SplitIds();

            if (!Ids.Any())
            {
                yield return new ValidationResult("At least one identifier is required.", [nameof(Ids)]);
                yield break;
            }

            if (Ids.Any(string.IsNullOrWhiteSpace))
            {
                yield return new ValidationResult("Identifiers must not be blank.", [nameof(Ids)]);
            }

            if (Ids.Count() > 100)
            {
                yield return new ValidationResult(
                    "The number of identifiers must not exceed 100.",
                    [nameof(Ids)]);
            }
        }

        private IEnumerable<string> SplitIds()
        {
            if (Ids is null)
            {
                return [];
            }

            List<string> identifiers = [];
            HashSet<string> seenIds = new(StringComparer.OrdinalIgnoreCase);

            foreach (string value in Ids)
            {
                string part = value;
                if (part is null)
                {
                    part = string.Empty;
                }

                foreach (string segment in part.Split(','))
                {
                    string trimmedId = segment.Trim();

                    if (seenIds.Add(trimmedId))
                    {
                        identifiers.Add(trimmedId);
                    }
                }
            }

            return identifiers;
        }
    }
}
