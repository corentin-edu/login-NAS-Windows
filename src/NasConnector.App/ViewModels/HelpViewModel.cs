namespace NasConnector.App.ViewModels;

public class HelpViewModel : ViewModelBase
{
    public string Title => "Aide";

    public string Intro =>
        "NAS Connector relie ce PC à des dossiers réseau que vous indiquez. Au premier lancement, aucun serveur, aucun partage et aucune lettre ne sont remplis.";

    public string Profiles =>
        "Dans Profils, donnez un nom, l'adresse du serveur et le nom d'utilisateur. Le mot de passe n'est pas écrit dans le profil. Si vous le demandez, il est conservé dans le Gestionnaire d'identifiants Windows. Chaque partage peut devenir un lecteur entier, ou un dossier précis de ce partage peut devenir le lecteur. Windows affiche alors ce dossier comme la racine du lecteur.";

    public string Shortcuts =>
        "La section Raccourcis crée, modifie, recrée ou supprime plusieurs raccourcis du Bureau. Les trois raccourcis proposés sont Connecter NAS, Déconnecter NAS et Dossier NAS. Ils visent un profil sans changer le profil par défaut.";

    public string Close =>
        "Fermer la fenêtre quitte NAS Connector. Dans Paramètres, vous pouvez demander à la place de la réduire près de l'horloge. Ce choix n'est pas activé tout seul.";

    public string Updates =>
        "La vérification des mises à jour utilise une adresse intégrée à l'application. Tant que cette adresse n'est pas fournie, aucune demande n'est envoyée. L'application ne télécharge pas l'installateur et n'envoie ni profil ni mot de passe.";
}
