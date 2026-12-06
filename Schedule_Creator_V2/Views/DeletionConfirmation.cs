using System.Windows;
using System.Windows.Controls;

namespace Schedule_Creator_V2;

internal sealed class DeletionConfirmation
{
    internal static DeletionConfirmation Session { get; } = new();

    // Keep these choices separate from the app's persisted user settings.
    private readonly Settings _settings = new()
    {
        SkipWarning_DeleteSchedule = false,
        SkipWarning_RemoveStaff = false
    };

    internal bool ConfirmSchedule(Func<(bool Confirmed, bool SkipForSession)> prompt)
    {
        return Confirm(_settings.SkipWarning_DeleteSchedule, prompt,
            () => _settings.SkipWarning_DeleteSchedule = true);
    }

    internal bool ConfirmStaff(Func<(bool Confirmed, bool SkipForSession)> prompt)
    {
        return Confirm(_settings.SkipWarning_RemoveStaff, prompt,
            () => _settings.SkipWarning_RemoveStaff = true);
    }

    private static bool Confirm(bool skipWarning, Func<(bool Confirmed, bool SkipForSession)> prompt,
        Action skipFutureWarnings)
    {
        if (skipWarning)
        {
            return true;
        }

        var (confirmed, skipForSession) = prompt();
        if (confirmed && skipForSession)
        {
            skipFutureWarnings();
        }

        return confirmed;
    }

    internal static (bool Confirmed, bool SkipForSession) Show(Window? owner, string title, string message,
        string confirmLabel)
    {
        var content = new StackPanel { Margin = new Thickness(24) };
        content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });

        var skip = new CheckBox
        {
            Content = "Don't ask again this session",
            Margin = new Thickness(0, 16, 0, 20)
        };
        content.Children.Add(skip);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "Cancel", IsCancel = true, IsDefault = true, MinWidth = 84 };
        var confirm = new Button { Content = confirmLabel, MinWidth = 84, Margin = new Thickness(8, 0, 0, 0) };
        buttons.Children.Add(cancel);
        buttons.Children.Add(confirm);
        content.Children.Add(buttons);

        var dialog = new Window
        {
            Owner = owner,
            Title = title,
            Content = content,
            Width = 420,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner
        };
        confirm.Click += (_, _) => dialog.DialogResult = true;
        dialog.Loaded += (_, _) => cancel.Focus();

        return (dialog.ShowDialog() == true, skip.IsChecked == true);
    }
}
