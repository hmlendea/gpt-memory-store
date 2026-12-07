using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using GptMemoryStore.DataAccess.DataObjects;
using GptMemoryStore.Service.Models;

namespace GptMemoryStore.Service.Mapping
{
    internal static class GptMemoryMappingExtensions
    {
        internal static GptMemory ToServiceModel(this GptMemoryDataObject dataObject)
        {
            string summary = dataObject.Summary;
            if (summary is null)
            {
                summary = string.Empty;
            }

            IEnumerable<string> tags = dataObject.Tags;
            if (tags is null)
            {
                tags = [];
            }

            return new()
            {
                Id = dataObject.Id,
                CreatedDateTime = DateTimeOffset.Parse(dataObject.CreatedTimestamp, CultureInfo.InvariantCulture),
                UpdatedDateTime = ParseNullableTimestamp(dataObject.UpdatedTimestamp),
                Content = dataObject.Content,
                Summary = summary,
                Tags = tags.ToList(),
                Source = dataObject.Source,
                Confidence = dataObject.Confidence
            };
        }

        internal static GptMemoryDataObject ToDataObject(this GptMemory domainModel)
        {
            string summary = domainModel.Summary;
            if (summary is null)
            {
                summary = string.Empty;
            }

            IEnumerable<string> tags = domainModel.Tags;
            if (tags is null)
            {
                tags = [];
            }

            return new()
            {
                Id = domainModel.Id,
                CreatedTimestamp = domainModel.CreatedDateTime.ToString(DateTimeFormat),
                UpdatedTimestamp = domainModel.UpdatedDateTime?.ToString(DateTimeFormat),
                Content = domainModel.Content,
                Summary = summary,
                Tags = tags.ToList(),
                Source = domainModel.Source,
                Confidence = domainModel.Confidence
            };
        }

        internal static IEnumerable<GptMemory> ToServiceModels(this IEnumerable<GptMemoryDataObject> dataObjects)
            => dataObjects.Select(dataObject => dataObject.ToServiceModel());

        internal static IEnumerable<GptMemoryDataObject> ToDataObjects(this IEnumerable<GptMemory> domainModels)
            => domainModels.Select(domainModel => domainModel.ToDataObject());

        private static string DateTimeFormat => "yyyy'-'MM'-'dd'T'HH':'mm':'ss'.'fffffffK";

        private static DateTimeOffset? ParseNullableTimestamp(string timestamp)
        {
            if (timestamp is null)
            {
                return null;
            }

            return DateTimeOffset.Parse(timestamp, CultureInfo.InvariantCulture);
        }
    }
}
