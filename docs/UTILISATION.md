# Guide d'Utilisation — NAS Connector

Bienvenue dans le manuel d'utilisation officiel de **NAS Connector**, l'application Windows de gestion et de montage de lecteurs réseau NAS.

---

## 1. Tableau de bord principal

Le tableau de bord est le point central de l'application :
- **Indicateur de statut :** Indique d'un coup d'œil si le serveur configuré est joignable (pastille verte) ou éteint/hors réseau (pastille orange/rouge).
- **Cartes de lecteurs :** Présente chaque partage configuré avec sa lettre de lecteur Windows associée, son chemin réseau distant (`\\serveur\partage`) et un bouton direct **« Ouvrir dans l'Explorateur »**.
- **Capacité du volume partagé (indicatif) :** Lorsque le lecteur est monté, que l'option est enregistrée dans les paramètres, et que le serveur SMB communique la taille de son système de fichiers, une jauge affiche l'espace libre et total.  
  *Cette information représente la capacité globale du volume exposé par le NAS. Ce n'est pas un quota personnel.*
- **Bouton « Se connecter au NAS » / « Déconnecter les lecteurs » :** Déclenche les opérations de montage et démontage en arrière-plan.

---

## 2. Gestion des profils NAS

NAS Connector ne vous impose aucun serveur, partage ou lettre par défaut. Vous configurez librement vos environnements :
1. Rendez-vous dans la section **Profils NAS** dans la barre latérale.
2. Pour créer un nouvel environnement, cliquez sur **« + Nouveau profil »** :
   - **Nom du profil :** Saisissez un libellé clair (ex. : `NAS École`, `Serveur Entreprise`, `NAS Maison`).
   - **Adresse du serveur :** Saisissez l'adresse IP (ex. `192.168.1.100`) ou le nom d'hôte (ex. `nas.monreseau.local`). L'application nettoie automatiquement les préfixes accidentels `\\`.
   - **Partages réseau :**
     - Définissez vos partages (ex. `home` pour un dossier privé, `Public` pour des documents partagés, `Projets`...).
     - Attribuez à chacun une lettre préférée (de `D:` à `Z:`).
     - Vous pouvez ajouter ou supprimer autant de partages que vous le souhaitez.
   - **Attribution automatique d'une lettre de secours :** La case est décochée et la liste est vide. Si vous l'activez, saisissez vous-même les lettres à essayer, dans l'ordre (par exemple `ZYX`). Aucune lettre n'est choisie à votre place.
   - **Ouverture après connexion :** Chaque partage a une case pour l'ouvrir dans l'Explorateur uniquement lorsque le montage a réussi.
3. Cliquez sur **« Enregistrer les modifications »**.
4. Vous pouvez définir un profil comme **Profil par défaut**, le **Dupliquer** ou l'**Exporter** dans un fichier `.nasprofile` pour le partager (aucun mot de passe n'est exporté).

---

## 3. Connexion et déconnexion

### Se connecter :
1. Cliquez sur **« Se connecter au NAS... »**.
2. Saisissez votre identifiant et votre mot de passe dans la boîte de dialogue sécurisée.
3. **Mémorisation sécurisée (Optionnelle) :**
   - Cochez *« Mémoriser le mot de passe »* pour le sauvegarder dans le **Gestionnaire d'identifiants Windows** sécurisé de votre session.
4. Cliquez sur **« Se connecter »**. Une animation vous informe de l'avancement. L'interface reste fluide pendant l'opération.

### Déconnexion propre :
- Cliquez sur **« Déconnecter les lecteurs »**, puis confirmez.
- NAS Connector ne démonte une lettre que si elle pointe exactement vers un partage du profil choisi.
- Un autre partage du même serveur, un disque local ou une clé USB est laissé en place. Aucun fichier du NAS n'est supprimé.

### Conflit d'identifiants Windows (erreur 1219) :
- La connexion s'arrête sans fermer les sessions existantes.
- La fenêtre liste les connexions déjà ouvertes vers ce serveur.
- Vous pouvez en fermer une, après confirmation. Les autres connexions ne sont pas touchées. En cas de fichiers ouverts, une seconde confirmation est demandée avant de forcer.

---

## 4. Outils de diagnostic réseau

En cas de difficulté de connexion :
1. Ouvrez l'onglet **Diagnostic réseau**.
2. Cliquez sur **« Lancer le diagnostic »**.
3. L'application vérifie automatiquement en quelques secondes :
   - Vos cartes réseau (Wi-Fi, Ethernet).
   - La résolution du nom de votre NAS.
   - L'accessibilité du port SMB 445, avec le délai enregistré dans les paramètres.
   - L'état des lettres de lecteurs actuellement présentes.
4. Cliquez sur **« Copier le rapport complet »** pour envoyer le diagnostic à votre support informatique.

---

## 5. Zone de notification Windows (System Tray)

Près de l'horloge Windows, l'icône NAS Connector reste active :
- **Double-clic :** Affiche la fenêtre principale.
- **Clic droit :**
  - Ouvrir directement vos partages montés dans l'Explorateur.
  - Se connecter, ou déconnecter après confirmation.
  - Quitter l'application. Cette commande ferme vraiment NAS Connector, même si la croix de la fenêtre le réduit dans la zone de notification.
- **Info-bulle :** si l'option est enregistrée dans les paramètres, une info-bulle près de l'horloge signale une connexion ou une déconnexion. Il ne s'agit pas d'une notification Toast du Centre de notifications.
- **Bouton de fermeture [✕] :** Par défaut, cliquer sur la croix réduit l'application dans la zone de notification sans interrompre vos disques montés (comportement réglable dans les *Paramètres*).

