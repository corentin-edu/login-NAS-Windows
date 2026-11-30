using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;

namespace NasConnector.App.Services;

public class ThemeManager
{
    private static ThemeManager? _instance;
    public static ThemeManager Instance => _instance ??= new ThemeManager();

    private string _currentTheme = "System";

    private ThemeManager()
    {
        SystemEvents.UserPreferenceChanged += (s, e) =>
        {
            if (_currentTheme == "System")
            {
                ApplyTheme("System");
            }
        };
    }

    public void ApplyTheme(string theme)
    {
        _currentTheme = theme;
        bool isDark = false;

        if (string.Equals(theme, "Dark", StringComparison.OrdinalIgnoreCase))
        {
            isDark = true;
        }
        else if (string.Equals(theme, "Light", StringComparison.OrdinalIgnoreCase))
        {
            isDark = false;
        }
        else // "System"
        {
            isDark = IsSystemInDarkMode();
        }

        UpdateDynamicResources(isDark);
    }

    public static bool IsSystemInDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int value)
            {
                return value == 0;
            }
        }
        catch
        {
        }
        return false;
    }

    private void UpdateDynamicResources(bool isDark)
    {
        var app = Application.Current;
        if (app == null) return;

        if (isDark)
        {
            Paint(app.Resources, "WindowBackgroundBrush", "#12171E");
            Paint(app.Resources, "InsetBackgroundBrush", "#0E141B");
            Paint(app.Resources, "WindowForegroundBrush", "#F4F7FB");
            Paint(app.Resources, "CardBackgroundBrush", "#1C2531");
            Paint(app.Resources, "CardBorderBrush", "#314052");
            Paint(app.Resources, "SidebarBackgroundBrush", "#0E141B");
            Paint(app.Resources, "TextPrimaryBrush", "#F4F7FB");
            Paint(app.Resources, "TextSecondaryBrush", "#C5D0DC");
            Paint(app.Resources, "TextMutedBrush", "#8FA0B3");
            Paint(app.Resources, "InputBackgroundBrush", "#12171E");
            Paint(app.Resources, "InputBorderBrush", "#3D5168");
            Paint(app.Resources, "AccentBrush", "#4CC2FF");
            Paint(app.Resources, "AccentHoverBrush", "#79D2FF");
            Paint(app.Resources, "AccentTextBrush", "#FFFFFF");
            Paint(app.Resources, "NavSelectedBrush", "#1A3348");
            Paint(app.Resources, "SuccessBrush", "#6CCB5F");
            Paint(app.Resources, "WarningBrush", "#E6A23C");
            Paint(app.Resources, "ErrorBrush", "#FF99A4");
            Paint(app.Resources, "StatusConnectedBgBrush", "#1C3A24");
            Paint(app.Resources, "StatusDisconnectedBgBrush", "#3A3320");
            Paint(app.Resources, "StatusErrorBgBrush", "#3A2228");
        }
        else
        {
            Paint(app.Resources, "InsetBackgroundBrush", "#EEF3F9");
            Paint(app.Resources, "WindowBackgroundBrush", "#F3F6FB");
            Paint(app.Resources, "WindowForegroundBrush", "#1A1A1A");
            Paint(app.Resources, "CardBackgroundBrush", "#FFFFFF");
            Paint(app.Resources, "CardBorderBrush", "#E6EAF0");
            Paint(app.Resources, "SidebarBackgroundBrush", "#F7F9FC");
            Paint(app.Resources, "TextPrimaryBrush", "#1A1A1A");
            Paint(app.Resources, "TextSecondaryBrush", "#5D5D5D");
            Paint(app.Resources, "TextMutedBrush", "#8A8A8A");
            Paint(app.Resources, "InputBackgroundBrush", "#FFFFFF");
            Paint(app.Resources, "InputBorderBrush", "#D1D1D1");
            Paint(app.Resources, "AccentBrush", "#0067C0");
            Paint(app.Resources, "AccentHoverBrush", "#005A9E");
            Paint(app.Resources, "AccentTextBrush", "#FFFFFF");
            Paint(app.Resources, "NavSelectedBrush", "#E8F3FC");
            Paint(app.Resources, "SuccessBrush", "#0F7B0F");
            Paint(app.Resources, "WarningBrush", "#CA5010");
            Paint(app.Resources, "ErrorBrush", "#C42B1C");
            Paint(app.Resources, "StatusConnectedBgBrush", "#DFF6DD");
            Paint(app.Resources, "StatusDisconnectedBgBrush", "#FFF4CE");
            Paint(app.Resources, "StatusErrorBgBrush", "#FDE7E9");
        }
    }

    private static void Paint(ResourceDictionary resources, string key, string hex)
    {
        Color color = (Color)ColorConverter.ConvertFromString(hex)!;
        if (resources[key] is SolidColorBrush brush && !brush.IsFrozen)
        {
            brush.Color = color;
            return;
        }

        // Le dictionnaire fige le pinceau dès qu'on l'y range. La couleur doit
        // être posée avant, sinon l'écriture échoue et le thème reste clair.
        resources[key] = new SolidColorBrush(color);
    }
}

