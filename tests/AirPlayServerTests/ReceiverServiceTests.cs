using System;
using System.Collections.Generic;
using AirPlayServer;
using AirPlayServer.Services;
using Xunit;

namespace AirPlayServerTests;

public class ReceiverServiceTests
{
    private readonly FakeEngine engine = new();
    private readonly FakeClock clock = new();
    private readonly Settings settings = new() { LocalVolume = 80 };
    private readonly List<SessionChange> changes = [];
    private readonly ReceiverService receiver;

    public ReceiverServiceTests()
    {
        receiver = new ReceiverService(engine, settings, "Test PC", clock);
        receiver.SessionChanged += changes.Add;
    }

    [Fact]
    public void ConnectingStartsASessionWithoutVideo()
    {
        receiver.OnConnectionChanged(true, "iPhone");

        Assert.True(receiver.Connected);
        Assert.Equal("iPhone", receiver.SenderName);
        Assert.False(receiver.VideoShown);
        Assert.Equal([SessionChange.Started], changes);
    }

    [Fact]
    public void ARepeatedConnectionReportChangesNothingButTheName()
    {
        Connect();
        receiver.OnVideoSizeChanged(1170, 2532);
        changes.Clear();

        receiver.OnConnectionChanged(true, "Renamed");

        Assert.Equal("Renamed", receiver.SenderName);
        Assert.True(receiver.VideoShown);
        Assert.Empty(changes);
    }

    [Fact]
    public void TheFirstFrameShowsTheVideo()
    {
        Connect();

        receiver.OnVideoSizeChanged(1170, 2532);

        Assert.True(receiver.VideoShown);
        Assert.Equal((1170, 2532), receiver.ShownSize);
        Assert.Equal([SessionChange.Started, SessionChange.FirstFrame], changes);
    }

    [Fact]
    public void EverySessionHasItsOwnFirstFrame()
    {
        Connect();
        receiver.OnVideoSizeChanged(1170, 2532);
        receiver.OnConnectionChanged(false, "iPhone");
        Connect();
        changes.Clear();

        receiver.OnVideoSizeChanged(1170, 2532);

        Assert.Equal([SessionChange.FirstFrame], changes);
    }

    [Fact]
    public void VideoWithoutASessionIsIgnored()
    {
        receiver.OnVideoSizeChanged(1170, 2532);
        receiver.OnSenderPausedChanged(true);

        Assert.False(receiver.VideoReady);
        Assert.False(receiver.Paused);
        Assert.Empty(changes);
    }

    [Fact]
    public void PausingHidesTheVideoAndKeepsTheSession()
    {
        Connect();
        receiver.OnVideoSizeChanged(1170, 2532);
        changes.Clear();

        receiver.OnSenderPausedChanged(true);
        receiver.OnSenderPausedChanged(true);

        Assert.True(receiver.Connected);
        Assert.True(receiver.Paused);
        Assert.False(receiver.VideoShown);
        Assert.Equal([SessionChange.Paused], changes);
    }

    [Theory]
    [InlineData(1170, 2532, SessionChange.Resumed)]
    [InlineData(2532, 1170, SessionChange.Resized)]
    internal void OnlyTheFirstFrameAfterAPauseResumes(int width, int height, SessionChange expected)
    {
        Connect();
        receiver.OnVideoSizeChanged(1170, 2532);
        receiver.OnSenderPausedChanged(true);
        changes.Clear();

        receiver.OnSenderPausedChanged(false);
        Assert.True(receiver.Paused);
        Assert.Empty(changes);

        receiver.OnVideoSizeChanged(width, height);
        Assert.False(receiver.Paused);
        Assert.True(receiver.VideoShown);
        Assert.Equal([expected], changes);
    }

    [Fact]
    public void DisconnectingResetsTheSession()
    {
        Connect();
        receiver.OnVideoSizeChanged(1170, 2532);
        receiver.OnTrackInfoChanged("Song", "Artist", "Album");
        receiver.OnCoverArtChanged([1]);
        receiver.Rotate();

        receiver.OnConnectionChanged(false, "iPhone");

        Assert.False(receiver.VideoReady);
        Assert.Equal(0, receiver.Rotation);
        Assert.Equal("", receiver.TrackTitle);
        Assert.Null(receiver.CoverArt);
        Assert.Equal(SessionChange.Ended, changes[^1]);
    }

    [Fact]
    public void TheDisconnectNoticeGoesAwayByItself()
    {
        Assert.False(receiver.JustDisconnected);
        Connect();
        receiver.OnConnectionChanged(false, "iPhone");
        Assert.True(receiver.JustDisconnected);

        clock.Advance(ReceiverService.DisconnectNoticeTime);
        Assert.False(receiver.JustDisconnected);
    }

    [Fact]
    public void ReconnectingEndsTheDisconnectNotice()
    {
        Connect();
        receiver.OnConnectionChanged(false, "iPhone");
        Connect();

        Assert.False(receiver.JustDisconnected);
    }

