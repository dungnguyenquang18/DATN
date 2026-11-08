using ART.BE.BL.SystemContext.Enums;
using ART.BE.Shared.Exceptions;
using ART.BE.Shared.Utils;
using System.Text.Json.Serialization;

namespace ART.BE.BL.SystemContext.DTOs
{
    /// <summary>
    /// Đối tượng đại diện cho cấu hình hệ thống
    /// </summary>
    public class SettingsDto
    {
        public List<SettingGroupDto> Groups { get; set; } = [];

        public T GetValue<T>(string key)
        {
            foreach (var g in Groups)
            {
                var setting = g.Fields.FirstOrDefault(f => f.Key == key);
                if (setting != null)
                {
                    if (setting.Value.TryConvertTo<T>(out T res))
                    {
                        return res; 
                    }
                    else
                    {
                        throw CustomException.ServerError(devMsg: $"Định dạng cấu hình không hợp lệ (Mong muốn {typeof(T).Name}), KEY = {key}");
                    } 
                }
            }
            throw CustomException.ServerError(devMsg: "Cấu hình không tồn tại, KEY = " + key);
        }
    }

    public class SettingGroupDto
    {
        public string Description { get; set; }
        public List<SettingFieldDto> Fields { get; set; } = [];
    }

    public class SettingFieldDto
    {
        public Guid Id { get; set; }
        public string Key { get; set; }
        public string Group { get; set; }
        public string Description { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public SettingFieldValueType ValueType { get; set; }
        public object Value { get; set; }
        public List<object> Options { get; set; } = [];
        public string? Extra { get; set; }
        public bool IsDefault { get; set; }
    }
}
