using ART.BE.BL.InferenceContext.Services;
using ART.BE.IL.Inference;

namespace ART.BE.Tests;

/// <summary>NFR03: đối chiếu trọng số AI server đã nạp với bản ghi phiên bản đang kích hoạt</summary>
public class ModelMatchTests
{
    private static List<string> Check(string artPath, int? concepts, AiServerInfo info, List<string>? warn = null)
        => InferenceService.FindModelMismatches("art-ensemble-v2.5", artPath, concepts, info, warn ?? []);

    [Fact]
    public void Khop_TenTepVaTuDien_KhongLoi()
        => Assert.Empty(Check("/models/art/weights_v2.5.pt", 8120, new(true, "weights_v2.5.pt", 8120)));

    [Fact]
    public void DuongDanWindows_VaKhacHoaThuong_VanKhop()
        => Assert.Empty(Check(@"C:\models\art\Weights_V2.5.PT", 8120, new(true, "weights_v2.5.pt", 8120)));

    [Fact]
    public void KhacTepTrongSo_BaoLoi()
    {
        var errors = Check("/models/art/weights_v2.5.pt", 8120, new(true, "best_model.pt", 8120));
        Assert.Single(errors);
        Assert.Contains("best_model.pt", errors[0]);
    }

    [Fact]
    public void KhacKichThuocTuDien_KhongChan_ChiGhiNhatKy()
    {
        var warn = new List<string>();
        Assert.Empty(Check("/models/art/weights_v2.5.pt", 8120, new(true, "weights_v2.5.pt", 5000), warn));
        Assert.Contains("5000", Assert.Single(warn));
    }

    [Theory]
    [InlineData(8120, 325, 325)]
    [InlineData(325, 8120, 325)]
    [InlineData(8120, null, 8120)]
    [InlineData(null, 325, 325)]
    [InlineData(null, null, 0)]
    public void GioiHanMa_LayTuDienNhoHon(int? dictionary, int? served, int expected)
        => Assert.Equal(expected, InferenceService.ConceptLimit(dictionary, served));

    [Fact]
    public void AiServerCu_KhongBaoThongTin_ChiCanhBao()
    {
        var warn = new List<string>();
        Assert.Empty(Check("/models/art/weights_v2.5.pt", 8120, new(true, null, null), warn));
        Assert.Equal(2, warn.Count);
    }
}