    [Fact]
    public void TheStateIsUpToDateWhenAChangeIsRaised()
    {
        bool shown = false;
        receiver.SessionChanged += change => shown |= change == SessionChange.FirstFrame && receiver.VideoShown;
        Connect();
        receiver.OnVideoSizeChanged(1170, 2532);

        Assert.True(shown);
    }

    [Fact]
    public void DetailsSentJustAheadOfTheSessionAreKept()
    {
        receiver.OnTrackInfoChanged("Song", "Artist", "Album");
        receiver.OnCoverArtChanged([1]);
        clock.Advance(ReceiverService.EarlyDetailsWindow);

        Connect();

        Assert.Equal("Song", receiver.TrackTitle);
        Assert.NotNull(receiver.CoverArt);
    }

    [Fact]
    public void OlderDetailsDoNotBelongToTheSession()
    {
        receiver.OnTrackInfoChanged("Song", "Artist", "Album");
        receiver.OnCoverArtChanged([1]);
        clock.Advance(ReceiverService.EarlyDetailsWindow + TimeSpan.FromMilliseconds(1));

        Connect();

        Assert.Equal("", receiver.TrackTitle);
        Assert.Null(receiver.CoverArt);
    }

    [Fact]
    public void ANewTrackDropsThePreviousCover()
    {
        Connect();
        receiver.OnTrackInfoChanged("Song", "Artist", "Album");
        receiver.OnCoverArtChanged([1]);
        clock.Advance(TimeSpan.FromMinutes(3));

        receiver.OnTrackInfoChanged("Song", "Artist", "Album");
        Assert.NotNull(receiver.CoverArt);

        receiver.OnTrackInfoChanged("Next song", "Artist", "Album");
        Assert.Null(receiver.CoverArt);
    }

    [Fact]
    public void ACoverSentJustBeforeItsTrackIsKept()
    {
        Connect();
        receiver.OnTrackInfoChanged("Song", "Artist", "Album");
        clock.Advance(TimeSpan.FromMinutes(3));
        receiver.OnCoverArtChanged([2]);
        clock.Advance(TimeSpan.FromSeconds(1));

        receiver.OnTrackInfoChanged("Next song", "Artist", "Album");

        Assert.NotNull(receiver.CoverArt);
    }

    [Theory]
    [InlineData(80, ReceiverService.ConnectVolume)]
    [InlineData(10, 10)]
    public void SessionsStartQuietly(int saved, int expected)
    {
        settings.LocalVolume = saved;

        Assert.Equal(expected, new ReceiverService(engine, settings, "Test PC", clock).Volume);
    }

    [Fact]
    public void TheVolumeIsLoweredAgainWhenTheSessionEnds()
    {
        Connect();
        receiver.SetVolume(90);
        Assert.Equal(90, settings.LocalVolume);
        Assert.Equal(90, engine.Volume);

        receiver.OnConnectionChanged(false, "iPhone");

        Assert.Equal(90, settings.LocalVolume);
        Assert.Equal(ReceiverService.ConnectVolume, receiver.Volume);
        Assert.Equal(ReceiverService.ConnectVolume, engine.Volume);
    }

    [Fact]
    public void TheVolumeStaysInRange()
    {
        receiver.SetVolume(140);
        Assert.Equal(100, engine.Volume);
        receiver.SetVolume(-1);
        Assert.Equal(0, engine.Volume);
    }

    [Fact]
    public void RotatingSwapsTheShownSizeUntilTheViewIsReset()
    {
        Connect();
        receiver.OnVideoSizeChanged(1920, 1080);

        receiver.Rotate();
        Assert.Equal((1080, 1920), receiver.ShownSize);

        receiver.ResetView();
        Assert.Equal((1920, 1080), receiver.ShownSize);
    }

    [Fact]
    public void DisconnectOnlyReachesTheReceiverDuringASession()
    {
        receiver.Disconnect();
        Assert.Equal(0, engine.Disconnects);

        Connect();
        receiver.Disconnect();
        Assert.Equal(1, engine.Disconnects);
        // The session goes on until the receiver reports its end.
        Assert.True(receiver.Connected);
    }

    [Fact]
    public void ABlankSnapshotCountsAsStartingAtFirst()
    {
        receiver.Refresh();
        Assert.Equal(ReceiverStatus.Starting, receiver.Status);

        clock.Advance(ReceiverService.StartGrace);
        receiver.Refresh();
        Assert.Equal(ReceiverStatus.Failed, receiver.Status);
    }

    [Theory]
    [InlineData(Native.ServerRunning, Native.ServerErrorNone, ReceiverStatus.Ready)]
    [InlineData(Native.ServerStarting, Native.ServerErrorNone, ReceiverStatus.Starting)]
    [InlineData(Native.ServerOffline, Native.ServerErrorBonjour, ReceiverStatus.BonjourUnavailable)]
    [InlineData(Native.ServerOffline, Native.ServerErrorPortInUse, ReceiverStatus.PortInUse)]
    [InlineData(Native.ServerOffline, Native.ServerErrorOther, ReceiverStatus.Failed)]
    internal void TheStatusFollowsTheReceiver(int state, int error, ReceiverStatus expected)
    {
        engine.Stats = new ApStats { ServerState = state, ServerError = error };
        receiver.Refresh();

        Assert.Equal(expected, receiver.Status);
    }

