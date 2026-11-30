# Guide de migration — configuration existante vers NAS Connector

NAS Connector est une application C# autonome. Elle lit, si vous le demandez, l'ancien fichier de configuration JSON. Elle ne lance aucun script et n'en installe aucun.

Les archives historiques du projet précédent sont conservées dans le dossier `Backup/` du dépôt de sources. Elles ne font pas partie de l'application, de l'installateur, ni du fonctionnement.

---

## 1. Ce qui est repris

1. **Fichier lu par le code C# :** `%LOCALAPPDATA%\NAS-Connecteur\config.json`
2. **Copie d'archive avant import :** `%LOCALAPPDATA%\NAS-Connecteur\config_legacy_backup_yyyyMMdd_HHmmss.json`
3. **Nouvelle configuration :** `%LOCALAPPDATA%\NASConnector\profiles.json` et `settings.json`

L'import est fait par `MigrationService`. Les partages et les lettres présents dans le JSON sont proposés tels quels. Rien n'est ajouté d'office.

---

## 2. Ancien code PIN

L'ancienne configuration pouvait contenir un code PIN local. Ce contrôle ne protégeait que l'ancienne interface : il ne remplaçait pas les droits SMB.

NAS Connector n'importe ni le hash du PIN ni son sel. Les mots de passe SMB se configurent dans le Gestionnaire d'identifiants Windows, et seulement si vous cochez la mémorisation.

---

## 3. Importer la configuration

1. Lancez **NAS Connector** (`NASConnector.exe`).
2. Au premier lancement, si l'ancien JSON est présent, l'écran de migration s'affiche. Vous pouvez aussi l'ouvrir depuis **Paramètres > Vérifier la migration depuis l'ancienne configuration**.
3. L'écran liste les profils trouvés.
4. Laissez la copie d'archive cochée.
5. Cliquez sur **Importer dans NAS Connector**.
6. Les profils deviennent éditables dans **Profils NAS**.

---

## 4. Revenir à une sauvegarde de NAS Connector

1. Ouvrez **Paramètres**.
2. Choisissez une archive dans la liste et cliquez sur **Restaurer**, puis confirmez.
3. Cette restauration ne concerne que les profils de NAS Connector. Elle ne réactive aucune ancienne procédure.
