#!/usr/bin/env python3
"""check-agent-instructies.mutaties.py (#1580) — bewijst dat de tests van de guard echt bewaken.

Een groene guard bewijst niets zolang niet vaststaat dat hij ook rood kan worden, en een groene
testsuite bewijst niets zolang niet vaststaat dat zij rood wordt als de guard stuk is. Bij de derde
review van #1580 bleek dat het uitschakelen van de leegtecontrole alle 33 tests liet slagen.

Deze runner maakt per guardregel één mutant: een kopie van `check-agent-instructies.py` waarin precies
die regel is uitgeschakeld. Daarna draait hij de testsuite tegen de mutant en eist dat die ROOD wordt.
Overleeft een mutant, dan mist er een test of is de regel overbodig. Eerst draait de ongewijzigde kopie:
die moet groen zijn, anders zegt "rood" niets.

Een mutatie die zijn doeltekst niet meer vindt (de guard is herschreven) faalt óók: een
mutatielijst die stilzwijgend niets meer muteert is hetzelfde als geen lijst.

Een mutant draait de suite met `unittest`-failfast (#1931): hij is gedood zodra één test rood wordt,
de rest van de suite voegt dan niets toe. Een overlevende mutant draait vanzelf alle tests. De
basislijn draait zonder failfast, zodat een kapotte ongewijzigde guard alle falende tests toont.

    python3 scripts/ci/check-agent-instructies.mutaties.py            # alle mutaties, parallel
    python3 scripts/ci/check-agent-instructies.mutaties.py --lijst    # alleen de namen

Draagbaar: Python 3.9+, alleen standaardbibliotheek. Wijzigt geen repositorybestanden; alles gebeurt
in een tijdelijke map.
"""

from __future__ import annotations

import os
import shutil
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from typing import List, NamedTuple

CI = Path(__file__).resolve().parent
GUARD = "check-agent-instructies.py"
TESTS = "check-agent-instructies.test.py"
HULP = ("sync-skills.py",)


class Mutatie(NamedTuple):
    naam: str
    oud: str
    nieuw: str
    aantal: int = 1  # hoe vaak `oud` in de guard voorkomt; wijkt dat af, dan is de mutatielijst verouderd


def tekst(*delen: str) -> str:
    return "".join(delen)


