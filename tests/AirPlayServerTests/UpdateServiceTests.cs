using System;
using System.Threading;
using System.Threading.Tasks;
using AirPlayServer;
using AirPlayServer.Services;
using Xunit;

namespace AirPlayServerTests;

public class UpdateServiceTests
{
    private static readonly UpdateInfo Newer = new(new Version(2, 0, 0), "Notes");

    private readonly FakeSource source = new();
    private readonly Settings settings = new();
    private readonly FakeClock clock = new();
    private readonly UpdateService updates;
    private string saveError = "";
    private bool busy;
    private int restarts;

    public UpdateServiceTests()
    {
        updates = new UpdateService(source, settings, new SettingsSaver(() => saveError), clock, () => busy, () => restarts++)
        {
            IdlePollInterval = TimeSpan.FromMilliseconds(1),
        };
    }

    [Fact]
    public async Task AnUpdateIsOfferedNotInstalled()
    {
        source.Latest = Newer;

        await updates.CheckAsync(manual: false);

        Assert.Equal(Newer, updates.Available);
        Assert.Equal(clock.GetUtcNow(), settings.LastUpdateCheck);
        Assert.Equal(0, restarts);
        Assert.False(updates.Working);
    }

    [Fact]
    public async Task NothingNewerIsReported()
    {
        await updates.CheckAsync(manual: true);

        Assert.Null(updates.Available);
        Assert.Equal("You’re up to date.", updates.Status);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task NothingIsCheckedUnlessSupportedAndAllowed(bool supported, bool allowed)
    {
        source.Supported = supported;
        settings.CheckForUpdates = allowed;

        await updates.CheckAsync(manual: true);

        Assert.Equal(0, source.Checks);
    }

    [Fact]
    public async Task AFailedCheckIsReported()
    {
        source.CheckError = new InvalidOperationException();

        await updates.CheckAsync(manual: true);

        Assert.StartsWith("Couldn’t check", updates.Status);
        Assert.Equal(1, source.Errors);
    }

    [Fact]
    public async Task ASkippedVersionIsOnlyOfferedWhenAsked()
    {
        source.Latest = Newer;
        await updates.CheckAsync(manual: false);
        updates.Skip();
        Assert.Null(updates.Available);

        await updates.CheckAsync(manual: false);
        Assert.Null(updates.Available);

        await updates.CheckAsync(manual: true);
        Assert.Equal(Newer, updates.Available);
    }

    [Fact]
    public async Task AcceptingInstallsAndRestartsOnce()
    {
        source.Latest = Newer;
        await updates.CheckAsync(manual: true);

        await updates.InstallAsync();

        Assert.Equal(1, restarts);
        Assert.Equal(1, source.Prepared);
        Assert.Equal(0u, source.LastGrace);
        Assert.Null(updates.Available);
    }

    [Fact]
    public async Task AnUpdateWaitsUntilNobodyNeedsTheApp()
    {
        source.Latest = Newer;
        await updates.CheckAsync(manual: true);
        busy = true;

        Task install = updates.InstallAsync();
        await Task.Delay(30);
        Assert.True(updates.Installing);
        Assert.Equal(0, source.Prepared);

        busy = false;
        await install;
        Assert.Equal(1, restarts);
    }

    [Fact]
    public async Task AutomaticUpdatesInstallThemselvesAfterAQuietSpell()
    {
        settings.AutoUpdate = true;
        source.Latest = Newer;

        await updates.CheckAsync(manual: false);

        Assert.Equal(1, restarts);
        Assert.Equal(UpdateService.ReconnectGraceMs, source.LastGrace);
    }

    [Fact]
    public async Task AutomaticUpdatesAskWhenWindowsNeedsApproval()
    {
        settings.AutoUpdate = true;
        source.Approval = true;
        source.Latest = Newer;

        await updates.CheckAsync(manual: false);

        Assert.Equal(0, restarts);
        Assert.Equal(Newer, updates.Available);
        Assert.True(updates.NeedsApproval);
    }

    [Fact]
    public async Task AFailedUpdateIsOfferedAgainButNotRetriedByItself()
    {
        settings.AutoUpdate = true;
        source.Latest = Newer;
        source.PrepareError = new InvalidOperationException();

        await updates.CheckAsync(manual: false);
        Assert.True(updates.AvailableFailed);
        Assert.Equal(1, source.Disposed);

        source.PrepareError = null;
        await updates.CheckAsync(manual: false);
        Assert.Equal(0, restarts);
        Assert.Equal(Newer, updates.Available);
    }

    [Fact]
    public async Task UnsavedSettingsStopAnUpdate()
    {
        source.Latest = Newer;
        await updates.CheckAsync(manual: true);
        saveError = "Disk full";

        await updates.InstallAsync();

        Assert.Equal(0, restarts);
        Assert.True(updates.AvailableFailed);
    }

    [Fact]
    public async Task TurningAutomaticUpdatesOffCancelsOne()
    {
        settings.AutoUpdate = true;
        source.Latest = Newer;
        busy = true;
        Task check = updates.CheckAsync(manual: false);
        Assert.False(check.IsCompleted);

        updates.SetOptions(check: true, automatic: false);
        await check;

        Assert.Equal(0, restarts);
        Assert.Null(updates.Available);
        Assert.Equal("", settings.FailedVersion);
    }

    [Fact]
    public async Task AManualCheckReplacesABackgroundUpdate()
    {
        settings.AutoUpdate = true;
        source.Latest = Newer;
        busy = true;
        Task background = updates.CheckAsync(manual: false);

        await updates.CheckAsync(manual: true);
        await background;

        Assert.Equal(Newer, updates.Available);
        Assert.Equal(0, restarts);
        Assert.False(updates.Working);
    }

    [Fact]
    public void AFinishedUpdateIsAnnouncedUntilDismissed()
    {
        settings.FailedVersion = "v1.0.0";

        updates.Finish(new UpdateInfo(source.CurrentVersion, ""), failed: false);
        Assert.Equal("v1.0.0", updates.UpdatedVersion);
        Assert.Equal("", settings.FailedVersion);

        updates.DismissUpdated();
        Assert.Equal("", updates.UpdatedVersion);
    }

    [Fact]
    public void AnUpdateThatDidNotTakeIsOfferedAgain()
    {
        updates.Finish(Newer, failed: true);

        Assert.Equal(Newer, updates.Available);
        Assert.True(updates.AvailableFailed);
    }

    private sealed class FakeSource : IUpdateSource
    {
        public bool Supported { get; set; } = true;
        public Version CurrentVersion { get; } = new(1, 0, 0);
        public UpdateInfo? Latest { get; set; }
        public Exception? CheckError { get; set; }
        public Exception? PrepareError { get; set; }
        public bool Approval { get; set; }
        public int Checks { get; private set; }
        public int Errors { get; private set; }
        public int Prepared { get; private set; }
        public int Disposed { get; private set; }
        public uint LastGrace { get; private set; }

        public Task<UpdateInfo?> CheckAsync(CancellationToken cancellation)
        {
            Checks++;
            return CheckError == null ? Task.FromResult(Latest) : Task.FromException<UpdateInfo?>(CheckError);
        }

        public bool NeedsApproval() => Approval;
        public bool IsIdle(uint idleMs) => true;
        public IUpdatePackage CreatePackage() => new Package(this);
        public void LogError(Exception error) => Errors++;

        private sealed class Package(FakeSource source) : IUpdatePackage
        {
            public Task PrepareAsync(UpdateInfo update, CancellationToken cancellation)
            {
                source.Prepared++;
                return source.PrepareError == null ? Task.CompletedTask : Task.FromException(source.PrepareError);
            }

            public bool TryCommit(uint idleMs)
            {
                source.LastGrace = idleMs;
                return true;
            }

            public void Dispose() => source.Disposed++;
        }
    }
}
