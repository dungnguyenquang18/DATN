using ART.BE.BL.Base;
using ART.BE.BL.SystemContext.Entities;

namespace ART.BE.BL.SystemContext.Services
{
    public interface IMailService : ICRUDService<MailTemplate>
    {
        Task SendEmailAsync(string to, string subject, string templateKey, Dictionary<string, string> vars);
    }
}
