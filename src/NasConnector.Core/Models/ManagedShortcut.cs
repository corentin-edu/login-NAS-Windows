namespace NasConnector.Core.Models;

/// <summary>
/// Raccourci créé par l'application. Le fichier .lnk ne contient ni mot de passe ni ancienne configuration.
/// </summary>
public class ManagedShortcut
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    /// <summary>connect, disconnect ou folder.</summary>
    public string Action { get; set; } = "connect";

    /// <summary>Profil visé. Vide : le profil par défaut au moment du lancement.</summary>
    public Guid ProfileId { get; set; }
}
