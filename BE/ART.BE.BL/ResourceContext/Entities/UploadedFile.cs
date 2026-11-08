using ART.BE.Shared.Base;

namespace ART.BE.BL.ResourceContext.Entities
{
    public class UploadedFile : BaseEntity
    {
        public string Name { get; set; }
        public string Extension { get; set; }
        public long SizeBytes { get; set; }
        public string SourcePath { get; set; }
        public bool IsPrivate { get; set; }
        public bool IsSavedInCloud { get; set; }
    }
}
