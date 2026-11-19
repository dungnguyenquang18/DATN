using ART.BE.App.Base;
using ART.BE.BL.IdentityContext.Entities;
using ART.BE.BL.IdentityContext.Enums;
using ART.BE.DL;
using Microsoft.EntityFrameworkCore;
using ART.BE.BL.JobContext.Enums;
using ART.BE.BL.SystemContext.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;

namespace ART.BE.App.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class EnumsController : BaseApiController
    {
        private readonly AppDbContext _db;

        public EnumsController(ILoggerFactory loggerFactory, AppDbContext db) : base(loggerFactory)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> GetEnums()
        {
            // Vai trò lấy từ DB để gồm cả vai trò tùy chỉnh
            var roles = await _db.Set<Role>().AsNoTracking().OrderBy(r => r.Id)
                .ToDictionaryAsync(r => r.RoleName, r => r.Description ?? r.RoleName);

            return Ok(new
            {
                roles,
                genders = GetEnumDict<Gender>(),
                settingValueTypes = GetEnumDict<SettingFieldValueType>(),
                jobStatus = GetEnumDict<JobRunStatus>(),
                jobRunTriggers = GetEnumDict<JobRunTrigger>(),
                jobRunnerHostStatus = GetEnumDict<JobRunnerHostStatus>()
            });
        }

        private Dictionary<string, string> GetEnumDict<E>() where E : struct, Enum
        {
            var dict = new Dictionary<string, string>();

            foreach (var value in Enum.GetValues<E>())
            {
                try
                {
                    var field = typeof(E).GetField(value.ToString());

                    var description = field?
                        .GetCustomAttributes(typeof(DescriptionAttribute), false)
                        .FirstOrDefault() as DescriptionAttribute;

                    dict.Add(
                        value.ToString(),
                        description?.Description ?? value.ToString()
                    );
                }
                catch
                {
                    dict.Add(
                        value.ToString(),
                        value.ToString()
                    );
                }
            }

            return dict;
        }
    }
}