    [Fact]
    public void AReceiverThatKeepsStartingIsWaitingForBonjour()
    {
        engine.Stats = new ApStats { ServerState = Native.ServerRunning };
        receiver.Refresh();
        clock.Advance(TimeSpan.FromHours(1));
        engine.Stats = new ApStats { ServerState = Native.ServerStarting };
        receiver.Refresh();
        Assert.Equal(ReceiverStatus.Starting, receiver.Status);

        clock.Advance(ReceiverService.StartGrace);
        receiver.Refresh();
        Assert.Equal(ReceiverStatus.BonjourUnavailable, receiver.Status);
    }

    [Fact]
    public void AudioWithoutVideoCountsAsAudioOnly()
    {
        engine.Stats = new ApStats { AudioStreamRate = 44100 };
        receiver.Refresh();
        Assert.False(receiver.PlayingAudioOnly);

        Connect();
        Assert.True(receiver.PlayingAudioOnly);

        receiver.OnVideoSizeChanged(1170, 2532);
        Assert.False(receiver.PlayingAudioOnly);
    }

    [Theory]
    [InlineData(RemoteCommand.PlayPause, "playpause")]
    [InlineData(RemoteCommand.Next, "nextitem")]
    [InlineData(RemoteCommand.Previous, "previtem")]
    [InlineData(RemoteCommand.VolumeUp, "volumeup")]
    [InlineData(RemoteCommand.VolumeDown, "volumedown")]
    internal void CommandsReachASenderThatTakesThem(RemoteCommand command, string expected)
    {
        Connect();
        engine.Stats = new ApStats { RemoteControl = 1 };
        receiver.Refresh();

        receiver.SendCommand(command);

        Assert.Equal([expected], engine.Commands);
    }

    [Fact]
    public void CommandsAreNotSentToASenderThatDoesNotTakeThem()
    {
        Connect();
        receiver.SendCommand(RemoteCommand.PlayPause);
        receiver.OnConnectionChanged(false, "iPhone");
        engine.Stats = new ApStats { RemoteControl = 1 };
        receiver.Refresh();
        receiver.SendCommand(RemoteCommand.PlayPause);

        Assert.Empty(engine.Commands);
    }

    [Fact]
    public void ChangedSettingsReachTheReceiver()
    {
        int raised = 0;
        receiver.SettingsChanged += () => raised++;

        receiver.SetQuality(2);
        receiver.SetScreenCast(true, false, true);

        Assert.Equal(2, settings.QualityPreset);
        Assert.True(settings.ScreenCastEnabled);
        Assert.False(settings.ScreenCastHideInterface);
        Assert.True(settings.ScreenCastCropToVideo);
        Assert.Equal(2, engine.SettingsApplied);
        Assert.Equal(2, raised);
    }

    [Fact]
    public void OnlyASessionEndedHereCountsAsSuch()
    {
        List<bool> endedHere = [];
        receiver.SessionChanged += change =>
        {
            if (change == SessionChange.Ended)
            {
                endedHere.Add(receiver.EndedHere);
            }
        };

        Connect();
        receiver.Disconnect();
        receiver.OnConnectionChanged(false, "iPhone");
        Connect();
        receiver.OnConnectionChanged(false, "iPhone");
        Connect();
        receiver.Disconnect();
        clock.Advance(ReceiverService.SessionEndGrace);
        receiver.OnConnectionChanged(false, "iPhone");

        Assert.Equal([true, false, false], endedHere);
    }

    [Fact]
    public void DroppedFramesAreOnlyReportedWhileTheyHappen()
    {
        Connect();
        Report(dropped: 0);
        Assert.False(receiver.DroppingFrames);

        Report(dropped: 3);
        Assert.True(receiver.DroppingFrames);

        clock.Advance(ReceiverService.RecentDropWindow);
        Report(dropped: 3);
        Assert.False(receiver.DroppingFrames);
    }

    [Fact]
    public void ANewSessionStartsWithoutDroppedFrames()
    {
        Connect();
        Report(dropped: 3);
        receiver.OnConnectionChanged(false, "iPhone");
        Connect();
        Report(dropped: 0);

        Assert.False(receiver.DroppingFrames);
    }

    [Fact]
    public void ACleanFeedThatStaysAwayIsReported()
    {
        Connect();
        receiver.OnVideoSizeChanged(1170, 2532);
        receiver.SetScreenCast(true, true, true);
        receiver.Refresh();
        Assert.False(receiver.CleanFeedMissing);

        clock.Advance(ReceiverService.CleanFeedGrace + TimeSpan.FromMilliseconds(1));
        receiver.Refresh();
        Assert.True(receiver.CleanFeedMissing);

        engine.Stats = new ApStats { CleanFeedReady = 1 };
        receiver.Refresh();
        Assert.False(receiver.CleanFeedMissing);
    }

    private void Report(ulong dropped)
    {
        engine.Stats = new ApStats { DroppedFrames = dropped };
        receiver.Refresh();
    }

    private void Connect() => receiver.OnConnectionChanged(true, "iPhone");
}
