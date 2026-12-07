using System;
using System.Collections.Generic;
using System.Linq;

using NuciDAL.Repositories;

using NuciLog.Core;

using NuxAiMemoryStore.DataAccess.DataObjects;
using NuxAiMemoryStore.Logging;
using NuxAiMemoryStore.Service.Mapping;
using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.Service
{
    public sealed class MemoryService(
        IFileRepository<NuxAiMemoryDataObject> repository,
        ILogger logger,
        MemoryLimits memoryLimits) : IMemoryService
    {
        private readonly MemoryPageBudget memoryPageBudget = new(memoryLimits);
        private readonly MemorySummaryPageBudget memorySummaryPageBudget = new(memoryLimits);

        private static int TagMetadataReserveCharacters => 8;

        public void Create(NuxAiMemory memory)
        {
            MemoryValidation.ValidateContent(memory.Content, memoryLimits);
            MemoryValidation.ValidateSummary(memory.Summary, memoryLimits);
            memory.Tags = MemoryTagNormalizer.Normalise(memory.Tags, memoryLimits);

            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Id, memory.Id)
            ];

            logger.Info(
                NuxAiMemoryStoreOperation.CreateMemory,
                OperationStatus.Started,
                logInfos,
                new LogInfo(NuxAiMemoryStoreLogInfoKey.ContentLength, GetLength(memory.Content)),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.SummaryLength, GetLength(memory.Summary)),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.TagCount, memory.Tags.Count()),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.MaxContentLength, memoryLimits.MaxContentLength),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.MaxSummaryLength, memoryLimits.MaxSummaryLength),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Source, memory.Source),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Confidence, memory.Confidence));

            try
            {
                repository.Add(memory.ToDataObject());
                repository.SaveChanges();

                logger.Debug(
                    NuxAiMemoryStoreOperation.CreateMemory,
                    OperationStatus.Success,
                    logInfos);
            }
            catch (Exception)
            {
                logger.Error(
                    NuxAiMemoryStoreOperation.CreateMemory,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }

        public NuxAiMemory Get(string id)
        {
            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Id, id)
            ];

            logger.Info(
                NuxAiMemoryStoreOperation.GetMemory,
                OperationStatus.Started,
                logInfos);

            try
            {
                NuxAiMemory memory = repository.Get(id).ToServiceModel();

                logger.Debug(
                    NuxAiMemoryStoreOperation.GetMemory,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.Content, memory.Content),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.Source, memory.Source),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.Confidence, memory.Confidence));

                return memory;
            }
            catch (Exception)
            {
                logger.Error(
                    NuxAiMemoryStoreOperation.GetMemory,
                    OperationStatus.Failure,
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.Id, id));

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
                NuxAiMemoryStoreOperation.GetMemoriesByIds,
                OperationStatus.Started,
                new LogInfo(NuxAiMemoryStoreLogInfoKey.RequestedCount, requestedIds.Count));

            try
            {
                List<NuxAiMemory> memories = [];
                List<string> missingIds = [];
                List<string> omittedIds = [];
                int responseCharacters = 0;

                foreach (string id in requestedIds)
                {
                    NuxAiMemory memory;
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
                    NuxAiMemoryStoreOperation.GetMemoriesByIds,
                    OperationStatus.Success,
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.RequestedCount, requestedIds.Count),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.FoundCount, memories.Count),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.MissingCount, missingIds.Count),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.OmittedCount, omittedIds.Count));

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
                    NuxAiMemoryStoreOperation.GetMemoriesByIds,
                    OperationStatus.Failure,
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.RequestedCount, requestedIds.Count));

                throw;
            }
        }

        public IEnumerable<NuxAiMemory> Get()
        {
            logger.Info(
                NuxAiMemoryStoreOperation.GetMemories,
                OperationStatus.Started);

            try
            {
                IEnumerable<NuxAiMemory> memories = repository.GetAll().ToServiceModels();

                logger.Debug(
                    NuxAiMemoryStoreOperation.GetMemories,
                    OperationStatus.Success,
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.Count, memories.Count()));

                return memories;
            }
            catch (Exception)
            {
                logger.Error(
                    NuxAiMemoryStoreOperation.GetMemories,
                    OperationStatus.Failure);

                throw;
            }
        }

        public PagedResult<NuxAiMemory> Get(int page, int pageSize)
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
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Page, page),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.PageSize, pageSize)
            ];

            logger.Info(
                NuxAiMemoryStoreOperation.GetMemories,
                OperationStatus.Started,
                logInfos,
                new LogInfo(NuxAiMemoryStoreLogInfoKey.MaxFullMemoryPageCharacters, memoryLimits.MaxFullMemoryPageCharacters));

            try
            {
                IEnumerable<NuxAiMemory> memories = repository.GetAll().ToServiceModels();
                PagedResult<NuxAiMemory> result = memoryPageBudget.Create(memories, page, pageSize);

                logger.Debug(
                    NuxAiMemoryStoreOperation.GetMemories,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.Count, result.Items.Count()),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.TotalCount, result.TotalCount),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.TotalPages, result.TotalPages));

                return result;
            }
            catch (Exception)
            {
                logger.Error(
                    NuxAiMemoryStoreOperation.GetMemories,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }

        public PagedResult<NuxAiMemorySummary> GetSummaries(int page, int pageSize)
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
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Page, page),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.PageSize, pageSize)
            ];

            logger.Info(
                NuxAiMemoryStoreOperation.GetMemorySummaries,
                OperationStatus.Started,
                logInfos,
                new LogInfo(NuxAiMemoryStoreLogInfoKey.MaxSummaryPageCharacters, memoryLimits.MaxSummaryPageCharacters));

            try
            {
                IEnumerable<NuxAiMemorySummary> summaries = repository
                    .GetAll()
                    .ToServiceModels()
                    .Select(memory => new NuxAiMemorySummary
                    {
                        Id = memory.Id,
                        CreatedDateTime = memory.CreatedDateTime,
                        UpdatedDateTime = memory.UpdatedDateTime,
                        Summary = memory.Summary,
                        Tags = memory.Tags.ToList()
                    });
                PagedResult<NuxAiMemorySummary> result = memorySummaryPageBudget.Create(summaries, page, pageSize);

                logger.Debug(
                    NuxAiMemoryStoreOperation.GetMemorySummaries,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.Count, result.Items.Count()),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.TotalCount, result.TotalCount),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.TotalPages, result.TotalPages));

                return result;
            }
            catch (Exception)
            {
                logger.Error(
                    NuxAiMemoryStoreOperation.GetMemorySummaries,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }

        public PagedResult<NuxAiMemory> GetByTag(string tag, int page, int pageSize)
        {
            string normalisedTag = MemoryTagNormalizer.NormaliseTag(tag, memoryLimits);
            ValidatePagination(page, pageSize);
            return GetByTagPage(normalisedTag, page, pageSize);
        }

        public PagedResult<NuxAiMemorySummary> GetSummariesByTag(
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
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Page, page),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.PageSize, pageSize)
            ];

            logger.Info(
                NuxAiMemoryStoreOperation.GetTags,
                OperationStatus.Started,
                logInfos,
                new LogInfo(NuxAiMemoryStoreLogInfoKey.MaxSummaryPageCharacters, memoryLimits.MaxSummaryPageCharacters));

            try
            {
                HashSet<string> distinctTags = new(StringComparer.Ordinal);
                IEnumerable<NuxAiMemory> memories = repository.GetAll().ToServiceModels();

                foreach (NuxAiMemory memory in memories)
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
                    NuxAiMemoryStoreOperation.GetTags,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.Count, result.Items.Count()),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.TotalCount, result.TotalCount),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.TotalPages, result.TotalPages));

                return result;
            }
            catch (Exception)
            {
                logger.Error(
                    NuxAiMemoryStoreOperation.GetTags,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }

        public PagedResult<NuxAiMemory> Search(string pattern, int page, int pageSize)
        {
            MemorySearchPattern searchPattern = new(pattern, memoryLimits);
            ValidatePagination(page, pageSize);

            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(NuxAiMemoryStoreLogInfoKey.PatternLength, searchPattern.Length),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Page, page),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.PageSize, pageSize)
            ];

            logger.Info(
                NuxAiMemoryStoreOperation.SearchMemories,
                OperationStatus.Started,
                logInfos);

            try
            {
                List<NuxAiMemory> matches = [];
                IEnumerable<NuxAiMemory> memories = repository.GetAll().ToServiceModels();

                foreach (NuxAiMemory memory in memories)
                {
                    if (searchPattern.IsMatch(memory.Content) ||
                        searchPattern.IsMatch(memory.Summary) ||
                        searchPattern.IsMatchAny(memory.Tags))
                    {
                        matches.Add(memory);
                    }
                }

                PagedResult<NuxAiMemory> result = memoryPageBudget.Create(matches, page, pageSize);

                logger.Debug(
                    NuxAiMemoryStoreOperation.SearchMemories,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.Count, result.Items.Count()),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.TotalCount, result.TotalCount),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.TotalPages, result.TotalPages));

                return result;
            }
            catch (Exception)
            {
                logger.Error(
                    NuxAiMemoryStoreOperation.SearchMemories,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }

        public PagedResult<NuxAiMemorySummary> SearchSummaries(
            string pattern,
            int page,
            int pageSize)
        {
            MemorySearchPattern searchPattern = new(pattern, memoryLimits);
            ValidatePagination(page, pageSize);

            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(NuxAiMemoryStoreLogInfoKey.PatternLength, searchPattern.Length),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Page, page),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.PageSize, pageSize)
            ];

            logger.Info(
                NuxAiMemoryStoreOperation.SearchMemorySummaries,
                OperationStatus.Started,
                logInfos);

            try
            {
                List<NuxAiMemorySummary> matches = [];
                IEnumerable<NuxAiMemory> memories = repository.GetAll().ToServiceModels();

                foreach (NuxAiMemory memory in memories)
                {
                    if (!searchPattern.IsMatch(memory.Summary) &&
                        !searchPattern.IsMatchAny(memory.Tags))
                    {
                        continue;
                    }

                    matches.Add(new NuxAiMemorySummary
                    {
                        Id = memory.Id,
                        CreatedDateTime = memory.CreatedDateTime,
                        UpdatedDateTime = memory.UpdatedDateTime,
                        Summary = memory.Summary,
                        Tags = memory.Tags.ToList()
                    });
                }

                PagedResult<NuxAiMemorySummary> result = memorySummaryPageBudget.Create(matches, page, pageSize);

                logger.Debug(
                    NuxAiMemoryStoreOperation.SearchMemorySummaries,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.Count, result.Items.Count()),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.TotalCount, result.TotalCount),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.TotalPages, result.TotalPages));

                return result;
            }
            catch (Exception)
            {
                logger.Error(
                    NuxAiMemoryStoreOperation.SearchMemorySummaries,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }

        private PagedResult<NuxAiMemory> GetByTagPage(string tag, int page, int pageSize)
        {
            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Tag, tag),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Page, page),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.PageSize, pageSize)
            ];

            logger.Info(
                NuxAiMemoryStoreOperation.GetMemoriesByTag,
                OperationStatus.Started,
                logInfos);

            try
            {
                IEnumerable<NuxAiMemory> memories = repository
                    .GetAll()
                    .ToServiceModels()
                    .Where(memory => MemoryTagNormalizer.NormaliseStored(memory.Tags).Contains(tag, StringComparer.Ordinal));
                PagedResult<NuxAiMemory> result = memoryPageBudget.Create(memories, page, pageSize);

                logger.Debug(
                    NuxAiMemoryStoreOperation.GetMemoriesByTag,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.Count, result.Items.Count()),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.TotalCount, result.TotalCount),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.TotalPages, result.TotalPages));

                return result;
            }
            catch (Exception)
            {
                logger.Error(
                    NuxAiMemoryStoreOperation.GetMemoriesByTag,
                    OperationStatus.Failure,
                    logInfos);
                throw;
            }
        }

        private PagedResult<NuxAiMemorySummary> GetSummaryByTagPage(
            string tag,
            int page,
            int pageSize)
        {
            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Tag, tag),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Page, page),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.PageSize, pageSize)
            ];

            logger.Info(
                NuxAiMemoryStoreOperation.GetMemorySummariesByTag,
                OperationStatus.Started,
                logInfos);

            try
            {
                IEnumerable<NuxAiMemorySummary> summaries = repository
                    .GetAll()
                    .ToServiceModels()
                    .Where(memory => MemoryTagNormalizer.NormaliseStored(memory.Tags).Contains(tag, StringComparer.Ordinal))
                    .Select(memory => new NuxAiMemorySummary
                    {
                        Id = memory.Id,
                        CreatedDateTime = memory.CreatedDateTime,
                        UpdatedDateTime = memory.UpdatedDateTime,
                        Summary = memory.Summary,
                        Tags = memory.Tags.ToList()
                    });
                PagedResult<NuxAiMemorySummary> result = memorySummaryPageBudget.Create(summaries, page, pageSize);

                logger.Debug(
                    NuxAiMemoryStoreOperation.GetMemorySummariesByTag,
                    OperationStatus.Success,
                    logInfos,
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.Count, result.Items.Count()),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.TotalCount, result.TotalCount),
                    new LogInfo(NuxAiMemoryStoreLogInfoKey.TotalPages, result.TotalPages));

                return result;
            }
            catch (Exception)
            {
                logger.Error(
                    NuxAiMemoryStoreOperation.GetMemorySummariesByTag,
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

        public void Update(NuxAiMemory memory)
        {
            MemoryValidation.ValidateContent(memory.Content, memoryLimits);
            MemoryValidation.ValidateSummary(memory.Summary, memoryLimits);
            memory.Tags = MemoryTagNormalizer.Normalise(memory.Tags, memoryLimits);

            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Id, memory.Id)
            ];

            logger.Info(
                NuxAiMemoryStoreOperation.UpdateMemory,
                OperationStatus.Started,
                logInfos,
                new LogInfo(NuxAiMemoryStoreLogInfoKey.ContentLength, GetLength(memory.Content)),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.SummaryLength, GetLength(memory.Summary)),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.TagCount, memory.Tags.Count()),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.MaxContentLength, memoryLimits.MaxContentLength),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.MaxSummaryLength, memoryLimits.MaxSummaryLength),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Source, memory.Source),
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Confidence, memory.Confidence));

            try
            {
                memory.CreatedDateTime = repository.Get(memory.Id).ToServiceModel().CreatedDateTime;

                repository.Update(memory.ToDataObject());
                repository.SaveChanges();

                logger.Debug(
                    NuxAiMemoryStoreOperation.UpdateMemory,
                    OperationStatus.Success,
                    logInfos);
            }
            catch (Exception)
            {
                logger.Error(
                    NuxAiMemoryStoreOperation.UpdateMemory,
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

        private int GetRecordCharacters(NuxAiMemory memory)
            => GetLength(memory.Content) + memoryLimits.RecordMetadataReserveCharacters;

        public void Delete(string id)
        {
            IEnumerable<LogInfo> logInfos =
            [
                new LogInfo(NuxAiMemoryStoreLogInfoKey.Id, id)
            ];

            logger.Info(
                NuxAiMemoryStoreOperation.DeleteMemory,
                OperationStatus.Started,
                logInfos);

            try
            {
                repository.Remove(id);
                repository.SaveChanges();

                logger.Debug(
                    NuxAiMemoryStoreOperation.DeleteMemory,
                    OperationStatus.Success,
                    logInfos);
            }
            catch (Exception)
            {
                logger.Error(
                    NuxAiMemoryStoreOperation.DeleteMemory,
                    OperationStatus.Failure,
                    logInfos);

                throw;
            }
        }
    }
}
