using System;
using System.Collections.Generic;
using System.Linq;

using NuciDAL.Repositories;

using NuciLog.Core;

using GptMemoryStore.DataAccess.DataObjects;
using GptMemoryStore.Logging;
using GptMemoryStore.Service.Mapping;
using GptMemoryStore.Service.Models;

namespace GptMemoryStore.Service
{
    public sealed class MemoryService(
        IFileRepository<GptMemoryDataObject> repository,
        ILogger logger,
        MemoryLimits memoryLimits) : IMemoryService
    {
        private readonly MemoryPageBudget memoryPageBudget = new(memoryLimits);
        private readonly MemorySummaryPageBudget memorySummaryPageBudget = new(memoryLimits);

        private static int TagMetadataReserveCharacters => 8;

        public void Create(GptMemory memory)
        {
            MemoryValidation.ValidateContent(memory.Content, memoryLimits);
            MemoryValidation.ValidateSummary(memory.Summary, memoryLimits);
            memory.Tags = MemoryTagNormalizer.Normalise(memory.Tags, memoryLimits);

            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(GptMemoryStoreLogInfoKey.Id, memory.Id)
            ];

            logger.Info(
                GptMemoryStoreOperation.CreateMemory,
                OperationStatus.Started,
                logInfos,
                new LogInfo(GptMemoryStoreLogInfoKey.ContentLength, GetLength(memory.Content)),
                new LogInfo(GptMemoryStoreLogInfoKey.SummaryLength, GetLength(memory.Summary)),
                new LogInfo(GptMemoryStoreLogInfoKey.TagCount, memory.Tags.Count()),
                new LogInfo(GptMemoryStoreLogInfoKey.MaxContentLength, memoryLimits.MaxContentLength),
                new LogInfo(GptMemoryStoreLogInfoKey.MaxSummaryLength, memoryLimits.MaxSummaryLength),
                new LogInfo(GptMemoryStoreLogInfoKey.Source, memory.Source),
                new LogInfo(GptMemoryStoreLogInfoKey.Confidence, memory.Confidence));

            try
            {
                repository.Add(memory.ToDataObject());
                repository.SaveChanges();

                logger.Debug(
                    GptMemoryStoreOperation.CreateMemory,
                    OperationStatus.Success,
                    logInfos);
            }
            catch (Exception)
            {
                logger.Error(
                    GptMemoryStoreOperation.CreateMemory,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }

        public GptMemory Get(string id)
        {
            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(GptMemoryStoreLogInfoKey.Id, id)
            ];

            logger.Info(
                GptMemoryStoreOperation.GetMemory,
                OperationStatus.Started,
                logInfos);

            try
            {
                GptMemory memory = repository.Get(id).ToServiceModel();

                logger.Debug(
                    GptMemoryStoreOperation.GetMemory,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(GptMemoryStoreLogInfoKey.Content, memory.Content),
                    new LogInfo(GptMemoryStoreLogInfoKey.Source, memory.Source),
                    new LogInfo(GptMemoryStoreLogInfoKey.Confidence, memory.Confidence));

                return memory;
            }
            catch (Exception)
            {
                logger.Error(
                    GptMemoryStoreOperation.GetMemory,
                    OperationStatus.Failure,
                    new LogInfo(GptMemoryStoreLogInfoKey.Id, id));

                throw;
            }
        }

        public MemoryBatchResult Get(IEnumerable<string> ids)
        {
            if (ids is null)
            {
                throw new ArgumentNullException(nameof(ids));
            }

            List<string> requestedIds = [];
            HashSet<string> seenIds = new(StringComparer.OrdinalIgnoreCase);

            foreach (string? id in ids)
            {
                if (id is null)
                {
                    throw new ArgumentException("Identifiers must not be blank.", nameof(ids));
                }

                string trimmedId = id.Trim();
                if (string.IsNullOrWhiteSpace(trimmedId))
                {
                    throw new ArgumentException("Identifiers must not be blank.", nameof(ids));
                }

                if (seenIds.Add(trimmedId))
                {
                    requestedIds.Add(trimmedId);
                }
            }

            if (requestedIds.Count == 0)
            {
                throw new ArgumentException("At least one identifier is required.", nameof(ids));
            }

            if (requestedIds.Count > memoryLimits.MaxBatchIdentifiers)
            {
                throw new ArgumentException(
                    $"The number of identifiers must not exceed {memoryLimits.MaxBatchIdentifiers}.",
                    nameof(ids));
            }

            logger.Info(
                GptMemoryStoreOperation.GetMemoriesByIds,
                OperationStatus.Started,
                new LogInfo(GptMemoryStoreLogInfoKey.RequestedCount, requestedIds.Count));

            try
            {
                List<GptMemory> memories = [];
                List<string> missingIds = [];
                List<string> omittedIds = [];
                int responseCharacters = 0;

                foreach (string id in requestedIds)
                {
                    GptMemory memory;
                    try
                    {
                        memory = repository.Get(id).ToServiceModel();
                    }
                    catch (EntityNotFoundException)
                    {
                        missingIds.Add(id);
                        continue;
                    }
                    catch (KeyNotFoundException)
                    {
                        missingIds.Add(id);
                        continue;
                    }

                    int recordCharacters = GetRecordCharacters(memory);
                    if (responseCharacters + recordCharacters > memoryLimits.MaxResponseCharacters)
                    {
                        omittedIds.Add(id);
                        continue;
                    }

                    memories.Add(memory);
                    responseCharacters += recordCharacters;
                }

                logger.Debug(
                    GptMemoryStoreOperation.GetMemoriesByIds,
                    OperationStatus.Success,
                    new LogInfo(GptMemoryStoreLogInfoKey.RequestedCount, requestedIds.Count),
                    new LogInfo(GptMemoryStoreLogInfoKey.FoundCount, memories.Count),
                    new LogInfo(GptMemoryStoreLogInfoKey.MissingCount, missingIds.Count),
                    new LogInfo(GptMemoryStoreLogInfoKey.OmittedCount, omittedIds.Count));

                return new MemoryBatchResult
                {
                    Memories = memories,
                    MissingIds = missingIds,
                    OmittedIds = omittedIds
                };
            }
            catch (Exception)
            {
                logger.Error(
                    GptMemoryStoreOperation.GetMemoriesByIds,
                    OperationStatus.Failure,
                    new LogInfo(GptMemoryStoreLogInfoKey.RequestedCount, requestedIds.Count));

                throw;
            }
        }

        public IEnumerable<GptMemory> Get()
        {
            logger.Info(
                GptMemoryStoreOperation.GetMemories,
                OperationStatus.Started);

            try
            {
                IEnumerable<GptMemory> memories = repository.GetAll().ToServiceModels();

                logger.Debug(
                    GptMemoryStoreOperation.GetMemories,
                    OperationStatus.Success,
                    new LogInfo(GptMemoryStoreLogInfoKey.Count, memories.Count()));

                return memories;
            }
            catch (Exception)
            {
                logger.Error(
                    GptMemoryStoreOperation.GetMemories,
                    OperationStatus.Failure);

                throw;
            }
        }

        public PagedResult<GptMemory> Get(int page, int pageSize)
        {
            if (page < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(page), page, "The page number must be at least 1.");
            }

            if (pageSize < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "The page size must be at least 1.");
            }

