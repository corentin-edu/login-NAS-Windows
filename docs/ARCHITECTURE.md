# Architecture Technique — NAS Connector

Ce document présente l'architecture logicielle, les patrons de conception, la gestion de la mémoire et les choix d'implémentation de **NAS Connector**.

---

## 1. Vue d'ensemble architecturale (Clean Architecture & MVVM)

L'application est structurée selon les principes de séparation des responsabilités en couches découplées :

```
┌────────────────────────────────────────────────────────┐
│               NasConnector.App (WPF)                   │
│   • Views (XAML) avec thèmes dynamiques (Light/Dark)   │
│   • ViewModels (MVVM pur avec RelayCommand/AsyncRelay) │
│   • Services UI : ThemeManager, TrayIconManager        │
└──────────────────────────┬─────────────────────────────┘
                           │ Référence
                           ▼
┌────────────────────────────────────────────────────────┐
│             NasConnector.Infrastructure                │
│   • Win32 P/Invoke : MprNative, Advapi32Native, Kernel32│
│   • Smb : Win32SmbService (Montage/Démontage asynchrone│
│   • Storage : JsonProfileRepository, CredentialVault   │
│   • Diagnostics : NetworkDiagnosticService, Capacity   │
└──────────────────────────┬─────────────────────────────┘
                           │ Référence
                           ▼
┌────────────────────────────────────────────────────────┐
│                  NasConnector.Core                     │
│   • Models : NasProfile, ShareMapping, SessionState    │
│   • Services : ISmbService, IProfileRepository...      │
│   • Utilities : DriveLetterHelper, Validator, Sanitizer│
│   • AUCUNE dépendance externe (Zéro NuGet requis)      │
└────────────────────────────────────────────────────────┘
```

---

## 2. API Windows Natives (P/Invoke) et interactions SMB

NAS Connector communique directement avec le sous-système réseau de Windows via l'API Win32 :

### 2.1. Montage de lecteurs (`mpr.dll` -> `WNetAddConnection2W`)
- **Structure :** Utilisation de `NETRESOURCE` avec `dwType = RESOURCETYPE_DISK`.
- **Mémoire du mot de passe :** L'appel utilise une surcharge native prenant un pointeur mémoire non managé `IntPtr` alloué depuis `SecureString` via `Marshal.SecureStringToGlobalAllocUnicode`.
- **Nettoyage immédiat :** Le pointeur natif est immédiatement effacé de la mémoire vive par `Marshal.ZeroFreeGlobalAllocUnicode` dans un bloc `finally` dès le retour de l'appel système.

### 2.2. Démontage sélectif (`mpr.dll` -> `WNetCancelConnection2W`)
- Avant tout démontage, NAS Connector vérifie que le type du volume (`Kernel32.GetDriveTypeW`) n'est ni un disque dur local (`DRIVE_FIXED`), ni une clé USB (`DRIVE_REMOVABLE`).
- L'application lit la cible réseau associée à la lettre via `WNetGetConnectionW`. Si le chemin ne correspond pas au profil sélectionné, le démontage est formellement refusé.

### 2.3. Gestion du Gestionnaire d'identifiants (`advapi32.dll` -> `CredWriteW` / `CredReadW` / `CredDeleteW`)
- Cible : `NASConnector:[ProfileGuid]`.
- Persistance : `CRED_PERSIST_LOCAL_MACHINE` (lié au compte utilisateur Windows).
- Les identifiants sont chiffrés par le service LSASS de Windows et ne résident dans aucun fichier plat local.

---

## 3. Réactivité et asynchronisme hors du thread d'interface

- **Pré-tests réseau :** Exécutés via `System.Net.Sockets.TcpClient`. Le délai vient du paramètre `NetworkTimeoutMs`, borné entre 200 ms et 60 s (1 500 ms si la valeur est absente).
- **Négociation Win32 :** Exécutée dans une tâche d'arrière-plan `Task.Run(...)`. Le thread UI de WPF reste entièrement réactif à 60 FPS.
- **Non-annulation Win32 :** L'API `WNetAddConnection2W` ne dispose pas d'interruption logicielle. Si l'utilisateur ferme la boîte de dialogue, le thread de travail s'éteindra naturellement sans laisser l'application dans un état instable.

---

## 4. Traitement du conflit de session Windows 1219

L'erreur 1219 se produit lorsque Windows interdit d'établir une seconde connexion vers le même serveur avec un nom d'utilisateur distinct au sein d'une même session de travail.

NAS Connector adopte une politique de **non-destruction automatique** :
1. Détection du code d'erreur Win32 `1219`.
2. Interruption du montage sans altérer la session existante.
3. Affichage des connexions déjà ouvertes vers ce serveur, sans les modifier.
4. Fermeture seulement de la connexion sélectionnée, après confirmation. Une seconde confirmation est exigée si des fichiers sont ouverts. Aucune fermeture globale de `\\serveur` ou de `IPC$` n'est lancée.

---

## 5. Journalisation sécurisée (`LogSanitizer`)

- **Rotation :** Dès que le fichier `%LOCALAPPDATA%\NASConnector\nasconnector.log` dépasse 500 Ko, il est renommé en `.bak` et un nouveau fichier est ouvert.
- **Assainissement par expressions régulières :** Tout argument ressemblant à `password`, `pwd`, `secret`, `credential` ou des cibles de suppression est systématiquement masqué par le jeton `[MASQUÉ]`.
- **Permissions NTFS :** Le dossier `%LOCALAPPDATA%\NASConnector` a ses règles d'héritage désactivées et son accès est strictement restreint à l'utilisateur courant et à `SYSTEM`.

