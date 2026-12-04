# Traductions

Un fichier JSON par langue : `fr.json`, `en.json`, `pt-BR.json`…
**`fr.json` est la référence** : toute clé existe d'abord en français, et c'est le dernier recours
(`pt-BR` → `pt` → `fr` → clé affichée telle quelle).

> [!WARNING]
> **Limites à connaître avant d'écrire un message.** Chaque message est lu par deux bibliothèques :
> MessageFormat (.NET) côté serveur et intl-messageformat dans le viewer. Elles n'acceptent pas tout à fait
> la même chose ; seul ce qui marche des deux côtés est permis, et les tests refusent le reste :
>
> | Interdit | Pourquoi | À la place |
> |---|---|---|
> | `{d, date, medium}`, `{d, date, long}` (idem `time`) | non pris en charge par .NET (erreur) | `{d, date, short}` (date courte) ou `{d, date, full}` (date complète, avec le jour) |
> | pluriel ou `select` sans `other` | refusé par le viewer (`MISSING_OTHER_CLAUSE`) | toujours finir par `other {…}` |
> | `{n, number, currency}` et autres styles | rendu différent entre serveur et viewer | `{n, number}`, `{n, number, integer}`, `{n, number, percent}` |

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
- `model.<Type>.<Propriété>` pour le nom affiché d'une propriété (`model.Device.AgentVersion`, utilisé pour le tri des appareils).
- `enum.<Type>.<Valeur>` pour une valeur d'énumération affichée (`enum.RepeatInterval.Daily`).
- Les clés commençant par `_` ne sont pas des messages (`_meta.name` : nom affiché de la langue).

## Messages (ICU MessageFormat)

- Paramètres nommés : `Bonjour {name}`.
- Pluriel : `{count, plural, one {# appareil} other {# appareils}}` ; **`other` est obligatoire**
  (pluriel et `select`).
- Choix : `{role, select, admin {Administrateur} other {Utilisateur}}`.
- Dates et nombres : `{date, date, short}`, `{date, date, full}`, `{date, time, short}`, `{date, time}`,
  `{n, number}`, `{n, number, integer}`, `{n, number, percent}` (voir les limites plus haut).
- Apostrophe : `l'agent` s'écrit tel quel ; `'{'` affiche une accolade, `''` une apostrophe devant une accolade.

## Format des dates et des nombres

> [!IMPORTANT]
> Pour l'instant, **les dates et les nombres gardent le format du serveur**, comme avant les traductions :
> l'image Docker n'ayant pas de culture, une date s'affiche `12/03/2026` (mois/jour) et une décimale `12.5`,
> même dans un message traduit. Seules les règles de pluriel suivent la langue.
>
> L'option `ApplyLanguageCulture` les met au format de la langue (fr : `03/12/2026`, `12,5`), dans les messages
> et dans toutes les pages. Elle est désactivée par défaut en attendant la décision du mainteneur :
> `Remotely_ApplicationOptions__ApplyLanguageCulture=true` pour l'essayer.
>
> Le viewer (navigateur) met toujours en forme selon la langue.

Toujours passer une date ou un nombre en paramètre (`{date, date, short}`), jamais un format écrit en dur dans le message : il suivra ainsi ce réglage.

## Utilisation

- Composants Blazor : `@L["deploy.permanentAgents.title"]`, `@L["devices.count", new { count }]`
  (`L` est injecté dans tous les composants).
- Code C# : injecter `IStringLocalizer`.
- Assistants (`Remotely.Server.Services.Localization`) :
  `L.Label("devices.field.alias")` → « Alias : » (deux-points selon la langue, clé `common.label`),
  `L.DisplayName(propriété)` → clé `model.*`, `L.FileSize(octets)` → « 12.5 Go » (`common.size.*`),
  `L.Duration(durée)` → « 3 j » (`common.duration.*`), `L.EnumValue(valeur)` → clé `enum.*`.
- Message avec du HTML (lien, `<strong>`) : `@L.Html("downloads.deployHint")`. Garder les balises telles quelles en
  traduisant, avec des guillemets doubles pour les attributs (`<a href="/deploy">`) : une apostrophe devant `{` ouvre une
  citation ICU. Les paramètres sont encodés en HTML.
- Accolades à afficher telles quelles : les mettre entre apostrophes, `'{id-clé}:{secret}'`.
- Un nombre affiché à côté d'un texte (`<strong>3</strong> postes cochés`) : le nombre reste dans la page, le message ne porte
  que le texte (`{count, plural, one {poste coché} other {postes cochés}}`).
- Viewer (TypeScript) : `t("viewer.connect")`, `t("viewer.devices", { count })` depuis `src/I18n.js`.

## Contrôles (tests `Server.Tests/Localization`)

- Chaque message est un ICU valide, avec des formats portables.
- Chaque clé utilisée dans le code (`L["…"]`, `L.Label("…")`, `L.Html("…")`, `t("…")`) existe dans `fr.json` ; celles du viewer commencent par `viewer.`.
- Chaque propriété d'un modèle affichée par `L.DisplayName` a sa clé `model.*`, chaque valeur d'énumération affichée par `L.EnumValue` sa clé `enum.*`.
- Une traduction n'a que des clés de `fr.json`, avec les mêmes paramètres.

## Ajouter ou corriger des traductions sans recompiler

Déposer des fichiers `<code>.json` dans `AppData/locales` (`/app/AppData/locales` dans l'image Docker),
puis redémarrer le serveur. Ils complètent ou remplacent, clé par clé, ceux livrés avec le serveur.
Un fichier invalide est ignoré et signalé dans les journaux.
