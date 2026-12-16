namespace AirPlayServer.Services;

// The parts of Windows that can keep devices from connecting. Everything but
// Open blocks, for as long as the user takes to answer an administrator prompt.
internal interface ISystemTools
{
    FirewallStatus CheckFirewall();
    FirewallChange AllowThroughFirewall();
    BonjourRestartResult RestartBonjour();
    void OpenFirewallRules();
    void OpenNetworkSettings();
}
