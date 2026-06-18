using NeoIceChat.Core.Settings;

namespace NeoIceChat;

internal static class UiTheme
{
    private static readonly Color DarkBackground = Color.FromArgb(30, 32, 36);
    private static readonly Color DarkSurface = Color.FromArgb(40, 43, 48);
    private static readonly Color DarkForeground = Color.FromArgb(231, 233, 235);
    private static readonly Color DarkAccent = Color.FromArgb(76, 139, 245);

    public static bool IsDark(ThemeMode mode) => mode == ThemeMode.Dark ||
        mode == ThemeMode.System && AppsUseDarkMode();

    public static void Apply(Control root, ThemeMode mode)
    {
        var dark = IsDark(mode);
        ApplyRecursive(root, dark);
    }

    private static void ApplyRecursive(Control control, bool dark)
    {
        if (dark)
        {
            control.BackColor = control switch
            {
                TextBoxBase or TreeView or ListBox or TabControl => DarkBackground,
                _ => DarkSurface,
            };
            control.ForeColor = DarkForeground;
            if (control is Button button)
            {
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderColor = DarkAccent;
            }
        }
        else
        {
            control.BackColor = control switch
            {
                TextBoxBase or TreeView or ListBox => SystemColors.Window,
                _ => SystemColors.Control,
            };
            control.ForeColor = control is TextBoxBase or TreeView or ListBox
                ? SystemColors.WindowText
                : SystemColors.ControlText;
        }

        foreach (Control child in control.Controls)
        {
            ApplyRecursive(child, dark);
        }
    }

    private static bool AppsUseDarkMode()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }
}

