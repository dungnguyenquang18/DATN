namespace ART.BE.BL.ModelContext.DTOs
{
    public class ModelVersionDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string ArtPath { get; set; } = string.Empty;
        public string? LgbmPath { get; set; }
        public double CombineWeight { get; set; }
        public string DictionaryVersion { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
