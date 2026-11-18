using ART.BE.App.Base;
using Microsoft.AspNetCore.Mvc;
using ART.BE.BL.DeviceContext.DTOs;
using ART.BE.BL.DeviceContext.Requests;
using ART.BE.BL.DeviceContext.Services;
using ART.BE.BL.InferenceContext.Services;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class DevicesController : BaseApiController
    {
        private readonly IDeviceService _devices;
        private readonly IPredictionQueryService _predictions;

        public DevicesController(ILoggerFactory loggerFactory, IDeviceService devices, IPredictionQueryService predictions) : base(loggerFactory)
        {
            _devices = devices;
            _predictions = predictions;
        }

        /// <summary>Danh sách thiết bị (phân trang, lọc theo từ khóa và trạng thái giám sát)</summary>
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] DeviceSearchRequest request)
            => Ok(await _devices.GetPagingAsync<DeviceSearchRequest, DeviceDto>(request));

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] DeviceCreateRequest request)
            => Ok(await _devices.CreateAsync(request));

        /// <summary>Bật/tắt giám sát thiết bị</summary>
        [HttpPatch("{id:guid}")]
        public async Task<IActionResult> SetMonitored(Guid id, [FromBody] DeviceMonitorRequest request)
            => Ok(await _devices.SetMonitoredAsync(id, request.IsMonitored));

        /// <summary>Lịch sử dự báo của một thiết bị theo khoảng thời gian (UTC)</summary>
        [HttpGet("{id:guid}/predictions")]
        public async Task<IActionResult> GetPredictions(Guid id, [FromQuery] DateTime? from, [FromQuery] DateTime? to,
            [FromQuery] int pageIndex = 1, [FromQuery] int pageSize = 50)
            => Ok(await _predictions.GetDevicePredictionsAsync(id, from, to, pageIndex, pageSize));
    }
}
