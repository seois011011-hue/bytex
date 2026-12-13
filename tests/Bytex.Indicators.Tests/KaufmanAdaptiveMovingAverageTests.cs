using System.Globalization;
using Bytex.Core.Model;
using Bytex.Indicators.Tests.Support;

namespace Bytex.Indicators.Tests;

public class KaufmanAdaptiveMovingAverageTests
{
    [Fact]
    public void Matches_hand_calculated_trending_step_and_seed()
    {
        KaufmanAdaptiveMovingAverage kama = new(period: 2, fastPeriod: 2, slowPeriod: 3);

        kama.UpdateRaw(10m);
        Assert.True(kama.HasInputs);
        Assert.False(kama.IsInitialized);

        // First initialized bar equals SMA(2) = (10 + 10) / 2 = 10.
        kama.UpdateRaw(10m);
        Assert.True(kama.IsInitialized);
        Check.Close(10m, kama.Value);

        // Bar 3: net=|14-10|=4, volatility=|10-10|+|14-10|=4, ER=1, SC=(2/3)^2=4/9.
        kama.UpdateRaw(14m);
        decimal expected = 10m + 16m / 9m;
        Assert.True(Math.Abs(kama.Value - expected) < 1e-24m, $"Expected {expected} but got {kama.Value}");
    }

    [Fact]
    public void Matches_hand_calculated_choppy_reversal_with_zero_efficiency_ratio()
    {
        KaufmanAdaptiveMovingAverage kama = new(period: 2, fastPeriod: 2, slowPeriod: 3);

        kama.UpdateRaw(10m);
        kama.UpdateRaw(12m);
        Check.Close(11m, kama.Value);

        // Bar 3: net=|10-10|=0, volatility=|12-10|+|10-12|=4, ER=0, SC=(1/2)^2=0.25.
        kama.UpdateRaw(10m);
        Check.Close(10.75m, kama.Value);
    }

    [Fact]
    public void Zero_volatility_series_holds_constant_price_without_dividing_by_zero()
    {
        KaufmanAdaptiveMovingAverage kama = new(period: 3, fastPeriod: 2, slowPeriod: 30);

        for (int i = 0; i < 10; i++)
        {
            kama.UpdateRaw(42.5m);
        }

        Assert.True(kama.IsInitialized);
        Check.Close(42.5m, kama.Value);
    }

    [Theory]
    [InlineData(0, 2, 30)]
    [InlineData(-1, 2, 30)]
    [InlineData(10, 0, 30)]
    [InlineData(10, -2, 30)]
    [InlineData(10, 2, 0)]
    [InlineData(10, 2, -5)]
    public void Rejects_non_positive_periods(int period, int fastPeriod, int slowPeriod)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new KaufmanAdaptiveMovingAverage(period, fastPeriod, slowPeriod));
    }

    [Fact]
    public void Reset_reproduces_identical_sequence_and_clears_state()
    {
        KaufmanAdaptiveMovingAverage kama = new(period: 3, fastPeriod: 2, slowPeriod: 10);
        decimal[] inputs = [100m, 102m, 101m, 105m, 108m, 106m, 110m];

        List<decimal> firstPass = [];
        foreach (decimal price in inputs)
        {
            kama.UpdateRaw(price);
            firstPass.Add(kama.Value);
        }

        kama.Reset();
        Assert.False(kama.HasInputs);
        Assert.False(kama.IsInitialized);
        Assert.Equal(0, kama.Count);
        Assert.Equal(0m, kama.Value);

        List<decimal> secondPass = [];
        foreach (decimal price in inputs)
        {
            kama.UpdateRaw(price);
            secondPass.Add(kama.Value);
        }

        Assert.Equal(firstPass, secondPass);
    }

    [Fact]
    public void Factory_builds_kama_with_explicit_parameters_and_defaults()
    {
        BuiltinIndicatorFactory factory = new();

        KaufmanAdaptiveMovingAverage defaults = Assert.IsType<KaufmanAdaptiveMovingAverage>(
            factory.Create("KAMA", new Dictionary<string, string>()));
        Assert.Equal(KaufmanAdaptiveMovingAverage.DefaultLookback, defaults.Period);
        Assert.Equal(KaufmanAdaptiveMovingAverage.DefaultFastPeriod, defaults.FastPeriod);
        Assert.Equal(KaufmanAdaptiveMovingAverage.DefaultSlowPeriod, defaults.SlowPeriod);
        Assert.Equal(PriceType.Last, defaults.PriceType);

        KaufmanAdaptiveMovingAverage custom = Assert.IsType<KaufmanAdaptiveMovingAverage>(
            factory.Create("kama", new Dictionary<string, string>
            {
                ["period"] = "6",
                ["fast"] = "3",
                ["slow"] = "18",
                ["priceType"] = "mid",
            }));
        Assert.Equal(6, custom.Period);
        Assert.Equal(3, custom.FastPeriod);
        Assert.Equal(18, custom.SlowPeriod);
        Assert.Equal(PriceType.Mid, custom.PriceType);
    }

    [Fact]
    public void Works_under_comma_decimal_culture()
    {
        CultureInfo commaCulture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        commaCulture.NumberFormat.NumberDecimalSeparator = ",";

        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = commaCulture;
            BuiltinIndicatorFactory factory = new();
            KaufmanAdaptiveMovingAverage kama = Assert.IsType<KaufmanAdaptiveMovingAverage>(
                factory.Create("KAMA", new Dictionary<string, string>
                {
                    ["period"] = "2",
                    ["fast"] = "2",
                    ["slow"] = "3",
                }));
            kama.UpdateRaw(10m);
            kama.UpdateRaw(12m);
            kama.UpdateRaw(10m);
            Check.Close(10.75m, kama.Value);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
