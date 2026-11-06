namespace NasConnector.App.ViewModels;

public class HelpViewModel : ViewModelBase
{
    public string Title => "Aide";

    public string Intro =>
        "NAS Connector relie ce PC à des dossiers réseau que vous indiquez. Au premier lancement, aucun serveur, aucun partage et aucune lettre ne sont remplis.";

    public string Profiles =>
        "Dans Profils, donnez un nom, l'adresse du serveur, puis chaque partage avec sa lettre. Le bouton « Tester l'accès » n'appelle le serveur qu'après que vous avez saisi l'adresse, le nom d'utilisateur et le mot de passe, puis cliqué. Le mot de passe n'est pas écrit dans le profil. Sa mémorisation, si vous la demandez plus tard, passe par le Gestionnaire d'identifiants Windows.";

    public string Shortcuts =>
        "Le raccourci du menu Démarrer ouvre simplement l'application. Depuis un profil déjà enregistré, vous pouvez créer un raccourci qui ouvre, connecte ou affiche les lecteurs de ce profil. Ce raccourci ne change pas le profil par défaut et n'utilise aucun script.";

    public string Close =>
        "Fermer la fenêtre quitte NAS Connector. Dans Paramètres, vous pouvez demander à la place de la réduire près de l'horloge. Ce choix n'est pas activé tout seul.";

    public string Updates =>
        "Paramètres > Mises à jour peut comparer un numéro de version publié. L'application ne télécharge pas l'installateur et n'envoie ni profil ni mot de passe.";
}
