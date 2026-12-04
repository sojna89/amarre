#!/usr/bin/env python3
"""Clés de locales/fr.json absentes des autres langues : avertissement dans la CI, sans la faire échouer.

Une clé manquante s'affiche en français (repli), l'interface reste donc utilisable. Les erreurs
(JSON invalide, clé inconnue du français, paramètres différents) sont, elles, refusées par les tests
(Server.Tests/Localization/LocaleFilesTests).

Usage : python3 Utilities/check-locales.py [dossier locales]
"""
import json
import os
import sys

REFERENCE = "fr"
MAX_LISTED = 20


def messages(path):
    with open(path, encoding="utf-8") as f:
        data = json.load(f)
    return {k for k in data if not k.startswith("_")}


def main():
    root = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "locales")
    reference = messages(os.path.join(root, f"{REFERENCE}.json"))
    in_ci = os.environ.get("GITHUB_ACTIONS") == "true"

    for name in sorted(os.listdir(root)):
        code, ext = os.path.splitext(name)
        if ext != ".json" or code == REFERENCE:
            continue
        missing = sorted(reference - messages(os.path.join(root, name)))
        done = 100 * (len(reference) - len(missing)) // len(reference)
        if not missing:
            print(f"{code} : complet ({len(reference)} messages).")
            continue
        listed = ", ".join(missing[:MAX_LISTED]) + (" …" if len(missing) > MAX_LISTED else "")
        text = f"{code} : {len(missing)} clés sur {len(reference)} non traduites ({done} % traduit), affichées en français : {listed}"
        print(f"::warning file=locales/{name}::{text}" if in_ci else text)
    return 0


if __name__ == "__main__":
    sys.exit(main())
