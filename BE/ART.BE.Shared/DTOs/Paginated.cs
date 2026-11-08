namespace ART.BE.Shared.DTOs
{
    /// <summary>
    /// Wrapper cho dữ liệu phân trang
    /// </summary>
    public class Paginated<T>
    {
        public int TotalItems { get; set; }
        public int TotalPages => PageSize > 0 ? TotalItems / PageSize + (TotalItems % PageSize > 0 ? 1 : 0) : 0;
        public int PageIndex { get; set; }
        public int PageSize { get; set; }
        public IEnumerable<T> Items { get; set; } = [];
    }
}
