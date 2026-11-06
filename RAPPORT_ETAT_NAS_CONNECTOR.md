# RAPPORT D'ETAT NAS CONNECTOR

Date de l'analyse : 2026-11-04

Note ulterieure : ce rapport decrit l'etat observe le 4 novembre 2026. Les anciens fichiers de la racine sont archives dans `Backup/` et ne font plus partie de l'application. La publication se fait par `packaging/build-and-publish.cmd -Confirm`, qui appelle `dotnet` puis Inno Setup.

## 1. Etat Git observe

### Branche active
- Branche : `main`
- Suivi distant : `origin/main`
- Preuve : `git status --short --branch` a retourne `## main...origin/main`

### Changements locaux observes
- Fichiers suivis supprimes a la racine :
  - `Connexion-NAS.ps1`
  - `Deconnexion-NAS.ps1`
  - `Nas-Configuration.ps1`
  - `Ouvrir-Espace-Personnel.ps1`
  - `README.txt`
  - `config.json.example`
- Nouveaux elements non suivis :
  - `Backup/`
  - `Directory.Build.props`
  - `NasConnector.sln`
  - `docs/`
  - `packaging/`
  - `src/`
  - `tests/`
- Aucun fichier suivi n'a ete observe comme modifie en place ; l'etat visible est surtout un remplacement des scripts historiques suivis par une nouvelle solution `.NET/WPF` actuellement non suivie.

### Fichiers suivis par Git au moment de l'audit
`git ls-files` ne retourne que les 6 fichiers historiques ci-dessus. En l'etat, toute l'implementation C# de NAS Connector n'est pas encore suivie par Git.

### Consignes et documentation du depot
- `AGENTS.md` : absent
- Documentation technique presente mais non suivie :
  - `docs/ARCHITECTURE.md`
  - `docs/COMPILATION.md`
  - `docs/MIGRATION.md`
  - `docs/UTILISATION.md`
- Documentation historique :
  - `Backup/README.txt`

Conclusion Git : le depot contient une nouvelle base applicative substantielle, mais elle ressemble a un chantier non encore integre dans l'historique Git.

## 2. Structure observee du depot

### Racine
- `NasConnector.sln`
- `Directory.Build.props`
- `src/`
- `tests/`
- `packaging/`
- `docs/`
- `Backup/`

### Projets C#
- `src/NasConnector.Core/NasConnector.Core.csproj`
- `src/NasConnector.Infrastructure/NasConnector.Infrastructure.csproj`
- `src/NasConnector.App/NasConnector.App.csproj`
- `tests/NasConnector.Core.Tests/NasConnector.Core.Tests.csproj`
- `tests/NasConnector.Infrastructure.Tests/NasConnector.Infrastructure.Tests.csproj`

### Packaging / publication
- `packaging/build-and-publish.ps1`
- `packaging/InnoSetup/NasConnector-Setup.iss`

### Ressources / assets
- `src/NasConnector.App/app.manifest`
- Aucune icone `.ico` dediee n'a ete trouvee dans le depot
- Aucune licence tierce ou fichier `LICENSE`, `NOTICE`, `THIRD-PARTY`, `global.json`, `nuget.config` ou `packages.lock.json` n'a ete trouve

## 3. Inventaire des composants

| Composant | Role observe | Etat |
|---|---|---|
| `NasConnector.sln` | Solution Visual Studio regroupant 5 projets | Implemente |
| `src/NasConnector.Core` | Modeles, interfaces et utilitaires metier | Implemente |
| `src/NasConnector.Infrastructure` | SMB Win32, Credential Manager, stockage JSON, diagnostics, logs, migration | Implemente |
| `src/NasConnector.App` | Application WPF MVVM avec navigation laterale | Implemente mais non verifie |
| `tests/NasConnector.Core.Tests` | Tests unitaires utilitaires / serialisation / sanitization | Implemente mais non verifie |
| `tests/NasConnector.Infrastructure.Tests` | Tests migration et Credential Manager isole | Implemente mais non verifie |
| `docs/*.md` | Documentation architecture, usage, compilation, migration | Implemente mais non verifie |
| `packaging/build-and-publish.ps1` | Script de publication `win-x64` | Implemente mais non verifie |
| `packaging/InnoSetup/NasConnector-Setup.iss` | Installateur Inno Setup | Implemente mais non verifie |
| Icone applicative dediee | Branding WPF / tray / installateur | Absente |
| Gestionnaire de dependances verrouille (`global.json`, lock files) | Reproductibilite outillage | Absent |
| Fichier de licence / tiers | Traçabilite legale des dependances | Absent |

