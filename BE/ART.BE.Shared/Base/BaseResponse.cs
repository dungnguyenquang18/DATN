using Mapster;

namespace ART.BE.Shared.Base
{
    public abstract class BaseResponse<TEntity> where TEntity : BaseEntity
    {
        public virtual void MapFrom(TEntity entity)
        {
            if (entity == null) return;
            this.Adapt(entity);
        }
    }
}
