using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;

using Microsoft.AspNetCore.Mvc;

using NuciAPI.Controllers;
using NuciAPI.Responses;

using NuxAiMemoryStore.Api.Requests;
using NuxAiMemoryStore.Api.Responses;
using NuxAiMemoryStore.Configuration;
using NuxAiMemoryStore.Service;
using NuxAiMemoryStore.Service.Models;

namespace NuxAiMemoryStore.Api.Controllers
{
    [Route("[controller]")]
    [ApiController]
    public sealed class MemoriesController(
        IMemoryService service,
        SecuritySettings securitySettings,
        MemoryLimits memoryLimits) : NuciApiController
    {
        private NuciApiAuthorisation Authorisation
            => NuciApiAuthorisation.ApiKey(securitySettings.ApiKey);

        [HttpPost]
        public ActionResult Create([FromBody] CreateMemoryRequest request)
        {
            string? summary = request.Summary;
            if (summary is null)
            {
                summary = string.Empty;
            }

            try
            {
                MemoryValidation.ValidateContent(request.Content, memoryLimits);
                MemoryValidation.ValidateSummary(summary, memoryLimits);
                MemoryTagNormalizer.Normalise(request.Tags, memoryLimits);
            }
            catch (ArgumentException exception)
            {
                return new BadRequestObjectResult(exception.Message);
            }

            return ProcessRequest(
                request,
                () => service.Create(new()
                {
                    Content = request.Content,
                    Summary = summary,
                    Tags = request.Tags,
                    Source = request.Source,
                    Confidence = request.Confidence
                }),
                Authorisation);
        }

        [HttpGet]
        public ActionResult Get([FromQuery] GetMemoriesRequest request)
        {
            int page = 1;
            if (request.Page is not null)
            {
                page = request.Page.Value;
            }

            int pageSize = memoryLimits.DefaultPageSize;
            if (request.PageSize is not null)
            {
                pageSize = request.PageSize.Value;
            }

            if (pageSize < 1 || pageSize > memoryLimits.MaxPageSize)
            {
                return new BadRequestObjectResult(
                    $"The page size must be between 1 and {memoryLimits.MaxPageSize}.");
            }

            return ProcessRequest(
                request,
                () => new NuciApiContentResponse<GetMemoriesResponse>(
                    new GetMemoriesResponse(service.Get(page, pageSize))),
                Authorisation);
        }

        [HttpGet("summaries")]
        public ActionResult GetSummaries([FromQuery] GetMemorySummariesRequest request)
        {
            int page = 1;
            if (request.Page is not null)
            {
                page = request.Page.Value;
            }

            int pageSize = memoryLimits.DefaultPageSize;
            if (request.PageSize is not null)
            {
                pageSize = request.PageSize.Value;
            }

            if (pageSize < 1 || pageSize > memoryLimits.MaxPageSize)
            {
                return new BadRequestObjectResult(
                    $"The page size must be between 1 and {memoryLimits.MaxPageSize}.");
            }

            return ProcessRequest(
                request,
                () => new NuciApiContentResponse<GetMemorySummariesResponse>(
                    new GetMemorySummariesResponse(service.GetSummaries(page, pageSize))),
                Authorisation);
        }

        [HttpGet("tags")]
        public ActionResult GetTags([FromQuery] GetTagsRequest request)
        {
            int page = 1;
            if (request.Page is not null)
            {
                page = request.Page.Value;
            }

            int pageSize = memoryLimits.DefaultPageSize;
            if (request.PageSize is not null)
            {
                pageSize = request.PageSize.Value;
            }

            if (pageSize < 1 || pageSize > memoryLimits.MaxPageSize)
            {
                return new BadRequestObjectResult(
                    $"The page size must be between 1 and {memoryLimits.MaxPageSize}.");
            }

            return ProcessRequest(
                request,
                () => new NuciApiContentResponse<GetTagsResponse>(
                    new GetTagsResponse(service.GetTags(page, pageSize))),
                Authorisation);
        }

        [HttpGet("by-tag/{tag}")]
        public ActionResult GetByTag(
            [FromRoute(Name = "tag")] string tag,
            [FromQuery] GetMemoriesRequest request)
        {
            int page = 1;
            if (request.Page is not null)
            {
                page = request.Page.Value;
            }

            int pageSize = memoryLimits.DefaultPageSize;
            if (request.PageSize is not null)
            {
                pageSize = request.PageSize.Value;
            }

            if (pageSize < 1 || pageSize > memoryLimits.MaxPageSize)
            {
                return new BadRequestObjectResult(
                    $"The page size must be between 1 and {memoryLimits.MaxPageSize}.");
            }

            try
            {
                MemoryTagNormalizer.NormaliseTag(tag, memoryLimits);
            }
            catch (ArgumentException exception)
            {
                return new BadRequestObjectResult(exception.Message);
            }

            return ProcessRequest(
                request,
                () => new NuciApiContentResponse<GetMemoriesResponse>(
                    new GetMemoriesResponse(service.GetByTag(tag, page, pageSize))),
                Authorisation);
        }

        [HttpGet("summaries/by-tag/{tag}")]
        public ActionResult GetSummariesByTag(
            [FromRoute(Name = "tag")] string tag,
            [FromQuery] GetMemorySummariesRequest request)
        {
            int page = 1;
            if (request.Page is not null)
            {
                page = request.Page.Value;
            }

            int pageSize = memoryLimits.DefaultPageSize;
            if (request.PageSize is not null)
            {
                pageSize = request.PageSize.Value;
            }

            if (pageSize < 1 || pageSize > memoryLimits.MaxPageSize)
            {
                return new BadRequestObjectResult(
                    $"The page size must be between 1 and {memoryLimits.MaxPageSize}.");
            }

            try
            {
                MemoryTagNormalizer.NormaliseTag(tag, memoryLimits);
            }
            catch (ArgumentException exception)
            {
                return new BadRequestObjectResult(exception.Message);
            }

            return ProcessRequest(
                request,
                () => new NuciApiContentResponse<GetMemorySummariesResponse>(
                    new GetMemorySummariesResponse(service.GetSummariesByTag(tag, page, pageSize))),
                Authorisation);
        }

        [HttpGet("batch")]
        public ActionResult GetBatch([FromQuery(Name = "ids")] IEnumerable<string> ids)
        {
            GetMemoriesBatchRequest request = new() { Ids = ids };
            IEnumerable<ValidationResult> validationResults = request.Validate(new ValidationContext(request));
            if (validationResults.Any())
            {
                return new BadRequestObjectResult(validationResults.First().ErrorMessage);
            }

            if (request.Ids.Count() > memoryLimits.MaxBatchIdentifiers)
            {
                return new BadRequestObjectResult(
                    $"The number of identifiers must not exceed {memoryLimits.MaxBatchIdentifiers}.");
            }

            return ProcessRequest(
                request,
                () => new NuciApiContentResponse<GetMemoriesBatchResponse>(
                    new GetMemoriesBatchResponse(service.Get(request.Ids))),
                Authorisation);
        }

        [HttpGet("search")]
        public ActionResult Search([FromQuery] SearchMemoriesRequest request)
        {
            string pattern = string.Empty;
            if (request.Pattern is not null)
            {
                pattern = request.Pattern;
            }

            int page = 1;
            if (request.Page is not null)
            {
                page = request.Page.Value;
            }

            int pageSize = memoryLimits.DefaultPageSize;
            if (request.PageSize is not null)
            {
                pageSize = request.PageSize.Value;
            }

            if (pageSize < 1 || pageSize > memoryLimits.MaxPageSize)
            {
                return new BadRequestObjectResult(
                    $"The page size must be between 1 and {memoryLimits.MaxPageSize}.");
            }

            PagedResult<NuxAiMemory> result;
            try
            {
                result = service.Search(pattern, page, pageSize);
            }
            catch (ArgumentException exception)
            {
                return new BadRequestObjectResult(exception.Message);
            }

            return ProcessRequest(
                request,
                () => new NuciApiContentResponse<GetMemoriesResponse>(
                    new GetMemoriesResponse(result)),
                Authorisation);
        }

        [HttpGet("summaries/search")]
        public ActionResult SearchSummaries([FromQuery] SearchMemorySummariesRequest request)
        {
            string pattern = string.Empty;
            if (request.Pattern is not null)
            {
                pattern = request.Pattern;
            }

            int page = 1;
            if (request.Page is not null)
            {
                page = request.Page.Value;
            }

            int pageSize = memoryLimits.DefaultPageSize;
            if (request.PageSize is not null)
            {
                pageSize = request.PageSize.Value;
            }

            if (pageSize < 1 || pageSize > memoryLimits.MaxPageSize)
            {
                return new BadRequestObjectResult(
                    $"The page size must be between 1 and {memoryLimits.MaxPageSize}.");
            }

            PagedResult<NuxAiMemorySummary> result;
            try
            {
                result = service.SearchSummaries(pattern, page, pageSize);
            }
            catch (ArgumentException exception)
            {
                return new BadRequestObjectResult(exception.Message);
            }

            return ProcessRequest(
                request,
                () => new NuciApiContentResponse<GetMemorySummariesResponse>(
                    new GetMemorySummariesResponse(result)),
                Authorisation);
        }

        [HttpGet("{id}")]
        public ActionResult Get([FromRoute(Name = "id")] string id)
            => ProcessRequest(
                new GetMemoryRequest { Id = id },
                () => new NuciApiContentResponse<GetMemoryResponse>(
                    new GetMemoryResponse(service.Get(id))),
                Authorisation);

        [HttpPut]
        public ActionResult Update([FromBody] UpdateMemoryRequest request)
        {
            string? summary = request.Summary;
            if (summary is null)
            {
                summary = string.Empty;
            }

            try
            {
                MemoryValidation.ValidateContent(request.Content, memoryLimits);
                MemoryValidation.ValidateSummary(summary, memoryLimits);
                MemoryTagNormalizer.Normalise(request.Tags, memoryLimits);
            }
            catch (ArgumentException exception)
            {
                return new BadRequestObjectResult(exception.Message);
            }

            return ProcessRequest(
                request,
                () => service.Update(new()
                {
                    Id = request.Id,
                    UpdatedDateTime = DateTimeOffset.Now,
                    Content = request.Content,
                    Summary = summary,
                    Tags = request.Tags,
                    Source = request.Source,
                    Confidence = request.Confidence
                }),
                Authorisation);
        }

        [HttpDelete("{id}")]
        public ActionResult Delete([FromRoute(Name = "id")] string id)
            => ProcessRequest(
                new DeleteMemoryRequest { Id = id },
                () => service.Delete(id),
                Authorisation);
    }
}