            if (pageSize > memoryLimits.MaxPageSize)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(pageSize),
                    pageSize,
                    $"The page size must not exceed {memoryLimits.MaxPageSize}.");
            }

            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(GptMemoryStoreLogInfoKey.Page, page),
                new LogInfo(GptMemoryStoreLogInfoKey.PageSize, pageSize)
            ];

            logger.Info(
                GptMemoryStoreOperation.GetMemories,
                OperationStatus.Started,
                logInfos,
                new LogInfo(GptMemoryStoreLogInfoKey.MaxFullMemoryPageCharacters, memoryLimits.MaxFullMemoryPageCharacters));

            try
            {
                IEnumerable<GptMemory> memories = repository.GetAll().ToServiceModels();
                PagedResult<GptMemory> result = memoryPageBudget.Create(memories, page, pageSize);

                logger.Debug(
                    GptMemoryStoreOperation.GetMemories,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(GptMemoryStoreLogInfoKey.Count, result.Items.Count()),
                    new LogInfo(GptMemoryStoreLogInfoKey.TotalCount, result.TotalCount),
                    new LogInfo(GptMemoryStoreLogInfoKey.TotalPages, result.TotalPages));

                return result;
            }
            catch (Exception)
            {
                logger.Error(
                    GptMemoryStoreOperation.GetMemories,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }

        public PagedResult<GptMemorySummary> GetSummaries(int page, int pageSize)
        {
            if (page < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(page), page, "The page number must be at least 1.");
            }

            if (pageSize < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "The page size must be at least 1.");
            }

            if (pageSize > memoryLimits.MaxPageSize)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(pageSize),
                    pageSize,
                    $"The page size must not exceed {memoryLimits.MaxPageSize}.");
            }

            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(GptMemoryStoreLogInfoKey.Page, page),
                new LogInfo(GptMemoryStoreLogInfoKey.PageSize, pageSize)
            ];

            logger.Info(
                GptMemoryStoreOperation.GetMemorySummaries,
                OperationStatus.Started,
                logInfos,
                new LogInfo(GptMemoryStoreLogInfoKey.MaxSummaryPageCharacters, memoryLimits.MaxSummaryPageCharacters));

            try
            {
                IEnumerable<GptMemorySummary> summaries = repository
                    .GetAll()
                    .ToServiceModels()
                    .Select(memory => new GptMemorySummary
                    {
                        Id = memory.Id,
                        CreatedDateTime = memory.CreatedDateTime,
                        UpdatedDateTime = memory.UpdatedDateTime,
                        Summary = memory.Summary,
                        Tags = memory.Tags.ToList()
                    });
                PagedResult<GptMemorySummary> result = memorySummaryPageBudget.Create(summaries, page, pageSize);

                logger.Debug(
                    GptMemoryStoreOperation.GetMemorySummaries,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(GptMemoryStoreLogInfoKey.Count, result.Items.Count()),
                    new LogInfo(GptMemoryStoreLogInfoKey.TotalCount, result.TotalCount),
                    new LogInfo(GptMemoryStoreLogInfoKey.TotalPages, result.TotalPages));

                return result;
            }
            catch (Exception)
            {
                logger.Error(
                    GptMemoryStoreOperation.GetMemorySummaries,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }

        public PagedResult<GptMemory> GetByTag(string tag, int page, int pageSize)
        {
            string normalisedTag = MemoryTagNormalizer.NormaliseTag(tag, memoryLimits);
            ValidatePagination(page, pageSize);
            return GetByTagPage(normalisedTag, page, pageSize);
        }

        public PagedResult<GptMemorySummary> GetSummariesByTag(
            string tag,
            int page,
            int pageSize)
        {
            string normalisedTag = MemoryTagNormalizer.NormaliseTag(tag, memoryLimits);
            ValidatePagination(page, pageSize);
            return GetSummaryByTagPage(normalisedTag, page, pageSize);
        }

        public PagedResult<string> GetTags(int page, int pageSize)
        {
            if (page < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(page), page, "The page number must be at least 1.");
            }

            if (pageSize < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, "The page size must be at least 1.");
            }

            if (pageSize > memoryLimits.MaxPageSize)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(pageSize),
                    pageSize,
                    $"The page size must not exceed {memoryLimits.MaxPageSize}.");
            }

            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(GptMemoryStoreLogInfoKey.Page, page),
                new LogInfo(GptMemoryStoreLogInfoKey.PageSize, pageSize)
            ];

            logger.Info(
                GptMemoryStoreOperation.GetTags,
                OperationStatus.Started,
                logInfos,
                new LogInfo(GptMemoryStoreLogInfoKey.MaxSummaryPageCharacters, memoryLimits.MaxSummaryPageCharacters));

            try
            {
                HashSet<string> distinctTags = new(StringComparer.Ordinal);
                IEnumerable<GptMemory> memories = repository.GetAll().ToServiceModels();

                foreach (GptMemory memory in memories)
                {
                    foreach (string tag in MemoryTagNormalizer.NormaliseStored(memory.Tags))
                    {
                        distinctTags.Add(tag);
                    }
                }

                List<string> orderedTags = distinctTags.OrderBy(tag => tag, StringComparer.Ordinal).ToList();
                List<IEnumerable<string>> pages = CollectTagPages(orderedTags, pageSize).ToList();

                IEnumerable<string> items = [];
                if (page <= pages.Count)
                {
                    items = pages[page - 1];
                }

                PagedResult<string> result = new(items, page, pageSize, orderedTags.Count, pages.Count);
                logger.Debug(
                    GptMemoryStoreOperation.GetTags,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(GptMemoryStoreLogInfoKey.Count, result.Items.Count()),
                    new LogInfo(GptMemoryStoreLogInfoKey.TotalCount, result.TotalCount),
                    new LogInfo(GptMemoryStoreLogInfoKey.TotalPages, result.TotalPages));

                return result;
            }
            catch (Exception)
            {
                logger.Error(
                    GptMemoryStoreOperation.GetTags,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }

        public PagedResult<GptMemory> Search(string pattern, int page, int pageSize)
        {
            MemorySearchPattern searchPattern = new(pattern, memoryLimits);
            ValidatePagination(page, pageSize);

            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(GptMemoryStoreLogInfoKey.PatternLength, searchPattern.Length),
                new LogInfo(GptMemoryStoreLogInfoKey.Page, page),
                new LogInfo(GptMemoryStoreLogInfoKey.PageSize, pageSize)
            ];

            logger.Info(
                GptMemoryStoreOperation.SearchMemories,
                OperationStatus.Started,
                logInfos);

            try
            {
                List<GptMemory> matches = [];
                IEnumerable<GptMemory> memories = repository.GetAll().ToServiceModels();

                foreach (GptMemory memory in memories)
                {
                    if (searchPattern.IsMatch(memory.Content) ||
                        searchPattern.IsMatch(memory.Summary) ||
                        searchPattern.IsMatchAny(memory.Tags))
                    {
                        matches.Add(memory);
                    }
                }

                PagedResult<GptMemory> result = memoryPageBudget.Create(matches, page, pageSize);

                logger.Debug(
                    GptMemoryStoreOperation.SearchMemories,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(GptMemoryStoreLogInfoKey.Count, result.Items.Count()),
                    new LogInfo(GptMemoryStoreLogInfoKey.TotalCount, result.TotalCount),
                    new LogInfo(GptMemoryStoreLogInfoKey.TotalPages, result.TotalPages));

                return result;
            }
            catch (Exception)
            {
                logger.Error(
                    GptMemoryStoreOperation.SearchMemories,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }

        public PagedResult<GptMemorySummary> SearchSummaries(
            string pattern,
            int page,
            int pageSize)
        {
            MemorySearchPattern searchPattern = new(pattern, memoryLimits);
            ValidatePagination(page, pageSize);

            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(GptMemoryStoreLogInfoKey.PatternLength, searchPattern.Length),
                new LogInfo(GptMemoryStoreLogInfoKey.Page, page),
                new LogInfo(GptMemoryStoreLogInfoKey.PageSize, pageSize)
            ];

            logger.Info(
                GptMemoryStoreOperation.SearchMemorySummaries,
                OperationStatus.Started,
                logInfos);

            try
            {
                List<GptMemorySummary> matches = [];
                IEnumerable<GptMemory> memories = repository.GetAll().ToServiceModels();

                foreach (GptMemory memory in memories)
                {
                    if (!searchPattern.IsMatch(memory.Summary) &&
                        !searchPattern.IsMatchAny(memory.Tags))
                    {
                        continue;
                    }

                    matches.Add(new GptMemorySummary
                    {
                        Id = memory.Id,
                        CreatedDateTime = memory.CreatedDateTime,
                        UpdatedDateTime = memory.UpdatedDateTime,
                        Summary = memory.Summary,
                        Tags = memory.Tags.ToList()
                    });
                }

                PagedResult<GptMemorySummary> result = memorySummaryPageBudget.Create(matches, page, pageSize);

                logger.Debug(
                    GptMemoryStoreOperation.SearchMemorySummaries,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(GptMemoryStoreLogInfoKey.Count, result.Items.Count()),
                    new LogInfo(GptMemoryStoreLogInfoKey.TotalCount, result.TotalCount),
                    new LogInfo(GptMemoryStoreLogInfoKey.TotalPages, result.TotalPages));

                return result;
            }
            catch (Exception)
            {
                logger.Error(
                    GptMemoryStoreOperation.SearchMemorySummaries,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }

        private PagedResult<GptMemory> GetByTagPage(string tag, int page, int pageSize)
        {
            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(GptMemoryStoreLogInfoKey.Tag, tag),
                new LogInfo(GptMemoryStoreLogInfoKey.Page, page),
                new LogInfo(GptMemoryStoreLogInfoKey.PageSize, pageSize)
            ];

            logger.Info(
                GptMemoryStoreOperation.GetMemoriesByTag,
                OperationStatus.Started,
                logInfos);

            try
            {
                IEnumerable<GptMemory> memories = repository
                    .GetAll()
                    .ToServiceModels()
                    .Where(memory => MemoryTagNormalizer.NormaliseStored(memory.Tags).Contains(tag, StringComparer.Ordinal));
                PagedResult<GptMemory> result = memoryPageBudget.Create(memories, page, pageSize);

                logger.Debug(
                    GptMemoryStoreOperation.GetMemoriesByTag,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(GptMemoryStoreLogInfoKey.Count, result.Items.Count()),
                    new LogInfo(GptMemoryStoreLogInfoKey.TotalCount, result.TotalCount),
                    new LogInfo(GptMemoryStoreLogInfoKey.TotalPages, result.TotalPages));

                return result;
            }
            catch (Exception)
            {
                logger.Error(
                    GptMemoryStoreOperation.GetMemoriesByTag,
                    OperationStatus.Failure,
                    logInfos);
                throw;
            }
        }

        private PagedResult<GptMemorySummary> GetSummaryByTagPage(
            string tag,
            int page,
            int pageSize)
        {
            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(GptMemoryStoreLogInfoKey.Tag, tag),
                new LogInfo(GptMemoryStoreLogInfoKey.Page, page),
                new LogInfo(GptMemoryStoreLogInfoKey.PageSize, pageSize)
            ];

            logger.Info(
                GptMemoryStoreOperation.GetMemorySummariesByTag,
                OperationStatus.Started,
                logInfos);

            try
            {
                IEnumerable<GptMemorySummary> summaries = repository
                    .GetAll()
                    .ToServiceModels()
                    .Where(memory => MemoryTagNormalizer.NormaliseStored(memory.Tags).Contains(tag, StringComparer.Ordinal))
                    .Select(memory => new GptMemorySummary
                    {
                        Id = memory.Id,
                        CreatedDateTime = memory.CreatedDateTime,
                        UpdatedDateTime = memory.UpdatedDateTime,
                        Summary = memory.Summary,
                        Tags = memory.Tags.ToList()
                    });
                PagedResult<GptMemorySummary> result = memorySummaryPageBudget.Create(summaries, page, pageSize);

                logger.Debug(
                    GptMemoryStoreOperation.GetMemorySummariesByTag,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(GptMemoryStoreLogInfoKey.Count, result.Items.Count()),
                    new LogInfo(GptMemoryStoreLogInfoKey.TotalCount, result.TotalCount),
                    new LogInfo(GptMemoryStoreLogInfoKey.TotalPages, result.TotalPages));

                return result;
            }
            catch (Exception)
            {
                logger.Error(
                    GptMemoryStoreOperation.GetMemorySummariesByTag,
                    OperationStatus.Failure,
                    logInfos);
                throw;
            }
        }

        private void ValidatePagination(int page, int pageSize)
        {
            if (page < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(page), page, "The page number must be at least 1.");
            }

            if (pageSize < 1 || pageSize > memoryLimits.MaxPageSize)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(pageSize),
                    pageSize,
                    $"The page size must be between 1 and {memoryLimits.MaxPageSize}.");
            }
        }

        private IEnumerable<IEnumerable<string>> CollectTagPages(
            IEnumerable<string> orderedTags,
            int pageSize)
        {
            List<List<string>> pages = [];
            List<string> currentPage = [];
            int currentCharacters = 0;

            foreach (string tag in orderedTags)
            {
                int tagCharacters = tag.Length + TagMetadataReserveCharacters;
                if (currentPage.Count > 0 &&
                    (currentPage.Count >= pageSize ||
                    currentCharacters + tagCharacters > memoryLimits.MaxSummaryPageCharacters))
                {
                    pages.Add(currentPage);
                    currentPage = [];
                    currentCharacters = 0;
                }

                currentPage.Add(tag);
                currentCharacters += tagCharacters;
            }

            if (currentPage.Count > 0)
            {
                pages.Add(currentPage);
            }

            return pages;
        }

        public void Update(GptMemory memory)
        {
            MemoryValidation.ValidateContent(memory.Content, memoryLimits);
            MemoryValidation.ValidateSummary(memory.Summary, memoryLimits);
            memory.Tags = MemoryTagNormalizer.Normalise(memory.Tags, memoryLimits);

            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(GptMemoryStoreLogInfoKey.Id, memory.Id)
            ];

            logger.Info(
                GptMemoryStoreOperation.UpdateMemory,
                OperationStatus.Started,
                logInfos,
                new LogInfo(GptMemoryStoreLogInfoKey.ContentLength, GetLength(memory.Content)),
                new LogInfo(GptMemoryStoreLogInfoKey.SummaryLength, GetLength(memory.Summary)),
                new LogInfo(GptMemoryStoreLogInfoKey.TagCount, memory.Tags.Count()),
                new LogInfo(GptMemoryStoreLogInfoKey.MaxContentLength, memoryLimits.MaxContentLength),
                new LogInfo(GptMemoryStoreLogInfoKey.MaxSummaryLength, memoryLimits.MaxSummaryLength),
                new LogInfo(GptMemoryStoreLogInfoKey.Source, memory.Source),
                new LogInfo(GptMemoryStoreLogInfoKey.Confidence, memory.Confidence));

            try
            {
                memory.CreatedDateTime = repository.Get(memory.Id).ToServiceModel().CreatedDateTime;

                repository.Update(memory.ToDataObject());
                repository.SaveChanges();

                logger.Debug(
                    GptMemoryStoreOperation.UpdateMemory,
                    OperationStatus.Success,
                    logInfos);
            }
            catch (Exception)
            {
                logger.Error(
                    GptMemoryStoreOperation.UpdateMemory,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }

        private static int GetLength(string value)
        {
            if (value is null)
            {
                return 0;
            }

            return value.Length;
        }

        private int GetRecordCharacters(GptMemory memory)
            => GetLength(memory.Content) + memoryLimits.RecordMetadataReserveCharacters;

        public void Delete(string id)
        {
            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(GptMemoryStoreLogInfoKey.Id, id)
            ];

            logger.Info(
                GptMemoryStoreOperation.DeleteMemory,
                OperationStatus.Started,
                logInfos);

            try
            {
                repository.Remove(id);
                repository.SaveChanges();

                logger.Debug(
                    GptMemoryStoreOperation.DeleteMemory,
                    OperationStatus.Success,
                    logInfos);
            }
            catch (Exception)
            {
                logger.Error(
                    GptMemoryStoreOperation.DeleteMemory,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }
    }
}
