using ART.BE.Shared.Base;
using Mapster;

namespace ART.BE.Shared.Requests
{
    public abstract class UpdateRequest<TEntity> : BaseRequest<TEntity> where TEntity : BaseEntity
    {
        [AdaptIgnore]
        public Guid Id { get; set; }
    }
}
