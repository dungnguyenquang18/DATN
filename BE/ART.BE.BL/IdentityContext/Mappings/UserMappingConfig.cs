using ART.BE.BL.IdentityContext.DTOs;
using ART.BE.BL.IdentityContext.Entities;
using Mapster;

namespace ART.BE.BL.IdentityContext.Mappings
{
    public class UserMappingConfig : IRegister
    {
        public void Register(TypeAdapterConfig config)
        {
            config.NewConfig<User, UserDto>()
                .Map(dto => dto.Id, u => u.GuidId)
                .Map(dto => dto.RoleName, u => u.Role.RoleName);
        }
    }
}
