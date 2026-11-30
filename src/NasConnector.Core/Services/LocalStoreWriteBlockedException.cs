namespace NasConnector.Core.Services;

/// <summary>
/// Levée lorsqu'une écriture locale est refusée pour ne pas écraser un fichier
/// qui n'a pas pu être relu correctement (DPAPI / JSON corrompu).
/// </summary>
public sealed class LocalStoreWriteBlockedException : InvalidOperationException
{
    public LocalStoreWriteBlockedException(string message)
        : base(message)
    {
    }
}