MUTATIES: List[Mutatie] = [
    # ── inventarisatie en tweede laadpaden (#1580) ─────────────────────────────────────────────
    Mutatie("kanaal .claude/commands niet verboden", '    (".claude", "commands"): "slash-commands",\n', ""),
    Mutatie("kanaal .claude/agents niet verboden", '    (".claude", "agents"): "subagent-definities",\n', ""),
    Mutatie("kanaal .claude/output-styles niet verboden", '    (".claude", "output-styles"): "output styles",\n', ""),
    Mutatie("kanaal .claude/rules niet verboden", '    (".claude", "rules"): "regelbestanden",\n', ""),
    Mutatie("kanaal .codex/skills niet verboden", '    (".codex", "skills"): "Codex-skills buiten .agents/skills",\n', ""),
    Mutatie("kanaal .codex/prompts niet verboden", '    (".codex", "prompts"): "Codex-prompts",\n', ""),
    Mutatie("kanaal .codex/agents niet verboden", '    (".codex", "agents"): "Codex-agents",\n', ""),
    Mutatie("kanaal .codex/rules niet verboden", '    (".codex", "rules"): "Codex-regels",\n', ""),
    Mutatie("kanaal .codex/commands niet verboden", '    (".codex", "commands"): "Codex-commands",\n', ""),
    Mutatie("kanaalcontrole uitgeschakeld", "        gevonden = deel_van_kanaal(delen)\n        if gevonden:", "        gevonden = None\n        if gevonden:"),
    Mutatie("kanaal alleen in de root gezocht", "    for i in range(len(delen) - 2):  # er moet", "    for i in range(min(1, len(delen) - 2)):  # er moet"),
    Mutatie("geneste skills toegestaan", "SKILLMAPPEN and i > 0:", "SKILLMAPPEN and False:"),
    Mutatie("alleen .claude/skills als geneste skillmap", 'SKILLMAPPEN = {(".claude", "skills"), (".agents", "skills")}', 'SKILLMAPPEN = {(".claude", "skills")}'),
    Mutatie("AGENTS.override.md toegestaan", 'if delen[-1] == "AGENTS.override.md":', "if False:"),
    # ── git-tracking en uitgesloten mappen ──────────────────────────────────────────────────────
    Mutatie("falende git stil overgeslagen", "    git_fouten = [f\"git ls-files faalt", "    git_fouten = [] if True else [f\"git ls-files faalt"),
    Mutatie("git-tracking genegeerd", "            self.getrackt.add(rel)\n", "            pass\n"),
    Mutatie("bestanden() kijkt alleen naar de werkboom", "return (self.aanwezig | self.getrackt) - self.symlinks", "return self.aanwezig - self.symlinks"),
    Mutatie("getrackt-maar-verwijderd crasht niet meer opgevangen", "            if not os.path.lexists(self.root / rel):\n                continue", "            if False:\n                continue"),
    # ── symlinks ────────────────────────────────────────────────────────────────────────────────
    Mutatie("symlinkcontrole uitgeschakeld", "if delen[-1] in INSTRUCTIEBESTANDEN or INSTRUCTIEMAPPEN.intersection(delen):", "if False:"),
    Mutatie("symlinks op instructiemappen toegestaan", "or INSTRUCTIEMAPPEN.intersection(delen):", "or False:"),
    Mutatie("symlinks op instructiebestanden toegestaan", "if delen[-1] in INSTRUCTIEBESTANDEN or", "if False or"),
    Mutatie("symlinks niet herkend bij de doorloop", "                if volledig.is_symlink():\n                    self.symlinks.add(rel)", "                if False:\n                    self.symlinks.add(rel)"),
    Mutatie("getrackte symlinks (mode 120000) niet herkend", 'if kop.split(b" ")[0] == b"120000":', "if False:"),
    Mutatie("map .claude niet als instructiemap gezien", 'INSTRUCTIEMAPPEN = {".claude", ".agents", ".codex"}', 'INSTRUCTIEMAPPEN = {".agents", ".codex"}'),
    Mutatie("map .agents niet als instructiemap gezien", 'INSTRUCTIEMAPPEN = {".claude", ".agents", ".codex"}', 'INSTRUCTIEMAPPEN = {".claude", ".codex"}'),
    Mutatie("map .codex niet als instructiemap gezien", 'INSTRUCTIEMAPPEN = {".claude", ".agents", ".codex"}', 'INSTRUCTIEMAPPEN = {".claude", ".agents"}'),
    Mutatie("CLAUDE.local.md niet als instructiebestand gezien", 'INSTRUCTIEBESTANDEN = {"AGENTS.md", "CLAUDE.md", "CLAUDE.local.md", "AGENTS.override.md"}', 'INSTRUCTIEBESTANDEN = {"AGENTS.md", "CLAUDE.md", "AGENTS.override.md"}'),
    Mutatie("AGENTS.override.md niet als instructiebestand gezien", 'INSTRUCTIEBESTANDEN = {"AGENTS.md", "CLAUDE.md", "CLAUDE.local.md", "AGENTS.override.md"}', 'INSTRUCTIEBESTANDEN = {"AGENTS.md", "CLAUDE.md", "CLAUDE.local.md"}'),
    # ── settings en config ──────────────────────────────────────────────────────────────────────
    # ── leeg en witruimte ───────────────────────────────────────────────────────────────────────
    Mutatie("leegtecontrole uitgeschakeld", 'if not tekst.replace("\\ufeff", "").strip():', "if False:"),
    Mutatie("witruimte telt als inhoud", 'if not tekst.replace("\\ufeff", "").strip():', 'if not tekst.replace("\\ufeff", ""):'),
    Mutatie("BOM telt als inhoud", 'if not tekst.replace("\\ufeff", "").strip():', "if not tekst.strip():"),
    # ── omvang ──────────────────────────────────────────────────────────────────────────────────
    Mutatie("ontbrekend plafondbestand toegestaan", "    if gelezen is None:\n        return [f", "    if gelezen is None:\n        return [], []\n        return [f"),
    Mutatie("groei boven het plafond toegestaan", "        elif meting > plafond:", "        elif False:"),
    Mutatie("groei met een byte toegestaan", "        elif meting > plafond:", "        elif meting > plafond + 1:"),
    Mutatie("onderhoudswaarschuwing uitgeschakeld", "        elif meting > plafond * ONDERHOUDSPERCENTAGE // 100:", "        elif False:"),
    Mutatie("waarschuwing al bij exact 80%", "        elif meting > plafond * ONDERHOUDSPERCENTAGE // 100:", "        elif meting >= plafond * ONDERHOUDSPERCENTAGE // 100:"),
    Mutatie("waarschuwing blokkeert de guard", "            waarschuwingen.append(f\"{sleutel}:", "            fouten.append(f\"{sleutel}:"),
    Mutatie("waarschuwing ontbreekt in CLI", '        print(f"::warning::{waarschuwing}")', '        pass'),
    Mutatie("bestand zonder plafond toegestaan", "        if plafond is None:", "        if False:"),
    Mutatie("verouderd plafond toegestaan", "    for sleutel in sorted(set(plafonds) - set(gemeten)):", "    for sleutel in sorted(set(plafonds) - set(plafonds)):"),
    Mutatie("ongeldige plafondregel toegestaan", "for regel in ongeldig]", "for regel in []]"),
    Mutatie("scheidingstekens tellen niet mee", "KETEN_SCHEIDING_BYTES * (len(keten) - 1)", "0 * (len(keten) - 1)"),
    Mutatie("scheidingstekens tellen maar één keer", "KETEN_SCHEIDING_BYTES * (len(keten) - 1)", "KETEN_SCHEIDING_BYTES"),
    Mutatie("omvang in tekens in plaats van bytes", "grootte = {p.parent: len(p.read_bytes()) for p in agents}", 'grootte = {p.parent: len(p.read_bytes().decode("utf-8")) for p in agents}'),
    Mutatie("keten negeert bovenliggende mappen", "if d == pad.parent or d in pad.parent.parents]", "if d == pad.parent]"),
    Mutatie("geen ketenmeting", "        if len(keten) > 1:\n            gemeten", "        if False:\n            gemeten"),
    Mutatie("ketenvolgorde onbelangrijk maar diepte genegeerd", "for d in sorted(grootte, key=lambda x: len(x.parts))", "for d in list(grootte)[:2]"),
    Mutatie("omvangcontrole niet aangeroepen", "        + controleer_omvang(inv, waarschuwingen if waarschuwingen is not None else [])\n", "        + []\n"),
    Mutatie("root-maximum genegeerd", "        if meting > maximum:", "        if False:"),
    Mutatie("plafond boven het maximum toegestaan", "        if plafond is not None and plafond > maximum:", "        if False:"),
    Mutatie("root-maximum een byte te ruim", "ROOT_MAX_BYTES = 27 * 1024 ", "ROOT_MAX_BYTES = 27 * 1024 + 1 "),
    Mutatie("submap-maximum een byte te ruim", "SUBMAP_MAX_BYTES = 4 * 1024 ", "SUBMAP_MAX_BYTES = 4 * 1024 + 1 "),
    Mutatie("keten-maximum een byte te ruim", "KETEN_MAX_BYTES = 30 * 1024 ", "KETEN_MAX_BYTES = 30 * 1024 + 1 "),
    Mutatie("keten-maximum gelijk aan het Codex-budget", "KETEN_MAX_BYTES = 30 * 1024 ", "KETEN_MAX_BYTES = 32 * 1024 "),
    Mutatie("submap telt als root", '    return ROOT_MAX_BYTES if pad == "AGENTS.md" else SUBMAP_MAX_BYTES', "    return ROOT_MAX_BYTES"),
    Mutatie("keten telt als bestand", '    if soort == "keten":\n        return KETEN_MAX_BYTES', "    if soort == \"keten\":\n        return ROOT_MAX_BYTES"),
    # ── leesbaarheid (#1898) ────────────────────────────────────────────────────────────────────
    Mutatie("leesbaarheid niet aangeroepen", "        + controleer_leesbaarheid(inv)\n", "        + []\n"),
    Mutatie("regelmaximum genegeerd", "            if len(regel) > REGEL_MAX_CHARS:", "            if False:"),
    Mutatie("regelmaximum een teken te ruim", "REGEL_MAX_CHARS = 600", "REGEL_MAX_CHARS = 601"),
    Mutatie("regellengte in bytes i.p.v. tekens", "            if len(regel) > REGEL_MAX_CHARS:", "            if len(regel.encode(\"utf-8\")) > REGEL_MAX_CHARS:"),
    Mutatie("canary niet vereist", "        if not inhoud or not inhoud[-1].startswith(CANARY_PREFIX):", "        if False:"),
    Mutatie("canary op eerste i.p.v. laatste regel", "inhoud[-1].startswith(CANARY_PREFIX)", "inhoud[0].startswith(CANARY_PREFIX)"),
    Mutatie("canary ergens in het bestand volstaat", "        if not inhoud or not inhoud[-1].startswith(CANARY_PREFIX):", "        if not any(r.startswith(CANARY_PREFIX) for r in inhoud):"),
    # ── bestaande regels uit #1579 ──────────────────────────────────────────────────────────────
    Mutatie("stub zonder AGENTS.md toegestaan", '    if not agents.is_file():\n        return [f"{rel}: geen AGENTS.md ernaast', '    if False:\n        return [f"{rel}: geen AGENTS.md ernaast'),
    Mutatie("stublengte onbegrensd", "    if len(tekst.encode(\"utf-8\")) > STUB_MAX_BYTES:", "    if False:"),
    Mutatie("stubinhoud onbegrensd", "    if regels not in TOEGESTANE_STUBS:", "    if False:"),
    Mutatie("stubzin in bron toegestaan", "    if STUB_ZIN in bron_regels:", "    if False:"),
    Mutatie("ontbrekende root-AGENTS.md toegestaan", "    if root / \"AGENTS.md\" not in agents:", "    if False:"),
    Mutatie("generatorkop toegestaan", '        if "GEGENEREERD BESTAND" in tekst:', "        if False:"),
    Mutatie("AGENTS.md zonder stub toegestaan", '        if not pad.with_name("CLAUDE.md").is_file():', "        if False:"),
    Mutatie("onafgesloten codeblok in AGENTS.md toegestaan", "        _, regel = splits_codeblokken(tekst)\n        if regel:\n            fouten.append(f\"{rel}:{regel}", "        regel = None\n        if regel:\n            fouten.append(f\"{rel}:{regel}"),
    Mutatie("stubs niet gecontroleerd", "    for stub in stubs:\n        fouten.extend(controleer_stub(stub, root))", "    for stub in stubs:\n        pass"),
    Mutatie("verplichte skill mag ontbreken", "        if not (bron / naam / \"SKILL.md\").is_file():", "        if False:"),
    Mutatie("onafgesloten codeblok in skill toegestaan", " if opening else []", " if False else []"),
    Mutatie("skillreferenties overgeslagen", '.glob("*/**/*.md")', '.glob("*/SKILL.md")'),
    Mutatie("ontbrekend lokaal linkdoel toegestaan", "if not bestand.is_file() or not bestand.resolve()", "if not bestand.resolve()"),
    Mutatie("link naar bestand buiten de repository toegestaan", " or not bestand.resolve().is_relative_to(root.resolve())", ""),
    Mutatie("vier spaties weer onvoorwaardelijk als code behandeld", "        regel = regel[citaat.end():]\n", "        regel = regel[citaat.end():]\n        if regel.startswith('    '):\n            proza.append('')\n            continue\n"),
    Mutatie("inspringing van lijstitems genegeerd", "            regel, nieuw_item = lijstinhoud(regel, marges)", "            nieuw_item = False"),
    Mutatie("ingesprongen code onderbreekt een alinea", 'regel.startswith("    ") and not alinea', 'regel.startswith("    ")'),
    Mutatie("link in inline code gecontroleerd", "    proza = CODE_SPAN.sub(", "    ongebruikt = CODE_SPAN.sub("),
    Mutatie("skillkopieën niet vergeleken", 'fouten = list(SYNC["verschillen"](root))', "fouten = []"),
    # ── tracking in elke vorm, kapotte git, metadatamap (review ronde 1) ───────────────────────────
    Mutatie("tracking alleen voor gewone bestanden", "    for pad in sorted(inv.index):", "    for pad in sorted(inv.getrackt - inv.symlinks):"),
    Mutatie("index wordt niet gevuld", "            self.index.add(rel)\n", "            pass\n"),
    Mutatie("getrackte CLAUDE.local.md toegestaan", 'if pad.split("/")[-1] == "CLAUDE.local.md":\n            fouten.append(f"{pad}: CLAUDE.local.md is persoonlijk', 'if False:\n            fouten.append(f"{pad}: CLAUDE.local.md is persoonlijk'),
    Mutatie("getrackte .mcp.json toegestaan", 'if pad == ".mcp.json" or pad.endswith("/.mcp.json"):', "if False:"),
    Mutatie("getrackte settings.local.json toegestaan", 'if pad.split("/")[-2:] == [".claude", "settings.local.json"]:', "if False:"),
    Mutatie("kapotte git-verwijzing telt als afwezig", 'if not os.path.lexists(self.root / ".git"):', 'if not (self.root / ".git").exists():'),
    Mutatie("instructiebestand onder metadatamap toegestaan", "if len(delen) >= 2 and delen[-2] in INSTRUCTIEMAPPEN and delen[-1] in INSTRUCTIEBESTANDEN:", "if False:"),
    Mutatie("metadatamap alleen .claude", "if len(delen) >= 2 and delen[-2] in INSTRUCTIEMAPPEN and", 'if len(delen) >= 2 and delen[-2] == ".claude" and'),
    Mutatie("Codex-hookbestand toegestaan", 'if pad == ".codex/hooks.json" or pad.endswith("/.codex/hooks.json"):', "if False:"),
    # ── toelatingsmatrix settings (review ronde 1) ──────────────────────────────────────────────────
    Mutatie("settings niet gecontroleerd", 'if delen[-2:] == [".claude", "settings.json"]:', "if False:"),
    Mutatie("ongeldige settings-JSON toegestaan", "    except (ValueError, OSError):\n        return [f\"{pad}: geen geldige JSON", "    except (ValueError, OSError):\n        return []  # [f\"{pad}: geen geldige JSON"),
    Mutatie("settings die geen object zijn toegestaan", "    if not isinstance(data, dict):\n        return [f\"{pad}: geen JSON-object\"]", "    if not isinstance(data, dict):\n        return []"),
    Mutatie("settings-matrix genegeerd", "for sleutel in sorted(set(data) - SETTINGS_TOEGESTAAN):", "for sleutel in sorted(set(data) & set()):"),
    Mutatie("permissions-matrix genegeerd", "for sleutel in sorted(set(rechten) - PERMISSIONS_TOEGESTAAN):", "for sleutel in sorted(set(rechten) & set()):"),
    Mutatie("permissions.additionalDirectories toegestaan", 'PERMISSIONS_TOEGESTAAN = {"allow", "deny", "ask"}', 'PERMISSIONS_TOEGESTAAN = {"allow", "deny", "ask", "additionalDirectories"}'),
    # ── Codex-config via TOML-structuur (review ronde 1) ─────────────────────────────────────────────
    Mutatie("codex-config niet gecontroleerd", 'if delen[-2:] == [".codex", "config.toml"]:', "if False:"),
    Mutatie("ongeldige TOML toegestaan", "            except TomlFout as fout:\n                fouten.append(", "            except TomlFout as fout:\n                continue\n                fouten.append("),
    Mutatie("TOML: commentaar niet overgeslagen", '            elif c == "#":', "            elif False:"),
    Mutatie("TOML: gepunte sleutels niet gevolgd", '            if i < n and s[i] == ".":', "            if False:"),
    Mutatie("TOML: unicode-escape niet gedecodeerd", '                elif e in "uU":', "                elif False:"),
    Mutatie("TOML: inline-tabelsleutels niet verzameld", "                paden.append(nieuw)\n", "                pass\n"),
    Mutatie("TOML: array-tabellen niet gelezen", '        if s.startswith("[[", i) or s[i] == "[":\n            dubbel = s.startswith("[[", i)', '        if s[i] == "[":\n            dubbel = False'),
    Mutatie("TOML: meerregelige string eindigt te vroeg", "            if meerregelig:\n                if c == q:", "            if False:\n                if c == q:"),
    Mutatie("TOML: tabelkop niet vastgelegd", "            paden.append(tabel)\n", "            pass\n"),
    Mutatie("TOML: gequote sleutels niet gelezen", '            if s[i] in "\\"\'":\n                tekst_, i = tekenreeks(i)', '            if False:\n                tekst_, i = tekenreeks(i)'),
    Mutatie("TOML: BOM niet verwijderd", 'tekst.lstrip("\\ufeff")', "tekst"),
    Mutatie("TOML: backslash ook in literal string als escape", '            if q == \'"\' and c == "\\\\":', '            if c == "\\\\":'),
    Mutatie("Codex-toelatingslijst genegeerd", "        if pad[0] in CODEX_TOEGESTAAN and (len(pad) == 1 or pad[0] in CODEX_TOEGESTAAN_TABELLEN):\n            continue", "        if True:\n            continue"),
    Mutatie("Codex-subsleutels van een scalar toegestaan", "(len(pad) == 1 or pad[0] in CODEX_TOEGESTAAN_TABELLEN)", "(True)"),
    Mutatie("Codex-tabel zonder vrije subsleutels", 'CODEX_TOEGESTAAN_TABELLEN = {"sandbox_workspace_write"}', "CODEX_TOEGESTAAN_TABELLEN = set()"),
    Mutatie("Codex-profielen niet als hoofdniveau gezien", 'if pad[0] == "profiles":\n            if len(pad) <= 2:', 'if False:\n            if len(pad) <= 2:'),
    Mutatie("Codex-profielkop wordt geweigerd", "            if len(pad) <= 2:\n                continue", "            if len(pad) <= 1:\n                continue"),
    Mutatie("Codex-profielinhoud niet gestript", "            pad = pad[2:]\n", "            pass\n"),
    Mutatie("TOML: CR vóór regeleinde bij linecontinuation niet herkend", 'elif meerregelig and e in " \\t\\r\\n":', 'elif meerregelig and e in " \\t\\n":'),
    Mutatie("TOML: backslash zonder regeleinde toegestaan", '                    if not (s.startswith("\\n", j) or s.startswith("\\r\\n", j)):', "                    if False:"),
    Mutatie("TOML: CRLF-linecontinuation alleen met LF", 's.startswith("\\r\\n", j)', "False"),
    Mutatie("Codex granular-subpaden genegeerd", "        if pad in CODEX_TOEGESTAAN_SUBPADEN:\n            continue\n", "        if False:\n            continue\n"),
    Mutatie("Codex granular niet toegestaan", '    ("approval_policy", "granular"),\n', ""),
    Mutatie("Codex granular.mcp_elicitations niet toegestaan", '("approval_policy", "granular", "mcp_elicitations"), ', ""),
    Mutatie("Codex granular.rules niet toegestaan", '("approval_policy", "granular", "rules"),\n', "\n"),
    Mutatie("Codex granular.sandbox_approval niet toegestaan", '("approval_policy", "granular", "sandbox_approval"), ', ""),
    Mutatie("Codex granular.skill_approval niet toegestaan", ', ("approval_policy", "granular", "skill_approval"),\n', ",\n"),
    Mutatie("Codex granular.request_permissions niet toegestaan", '    ("approval_policy", "granular", "request_permissions"),\n', ""),
    Mutatie("Codex granular: vrije subsleutels", '    ("approval_policy", "granular"),\n', '    ("approval_policy", "granular"),\n    ("approval_policy", "granular", "nieuwe_sleutel"),\n'),
    # ── budget, onderhoudsdoel, verplichte skills en waarschuwingen (review ronde 1) ────────────────────
    Mutatie("Codex-budget verdubbeld", "CODEX_MAX_BYTES = 32 * 1024 ", "CODEX_MAX_BYTES = 64 * 1024 "),
    Mutatie("Codex-budget een byte te ruim", "CODEX_MAX_BYTES = 32 * 1024 ", "CODEX_MAX_BYTES = 32 * 1024 + 1 "),
    Mutatie("onderhoudsdoel verruimd", "ONDERHOUDSPERCENTAGE = 80 ", "ONDERHOUDSPERCENTAGE = 81 "),
    Mutatie("onderhoudsdoel te krap", "ONDERHOUDSPERCENTAGE = 80 ", "ONDERHOUDSPERCENTAGE = 79 "),
    Mutatie("scheidingstekens tellen drie bytes", "KETEN_SCHEIDING_BYTES = 2 ", "KETEN_SCHEIDING_BYTES = 3 "),
    Mutatie("skill autonoom niet verplicht", 'VERPLICHTE_SKILLS = {"autonoom", "release", "sluitsessie", "startdebug"}', 'VERPLICHTE_SKILLS = {"release", "sluitsessie", "startdebug"}'),
    Mutatie("skill release niet verplicht", 'VERPLICHTE_SKILLS = {"autonoom", "release", "sluitsessie", "startdebug"}', 'VERPLICHTE_SKILLS = {"autonoom", "sluitsessie", "startdebug"}'),
    Mutatie("skill sluitsessie niet verplicht", 'VERPLICHTE_SKILLS = {"autonoom", "release", "sluitsessie", "startdebug"}', 'VERPLICHTE_SKILLS = {"autonoom", "release", "startdebug"}'),
    Mutatie("skill startdebug niet verplicht", 'VERPLICHTE_SKILLS = {"autonoom", "release", "sluitsessie", "startdebug"}', 'VERPLICHTE_SKILLS = {"autonoom", "release", "sluitsessie"}'),
]


