using System;
using System.Linq;

using Microsoft.AspNetCore.Mvc;

using NuciAPI.Controllers;
using NuciAPI.Responses;

using GptMemoryStore.Api.Requests;
using GptMemoryStore.Api.Responses;
using GptMemoryStore.Configuration;
using GptMemoryStore.Service;
using GptMemoryStore.Service.Models;

namespace GptMemoryStore.Api.Controllers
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
                    Source = request.Source,
                    Confidence = request.Confidence
                }),
                Authorisation);
        }

        [HttpGet]
        public ActionResult Get()
            => ProcessRequest(
                new GetMemoriesRequest(),
                () => new NuciApiContentResponse<GetMemoriesResponse>(new()
                {
                    Memories = service
                        .Get()
                        .OrderByDescending(memory => memory.UpdatedDateTime)
                        .ThenByDescending(memory => memory.CreatedDateTime)
                        .Select(memory => new GetMemoryResponse(memory))
                }),
                Authorisation);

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
