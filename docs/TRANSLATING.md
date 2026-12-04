# Traduire Amarre

Toute l'interface est traduisible : les pages du serveur, les e-mails, le viewer (prise en main dans le navigateur) et
le client desktop. Chaque langue a son propre fichier JSON dans `locales/`.

La langue vaut pour tout le serveur : l'administrateur la choisit dans **Configuration du serveur › Langue**. Seuls les
utilisateurs administrateurs du serveur voient ce réglage.

## Ajouter une langue

1. Copier `locales/fr.json` vers `locales/<code>.json`. Le code est une étiquette de langue standard : `en`, `es`,
   `pt-BR`, `de-CH`…
2. Remplacer `_meta.name` par le nom de la langue, écrit dans cette langue (`"English"`, `"Português (Brasil)"`).
   C'est ce nom qui apparaît dans le sélecteur.
3. Traduire les valeurs, sans toucher aux clés.
4. Tester :
   - **sans recompiler** : déposer le fichier dans `AppData/locales` (`/app/AppData/locales` dans l'image Docker),
     redémarrer le serveur, puis choisir la langue dans Configuration du serveur ;
   - **pour la livrer** : la laisser dans `locales/` et ouvrir une pull request.

Inutile de tout traduire d'un coup. Une clé absente s'affiche dans la langue parente, puis en français : `pt-BR`, puis
`pt`, puis `fr`. Une variante régionale (`pt-BR`) peut donc ne contenir que les messages qui diffèrent de `pt.json`.

Pour chaque fichier, la CI indique les clés encore manquantes. C'est un simple avertissement, qui ne bloque pas la
pull request. On peut aussi le vérifier en local :

```sh
python3 Utilities/check-locales.py
```

En revanche, les tests refusent une clé qui n'existe pas dans `fr.json`, ou un message dont les paramètres diffèrent de
ceux du français.

## Ce qu'il faut savoir sur les messages

Les messages suivent la syntaxe **ICU MessageFormat**.

### Paramètres

Les mots entre accolades sont remplacés à l'affichage. Il faut les garder tels quels (même nom), mais on peut les
déplacer dans la phrase :

```json
"desktop.prompt.message": "Allow {requester} from {organization} to control your computer?"
```

### Pluriel

```json
"devices.count": "{count, plural, =0 {no devices} one {# device} other {# devices}}"
```

- `#` est remplacé par le nombre.
- Les catégories dépendent de la langue : `one` et `other` en anglais ; `one`, `few`, `many` et `other` en polonais ou
  en russe. `=0`, `=1`… visent une valeur exacte.
- **`other` est obligatoire.**

### Choix selon une valeur

```json
"{role, select, admin {Administrator} other {User}}"
```

`other` est obligatoire ici aussi.

### Apostrophes et accolades

- Une apostrophe isolée s'écrit telle quelle : `l'agent`, `don't`.
- Pour afficher une accolade, il faut l'entourer d'apostrophes : `'{'`. Le même effet vaut pour un passage entier :
  `'{id}:{secret}'`.
- Une apostrophe placée juste avant une accolade se double : `''{name}''`.

### HTML

Certains messages contiennent des balises (`<a href="/deploy">…</a>`, `<strong>…</strong>`). Il faut les garder, en
écrivant les attributs entre guillemets doubles.

### Dates et nombres

Formats permis : `{date, date, short}`, `{date, date, full}`, `{date, time, short}`, `{n, number}`,
`{n, number, integer}` et `{n, number, percent}`.

Les autres formats (`medium`, `long`, `currency`…) sont refusés par les tests : le serveur et le viewer ne les
affichent pas de la même façon.

## Conventions et détails techniques

Voir [`locales/README.md`](../locales/README.md) : nommage des clés, utilisation dans le code, contrôles effectués par
les tests.
