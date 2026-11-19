using Mapster;

namespace ART.BE.Shared.Base
{
    public abstract class BaseRequest<TEntity> where TEntity : BaseEntity
    {
        public virtual void MapTo(TEntity target)
        {
            if (target == null) return;
            this.Adapt(target);
        }
    }
}
