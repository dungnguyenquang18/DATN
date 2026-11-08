using ART.BE.Shared.Base;

namespace ART.BE.Shared.Requests
{
    public abstract class CreateRequest<TEntity> : BaseRequest<TEntity> where TEntity : BaseEntity
    {
    }
}
