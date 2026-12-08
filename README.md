<div align="center">

<img src="src/NasConnector.App/Assets/logo-nas.png" alt="NAS Connector logo" width="90" />

# NAS Connector

**Connectez vos partages réseau NAS en un clic sous Windows.**  
Aucun script PowerShell, aucune ligne de commande.

<br/>

[![⬇ Télécharger NASConnector-Setup.msi](https://img.shields.io/badge/%E2%AC%87%20T%C3%A9l%C3%A9charger-NASConnector--Setup.msi-0078D4?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/corentin-edu/login-NAS-Windows/releases/latest/download/NASConnector-Setup.msi)

<br/>

[![Windows 10/11](https://img.shields.io/badge/Windows-10%2F11-0078D4?style=flat-square&logo=windows&logoColor=white)](https://github.com/corentin-edu/login-NAS-Windows/releases/latest)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com)
[![Dernière version](https://img.shields.io/github/v/release/corentin-edu/login-NAS-Windows?style=flat-square&color=28a745&label=version)](https://github.com/corentin-edu/login-NAS-Windows/releases/latest)

</div>

---

## ⚡ Installation rapide

> **Prérequis :** Windows 10 (build 19041+) ou Windows 11 · 64 bits. Aucun runtime à installer séparément, tout est inclus dans l'installateur.

1. Cliquez sur le bouton **Télécharger** ci-dessus — le téléchargement démarre directement
2. Double-cliquez sur **NASConnector-Setup.msi** pour lancer l'assistant
3. L'application s'installe dans votre profil (aucun droit admin requis), sauf si une ancienne version pour tous les utilisateurs est detectee auquel cas la mise a jour reste a ce niveau
4. Elle apparaît dans le menu Démarrer sous **NAS Gestionnaire**

> **Un souci pendant l'installation ?** Téléchargez aussi [NASConnector-Installer-journal.cmd](https://github.com/corentin-edu/login-NAS-Windows/releases/latest/download/NASConnector-Installer-journal.cmd), placez-le dans le même dossier que le .msi, puis double-cliquez-le (pas le .msi directement) : il débloque le fichier téléchargé, installe en générant un journal détaillé et l'ouvre automatiquement en cas d'échec.
>
> **L'installation semble bloquée longtemps ?** Vérifiez qu'une fenêtre n'attend pas derrière les autres (l'invite d'autorisation administrateur de Windows peut s'ouvrir hors du premier plan). Si vous installez le .msi directement sans le lanceur, faites d'abord clic droit sur le fichier → Propriétés → cochez « Débloquer » en bas → OK : un fichier téléchargé non débloqué peut déclencher une vérification de réputation Windows très lente selon l'antivirus et le réseau.
>
> **Une ancienne version bloque la mise à jour ?** Téléchargez le [.bat](https://github.com/corentin-edu/login-NAS-Windows/releases/latest/download/NASConnector-Diagnostic-Desinstallation.bat) et le [.ps1](https://github.com/corentin-edu/login-NAS-Windows/releases/latest/download/NASConnector-Diagnostic-Desinstallation.ps1) (dans le même dossier), puis double-cliquez le .bat : il ferme l'application si elle tourne, recherche toutes les installations existantes, les désinstalle, vérifie qu'il ne reste rien et écrit un rapport complet (NASConnector_Diagnostic_*.txt dans vos fichiers temporaires) qui s'ouvre automatiquement — à envoyer en cas de problème persistant.

---

## ✨ Fonctionnalités

| Fonctionnalité | Description |
|---|---|
| **Connexion SMB native** | Connexion et déconnexion via l'API Win32 — aucun script, aucun PowerShell |
| **Multi-profils** | Maison, Travail, École… changez de profil en un clic depuis le tableau de bord |
| **Identifiants sécurisés** | Stockage chiffré dans le Gestionnaire d'identifiants Windows (Credential Manager) |
| **Diagnostic réseau** | Teste le port SMB 445, l'état DNS et les lecteurs montés |
| **Mises à jour automatiques** | Téléchargement silencieux en arrière-plan via Velopack — redémarrage en douceur |
| **Thèmes Light / Dark** | Adaptatif au thème système Windows, basculement instantané |
| **Icône dans la barre des tâches** | Accès rapide sans ouvrir la fenêtre principale |
| **Raccourcis bureau** | Un raccourci par profil avec action de connexion directe au double-clic |
| **Migration automatique** | Importe les configurations de l'ancienne Suite NAS JSON au premier lancement |

---

## 📸 Captures d'écran

> *À venir*

---

## 🛠️ Pour les développeurs

### Prérequis

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Windows 10 / 11 64 bits
- [WiX Toolset 6](https://wixtoolset.org/) (uniquement pour compiler l'installateur MSI)

### Compiler l'application

```cmd
git clone https://github.com/corentin-edu/login-NAS-Windows.git
cd login-NAS-Windows
dotnet build NasConnector.sln
```

### Compiler l'installateur MSI

```cmd
dotnet publish src/NasConnector.App -c Release -r win-x64 --self-contained true -o publish/win-x64
dotnet build packaging/WiX/NasConnector.Installer.wixproj -c Release
```

Le fichier `.msi` est généré dans `packaging/msi/`.

### Structure du projet

```
src/
  NasConnector.Core/           Modèles et interfaces métier (zéro dépendance externe)
  NasConnector.Infrastructure/ SMB, stockage JSON chiffré, diagnostics, mises à jour
  NasConnector.App/            Interface WPF — MVVM + Clean Architecture
packaging/
  WiX/                         Projet WiX 4 — installateur MSI localisé fr-FR
docs/
  ARCHITECTURE.md              Architecture technique
  COMPILATION.md               Instructions de compilation détaillées
```

---

## 📄 Licence

Projet réalisé dans un but pédagogique, par un étudiant en informatique.
