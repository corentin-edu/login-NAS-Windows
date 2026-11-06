using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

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

        var converter = new BrushConverter();

        if (isDark)
        {
            app.Resources["WindowBackgroundBrush"] = converter.ConvertFromString("#0F172A"); // Slate 900
            app.Resources["WindowForegroundBrush"] = converter.ConvertFromString("#F8FAFC"); // Slate 50
            app.Resources["CardBackgroundBrush"] = converter.ConvertFromString("#1E293B");   // Slate 800
            app.Resources["CardBorderBrush"] = converter.ConvertFromString("#334155");       // Slate 700
            app.Resources["SidebarBackgroundBrush"] = converter.ConvertFromString("#0B1120");
            app.Resources["TextPrimaryBrush"] = converter.ConvertFromString("#F8FAFC");
            app.Resources["TextSecondaryBrush"] = converter.ConvertFromString("#94A3B8");    // Slate 400
            app.Resources["TextMutedBrush"] = converter.ConvertFromString("#64748B");
            app.Resources["InputBackgroundBrush"] = converter.ConvertFromString("#1E293B");
            app.Resources["InputBorderBrush"] = converter.ConvertFromString("#475569");
            app.Resources["AccentBrush"] = converter.ConvertFromString("#3B82F6");           // Blue 500
            app.Resources["AccentHoverBrush"] = converter.ConvertFromString("#2563EB");
            app.Resources["SuccessBrush"] = converter.ConvertFromString("#10B981");          // Emerald 500
            app.Resources["WarningBrush"] = converter.ConvertFromString("#F59E0B");          // Amber 500
            app.Resources["ErrorBrush"] = converter.ConvertFromString("#EF4444");            // Red 500
            app.Resources["StatusConnectedBgBrush"] = converter.ConvertFromString("#064E3B"); // Emerald 900
            app.Resources["StatusDisconnectedBgBrush"] = converter.ConvertFromString("#1E293B");
        }
        else
        {
            app.Resources["WindowBackgroundBrush"] = converter.ConvertFromString("#F8FAFC"); // Slate 50
            app.Resources["WindowForegroundBrush"] = converter.ConvertFromString("#0F172A"); // Slate 900
            app.Resources["CardBackgroundBrush"] = converter.ConvertFromString("#FFFFFF");   // White
            app.Resources["CardBorderBrush"] = converter.ConvertFromString("#E2E8F0");       // Slate 200
            app.Resources["SidebarBackgroundBrush"] = converter.ConvertFromString("#F1F5F9"); // Slate 100
            app.Resources["TextPrimaryBrush"] = converter.ConvertFromString("#0F172A");
            app.Resources["TextSecondaryBrush"] = converter.ConvertFromString("#475569");    // Slate 600
            app.Resources["TextMutedBrush"] = converter.ConvertFromString("#94A3B8");
            app.Resources["InputBackgroundBrush"] = converter.ConvertFromString("#FFFFFF");
            app.Resources["InputBorderBrush"] = converter.ConvertFromString("#CBD5E1");
            app.Resources["AccentBrush"] = converter.ConvertFromString("#2563EB");           // Blue 600
            app.Resources["AccentHoverBrush"] = converter.ConvertFromString("#1D4ED8");
            app.Resources["SuccessBrush"] = converter.ConvertFromString("#059669");          // Emerald 600
            app.Resources["WarningBrush"] = converter.ConvertFromString("#D97706");          // Amber 600
            app.Resources["ErrorBrush"] = converter.ConvertFromString("#DC2626");            // Red 600
            app.Resources["StatusConnectedBgBrush"] = converter.ConvertFromString("#ECFDF5"); // Emerald 50
            app.Resources["StatusDisconnectedBgBrush"] = converter.ConvertFromString("#F1F5F9");
        }
    }
}

