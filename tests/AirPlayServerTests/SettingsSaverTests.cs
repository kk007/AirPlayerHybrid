using AirPlayServer.Services;
using Xunit;

namespace AirPlayServerTests;

public class SettingsSaverTests
{
    [Fact]
    public void AFailureIsReportedUntilASaveSucceeds()
    {
        string result = "Disk full";
        int changes = 0;
        SettingsSaver saver = new(() => result);
        saver.Changed += () => changes++;

        Assert.False(saver.SaveNow());
        Assert.False(saver.SaveNow());
        Assert.Equal("Disk full", saver.Error);
        Assert.Equal(1, changes);

        result = "";
        Assert.True(saver.SaveNow());
        Assert.Equal("", saver.Error);
        Assert.Equal(2, changes);
    }
}
