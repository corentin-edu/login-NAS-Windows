SUITE NAS — VERSION UNIFIÉE 1.0.0

Fichiers :
- Connexion-NAS.ps1 : connexion existante, popups et déverrouillage PIN conservés.
- Deconnexion-NAS.ps1 : déconnexion utilisant le profil actif.
- Ouvrir-Espace-Personnel.ps1 : ouverture de l’espace personnel du profil actif.
- Nas-Configuration.ps1 : panneau existant, édition/sauvegarde et import/export .nasprofile.
- config.json.example : exemple de schéma standard.

Installation : placez les quatre .ps1 dans le même dossier et lancez Nas-Configuration.ps1 avec Windows PowerShell 5.1 en STA. La configuration utilisateur est créée dans %LOCALAPPDATA%\NAS-Connecteur\config.json.

Sécurité : aucune connexion automatique n’est ajoutée. Le PIN existant de Connexion-NAS reste activé uniquement si Security.RequirePin et les valeurs de hash/salt sont correctement configurés. Ne stockez jamais un PIN en clair. Un PIN local protège le lancement du script mais ne remplace pas les ACL/permissions SMB du NAS. Les exports .nasprofile contiennent l’adresse et les noms de partages, pas de secrets.

Thème : la détection AppsUseLightTheme est incluse ; la version conserve le thème et les styles d’origine pour ne pas dégrader les fenêtres de popup existantes.

Quota : l’API Windows ne peut afficher un quota fiable que si le serveur SMB expose les informations de capacité/quota au client. Cette version n’ajoute pas de jauge non vérifiée : elle devra être raccordée au retour réel de Get-PSDrive / Win32_LogicalDisk et afficher « indisponible » si le NAS ne publie pas la capacité.

Crédits : © 2026 — projet académique BTS SIO / École. Architecture co-conçue avec assistance IA ; validation, tests et déploiement sous responsabilité humaine.
