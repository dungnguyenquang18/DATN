using ART.BE.Shared.Base;

namespace ART.BE.BL.SystemContext.Entities
{
    public class MailTemplate : BaseEntity
    {
        public string Name { get; set; }
        public string Key { get; set; }
        public string TemplateHtml { get; set; }
        public bool IsInUsed { get; set; } = false;
        public string VarsJsonData { get; set; }
    }
}
