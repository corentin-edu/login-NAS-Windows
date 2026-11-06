# RAPPORT D'AUDIT TECHNIQUE ET FONCTIONNEL COMPLET
## Projet : Suite Connecteur NAS Windows (login-NAS-Windows)
**Date de l'audit :** 4 novembre 2026  
**Auditeur :** Assistant Expert Architecte Système & Windows  
**Statut du document :** Rapport d'audit préalable avant refonte logicielle  

---

## 1. Présentation générale du projet

Le projet **login-NAS-Windows** (identifié comme *Suite NAS — Version Unifiée 1.0.0*, branche Git `main` en version de développement `V0.4`) est une solution d'automatisation et de gestion de lecteurs réseau SMB/CIFS pour les postes de travail sous Microsoft Windows.

Conçu à l'origine dans un cadre académique (BTS SIO / Écoles supérieures d'informatique) et optimisé pour le travail collaboratif sur serveur NAS d'entreprise ou d'établissement scolaire, son objectif principal est de :
- Faciliter le montage et le démontage sécurisés de partages réseau pour les utilisateurs finaux (notamment non techniciens).
- Mapper automatiquement deux volumes distincts :
  - Un **Espace Personnel** (partage privé `home`, associé par défaut à la lettre `H:`).
  - Un **Espace Public** (partage partagé `Public`, associé par défaut à la lettre `P:`).
- Résoudre les conflits d'authentification SMB récurrents sous Windows (erreur 1219 "Connexions multiples non autorisées avec des identifiants différents").
- Fournir une couche de présentation graphique soignée (WPF via XAML) sans nécessiter la compilation préalable d'un exécutable binaire.

---

## 2. Description de son fonctionnement

Le programme fonctionne sous la forme d'un ensemble de scripts PowerShell autonomes articulés autour de 4 actions maîtresses :

```
                  ┌────────────────────────────────────────┐
                  │       Fichiers de Configuration        │
                  │   %LOCALAPPDATA%\NAS-Connecteur\       │
                  │   - config.json                        │
                  │   - nas.log                            │
                  │   HKCU:\Software\NAS-Server-Connector  │
                  └──────────────────┬─────────────────────┘
                                     │
           ┌─────────────────────────┼─────────────────────────┐
           ▼                         ▼                         ▼
┌─────────────────────┐   ┌─────────────────────┐   ┌─────────────────────┐
│  Connexion-NAS.ps1  │   │ Deconnexion-NAS.ps1 │   │ Ouvrir-Espace-...   │
├─────────────────────┤   ├─────────────────────┤   ├─────────────────────┤
│- Vérif. MAJ SMB     │   │- Démontage H: et P: │   │- Teste présence H:  │
│- Déverrouillage PIN │   │- Clôture session SMB│   │- Ouvre l'Explorateur│
│- Formulaire auth.   │   │- Purge cmdkey & IPC$│   │  sur H:\            │
│- Gestion conflits   │   │- Popup bilan        │   │- Ou propose popup   │
│- Montage PSDrive    │   │                     │   │  de connexion       │
└─────────────────────┘   └─────────────────────┘   └─────────────────────┘
           ▲                         ▲                         ▲
           └─────────────────────────┼─────────────────────────┘
                                     │
                        ┌────────────────────────┐
                        │ Nas-Configuration.ps1  │
                        ├────────────────────────┤
                        │- Tableau de bord WPF   │
                        │- Édit. IP & Partages   │
                        │- Import/Export profils │
                        │- Déploiement Raccourcis│
                        │- Diagnostic Réseau     │
                        └────────────────────────┘
```

1. **Phase de pré-vol et environnement :**  
   Chaque script vérifie qu'il s'exécute dans un thread à appartement unique (`STA - Single Thread Apartment`), impératif pour l'affichage de fenêtres WPF. Si le thread appelant est MTA, le script se relance silencieusement en arrière-plan via `powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -WindowStyle Hidden`.
2. **Chargement de la configuration :**  
   Le script lit `%LOCALAPPDATA%\NAS-Connecteur\config.json`. En cas d'absence, il applique des valeurs par défaut (`192.168.0.247`, `H:`, `P:`) et bascule vers le profil actif.
3. **Contrôle d'accès & Sécurité :**  
   Si l'option `Security.RequirePin` est activée dans la configuration, une fenêtre modale somme l'utilisateur de composer un code PIN. Le hachage SHA-256 du code saisi est confronté à la valeur stockée.
