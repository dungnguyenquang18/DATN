namespace ART.BE.Shared.DTOs
{
    /// <summary>
    /// Lớp wrapper thông tin lỗi trả về khi xảy ra ngoại lệ
    /// </summary>
    public class ErrorResultDto
    {
        public string DevMsg { get; set; }
        public string UserMsg { get; set; }
        public object? MoreInfo { get; set; }
        public string TraceId { get; set; }
        public string ErrorCode { get; set; }
    }
}