### Detail par couche

#### Solution et projets
- Tous les projets ciblent `net10.0-windows10.0.19041.0`
  - Preuves :
    - `src/NasConnector.App/NasConnector.App.csproj`
    - `src/NasConnector.Core/NasConnector.Core.csproj`
    - `src/NasConnector.Infrastructure/NasConnector.Infrastructure.csproj`
    - projets de tests
- `Directory.Build.props` definit `Nullable`, `ImplicitUsings`, `LangVersion=latest`, version `1.0.0`
- Etat : implemente
- Risque : absence de `global.json`, donc aucune version SDK n'est epinglee

#### WPF / navigation / UI
- Vues presentes :
  - `MainWindow`, `DashboardView`, `ProfilesView`, `DiagnosticsView`, `SettingsView`, `AboutView`, `ConnectDialog`, `MigrationDialog`
- ViewModels presents :
  - `MainViewModel`, `DashboardViewModel`, `ProfilesViewModel`, `DiagnosticsViewModel`, `SettingsViewModel`, `AboutViewModel`, `ConnectDialogViewModel`, `MigrationViewModel`
- Services UI :
  - `ThemeManager`, `TrayIconManager`
- Etat : implemente mais non verifie
- Risque fort : blocages de compilation confirmes dans les commandes MVVM (voir constats confirmes)

#### Modeles et regles metier
- Modeles :
  - `NasProfile`, `ShareMapping`, `AppSettings`, `ActiveSessionState`, `LegacyConfiguration`, `DiagnosticReport`, `DriveCapacityInfo`
- Utilitaires :
  - `DriveLetterHelper`, `ServerAddressValidator`, `LogSanitizer`
- Etat : implemente

#### Services SMB / Windows / stockage / logs
- SMB Win32 :
  - `Win32SmbService`
  - P/Invoke : `MprNative`, `Kernel32Native`, `Advapi32Native`, `NativeErrorCodes`
- Stockage :
  - `JsonProfileRepository`
  - `CredentialVault`
  - `MigrationService`
  - `FileLoggerService`
- Diagnostics :
  - `NetworkDiagnosticService`
  - `DriveCapacityService`
- Etat : implemente mais non verifie

#### Tests
- Tests presents :
  - `DriveLetterHelperTests`
  - `ServerAddressValidatorTests`
  - `ProfileSerializationTests`
  - `LogSanitizerTests`
  - `MigrationServiceTests`
  - `IsolatedCredentialTests`
- Etat : implemente mais non verifie
- Important : aucun test n'a ete execute pendant cet audit

#### Packaging / installation
- Publication :
  - `packaging/build-and-publish.ps1`
- Installateur :
  - `packaging/InnoSetup/NasConnector-Setup.iss`
- Etat : implemente mais non verifie

## 4. Couverture des fonctionnalites

