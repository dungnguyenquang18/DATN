using ART.BE.BL.ModelContext.DTOs;
using ART.BE.BL.ModelContext.Entities;
using Mapster;

namespace ART.BE.BL.ModelContext.Mappings
{
    public class ModelVersionMapping : IRegister
    {
        public void Register(TypeAdapterConfig config)
        {
            config.NewConfig<ModelVersion, ModelVersionDto>()
                .Map(dto => dto.Id, entity => entity.GuidId)
                .Map(dto => dto.DictionaryVersion, entity => entity.Dictionary.Version);
        }
    }
}
