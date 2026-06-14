using ScreenCapHelper.Lifecycle;

namespace ScreenCapHelper.Tests;

public sealed class ApplicationTerminationGateTests
{
    [Fact]
    public void FirstTerminalResultWins()
    {
        ApplicationTerminationGate gate = new();

        Assert.True(gate.TrySelect(1));
        Assert.False(gate.TrySelect(0));
        Assert.False(gate.TrySelect(3));
        Assert.Equal(1, gate.SelectedExitCode);
    }

    [Fact]
    public void ConcurrentTerminalResultsSelectExactlyOneExitCode()
    {
        ApplicationTerminationGate gate = new();
        int selectedCount = 0;

        Parallel.For(0, 100, index =>
        {
            if (gate.TrySelect(index % 4))
            {
                Interlocked.Increment(ref selectedCount);
            }
        });

        Assert.Equal(1, selectedCount);
        Assert.InRange(gate.SelectedExitCode ?? -1, 0, 3);
    }
}
