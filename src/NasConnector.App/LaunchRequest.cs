namespace NasConnector.App;

/// <summary>
/// Demande portée par un raccourci. Elle ne change pas le profil par défaut enregistré.
/// </summary>
public sealed record LaunchRequest(Guid ProfileId, string Action)
{
    public static bool TryParse(string[] args, out LaunchRequest? request)
    {
        request = null;
        Guid profileId = Guid.Empty;
        string action = "show";
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].Equals("--profile", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                Guid.TryParse(args[++i], out profileId);
            }
            else if (args[i].Equals("--action", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                action = args[++i];
            }
        }

        if (profileId == Guid.Empty)
        {
            return false;
        }

        if (action is not ("show" or "connect" or "disconnect" or "folder" or "shares"))
        {
            action = "show";
        }

        request = new LaunchRequest(profileId, action);
        return true;
    }
}
