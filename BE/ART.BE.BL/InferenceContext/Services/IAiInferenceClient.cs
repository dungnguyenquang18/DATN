namespace ART.BE.BL.InferenceContext.Services
{
    /// <summary>Một chuỗi đầu vào gửi tới dịch vụ suy luận (AI server)</summary>
    public record AiForwardItem(IReadOnlyList<int> InputIds, IReadOnlyList<int> DeviceIds);

    /// <summary>Gọi dịch vụ suy luận. Các phần tử trong một lần gọi phải cùng độ dài (server không nhận mặt nạ đệm).</summary>
    public interface IAiInferenceClient
    {
        /// <summary>Trả về logits của từng phần tử, theo đúng thứ tự đầu vào</summary>
        Task<IReadOnlyList<double[]>> ForwardAsync(IReadOnlyList<AiForwardItem> items, CancellationToken ct);
    }
}
