using ART.BE.BL.Base;
using ART.BE.BL.ModelContext.DTOs;
using ART.BE.BL.ModelContext.Entities;
using ART.BE.BL.ModelContext.Requests;
using ART.BE.Shared.Exceptions;
using Microsoft.Extensions.Logging;

namespace ART.BE.BL.ModelContext.Services.Impl
{
    public class LogDictionaryService(ILoggerFactory loggerFactory, IUnitOfWork unitOfWork) : BaseService(loggerFactory), ILogDictionaryService
    {
        public const int MaxTemplates = 100_000;

        /// <summary>Mã 0-4 dành cho token đặc biệt nên từ điển phải có nhiều hơn 5 mục</summary>
        private const int SpecialTokens = 5;

        public Task<List<LogDictionaryDto>> GetAllAsync()
            => unitOfWork.Repository<LogDictionary>().GetAllAsync(
                d => true, d => new LogDictionaryDto(d.Version, d.ConceptCount, d.CreatedAt), orderBy: d => d.Id, asc: false);

        public async Task<LogDictionaryDto> CreateAsync(LogDictionaryCreateRequest request)
        {
            var version = request.Version?.Trim() ?? string.Empty;
            var templates = request.Templates ?? [];
            if (version.Length == 0) throw CustomException.BadRequest("Phiên bản từ điển không được để trống");
            if (templates.Count <= SpecialTokens || templates.Count > MaxTemplates)
                throw CustomException.BadRequest($"Từ điển phải có từ {SpecialTokens + 1} đến {MaxTemplates} mẫu log");
            if (templates.Any(t => t == null)) throw CustomException.BadRequest("Từ điển có mẫu log bị thiếu nội dung");
            if (await unitOfWork.Repository<LogDictionary>().ExistsAsync(d => d.Version == version))
                throw CustomException.BadRequest($"Phiên bản từ điển '{version}' đã tồn tại và không sửa được. Hãy dùng tên phiên bản mới");

            var now = DateTime.UtcNow;
            var dictionary = new LogDictionary
            {
                Version = version,
                ConceptCount = templates.Count,
                CreatedAt = now,
                // Postgres không lưu được ký tự NUL trong chuỗi
                Templates = templates.Select((t, i) => new LogTemplate { GuidId = Guid.NewGuid(), ConceptId = i, Content = t.Replace("\0", "") }).ToList()
            };
            unitOfWork.Repository<LogDictionary>().Add(dictionary);
            await unitOfWork.SaveChangesAsync();
            _logger.LogInformation("Đã nhập từ điển {Version} gồm {Count} mẫu log", version, templates.Count);
            return new LogDictionaryDto(version, templates.Count, dictionary.CreatedAt);
        }
    }
}
