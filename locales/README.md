# Traductions

Un fichier JSON par langue : `fr.json`, `en.json`, `pt-BR.json`…
**`fr.json` est la référence** : toute clé existe d'abord en français, et c'est le dernier recours
(`pt-BR` → `pt` → `fr` → clé affichée telle quelle).

```json
{
  "_meta": { "name": "Français" },
  "deploy.permanentAgents.title": "Agents permanents",
  "devices.count": "{count, plural, =0 {aucun appareil} one {# appareil} other {# appareils}}"
}
```

## Clés

- À plat, en anglais, par écran puis par élément : `écran.bloc.élément` (`deploy.toast.linkCopied`).
- `common.*` pour les textes partagés entre écrans (`common.copy`).
- `viewer.*` pour la page de prise en main : seules ces clés sont envoyées au navigateur.
- Les clés commençant par `_` ne sont pas des messages (`_meta.name` : nom affiché de la langue).

## Messages (ICU MessageFormat)

- Paramètres nommés : `Bonjour {name}`.
- Pluriel : `{count, plural, one {# appareil} other {# appareils}}` ; **`other` est obligatoire**
  (pluriel et `select`).
- Choix : `{role, select, admin {Administrateur} other {Utilisateur}}`.
- Dates et nombres, mis en forme selon la langue : `{date, date, short}`, `{date, time, short}`,
  `{n, number}`, `{n, number, integer}`, `{n, number, percent}`. Autres styles refusés par les tests
  (non pris en charge de la même façon côté serveur et viewer).
- Apostrophe : `l'agent` s'écrit tel quel ; `'{'` affiche une accolade, `''` une apostrophe devant une accolade.

## Utilisation

- Composants Blazor : `@L["deploy.permanentAgents.title"]`, `@L["devices.count", new { count }]`
  (`L` est injecté dans tous les composants).
- Code C# : injecter `IStringLocalizer`.
- Viewer (TypeScript) : `t("viewer.connect")`, `t("viewer.devices", { count })` depuis `src/I18n.js`.

## Contrôles (tests `Server.Tests/Localization`)

- Chaque message est un ICU valide, avec des formats portables.
- Chaque clé utilisée dans le code (`L["…"]`, `t("…")`) existe dans `fr.json`.
- Une traduction n'a que des clés de `fr.json`, avec les mêmes paramètres.

## Ajouter ou corriger des traductions sans recompiler

Déposer des fichiers `<code>.json` dans `AppData/locales` (`/app/AppData/locales` dans l'image Docker),
puis redémarrer le serveur. Ils complètent ou remplacent, clé par clé, ceux livrés avec le serveur.
Un fichier invalide est ignoré et signalé dans les journaux.
