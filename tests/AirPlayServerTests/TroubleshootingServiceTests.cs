using System.Threading;
using System.Threading.Tasks;
using AirPlayServer;
using AirPlayServer.Services;
using Xunit;

namespace AirPlayServerTests;

public class TroubleshootingServiceTests
{
    private readonly FakeTools tools = new();
    private readonly FakeEngine engine = new();
    private readonly TroubleshootingService service;

    public TroubleshootingServiceTests()
    {
        service = new TroubleshootingService(tools, engine);
    }

    [Theory]
    [InlineData(FirewallStatus.Unknown, false)]
    [InlineData(FirewallStatus.Allowed, false)]
    [InlineData(FirewallStatus.Blocked, true)]
    [InlineData(FirewallStatus.BlockedByRule, true)]
    [InlineData(FirewallStatus.PublicNetwork, true)]
    internal async Task OnlyAFirewallThatBlocksIsAProblem(FirewallStatus status, bool problem)
    {
        tools.Status = status;
        await service.CheckFirewallAsync();

        Assert.Equal(status, service.Firewall);
        Assert.Equal(problem, service.FirewallProblem);
    }

    [Fact]
    public async Task TheFirewallIsNotReadAgainOnceItLetsDevicesIn()
    {
        tools.Status = FirewallStatus.Blocked;
        await service.CheckFirewallAsync();
        tools.Status = FirewallStatus.Allowed;
        await service.CheckFirewallAsync();
        await service.CheckFirewallAsync();

        Assert.Equal(2, tools.Checks);
    }

    [Fact]
    public async Task AllowingTheReceiverIsConfirmedByTheFirewall()
    {
        tools.Status = FirewallStatus.Blocked;
        await service.CheckFirewallAsync();
        tools.StatusAfterAllow = FirewallStatus.Allowed;

        await service.FixFirewallAsync();

        Assert.False(service.FirewallProblem);
        Assert.False(service.ChangingFirewall);
        Assert.Equal("", service.FirewallError);
    }

    [Theory]
    [InlineData(FirewallChange.Failed, FirewallStatus.Blocked, true)]
    [InlineData(FirewallChange.Added, FirewallStatus.BlockedByRule, true)]
    [InlineData(FirewallChange.Declined, FirewallStatus.Blocked, false)]
    internal async Task OnlyAFixThatDidNotWorkIsAnError(FirewallChange change, FirewallStatus after, bool error)
    {
        tools.Status = FirewallStatus.Blocked;
        await service.CheckFirewallAsync();
        tools.Change = change;
        tools.StatusAfterAllow = after;

        await service.FixFirewallAsync();

        Assert.True(service.FirewallProblem);
        Assert.Equal(error, service.FirewallError.Length > 0);
    }

    [Theory]
    [InlineData(FirewallStatus.PublicNetwork, "network")]
    [InlineData(FirewallStatus.BlockedByRule, "rules")]
    internal async Task WhatOnlyTheUserCanFixOpensWindowsSettings(FirewallStatus status, string opened)
    {
        tools.Status = status;
        await service.CheckFirewallAsync();

        await service.FixFirewallAsync();

        Assert.Equal(opened, tools.Opened);
        Assert.Equal(0, tools.Allows);
    }

    [Theory]
    [InlineData(BonjourRestartResult.Restarted, 1, false)]
    [InlineData(BonjourRestartResult.Declined, 0, false)]
    [InlineData(BonjourRestartResult.Failed, 0, true)]
    internal async Task TheReceiverRestartsOnlyWithBonjour(BonjourRestartResult result, int restarts, bool error)
    {
        tools.Bonjour = result;

        await service.RestartBonjourAsync();

        Assert.Equal(restarts, engine.Restarts);
        Assert.Equal(error, service.BonjourError.Length > 0);
        Assert.False(service.RestartingBonjour);
    }

    [Fact]
    public async Task AReceiverThatWasStoppedMeanwhileIsNotRestarted()
    {
        tools.Hold.Reset();
        Task restart = service.RestartBonjourAsync();
        Assert.True(service.RestartingBonjour);
        service.Stop();
        tools.Hold.Set();
        await restart;

        Assert.Equal(0, engine.Restarts);
    }

    private sealed class FakeTools : ISystemTools
    {
        public FirewallStatus Status { get; set; }
        public FirewallStatus StatusAfterAllow { get; set; }
        public FirewallChange Change { get; set; } = FirewallChange.Added;
        public BonjourRestartResult Bonjour { get; set; }
        public int Checks { get; private set; }
        public int Allows { get; private set; }
        public string Opened { get; private set; } = "";
        public ManualResetEventSlim Hold { get; } = new(true);

        public FirewallStatus CheckFirewall()
        {
            Checks++;
            return Status;
        }

        public FirewallChange AllowThroughFirewall()
        {
            Allows++;
            Status = StatusAfterAllow;
            return Change;
        }

        public BonjourRestartResult RestartBonjour()
        {
            Hold.Wait();
            return Bonjour;
        }

        public void OpenFirewallRules() => Opened = "rules";

        public void OpenNetworkSettings() => Opened = "network";
    }
}
