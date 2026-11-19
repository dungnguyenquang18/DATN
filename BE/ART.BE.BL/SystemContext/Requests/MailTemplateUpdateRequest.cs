using ART.BE.BL.SystemContext.Entities;
using ART.BE.Shared.Attributes;
using ART.BE.Shared.Requests;

namespace ART.BE.BL.SystemContext.Requests
{
    public class MailTemplateUpdateRequest : UpdateRequest<MailTemplate>
    {
        [AppDisplayName("Tên mẫu")]
        [AppRequired]
        [AppLength(max: 100, min: 1)]
        public string? Name { get; set; }

        [AppDisplayName("Key mẫu")]
        [AppRequired]
        [Unique(typeof(MailTemplate), nameof(MailTemplate.Key))]
        [AppRegex(@"^[A-Z0-9_]+$", "Key mẫu chỉ bao gồm chữ số, chữ cái in hoa và dấu gạch dưới _")]
        public string? Key { get; set; }

        [AppDisplayName("Nội dung mẫu")]
        [AppRequired]
        public string? TemplateHtml { get; set; }

        [AppDisplayName("Biến")]
        public string? VarsJsonData { get; set; } = "[]";
    }
}
