using ART.BE.BL.Base;
using ART.BE.BL.Base.Impl;
using ART.BE.BL.ResourceContext.Services;
using ART.BE.BL.SystemContext.Entities;
using ART.BE.BL.SystemContext.Services;
using ART.BE.BL.SystemContext.Utils;
using ART.BE.Shared.Exceptions;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging;
using MimeKit;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ART.BE.IL.Mail
{
    public class MailService : CRUDService<MailTemplate>, IMailService
    {
        private readonly ISettingService _settingService;
        private readonly IFileService _fileService;

        public MailService(
            ILoggerFactory loggerFactory,
            IUnitOfWork unitOfWork,
            ISettingService settingService,
            IFileService fileService) : base(loggerFactory, unitOfWork)
        {
            _settingService = settingService;
            _fileService = fileService;
        }

        private string MapVarsToEmailTemplate(MailTemplate template, Dictionary<string, string> vars)
        {
            var variables = Regex.Matches(template.TemplateHtml, @"\{\{([A-Z0-9_]+)\}\}")
                .Select(x => x.Groups[1].Value)
                .Distinct()
                .ToList();

            if (!vars.Keys.ToHashSet().SetEquals(variables))
            {
                throw CustomException.ServerError("Biến mapping vào email template không khớp, Template key = " + template.Key);
            }

            var result = Regex.Replace(
                template.TemplateHtml,
                @"\{\{([A-Z0-9_]+)\}\}",
                match =>
                {
                    var key = match.Groups[1].Value;
                    return vars[key];
                }
            );

            return result;
        }

        public async Task SendEmailAsync(string to, string subject, string templateKey, Dictionary<string, string> vars)
        {
            try
            {
                // Lấy template
                var template = await _unitOfWork.Repository<MailTemplate>().GetFirstAsync(e => e.Key == templateKey);
                if (template == null)
                {
                    throw CustomException.ServerError(devMsg: "Template gửi mail không tồn tại");
                }

                template.TemplateHtml = MapVarsToEmailTemplate(template, vars);

                var settings = await _settingService.GetAllSettingsAsync();
                var mail = new MimeMessage();
                mail.Subject = subject;
                mail.From.Add(new MailboxAddress(
                    name: settings.GetValue<string>(SystemConfigKey.SYSTEM_EMAIL_NAME),
                    address: settings.GetValue<string>(SystemConfigKey.SYSTEM_EMAIL)
                ));
                mail.To.Add(address: MailboxAddress.Parse(to));
                mail.Body = new TextPart(MimeKit.Text.TextFormat.Html)
                {
                    Text = template.TemplateHtml
                };

                using var smtpClient = new SmtpClient();
                await smtpClient.ConnectAsync(
                    host: settings.GetValue<string>(SystemConfigKey.SYSTEM_EMAIL_HOST),
                    port: settings.GetValue<int>(SystemConfigKey.SYSTEM_EMAIL_PORT),
                    options: MailKit.Security.SecureSocketOptions.StartTls);
                await smtpClient.AuthenticateAsync(
                    userName: settings.GetValue<string>(SystemConfigKey.SYSTEM_EMAIL),
                    password: settings.GetValue<string>(SystemConfigKey.SYSTEM_EMAIL_PASS));
                await smtpClient.SendAsync(mail);
                await smtpClient.DisconnectAsync(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi gửi mail");
            }
        }

        #region Override
        protected override Task BeforeCreateAsync<TCreateRequest>(MailTemplate entity, TCreateRequest request)
        {


            return base.BeforeCreateAsync(entity, request);
        }
        #endregion

        #region Private
        private async Task<string> SaveImagesInTemplate(string template)
        {
            var matches = Regex.Matches(
                template,
                @"data:[^;]+;base64,[^""']+",
                RegexOptions.IgnoreCase
            );

            foreach (Match match in matches.Cast<Match>().Reverse())
            {
                //var url = await UploadBase64Async(match.Value);
                var url = "";

                template = template.Remove(
                    match.Index,
                    match.Length
                ).Insert(
                    match.Index,
                    url
                );
            }

            return template;
        }
        #endregion
    }
}
