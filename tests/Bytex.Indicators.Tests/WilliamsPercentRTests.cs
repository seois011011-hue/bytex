using Bytex.Core.Indicators;
using Bytex.Indicators.Tests.Support;

namespace Bytex.Indicators.Tests;

// Williams %R = -100 * (highestHigh - close) / (highestHigh - lowestLow) over the last `period` bars (current bar included).
// A zero range (highestHigh == lowestLow) reports the -50 midpoint.
public class WilliamsPercentRTests
{
    [Fact]
    public void Values_match_the_hand_computed_issue_example()
    {
        WilliamsPercentR willr = new(3);

        willr.Update(Make.Bar(high: 10m, low: 8m, close: 9m));
        Assert.True(willr.HasInputs);
        Assert.False(willr.IsInitialized);

        willr.Update(Make.Bar(high: 12m, low: 9m, close: 10m));
        Assert.False(willr.IsInitialized);

        willr.Update(Make.Bar(high: 11m, low: 8m, close: 9m));
        Assert.True(willr.IsInitialized);
        Check.Close(-75m, willr.Value);
    }

    [Fact]
    public void Close_at_the_window_extremes_maps_to_zero_and_minus_hundred()
    {
        WilliamsPercentR atHigh = new(3);
        atHigh.Update(10m, 8m, 9m);
        atHigh.Update(12m, 9m, 10m);
        atHigh.Update(11m, 8m, 12m);
        Assert.Equal(0m, atHigh.Value);

        WilliamsPercentR atLow = new(3);
        atLow.Update(10m, 8m, 9m);
        atLow.Update(12m, 9m, 10m);
        atLow.Update(11m, 8m, 8m);
        Assert.Equal(-100m, atLow.Value);
    }

    [Fact]
    public void Flat_window_reports_minus_fifty()
    {
        WilliamsPercentR willr = new(3);
        willr.UpdateRaw(42m);
        willr.UpdateRaw(42m);
        willr.UpdateRaw(42m);

        Assert.True(willr.IsInitialized);
        Assert.Equal(-50m, willr.Value);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(14)]
    public void Initialized_values_match_an_independent_reference(int period)
    {
        WilliamsPercentR willr = new(period);

        for (int i = 0; i < Series.Bars.Length; i++)
        {
            willr.Update(Make.Bar(Series.Bars[i]));
            if (i < period - 1)
            {
                Assert.False(willr.IsInitialized);
                continue;
            }

            Assert.True(willr.IsInitialized);
            decimal hh = decimal.MinValue;
            decimal ll = decimal.MaxValue;
            for (int j = i - period + 1; j <= i; j++)
            {
                hh = Math.Max(hh, Series.Bars[j].High);
                ll = Math.Min(ll, Series.Bars[j].Low);
            }

            decimal expected = hh == ll ? -50m : -100m * (hh - Series.Bars[i].Close) / (hh - ll);
            Check.Close(expected, willr.Value, because: $"WILLR({period}), index {i}");
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void A_period_below_one_is_rejected(int period)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new WilliamsPercentR(period));
    }

    [Fact]
    public void Reset_forgets_old_extremes_and_period_one_initializes_immediately()
    {
        WilliamsPercentR willr = new(3);
        willr.Update(Make.Bar(high: 1000m, low: 1m, close: 500m));
        willr.Update(Make.Bar(high: 1000m, low: 1m, close: 500m));

        willr.Reset();

        Assert.False(willr.HasInputs);
        Assert.False(willr.IsInitialized);
        Assert.Equal(0m, willr.Value);

        willr.Update(Make.Bar(high: 20m, low: 10m, close: 20m));
        Assert.Equal(0m, willr.Value);
        Assert.False(willr.IsInitialized);

        WilliamsPercentR p1 = new(1);
        p1.Update(12m, 8m, 9m);
        Assert.True(p1.IsInitialized);
        Assert.Equal(-75m, p1.Value);

        BuiltinIndicatorFactory factory = new();
        IIndicator created = factory.Create("WILLR", new Dictionary<string, string> { ["period"] = "3" });
        Assert.IsType<WilliamsPercentR>(created);
        Assert.Equal("WILLR(3)", created.Name);
    }
}
