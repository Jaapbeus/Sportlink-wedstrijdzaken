#!/usr/bin/env python3
"""check-workflow-triggers.py (#2097)

Faalt als een workflow start op `pull_request_target`. GitHub blokkeert dat event sinds
2 december 2026 standaard in publieke repo's. Zo'n run eindigt als startup_failure, zonder job
en zonder check op de PR, dus de uitval valt niemand op.

De controle leest de geparste triggerwaarde, niet de tekst: YAML kent te veel schrijfwijzen
(quotes, escapes, ankers, flow-notatie) om met een zoekopdracht te dekken. Een bestand dat niet
te parsen is of geen trigger heeft, telt als fout.

Vereist PyYAML (in build.yml geïnstalleerd). Zelftest: check-workflow-triggers.test.py.
"""
import pathlib
import sys

import yaml

VERBODEN = "pull_request_target"


def triggers(tekst):
    """De eventnamen onder `on`. BaseLoader houdt `on` een tekst in plaats van de waarde True."""
    document = yaml.load(tekst, Loader=yaml.BaseLoader)
    if not isinstance(document, dict) or not document.get("on"):
        raise ValueError("geen trigger onder 'on' gevonden")
    waarde = document["on"]
    return [waarde] if isinstance(waarde, str) else list(waarde)


def controleer(map_):
    bestanden = sorted(p for p in pathlib.Path(map_).iterdir() if p.suffix in (".yml", ".yaml"))
    if not bestanden:
        return [f"{map_}: geen workflows gevonden"], 0
    fouten = []
    for pad in bestanden:
        try:
            gevonden = triggers(pad.read_text(encoding="utf-8"))
        except (yaml.YAMLError, ValueError) as fout:
            fouten.append(f"{pad}: trigger niet te lezen ({type(fout).__name__})")
            continue
        if VERBODEN in gevonden:
            fouten.append(f"{pad}: start op {VERBODEN}; GitHub blokkeert dat event in publieke repo's. Gebruik pull_request.")
    return fouten, len(bestanden)


if __name__ == "__main__":
    wortel = pathlib.Path(__file__).resolve().parents[2]
    fouten, aantal = controleer(sys.argv[1] if len(sys.argv) > 1 else wortel / ".github" / "workflows")
    for fout in fouten:
        print(f"::error::{fout}")
    if fouten:
        sys.exit(1)
    print(f"OK — {aantal} workflows, geen enkele start op {VERBODEN}.")
