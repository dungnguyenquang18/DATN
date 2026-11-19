using ART.BE.App.Base;
using Microsoft.AspNetCore.Mvc;
using ART.BE.BL.InferenceContext.Requests;
using ART.BE.BL.InferenceContext.Services;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/alert-policy")]
    [ApiController]
    public class AlertPolicyController : BaseApiController
    {
        private readonly IAlertPolicyService _policy;

        public AlertPolicyController(ILoggerFactory loggerFactory, IAlertPolicyService policy) : base(loggerFactory)
        {
            _policy = policy;
        }

        [HttpGet]
        public async Task<IActionResult> Get() => Ok(await _policy.GetAsync());

        [HttpPut]
        public async Task<IActionResult> Update([FromBody] AlertPolicyUpdateRequest request)
            => Ok(await _policy.UpdateAsync(request));
    }
}