| Exigence | Statut | Fichiers / symboles | Preuve concrete | Lacunes / risques |
|---|---|---|---|---|
| Gestion de plusieurs profils NAS | Partiel | `ProfilesViewModel`, `NasProfile`, `JsonProfileRepository` | `ProfilesViewModel` expose ajout, duplication, suppression, defaut, import/export (`src/NasConnector.App/ViewModels/ProfilesViewModel.cs:48-56`, `:122`, `:135`, `:216`, `:270`, `:280`) | Fonction presente, mais la base applicative a des blocages de compilation. Aucun test de cycle UI/profils. |
| Configuration utilisateur serveur / partages / lettres | Partiel | `ProfilesView.xaml`, `ProfilesViewModel`, `NasProfile`, `ShareMapping` | Champs d'edition serveur + partages + lettres dans `ProfilesView.xaml`; validation des lettres dans `ProfilesViewModel.cs:183-198` | Le profil cree par defaut injecte des valeurs codees en dur (`home`, `Public`, `H:`, `P:`, `MNRWZXY`) dans `ProfilesViewModel.cs:106-114`. |
| Connexion SMB | Partiel | `Win32SmbService.ConnectProfileAsync` | Appel Win32 `WNetAddConnection2W_Secure` dans `src/NasConnector.Infrastructure/Smb/Win32SmbService.cs:164` | Non verifie en execution. La session resultante n'est pas correctement reportee dans `ActiveSessionState`. |
| Deconnexion SMB | Partiel | `Win32SmbService.DisconnectProfileAsync`, `MainViewModel.ExecuteDisconnectAsync` | Appel `WNetCancelConnection2W` dans `Win32SmbService.cs:266`; orchestration dans `MainViewModel.cs:171-204` | Protection insuffisante contre les partages tiers du meme serveur : verification au niveau serveur, pas du partage exact. |
| Protection contre ecrasement / deconnexion de lecteurs tiers | Partiel | `Win32SmbService.IsLocalDrive`, `DisconnectProfileAsync` | Refus des volumes locaux `Win32SmbService.cs:242-245` ; comparaison serveur `:256-259` | Defaut confirme : si le lecteur pointe vers un autre partage du meme serveur, la deconnexion reste autorisee. |
| Gestion erreur 1219 | Partiel | `NativeErrorCodes`, `Win32SmbService`, `ConnectDialogViewModel` | Detection `ERROR_SESSION_CREDENTIAL_CONFLICT` dans `Win32SmbService.cs:181-187`; UI de resolution dans `ConnectDialogViewModel.cs:210-224` | La fermeture cible `\\serveur\\IPC$` et `\\serveur` avec force (`Win32SmbService.cs:305-312`), sans enumeration des connexions ni filtrage par profil. Peut impacter d'autres connexions au meme serveur. |
| Memorisation facultative des identifiants | Partiel | `ConnectDialogViewModel`, `CredentialVault` | Cases a cocher dans `ConnectDialog.xaml`; `SaveCredential/DeleteCredential` dans `ConnectDialogViewModel.cs:165-171`; Credential Manager via `CredentialVault.cs:36-43`, `:63`, `:103` | Fonction codee, non verifiee. Le nom d'utilisateur est stocke dans `profiles.json` via `RememberedUsername`, donc separe du mot de passe mais pas du tout du secret principal. |
| Stockage de la configuration | Termine | `JsonProfileRepository`, `AppSettings` | Fichiers `profiles.json`, `settings.json`, `backups` dans `JsonProfileRepository.cs:34-36` | Schema present (`AppSettings.SchemaVersion`), mais aucune migration de schema du nouveau format n'est implemente. |
| Migration avec sauvegarde et retour arriere | Partiel | `MigrationService`, `SettingsViewModel`, `JsonProfileRepository` | Sauvegarde legacy `config_legacy_backup_*.json` (`MigrationService.cs:118-123`) ; restauration `RestoreBackupAsync` (`JsonProfileRepository.cs:174-181`) | La migration fusionne par nom et ecrit directement les profils (`MigrationService.cs:145`) sans previsualisation de diff detaillee. La restauration remplace `profiles.json` par copie directe. |
| Import / export sans secrets | Partiel | `JsonProfileRepository.ExportProfileAsync`, `ImportProfileAsync` | Export nettoie `RememberedUsername` (`JsonProfileRepository.cs:117-124`) ; import regenere `Id` et vide `RememberedUsername` (`:128-146`) | Aucun mot de passe n'est exporte, mais absence de test d'export complet. |
| Interface avec navigation, parametres et themes | Partiel | `MainWindow.xaml`, `App.xaml`, `ThemeManager`, `SettingsViewModel` | Sidebar dans `MainWindow.xaml`; theming dynamique dans `ThemeManager.cs`; parametres dans `SettingsView.xaml` | Theme code, non verifie. `ShowDriveCapacityInfo` existe en parametre mais n'est pas utilise pour masquer la capacite dans le dashboard. |
| Icone de zone de notification | Partiel | `TrayIconManager`, `MainWindow.xaml.cs` | `NotifyIcon` cree dans `TrayIconManager.cs:24-37` | Utilise `SystemIcons.Application` (`TrayIconManager.cs:32`) au lieu d'une icone projet. Le bouton "Quitter" du tray est vraisemblablement casse (voir constats confirmes). |
| Diagnostics reseau | Partiel | `NetworkDiagnosticService`, `DiagnosticsViewModel`, `DiagnosticsView.xaml` | Tests reseau, DNS, port 445 et lecteurs dans `NetworkDiagnosticService.cs` ; copie du rapport dans `DiagnosticsViewModel.cs:111-125` | Pas de bouton d'annulation expose dans l'UI. Le diagnostic teste aussi `8.8.8.8:53`, ce qui depasse le strict besoin NAS et peut produire des resultats parasites en entreprise. |
| Affichage indicatif de capacite | Partiel | `DriveCapacityService`, `DriveCapacityInfo`, `DashboardView.xaml` | Libelle `Capacite du volume partage (indicatif)` dans `DriveCapacityInfo.DisplayTitle`; affichage dans `DashboardView.xaml` | Non verifie. Peut encore bloquer l'UI car calcule synchronement dans `DashboardViewModel.UpdateDriveCards`. |
| Journaux sans secrets | Partiel | `FileLoggerService`, `LogSanitizer`, `ConnectDialogViewModel`, `Win32SmbService` | Sanitization par regex (`LogSanitizer.cs`) ; application dans `FileLoggerService.Log` | Les mots de passe semblent masques, mais le nom d'utilisateur est journalise en clair dans `Win32SmbService` (`"utilisateur: {username}"`). |
| Tests | Partiel | `tests/*` | Presence de 6 fichiers de tests couvrant utilitaires, serialisation, migration, coffre | Aucun test SMB, UI, tray, publication ou installateur. Aucun test execute pendant cet audit. |
| Installation / desinstallation / publication | Partiel | `build-and-publish.ps1`, `NasConnector-Setup.iss` | Publication `win-x64` et Inno Setup definis | Non verifie. Le script de publication supprime `publish\\win-x64` s'il existe. Pas d'icone installee dediee. |

