public class PerformanceOptionsTests
{
    // Test of de standaardgrenswaarde 300 milliseconden is.
    [Fact]
    public void DefaultThreshold_Is300Milliseconds()
    {
        Assert.Equal(300d, new PerformanceOptions().ThresholdMs);
    }

    // Test of alleen een verwerkingstijd boven de grenswaarde een notificatie nodig heeft.
    [Theory]
    [InlineData(300, 299, false)]
    [InlineData(300, 300, false)]
    [InlineData(300, 301, true)]
    [InlineData(500, 301, false)]
    [InlineData(100, 101, true)]
    public void IsThresholdExceeded_UsesConfiguredThreshold(
        double threshold, double duration, bool expected)
    {
        var options = new PerformanceOptions { ThresholdMs = threshold };

        Assert.Equal(expected, options.IsThresholdExceeded(duration));
    }
}
