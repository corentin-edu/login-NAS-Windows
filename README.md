# NAS Connector

[![Télécharger](https://img.shields.io/github/v/release/corentin-edu/login-NAS-Windows?label=Télécharger%20NASConnector&style=for-the-badge&logo=windows&color=0078D4)](https://github.com/corentin-edu/login-NAS-Windows/releases/latest)

Application Windows (C# / .NET 10 / WPF) pour connecter des partages SMB (NAS) sous Windows.
Elle communique directement avec les API Win32 — aucun script PowerShell requis.

## Fonctionnalités

- Connexion et déconnexion de partages SMB via l'API native `WNetAddConnection2W`
- Gestion multi-profils (Maison, École, Travail…)
- Stockage sécurisé des identifiants dans le Gestionnaire d'identifiants Windows
- Diagnostic réseau intégré (port SMB 445, état des lecteurs)
- Vérification automatique des mises à jour via GitHub Releases
- Thèmes Light / Dark adaptatifs
- Icône dans la barre des tâches (système)
- Raccourcis bureau par profil
- Programme d'installation MSI (WiX 4)
- Migration automatique des anciennes configurations JSON

## Structure du projet

```
src/
  NasConnector.Core/           Modèles et interfaces (aucune dépendance externe)
  NasConnector.Infrastructure/ Implémentations : SMB, stockage, diagnostics, mises à jour
  NasConnector.App/            Interface WPF (MVVM), vues, thèmes
tests/
  NasConnector.Core.Tests/
  NasConnector.Infrastructure.Tests/
docs/
  ARCHITECTURE.md              Architecture technique et choix d'implémentation
  COMPILATION.md               Instructions de compilation et publication
  UTILISATION.md               Guide d'utilisation
  MIGRATION.md                 Migration depuis une ancienne configuration JSON
packaging/
  WiX/                         Programme d'installation MSI (WiX 4)
  build-and-publish.cmd        Script de build complet
```

## Prérequis

- Windows 10 version 1904 ou supérieur (Windows 11 recommandé)
- .NET 10 SDK (compilation uniquement — l'exécutable est autonome)
- Visual Studio 2022 ou Rider (facultatif)

## Compilation

Voir [docs/COMPILATION.md](docs/COMPILATION.md).

```cmd
dotnet build NasConnector.sln
dotnet test NasConnector.sln
```

## Installation

Télécharger `NASConnector-Setup.exe` depuis la page [Releases](https://github.com/corentin-edu/login-NAS-Windows/releases).

## Licence

Projet académique BTS SIO — usage éducatif.
