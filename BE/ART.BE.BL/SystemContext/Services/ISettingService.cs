using ART.BE.BL.Base;
using ART.BE.BL.SystemContext.DTOs;
using ART.BE.BL.SystemContext.Entities;
using ART.BE.BL.SystemContext.Requests;

namespace ART.BE.BL.SystemContext.Services
{
    public interface ISettingService : ICRUDService<Setting>
    {
        /// <summary>
        /// Lấy all cấu hình trong hệ thống
        /// </summary>
        /// <returns></returns>
        Task<SettingsDto> GetAllSettingsAsync();

        /// <summary>
        /// Khởi tạo các trường cấu hình trong hệ thống nếu chưa có
        /// </summary>
        Task InitSettingsAsync();

        /// <summary>
        /// Sửa giá trị nhiều cấu hình đã có một lần (key -> giá trị chuỗi), kiểm tra đúng kiểu dữ liệu và xóa cache cấu hình.
        /// </summary>
        Task UpdateValuesAsync(IDictionary<string, string?> values);
    }
}
