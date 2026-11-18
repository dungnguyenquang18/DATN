namespace ART.BE.BL.InferenceContext.Services
{
    /// <summary>
    /// Giả lập thiết bị gửi log: mỗi lần gọi ghi một cửa sổ log mới (thời điểm hiện tại) cho từng thiết bị,
    /// lấy nội dung lặp vòng từ dữ liệu lịch sử đã nạp. Dùng cho demo, không dùng ở môi trường thật.
    /// </summary>
    public interface IDemoReplayService
    {
        /// <param name="nowUtc">null: dùng giờ hiện tại, làm tròn xuống bội số 5 phút</param>
        /// <param name="sourceBeforeUtc">Chỉ coi cửa sổ có WindowEndUtc nhỏ hơn mốc này là dữ liệu nguồn (mặc định 2026-01-01)</param>
        /// <returns>Số cửa sổ đã ghi và thời điểm kết thúc cửa sổ mới</returns>
        Task<(int Inserted, DateTime WindowEndUtc)> ReplayOnceAsync(DateTime? nowUtc, DateTime? sourceBeforeUtc, Action<string>? log, CancellationToken ct);
    }
}
