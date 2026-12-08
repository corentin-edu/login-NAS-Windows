# Guide de compilation et de publication — NAS Connector

Ce document décrit les prérequis et les étapes pour compiler, tester et packager **NAS Connector**.

---

## 1. Prérequis

- **Système :** Windows 10 (build 19041+) ou Windows 11, 64 bits.
- **.NET 10 SDK (x64)**, compatible avec le TFM `net10.0-windows10.0.19041.0`.
  ```text
  winget install Microsoft.DotNet.SDK.10
  ```
- **WiX Toolset 6** (uniquement pour compiler l'installateur .msi) :
  ```text
  dotnet tool install --global wix --version 6.0.2
  ```

---

## 2. Structure de la solution

`NasConnector.sln` regroupe l'application et ses tests :
- `src/NasConnector.Core` : modèles, contrats de service et utilitaires (zéro dépendance externe).
- `src/NasConnector.Infrastructure` : accès système Win32 (`mpr.dll`, `advapi32.dll`, `kernel32.dll`), stockage JSON, diagnostics, mises à jour.
- `src/NasConnector.App` : application WPF (MVVM, thèmes Clair/Sombre/Système, zone de notification).
- `tests/NasConnector.Core.Tests`, `tests/NasConnector.Infrastructure.Tests` : tests unitaires et d'intégration locale.

L'installateur (`packaging/WiX`) n'est pas dans la solution : il se compile séparément, après la publication de `NasConnector.App` (voir § 4).

---

## 3. Compiler et tester

```text
dotnet build NasConnector.sln -c Release
dotnet test NasConnector.sln -c Release --no-build
```

---

## 4. Publier l'application et générer le .msi

### Publication autonome (self-contained) — utilisée par le .msi officiel

Le runtime .NET est intégré au package ; aucun prérequis côté utilisateur.

```text
dotnet publish src/NasConnector.App/NasConnector.App.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64
```

Important : ne pas ajouter `-p:PublishSingleFile=true` — `Package.wxs` embarque tous les fichiers de `publish/win-x64/`, un exécutable unique romprait l'installateur.

### Générer l'installateur

```text
dotnet build packaging/WiX/NasConnector.Installer.wixproj -c Release
```

Le fichier `packaging/msi/fr-FR/NASConnector-Setup.msi` est produit et signé (voir `packaging/WiX/Sign-Msi.ps1`). L'assistant vérifie Windows et l'architecture x64, installe dans le profil utilisateur (sans droit admin, sauf mise à jour d'une ancienne installation pour tous les utilisateurs), crée le raccourci du menu Démarrer et propose celui du Bureau.
