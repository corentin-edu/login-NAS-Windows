namespace NasConnector.App.Services;

/// <summary>
/// Relais simple pour afficher une notification "toast" non bloquante dans la fenêtre
/// principale, à la place d'une MessageBox pour les confirmations de succès.
/// </summary>
public sealed class ToastService
{
    public static ToastService Instance { get; } = new();

    public event Action<string>? ToastRequested;

    public void Show(string message) => ToastRequested?.Invoke(message);

    private ToastService() { }
}