## 5. Constats confirmes avec preuves

### 5.1. Blocages de compilation WPF/MVVM confirmes
1. `RelayCommand` n'est pas generique, mais le code utilise `RelayCommand<NavigationSection>` et `RelayCommand<ShareMapping>`.
   - Preuves :
     - declaration non generique : `src/NasConnector.App/ViewModels/RelayCommand.cs:5`
     - usages generiques :
       - `src/NasConnector.App/ViewModels/MainViewModel.cs:61`
       - `src/NasConnector.App/ViewModels/MainViewModel.cs:90`
       - `src/NasConnector.App/ViewModels/ProfilesViewModel.cs:54`
       - `src/NasConnector.App/ViewModels/ProfilesViewModel.cs:71`
2. `AsyncRelayCommand` n'est pas generique, mais `SettingsViewModel` utilise `AsyncRelayCommand<string>`.
   - Preuves :
     - declaration non generique : `src/NasConnector.App/ViewModels/RelayCommand.cs:37`
     - usage generique :
       - `src/NasConnector.App/ViewModels/SettingsViewModel.cs:77`
       - `src/NasConnector.App/ViewModels/SettingsViewModel.cs:93`

Impact : l'application ne peut pas etre consideree comme compilable ou demarrable en l'etat par simple lecture du code.

### 5.2. L'etat de session connectee n'est pas correctement alimente
- `Win32SmbService.ConnectProfileAsync` retourne les lettres montees dans `result.ConnectedDrives` (`src/NasConnector.Infrastructure/Smb/Win32SmbService.cs:152`, `:173`, `:198`).
- Mais `MainViewModel` ne recopie jamais ces lettres dans `ActiveSessionState.EffectiveDriveLetters`; il ne renseigne que `ProfileId`, `ProfileName`, `ConnectedServer`, `ConnectedAt` (`src/NasConnector.App/ViewModels/MainViewModel.cs:155-158`).
- `DashboardViewModel` depend de `EffectiveDriveLetters` pour gerer les lettres de secours (`src/NasConnector.App/ViewModels/DashboardViewModel.cs:213`).
- `SessionState.IsConnected` depend aussi de `EffectiveDriveLetters.Count > 0` (`src/NasConnector.Core/Models/ActiveSessionState.cs:24`).

