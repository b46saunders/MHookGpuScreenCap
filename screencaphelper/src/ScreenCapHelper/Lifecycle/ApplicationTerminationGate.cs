namespace ScreenCapHelper.Lifecycle;

internal sealed class ApplicationTerminationGate
{
    private const int NoExitCode = -1;
    private int selectedExitCode = NoExitCode;

    public int? SelectedExitCode
    {
        get
        {
            int value = Volatile.Read(ref selectedExitCode);
            return value == NoExitCode ? null : value;
        }
    }

    public bool TrySelect(int exitCode)
    {
        return Interlocked.CompareExchange(ref selectedExitCode, exitCode, NoExitCode) == NoExitCode;
    }
}
