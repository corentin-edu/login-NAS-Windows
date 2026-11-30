using System.Windows;
using System.Windows.Controls;
using NasConnector.App.ViewModels;

namespace NasConnector.App.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        Loaded += (s, e) =>
        {
            if (DataContext is SettingsViewModel vm)
            {
                RbThemeSystem.IsChecked = string.Equals(vm.SelectedTheme, "System", StringComparison.OrdinalIgnoreCase);
                RbThemeLight.IsChecked = string.Equals(vm.SelectedTheme, "Light", StringComparison.OrdinalIgnoreCase);
                RbThemeDark.IsChecked = string.Equals(vm.SelectedTheme, "Dark", StringComparison.OrdinalIgnoreCase);
            }
        };
    }

    private void ThemeRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton rb && rb.Tag is string theme && DataContext is SettingsViewModel vm)
        {
            vm.SelectedTheme = theme;
        }
    }
}

