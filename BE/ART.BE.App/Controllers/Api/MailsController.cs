using ART.BE.App.Base;
using ART.BE.BL.SystemContext.DTOs;
using ART.BE.BL.SystemContext.Requests;
using ART.BE.BL.SystemContext.Services;
using ART.BE.Shared.Requests;
using ART.BE.BL.IdentityContext.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class MailsController : BaseApiController
    {
        private readonly IMailService _mailService;

        public MailsController(
            ILoggerFactory loggerFactory, 
            IMailService mailService) : base(loggerFactory)
        {
            _mailService = mailService;
        }

        [HttpPost("templates/paging")]
        public async Task<IActionResult> GetAllTemplates([FromBody] MailTemplateSearchRequest request)
        {
            var res = await _mailService.GetPagingAsync<MailTemplateSearchRequest, MailTemplateDto>(request);
            return Ok(res);
        }

        [HttpPost("templates")]
        public async Task<IActionResult> CreateTemplate([FromBody] MailTemplateCreateRequest request)
        {
            var res = await _mailService.CreateAsync(request);
            return Ok(res);
        }

        [HttpPut("templates")]
        public async Task<IActionResult> UpdateTemplate([FromBody] MailTemplateUpdateRequest request)
        {
            var res = await _mailService.UpdateAsync(request);
            return Ok(res);
        }

        [HttpPost("templates/delete")]
        public async Task<IActionResult> DelteTemplate([FromBody] DeleteRequest request)
        {
            var res = await _mailService.DeleteAsync(request);
            return Ok(res);
        }
    }
}
