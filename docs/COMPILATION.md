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
- L'installateur est le projet C# `packaging/NasConnector.Setup`. Aucun autre outil d'installation n'est nécessaire.

---

## 2. Structure de la solution

La solution Visual Studio `NasConnector.sln` regroupe les projets de l'application et son installateur :
- `src/NasConnector.Core` : Modèles de données, contrats de service et utilitaires réseau (zéro dépendance externe).
- `src/NasConnector.Infrastructure` : Accès système Win32 (`mpr.dll`, `advapi32.dll`, `kernel32.dll`), stockage JSON et diagnostics.
- `src/NasConnector.App` : Application de bureau WPF (MVVM, thèmes Clair/Sombre/Système, zone de notification).
- `packaging/NasConnector.Setup` : l'unique programme `NASConnector-Setup.exe`.
- `tests/NasConnector.Core.Tests` : Tests unitaires en mémoire (règles de validation, sérialisation, masquage des logs).
- `tests/NasConnector.Infrastructure.Tests` : Tests d'intégration locaux isolés (migration, Credential Manager temporaire).

Le dossier `Backup/` conserve les anciens scripts `.ps1` et les documents d'archive. Il ne fait pas partie de la solution.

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

### Mode 1 — Autonome (Self-Contained) — *Utilise par le .msi officiel*
Ce mode intègre le runtime .NET 10 Desktop x64 dans le package. L'utilisateur n'a besoin d'installer aucun prérequis sur son PC :
```text
dotnet publish src/NasConnector.App/NasConnector.App.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64
```
*Taille approximative :* ~180 Mo sur disque, ~66 Mo une fois compresse dans le .msi. Important : ne pas ajouter -p:PublishSingleFile=true - Package.wxs embarque tous les fichiers du dossier publish/win-x64/, un executable unique romprait l'installateur.

### Mode 2 — Exécutable dépendant du runtime (Framework-Dependent) — *Pour administrateurs de parc*
Destiné aux parcs d'entreprise disposant déjà du runtime .NET 10 Desktop déployé par GPO/Intune :
```text
dotnet publish src/NasConnector.App/NasConnector.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish/win-x64-fdd
```
*Taille approximative :* ~8 Mo (ultra-compact).

---

## 5. Publication et installateur

L'application publiée se trouve dans `publish\win-x64\NASConnector.exe`. Elle contient le runtime .NET. La commande suivante appelle `dotnet`, affiche le dossier existant, puis le remplace seulement s'il contient déjà `NASConnector.exe`. `-Confirm` est obligatoire.

```text
packaging\build-and-publish.cmd -Confirm
```

L'installateur à distribuer est le paquet Windows Installer `packaging\msi\fr-FR\NASConnector-Setup.msi`. WiX 6 le construit à partir de l'exécutable déjà publié. Cette commande ne supprime aucun ancien installateur.

```text
packaging\WiX\build-msi.cmd
```

L'assistant demande la bienvenue, vérifie Windows et l'architecture x64, puis propose l'installation pour l'utilisateur courant ou pour tous les utilisateurs. Si une installation existe déjà, elle est mise à jour à son emplacement : une copie « pour moi » et une copie « pour tous » ne sont pas créées ensemble. Le menu Démarrer est toujours ajouté. Une question à part demande le raccourci du Bureau, qui n'est pas coché au départ. L'adresse GitHub de vérification n'est pas encore renseignée : aucune requête n'est envoyée. Le paquet s'inscrit dans les applications Windows. Modifier et Réparer sont ceux de Windows Installer. À la désinstallation interactive, une question demande si les profils locaux doivent être effacés. Sans réponse, ils restent.

Le projet `packaging\NasConnector.Setup` et le fichier `packaging\output\NASConnector-Setup.exe` restent l'ancien installateur. Ils ne sont pas effacés.

