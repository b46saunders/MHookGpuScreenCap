using System.Windows.Automation;

namespace ScreenCapHelper.DesktopTests.Infrastructure;

internal static class TrayAutomation
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    internal static async Task WaitForIconAsync()
    {
        _ = await FindAsync(IsScreenCapHelperIcon, "ScreenCapHelper tray icon");
    }

    internal static async Task InvokeMenuItemAsync(string name)
    {
        AutomationElement icon = await FindAsync(IsScreenCapHelperIcon, "ScreenCapHelper tray icon");
        if (!icon.TryGetClickablePoint(out System.Windows.Point point))
        {
            throw new InvalidOperationException("The ScreenCapHelper tray icon has no clickable point.");
        }

        NativeWindows.SetCursorPosition((int)point.X, (int)point.Y);
        NativeInput.MouseClick(MouseButton.Right);
        AutomationElement item = await FindAsync(
            element => element.Current.ControlType == ControlType.MenuItem &&
                string.Equals(element.Current.Name, name, StringComparison.Ordinal),
            $"tray menu item '{name}'");
        if (!item.TryGetCurrentPattern(InvokePattern.Pattern, out object? pattern))
        {
            throw new InvalidOperationException($"Tray menu item '{name}' does not support InvokePattern.");
        }

        ((InvokePattern)pattern).Invoke();
    }

    private static bool IsScreenCapHelperIcon(AutomationElement element) =>
        element.Current.ControlType == ControlType.Button &&
        element.Current.Name.Contains("ScreenCapHelper", StringComparison.OrdinalIgnoreCase);

    private static async Task<AutomationElement> FindAsync(Func<AutomationElement, bool> predicate, string description)
    {
        DateTime deadline = DateTime.UtcNow + Timeout;
        while (DateTime.UtcNow < deadline)
        {
            AutomationElementCollection elements = AutomationElement.RootElement.FindAll(TreeScope.Descendants, Condition.TrueCondition);
            foreach (AutomationElement element in elements)
            {
                try
                {
                    if (predicate(element))
                    {
                        return element;
                    }
                }
                catch (ElementNotAvailableException)
                {
                }
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"Could not find {description} through Windows UI Automation.");
    }
}
