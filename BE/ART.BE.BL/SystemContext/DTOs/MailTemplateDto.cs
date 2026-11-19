using ART.BE.Shared.Exceptions;
using ART.BE.Shared.Utils;

namespace ART.BE.BL.SystemContext.DTOs
{
    public class MailTemplateDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string Key { get; set; }
        public string TemplateHtml { get; set; }
        public string LastModifiedAt { get; set; }
        public string VarsJsonData { get; set; }

        public string GetTemplate(params (string Name, string Value)[] vars)
        {
            var templateParams = VarsJsonData.ConvertTo<string[]>();
            var varNames = vars.Select(v => v.Name).ToArray();
            if (!templateParams.ToHashSet().SetEquals(varNames))
            {
                throw CustomException.ServerError(devMsg: "Biến template không khớp");
            }

            var template = TemplateHtml;
            foreach (var var in vars)
            {
                template = template.Replace($"{{{{{var.Name}}}}}", var.Value);
            }
            return template;
        }
    }
}
