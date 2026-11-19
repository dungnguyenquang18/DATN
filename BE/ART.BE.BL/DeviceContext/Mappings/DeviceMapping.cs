using ART.BE.BL.DeviceContext.DTOs;
using ART.BE.BL.DeviceContext.Entities;
using Mapster;

namespace ART.BE.BL.DeviceContext.Mappings
{
    public class DeviceMapping : IRegister
    {
        public void Register(TypeAdapterConfig config)
        {
            config.NewConfig<Device, DeviceDto>()
                .Map(dto => dto.Id, entity => entity.GuidId);
        }
    }
}
