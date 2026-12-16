using AirPlayServer;
using AirPlayServer.Services;
using Xunit;

namespace AirPlayServerTests;

public class SettingsEditorTests
{
    private readonly FakeEngine engine = new();
    private readonly Settings settings = new();
    private readonly ReceiverService receiver;
    private readonly SettingsEditor editor;

    public SettingsEditorTests()
    {
        receiver = new ReceiverService(engine, settings, "Test PC", new FakeClock());
        editor = new SettingsEditor(settings, receiver, "Test PC", IsValid);
    }

    [Fact]
    public void AGoodNameAppliesAtOnce()
    {
        Assert.Equal("", editor.SetName("Living room"));

        Assert.Equal("Living room", settings.DeviceName);
        Assert.Equal("Living room", receiver.ReceiverName);
        Assert.Equal(1, engine.SettingsApplied);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AnEmptyNameMeansThePcName(string text)
    {
        editor.SetName("Living room");

        Assert.Equal("", editor.SetName(text));

        Assert.Equal("", settings.DeviceName);
        Assert.Equal("Test PC", receiver.ReceiverName);
    }

    [Theory]
    [InlineData("bad name", "Not supported")]
    [InlineData("éééééééééééééééééééééééééé", "Too long")]
    public void AnUnusableNameKeepsTheCurrentOne(string text, string problem)
    {
        editor.SetName("Living room");

        Assert.StartsWith(problem, editor.SetName(text));

        Assert.Equal("Living room", settings.DeviceName);
        Assert.Equal("Living room", receiver.ReceiverName);
        Assert.Equal(1, engine.SettingsApplied);
    }

    [Fact]
    public void AnUnusablePcNameIsReplaced()
    {
        SettingsEditor other = new(settings, receiver, "bad name", IsValid);

        Assert.Equal(Settings.FallbackReceiverName, other.DefaultName);
        Assert.False(other.DefaultIsHostName);
    }

    [Fact]
    public void AValidSizeApplies()
    {
        Assert.True(editor.SetCustomSize("2560", "1440"));

        Assert.Equal((2560, 1440), (settings.CustomWidth, settings.CustomHeight));
        Assert.Equal(1, engine.SettingsApplied);
        Assert.True(editor.SetCustomSize("2560", "1440"));
        Assert.Equal(1, engine.SettingsApplied);
    }

    [Theory]
    [InlineData("2561", "1440")]
    [InlineData("638", "1440")]
    [InlineData("2560", "4322")]
    [InlineData("2560", "")]
    [InlineData("-640", "1440")]
    [InlineData("25 0", "1440")]
    public void AnInvalidSizeChangesNothing(string width, string height)
    {
        Assert.False(editor.SetCustomSize(width, height));

        Assert.Equal((1920, 1080), (settings.CustomWidth, settings.CustomHeight));
        Assert.Equal(0, engine.SettingsApplied);
    }

    private static bool IsValid(string name) => name != "bad name";
}
