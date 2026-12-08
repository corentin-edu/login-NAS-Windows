namespace NasConnector.App;

/// <summary>Une entree de l'historique affiche dans "A propos" (ecran "changelog").</summary>
public sealed class ChangelogEntry
{
    public required string Version { get; init; }
    public string Date { get; init; } = string.Empty;
    public required string[] Highlights { get; init; }
}

/// <summary>
/// Historique maintenu directement dans l'app plutot que recupere depuis GitHub : les notes
/// de release GitHub sont du Markdown brut genere automatiquement (listes de commits/PR), pas
/// pense pour un utilisateur final. A completer a la main a chaque nouvelle version.
/// </summary>
public static class AppChangelog
{
    public static readonly ChangelogEntry[] Entries =
    [
        new ChangelogEntry
        {
            Version = "0.5.6",
            Date = "Décembre 2026",
            Highlights =
            [
                "Installation automatique des mises à jour, avec pourcentage de téléchargement et vérification d'intégrité (SHA-256 et signature).",
                "Détection plus rapide d'une coupure réseau ou du NAS (vérification toutes les 15 secondes, accélérée dès qu'un essai échoue) et notification Windows quand le NAS passe en ligne/hors ligne.",
                "Fermeture et redémarrage fiables de l'application pendant une mise à jour, avec option pour la relancer automatiquement à la fin de l'installation.",
                "Historique des mises à jour affiché directement dans l'app (cette liste), au lieu des notes brutes de GitHub.",
                "Notifications discrètes (toast) à la place des popups bloquantes pour les enregistrements réussis.",
                "Correctifs de fiabilité : connexion multi-utilisateurs sur un même PC, détection de mot de passe incorrect, statut de connexion au NAS.",
                "Ouverture des partages réseau toujours via « Ce PC », y compris depuis le menu de la zone de notification et à l'ouverture automatique après connexion.",
                "Épingler/désépingler un NAS dans « Mes NAS » se voit maintenant immédiatement, sans quitter la page.",
                "Confirmation avant de fermer l'application si un NAS est connecté.",
                "Avertissement avant de perdre des modifications non enregistrées sur « Mes NAS ».",
            ]
        }
    ];
}
