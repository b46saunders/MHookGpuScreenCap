using ScreenCapHelper.DesktopTests.Infrastructure;
using Xunit.Abstractions;

namespace ScreenCapHelper.DesktopTests;

public sealed class CapabilityWorkflowTests(DesktopTestEnvironment environment, ITestOutputHelper output) : DesktopTestBase(environment)
{
    [Fact]
    public void ReportsAttachedMonitorTopologyAndDpi()
    {
        foreach (MonitorInfo monitor in Environment.Monitors)
        {
            output.WriteLine(
                "{0}: bounds=({1},{2},{3},{4}) dpi=({5},{6}) primary={7}",
                monitor.DeviceName,
                monitor.Bounds.Left,
                monitor.Bounds.Top,
                monitor.Bounds.Width,
                monitor.Bounds.Height,
                monitor.DpiX,
                monitor.DpiY,
                monitor.Primary);
        }

        Assert.NotEmpty(Environment.Monitors);
    }

    [RequiresDpiFact(96)]
    public void Reports100PercentDpiCapability() => output.WriteLine("Attached monitor provides 96 DPI (100% scaling).");

    [RequiresDpiFact(120)]
    public void Reports125PercentDpiCapability() => output.WriteLine("Attached monitor provides 120 DPI (125% scaling).");

    [RequiresDpiFact(144)]
    public void Reports150PercentDpiCapability() => output.WriteLine("Attached monitor provides 144 DPI (150% scaling).");

    [RequiresTopologyFact(MonitorTopology.NegativeOrigin)]
    public void ReportsNegativeOriginCapability() => output.WriteLine("Attached monitor topology provides a negative origin.");

    [RequiresTopologyFact(MonitorTopology.RightOfPrimary)]
    public void ReportsRightOfPrimaryCapability() => output.WriteLine("Attached monitor topology provides a monitor right of primary.");

    [RequiresTopologyFact(MonitorTopology.AbovePrimary)]
    public void ReportsAbovePrimaryCapability() => output.WriteLine("Attached monitor topology provides a monitor above primary.");

    [RequiresTopologyFact(MonitorTopology.BelowPrimary)]
    public void ReportsBelowPrimaryCapability() => output.WriteLine("Attached monitor topology provides a monitor below primary.");
}

public sealed class RequiresDpiFactAttribute : FactAttribute
{
    public RequiresDpiFactAttribute(uint dpi)
    {
        if (!NativeWindows.GetMonitors().Any(monitor => monitor.DpiX == dpi && monitor.DpiY == dpi))
        {
            Skip = $"No attached monitor uses {dpi} DPI ({dpi * 100 / 96}% scaling).";
        }
    }
}

public sealed class RequiresTopologyFactAttribute : FactAttribute
{
    public RequiresTopologyFactAttribute(MonitorTopology topology)
    {
        IReadOnlyList<MonitorInfo> monitors = NativeWindows.GetMonitors();
        MonitorInfo primary = monitors.Single(monitor => monitor.Primary);
        bool present = topology switch
        {
            MonitorTopology.NegativeOrigin => monitors.Any(monitor => monitor.Bounds.Left < 0 || monitor.Bounds.Top < 0),
            MonitorTopology.RightOfPrimary => monitors.Any(monitor => monitor.Bounds.Left >= primary.Bounds.Right),
            MonitorTopology.AbovePrimary => monitors.Any(monitor => monitor.Bounds.Bottom <= primary.Bounds.Top),
            MonitorTopology.BelowPrimary => monitors.Any(monitor => monitor.Bounds.Top >= primary.Bounds.Bottom),
            _ => throw new ArgumentOutOfRangeException(nameof(topology)),
        };
        if (!present)
        {
            Skip = $"Attached monitor topology does not provide capability '{topology}'.";
        }
    }
}

public enum MonitorTopology
{
    NegativeOrigin,
    RightOfPrimary,
    AbovePrimary,
    BelowPrimary,
}
