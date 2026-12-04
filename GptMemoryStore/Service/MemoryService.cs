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
        public void Create(GptMemory memory)
        {
            MemoryValidation.ValidateContent(memory.Content, memoryLimits);
            MemoryValidation.ValidateSummary(memory.Summary, memoryLimits);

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
                        Summary = memory.Summary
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

        public void Update(GptMemory memory)
        {
            MemoryValidation.ValidateContent(memory.Content, memoryLimits);
            MemoryValidation.ValidateSummary(memory.Summary, memoryLimits);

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
