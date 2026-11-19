using ART.BE.BL.Base;
using ART.BE.BL.Base.Impl;
using ART.BE.BL.IdentityContext.Utils;
using ART.BE.BL.SystemContext.DTOs;
using ART.BE.BL.SystemContext.Entities;
using ART.BE.BL.SystemContext.Enums;
using ART.BE.BL.SystemContext.Utils;
using ART.BE.Shared.Exceptions;
using ART.BE.Shared.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace ART.BE.BL.SystemContext.Services.Impl
{
    public class SettingService : CRUDService<Setting>, ISettingService
    {
        private readonly IHttpContextAccessor _httpAccessor;
        private readonly ICacheService _cacheService;

        public SettingService(
            ILoggerFactory loggerFactory,
            IUnitOfWork unitOfWork,
            ICacheService cacheService,
            IHttpContextAccessor httpAccessor) : base(loggerFactory, unitOfWork)
        {
            _httpAccessor = httpAccessor;
            _cacheService = cacheService;
        }

        public async Task UpdateValuesAsync(IDictionary<string, string?> values)
        {
            var keys = values.Keys.ToList();
            var rows = await _unitOfWork.Repository<Setting>().GetAllAsync(e => keys.Contains(e.Key));
            var missing = keys.Except(rows.Select(r => r.Key)).ToList();
            if (missing.Count > 0) throw CustomException.BadRequest($"Không có cấu hình: {string.Join(", ", missing)}");

            var now = DateTime.UtcNow;
            foreach (var row in rows)
            {
                var v = values[row.Key] ?? "";
                var bad = row.ValueType switch
                {
                    SettingFieldValueType.Int => !int.TryParse(v, out _),
                    SettingFieldValueType.Decimal => !decimal.TryParse(v, out _),
                    SettingFieldValueType.Bool => !bool.TryParse(v, out _),
                    SettingFieldValueType.Json => v.Trim().Length > 0 && !IsJson(v),
                    _ => false
                };
                if (bad) throw CustomException.BadRequest($"Giá trị của '{row.Description ?? row.Key}' không hợp lệ");
                row.Value = v;
                row.LastModifiedAt = now;
                _unitOfWork.Repository<Setting>().Update(row);
            }
            await _unitOfWork.SaveChangesAsync();
            await _cacheService.RemoveAsync(SettingUtil.SETTING_CACHE_KEY);
        }

        private static bool IsJson(string v)
        {
            try { System.Text.Json.JsonDocument.Parse(v).Dispose(); return true; }
            catch (System.Text.Json.JsonException) { return false; }
        }

        public async Task<SettingsDto> GetAllSettingsAsync()
        {
            var res = await _cacheService.GetOrSetAsync(
                SettingUtil.SETTING_CACHE_KEY,
                async ct =>
                {
                    var settings = await _unitOfWork.Repository<Setting>()
                        .GetAllAsync(e => true);
                    return settings.ConvertToDto();
                },
                TimeSpan.FromDays(1),
                _httpAccessor.HttpContext?.RequestAborted ?? default
            );

            return res;
        }

        public async Task InitSettingsAsync()
        {
            var settings = new List<Setting>();

            #region Khởi tạo các cấu hình phân quyền và xác thực
            settings.AddRange([
                new Setting {
                    Key = IdentityConfigKeys.ACCESS_TOKEN_TTL_MIN,
                    Group = "Xác thực và phân quyền",
                    ValueType = SettingFieldValueType.Int,
                    Description = "Access Token TTL (phút)",
                    Value = "5",
                    IsDefault = true
                },
                new Setting {
                    Key = IdentityConfigKeys.REFRESH_TOKEN_TTL_MIN,
                    Group = "Xác thực và phân quyền",
                    ValueType = SettingFieldValueType.Int,
                    Description = "Refresh Token TTL (phút)",
                    Value = "120",
                    IsDefault = true
                },
                new Setting {
                    Key = IdentityConfigKeys.IS_ENABLE_REFRESH_TOKEN,
                    Group = "Xác thực và phân quyền",
                    ValueType = SettingFieldValueType.Bool,
                    Description = "Kích hoạt cơ chế refresh token",
                    Value = "true",
                    IsDefault = true
                },
                new Setting {
                    Key = IdentityConfigKeys.NEW_ACCOUNT_EMAIL_TEMPLATE_KEY,
                    Group = "Xác thực và phân quyền",
                    ValueType = SettingFieldValueType.String,
                    Description = "Key của template email thông báo tài khoản mới đăng kí",
                    Value = "Chưa thiết lập",
                    IsDefault = true
                },
                new Setting {
                    Key = SystemConfigKey.SYSTEM_EMAIL,
                    Group = "Hệ thống gửi mail",
                    ValueType = SettingFieldValueType.String,
                    Description = "Địa chỉ email bot",
                    Value = "Chưa cấu hình",
                    IsDefault = true
                },
                new Setting {
                    Key = SystemConfigKey.SYSTEM_EMAIL_PASS,
                    Group = "Hệ thống gửi mail",
                    ValueType = SettingFieldValueType.String,
                    Description = "Mật khẩu email bot",
                    Value = "Chưa cấu hình",
                    IsDefault = true
                },
                new Setting {
                    Key = SystemConfigKey.SYSTEM_EMAIL_PORT,
                    Group = "Hệ thống gửi mail",
                    ValueType = SettingFieldValueType.Int,
                    Description = "Cổng",
                    Value = "Chưa cấu hình",
                    IsDefault = true
                },
                new Setting {
                    Key = SystemConfigKey.SYSTEM_EMAIL_HOST,
                    Group = "Hệ thống gửi mail",
                    ValueType = SettingFieldValueType.String,
                    Description = "Host",
                    Value = "Chưa cấu hình",
                    IsDefault = true
                },
                new Setting {
                    Key = SystemConfigKey.SYSTEM_EMAIL_NAME,
                    Group = "Hệ thống gửi mail",
                    ValueType = SettingFieldValueType.String,
                    Description = "Tên đại diện",
                    Value = "Chưa cấu hình",
                    IsDefault = true
                }

            ]);
            #endregion

            #region Lưu lượng truy cập và chặn IP
            settings.AddRange([
                new Setting {
                    Key = TrafficConfigKeys.TRACKING_ENABLED,
                    Group = TrafficConfigKeys.GROUP,
                    ValueType = SettingFieldValueType.Bool,
                    Description = "Thống kê lượt truy cập và request",
                    Value = "true",
                    IsDefault = true
                },
                new Setting {
                    Key = TrafficConfigKeys.RATE_LIMIT_PER_MIN,
                    Group = TrafficConfigKeys.GROUP,
                    ValueType = SettingFieldValueType.Int,
                    Description = "Số request tối đa mỗi phút trên một IP (0 = không giới hạn)",
                    Value = "300",
                    IsDefault = true
                },
                new Setting {
                    Key = TrafficConfigKeys.AUTO_BLOCK_MINUTES,
                    Group = TrafficConfigKeys.GROUP,
                    ValueType = SettingFieldValueType.Int,
                    Description = "Thời gian tự khóa IP khi vượt giới hạn (phút, 0 = chỉ trả 429, không khóa)",
                    Value = "15",
                    IsDefault = true
                },
                new Setting {
                    Key = TrafficConfigKeys.IP_WHITELIST,
                    Group = TrafficConfigKeys.GROUP,
                    ValueType = SettingFieldValueType.String,
                    Description = "IP không bao giờ bị giới hạn hoặc chặn (cách nhau bằng dấu phẩy)",
                    Value = "127.0.0.1,::1",
                    IsDefault = true
                }
            ]);
            #endregion

            settings.Add(new Setting {
                Key = DashboardConfigKeys.PING_TARGETS,
                Group = DashboardConfigKeys.GROUP,
                ValueType = SettingFieldValueType.Json,
                Description = "Các host cần đo ping trên trang Tổng quan, dạng mảng JSON: [{\"name\":\"PGDB\",\"host\":\"example.com\",\"port\":5432}]. Có port: đo kết nối TCP; bỏ port: ping ICMP",
                Value = DefaultPingTargets(),
                IsDefault = true
            });

            #region Nhật ký
            var auditDays = int.TryParse(Environment.GetEnvironmentVariable("AUDIT_LOG_RETENTION_DAYS"), out var ad) && ad > 0 ? ad : 90;
            settings.AddRange([
                new Setting {
                    Key = LogConfigKeys.AUDIT_ENABLED, Group = LogConfigKeys.GROUP, ValueType = SettingFieldValueType.Bool,
                    Description = "Ghi nhật ký thao tác (POST/PUT/PATCH/DELETE)", Value = "true", IsDefault = true
                },
                new Setting {
                    Key = LogConfigKeys.AUDIT_RETENTION_DAYS, Group = LogConfigKeys.GROUP, ValueType = SettingFieldValueType.Int,
                    Description = "Số ngày giữ file nhật ký thao tác", Value = auditDays.ToString(), IsDefault = true
                },
                new Setting {
                    Key = LogConfigKeys.ERROR_LOG_MIN_STATUS, Group = LogConfigKeys.GROUP, ValueType = SettingFieldValueType.Int,
                    Description = "Ghi nhật ký mọi request có mã trạng thái từ mức này trở lên (0 = tắt, 400 = lỗi 4xx và 5xx, 500 = chỉ lỗi 5xx)", Value = "400", IsDefault = true
                }
            ]);
            #endregion

            var existingKeys = await _unitOfWork.Repository<Setting>().GetAllAsync(
                predicate: e => true,
                selector: e => e.Key);
            foreach (var s in settings)
            {
                if (existingKeys.Contains(s.Key)) continue;
                _unitOfWork.Repository<Setting>().Add(s);
            }

            await _unitOfWork.SaveChangesAsync();
        }

        /// <summary>Mặc định gồm Postgres và Redis, lấy host/port từ chuỗi kết nối trong biến môi trường</summary>
        private static string DefaultPingTargets()
        {
            static (string Host, int Port) Pg()
            {
                var cs = EnvUtil.Get(EnvNames.BASE_POSTGRES_CONNECTION_STRING) ?? "";
                string host = "localhost"; var port = 5432;
                foreach (var part in cs.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var kv = part.Split('=', 2);
                    if (kv.Length != 2) continue;
                    var k = kv[0].Trim().ToLowerInvariant();
                    if (k is "host" or "server") host = kv[1].Trim();
                    else if (k == "port" && int.TryParse(kv[1].Trim(), out var p)) port = p;
                }
                return (host, port);
            }

            static (string Host, int Port) Redis()
            {
                var first = (EnvUtil.Get(EnvNames.BASE_REDIS_CONNECTION_STRING) ?? "").Split(',')[0].Trim();
                var idx = first.LastIndexOf(':');
                return idx > 0 && int.TryParse(first[(idx + 1)..], out var p) ? (first[..idx], p) : (first.Length > 0 && !first.Contains('=') ? first : "localhost", 6379);
            }

            var pg = Pg(); var rd = Redis();
            return System.Text.Json.JsonSerializer.Serialize(new object[]
            {
                new { name = "Postgres", host = pg.Host, port = pg.Port },
                new { name = "Redis", host = rd.Host, port = rd.Port }
            });
        }

        #region Override Lifecycle Hooks
        private static void ValidateJson(Setting entity)
        {
            if (entity.ValueType != SettingFieldValueType.Json || string.IsNullOrWhiteSpace(entity.Value)) return;
            try { System.Text.Json.JsonDocument.Parse(entity.Value).Dispose(); }
            catch (System.Text.Json.JsonException ex) { throw CustomException.BadRequest($"Giá trị không phải JSON hợp lệ: {ex.Message}"); }
        }

        protected override Task BeforeCreateAsync<TCreateRequest>(Setting entity, TCreateRequest request)
        {
            ValidateJson(entity);
            return base.BeforeCreateAsync(entity, request);
        }

        protected override Task BeforeUpdateAsync<TUpdateRequest>(Setting entity, TUpdateRequest request)
        {
            ValidateJson(entity);
            return base.BeforeUpdateAsync(entity, request);
        }

        protected override Task BeforeDeleteAsync(List<Setting> deletedEntities)
        {
            if (deletedEntities.Any(e => e.IsDefault))
            {
                throw CustomException.BadRequest("Không thể xóa các cấu hình mặc định.");
            }

            return base.BeforeDeleteAsync(deletedEntities);
        }
        #endregion
    }
}
