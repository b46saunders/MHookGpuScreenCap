using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ScreenCapHelper.Lifecycle;

internal sealed class WpfApplicationErrorDialogService : IApplicationErrorDialogService
{
    private Window? window;

    public bool IsOpen => window is not null;

    public void Show(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (window is not null)
        {
            return;
        }

        Window dialog = CreateWindow(message);
        window = dialog;

        try
        {
            _ = dialog.ShowDialog();
        }
        finally
        {
            if (ReferenceEquals(window, dialog))
            {
                window = null;
            }
        }
    }

    public void Close()
    {
        Window? current = window;
        window = null;
        current?.Close();
    }

    private static Window CreateWindow(string message)
    {
        TextBox messageText = new()
        {
            BorderThickness = new Thickness(0),
            IsReadOnly = true,
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            Background = Brushes.Transparent,
            MaxWidth = 560,
        };
        Button okButton = new()
        {
            Content = "OK",
            IsDefault = true,
            MinWidth = 80,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 18, 0, 0),
        };
        StackPanel content = new()
        {
            Margin = new Thickness(24),
        };
        content.Children.Add(messageText);
        content.Children.Add(okButton);

        Window dialog = new()
        {
            Title = "ScreenCapHelper",
            Content = content,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };
        okButton.Click += (_, _) => dialog.Close();
        return dialog;
    }
}
