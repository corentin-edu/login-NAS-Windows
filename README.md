# NAS Connector

[![Télécharger](https://img.shields.io/github/v/release/corentin-edu/login-NAS-Windows?label=Télécharger%20NASConnector&style=for-the-badge&logo=windows&color=0078D4)](https://github.com/corentin-edu/login-NAS-Windows/releases/latest)
[![Plateforme](https://img.shields.io/badge/Windows-10%2F11-blue?style=for-the-badge&logo=windows)](https://github.com/corentin-edu/login-NAS-Windows/releases/latest)
[![.NET](https://img.shields.io/badge/.NET-10-purple?style=for-the-badge)](https://dotnet.microsoft.com)

> Connectez vos partages réseau NAS en un clic sous Windows. Aucun script, aucun PowerShell.

---

## Installation

1. Téléchargez **[NASConnector-Setup.msi](https://github.com/corentin-edu/login-NAS-Windows/releases/latest)** depuis la page Releases
2. Double-cliquez sur le fichier `.msi` pour lancer l'installation
3. Suivez l'assistant d'installation
4. L'application apparaît dans le menu Démarrer

> **Prérequis :** Windows 10 version 1904 ou supérieur — .NET 10 Runtime (installé automatiquement si absent)

---

## Fonctionnalités

- 🔗 Connexion et déconnexion de partages SMB via l'API native Windows (`WNetAddConnection2W`)
- 👤 Gestion multi-profils (Maison, Travail, École…)
- 🔐 Stockage sécurisé des identifiants dans le Gestionnaire d'identifiants Windows
- 📡 Diagnostic réseau intégré (port SMB 445, état des lecteurs)
- 🔄 Mises à jour automatiques silencieuses en arrière-plan
- 🌙 Thèmes Light / Dark adaptatifs
- 🔔 Icône dans la barre des tâches (système)
- ⌨️ Raccourcis bureau par profil
- 📦 Programme d'installation MSI (WiX 4)
- 🔀 Migration automatique des anciennes configurations JSON

---

## Captures d'écran

> *À venir*

---

## Pour les développeurs

### Prérequis

- .NET 10 SDK
- Windows 10 / 11
- Visual Studio 2022 ou Rider (facultatif)

### Compilation

```cmd
dotnet build NasConnector.sln
dotnet test NasConnector.sln
```

### Structure du projet

```
src/
  NasConnector.Core/           Modèles et interfaces (aucune dépendance externe)
  NasConnector.Infrastructure/ Implémentations : SMB, stockage, diagnostics, mises à jour
  NasConnector.App/            Interface WPF (MVVM), vues, thèmes
tests/
  NasConnector.Core.Tests/
  NasConnector.Infrastructure.Tests/
docs/
  ARCHITECTURE.md              Architecture technique
  COMPILATION.md               Instructions de compilation
  UTILISATION.md               Guide d'utilisation
  MIGRATION.md                 Migration depuis une ancienne configuration
packaging/
  WiX/                         Programme d'installation MSI (WiX 4)
  build-and-publish.cmd        Script de build complet
```

Voir [docs/COMPILATION.md](docs/COMPILATION.md) pour les instructions complètes.

---

## Licence

Projet académique BTS SIO — usage éducatif.