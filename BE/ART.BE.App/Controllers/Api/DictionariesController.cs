using ART.BE.App.Base;
using ART.BE.BL.ModelContext.Requests;
using ART.BE.BL.ModelContext.Services;
using Microsoft.AspNetCore.Mvc;

namespace ART.BE.App.Controllers.Api
{
    /// <summary>Từ điển mẫu log. Mỗi phiên bản nhập một lần, không sửa.</summary>
    [Route("api/[controller]")]
    [ApiController]
    public class DictionariesController(ILoggerFactory loggerFactory, ILogDictionaryService dictionaries) : BaseApiController(loggerFactory)
    {
        [HttpGet]
        public async Task<IActionResult> GetAll() => Ok(await dictionaries.GetAllAsync());

        /// <summary>Nhập từ điển mới; vị trí trong templates là mã khái niệm</summary>
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] LogDictionaryCreateRequest request) => Ok(await dictionaries.CreateAsync(request));
    }
}
