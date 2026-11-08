using ART.BE.BL.SystemContext.DTOs;
using ART.BE.BL.SystemContext.Entities;
using Mapster;

namespace ART.BE.BL.SystemContext.Mappings
{
    public class SettingMapping : IRegister
    {
        public void Register(TypeAdapterConfig config)
        {
            config.NewConfig<Setting, SettingFieldDto>()
                .Map(dto => dto.Id, entity => entity.GuidId);
        }
    }
}