SETTINGS_SLEUTELS = (
    "hooks", "outputStyle", "agent", "enabledPlugins", "extraKnownMarketplaces", "additionalMarketplaces",
    "strictKnownMarketplaces", "pluginConfigs", "claudeMd", "claudeMdExcludes", "autoMemoryDirectory",
    "autoMemoryEnabled", "env", "skillOverrides", "enabledMcpjsonServers", "enableAllProjectMcpServers",
    "includeGitInstructions", "language", "statusLine", "nieuweOnbekendeSleutel",
)
CODEX_TOEGESTAAN_REGEL = 'CODEX_TOEGESTAAN = {"model", "model_reasoning_effort", "approval_policy", "sandbox_mode", "sandbox_workspace_write"}'
# Elke bekende of mogelijke instructiesleutel/-tabel afzonderlijk op de toelatingslijst zetten (dan moet een test falen).
CODEX_KANDIDATEN = (
    "project_doc_max_bytes", "project_doc_fallback_filenames", "project_root_markers", "developer_instructions",
    "additional_developer_instructions", "model_instructions_file", "experimental_instructions_file", "instructions",
    "compact_prompt", "experimental_compact_prompt_file", "model_catalog_json", "personality", "config_file",
    "hooks", "plugins", "marketplaces", "agents", "skills", "projects", "mcp_servers", "features", "auto_review",
    "notify", "memories", "model_providers", "nieuwe_sleutel_van_morgen",
)
MUTATIES += [Mutatie(f"settings-sleutel {k} toegestaan", 'SETTINGS_TOEGESTAAN = {"$schema", "permissions"}',
                     'SETTINGS_TOEGESTAAN = {"$schema", "permissions", "%s"}' % k) for k in SETTINGS_SLEUTELS]