Impact confirme :
- le tray menu peut rester dans l'etat "non connecte" apres une connexion reussie ;
- les lettres de secours effectivement montees ne sont pas memorisees ;
- la deconnexion peut viser les lettres preferrees plutot que les lettres reellement montees.

### 5.3. La protection contre les lecteurs tiers est insuffisante sur le meme serveur
- Avant de deconnecter, le code compare le lecteur courant au prefixe serveur seulement :
  - `expectedPrefix = srv + @"\"` dans `src/NasConnector.Infrastructure/Smb/Win32SmbService.cs:256`
  - controle `StartsWith(expectedPrefix)` dans `:258-259`
- Il ne verifie pas le partage exact attendu du profil.

Impact confirme :
- un lecteur tiers pointant vers un autre partage du meme serveur peut etre deconnecte si sa lettre correspond a une lettre ciblee.
- Cela ne respecte pas pleinement l'exigence "ne jamais toucher une connexion qui ne correspond pas au profil choisi".

### 5.4. La resolution du conflit 1219 peut impacter d'autres connexions au meme serveur
- En cas d'accord utilisateur, `CloseServerSessionAsync` force la fermeture de `\\serveur\IPC$` et `\\serveur` :
  - `src/NasConnector.Infrastructure/Smb/Win32SmbService.cs:305-312`
- Le dialogue demande confirmation, mais la fermeture ne cible pas un partage precis ni une connexion du profil.

Impact confirme :
- resolution manuelle, mais potentiellement destructive pour d'autres connexions actives vers le meme serveur.

### 5.5. Des valeurs metier sont codees en dur dans la creation d'un nouveau profil
- `ProfilesViewModel.AddNewProfile()` cree :
  - nom : `Nouveau profil NAS`
  - lettres de secours : `MNRWZXY`
  - partages `home` et `Public`
  - lettres `H:` et `P:`
  - preuves : `src/NasConnector.App/ViewModels/ProfilesViewModel.cs:106-114`

Impact confirme :
- l'application n'impose pas un serveur fixe, mais elle propose quand meme des partages et lettres pre-remplis, contrairement a l'objectif "ne jamais hardcoder share ou drive letter".

### 5.6. Le parametre `ShowDriveCapacityInfo` est defini mais pas branche sur l'affichage
- Parametre present dans `AppSettings` (`src/NasConnector.Core/Models/AppSettings.cs:38`) et `SettingsViewModel` (`src/NasConnector.App/ViewModels/SettingsViewModel.cs:55-58`, `:125-127`).
- Le dashboard affiche toujours le bloc de capacite dans `DashboardView.xaml`; aucun binding a `ShowDriveCapacityInfo` n'a ete trouve.

Impact confirme :
- promesse d'option utilisateur non raccordee au comportement reel.

### 5.7. Le timeout reseau configurable n'est pas exploite par les flux principaux
- `NetworkTimeoutMs` existe dans `AppSettings` et `SettingsViewModel` (`src/NasConnector.App/ViewModels/SettingsViewModel.cs:61-64`, `:106`, `:127`).
- Les appels majeurs utilisent encore `1500` en dur :
  - `DashboardViewModel.RefreshServerStatusAsync()` appelle `TestSmbPortAsync(..., 1500)` (`src/NasConnector.App/ViewModels/DashboardViewModel.cs:181`)
  - `NetworkDiagnosticService.RunDiagnosticAsync()` garde `timeoutMs = 1500` par defaut (`src/NasConnector.Infrastructure/Diagnostics/NetworkDiagnosticService.cs:39`)

Impact confirme :
- le reglage expose dans l'interface n'a pas d'effet fonctionnel visible sur ces appels.

### 5.8. Le tray "Quitter" est vraisemblablement casse
- `TrayIconManager` appelle `Application.Current.Shutdown()` depuis le menu Quitter (`src/NasConnector.App/Services/TrayIconManager.cs:69-73`).
- `MainWindow.OnClosing()` annule la fermeture si `MinimizeToTrayOnClose` est vrai (`src/NasConnector.App/Views/MainWindow.xaml.cs:72-96`).
- Le drapeau `_isExplicitExit` existe (`:15`) mais aucune affectation a `true` n'a ete trouvee.

