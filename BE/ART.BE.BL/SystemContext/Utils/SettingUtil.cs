using ART.BE.BL.SystemContext.DTOs;
using ART.BE.BL.SystemContext.Entities;
using ART.BE.BL.SystemContext.Enums;
using ART.BE.Shared.Utils;
using System.Reflection;

namespace ART.BE.BL.SystemContext.Utils
{
    /// <summary>
    /// Lớp hỗ trợ các thao tác liên quan đến cấu hình hệ thống
    /// </summary>
    public static class SettingUtil
    {
        public const string SETTING_CACHE_KEY = "settings";

        public static SettingsDto ConvertToDto(this List<Setting> settings)
        {
            var dict = settings
                .GroupBy(s => s.Group)
                .ToDictionary(g => g.Key, g => g.OrderBy(s => s.CreatedAt).ToList());
            var groups = dict.Keys.Select(k => new SettingGroupDto
            {
                Description = k,
                Fields = dict[k].Select(x => ConvertToFieldDto(x)).ToList()
            }).ToList();

            return new SettingsDto
            {
                Groups = groups
            };
        }

        private static SettingFieldDto ConvertToFieldDto(this Setting setting)
        {
            var field = new SettingFieldDto
            {
                Id = setting.GuidId,
                Key = setting.Key,
                Group = setting.Group,
                ValueType = setting.ValueType,
                Description = setting.Description,
                Extra = setting.Extra,
                IsDefault = setting.IsDefault
            };

            var extra = JsonUtil.FromJson<Dictionary<string, object>>(setting.Extra);

            switch (setting.ValueType)
            {
                case SettingFieldValueType.String:
                    field.Value = setting.Value;
                    break;
                case SettingFieldValueType.Int:
                    field.Value = int.TryParse(setting.Value, out var intValue) ? intValue : 0;
                    break;
                case SettingFieldValueType.Bool:
                    field.Value = bool.TryParse(setting.Value, out var boolValue) ? boolValue : false;
                    break;
                case SettingFieldValueType.DateTime:
                    field.Value = DateTime.TryParse(setting.Value, out var dateTimeValue) ? dateTimeValue : DateTime.MinValue;
                    break;
                case SettingFieldValueType.Decimal:
                    field.Value = decimal.TryParse(setting.Value, out var decimalValue) ? decimalValue : 0m;
                    break;
                case SettingFieldValueType.SelectOne:
                case SettingFieldValueType.SelectMany:
                    field.Value = setting.Value;
                    if (extra != null && extra.TryGetValue("Options", out object? value))
                    {
                        field.Options = JsonUtil.FromJson<List<object>>(value.ToString());
                    }
                    break;
                default:
                    field.Value = setting.Value; // Default to string if unknown type
                    break;
            }

            return field;
        }
    }
}