MUTATIES += [Mutatie(f"codex-toelating {k}", CODEX_TOEGESTAAN_REGEL, CODEX_TOEGESTAAN_REGEL.replace('"sandbox_workspace_write"}', '"sandbox_workspace_write", "%s"}' % k))
             for k in CODEX_KANDIDATEN]


def draai_suite(map_: Path, failfast: bool = False) -> subprocess.CompletedProcess:
    argumenten = [sys.executable, str(map_ / TESTS)] + (["-f"] if failfast else [])
    return subprocess.run(argumenten, capture_output=True, text=True, cwd=str(map_))


def maak_werkmap(basis: Path, naam: str, guardtekst: str) -> Path:
    map_ = basis / naam
    map_.mkdir(parents=True)
    for bestand in (TESTS, *HULP):
        shutil.copy(CI / bestand, map_ / bestand)
    (map_ / GUARD).write_text(guardtekst, encoding="utf-8")
    return map_


def probeer(basis: Path, index: int, mutatie: Mutatie, bron: str) -> str:
    """Geeft een regel uitkomst: 'GEDOOD', 'OVERLEEFD' of 'VEROUDERD'."""
    aantal = bron.count(mutatie.oud)
    if aantal != mutatie.aantal:
        return f"VEROUDERD   {mutatie.naam}: doeltekst komt {aantal}x voor (verwacht {mutatie.aantal}x)"
    if mutatie.oud == mutatie.nieuw:
        return f"VEROUDERD   {mutatie.naam}: mutatie verandert niets"
    map_ = maak_werkmap(basis, f"m{index:03d}", bron.replace(mutatie.oud, mutatie.nieuw))
    resultaat = draai_suite(map_, failfast=True)
    if resultaat.returncode == 0:
        return f"OVERLEEFD   {mutatie.naam}: de testsuite bleef groen — er mist een test voor deze regel"
    return f"GEDOOD      {mutatie.naam}"


