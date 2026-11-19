using ART.BE.IL.Inference;

namespace ART.BE.Tests;

public class PsiCalculatorTests
{
    [Fact]
    public void Compute_WithoutReference_IsNull()
    {
        Assert.Null(PsiCalculator.Compute(new Dictionary<int, long> { [1] = 5 }, null));
        Assert.Null(PsiCalculator.Compute(new Dictionary<int, long> { [1] = 5 }, new Dictionary<int, double>()));
    }

    [Fact]
    public void Compute_EmptyCurrent_IsNull()
    {
        Assert.Null(PsiCalculator.Compute(new Dictionary<int, long>(), new Dictionary<int, double> { [1] = 5 }));
    }

    [Fact]
    public void Compute_SameDistribution_IsZero()
    {
        var cur = new Dictionary<int, long> { [1] = 50, [2] = 30, [3] = 20 };
        var reference = new Dictionary<int, double> { [1] = 500, [2] = 300, [3] = 200 }; // cùng tỉ lệ, khác quy mô
        Assert.Equal(0.0, PsiCalculator.Compute(cur, reference)!.Value, 9);
    }

    [Fact]
    public void Compute_KnownValue()
    {
        // a = (0.5, 0.5), e = (0.8, 0.2): PSI = (0.5-0.8)ln(0.5/0.8) + (0.5-0.2)ln(0.5/0.2)
        var expected = (0.5 - 0.8) * Math.Log(0.5 / 0.8) + (0.5 - 0.2) * Math.Log(0.5 / 0.2);
        var cur = new Dictionary<int, long> { [1] = 50, [2] = 50 };
        var reference = new Dictionary<int, double> { [1] = 80, [2] = 20 };
        Assert.Equal(expected, PsiCalculator.Compute(cur, reference)!.Value, 9);
    }

    [Fact]
    public void Compute_NewConceptNotInReference_RaisesPsi()
    {
        var reference = new Dictionary<int, double> { [1] = 100 };
        var stable = PsiCalculator.Compute(new Dictionary<int, long> { [1] = 100 }, reference)!.Value;
        var drifted = PsiCalculator.Compute(new Dictionary<int, long> { [1] = 50, [9] = 50 }, reference)!.Value;
        Assert.True(drifted > 0.25 && drifted > stable);
    }

    [Fact]
    public void LoadReference_MissingFile_IsNull()
    {
        Assert.Null(PsiCalculator.LoadReference(null));
        Assert.Null(PsiCalculator.LoadReference(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json")));
    }

    [Fact]
    public void LoadReference_ParsesConceptCounts()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(path, "{\"1\": 10, \"7\": 5.5, \"x\": 3}");
            var map = PsiCalculator.LoadReference(path)!;
            Assert.Equal(2, map.Count);
            Assert.Equal(5.5, map[7]);
        }
        finally { File.Delete(path); }
    }
}