Impact confirme :
- en fermeture depuis le tray, la fenetre risque d'etre simplement cachee au lieu de quitter reellement.

### 5.9. L'ouverture automatique des partages apres connexion n'est pas implantee
- La propriete `OpenInExplorerOnConnect` existe dans `ShareMapping` (`src/NasConnector.Core/Models/ShareMapping.cs:28`) et est renseignee dans la migration / creation de profil (`ProfilesViewModel.cs:113-114`, `MigrationService.cs:85`, `:96`).
- Aucun appel exploitant cette propriete n'a ete trouve dans les flux de connexion.

Impact confirme :
- l'interface et le modele laissent penser qu'un comportement existe, mais il n'est pas branche.

### 5.10. Les notifications ne sont pas des Toast Windows
- `SettingsView.xaml` parle de "notifications Toast Windows".
- `TrayIconManager.ShowNotification()` utilise `NotifyIcon.ShowBalloonTip(...)` (`src/NasConnector.App/Services/TrayIconManager.cs:84`).

Impact confirme :
- l'interface sur-promet le mecanisme de notification par rapport au code reel.

### 5.11. L'icone projet n'est pas fournie
- Aucune ressource `.ico` n'a ete trouvee dans le depot.
- Le tray utilise `SystemIcons.Application` (`src/NasConnector.App/Services/TrayIconManager.cs:32`).

Impact confirme :
- branding non finalise pour l'application et l'installateur.

## 6. Risques potentiels et elements non verifies

### Risques potentiels confirmes par lecture seule
- Blocage potentiel de l'UI :
  - les appels Win32 de connexion/deconnexion sont bien deplaces hors thread UI via `Task.Run` (`Win32SmbService.cs:63`, `:217`, `:299`)
  - mais `DashboardViewModel.UpdateDriveCards()` appelle synchrone `GetRemotePathForDrive()` et `GetCapacityInfo()` pour chaque partage sur le thread UI ; cela peut ralentir l'interface si un lecteur reseau repond lentement
- Exposition d'informations techniques a l'utilisateur final :
  - messages `MessageBox.Show` avec `ex.Message` dans plusieurs ViewModels (`ConnectDialogViewModel`, `ProfilesViewModel`, `SettingsViewModel`, `DiagnosticsViewModel`, `AboutViewModel`, `App.xaml.cs`)
- Journalisation de donnees sensibles au sens large :
  - le mot de passe est masque, mais le nom d'utilisateur est ecrit en clair dans le log de connexion (`Win32SmbService`)
- Publication destructive si executee :
  - `packaging/build-and-publish.ps1` supprime `publish\win-x64` s'il existe avant publication

### Elements impossibles a verifier sans execution ou modification
- Compilation reelle de la solution
- Demarrage effectif de l'application WPF
- Fonctionnement reel des montages et demontages SMB
- Comportement exact du Credential Manager
- Application reelle des themes et de la zone de notification
- Fonctionnement de l'installateur Inno Setup
- Comportement de desinstallation avec conservation ou suppression des donnees
- Presence effective d'un SDK .NET 10 compatible sur la machine

## 7. Matrice de comparaison avec l'objectif final

| Domaine | Etat | Preuves | Travail restant | Priorite |
|---|---|---|---|---|
| Compilation / demarrage de l'application | Bloquant | Commandes MVVM generiques incompatibles avec les implementations disponibles (`RelayCommand`, `AsyncRelayCommand`) | Corriger les types de commandes, verifier la compilation complete, corriger erreurs XAML/eventuelles | 1 |
| Securite des identifiants | Partiel | Credential Manager Win32 implemente, export sans mot de passe | Reduire l'exposition du nom d'utilisateur, verifier qu'aucune exception/log n'expose de secret, tester les flux | 2 |
| Protection des lecteurs existants | Partiel critique | Refus des disques locaux et verification par serveur | Verifier le partage exact, conserver les lettres effectives montees, durcir le traitement 1219 | 2 |
| Fonctions coeur connexion / profils | Partiel | Profils, validation, connexion Win32, deconnexion, import/export, migration | Corriger l'etat de session, la lettre de secours, l'ouverture auto des partages, les flux UI de connexion | 3 |
| Stabilite / gestion d'erreurs | Partiel | `Mutex`, gestionnaires d'exceptions, logs, messages d'erreur | Eviter les messages techniques a l'utilisateur, ajouter des etats d'operation et tests de concurrence | 4 |
| Interface et experience utilisateur | Partiel | Sidebar, dashboard, diagnostics, settings, about, tray | Finaliser les themes, rendre les parametres reellement operants, corriger le quit tray, ajouter vraie icone | 5 |
| Tests | Partiel | Tests utilitaires, migration et coffre presents | Ajouter tests compilation, SMB service mocke, session state, parametres, tray logic, import/export | 6 |
| Documentation | Partiel | Docs techniques redigees | Aligner la documentation avec le code reel, retirer les promesses non implementees | 6 |
| Distribution | Partiel | Script publish + installateur Inno Setup | Verifier la publication reelle, branding, prerequis, parcours d'installation/desinstallation | 6 |

