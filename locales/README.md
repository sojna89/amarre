# Traductions

Un fichier JSON par langue : `fr.json`, `en.json`, `pt-BR.json`…
**`fr.json` est la référence** : toute clé existe d'abord en français, et c'est le dernier recours
(`pt-BR` → `pt` → `fr` → clé affichée telle quelle).

La langue est commune à tout le serveur : **Configuration du serveur › Langue** (liste des fichiers présents, nom tiré
de `_meta.name`). Pour traduire ou ajouter une langue : [`docs/TRANSLATING.md`](../docs/TRANSLATING.md).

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
- `desktop.*` pour le client desktop (Windows, Linux) : seules ces clés y sont embarquées et envoyées.
- `model.<Type>.<Propriété>` pour le nom affiché d'une propriété (`model.Device.AgentVersion`, utilisé pour le tri des appareils).
- `enum.<Type>.<Valeur>` pour une valeur d'énumération affichée (`enum.RepeatInterval.Daily`).
- `validation.*` pour les messages génériques des formulaires (`validation.required`), `identity.<Code>` pour les erreurs
  d'ASP.NET Identity (`identity.PasswordTooShort`).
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
- Formulaires : `<LocalizedDataAnnotationsValidator />` à la place de `<DataAnnotationsValidator />`. Les attributs
  (`[Required]`, `[StringLength]`, `[EmailAddress]`…) prennent sans rien écrire le message `validation.*` correspondant,
  avec `{field}` (nom du champ), `{min}`, `{max}`, `{other}`. Nom du champ : `[Display(Name = "account.field.email")]` (une clé).
  Message propre à un champ : `ErrorMessage = "account.validation.passwordMismatch"` (une clé : un texte écrit en dur
  n'est pas affiché).
- Pages de compte : un message d'état d'erreur commence par `account.status.errorPrefix` (« Erreur ») pour s'afficher en
  rouge ; les clés `account.error.*` doivent donc commencer par ce mot dans chaque langue.
- Messages produits côté serveur (hubs, `DataService`, e-mails) : injecter `IStringLocalizer` et traduire à la source ;
  la langue étant celle du serveur, le texte part déjà traduit (toast, viewer, client desktop). Raisons d'échec
  partagées : `result.*` (`result.userNotFound`). Les réponses d'erreur de l'API REST restent en anglais (intégrations).
- Page du viewer (`Viewer.cshtml`) : `@L["viewer.…"]` comme dans les composants.
- Viewer (TypeScript) : `t("viewer.connect")`, `t("viewer.devices", { count })` depuis `src/I18n.js`.
- Client desktop : `Text="{l:T desktop.main.viewers}"` dans les vues Avalonia
  (`xmlns:l="using:Remotely.Desktop.UI.Localization"`), `DesktopText.Get("desktop.chat.header", new { organization })` en C#.
  Le français de `fr.json` est embarqué dans l'exécutable (textes avant la connexion) ; au démarrage et à chaque
  changement de serveur, le client demande au serveur sa langue et ses messages `desktop.*` (`GET api/localization/desktop`,
  traductions de `AppData/locales` comprises) et les fenêtres ouvertes se mettent à jour.

## Contrôles (tests `Server.Tests/Localization`)

- Chaque message est un ICU valide, avec des formats portables.
- Chaque clé utilisée dans le code (`L["…"]`, `L.Label("…")`, `L.Html("…")`, `[Display(Name = "…")]`, `ErrorMessage = "…"`, `t("…")`,
  `DesktopText.Get("…")`, `{l:T …}`) existe dans `fr.json` ; celles du viewer commencent par `viewer.`, celles du client desktop par `desktop.`.
- Aucun texte écrit en dur dans les vues du client desktop (`.axaml`) ni dans ses boîtes de dialogue.
- Chaque propriété d'un modèle affichée par `L.DisplayName` a sa clé `model.*`, chaque valeur d'énumération affichée par `L.EnumValue` sa clé `enum.*`.
- Une traduction n'a que des clés de `fr.json`, avec les mêmes paramètres.
- Clés de `fr.json` absentes d'une traduction : simple avertissement dans la CI (`Utilities/check-locales.py`).
- Aucune raison d'échec écrite en dur dans les hubs et `DataService` (`Result.Fail("…")`, `ShowMessage("…")`).
- Chaque erreur d'Identity a sa clé `identity.*` ; chaque `account.error.*` commence par `account.status.errorPrefix` ;
  aucun formulaire n'utilise `<DataAnnotationsValidator />`.

## Ajouter ou corriger des traductions sans recompiler

Déposer des fichiers `<code>.json` dans `AppData/locales` (`/app/AppData/locales` dans l'image Docker),
puis redémarrer le serveur. Ils complètent ou remplacent, clé par clé, ceux livrés avec le serveur.
Un fichier invalide est ignoré et signalé dans les journaux.
