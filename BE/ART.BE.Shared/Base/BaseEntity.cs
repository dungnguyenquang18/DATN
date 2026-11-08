namespace ART.BE.Shared.Base
{
    /// <summary>
    /// Entity root cho mọi thực thể
    /// </summary>
    public abstract class BaseEntity
    {
        public long Id { get; set; }
        public Guid GuidId { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? CreatedBy { get; set; } = "system";
        public DateTime LastModifiedAt { get; set; }
        public string? LastModifiedBy { get; set; } = "system";
    }
}