## 8. Liste priorisee des travaux restants

1. Retablir un etat compilable :
   - corriger `RelayCommand<...>` et `AsyncRelayCommand<string>`
   - verifier ensuite toute la solution
2. Corriger la gestion de session apres connexion :
   - propager `ConnectedDrives` vers `ActiveSessionState.EffectiveDriveLetters`
   - utiliser ces lettres pour le dashboard, le tray et la deconnexion
3. Renforcer la protection des lecteurs tiers :
   - comparer le partage exact attendu, pas seulement le serveur
   - limiter la resolution 1219 a des actions explicites et mieux ciblees
4. Supprimer les ecarts entre UI et comportement reel :
   - `ShowDriveCapacityInfo`
   - `NetworkTimeoutMs`
   - `OpenInExplorerOnConnect`
   - "Toast Windows" vs `BalloonTip`
5. Enlever les valeurs metier pre-remplies non souhaitees ou les rendre purement exemples neutres
6. Ajouter une vraie icone applicative et les ressources de branding
7. Etendre les tests :
   - session state
   - deconnexion selective
   - parametres
   - tray / quit
   - export/import
8. Verifier ensuite publication, installateur et desinstallation

## 9. Recommandation du prochain lot de developpement

Lot recommande : **Lot 1 - Remise en etat technique minimale et securisation du coeur**

Contenu conseille :
1. Corriger les blocages de compilation MVVM
2. Corriger la propagation des lettres montees et l'etat de session
3. Durcir la deconnexion pour qu'elle ne touche que les partages exacts du profil
4. Raccorder les parametres exposes a leur effet reel (`NetworkTimeoutMs`, `ShowDriveCapacityInfo`)
5. Corriger la sortie via tray

Ce lot est le meilleur point d'entree, car il conditionne ensuite toute verification fonctionnelle credible.

## 10. Commandes recommandees (non executees)

### Verification outillage
```text
dotnet --info
```

### Restauration / compilation
```text
dotnet restore NasConnector.sln
dotnet build NasConnector.sln -c Debug
dotnet build NasConnector.sln -c Release
```

### Tests
```text
dotnet test NasConnector.sln -c Release
```

### Publication win-x64
```text
dotnet publish src/NasConnector.App/NasConnector.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

### Script de publication du depot
```text
packaging\build-and-publish.cmd -Confirm
```

### Installateur Inno Setup
```text
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" ".\packaging\InnoSetup\NasConnector-Setup.iss"
```

## 11. Synthese courte

Ce qui semble reellement developpe :
- une vraie base de solution C# / .NET 10 / WPF avec architecture `Core` / `Infrastructure` / `App`
- un service SMB Win32, un coffre Credential Manager, une persistance JSON, une migration legacy, une UI WPF assez avancee, des tests de base, et un packaging Inno Setup

Ce qui empeche encore de parler d'application utilisable :
- des blocages de compilation confirmes
- une gestion de session incomplete apres connexion
- une protection encore insuffisante contre certaines deconnexions non desirees
- plusieurs ecarts entre ce que l'UI / la doc promettent et ce que le code raccorde reellement

Perimetre de l'audit :
- aucune modification de fichier autre que ce rapport
- aucun test, aucune compilation, aucune installation, aucune connexion reseau ou NAS executee
