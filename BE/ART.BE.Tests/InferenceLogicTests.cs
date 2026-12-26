using ART.BE.BL.InferenceContext.Entities;
using ART.BE.BL.InferenceContext.Enums;
using ART.BE.BL.InferenceContext.Requests;
using ART.BE.BL.InferenceContext.Services.Impl;
using ART.BE.IL.Inference;
using ART.BE.Shared.Exceptions;
using Microsoft.Extensions.Logging.Abstractions;

namespace ART.BE.Tests;

public class InferenceLogicTests
{
    [Fact]
    public void SoftmaxPositive_EqualLogits_IsHalf()
    {
        Assert.Equal(0.5, InferenceService.SoftmaxPositive([1.0, 1.0]), 6);
    }

    [Fact]
    public void SoftmaxPositive_HigherSecondLogit_GivesHighProbability()
    {
        Assert.True(InferenceService.SoftmaxPositive([-2.0, 3.0]) > 0.99);
        Assert.True(InferenceService.SoftmaxPositive([13.98, -2.11]) < 0.001);
    }

    [Fact]
    public void SoftmaxPositive_LargeLogits_DoesNotOverflow()
    {
        var p = InferenceService.SoftmaxPositive([1000.0, 1010.0]);
        Assert.InRange(p, 0.99, 1.0);
        Assert.False(double.IsNaN(p));
    }

    [Fact]
    public void SoftmaxPositive_TooFewLogits_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => InferenceService.SoftmaxPositive([1.0]));
    }

    // Kiểm tra đầu vào được chặn trước khi chạm CSDL (UnitOfWork không được dùng)
    private static AlertPolicyService NewPolicyService() => new(NullLoggerFactory.Instance, null!);

    [Theory]
    [InlineData(AlertMode.Threshold, 0.0)]
    [InlineData(AlertMode.Threshold, -0.1)]
    [InlineData(AlertMode.Threshold, 1.5)]
    [InlineData(AlertMode.Threshold, double.NaN)]
    [InlineData(AlertMode.TopN, 5.0)]
    [InlineData(AlertMode.TopN, 0.5)]
    public async Task UpdateAsync_InvalidValue_ThrowsBadRequest(AlertMode mode, double value)
    {
        var svc = NewPolicyService();
        await Assert.ThrowsAsync<BadRequestException>(() =>
            svc.UpdateAsync(new AlertPolicyUpdateRequest { Mode = mode, Value = value }));
    }

    [Fact]
    public async Task UpdateAsync_UnknownMode_ThrowsBadRequest()
    {
        var svc = NewPolicyService();
        await Assert.ThrowsAsync<BadRequestException>(() =>
            svc.UpdateAsync(new AlertPolicyUpdateRequest { Mode = (AlertMode)99, Value = 1 }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task UpdateAsync_InvalidTopN_ThrowsBadRequest(int topN)
    {
        await Assert.ThrowsAsync<BadRequestException>(() =>
            NewPolicyService().UpdateAsync(new AlertPolicyUpdateRequest { Mode = AlertMode.Threshold, Value = 0.5, TopN = topN }));
    }

    [Theory]
    [InlineData("8", 8)]
    [InlineData("500", 500)]
    [InlineData(null, AlertPolicyService.DefaultTopN)]
    [InlineData("abc", AlertPolicyService.DefaultTopN)]
    [InlineData("0", AlertPolicyService.DefaultTopN)]
    public void ParseTopN_FallsBackWhenInvalid(string? value, int expected)
        => Assert.Equal(expected, AlertPolicyService.ParseTopN(value));

    [Fact]
    public void EffectiveThreshold_IgnoresLegacyTopNValue()
    {
        Assert.Equal(0.7, AlertPolicyService.EffectiveThreshold(new AlertPolicy { Mode = AlertMode.Threshold, Value = 0.7 }));
        Assert.Equal(AlertPolicyService.DefaultThreshold, AlertPolicyService.EffectiveThreshold(new AlertPolicy { Mode = AlertMode.TopN, Value = 5 }));
        Assert.Equal(AlertPolicyService.DefaultThreshold, AlertPolicyService.EffectiveThreshold(null));
    }
}
