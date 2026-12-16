using AirPlayServer;
using AirPlayServer.Services;
using Xunit;

namespace AirPlayServerTests;

public class NavigationTests
{
    private readonly ReceiverService receiver = new(new FakeEngine(), new Settings(), "Test PC", new FakeClock());
    private readonly Navigation navigation;

    public NavigationTests() => navigation = new Navigation(receiver);

    [Fact]
    public void DiagnosticsNeedASessionAndEndWithIt()
    {
        navigation.ShowDiagnostics(true);
        Assert.False(navigation.DiagnosticsOpen);

        receiver.OnConnectionChanged(true, "iPhone");
        navigation.ShowDiagnostics(true);
        Assert.True(navigation.DiagnosticsOpen);

        receiver.OnConnectionChanged(false, "iPhone");
        Assert.False(navigation.DiagnosticsOpen);
    }

    [Fact]
    public void SettingsStayOpenUntilThereIsVideo()
    {
        navigation.ShowSettings(true);
        receiver.OnConnectionChanged(true, "iPhone");
        Assert.True(navigation.SettingsOpen);

        receiver.OnVideoSizeChanged(1170, 2532);
        Assert.False(navigation.SettingsOpen);

        navigation.ShowSettings(true);
        Assert.False(navigation.SettingsOpen);
    }
}