4. **Authentification et montage :**  
   L'utilisateur saisit son identifiant et mot de passe dans un formulaire WPF moderne. Le script teste la joignabilité TCP du port 445 (SMB), vérifie l'absence de conflit de lettre de lecteur (ou alloue une lettre de secours libre), puis monte les partages via `New-PSDrive -Persist -Scope Global`.
5. **Déconnexion propre :**  
   Le script de déconnexion démonte les volumes, purge les sessions ouvertes vers le serveur (notamment le partage d'administration `\\serveur\IPC$`) et supprime les entrées du Gestionnaire d'identification Windows (`cmdkey.exe /delete:$server`) pour permettre une reconnexion immédiate sous une autre identité.
6. **Panneau d'administration :**  
   `Nas-Configuration.ps1` offre une interface centralisée permettant de configurer les adresses, importer/exporter des profils `.nasprofile`, lancer des diagnostics réseau et créer les 4 raccourcis correspondants sur le Bureau Windows.

---

## 3. Inventaire complet des fichiers

L'audit porte sur l'intégralité du dépôt racine `d:\Github\login-NAS-Windows` (6 fichiers hors métadonnées Git) :

| Fichier | Taille (octets) | Lignes | Type / Langage | Rôle principal |
| :--- | :--- | :--- | :--- | :--- |
| [`Connexion-NAS.ps1`](file:///d:/Github/login-NAS-Windows/Connexion-NAS.ps1) | 59 915 | 1 210 | Script PowerShell 5.1 / XAML WPF | Formulaire d'authentification, négociation SMB, montage des disques, détection des conflits de lettres, vérification de MAJ. |
| [`Deconnexion-NAS.ps1`](file:///d:/Github/login-NAS-Windows/Deconnexion-NAS.ps1) | 27 598 | 590 | Script PowerShell 5.1 / XAML WPF | Démontage ordonné des volumes H: et P:, coupure des sessions SMB, purge du cache d'identification Windows. |
| [`Nas-Configuration.ps1`](file:///d:/Github/login-NAS-Windows/Nas-Configuration.ps1) | 63 054 | 1 101 | Script PowerShell 5.1 / XAML WPF | Panneau de configuration principal : gestion des profils, tests de ports, création de raccourcis .lnk, import/export JSON. |
| [`Ouvrir-Espace-Personnel.ps1`](file:///d:/Github/login-NAS-Windows/Ouvrir-Espace-Personnel.ps1) | 25 595 | 545 | Script PowerShell 5.1 / XAML WPF | Raccourci intelligent ouvrant le dossier personnel dans l'Explorateur Windows, ou ouvrant la fenêtre de connexion si déconnecté. |
| [`config.json.example`](file:///d:/Github/login-NAS-Windows/config.json.example) | 385 | 21 | Fichier JSON | Schéma type de configuration de référence (serveur, partages, profils, thème, sécurité PIN). |
| [`README.txt`](file:///d:/Github/login-NAS-Windows/README.txt) | 1 745 | 18 | Texte brut UTF-8 | Documentation d'installation, consignes d'exécution en mode STA, explications de sécurité et crédits académiques. |

*Total du code audité : 3 485 lignes analysées.*

---

## 4. Analyse détaillée des fonctionnalités

### 4.1. Connexion et Montage Réseau (`Connexion-NAS.ps1`)
- **Détection d'état préalable :** Vérifie si les lettres de lecteurs sont déjà montées et pointent vers les bons partages. Si oui, affiche directement une popup de succès "Déjà connecté" avec compte à rebours et ouvre "Ce PC".
- **Déverrouillage par PIN :** Interface XAML dédiée bloquant l'accès au formulaire après 3 tentatives infructueuses de saisie du PIN.
- **Résolution dynamique des conflits de lettres de lecteurs :** Si la lettre demandée (ex: `H:`) est occupée par un disque local ou une clé USB, le script parcourt une liste de candidats (`M:`, `N:`, `R:`, `W:`, `Z:`, `X:`, `Y:`) pour trouver une lettre disponible.
- **Saisie sécurisée :** Champ mot de passe masqué avec bouton œil interactif permettant de basculer la visibilité (bascule entre `PasswordBox` et `TextBox`).
- **Prévention de l'erreur Windows 1219 :** Interroge `Get-SmbConnection` pour détecter si une session SMB existe déjà avec un nom d'utilisateur différent.
- **Montage hybride :** Utilise `net.exe use` pour nettoyer d'anciens liens obsolètes puis `New-PSDrive -Persist -Scope Global` avec `PSCredential`.

### 4.2. Déconnexion et Nettoyage de Session (`Deconnexion-NAS.ps1`)
- **Démontage sélectif :** Ne démonte que les lettres qui correspondent effectivement au serveur et aux partages cibles pour éviter de fermer des disques réseau tiers appartenant à l'utilisateur.
- **Démontage à deux niveaux :** Tentative via l'API PowerShell `Remove-SmbMapping -Force -UpdateProfile`, avec bascule de secours sur `net.exe use $drive /delete /y`.
- **Rupture des sessions SMB dormantes :** Suppression forcée des sessions réseau sur `\\$server\IPC$`, `\\$server\$HomeShare`, `\\$server\$PublicShare`.
- **Purge d'identifiants :** Commande `cmdkey.exe /delete:$server` pour effacer les jetons mis en cache dans le coffre Windows.

### 4.3. Navigation Rapide (`Ouvrir-Espace-Personnel.ps1`)
- **Contrôle de liaison :** Vérifie via `Get-NasDriveRemotePath` et `Test-NasDriveReady` que le lecteur personnel est physiquement joignable (test du port TCP 445 en 2000 ms + `Test-Path H:\`).
- **Lancement Explorer :** Ouvre directement `explorer.exe H:\`.
- **Rattrapage automatique :** Si le lecteur n'est pas prêt, affiche une popup avec bouton "Me connecter au NAS" qui chaîne directement vers `Connexion-NAS.ps1`.

### 4.4. Configuration et Administration (`Nas-Configuration.ps1`)
- **Navigation par onglets WPF :** Sidebar avec 4 vues dynamiques (Paramètres, Actions rapides, Raccourcis bureau, À propos).
- **Gestion des profils :** Prise en charge du profil actif et possibilité d'enregistrer plusieurs configurations NAS dans `config.json`.
- **Import / Export `.nasprofile` :** Sérialisation/Désérialisation JSON via boîtes de dialogue Windows Forms (`SaveFileDialog` / `OpenFileDialog`).
- **Gestionnaire de raccourcis .lnk :** Création via l'objet COM `WScript.Shell` de 4 raccourcis Bureau configurés avec des icônes extraites de `shell32.dll`.
- **Diagnostic intégré :** Test d'accès Internet (Google DNS 8.8.8.8:53), test SMB (port 445) et énumération de l'état des disques.
- **Surveillance de statut :** Pastille d'état réseau en temps réel ("NAS en ligne" / "NAS hors ligne").
- **Mise à jour automatique (rudimentaire) :** Lecture d'un fichier `version.txt` sur le partage public `\\$server\$PublicShare\MAJ`.

---

## 5. Architecture technique actuelle

### 5.1. Organisation et Découpage
Le projet actuel est conçu selon le paradigme de scripts autonomes ("self-contained scripts"). Chaque script contient à la fois sa propre logique métier, sa gestion d'erreurs, sa configuration de repli, ses appels Win32, et ses interfaces XAML.

### 5.2. Schéma des Données et Stockage
Les données sont stockées de façon redondante à deux emplacements système :
1. **Fichier JSON :** `%LOCALAPPDATA%\NAS-Connecteur\config.json`
   - Structure :
     - `SchemaVersion` (entier)
     - `ActiveProfile` (chaîne)
     - `Profiles` (tableau d'objets : `Name`, `Server`, `HomeShare`, `HomeDrive`, `PublicShare`, `PublicDrive`)
     - `Security` (`RequirePin`, `PinHash`, `PinSalt`)
     - `Theme` (`Auto`, `Light`, `Dark`)
     - `LastUpdated` (horodatage ISO 8601)
2. **Registre Windows :** `HKCU:\Software\NAS-Server-Connector`
   - Clés créées : `Server`, `LastServer`, `HomeShare`, `HomeDrive`, `PublicShare`, `PublicDrive`, `Username`.
3. **Journal d'événements :** `%LOCALAPPDATA%\NAS-Connecteur\nas.log`
   - Fichier texte avec rotation automatique à 300 Ko vers `nas.log.bak`.

---

## 6. Technologies et dépendances utilisées

| Composant | Technologie actuelle | Remarques d'architecture |
| :--- | :--- | :--- |
| **Moteur d'exécution** | Windows PowerShell 5.1 (`powershell.exe`) | Dépend du framework .NET Framework 4.x préinstallé sur Windows. |
| **Moteur graphique (UI)** | WPF (Windows Presentation Foundation) | Généré par désérialisation dynamique de chaînes XAML via `[Windows.Markup.XamlReader]::Load()`. |
| **API Bas-niveau** | P/Invoke C# (`user32.dll`) | Compilation à la volée via `Add-Type` (`SetForegroundWindow`, `ShowWindow`). |
| **Réseau / SMB** | `System.Net.Sockets.TcpClient` + Module `SmbShare` | Évaluation des connexions TCP brutes et commandes SMB Windows 10/11. |
| **Interopérabilité COM** | `WScript.Shell` (Windows Script Host) | Utilisé exclusivement pour la manipulation des fichiers `.lnk` sur le Bureau. |
| **Boîtes de dialogue** | `System.Windows.Forms` | Utilisé ponctuellement pour `OpenFileDialog` / `SaveFileDialog` et message fatal de repli. |
| **Système de fichiers** | Providers natifs PowerShell (`Microsoft.PowerShell.Core\FileSystem`) | Manipulation des chemins via syntaxe littérale `-LiteralPath`. |

---

## 7. Analyse de sécurité

### 7.1. Points Positifs de Sécurité
- **Pas de stockage de mots de passe :** Aucun mot de passe n'est enregistré dans les fichiers de configuration, ni dans le registre, ni dans les logs.
- **Assainissement strict des journaux (`Write-NasLog`) :** Les chaînes sensibles contenant `password`, `pwd`, `secret`, etc. sont systématiquement masquées par une expression régulière (`[MASQUÉ]`).
- **Verrouillage NTFS du dossier de configuration :** Lors de la création du dossier `%LOCALAPPDATA%\NAS-Connecteur`, l'héritage NTFS est désactivé et l'accès est exclusivement attribué à l'utilisateur courant et à `SYSTEM`.
- **Hachage du PIN :** Le code PIN est haché avec SHA-256 avant stockage.

### 7.2. Faiblesses et Risques de Sécurité Identifiés
- **Sel cryptographique statique et public :** La valeur de sel par défaut est codée en dur dans les scripts (`'NAS-PRO-SALT-2026'`). Tout attaquant ayant accès à `config.json` peut facilement exécuter une attaque par dictionnaire ou force brute contre le hash du PIN (un PIN étant généralement composé de 4 à 8 chiffres).
- **Contournement trivial du contrôle PIN :** Le PIN n'est vérifié que par la couche graphique du script PowerShell. L'utilisateur ou un script malveillant peut simplement ouvrir l'Explorateur Windows, mapper le lecteur directement ou passer `"RequirePin": false` dans `config.json`.
- **Vulnérabilité d'exécution de code à distance (RCE) via la mise à jour automatique :**  
  La fonction `Check-NasAutoUpdate` télécharge et écrase les scripts locaux depuis `\\$NasServer\$NasPublicShare\MAJ\` sans aucune signature numérique Authenticode ni vérification d'empreinte SHA-256. Un attaquant sur le réseau local effectuant du spoofing ARP/DNS ou ayant accès en écriture au partage public du NAS pourrait injecter un script malveillant qui s'exécutera automatiquement sur le poste client avec le paramètre `-ExecutionPolicy Bypass`.
- **Passage de paramètres non sécurisés en mémoire :** Le mot de passe reste sous forme de chaîne `[string]` managée temporairement avant d'être converti en `SecureString`, ce qui le laisse vulnérable à une lecture mémoire (dump mémoire du processus `powershell.exe`).
- **Contournement de la politique d'exécution (`ExecutionPolicy Bypass`) :** Tous les raccourcis et mécanismes de relance forcent `-ExecutionPolicy Bypass`. Dans un environnement professionnel durci (GPO d'entreprise, AppLocker, Device Guard), ces lancements peuvent être bloqués.

---

## 8. Problèmes et anomalies identifiés

Le tableau suivant répertorie avec précision l'ensemble des anomalies détectées lors de l'analyse du code source :

| ID | Fichier & Emplacement | Description de l'anomalie | Impact technique | Priorité |
| :---: | :--- | :--- | :--- | :---: |
| **BUG-01** | `Connexion-NAS.ps1`<br>(Lignes 1074-1080) | **Variables `$hReady` et `$pReady` non définies :** Dans la définition de `$plan`, les clés `Ready = $hReady` et `Ready = $pReady` utilisent des variables qui n'ont jamais été déclarées ni initialisées dans ce bloc. | La condition `if ($item.Ready) { continue }` est inopérante (toujours faux), forçant une réévaluation systématique. | **Haute** |
| **BUG-02** | `Connexion-NAS.ps1`<br>(Lignes 1075-1076) | **Incohérence sur la clé `Mapped` :** La ligne 1075 utilise `Mapped = [bool]$hPath` (chaîne brute), tandis que la ligne 1076 utilise `Mapped = [bool]$pOurs` (booléen validé). | Comportement asymétrique lors de la déconnexion préalable d'un lecteur public vs privé. | **Moyenne** |
| **BUG-03** | `Connexion-NAS.ps1`<br>(Lignes 738-755) | **Vérification MAJ bloquante / non authentifiée :** `Check-NasAutoUpdate` tente d'accéder au partage SMB `\\$NasServer\$NasPublicShare\MAJ` avant que l'utilisateur ne soit authentifié. | Si le partage public nécessite une authentification ou si le NAS est éteint, cela déclenche une erreur silencieuse ou retarde l'affichage de la fenêtre. | **Moyenne** |
| **BUG-04** | `Connexion-NAS.ps1`<br>(Ligne 766) | **Mise à jour incomplète de la suite :** La liste `$scriptNames` dans la mise à jour ne contient pas `Nas-Configuration.ps1`. | Le panneau de configuration ne sera jamais mis à jour par le mécanisme automatique. | **Moyenne** |
| **BUG-05** | `Nas-Configuration.ps1`<br>(Ligne 748) | **Thème sombre cassé / incomplet :** Le script tente d'appliquer le thème sombre en modifiant uniquement la couleur de fond de la fenêtre racine, sans mettre à jour les conteneurs enfants (`Border`), les `TextBox`, les `TextBlock` ni les boutons, rendant le texte noir illisible sur fond sombre. | Dégradation visuelle majeure lorsque Windows est en mode sombre. | **Basse** |
| **BUG-06** | `Ouvrir-Espace-Personnel.ps1`<br>(Lignes 517-521) | **Conflit de lettre de secours ignoré :** Si `Connexion-NAS.ps1` a dû monter le partage personnel sur `M:` en raison d'un conflit sur `H:`, `Ouvrir-Espace-Personnel.ps1` teste toujours `H:` et conclut à tort que l'espace est inaccessible. | Impossibilité d'ouvrir l'espace personnel via le raccourci si une lettre alternative a été allouée. | **Moyenne** |
| **ARCH-01** | Tous les fichiers `.ps1` | **Duplication massive de code (Code Smelling) :** Plus de 2 000 lignes de code (fonctions d'aide, P/Invoke, XAML complet des popups, gestion des logs) sont dupliquées à l'identique dans 4 fichiers distincts. | Tout correctif appliqué à un fichier doit être recopié manuellement dans les 3 autres. Risque élevé de désynchronisation. | **Critique** |
| **PERF-01** | Tous les fichiers `.ps1` | **Compilation C# à chaque exécution (`Add-Type`) :** L'appel à `Add-Type @"using System; ... "@` compile du code C# via `csc.exe` à chaque ouverture de script. | Latence de 500 ms à 2 secondes au démarrage de chaque script et création continue de fichiers temporaires dans `%TEMP%`. | **Moyenne** |
| **PERF-02** | Tous les fichiers `.ps1` | **Exécution synchrone bloquant l'interface WPF :** Bien que `Dispatcher.Invoke` soit appelé pour forcer le rafraîchissement, les tests réseau (`Test-NasPort`, `net.exe`) s'exécutent sur le thread d'UI principal. | Saccades et freeze momentané de la fenêtre ("Ne répond pas") en cas de lenteur réseau ou de timeout SMB. | **Moyenne** |

---

## 9. Points forts du projet

Malgré son format actuel de script PowerShell, le projet démontre une maturité fonctionnelle et une attention aux détails techniques remarquables :
1. **Design UI très soigné :** Les interfaces XAML proposent une esthétique moderne et épurée (angles arrondis, ombres portées douces, icônes Segoe MDL2/Fluent, palette Tailwind CSS), très supérieure aux formulaires Windows Forms classiques.
2. **Animation interactive du compte à rebours :** L'implémentation de `DispatcherTimer` combiné avec `ScaleTransform` et `DoubleAnimation` pour le décompte des secondes et la barre de progression apporte une expérience utilisateur vivante et professionnelle.
3. **Robustesse face aux blocages SMB :** L'utilisation de pré-tests TCP via `System.Net.Sockets.TcpClient` avec timeouts courts (1 à 3 secondes) avant d'appeler les commandes SMB évite les gels de 30 secondes caractéristiques des commandes Windows lorsque la cible réseau est absente.
4. **Gestion chirurgicale de la déconnexion :** Le script résout parfaitement la problématique complexe de la mise en cache des identifiants Windows (erreur 1219) via le démontage de `IPC$` et l'appel à `cmdkey.exe`.
5. **Gestion dynamique des conflits :** Le mécanisme d'allocation automatique d'une lettre de secours (`M:`, `N:`, `R:`, etc.) en cas d'occupation du lecteur est une fonctionnalité à forte valeur ajoutée.
6. **Journalisation sécurisée et robuste :** Rotation automatique de logs, masquage des mots de passe par regex et protection stricte des permissions NTFS sur le dossier de stockage.

---

## 10. Limites de l'architecture actuelle

1. **Dépendance totale à l'environnement PowerShell :**
   - Le lancement nécessite `powershell.exe`, ce qui entraîne l'apparition fugitive d'une console noire avant que `-WindowStyle Hidden` ne prenne effet.
   - Fortement sensible aux politiques d'entreprise (`ExecutionPolicy Restricted`, blocage PowerShell pour les utilisateurs standards).
2. **Absence de packaging unifié :**
   - La suite est constituée de 4 scripts séparés disséminés dans un dossier, au lieu d'un exécutable unique.
   - Les raccourcis Bureau pointent vers des chemins absolus (`$PSScriptRoot`), rendant le système cassé si l'utilisateur déplace le dossier source.
3. **Absence d'intégration dans la zone de notification (System Tray) :**
   - Le programme ne tourne pas en arrière-plan ; il s'exécute, monte les disques et se termine. Impossible de surveiller en temps réel l'état de la connexion ou de reconnecter automatiquement les disques après une mise en veille ou un changement de réseau Wi-Fi.
4. **Maintenabilité critique :**
   - Toute modification de la charte graphique ou du moteur réseau exige d'éditer manuellement 4 fichiers distincts totalisant 3 500 lignes.
5. **Mode sombre non fonctionnel :**
   - L'adaptation dynamique au thème Windows nécessite des liaisons de données (`Bindings`) et des styles dynamiques (`DynamicResource`), impossibles à gérer proprement dans de simples scripts procéduraux.

---

## 11. Recommandations techniques

Pour transformer ce prototype avancé en un logiciel Windows de niveau professionnel, commercialisable ou déployable en parc d'entreprise :

1. **Abandonner le script PowerShell monolithique au profit d'un binaire C# .NET natif.**
2. **Adopter l'architecture moderne Microsoft .NET 8 / .NET 9 LTS.**
3. **Utiliser une bibliothèque UI moderne :**
   - Option privilégiée : **WPF avec .NET 8/9** enrichi de **WPF-UI** ou **ModernWpf**, permettant de bénéficier du design Fluent Windows 11 (effets Mica/Acrylic, coins arrondis natifs, bascule automatique Clair/Sombre, support complet de Windows 10 et Windows 11).
   - Alternative : **WinUI 3 (Windows App SDK)**, mais plus contraignante pour le déploiement sur d'anciennes versions de Windows 10.
4. **Remplacer les appels `net.exe` par l'API Win32 standard :**
   - Utiliser `WNetAddConnection2` et `WNetCancelConnection2` (bibliothèque système `mpr.dll`). Ces API C# natives sont 10 fois plus rapides, n'ouvrent aucun sous-processus et renvoient des codes d'erreur précis (Win32 Error Codes).
5. **Programmation 100% Asynchrone (`async` / `await`) :**
   - Les tests de ping, la vérification SMB et les montages de disques doivent impérativement s'exécuter sur un thread de travail (`Task.Run`), garantissant 60 FPS constants et zéro saccade sur l'interface graphique.
6. **Passer à une architecture logicielle MVVM (Model-View-ViewModel) :**
   - Découpler totalement la logique métier (Services SMB, Configuration, Diagnostic) de la vue graphique.

---

## 12. Proposition d'architecture pour le futur logiciel Windows

### 12.1. Arborescence du Projet C# Recommandée

```
NasConnector.sln
│
├── src/
│   ├── NasConnector.App/                # Point d'entrée exécutable (WPF .NET 8)
│   │   ├── Assets/                      # Icônes (.ico, .svg), polices, branding
│   │   ├── Views/                       # Fenêtres et contrôles XAML
│   │   │   ├── MainWindow.xaml          # Tableau de bord principal (Sidebar + Navigation)
│   │   │   ├── LoginDialog.xaml         # Boîte de connexion modale
│   │   │   ├── PinDialog.xaml           # Déverrouillage par code PIN
│   │   │   ├── NotificationPopup.xaml   # Popups modernes de notification
│   │   │   └── TrayIconView.xaml        # Menu contextuel dans la zone de notification
│   │   ├── ViewModels/                  # Logique de présentation (MVVM CommunityToolkit)
│   │   │   ├── MainViewModel.cs
│   │   │   ├── LoginViewModel.cs
│   │   │   ├── SettingsViewModel.cs
│   │   │   └── DiagnosticsViewModel.cs
│   │   ├── App.xaml / App.xaml.cs       # Cycle de vie, injection de dépendances
│   │   └── Program.cs                   # Single instance mutex, gestion UAC
│   │
│   ├── NasConnector.Core/               # Bibliothèque métier (netstandard2.0 ou .NET 8)
│   │   ├── Models/                      # Modèles de données
│   │   │   ├── NasProfile.cs
│   │   │   ├── AppConfig.cs
│   │   │   └── DiagnosticReport.cs
│   │   ├── Services/                    # Interfaces et implémentations de services
│   │   │   ├── ISmbService.cs           # Montage, démontage, détection SMB
│   │   │   ├── IConfigService.cs        # Lecture/écriture JSON avec chiffrement DPAPI
│   │   │   ├── INetworkDiagnostics.cs   # Tests TCP, détection de carte réseau
│   │   │   ├── ICredentialService.cs    # Windows Credential Manager natif
│   │   │   └── IUpdateService.cs        # Vérification MAJ HTTPS / SHA-256
│   │   └── Native/                      # Wrappers P/Invoke Win32 propres
│   │       ├── Mpr.cs                   # WNetAddConnection2, WNetCancelConnection2
│   │       ├── User32.cs                # Gestion des fenêtres et premier plan
│   │       └── Shell32.cs               # Raccourcis et shell folders
│   │
│   └── NasConnector.Installer/          # Projet d'installation (Inno Setup ou WiX)
│       └── setup.iss                    # Script d'installation propre (Start menu, Desktop, Registry)
```

### 12.2. Composants Clés de la Nouvelle Architecture

1. **Instance Unique (`Single Instance Mutex`) :**
   Empêche le lancement de plusieurs instances concurrentes. Si l'application est déjà lancée, une nouvelle exécution réactive simplement la fenêtre existante au premier plan.
2. **Minimisation dans la barre des tâches (`System Tray Icon`) :**
   Une icône discrète en bas à droite de l'écran Windows permet de :
   - Voir d'un coup d'œil l'état de la connexion (icône verte = connecté, grise = déconnecté, rouge = hors ligne).
   - Cliquer pour ouvrir instantanément l'Espace Personnel ou l'Espace Public.
   - Se déconnecter en un clic sans ouvrir de fenêtre complexe.
3. **Sécurité renforcée avec l'API Windows DPAPI :**
   Si l'utilisateur choisit de mémoriser ses identifiants, ils seront protégés par l'API `CryptProtectData` (DPAPI) propre à la session Windows de l'utilisateur, et non stockés en texte clair.
4. **Gestion des droits administrateur (UAC) :**
   L'application s'exécute avec les privilèges d'un utilisateur standard (`asInvoker`). Aucune élévation UAC n'est requise pour monter un lecteur réseau de session utilisateur (ce qui évite le bug classique de Windows où un lecteur monté en admin n'est pas visible dans l'Explorateur standard).

---

## 13. Liste des améliorations envisageables

### Fonctionnalités Métier & Réseau
- **Reconnexion automatique intelligente :** Détection automatique des changements d'état réseau (passage du Wi-Fi à l'Ethernet, réveil après mise en veille) et reconnexion automatique en arrière-plan.
- **Affichage réel de la jauge de quota :** Appel WMI ou `GetDiskFreeSpaceEx` sur le lecteur monté pour afficher dans l'application une jauge visuelle de l'espace disque disponible sur l'Espace Personnel et Public (mentionné dans le `README.txt` initial mais non implémenté).
- **Prise en charge de multiples profils actifs :** Permettre d'enregistrer et de basculer en un clic entre le "NAS École", le "NAS Entreprise / Stage", et le "NAS Domicile".
- **Détection automatique de présence réseau (mDNS / NetBIOS) :** Scan local automatique pour détecter l'adresse IP du NAS sans que l'étudiant ou le technicien n'ait à la saisir manuellement.

### Interface & Expérience Utilisateur
- **Thème Fluent Design dynamique :** Support natif du Dark / Light mode avec suivi en direct des préférences de Windows.
- **Notifications Toast Windows 10/11 natives :** Utilisation des notifications de l'OS plutôt que de simples fenêtres popups sans cadre.
- **Accessibilité :** Support complet de la navigation au clavier (Tabulations, raccourcis, lecteurs d'écran).

### Déploiement & Maintenance
- **Installateur unique professionnel (`Setup.exe` ou `.msi`) :**
  - Installation par machine (`Program Files`) ou par utilisateur (`AppData\Local\Programs`).
  - Déploiement silencieux pour les administrateurs de parc informatique via commande : `NasConnectorSetup.exe /VERYSILENT /SUPPRESSMSGBOXES`.
- **Moteur de mise à jour sécurisé :** Recherche de releases via GitHub API ou point de distribution HTTPS, avec signature numérique et contrôle de hash SHA-256 avant application.

---

## 14. Feuille de route prévisionnelle de développement

Voici le planning structuré en 5 phases pour mener à bien la transformation complète :

```
Phase 1 : Socle Technique & Core Engine (C# / Win32)
   │
   ▼
Phase 2 : Interface Utilisateur & Intégration Fluent (WPF / XAML)
   │
   ▼
Phase 3 : Fonctionnalités Avancées & Résilience (Tray, Quotas, Profils)
   │
   ▼
Phase 4 : Tests, Sécurité & Validation Qualité
   │
   ▼
Phase 5 : Packaging, Déploiement & Documentation
```

### Phase 1 : Socle Technique & Core Engine (Durée estimée : 1 à 2 semaines)
- Initialisation de la solution .NET 8 / 9 avec séparation nette (`Core` et `App`).
- Développement du service de connexion SMB basé sur l'API Win32 `mpr.dll` (`WNetAddConnection2`, `WNetCancelConnection2`).
- Implémentation du service de configuration JSON sécurisé avec DPAPI.
- Tests unitaires et d'intégration pour les diagnostics réseau (TCP 445, DNS) et la gestion des conflits de lettres de lecteurs.

### Phase 2 : Interface Utilisateur & Intégration Fluent (Durée estimée : 2 semaines)
- Conception de la fenêtre principale avec Sidebar de navigation (WPF-UI / Fluent Design).
- Création de la boîte de dialogue de connexion avec champ mot de passe moderne et mémorisation sécurisée.
- Implémentation du système de notification visuelle et du compte à rebours animé.
- Support natif et complet des modes Clair et Sombre.

### Phase 3 : Fonctionnalités Avancées & Résilience (Durée estimée : 1 à 2 semaines)
- Intégration dans la barre des tâches (Tray Icon) avec menu contextuel et surveillance d'état en temps réel.
- Implémentation de la jauge de quota disque (Espace libre / total).
- Module d'import/export de profils avec validation de schéma.
- Gestion du déverrouillage PIN renforcé (dérivation de clé PBKDF2 / Argon2id).

### Phase 4 : Tests, Sécurité & Durcissement (Durée estimée : 1 semaine)
- Tests de non-régression sur environnements variés : Windows 10 (21H2/22H2) et Windows 11 (22H2/23H2/24H2).
- Tests sous profil utilisateur restreint (non administrateur).
- Simulation de coupures réseau brutales et de mises en veille pour valider la robustesse.
- Analyse statique de code et revue de sécurité.

### Phase 5 : Packaging & Déploiement (Durée estimée : 1 semaine)
- Création du script d'installation Inno Setup (génération d'un installateur binaire autonome `Setup.exe` d'environ 5 à 15 Mo avec .NET auto-inclus ou framework-dependent).
- Intégration des raccourcis Bureau, Menu Démarrer et désinstallateur propre.
- Rédaction de la documentation utilisateur finale et du guide de déploiement pour administrateurs réseau.

---

## Conclusion de l'audit

Le projet existant `login-NAS-Windows` dispose d'une **excellente base fonctionnelle**, d'une ergonomie bien pensée et d'une maîtrise remarquable des problématiques réseau spécifiques à l'environnement Windows SMB.  
Néanmoins, son implémentation actuelle sous forme de scripts PowerShell monolithiques dupliqués bride son potentiel, crée des risques de sécurité et de maintenance, et ne peut offrir la fluidité ni la robustesse d'une véritable application de bureau.

La transition vers une application moderne **C# .NET 8/9 avec interface WPF/Fluent** permettra d'éliminer 100% des dépendances fragiles, de décupler les performances et d'offrir une solution logicielle pérenne, sécurisée et professionnelle.

