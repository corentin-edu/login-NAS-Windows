namespace NasConnector.Core.Utilities;

/// <summary>
/// Borne le délai des pré-tests TCP pour qu'un réglage utilisateur reste utilisable.
/// </summary>
public static class NetworkTimeoutPolicy
{
    public const int MinimumMs = 200;
    public const int MaximumMs = 60000;
    public const int DefaultMs = 1500;

    public static int Clamp(int timeoutMs)
    {
        if (timeoutMs <= 0)
        {
            return DefaultMs;
        }

        return Math.Clamp(timeoutMs, MinimumMs, MaximumMs);
    }
}
