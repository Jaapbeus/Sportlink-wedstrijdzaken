#!/usr/bin/env python3
"""Toets lokale instruction discovery in Codex en Claude Code zonder een model aan te roepen."""

import json
import os
import re
import subprocess
import sys
import tempfile
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
SUBMAP = ROOT / "FunctionApp"
KERNEN = (Path("AGENTS.md"), Path("FunctionApp/AGENTS.md"))
CLAUDE_BRONNEN = (Path("CLAUDE.md"), KERNEN[0], Path("FunctionApp/CLAUDE.md"), KERNEN[1])


class Laadfout(Exception):
    """Toon alleen de reden, nooit promptinhoud, gebruikerspaden of CLI-uitvoer."""


def lokaal(args, cwd, env):
    try:
        run = subprocess.run(args, cwd=cwd, env=env, capture_output=True, timeout=60)
    except FileNotFoundError:
        raise Laadfout(f"{args[0]} ontbreekt. Installeer de CLI of voeg deze toe aan PATH.") from None
    except subprocess.TimeoutExpired:
        raise Laadfout(f"{args[0]} gaf binnen 60 seconden geen laadresultaat.") from None
    except OSError:
        raise Laadfout(f"{args[0]} kan niet lokaal worden uitgevoerd.") from None
    if run.returncode:
        raise Laadfout(f"{args[0]} gaf exit {run.returncode}. Controleer of deze versie de lokale opdracht ondersteunt.")
    return run.stdout.decode("utf-8", errors="replace")


def promptteksten(uitvoer):
    try:
        berichten = json.loads(uitvoer)
    except ValueError:
        raise Laadfout("Codex gaf geen JSON bij `debug prompt-input`. Controleer de CLI-versie.") from None
    # Lees uitsluitend berichtinhoud uit de lijst of een `input`-omslag, nooit uit metadata.
    if isinstance(berichten, dict):
        berichten = berichten.get("input")
    if not isinstance(berichten, list):
        raise Laadfout("Onbekend Codex-formaat. De lijst van promptberichten ontbreekt.")
    teksten = []
    for bericht in berichten:
        if not isinstance(bericht, dict) or bericht.get("type", "message") != "message":
            continue
        inhoud = bericht.get("content")
        if isinstance(inhoud, str):
            teksten.append(inhoud)
        elif isinstance(inhoud, list):
            teksten.extend(deel["text"] for deel in inhoud
                          if isinstance(deel, dict) and isinstance(deel.get("text"), str))
    if not teksten:
        raise Laadfout("Onbekend Codex-formaat. De promptberichten bevatten geen leesbare tekstblokken.")
    return teksten


def controleer_codex(cwd, kernen, configuratiemap):
    env = dict(os.environ, CODEX_HOME=str(configuratiemap))
    teksten = promptteksten(lokaal(["codex", "debug", "prompt-input"], cwd, env))
    # (blokindex, offset) werkt voor een gedeeld tekstblok en voor aparte berichten, in verzendvolgorde.
    posities = [next(((i, tekst.index(kern)) for i, tekst in enumerate(teksten) if kern in tekst), None)
                for kern in kernen]
    aanwezig = [p is not None for p in posities]
    regel = f"Codex {cwd.relative_to(ROOT).as_posix()} | AGENTS.md={aanwezig[0]} FunctionApp/AGENTS.md={aanwezig[1]}"
    verwacht_sub = cwd == SUBMAP
    volgorde = all(aanwezig) and posities[0] < posities[1]
    print(regel + (f" volgorde={volgorde}" if verwacht_sub else ""), flush=True)
    if aanwezig != [True, verwacht_sub] or (verwacht_sub and not volgorde):
        raise Laadfout("Codex laadde de verwachte volledige instructietekst of volgorde niet. Controleer de weergave en het contextbudget.")


def claude_paden(uitvoer, cwd):
    # /context geeft lokale Memory Files als tabel. Alleen bekende, werkelijk tot dit project behorende paden tellen.
    regels = re.findall(r"^\|\s*Project\s*\|\s*([^|]+?)\s*\|", uitvoer, re.MULTILINE)
    if not regels:
        raise Laadfout("Claude /context gaf geen herkenbare Project-rijen. Controleer de CLI-versie en Memory Files.")
    paden = {(cwd / cel.strip().strip("`")).resolve() for cel in regels}
    return {bron for bron in CLAUDE_BRONNEN if ROOT / bron in paden}


def controleer_claude(cwd, toestemming, project):
    with tempfile.TemporaryDirectory() as config:
        if toestemming:
            instellingen = {str(pad): {"hasClaudeMdExternalIncludesApproved": True, "hasTrustDialogAccepted": True}
                            for pad in (project, ROOT, SUBMAP)}
            (Path(config) / ".claude.json").write_text(json.dumps({"projects": instellingen}), encoding="utf-8")
        # /context is lokaal. Ook een onverwachte provider-aanroep kan de echte model-API hier niet bereiken.
        env = dict(os.environ, CLAUDE_CONFIG_DIR=config, CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC="1",
                   ANTHROPIC_BASE_URL="http://127.0.0.1:1")
        for provider in ("CLAUDE_CODE_USE_BEDROCK", "CLAUDE_CODE_USE_VERTEX", "CLAUDE_CODE_USE_FOUNDRY"):
            env.pop(provider, None)
        args = ["claude", "-p", "--no-session-persistence", "--tools", "", "--strict-mcp-config",
                "--setting-sources", "project", "/context"]
        paden = claude_paden(lokaal(args, cwd, env), cwd)
    rapport = " ".join(f"{pad.as_posix()}={pad in paden}" for pad in CLAUDE_BRONNEN)
    print(f"Claude {cwd.relative_to(ROOT).as_posix()} | include-toestemming={toestemming} {rapport}", flush=True)
    if cwd == ROOT:
        geldig = paden == set(CLAUDE_BRONNEN[:2])
    elif toestemming:
        geldig = set(KERNEN) <= paden
    else:
        # De stubrijen zijn diagnostiek. Alleen de submapkern is hier vereist; de rootimport kan verschillen.
        geldig = KERNEN[1] in paden
    if not geldig:
        raise Laadfout("Claude /context vermeldt andere projectbronnen dan vereist voor deze werkmap en toestemming.")


def main():
    try:
        # Codex mag het afsluitende regeleinde weglaten; controleer de volledige overige tekst.
        kernen = [(ROOT / pad).read_text(encoding="utf-8").removesuffix("\n") for pad in KERNEN]
        if not all(kernen):
            raise Laadfout("Een van de twee AGENTS.md-bestanden is leeg.")
        with tempfile.TemporaryDirectory() as config:
            for cwd in (ROOT, SUBMAP):
                controleer_codex(cwd, kernen, config)
        # Claude koppelt worktrees soms aan de hoofd-checkout. Zet toestemming alleen in de tijdelijke fixture.
        gitdir = lokaal(["git", "rev-parse", "--path-format=absolute", "--git-common-dir"], ROOT, os.environ).strip()
        for cwd, toestemming in ((ROOT, False), (SUBMAP, False), (SUBMAP, True)):
            controleer_claude(cwd, toestemming, Path(gitdir).resolve().parent)
    except (OSError, UnicodeError):
        print("FOUT: de lokale tekst- of configuratiebestanden konden niet worden gelezen of aangemaakt.", file=sys.stderr)
        return 1
    except Laadfout as fout:
        print(f"FOUT: {fout}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