def main() -> int:
    if "--lijst" in sys.argv:
        for mutatie in MUTATIES:
            print(mutatie.naam)
        return 0
    namen = [m.naam for m in MUTATIES]
    dubbel = {n for n in namen if namen.count(n) > 1}
    if dubbel:
        print(f"::error::dubbele mutatienamen: {sorted(dubbel)}")
        return 1
    bron = (CI / GUARD).read_text(encoding="utf-8")
    with tempfile.TemporaryDirectory() as tmp:
        basis = Path(tmp)
        basislijn = draai_suite(maak_werkmap(basis, "basis", bron))
        if basislijn.returncode != 0:
            print("::error::de ongewijzigde guard faalt zijn eigen tests — mutaties zeggen dan niets")
            print(basislijn.stdout + basislijn.stderr)
            return 1
        with ThreadPoolExecutor(max_workers=max(4, min(8, os.cpu_count() or 4))) as pool:
            uitkomsten = list(pool.map(lambda ix: probeer(basis, ix[0], ix[1], bron), enumerate(MUTATIES)))
    for regel in uitkomsten:
        print(regel)
    slecht = [u for u in uitkomsten if not u.startswith("GEDOOD")]
    gedood = len(uitkomsten) - len(slecht)
    print(f"\n{gedood} van {len(MUTATIES)} mutaties gedood.")
    for regel in slecht:
        print(f"::error::{regel.strip()}")
    return 1 if slecht else 0


if __name__ == "__main__":
    sys.exit(main())
