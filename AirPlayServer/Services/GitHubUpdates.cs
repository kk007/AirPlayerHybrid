using System;
using System.Threading;
using System.Threading.Tasks;

namespace AirPlayServer.Services;

internal sealed class GitHubUpdates : IUpdateSource
{
    public bool Supported => UpdateChecker.IsReleaseBuild;
    public Version CurrentVersion => UpdateChecker.CurrentVersion;

    public Task<UpdateInfo?> CheckAsync(CancellationToken cancellation) => UpdateChecker.CheckAsync(cancellation);

    public bool NeedsApproval() => UpdateInstaller.NeedsApproval();

    public bool IsIdle(uint idleMs) => Native.UpdateIfIdle(idleMs, beginShutdown: 0) != 0;

    public IUpdatePackage CreatePackage() => new Package();

    public void LogError(Exception error) => App.LogError("update", error);

    private sealed class Package : IUpdatePackage
    {
        private readonly UpdateInstaller installer = new();

        public Task PrepareAsync(UpdateInfo update, CancellationToken cancellation) =>
            installer.PrepareAsync(update, cancellation);

        public bool TryCommit(uint idleMs) => installer.TryCommit(idleMs);

        public void Dispose() => installer.Dispose();
    }
}
