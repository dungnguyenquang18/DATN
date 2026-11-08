namespace ART.BE.Shared.DTOs
{
    /// <summary>
    /// Lớp wrapper cho phản hồi từ API
    /// </summary>
    public class ApiResponseDto
    {
        public bool IsSuccess { get; set; }
        public object? Data { get; set; }

        public static ApiResponseDto Success(object? data = null)
        {
            return new ApiResponseDto
            {
                IsSuccess = true,
                Data = data,
            };
        }

        public static ApiResponseDto Failure(ErrorResultDto error)
        {
            return new ApiResponseDto
            {
                IsSuccess = false,
                Data = error,
            };
        }
    }
}
