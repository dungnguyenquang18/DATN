namespace ART.BE.BL.InferenceContext.Services
{
    /// <summary>Một chuỗi đầu vào gửi tới dịch vụ suy luận (AI server)</summary>
    public record AiForwardItem(IReadOnlyList<int> InputIds, IReadOnlyList<int> DeviceIds);

    /// <summary>Điểm ATE của một mã khái niệm trong một chuỗi: tổng trọng số chú ý các vị trí chứa mã đó, và số lần xuất hiện</summary>
    public record AiCauseToken(int ConceptId, int Count, double Ate);

    /// <summary>Gọi dịch vụ suy luận. Các phần tử trong một lần gọi phải cùng độ dài (server không nhận mặt nạ đệm).</summary>
    public interface IAiInferenceClient
    {
        /// <summary>Trả về logits của từng phần tử, theo đúng thứ tự đầu vào</summary>
        Task<IReadOnlyList<double[]>> ForwardAsync(IReadOnlyList<AiForwardItem> items, CancellationToken ct);

        /// <summary>Điểm ATE theo mã khái niệm (POST /rootcause), xếp giảm dần, loại token đặc biệt; mỗi phần tử đầu vào một danh sách</summary>
        Task<IReadOnlyList<IReadOnlyList<AiCauseToken>>> RootCauseAsync(IReadOnlyList<AiForwardItem> items, int topK, CancellationToken ct);
    }
}
