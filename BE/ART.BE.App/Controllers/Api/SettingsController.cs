using ART.BE.App.Base;
using ART.BE.BL.SystemContext.Requests;
using ART.BE.BL.SystemContext.Services;
using ART.BE.Shared.Requests;
using ART.BE.BL.IdentityContext.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class SettingsController : BaseApiController
    {
        private readonly ISettingService _settingService;

        public SettingsController(
            ILoggerFactory loggerFactory, 
            ISettingService settingService) : base(loggerFactory)
        {
            _settingService = settingService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllSettings()
        {
            var res = await _settingService.GetAllSettingsAsync();
            return Ok(res);
        }

        public class UpdateValuesRequest
        {
            /// <summary>key cấu hình -> giá trị mới (chuỗi). Chỉ sửa giá trị của cấu hình đã có, không tạo mới.</summary>
            public Dictionary<string, string?> Values { get; set; } = new();
        }

        /// <summary>Sửa giá trị nhiều cấu hình một lần (dùng cho tab Cấu hình của từng chức năng); kiểm tra đúng kiểu dữ liệu</summary>
        [HttpPut("values")]
        public async Task<IActionResult> UpdateValues([FromBody] UpdateValuesRequest request)
        {
            await _settingService.UpdateValuesAsync(request.Values);
            return Ok();
        }

        [HttpPost]
        public async Task<IActionResult> CreateSetting([FromBody] SettingCreateRequest request)
        {
            var res = await _settingService.CreateAsync(request);
            return Ok(res);
        }

        [HttpPut]
        public async Task<IActionResult> UpdateSetting([FromBody] SettingUpdateRequest request)
        {
            var res = await _settingService.UpdateAsync(request);
            return Ok(res);
        }

        [HttpPost("delete")]
        public async Task<IActionResult> DeleteSetting([FromBody] DeleteRequest request)
        {
            var res = await _settingService.DeleteAsync(request);
            return Ok(res);
        }
    }
}
