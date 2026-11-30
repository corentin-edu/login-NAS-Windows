using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;

namespace NasConnector.App;

public static class AppDialog
{
    public static MessageBoxResult Show(string message, string title, MessageBoxButton buttons, MessageBoxImage image)
    {
        Dispatcher? dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
        {
            return dispatcher.Invoke(() => Show(message, title, buttons, image));
        }

        MessageBoxResult chosen = MessageBoxResult.None;
        var window = new Window
        {
            Title = string.IsNullOrWhiteSpace(title) ? "NAS Gestionnaire" : title,
            Width = 440,
            SizeToContent = SizeToContent.Height,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };

        if (Application.Current?.MainWindow is { IsVisible: true } owner)
        {
            window.Owner = owner;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }

        var card = new Border
        {
            Background = ThemeBrush("CardBackgroundBrush", Color.FromRgb(28, 37, 49)),
            BorderBrush = ThemeBrush("CardBorderBrush", Color.FromRgb(49, 64, 82)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(18, 16, 18, 16),
            Margin = new Thickness(12)
        };
        card.Effect = new System.Windows.Media.Effects.DropShadowEffect
        {
            BlurRadius = 18,
            ShadowDepth = 2,
            Opacity = 0.28,
            Color = Colors.Black
        };

        var root = new StackPanel();
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        header.Children.Add(new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(8),
            Background = IconThemeBrush(image),
            Margin = new Thickness(0, 0, 10, 0),
            Child = new TextBlock
            {
                Text = IconGlyph(image),
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 14,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        });
        header.Children.Add(new TextBlock
        {
            Text = window.Title,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeBrush("TextPrimaryBrush", Color.FromRgb(244, 247, 251)),
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        });
        root.Children.Add(header);
        root.Children.Add(new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeBrush("TextSecondaryBrush", Color.FromRgb(197, 208, 220)),
            LineHeight = 20,
            Margin = new Thickness(0, 0, 0, 16)
        });

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        foreach ((string caption, MessageBoxResult value, bool primary) in Buttons(buttons))
        {
            var button = new Button
            {
                Content = caption,
                MinWidth = 88,
                MinHeight = 32,
                Margin = new Thickness(8, 0, 0, 0),
                Padding = new Thickness(12, 4, 12, 4),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            if (primary)
            {
                button.Background = ThemeBrush("AccentBrush", Color.FromRgb(0, 103, 192));
                button.Foreground = Brushes.White;
                button.BorderBrush = button.Background;
            }
            else
            {
                button.Background = ThemeBrush("InputBackgroundBrush", Color.FromRgb(18, 23, 30));
                button.Foreground = ThemeBrush("TextPrimaryBrush", Color.FromRgb(244, 247, 251));
                button.BorderBrush = ThemeBrush("InputBorderBrush", Color.FromRgb(61, 81, 104));
            }

            button.Click += (_, _) =>
            {
                chosen = value;
                window.Close();
            };
            actions.Children.Add(button);
            if (primary)
            {
                button.IsDefault = true;
            }
        }

        root.Children.Add(actions);
        card.Child = root;
        window.Content = card;
        window.ShowDialog();
        return chosen == MessageBoxResult.None ? MessageBoxResult.Cancel : chosen;
    }

    private static IEnumerable<(string Caption, MessageBoxResult Value, bool Primary)> Buttons(MessageBoxButton buttons)
    {
        return buttons switch
        {
            MessageBoxButton.YesNo => new[]
            {
                ("Non", MessageBoxResult.No, false),
                ("Oui", MessageBoxResult.Yes, true)
            },
            MessageBoxButton.OKCancel => new[]
            {
                ("Annuler", MessageBoxResult.Cancel, false),
                ("OK", MessageBoxResult.OK, true)
            },
            MessageBoxButton.YesNoCancel => new[]
            {
                ("Annuler", MessageBoxResult.Cancel, false),
                ("Non", MessageBoxResult.No, false),
                ("Oui", MessageBoxResult.Yes, true)
            },
            _ => new[]
            {
                ("OK", MessageBoxResult.OK, true)
            }
        };
    }

    private static string IconGlyph(MessageBoxImage image) => image switch
    {
        MessageBoxImage.Warning => "\uE7BA",
        MessageBoxImage.Error => "\uE783",
        MessageBoxImage.Question => "\uE897",
        _ => "\uE946"
    };

    private static Brush IconThemeBrush(MessageBoxImage image)
    {
        Color color = image switch
        {
            MessageBoxImage.Warning => Color.FromRgb(230, 162, 60),
            MessageBoxImage.Error => Color.FromRgb(196, 43, 28),
            MessageBoxImage.Question => Color.FromRgb(0, 120, 212),
            _ => Color.FromRgb(0, 103, 192)
        };
        return new SolidColorBrush(color);
    }

    private static Brush ThemeBrush(string key, Color fallback)
    {
        if (Application.Current?.TryFindResource(key) is Brush brush)
        {
            return brush;
        }

        return new SolidColorBrush(fallback);
    }
}
