# Guide de Compilation et de Publication — NAS Connector

Ce document décrit les prérequis et les étapes nécessaires pour compiler, tester et générer les packages de distribution de **NAS Connector**.

---

## 1. Prérequis d'outillage

Pour compiler la solution à partir des sources :
- **Système d'exploitation :** Windows 10 (Build 19041+) ou Windows 11 (Build 22000+), 64 bits.
- **Kit de développement :** **.NET 10 SDK (x64)** compatible avec le TFM `net10.0-windows10.0.19041.0`.
  - Installation éventuelle, seulement avec l'accord de l'administrateur du poste :
    ```text
    winget install Microsoft.DotNet.SDK.10
    ```
- **Optionnel (pour l'installateur Windows) :** **Inno Setup 6** (pour compiler le script `packaging/InnoSetup/NasConnector-Setup.iss`).

---

## 2. Structure de la solution

La solution Visual Studio `NasConnector.sln` regroupe 5 projets :
- `src/NasConnector.Core` : Modèles de données, contrats de service et utilitaires réseau (zéro dépendance externe).
- `src/NasConnector.Infrastructure` : Accès système Win32 (`mpr.dll`, `advapi32.dll`, `kernel32.dll`), stockage JSON et diagnostics.
- `src/NasConnector.App` : Application de bureau WPF (MVVM, thèmes Clair/Sombre/Système, zone de notification).
- `tests/NasConnector.Core.Tests` : Tests unitaires en mémoire (règles de validation, sérialisation, masquage des logs).
- `tests/NasConnector.Infrastructure.Tests` : Tests d'intégration locaux isolés (migration, Credential Manager temporaire).

---

## 3. Commandes de compilation

### Compilation en mode Débogage
```text
dotnet build NasConnector.sln -c Debug
```

### Exécution des tests unitaires et d'intégration
```text
dotnet test NasConnector.sln -c Release
```

---

## 4. Modes de publication

### Mode 1 — Exécutable unique autonome (Self-Contained) — *Recommandé pour l'utilisateur final*
Ce mode intègre le runtime .NET 10 Desktop x64 dans le package. L'utilisateur n'a besoin d'installer aucun prérequis sur son PC :
```text
dotnet publish src/NasConnector.App/NasConnector.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish/win-x64
```
*Taille approximative :* ~85 Mo (autonome sans dépendance).

### Mode 2 — Exécutable dépendant du runtime (Framework-Dependent) — *Pour administrateurs de parc*
Destiné aux parcs d'entreprise disposant déjà du runtime .NET 10 Desktop déployé par GPO/Intune :
```text
dotnet publish src/NasConnector.App/NasConnector.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish/win-x64-fdd
```
*Taille approximative :* ~8 Mo (ultra-compact).

---

## 5. Publication et installateur

La commande suivante appelle `dotnet`. Elle ne passe par aucun script PowerShell. `-Confirm` est obligatoire : sans lui, rien n'est publié. Avec lui, le dossier `publish\win-x64` est d'abord affiché, puis remplacé seulement s'il contient déjà `NASConnector.exe`.

```text
packaging\build-and-publish.cmd -Confirm
```

La commande produit un seul programme : `packaging\output\NASConnector-Setup.exe`.

- Sans installation : l'assistant installe l'application, crée le raccourci du menu Démarrer et propose celui du Bureau.
- Si une version plus ancienne est déjà inscrite : le même fichier le détecte et propose la mise à jour. Les profils ne sont pas touchés.
- Si la même version est déjà inscrite : il propose de modifier, réparer ou désinstaller.
- Windows appelle ce même fichier depuis Applications installées, avec `--uninstall` ou `--maintenance`. La case de suppression des profils n'est pas cochée.

L'installation copie aussi ce fichier dans le dossier du programme, pour que la désinstallation reste disponible après la suppression du téléchargement. Le raccourci du menu Démarrer ouvre `NASConnector.exe`. Aucun script n'est copié.

