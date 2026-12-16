using AirPlayServer;
using AirPlayServer.Services;
using Xunit;

namespace AirPlayServerTests;

public class DiagnosticsTests
{
    [Fact]
    public void MissingReadingsAreNotShownAsZero()
    {
        ApStats stats = new();

        Assert.Equal("--", Diagnostics.DisplayFps(stats));
        Assert.Equal("--", Diagnostics.Video(stats));
        Assert.Equal("--", Diagnostics.Transferred(stats));
        Assert.Equal("--", Diagnostics.Frames(stats));
        Assert.Equal("--", Diagnostics.Uptime(stats));
        Assert.Equal("--", Diagnostics.Renderer(stats));
        Assert.Equal("No audio", Diagnostics.SampleRate(stats));
    }

    [Fact]
    public void ReadingsAreFormatted()
    {
        ApStats stats = new()
        {
            DisplayFps = 59.94f, TargetFps = 60, VideoWidth = 1920, VideoHeight = 1080, TotalBytes = 3UL << 30,
            TotalFrames = 100, DroppedFrames = 2, ConnectionSeconds = 3725, AudioStreamRate = 44100, AudioDeviceRate = 48000,
        };

        Assert.Equal("59.9 / 60", Diagnostics.DisplayFps(stats));
        Assert.Equal("1920 × 1080 | 16:9", Diagnostics.Video(stats));
        Assert.Equal("3.00 GB", Diagnostics.Transferred(stats));
        Assert.Equal("100 | 2 dropped", Diagnostics.Frames(stats));
        Assert.Equal("1h 02m 05s", Diagnostics.Uptime(stats));
        Assert.Equal("44100 Hz, resampled to 48000 Hz", Diagnostics.SampleRate(stats));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(-2)]
    public void ACurveStartsAtTheOldestSampleAndStaysInTheBox(int oldest)
    {
        Assert.Equal("0,50 50,0 100,100", Diagnostics.Curve([float.NaN, 5, 99], oldest, 10));
    }
}
