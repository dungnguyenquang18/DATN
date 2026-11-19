using ART.BE.BL.SystemContext.Services;
using Microsoft.AspNetCore.Http;
using ART.BE.BL.IdentityContext.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class TestsController : ControllerBase
    {
        private readonly ISettingService _settingService;

        public TestsController(ISettingService settingService)
        {
            _settingService = settingService;
        }

        [HttpGet("get_setting_from_cache")]
        public async Task<IActionResult> GetSettingFromCache()
        {
            var setting = await _settingService.GetAllSettingsAsync();
            return Ok(setting.GetValue<int>("ACCESS_TOKEN_TTL_MIN"));
        }
    }
}
