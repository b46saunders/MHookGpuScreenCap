using ScreenCapHelper.Domain;
using ScreenCapHelper.Monitoring;
using ScreenCapHelper.Selection;
using System.Windows.Threading;

namespace ScreenCapHelper.Tests;

public sealed class SelectionWindowContractTests
{
    [Fact]
    public void CompletionEventCarriesSelection()
    {
        RunInSta(() =>
        {
            SelectionWindow window = CreateWindow();
            SelectionResult expected = new(10, 20, 30, 40);
            SelectionResult? actual = null;
            window.SelectionCompleted += (_, e) => actual = e.Selection;

            window.RaiseSelectionCompleted(expected);

            Assert.Equal(expected, actual);
            window.Close();
        });
    }

    [Fact]
    public void CancellationEventCarriesReason()
    {
        RunInSta(() =>
        {
            SelectionWindow window = CreateWindow();
            SelectionCancellationReason? actual = null;
            window.SelectionCancelled += (_, e) => actual = e.Reason;

            window.RaiseSelectionCancelled(SelectionCancellationReason.FocusLost);

            Assert.Equal(SelectionCancellationReason.FocusLost, actual);
            window.Close();
        });
    }

    [Fact]
    public void UnexpectedCloseIsNormalizedToCancellation()
    {
        RunInSta(() =>
        {
            SelectionWindow window = CreateWindow();
            SelectionCancellationReason? actual = null;
            window.SelectionCancelled += (_, e) => actual = e.Reason;

            window.Close();
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            Assert.Equal(SelectionCancellationReason.UnexpectedClose, actual);
            window.CloseForSessionCleanup();
        });
    }

    [Fact]
    public void SessionCleanupCloseDoesNotRaiseCancellation()
    {
        RunInSta(() =>
        {
            SelectionWindow window = CreateWindow();
            int cancellations = 0;
            window.SelectionCancelled += (_, _) => cancellations++;

            window.CloseForSessionCleanup();

            Assert.Equal(0, cancellations);
        });
    }

    [Theory]
    [InlineData(100, 150)]
    [InlineData(2558.5, 3838)]
    [InlineData(2559, 3840)]
    [InlineData(2559.3333333333335, 3840)]
    [InlineData(3000, 3840)]
    public void PhysicalAxisConversionSnapsFinalPixelToExclusiveEdge(double position, int expected)
    {
        DpiTransform transform = new(144, 144);

        int actual = SelectionWindow.ToPhysicalAxis(
            position,
            3840,
            transform.DipToPhysicalX);

        Assert.Equal(expected, actual);
    }

    private static SelectionWindow CreateWindow()
    {
        return new SelectionWindow(new MonitorSnapshot("TEST", new PhysicalBounds(0, 0, 1920, 1080), 96, 96));
    }

    private static void RunInSta(Action action)
    {
        Exception? exception = null;
        Thread thread = new(() =>
        {
            try
            {
                action();
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (exception is not null)
        {
            throw new Xunit.Sdk.XunitException("STA action failed.", exception);
        }
    }
}
