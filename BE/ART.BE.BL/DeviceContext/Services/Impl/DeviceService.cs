using ART.BE.BL.Base;
using ART.BE.BL.Base.Impl;
using ART.BE.BL.DeviceContext.DTOs;
using ART.BE.BL.DeviceContext.Entities;
using ART.BE.BL.DeviceContext.Requests;
using ART.BE.Shared.Exceptions;
using Mapster;
using Microsoft.Extensions.Logging;

namespace ART.BE.BL.DeviceContext.Services.Impl
{
    public class DeviceService : CRUDService<Device>, IDeviceService
    {
        public DeviceService(ILoggerFactory loggerFactory, IUnitOfWork unitOfWork) : base(loggerFactory, unitOfWork)
        {
        }

        protected override async Task BeforeCreateAsync<TCreateRequest>(Device entity, TCreateRequest request)
        {
            if (request is DeviceCreateRequest r &&
                await _unitOfWork.Repository<Device>().ExistsAsync(d => d.ExternalId == r.ExternalId))
            {
                throw CustomException.BadRequest($"Mã thiết bị nguồn {r.ExternalId} đã tồn tại");
            }
        }

        public async Task<DeviceDto> SetMonitoredAsync(Guid id, bool isMonitored)
        {
            var repo = _unitOfWork.Repository<Device>();
            var device = await repo.GetFirstAsync(d => d.GuidId == id)
                ?? throw CustomException.NotFound($"Không tìm thấy thiết bị với ID = {id}");

            device.IsMonitored = isMonitored;
            repo.Update(device);
            await _unitOfWork.SaveChangesAsync();
            _logger.LogInformation("Thiết bị {Id} {State} giám sát", id, isMonitored ? "bật" : "tắt");
            return device.Adapt<DeviceDto>();
        }
    }
}
