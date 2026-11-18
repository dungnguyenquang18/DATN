using System.Security.Cryptography;
using System.Text;
using ART.BE.BL.DeviceContext.DTOs;
using ART.BE.BL.DeviceContext.Entities;
using ART.BE.BL.DeviceContext.Services;
using ART.BE.DL;
using ART.BE.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ART.BE.IL.Devices
{
    public class DeviceApiKeyService(AppDbContext db) : IDeviceApiKeyService
    {
        private const string KeyPrefix = "art_";

        public static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))).ToLowerInvariant();

        public async Task<DeviceApiKeyCreatedDto> CreateAsync(Guid deviceId, DeviceApiKeyCreateRequest request, string? createdBy)
        {
            var device = await db.Set<Device>().FirstOrDefaultAsync(d => d.GuidId == deviceId)
                ?? throw CustomException.NotFound($"Không tìm thấy thiết bị với ID = {deviceId}");
            if (request.ExpiresInDays is <= 0) throw CustomException.BadRequest("Số ngày hiệu lực phải lớn hơn 0");

            var key = KeyPrefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            var now = DateTime.UtcNow;
            var entity = new DeviceApiKey
            {
                GuidId = Guid.NewGuid(),
                DeviceId = device.Id,
                Name = string.IsNullOrWhiteSpace(request.Name) ? $"key-{now:yyyyMMddHHmm}" : request.Name.Trim(),
                KeyHash = Hash(key),
                Prefix = key[..12],
                ExpiresAtUtc = request.ExpiresInDays is { } d ? now.AddDays(d) : null,
                CreatedAt = now, LastModifiedAt = now,
                CreatedBy = createdBy ?? "system", LastModifiedBy = createdBy ?? "system",
            };
            db.Set<DeviceApiKey>().Add(entity);
            await db.SaveChangesAsync();

            var dto = ToDto<DeviceApiKeyCreatedDto>(entity);
            dto.Key = key;
            return dto;
        }

        public async Task<List<DeviceApiKeyDto>> ListAsync(Guid deviceId)
        {
            var keys = await db.Set<DeviceApiKey>().AsNoTracking()
                .Where(k => k.Device.GuidId == deviceId)
                .OrderByDescending(k => k.CreatedAt).ToListAsync();
            return keys.Select(ToDto<DeviceApiKeyDto>).ToList();
        }

        public async Task RevokeAsync(Guid deviceId, Guid keyId)
        {
            var key = await db.Set<DeviceApiKey>().FirstOrDefaultAsync(k => k.GuidId == keyId && k.Device.GuidId == deviceId)
                ?? throw CustomException.NotFound("Không tìm thấy khóa API");
            if (key.RevokedAtUtc != null) return;
            key.RevokedAtUtc = DateTime.UtcNow;
            key.LastModifiedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        public async Task<AuthenticatedDevice?> AuthenticateAsync(string? key)
        {
            if (string.IsNullOrWhiteSpace(key) || key.Length > 128 || !key.StartsWith(KeyPrefix, StringComparison.Ordinal)) return null;

            var hash = Hash(key);
            var now = DateTime.UtcNow;
            var row = await db.Set<DeviceApiKey>()
                .Where(k => k.KeyHash == hash && k.RevokedAtUtc == null && (k.ExpiresAtUtc == null || k.ExpiresAtUtc > now))
                .Select(k => new { Key = k, k.Device.Id, k.Device.GuidId, k.Device.Ip, k.Device.IsMonitored })
                .FirstOrDefaultAsync();
            if (row == null) return null;

            if (row.Key.LastUsedAtUtc == null || now - row.Key.LastUsedAtUtc > TimeSpan.FromMinutes(1))
            {
                row.Key.LastUsedAtUtc = now;
                await db.SaveChangesAsync();
            }
            return new AuthenticatedDevice(row.Id, row.GuidId, row.Ip, row.IsMonitored);
        }

        private static T ToDto<T>(DeviceApiKey k) where T : DeviceApiKeyDto, new()
        {
            var now = DateTime.UtcNow;
            return new T
            {
                Id = k.GuidId, Name = k.Name, Prefix = k.Prefix, CreatedAt = k.CreatedAt,
                ExpiresAtUtc = k.ExpiresAtUtc, RevokedAtUtc = k.RevokedAtUtc, LastUsedAtUtc = k.LastUsedAtUtc,
                IsActive = k.RevokedAtUtc == null && (k.ExpiresAtUtc == null || k.ExpiresAtUtc > now),
            };
        }
    }
}
