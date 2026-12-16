using System;
using AirPlayServer;
using AirPlayServer.Services;
using Xunit;

namespace AirPlayServerTests;

public class CaptureProtectionTests
{
    private readonly FakeEngine engine = new();
    private readonly ReceiverService receiver;
    private readonly CaptureProtection capture;
    private bool excluded;
    private bool refuse;

    public CaptureProtectionTests()
    {
        receiver = new ReceiverService(engine, new Settings(), "Test PC", TimeProvider.System);
        capture = new CaptureProtection(receiver, engine, hide =>
        {
            if (refuse)
            {
                return false;
            }
            excluded = hide;
            return true;
        });
    }

    [Fact]
    public void PrivacyHidesTheWindowAndTheCleanFeed()
    {
        Connect();
        capture.SetPrivacy(true);
        Assert.True(capture.Privacy);
        Assert.True(excluded);
        Assert.True(engine.CapturePrivacy);

        capture.SetPrivacy(false);
        Assert.False(excluded);
        Assert.False(engine.CapturePrivacy);
    }

    [Fact]
    public void PrivacyNeedsASession()
    {
        capture.SetPrivacy(true);

        Assert.False(capture.Privacy);
        Assert.False(excluded);
    }

    [Fact]
    public void PrivacyEndsWithTheSession()
    {
        Connect();
        capture.SetPrivacy(true);

        receiver.OnConnectionChanged(false, "iPhone");

        Assert.False(capture.Privacy);
        Assert.False(excluded);
        Assert.False(engine.CapturePrivacy);
    }

    [Fact]
    public void PrivacyIsNotClaimedWhenWindowsRefuses()
    {
        Connect();
        refuse = true;

        capture.SetPrivacy(true);

        Assert.False(capture.Privacy);
        Assert.True(capture.Failed);
        Assert.False(engine.CapturePrivacy);

        refuse = false;
        capture.SetPrivacy(true);
        Assert.True(capture.Privacy);
        Assert.False(capture.Failed);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void ScreenCastHidesTheInterfaceOnlyWhenAskedTo(bool screenCast, bool hideInterface, bool expected)
    {
        receiver.SetScreenCast(screenCast, hideInterface, true);

        Assert.Equal(expected, excluded);
        Assert.False(capture.Privacy);
    }

    [Fact]
    public void TheWindowStaysHiddenWhileEitherWantsIt()
    {
        Connect();
        receiver.SetScreenCast(true, true, true);
        capture.SetPrivacy(true);

        capture.SetPrivacy(false);
        Assert.True(excluded);

        capture.SetPrivacy(true);
        receiver.SetScreenCast(false, true, true);
        Assert.True(excluded);

        capture.SetPrivacy(false);
        Assert.False(excluded);
    }

    private void Connect() => receiver.OnConnectionChanged(true, "iPhone");
}
