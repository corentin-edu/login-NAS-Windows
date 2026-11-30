using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using NasConnector.App.ViewModels;

namespace NasConnector.App.Views;

public partial class ProfilesView : UserControl
{
    public ProfilesView()
    {
        InitializeComponent();
        AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler(RefreshGuideSoon));
        AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler(RefreshGuideSoon));
        AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler(RefreshGuideSoon));
    }

    private void RefreshGuideSoon(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (DataContext is ProfilesViewModel viewModel)
            {
                viewModel.RefreshGuide();
            }
        });
    }
}

