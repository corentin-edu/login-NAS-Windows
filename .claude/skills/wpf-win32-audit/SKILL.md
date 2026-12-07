---
name: wpf-win32-audit
description: Auditer, sécuriser et maintenir une application bureau Windows C# / .NET WPF avec interopérabilité Win32 (P/Invoke), gestion de lecteurs réseau (MPR) et identifiants Windows (Advapi32).
---

# Règles C# / WPF / Win32

1. Encapsuler tous les handles natifs (`Advapi32Native`, `MprNative`, `Win32Native`) dans des `SafeHandle` (jamais de `IntPtr` bruts non libérés) et vérifier systématiquement `Marshal.GetLastWin32Error()`.
2. Effacer immédiatement les mots de passe/secrets en mémoire (`CryptographicOperations.ZeroMemory`) et interdire leur écriture dans les logs.
3. Valider strictement les chemins UNC (`\\serveur\partage`), les lettres de lecteur et tout paramètre passé aux scripts générés dynamiquement (protection contre l'injection de commandes).
4. Respecter Clean Architecture / MVVM : zéro appel P/Invoke ou logique métier dans les fichiers `.xaml.cs`, utilisation systématique de `async`/`await` et `CancellationToken` pour ne jamais bloquer le thread UI (`Dispatcher`).
5. Garantir la libération de toutes les ressources `IDisposable` et la compilation sans erreur avec `dotnet build`.
