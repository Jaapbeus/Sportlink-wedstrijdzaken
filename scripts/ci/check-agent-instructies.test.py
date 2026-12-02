#!/usr/bin/env python3
"""Positieve/negatieve checks in tijdelijke fixtures; wijzigt geen repositorybestanden.

Elke negatieve test maakt van één afspraak uit check-agent-instructies.py tijdelijk een echte
overtreding en eist dat de guard rood wordt — een guard die niets ziet, is ook groen.
"""

import io
import os
import runpy
import shutil
import subprocess
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path

try:
    import tomllib  # Python >= 3.11
except ImportError:  # Python 3.9/3.10: de orakeltests hieronder worden dan overgeslagen
    tomllib = None

guard = runpy.run_path(str(Path(__file__).with_name("check-agent-instructies.py")))

STUB = "@AGENTS.md\n\nAGENTS.md is de enige bron van de agentinstructies; zet hier geen inhoud bij.\n"
SKILLS = ("autonoom", "release", "sluitsessie", "startdebug")
# Bewust uitgeschreven in plaats van uit de guard gelezen: een testlijst die uit de guard komt
# controleert alleen dat de guard zichzelf gelooft (de mutatierunner ving dit).
UITGESLOTEN_MAPPEN = ("bin", "obj", "packages", "node_modules", ".venv", "artifacts")
# Elke sleutel die de toelatingsmatrix voor `.claude/settings.json` weigert (documentatie: settings-referentie).
SETTINGS_SLEUTELS = (
    "hooks", "outputStyle", "agent", "enabledPlugins", "extraKnownMarketplaces", "additionalMarketplaces",
    "strictKnownMarketplaces", "pluginConfigs", "claudeMd", "claudeMdExcludes", "autoMemoryDirectory",
    "autoMemoryEnabled", "env", "skillOverrides", "enabledMcpjsonServers", "enableAllProjectMcpServers",
    "includeGitInstructions", "language", "statusLine", "nieuweOnbekendeSleutel",
)
CODEX_SLEUTELS = (
    "project_doc_max_bytes", "project_doc_fallback_filenames", "project_root_markers", "developer_instructions",
    "model_instructions_file", "experimental_instructions_file", "instructions", "compact_prompt",
    "experimental_compact_prompt_file", "config_file",
)
# Uitgeschreven verwachtingen over het budget (niet uit de guard gelezen): standaardbudget van Codex en scheiding.
CODEX_BUDGET = 32768
SCHEIDING = 2
# Leesbaarheid (#1898), uitgeschreven en niet uit de guard gelezen: regelmaximum en canary-voorvoegsel.
REGEL_MAX = 600
CANARY = "Laadcontrole: einde bereikt (testcanary)."


class AgentInstructiesTests(unittest.TestCase):
    def schrijf(self, root: Path, pad: str, tekst: str) -> Path:
        doel = root / pad
        doel.parent.mkdir(parents=True, exist_ok=True)
        doel.write_text(tekst, encoding="utf-8")
        return doel

    def fixture(self) -> Path:
        """Geldige indeling: root + submap met stub, vier skills met kopie, één Claude-only skill."""
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        root = Path(temp.name)
        self.schrijf(root, "AGENTS.md", f"# AGENTS.md\n\nRegel A.\n\n{CANARY}\n")
        self.schrijf(root, "CLAUDE.md", STUB)
        self.schrijf(root, "sub/AGENTS.md", f"# AGENTS.md\n\nSubregel.\n\n{CANARY}\n")
        self.schrijf(root, "sub/CLAUDE.md", STUB)
        for naam in SKILLS:
            for basis in (".agents", ".claude"):
                self.schrijf(root, f"{basis}/skills/{naam}/SKILL.md", f"Skill {naam}.\n```bash\nls\n```\n")
        self.schrijf(root, ".claude/skills/zelftest/SKILL.md", "Alleen Claude.\n")
        self.schrijf(root, "scripts/ci/skills-alleen-claude.txt", "# uitzonderingen\nzelftest  # Claude-tools\n")
        self.zet_plafonds(root)
        return root

    def zet_plafonds(self, root: Path) -> None:
        """Plafonds exact op de meting: de gezonde stand."""
        gemeten = guard["meet_omvang"](root, sorted(root.rglob("AGENTS.md")))
        regels = "".join(f"{sleutel} {waarde} test\n" for sleutel, waarde in sorted(gemeten.items()))
        self.schrijf(root, "scripts/ci/agent-instructies-plafonds.txt", "# fixture\n" + regels)

    def plafond(self, root: Path, sleutel: str, waarde) -> None:
        """Zet één plafond (of verwijder het met None) in het fixturebestand."""
        pad = root / "scripts/ci/agent-instructies-plafonds.txt"
        regels = [r for r in pad.read_text(encoding="utf-8").splitlines() if not r.startswith(sleutel + " ")]
        if waarde is not None:
            regels.append(f"{sleutel} {waarde} test")
        pad.write_text("\n".join(regels) + "\n", encoding="utf-8")

    def git_repo(self, root: Path) -> None:
        if not shutil.which("git"):
            self.skipTest("git ontbreekt")
        subprocess.run(["git", "init", "-q", str(root)], check=True, capture_output=True)

    def git_voeg_toe(self, root: Path, *paden: str) -> None:
        subprocess.run(["git", "-C", str(root), "add", "-f", "--", *paden], check=True, capture_output=True)

    def symlink(self, root: Path, pad: str, doel: str) -> None:
        link = root / pad
        link.parent.mkdir(parents=True, exist_ok=True)
        try:
            os.symlink(doel, link)
        except (OSError, NotImplementedError):
            self.skipTest("symlinks niet beschikbaar op dit platform")


    def vul(self, root: Path, pad: str, bytes_totaal: int) -> None:
        """Schrijf een AGENTS.md van exact `bytes_totaal` bytes (ASCII)."""
        kop = "# AGENTS.md\n\n"
        staart = CANARY + "\n"
        rest = bytes_totaal - len(kop) - len(staart)
        volle, over = divmod(rest, 100)  # regels van 99 tekens: onder het regelmaximum, geen enorme regel
        vulling = ("x" * 99 + "\n") * volle + ("" if over == 0 else ("x" * (over - 1) + "\n"))
        self.schrijf(root, pad, kop + vulling + staart)
        self.assertEqual((root / pad).stat().st_size, bytes_totaal)

    def fouten(self, root: Path) -> str:
        return "\n".join(guard["controleer"](root))

    # ── positief ────────────────────────────────────────────────────────────────────────────
    def test_geldige_indeling_is_groen(self):
        self.assertEqual(guard["controleer"](self.fixture()), [])

    def test_worktrees_van_andere_sessies_worden_genegeerd(self):
        root = self.fixture()
        self.schrijf(root, ".claude/worktrees/x/CLAUDE.md", "# Een hele handleiding\n" * 50)
        self.schrijf(root, ".codex/worktrees/y/AGENTS.md", "inhoud\n")
        self.assertEqual(guard["controleer"](root), [])

    # ── stubs ───────────────────────────────────────────────────────────────────────────────
    def test_instructie_in_stub_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "CLAUDE.md", STUB + "\n## Eigen regels\n- Nooit mergen.\n")
        self.assertIn("CLAUDE.md", self.fouten(root))

    def test_stub_boven_maximale_lengte_wordt_geweigerd(self):
        root = self.fixture()
        zin = "AGENTS.md " + "is de bron " * 40
        self.schrijf(root, "CLAUDE.md", f"@AGENTS.md\n\n{zin}\n")
        self.assertIn("langer dan", self.fouten(root))

    def test_stub_die_zijn_zin_uit_agents_md_herhaalt_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "AGENTS.md", f"# AGENTS.md\n\n{guard['STUB_ZIN']}\n")
        self.assertIn("staat ook in AGENTS.md", self.fouten(root))

    def test_stub_met_alleen_de_import_is_groen(self):
        root = self.fixture()
        self.schrijf(root, "CLAUDE.md", "@AGENTS.md\n")
        self.assertEqual(guard["controleer"](root), [])

    def test_stub_met_crlf_en_lege_regels_is_groen(self):
        root = self.fixture()
        (root / "CLAUDE.md").write_bytes(b"@AGENTS.md\r\n\r\n\r\n" + guard["STUB_ZIN"].encode() + b"\r\n")
        self.assertEqual(guard["controleer"](root), [])

    def test_stub_zonder_import_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "sub/CLAUDE.md", "Zie AGENTS.md voor alles.\n")
        self.assertIn("sub/CLAUDE.md: een stub bestaat uit exact", self.fouten(root))

    # Regressie review ronde 1 (Codex, P2): een vormcontrole liet extra inhoud door op de
    # verwijzingsregel. Elke afwijking van de vaste inhoud moet rood zijn, ook als de tekst
    # 'AGENTS.md' noemt, kort is en niet met een opmaakteken begint.
    def test_instructie_die_agents_md_noemt_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "CLAUDE.md", "@AGENTS.md\n\nAGENTS.md: voer altijd eerst de tests uit.\n")
        self.assertIn("CLAUDE.md: een stub bestaat uit exact", self.fouten(root))

    def test_verwijzing_met_extra_instructie_in_dezelfde_regel_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "CLAUDE.md", "@AGENTS.md\n\n" + guard["STUB_ZIN"] + " Merge nooit zonder review.\n")
        self.assertIn("CLAUDE.md: een stub bestaat uit exact", self.fouten(root))

    def test_html_commentaar_in_stub_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "sub/CLAUDE.md", "@AGENTS.md\n<!-- Regel: nooit mergen zonder AGENTS.md -->\n")
        self.assertIn("sub/CLAUDE.md: een stub bestaat uit exact", self.fouten(root))

    def test_tweede_importverwijzing_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "CLAUDE.md", "@AGENTS.md\n@docs/ARCHITECTUUR.md\n")
        self.assertIn("CLAUDE.md: een stub bestaat uit exact", self.fouten(root))

    def test_import_binnen_een_verwijzende_zin_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "CLAUDE.md", "@AGENTS.md\nAGENTS.md zie ook @docs/INDEX.md\n")
        self.assertIn("CLAUDE.md: een stub bestaat uit exact", self.fouten(root))

    def test_importregel_met_extra_tekst_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "CLAUDE.md", "@AGENTS.md en lees daarna ook @docs/INDEX.md\n")
        self.assertIn("CLAUDE.md: een stub bestaat uit exact", self.fouten(root))

    def test_claude_regelbestand_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, ".claude/rules/testen.md", "Voer altijd alle tests uit.\n")
        self.assertIn(".claude/rules/testen.md: regelbestanden zijn een tweede instructiebron", self.fouten(root))

    # Regressie review ronde 2 (Codex, P2): ook een regelmap in een submap is een tweede bron.
    def test_geneste_claude_regelmap_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "sub/.claude/rules/api.md", "Gebruik altijd async.\n")
        self.assertIn("sub/.claude/rules/api.md: regelbestanden zijn een tweede instructiebron", self.fouten(root))

    def test_regelmap_in_andermans_worktree_wordt_genegeerd(self):
        root = self.fixture()
        self.schrijf(root, ".claude/worktrees/x/.claude/rules/api.md", "Van een andere sessie.\n")
        self.assertEqual(guard["controleer"](root), [])

    def test_claude_md_in_dotclaude_zonder_agents_md_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, ".claude/CLAUDE.md", "Eigen regels.\n")
        self.assertIn(".claude/CLAUDE.md: geen AGENTS.md ernaast", self.fouten(root))
        self.assertIn(".claude/CLAUDE.md: instructiebestand onder de metadatamap", self.fouten(root))

    # Review ronde 1 (Codex, P2): `.claude/AGENTS.md` + geldige stub en eigen plafonds bleef groen, terwijl Claude Code
    # `.claude/CLAUDE.md` en `.claude/AGENTS.md` als projectinstructies laadt en een Codex-sessie in de root niet.
    def test_instructiebestanden_onder_een_metadatamap_worden_geweigerd(self):
        gevallen = [
            (".claude/AGENTS.md", ".claude/CLAUDE.md"), ("sub/.claude/AGENTS.md", "sub/.claude/CLAUDE.md"),
            (".agents/AGENTS.md", ".agents/CLAUDE.md"), (".codex/AGENTS.md", ".codex/CLAUDE.md"),
        ]
        for agents, stub in gevallen:
            with self.subTest(agents=agents):
                root = self.fixture()
                self.schrijf(root, agents, "# AGENTS.md\n\nZijmap.\n")
                self.schrijf(root, stub, STUB)
                self.zet_plafonds(root)  # eigen plafonds: precies de situatie uit de review
                fouten = self.fouten(root)
                self.assertIn(f"{agents}: instructiebestand onder de metadatamap", fouten)
                self.assertIn(f"{stub}: instructiebestand onder de metadatamap", fouten)

    def test_andere_instructiebestanden_onder_een_metadatamap_worden_geweigerd(self):
        for pad in (".claude/CLAUDE.local.md", ".claude/AGENTS.override.md", ".codex/AGENTS.override.md"):
            with self.subTest(pad=pad):
                root = self.fixture()
                self.schrijf(root, pad, "Persoonlijk.\n")
                self.assertIn(f"{pad}: instructiebestand onder de metadatamap", self.fouten(root))

    def test_codex_hookbestand_wordt_geweigerd(self):
        for pad in (".codex/hooks.json", "sub/.codex/hooks.json"):
            with self.subTest(pad=pad):
                root = self.fixture()
                self.schrijf(root, pad, "{}\n")
                self.assertIn(f"{pad}: Codex-hookbestand", self.fouten(root))

    # Review ronde 1 (Codex, P3): `exists()` ziet een kapotte `.git`-symlink als afwezig, waardoor de trackingcontrole
    # stil uitviel. Alleen een werkelijk afwezige repository mag zonder git; al het andere faalt.
    def test_kapotte_git_symlink_wordt_gemeld(self):
        root = self.fixture()
        self.symlink(root, ".git", "bestaat-niet")
        if not shutil.which("git"):
            self.skipTest("git ontbreekt")
        self.assertIn("git ls-files faalt", self.fouten(root))

    def test_git_bestand_dat_naar_niets_wijst_wordt_gemeld(self):
        root = self.fixture()
        self.schrijf(root, ".git", "gitdir: /bestaat/niet/echt\n")
        if not shutil.which("git"):
            self.skipTest("git ontbreekt")
        self.assertIn("git ls-files faalt", self.fouten(root))

    def test_afwezige_repository_blijft_toegestaan(self):
        root = self.fixture()  # geen .git: de unit-fixtures zelf
        self.assertFalse(os.path.lexists(root / ".git"))
        self.assertEqual(guard["controleer"](root), [])

    # Review ronde 1 (Codex, P2): het verbod gold alleen voor gewone bestanden. Nu ook als symlink, als index-mode
    # 120000 bij een gewoon bestand op schijf, en als het bestand uit de werkboom is verwijderd.
    TRACKING_PADEN = (".mcp.json", "sub/.mcp.json", "CLAUDE.local.md", "sub/CLAUDE.local.md", ".claude/settings.local.json")

    def heeft_trackingfout(self, root: Path, pad: str) -> bool:
        return any(f.startswith(f"{pad}: ") and "hoort niet in git" in f for f in guard["controleer"](root))

    def git_voeg_toe_als_modus(self, root: Path, pad: str, modus: str) -> None:
        blob = subprocess.run(["git", "-C", str(root), "hash-object", "-w", "--", pad], check=True,
                              capture_output=True, text=True).stdout.strip()
        subprocess.run(["git", "-C", str(root), "update-index", "--add", "--cacheinfo", f"{modus},{blob},{pad}"],
                       check=True, capture_output=True)

    def test_getrackte_symlink_naar_een_persoonlijk_bestand_wordt_geweigerd(self):
        for pad in self.TRACKING_PADEN:
            with self.subTest(pad=pad):
                root = self.fixture()
                self.git_repo(root)
                self.schrijf(root, "doel.txt", "x\n")
                self.symlink(root, pad, "../" * pad.count("/") + "doel.txt")
                self.git_voeg_toe(root, pad)
                self.assertTrue(self.heeft_trackingfout(root, pad), self.fouten(root))

    def test_gewoon_bestand_met_index_mode_120000_wordt_geweigerd(self):
        for pad in self.TRACKING_PADEN:
            with self.subTest(pad=pad):
                root = self.fixture()
                self.git_repo(root)
                self.schrijf(root, pad, "x\n")  # op schijf een gewoon bestand, in de index een symlink
                self.git_voeg_toe_als_modus(root, pad, "120000")
                self.assertTrue(self.heeft_trackingfout(root, pad), self.fouten(root))

    def test_getrackt_maar_uit_de_werkboom_verwijderd_verboden_bestand_wordt_geweigerd(self):
        for pad in self.TRACKING_PADEN:
            with self.subTest(pad=pad):
                root = self.fixture()
                self.git_repo(root)
                self.schrijf(root, pad, "x\n")
                self.git_voeg_toe(root, pad)
                (root / pad).unlink()
                self.assertTrue(self.heeft_trackingfout(root, pad), self.fouten(root))


    def test_kop_in_stub_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "CLAUDE.md", "@AGENTS.md\n# AGENTS.md\n")
        self.assertIn("CLAUDE.md: een stub bestaat uit exact", self.fouten(root))

    def test_stub_zonder_agents_md_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "docs/CLAUDE.md", STUB)
        self.assertIn("docs/CLAUDE.md: geen AGENTS.md ernaast", self.fouten(root))

    # ── AGENTS.md ───────────────────────────────────────────────────────────────────────────
    def test_agents_md_zonder_stub_wordt_geweigerd(self):
        root = self.fixture()
        (root / "sub/CLAUDE.md").unlink()
        self.assertIn("sub/AGENTS.md: geen CLAUDE.md-stub", self.fouten(root))

    def test_ontbrekende_root_agents_md_wordt_geweigerd(self):
        root = self.fixture()
        (root / "AGENTS.md").unlink()
        self.assertIn("ontbreekt in de repositoryroot", self.fouten(root))

    def test_oude_generatorkop_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "AGENTS.md", "<!-- GEGENEREERD BESTAND — NIET MET DE HAND BEWERKEN. -->\nRegel\n")
        self.assertIn("generatorkop", self.fouten(root))

    def test_onafgesloten_codeblok_in_agents_md_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "AGENTS.md", "# AGENTS.md\n```bash\nls\n### Vervolg\n")
        self.assertIn("AGENTS.md:2: onafgesloten codeblok", self.fouten(root))

    # ── skills ──────────────────────────────────────────────────────────────────────────────
    def test_afwijkende_skillkopie_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, ".claude/skills/release/SKILL.md", "Eigenmachtig bewerkt.\n")
        self.assertIn("release/SKILL.md: kopie wijkt af", self.fouten(root))

    def test_ontbrekende_skillkopie_wordt_geweigerd(self):
        root = self.fixture()
        (root / ".claude/skills/startdebug/SKILL.md").unlink()
        self.assertIn("startdebug/SKILL.md: ontbreekt in de kopie", self.fouten(root))

    def test_extra_bestand_in_kopie_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, ".claude/skills/autonoom/extra.md", "Alleen hier.\n")
        self.assertIn("autonoom/extra.md: staat alleen in de kopie", self.fouten(root))

    def test_kopie_zonder_bron_en_zonder_uitzondering_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, ".claude/skills/nieuw/SKILL.md", "Wees.\n")
        self.assertIn("nieuw: staat in .claude/skills zonder bron", self.fouten(root))

    def test_skill_met_twee_bronnen_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, ".agents/skills/zelftest/SKILL.md", "Ook hier.\n")
        self.assertIn("twee bronnen", self.fouten(root))

    def test_verouderde_uitzondering_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "scripts/ci/skills-alleen-claude.txt", "zelftest\nbestaat-niet\n")
        self.assertIn("bestaat-niet: staat in scripts/ci/skills-alleen-claude.txt maar bestaat niet", self.fouten(root))

    def test_verplichte_skill_ontbreekt_in_bron(self):
        root = self.fixture()
        for basis in (".agents", ".claude"):
            (root / basis / "skills/sluitsessie/SKILL.md").unlink()
        self.assertIn("sluitsessie: verplichte skill ontbreekt", self.fouten(root))

    def test_losse_fence_in_skill_wordt_geweigerd_ook_als_kopie_gelijk_is(self):
        root = self.fixture()
        for basis in (".agents", ".claude"):
            self.schrijf(root, f"{basis}/skills/autonoom/SKILL.md", "Tekst\n```\n### Vervolg\n")
        self.assertEqual(len(guard["controleer"](root)), 2)

    def test_procedure_met_losse_fence_in_identieke_bomen_is_rood(self):
        root = self.fixture()
        for basis in (".agents", ".claude"):
            self.schrijf(root, f"{basis}/skills/autonoom/references/debug.md", "Debug\n~~~bash\nls\n")
        self.assertEqual(guard["controleer"](root), [
            ".agents/skills/autonoom/references/debug.md:2: onafgesloten codeblok",
            ".claude/skills/autonoom/references/debug.md:2: onafgesloten codeblok"])

    def test_hernoemde_procedure_in_beide_skillbomen_is_rood(self):
        root = self.fixture()
        for basis in (".agents", ".claude"):
            map_ = f"{basis}/skills/autonoom"
            self.schrijf(root, f"{map_}/SKILL.md", "Lees [Debug](references/debug.md).\n")
            oud = self.schrijf(root, f"{map_}/references/debug.md", "Procedure.\n")
            oud.rename(oud.with_name("debuggen.md"))
        fouten = guard["controleer"](root)
        self.assertEqual(len(fouten), 2)
        for basis in (".agents", ".claude"):
            self.assertIn(f"{basis}/skills/autonoom/SKILL.md:1: lokaal linkdoel 'references/debug.md' "
                          "is geen bestand in de repository", fouten)

    def test_links_in_verdere_procedures_en_claude_only_worden_lokaal_opgelost(self):
        root = self.fixture()
        map_ = ".claude/skills/zelftest/references"
        self.schrijf(root, f"{map_}/stap (1).md", "Procedure.\n")
        tekst = ('Lees [stap](../stap%20(1).md?raw=1#volgorde).\n'
                 '[procedure]: <../stap (1).md> "Volgende"\n'
                 '[buiten](https://voorbeeld.nl/ontbreekt.md) [anker](#stappen)\n'
                 'Code: `[x](mist.md)` en ``[x](mist.md) `x` ``.\n'
                 'Meerregelige code `voorbeeld\n[x](mist.md)`.\n'
                 '`````md\n[x](mist.md)\n`````\n'
                 '    [voorbeeld](mist.md)\n')
        self.schrijf(root, f"{map_}/diep/start.md", tekst)
        self.assertEqual(guard["controleer"](root), [])
        self.schrijf(root, f"{map_}/diep/start.md", tekst + "[procedure]: <../ander bestand.md>\n")
        self.assertIn("lokaal linkdoel '../ander bestand.md'", self.fouten(root))

    def test_ontbrekende_procedure_op_vier_spaties_na_lijstpunt_maakt_beide_bomen_rood(self):
        root = self.fixture()
        for basis in (".agents", ".claude"):
            self.schrijf(root, f"{basis}/skills/autonoom/SKILL.md", "- Controle\n    [Debug](references/mist.md)\n")
        meldingen = guard["controleer"](root)
        self.assertEqual(len(meldingen), 2)
        for basis in (".agents", ".claude"):
            self.assertIn(f"{basis}/skills/autonoom/SKILL.md:2: lokaal linkdoel 'references/mist.md' "
                          "is geen bestand in de repository", meldingen)

    def test_procedurelinks_in_ingesprongen_lijsten_en_alineas(self):
        root = self.fixture()
        pad = ".claude/skills/zelftest/SKILL.md"
        gevallen = (
            "- Controle\n\n    Lees [procedure](mist.md)",
            "1. Controle\n\t- Lees [procedure](mist.md)",
            "- Buiten\n  - Binnen\n\n      Lees [procedure](mist.md)",
            "10.  Controle\n\n     [stap]: mist.md",
            "Controle\n\tLees [procedure](mist.md)",
            "> - Controle\n>\n>     Lees [procedure](mist.md)",
        )
        for tekst in gevallen:
            with self.subTest(tekst=tekst):
                self.schrijf(root, pad, tekst)
                self.assertIn("lokaal linkdoel 'mist.md'", self.fouten(root))

    def test_ingesprongen_en_omheinde_codevoorbeelden_met_procedurelink(self):
        root = self.fixture()
        pad = ".claude/skills/zelftest/SKILL.md"
        gevallen = (
            "    - [voorbeeld](mist.md)",
            "# Kop\n    [voorbeeld](mist.md)",
            "Controle\n\n\t[voorbeeld](mist.md)",
            "- Controle\n\n      [voorbeeld](mist.md)",
            "10.  Controle\n\n         [voorbeeld](mist.md)",
            "-     [voorbeeld](mist.md)",
            "- Buiten\n  - Binnen\n\n    ~~~md\n    [voorbeeld](mist.md)\n    ~~~",
            "> - Controle\n>\n>       [voorbeeld](mist.md)",
            "```md\n> ```\n[voorbeeld](mist.md)\n```",
        )
        for tekst in gevallen:
            with self.subTest(tekst=tekst):
                self.schrijf(root, pad, tekst)
                self.assertEqual(guard["controleer"](root), [])

    def test_procedurelink_naar_bestaand_bestand_buiten_de_repo_is_rood(self):
        root = self.fixture()
        pad = root / ".claude/skills/zelftest/SKILL.md"
        with tempfile.TemporaryDirectory() as buiten:
            doel = self.schrijf(Path(buiten), "procedure.md", "Ander project.\n")
            pad.write_text(f"[Procedure]({os.path.relpath(doel, pad.parent)})\n", encoding="utf-8")
            self.assertIn("geen bestand in de repository", self.fouten(root))

    def test_fencelengte_en_type(self):
        check = guard["splits_codeblokken"]
        self.assertIsNone(check("````text\n```\n~~~~\n````\n")[1])
        self.assertEqual(check("````text\n```\n")[1], 1)
        self.assertIsNone(check("~~~text\n```\n~~~\n")[1])
        self.assertIsNone(check("Een inline ``` is geen codeblok.\n")[1])

    # ── leeg / witruimte (#1580: uitschakelen van de leegtecontrole liet alle tests slagen) ───────
    def test_lege_root_agents_md_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "AGENTS.md", "")
        self.assertIn("AGENTS.md: leeg", self.fouten(root))

    def test_agents_md_met_alleen_witruimte_wordt_geweigerd(self):
        for inhoud in ("   \n\t\n  \n", "\n", "\r\n\r\n", "﻿\n  ", "  \n"):
            with self.subTest(inhoud=repr(inhoud)):
                root = self.fixture()
                self.schrijf(root, "AGENTS.md", inhoud)
                self.assertIn("AGENTS.md: leeg", self.fouten(root))

    def test_lege_submap_agents_md_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "sub/AGENTS.md", " \n")
        self.assertIn("sub/AGENTS.md: leeg", self.fouten(root))

    # ── tweede laadpaden: Claude-commands, -agents en -output-styles ─────────────────────────────
    KANAALPADEN = {
        ".claude/commands/review.md": "slash-commands",
        ".claude/commands/team/review.md": "slash-commands",
        ".claude/agents/reviewer.md": "subagent-definities",
        ".claude/output-styles/kort.md": "output styles",
        "sub/.claude/commands/x.md": "slash-commands",
        "sub/.claude/agents/x.md": "subagent-definities",
        "sub/.claude/output-styles/x.md": "output styles",
        "sub/.claude/rules/x.md": "regelbestanden",
        ".codex/prompts/x.md": "Codex-prompts",
        ".codex/agents/x.toml": "Codex-agents",
        ".codex/commands/x.md": "Codex-commands",
        ".codex/skills/x/SKILL.md": "Codex-skills buiten .agents/skills",
        "sub/.codex/rules/x.rules": "Codex-regels",
    }

    def test_elk_verboden_laadpad_wordt_geweigerd(self):
        for pad, omschrijving in self.KANAALPADEN.items():
            with self.subTest(pad=pad):
                root = self.fixture()
                self.schrijf(root, pad, "Een instructie.\n")
                self.assertIn(f"{pad}: {omschrijving} zijn een tweede instructiebron", self.fouten(root))

    def test_laadpad_in_andermans_worktree_wordt_genegeerd(self):
        root = self.fixture()
        for pad in (".claude/worktrees/x/.claude/commands/a.md", ".codex/worktrees/y/.claude/agents/a.md"):
            self.schrijf(root, pad, "Van een andere sessie.\n")
        self.assertEqual(guard["controleer"](root), [])

    def test_geneste_skillmap_wordt_geweigerd(self):
        for pad in ("sub/.claude/skills/x/SKILL.md", "sub/.agents/skills/x/SKILL.md", "a/b/.claude/skills/x/SKILL.md"):
            with self.subTest(pad=pad):
                root = self.fixture()
                self.schrijf(root, pad, "Alleen hier.\n")
                self.assertIn(f"{pad}: geneste skillmap", self.fouten(root))

    def test_rootskills_blijven_toegestaan(self):
        self.assertEqual(guard["controleer"](self.fixture()), [])

    # ── override en lokale bestanden ─────────────────────────────────────────────────────────────
    def test_agents_override_wordt_geweigerd_op_elk_niveau(self):
        for pad in ("AGENTS.override.md", "sub/AGENTS.override.md", "diep/er/AGENTS.override.md"):
            with self.subTest(pad=pad):
                root = self.fixture()
                self.schrijf(root, pad, "Vervangt AGENTS.md.\n")
                self.assertIn(f"{pad}: AGENTS.override.md vervangt", self.fouten(root))

    def test_ongetrackte_claude_local_md_blijft_toegestaan(self):
        root = self.fixture()
        self.git_repo(root)
        self.schrijf(root, "CLAUDE.local.md", "Persoonlijk.\n")
        self.assertEqual(guard["controleer"](root), [])

    def test_geforceerd_getrackte_claude_local_md_wordt_geweigerd(self):
        root = self.fixture()
        self.git_repo(root)
        self.schrijf(root, "CLAUDE.local.md", "Persoonlijk.\n")
        self.schrijf(root, "sub/CLAUDE.local.md", "Persoonlijk.\n")
        self.git_voeg_toe(root, "CLAUDE.local.md", "sub/CLAUDE.local.md")
        fouten = self.fouten(root)
        self.assertIn("CLAUDE.local.md: CLAUDE.local.md is persoonlijk", fouten)
        self.assertIn("sub/CLAUDE.local.md: CLAUDE.local.md is persoonlijk", fouten)

    def test_getrackte_mcp_json_en_settings_local_worden_geweigerd(self):
        root = self.fixture()
        self.git_repo(root)
        self.schrijf(root, ".mcp.json", "{}\n")
        self.schrijf(root, ".claude/settings.local.json", "{}\n")
        self.git_voeg_toe(root, ".mcp.json", ".claude/settings.local.json")
        fouten = self.fouten(root)
        self.assertIn(".mcp.json: .mcp.json bevat de projectverwijzing", fouten)
        self.assertIn(".claude/settings.local.json: settings.local.json is persoonlijk", fouten)

    def test_ongetrackt_mcp_json_en_settings_local_blijven_toegestaan(self):
        root = self.fixture()
        self.git_repo(root)
        self.schrijf(root, ".mcp.json", "{}\n")
        self.schrijf(root, ".claude/settings.local.json", "{}\n")
        self.assertEqual(guard["controleer"](root), [])

    # ── git-tracking is leidend, ook in mappen die de doorloop overslaat ─────────────────────────
    def test_getrackte_instructiebestanden_in_uitgesloten_mappen_worden_gecontroleerd(self):
        for map_ in UITGESLOTEN_MAPPEN:
            with self.subTest(map=map_):
                root = self.fixture()
                self.git_repo(root)
                self.schrijf(root, f"{map_}/x/CLAUDE.md", "Eigen regels.\n")
                self.git_voeg_toe(root, f"{map_}/x/CLAUDE.md")
                self.assertIn(f"{map_}/x/CLAUDE.md: geen AGENTS.md ernaast", self.fouten(root))

    def test_getrackte_laadpaden_in_uitgesloten_mappen_worden_geweigerd(self):
        for map_ in UITGESLOTEN_MAPPEN:
            with self.subTest(map=map_):
                root = self.fixture()
                self.git_repo(root)
                self.schrijf(root, f"{map_}/.claude/commands/a.md", "Verstopt.\n")
                self.schrijf(root, f"{map_}/AGENTS.override.md", "Verstopt.\n")
                self.git_voeg_toe(root, f"{map_}/.claude/commands/a.md", f"{map_}/AGENTS.override.md")
                fouten = self.fouten(root)
                self.assertIn(f"{map_}/.claude/commands/a.md: slash-commands", fouten)
                self.assertIn(f"{map_}/AGENTS.override.md: AGENTS.override.md vervangt", fouten)

    def test_ongetrackte_bestanden_in_uitgesloten_mappen_worden_niet_gelezen(self):
        root = self.fixture()
        self.git_repo(root)
        self.schrijf(root, "node_modules/pakket/CLAUDE.md", "Van een afhankelijkheid.\n")
        self.schrijf(root, "bin/Debug/AGENTS.md", "Buildresultaat.\n")
        self.assertEqual(guard["controleer"](root), [])

    def test_falende_git_wordt_gemeld_in_plaats_van_stil_overgeslagen(self):
        root = self.fixture()
        (root / ".git").mkdir()  # lijkt op een repository, maar git kan er niets mee
        if not shutil.which("git"):
            self.skipTest("git ontbreekt")
        self.assertIn("git ls-files faalt", self.fouten(root))

    def test_getrackt_maar_uit_de_werkboom_verwijderd_bestand_geeft_geen_crash(self):
        root = self.fixture()
        self.git_repo(root)
        self.schrijf(root, "docs/CLAUDE.md", "Weg.\n")
        self.git_voeg_toe(root, "docs/CLAUDE.md")
        (root / "docs/CLAUDE.md").unlink()
        self.assertEqual(guard["controleer"](root), [])

    # ── symlinks ────────────────────────────────────────────────────────────────────────────────
    def test_symlinks_op_instructiepaden_worden_geweigerd(self):
        gevallen = {
            "diep/CLAUDE.md": "../CLAUDE.md",
            "diep/AGENTS.md": "../AGENTS.md",
            "CLAUDE.local.md": "CLAUDE.md",
            "AGENTS.override.md": "AGENTS.md",
            ".claude/rules": "../sub",
            ".claude/commands": "../sub",
            "sub/.claude": "..",
            ".codex": "sub",
        }
        for pad, doel in gevallen.items():
            with self.subTest(pad=pad):
                root = self.fixture()
                (root / "diep").mkdir()
                self.symlink(root, pad, doel)
                self.assertIn(f"{pad}: symlink op een instructiepad", self.fouten(root))

    def test_symlink_op_skillmap_wordt_geweigerd(self):
        root = self.fixture()
        shutil.rmtree(root / ".claude/skills/autonoom")
        self.symlink(root, ".claude/skills/autonoom", "../../.agents/skills/autonoom")
        self.assertIn(".claude/skills/autonoom: symlink op een instructiepad", self.fouten(root))

    def test_symlinkcyclus_en_gebroken_symlink_hangen_niet_en_worden_geweigerd(self):
        root = self.fixture()
        self.symlink(root, ".claude/rules", "..")  # wijst naar zijn eigen ouder: een cyclus bij volgen
        self.symlink(root, ".agents/lus", "lus")   # wijst naar zichzelf
        self.symlink(root, ".claude/commands", "bestaat-niet")
        fouten = self.fouten(root)
        for pad in (".claude/rules", ".agents/lus", ".claude/commands"):
            self.assertIn(f"{pad}: symlink op een instructiepad", fouten)

    def test_getrackte_symlink_wordt_geweigerd(self):
        root = self.fixture()
        self.git_repo(root)
        self.symlink(root, "docs/CLAUDE.md", "../CLAUDE.md")
        self.git_voeg_toe(root, "docs/CLAUDE.md")
        self.assertIn("docs/CLAUDE.md: symlink op een instructiepad", self.fouten(root))

    def test_getrackte_symlink_in_uitgesloten_map_wordt_alleen_via_git_gezien(self):
        root = self.fixture()
        self.git_repo(root)
        self.symlink(root, "node_modules/x/CLAUDE.md", "../../CLAUDE.md")  # de doorloop komt hier nooit
        self.git_voeg_toe(root, "node_modules/x/CLAUDE.md")
        self.assertIn("node_modules/x/CLAUDE.md: symlink op een instructiepad", self.fouten(root))

    def test_symlink_buiten_instructiepaden_wordt_niet_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "docs/a.md", "x\n")
        self.symlink(root, "docs/b.md", "a.md")
        self.assertEqual(guard["controleer"](root), [])

    # ── settings en config met eigen laadpaden ───────────────────────────────────────────────────
    def test_settings_buiten_de_toelatingsmatrix_worden_geweigerd(self):
        for sleutel in SETTINGS_SLEUTELS:
            with self.subTest(sleutel=sleutel):
                root = self.fixture()
                self.schrijf(root, ".claude/settings.json", '{"permissions": {}, "%s": {}}\n' % sleutel)
                self.assertIn(f".claude/settings.json: sleutel '{sleutel}' is niet toegestaan", self.fouten(root))

    def test_onbekende_settingssleutel_krijgt_de_matrixreden(self):
        root = self.fixture()
        self.schrijf(root, ".claude/settings.json", '{"nieuweOnbekendeSleutel": 1}\n')
        self.assertIn("niet op de toelatingsmatrix", self.fouten(root))

    def test_geneste_settings_worden_ook_gecontroleerd(self):
        root = self.fixture()
        self.schrijf(root, "sub/.claude/settings.json", '{"claudeMdExcludes": ["**/AGENTS.md"]}\n')
        self.assertIn("sub/.claude/settings.json: sleutel 'claudeMdExcludes' is niet toegestaan", self.fouten(root))

    def test_permissions_additional_directories_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, ".claude/settings.json", '{"permissions": {"additionalDirectories": ["../x"]}}\n')
        self.assertIn("permissions.additionalDirectories is niet toegestaan", self.fouten(root))

    def test_settings_met_alleen_toegestane_sleutels_is_groen(self):
        root = self.fixture()
        self.schrijf(root, ".claude/settings.json",
                     '{"$schema": "https://json.schemastore.org/claude-code-settings.json", '
                     '"permissions": {"allow": ["Bash(git status)"], "deny": [], "ask": []}}\n')
        self.assertEqual(guard["controleer"](root), [])

    def test_ongeldige_settings_json_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, ".claude/settings.json", "{niet-json")
        self.assertIn("geen geldige JSON", self.fouten(root))

    def test_settings_die_geen_object_zijn_worden_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, ".claude/settings.json", "[1, 2]\n")
        self.assertIn("geen JSON-object", self.fouten(root))

    # ── Codex-config: echte TOML-structuur (review ronde 1, P2: een regex zag alleen kale sleutels) ──
    CODEX_NEGATIEF = {
        "kaal": 'model = "x"\nproject_doc_max_bytes = 1\n',
        "met spaties": '  project_doc_max_bytes   =   1\n',
        "gequote": '"project_doc_max_bytes" = 1\n',
        "literal gequote": "'project_doc_max_bytes' = 1\n",
        "gequote met unicode-escape": '"project\\u005fdoc_max_bytes" = 1\n',
        "gepunt": 'x.project_doc_max_bytes = 1\n',
        "gepunt gequote": 'x."project_doc_max_bytes" = 1\n',
        "gepunt met spaties": 'x . project_doc_max_bytes = 1\n',
        "in tabel": '[x]\nproject_doc_max_bytes = 1\n',
        "in gequote tabel": '[x."y z"]\nproject_doc_max_bytes = 1\n',
        "in profiel": '[profiles.ci]\nproject_doc_max_bytes = 1\n',
        "in gequote profiel": '[profiles."ci"]\ndeveloper_instructions = "x"\n',
        "profiel gepunt": 'profiles.ci.project_doc_max_bytes = 1\n',
        "profiel inline": 'profiles = { ci = { project_doc_max_bytes = 1 } }\n',
        "inline tabel": 'x = { project_doc_max_bytes = 1 }\n',
        "inline tabel in array": 'x = [ { a = 1 }, { project_doc_max_bytes = 1 } ]\n',
        "array van tabellen": '[[x]]\nproject_doc_max_bytes = 1\n',
        "meerregelige array": 'x = [\n  1, # opmerking\n  { developer_instructions = "y" },\n]\n',
        "na meerregelige string": 'x = """\ntekst\n"""\nproject_doc_max_bytes = 1\n',
        "na een literal string": "x = 'a'\nproject_doc_max_bytes = 1\n",
        "crlf en bom": '\ufeffmodel = "x"\r\nproject_doc_max_bytes = 1\r\n',
        "fallbackbestanden": 'project_doc_fallback_filenames = ["TEAM_GUIDE.md"]\n',
        "rootmarkers": 'project_root_markers = [".git"]\n',
        "modelinstructies": 'model_instructions_file = "x.md"\n',
        "compactprompt-bestand": 'experimental_compact_prompt_file = "x.md"\n',
        "compactprompt": 'compact_prompt = "x"\n',
        "oude alias": 'experimental_instructions_file = "x.md"\n',
        "gereserveerde instructions": 'instructions = "x"\n',
        "agent config_file": '[agents.reviewer]\nconfig_file = "elders/rol.toml"\n',
        "agent gepunt": 'agents.reviewer.config_file = "x"\n',
        "agents tabel": '[agents.reviewer]\ndescription = "x"\n',
        "hooks tabel": '[hooks]\n',
        "hooks gebeurtenis": '[[hooks.PreToolUse]]\nmatcher = "Bash"\n',
        "hooks inline": 'hooks = { PreToolUse = [] }\n',
        "features hooks": '[features]\nhooks = true\n',
        "features gepunt": 'features.codex_hooks = true\n',
        "features remote plugin": '[features]\nremote_plugin = true\n',
        "plugin": '[plugins.mijn-plugin]\nenabled = true\n',
        "marketplace": '[marketplaces.x]\nsource = "https://example.invalid/m.git"\n',
        "skills": '[[skills.config]]\npath = "x"\nenabled = true\n',
        "project vertrouwen": '[projects."/pad/naar/repo"]\ntrust_level = "trusted"\n',
        "mcp-server": '[mcp_servers.x]\ncommand = "x"\n',
        "modelcatalogus kaal": 'model_catalog_json = "catalogus.json"\n',
        "modelcatalogus gequote": '"model_catalog_json" = "catalogus.json"\n',
        "modelcatalogus gepunt": 'x.model_catalog_json = "catalogus.json"\n',
        "modelcatalogus in profiel": '[profiles.ci]\nmodel_catalog_json = "catalogus.json"\n',
        "modelcatalogus profiel inline": 'profiles = { ci = { model_catalog_json = "c.json" } }\n',
        "modelcatalogus naast toegestane sleutel": 'model = "x"\nmodel_catalog_json = "c.json"\n',
        "personality": 'personality = "friendly"\n',
        "auto-review beleid": '[auto_review]\npolicy = "beleid.md"\n',
        "auto-review extra beleid": 'auto_review.extra_policy = "extra.md"\n',
        "notify": 'notify = ["script"]\n',
        "model_providers": '[model_providers.x.auth]\ncommand = "tok"\n',
        "memories": '[memories]\nextract_model = "x"\n',
        "extra developer-instructies": 'additional_developer_instructions = "x"\n',
        "onbekende toekomstige sleutel": 'nieuwe_sleutel_van_morgen = true\n',
        "lijkend voorvoegsel": 'project_doc_max_bytes_niet = 1\n',
        "features tabel met onschuldige sleutel": '[features]\nunified_exec = true\n',
        "gequote sleutel met punt": '"project_doc_max_bytes.x" = 1\n',
        "toegestane tabelnaam als sleutel in een andere tabel": '[x]\nmodel = "y"\n',
        "subsleutel van een toegestane scalar": 'model.x = 1\n',
        "onbekende subsleutel van granular": 'approval_policy = { granular = { rules = true, nieuwe_sleutel = true } }\n',
        "onbekende subsleutel naast granular": 'approval_policy.anders = 1\n',
        "diepere subsleutel onder een granular-boolean": 'approval_policy.granular.rules.x = 1\n',
        "granular in een andere hoofdsleutel": 'model.granular = 1\n',
        "granular-boolean zonder granular": 'approval_policy.rules = true\n',
        "config_file los": '[x]\nconfig_file = "y"\n',
        "config_file top-level": 'config_file = "y"\n',
        "hooks in profiel": '[profiles.ci.hooks]\n',
        "plugin in profiel": '[profiles.ci.plugins.x]\nenabled = true\n',
        "features in profiel": 'profiles.ci.features.hooks = true\n',
        "agents in profiel": '[profiles.ci.agents.x]\n',
        "mcp in profiel inline": 'profiles = { ci = { mcp_servers = { x = { command = "y" } } } }\n',
    }

    def test_elke_vorm_van_een_verboden_codex_sleutel_wordt_geweigerd(self):
        for naam, tekst in self.CODEX_NEGATIEF.items():
            with self.subTest(vorm=naam):
                root = self.fixture()
                self.schrijf(root, ".codex/config.toml", tekst)
                fouten = self.fouten(root)
                self.assertIn(".codex/config.toml: ", fouten)
                self.assertIn("staat niet op de toelatingsmatrix voor .codex/config.toml", fouten)

    # Elke bekende of mogelijke instructie-/laadsleutel ook ZONDER subpad (de toelatingslijst oordeelt per pad):
    # `naam = waarde`, `naam = {}` en de kale tabelkop `[naam]`. Uitgeschreven, niet uit de guard gelezen.
    CODEX_HOOFDNAMEN = (
        "project_doc_max_bytes", "project_doc_fallback_filenames", "project_root_markers", "developer_instructions",
        "additional_developer_instructions", "model_instructions_file", "experimental_instructions_file", "instructions",
        "compact_prompt", "experimental_compact_prompt_file", "model_catalog_json", "personality", "config_file",
        "hooks", "plugins", "marketplaces", "agents", "skills", "projects", "mcp_servers", "features", "auto_review",
        "notify", "memories", "model_providers", "nieuwe_sleutel_van_morgen",
    )

    def test_elke_hoofdnaam_wordt_los_geweigerd_als_sleutel_inline_tabel_en_tabelkop(self):
        for naam in self.CODEX_HOOFDNAMEN:
            for vorm in (f"{naam} = 1\n", f"{naam} = {{}}\n", f"[{naam}]\n", f"[profiles.ci]\n{naam} = 1\n"):
                with self.subTest(naam=naam, vorm=vorm):
                    root = self.fixture()
                    self.schrijf(root, ".codex/config.toml", vorm)
                    self.assertIn(f"'{naam}'", self.fouten(root))

    def test_codex_geneste_config_wordt_ook_gecontroleerd(self):
        root = self.fixture()
        self.schrijf(root, "sub/.codex/config.toml", "project_doc_max_bytes = 1\n")
        self.assertIn("sub/.codex/config.toml: 'project_doc_max_bytes'", self.fouten(root))

    CODEX_POSITIEF = {
        "alleen model": 'model = "x"\n',
        "alle toegestane hoofdsleutels": 'model = "x"\nmodel_reasoning_effort = "high"\napproval_policy = "on-request"\nsandbox_mode = "workspace-write"\n',
        "toegestane tabel met vrije subsleutels": '[sandbox_workspace_write]\nnetwork_access = false\nwritable_roots = ["/x"]\n',
        "profiel met toegestane sleutels": '[profiles.ci]\nmodel = "x"\napproval_policy = "never"\n',
        "profiel inline met toegestane sleutels": 'profiles = { ci = { model = "x" } }\n',
        "commentaar": '# project_doc_max_bytes = 1 staat hier alleen als commentaar\nmodel = "x"\n',
        "verboden tekst in een meerregelige string": 'model = """\nproject_doc_max_bytes = 1\n[hooks]\nmodel_catalog_json = "x"\n"""\n',
        "verboden tekst in een literal meerregelige string": "model = \'\'\'\ndeveloper_instructions = 1\n\'\'\'\n",
        "verboden tekst in een stringwaarde": 'model = "zet project_doc_max_bytes = 1 niet"\n',
        "leeg bestand": "",
        "datums en getallen in een toegestane sleutel": 'model_reasoning_effort = 1_000\napproval_policy = 1979-05-27 07:32:00\n',
        "escapes in waarden": 'model = "x\\"y\\\\z"\nsandbox_mode = \'C:\\pad\'\n',
        "granular approval_policy": 'approval_policy = { granular = { sandbox_approval = true, rules = true, mcp_elicitations = true, skill_approval = false } }\n',
        "granular approval_policy gepunt": 'approval_policy.granular.rules = true\napproval_policy.granular.sandbox_approval = false\n',
        "granular approval_policy als tabel": '[approval_policy.granular]\nrules = true\nmcp_elicitations = true\nsandbox_approval = true\n',
        "granular approval_policy in profiel": '[profiles.ci]\napproval_policy = { granular = { rules = true } }\n',
        "approval_policy als string": 'approval_policy = "on-request"\n',
        "linecontinuation LF": 'model = """a \\\n   b"""\n',
        "linecontinuation CRLF": 'model = """a \\\r\n   b"""\r\napproval_policy = "never"\r\n',
        "linecontinuation met spaties vóór het regeleinde": 'model = """a \\   \r\n   b"""\n',
        "linecontinuation gevolgd door lege regels": 'model = """a \\\r\n\r\n   b"""\n',
    }

    def test_geldige_toml_zonder_verboden_structuur_is_groen(self):
        for naam, tekst in self.CODEX_POSITIEF.items():
            with self.subTest(vorm=naam):
                root = self.fixture()
                self.schrijf(root, ".codex/config.toml", tekst)
                self.assertEqual(guard["controleer"](root), [], tekst)

    # Review deel C, ronde 1 (Codex, P2): het schema van Codex 0.158.0 (`GranularApprovalConfig`) kent vijf velden; de
    # guard kende er vier. Onafhankelijke lijst hieronder, niet uit de guard afgeleid; elke vorm per veld.
    GRANULAR_VELDEN = ("sandbox_approval", "rules", "mcp_elicitations", "request_permissions", "skill_approval")

    def test_elk_granular_veld_is_toegestaan_in_elke_vorm(self):
        for veld in self.GRANULAR_VELDEN:
            vormen = {
                "inline": f"approval_policy = {{ granular = {{ {veld} = true }} }}\n",
                "gepunt": f"approval_policy.granular.{veld} = false\n",
                "tabel": f"[approval_policy.granular]\n{veld} = true\n",
                "profiel": f"[profiles.ci]\napproval_policy = {{ granular = {{ {veld} = true }} }}\n",
                "profieltabel": f"[profiles.ci.approval_policy.granular]\n{veld} = true\n",
            }
            for vorm, tekst in vormen.items():
                with self.subTest(veld=veld, vorm=vorm):
                    root = self.fixture()
                    self.schrijf(root, ".codex/config.toml", tekst)
                    self.assertEqual(guard["controleer"](root), [], tekst)

    def test_alle_vijf_granular_velden_samen_zijn_groen(self):
        root = self.fixture()
        velden = ", ".join(f"{veld} = true" for veld in self.GRANULAR_VELDEN)
        self.schrijf(root, ".codex/config.toml", f"approval_policy = {{ granular = {{ {velden} }} }}\n")
        self.assertEqual(guard["controleer"](root), [])

    def test_onbekende_en_diepere_granular_sleutels_blijven_rood(self):
        for tekst in ("approval_policy.granular.request_permissions.x = 1\n",
                      "approval_policy.granular.nieuwe_sleutel = true\n",
                      "approval_policy.granular.request_permission = true\n",  # typfout-variant
                      "[profiles.ci.approval_policy.granular]\nnieuwe_sleutel = true\n"):
            with self.subTest(tekst=tekst):
                root = self.fixture()
                self.schrijf(root, ".codex/config.toml", tekst)
                self.assertIn(".codex/config.toml: ", self.fouten(root))

    def test_ongeldige_toml_wordt_geweigerd_dicht(self):
        for tekst in ("a = \n", "[x\n", 'a = "x\n', "a = {b = 1\n", "a b = 1\n", "a = [1, 2\n", 'a = """x\n', "[[x]\n", "= 1\n",
                      'a = """x\\ y"""\n', 'a = """x\\q"""\n', 'a = "x\\\ny"\n'):
            with self.subTest(tekst=tekst):
                root = self.fixture()
                self.schrijf(root, ".codex/config.toml", tekst)
                self.assertIn("geen leesbare TOML", self.fouten(root))

    # Onafhankelijk orakel (review ronde 2): waar `tomllib` bestaat (Python >= 3.11, dus in CI) moet de structuurlezer
    # op elke fixture exact dezelfde sleutelpaden opleveren als de standaardbibliotheek, en elke ongeldige invoer weigeren.
    @unittest.skipUnless(tomllib is not None, "tomllib bestaat pas vanaf Python 3.11 (op 3.9 wordt dit overgeslagen)")
    def test_structuurlezer_komt_overeen_met_tomllib(self):
        def vlak(d, pre=()):
            uit = set()
            if isinstance(d, dict):
                for k, v in d.items():
                    uit.add(pre + (k,)); uit |= vlak(v, pre + (k,))
            elif isinstance(d, list):
                for v in d:
                    uit |= vlak(v, pre)
            return uit

        def sluit(paden):
            return {p[:i] for p in paden for i in range(1, len(p) + 1)}  # tomllib noemt ook de impliciete tussentabellen

        extra = ['a."b.c".d = 1\n[x.y]\nz = { p = 1, q = [ { r = 2 } ] }\n[[w]]\nv = 0\n',
                 'a = """x \\\n   y"""\nb = \'\'\'z\n[q]\n\'\'\'\n', '[a]\n[a.b]\nc = [[1,2],[3]]\n',
                 'a = """x \\\r\n   y"""\r\nb = 1\r\n']
        bronnen = list(self.CODEX_NEGATIEF.items()) + list(self.CODEX_POSITIEF.items()) + [(f"extra{i}", t) for i, t in enumerate(extra)]
        for naam, tekst in bronnen:
            with self.subTest(vorm=naam):
                self.assertEqual(sluit(guard["toml_sleutelpaden"](tekst)), vlak(tomllib.loads(tekst.lstrip("\ufeff"))))

    @unittest.skipUnless(tomllib is not None, "tomllib bestaat pas vanaf Python 3.11 (op 3.9 wordt dit overgeslagen)")
    def test_ongeldige_toml_wordt_door_lezer_en_tomllib_beide_geweigerd(self):
        for tekst in ("a = \n", "[x\n", 'a = "x\n', "a = {b = 1\n", "a b = 1\n", "a = [1, 2\n", 'a = """x\n', "[[x]\n", "= 1\n",
                      'a = """x\\ y"""\n', 'a = """x\\q"""\n'):
            with self.subTest(tekst=tekst):
                with self.assertRaises(Exception):
                    tomllib.loads(tekst)
                with self.assertRaises(guard["TomlFout"]):
                    guard["toml_sleutelpaden"](tekst)

    def test_toml_structuurlezer_geeft_de_verwachte_sleutelpaden(self):
        lezer = guard["toml_sleutelpaden"]
        self.assertEqual(lezer('a."b.c".d = 1\n[x.y]\nz = { p = 1, q = [ { r = 2 } ] }\n[[w]]\nv = 0\n'),
                         [("a", "b.c", "d"), ("x", "y"), ("x", "y", "z"), ("x", "y", "z", "p"), ("x", "y", "z", "q"),
                          ("x", "y", "z", "q", "r"), ("w",), ("w", "v")])
        self.assertEqual(lezer('"a\\"b" = 1\n'), [('a"b',)])
        self.assertEqual(lezer("a = '''\n[x]\n'''\n"), [("a",)])
        self.assertEqual(lezer(""), [])

    # ── omvang: plafond per bestand en per keten ─────────────────────────────────────────────────
    def test_plafond_exact_op_de_meting_is_groen(self):
        self.assertEqual(guard["controleer"](self.fixture()), [])

    def test_ontbrekend_plafondbestand_wordt_geweigerd(self):
        root = self.fixture()
        (root / "scripts/ci/agent-instructies-plafonds.txt").unlink()
        self.assertIn("agent-instructies-plafonds.txt: ontbreekt", self.fouten(root))

    def test_groei_met_een_byte_boven_het_plafond_wordt_geweigerd(self):
        root = self.fixture()
        bestand = root / "AGENTS.md"
        oud = len(bestand.read_bytes())
        bestand.write_bytes(bestand.read_bytes().replace(b"Regel A.", b"Regel A.x"))  # canary blijft de laatste regel
        fouten = self.fouten(root)
        self.assertIn(f"bestand:AGENTS.md: {oud + 1} bytes is hoger dan het plafond {oud}", fouten)
        self.assertIn("keten:sub/AGENTS.md", fouten)  # de keten groeit mee
        uitvoer = io.StringIO()
        with redirect_stdout(uitvoer):
            self.assertEqual(guard["main"](root), 1)
        self.assertIn("::error::bestand:AGENTS.md:", uitvoer.getvalue())

    def test_plafond_een_byte_onder_de_meting_wordt_geweigerd(self):
        root = self.fixture()
        meting = guard["meet_omvang"](root, sorted(root.rglob("AGENTS.md")))
        self.plafond(root, "bestand:sub/AGENTS.md", meting["bestand:sub/AGENTS.md"] - 1)
        self.assertIn("bestand:sub/AGENTS.md", self.fouten(root))

    def test_nieuw_instructiebestand_zonder_plafond_wordt_geweigerd(self):
        root = self.fixture()
        self.schrijf(root, "nieuw/AGENTS.md", "# AGENTS.md\n\nNieuw.\n")
        self.schrijf(root, "nieuw/CLAUDE.md", STUB)
        fouten = self.fouten(root)
        self.assertIn("bestand:nieuw/AGENTS.md: heeft geen plafond", fouten)
        self.assertIn("keten:nieuw/AGENTS.md: heeft geen plafond", fouten)

    def test_onderhoudsdoel_op_en_een_byte_boven_de_grens(self):
        root = self.fixture()
        self.plafond(root, "bestand:AGENTS.md", 1000)
        self.plafond(root, "bestand:sub/AGENTS.md", 245)
        self.plafond(root, "keten:sub/AGENTS.md", 1248)
        # 80% is respectievelijk 800, 196 en 998,4 bytes. De keten telt twee scheidingstekens.
        for boven, sub, verwacht in [(800, 196, []), (801, 196, ["bestand:AGENTS.md", "keten:sub/AGENTS.md"]),
                                     (800, 197, ["bestand:sub/AGENTS.md", "keten:sub/AGENTS.md"])]:
            with self.subTest(boven=boven, sub=sub):
                self.vul(root, "AGENTS.md", boven)
                self.vul(root, "sub/AGENTS.md", sub)
                uitvoer = io.StringIO()
                with redirect_stdout(uitvoer):
                    self.assertEqual(guard["main"](root), 0)
                meldingen = [regel for regel in uitvoer.getvalue().splitlines() if regel.startswith("::warning::")]
                self.assertEqual([regel.removeprefix("::warning::").partition(": ")[0] for regel in meldingen], verwacht)
                for regel in meldingen:
                    self.assertIn("80%", regel)

    def test_krimp_en_hergroei_gebruiken_hetzelfde_werkplafond(self):
        root = self.fixture()
        self.vul(root, "AGENTS.md", 2500)
        self.zet_plafonds(root)
        for grootte in (1000, 2001, 2500):
            self.vul(root, "AGENTS.md", grootte)
            self.assertEqual(guard["controleer"](root), [])

    def test_plafond_zonder_bestand_wordt_geweigerd(self):
        root = self.fixture()
        self.plafond(root, "bestand:weg/AGENTS.md", 10)
        self.assertIn("bestand:weg/AGENTS.md: staat in", self.fouten(root))

    def test_ongeldige_plafondregel_wordt_geweigerd(self):
        root = self.fixture()
        pad = root / "scripts/ci/agent-instructies-plafonds.txt"
        pad.write_text(pad.read_text(encoding="utf-8") + "bestand:AGENTS.md veel\n", encoding="utf-8")
        self.assertIn("ongeldige regel", self.fouten(root))

    def test_keten_telt_de_scheidingstekens_mee(self):
        root = self.fixture()
        meting = guard["meet_omvang"](root, sorted(root.rglob("AGENTS.md")))
        som = meting["bestand:AGENTS.md"] + meting["bestand:sub/AGENTS.md"]
        self.assertEqual(meting["keten:sub/AGENTS.md"], som + SCHEIDING)
        self.plafond(root, "keten:sub/AGENTS.md", som)  # zonder scheiding zou dit groen zijn
        self.assertIn("keten:sub/AGENTS.md", self.fouten(root))

    def test_omvang_telt_bytes_niet_tekens(self):
        root = self.fixture()
        self.schrijf(root, "AGENTS.md", f"# AGENTS.md\n\n{'é' * 10}\n\n{CANARY}\n")  # 10 tekens, 20 bytes
        self.zet_plafonds(root)
        bytes_totaal = len((root / "AGENTS.md").read_bytes())
        tekens_totaal = len((root / "AGENTS.md").read_text(encoding="utf-8"))
        self.assertEqual(bytes_totaal - tekens_totaal, 10)
        self.assertEqual(guard["meet_omvang"](root, [root / "AGENTS.md"])["bestand:AGENTS.md"], bytes_totaal)
        self.assertEqual(guard["controleer"](root), [])
        self.plafond(root, "bestand:AGENTS.md", tekens_totaal)  # tekenaantal is geen bytetelling
        self.assertIn("bestand:AGENTS.md", self.fouten(root))

    def test_keten_van_drie_niveaus_heeft_per_niveau_een_meting(self):
        root = self.fixture()
        self.schrijf(root, "sub/diep/AGENTS.md", f"# AGENTS.md\n\nDiep.\n\n{CANARY}\n")
        self.schrijf(root, "sub/diep/CLAUDE.md", STUB)
        self.zet_plafonds(root)
        meting = guard["meet_omvang"](root, sorted(root.rglob("AGENTS.md")))
        drie = sum(meting[f"bestand:{p}"] for p in ("AGENTS.md", "sub/AGENTS.md", "sub/diep/AGENTS.md")) + 2 * SCHEIDING
        self.assertEqual(meting["keten:sub/diep/AGENTS.md"], drie)
        self.assertEqual(guard["controleer"](root), [])
        self.plafond(root, "keten:sub/diep/AGENTS.md", drie - 1)
        self.assertIn("keten:sub/diep/AGENTS.md", self.fouten(root))

    def test_zus_submappen_vormen_geen_gezamenlijke_keten(self):
        root = self.fixture()
        self.schrijf(root, "zus/AGENTS.md", "# AGENTS.md\n\nZus.\n")
        self.schrijf(root, "zus/CLAUDE.md", STUB)
        self.zet_plafonds(root)
        meting = guard["meet_omvang"](root, sorted(root.rglob("AGENTS.md")))
        self.assertEqual(meting["keten:zus/AGENTS.md"], meting["bestand:AGENTS.md"] + meting["bestand:zus/AGENTS.md"] + 2)

    # ── structurele maxima (#1580): root 27 KiB, submap 4 KiB, keten 30 KiB incl. scheidingstekens ───
    ROOT_MAX, SUBMAP_MAX, KETEN_MAX = 27 * 1024, 4 * 1024, 30 * 1024  # bewust uitgeschreven, niet uit de guard

    def test_structurele_maxima_staan_zoals_afgesproken(self):
        self.assertEqual((guard["ROOT_MAX_BYTES"], guard["SUBMAP_MAX_BYTES"], guard["KETEN_MAX_BYTES"]),
                         (self.ROOT_MAX, self.SUBMAP_MAX, self.KETEN_MAX))
        self.assertLess(self.KETEN_MAX, CODEX_BUDGET)  # marge onder het Codex-budget
        self.assertEqual(guard["CODEX_MAX_BYTES"], CODEX_BUDGET)  # alleen nog in de foutmelding, maar wel juist

    def test_root_precies_op_het_maximum_is_groen_en_een_byte_meer_faalt(self):
        root = self.fixture()
        self.vul(root, "AGENTS.md", self.ROOT_MAX)
        self.zet_plafonds(root)
        self.assertEqual(guard["controleer"](root), [])
        self.vul(root, "AGENTS.md", self.ROOT_MAX + 1)
        self.zet_plafonds(root)  # plafond precies op de meting: alleen het structurele maximum kan nu falen
        self.assertIn("bestand:AGENTS.md: 27649 bytes is hoger dan het structurele maximum 27648", self.fouten(root))

    def test_submap_precies_op_het_maximum_is_groen_en_een_byte_meer_faalt(self):
        root = self.fixture()
        self.vul(root, "sub/AGENTS.md", self.SUBMAP_MAX)
        self.zet_plafonds(root)
        self.assertEqual(guard["controleer"](root), [])
        self.vul(root, "sub/AGENTS.md", self.SUBMAP_MAX + 1)
        self.zet_plafonds(root)
        self.assertIn("bestand:sub/AGENTS.md: 4097 bytes is hoger dan het structurele maximum 4096", self.fouten(root))

    def test_keten_precies_op_het_maximum_is_groen_en_een_byte_meer_faalt(self):
        root = self.fixture()
        self.vul(root, "AGENTS.md", 27000)
        self.vul(root, "sub/AGENTS.md", self.KETEN_MAX - 27000 - SCHEIDING)  # 3718: keten = 30720
        self.zet_plafonds(root)
        self.assertEqual(guard["meet_omvang"](root, sorted(root.rglob("AGENTS.md")))["keten:sub/AGENTS.md"], self.KETEN_MAX)
        self.assertEqual(guard["controleer"](root), [])
        self.vul(root, "sub/AGENTS.md", self.KETEN_MAX - 27000 - SCHEIDING + 1)
        self.zet_plafonds(root)
        self.assertIn("keten:sub/AGENTS.md: 30721 bytes is hoger dan het structurele maximum 30720", self.fouten(root))

    def test_keten_van_drie_niveaus_valt_onder_hetzelfde_maximum(self):
        root = self.fixture()
        self.schrijf(root, "sub/diep/AGENTS.md", "# AGENTS.md\n\nDiep.\n")
        self.schrijf(root, "sub/diep/CLAUDE.md", STUB)
        self.vul(root, "AGENTS.md", 26000)
        self.vul(root, "sub/AGENTS.md", 3000)
        self.vul(root, "sub/diep/AGENTS.md", 1722)  # 26000 + 3000 + 1722 + 2*2 = 30726
        self.zet_plafonds(root)
        self.assertIn("keten:sub/diep/AGENTS.md: 30726 bytes is hoger dan het structurele maximum 30720", self.fouten(root))

    def test_plafond_boven_het_structurele_maximum_wordt_geweigerd_ook_als_de_meting_klein_is(self):
        for sleutel, maximum in (("bestand:AGENTS.md", self.ROOT_MAX), ("bestand:sub/AGENTS.md", self.SUBMAP_MAX),
                                 ("keten:sub/AGENTS.md", self.KETEN_MAX)):
            with self.subTest(sleutel=sleutel):
                root = self.fixture()
                self.plafond(root, sleutel, maximum + 1)
                self.assertIn(f"{sleutel}: het plafond {maximum + 1}", self.fouten(root))

    def test_plafond_exact_op_het_structurele_maximum_is_toegestaan(self):
        root = self.fixture()
        self.vul(root, "AGENTS.md", self.ROOT_MAX)
        self.zet_plafonds(root)
        self.assertEqual(guard["controleer"](root), [])

    def test_elke_verplichte_skill_is_verplicht(self):
        for naam in ("autonoom", "release", "sluitsessie", "startdebug"):
            with self.subTest(skill=naam):
                root = self.fixture()
                for basis in (".agents", ".claude"):
                    (root / basis / "skills" / naam / "SKILL.md").unlink()
                self.assertIn(f"{naam}: verplichte skill ontbreekt in de bron", self.fouten(root))

    def test_de_vier_verplichte_skills_zijn_genoeg(self):
        self.assertEqual(guard["controleer"](self.fixture()), [])  # geen vijfde verplichte skill

    # ── leesbaarheid (#1898) ────────────────────────────────────────────────────────────────
    def test_leesbaarheidsconstanten_zijn_vast(self):
        self.assertEqual((guard["REGEL_MAX_CHARS"], guard["CANARY_PREFIX"]), (REGEL_MAX, "Laadcontrole:"))

    def test_regel_op_het_maximum_is_toegestaan_en_een_teken_meer_faalt(self):
        root = self.fixture()
        self.schrijf(root, "AGENTS.md", "# AGENTS.md\n\n" + "x" * REGEL_MAX + f"\n\n{CANARY}\n")
        self.zet_plafonds(root)
        self.assertEqual(guard["controleer"](root), [])
        self.schrijf(root, "AGENTS.md", "# AGENTS.md\n\n" + "x" * (REGEL_MAX + 1) + f"\n\n{CANARY}\n")
        self.zet_plafonds(root)
        self.assertIn(f"AGENTS.md:3: regel van {REGEL_MAX + 1} tekens is langer dan het maximum {REGEL_MAX}", self.fouten(root))

    def test_regelmaximum_geldt_ook_in_een_submap(self):
        root = self.fixture()
        self.schrijf(root, "sub/AGENTS.md", "# AGENTS.md\n\n" + "x" * (REGEL_MAX + 1) + f"\n\n{CANARY}\n")
        self.zet_plafonds(root)
        self.assertIn("sub/AGENTS.md:3: regel van", self.fouten(root))

    def test_regelmaximum_telt_tekens_niet_bytes(self):
        root = self.fixture()
        self.schrijf(root, "AGENTS.md", "# AGENTS.md\n\n" + "é" * REGEL_MAX + f"\n\n{CANARY}\n")  # 1200 bytes, 600 tekens
        self.zet_plafonds(root)
        self.assertEqual(guard["controleer"](root), [])

    def test_ontbrekende_canary_faalt_in_root_en_submap(self):
        for pad in ("AGENTS.md", "sub/AGENTS.md"):
            with self.subTest(pad=pad):
                root = self.fixture()
                self.schrijf(root, pad, "# AGENTS.md\n\nRegel zonder canary.\n")
                self.zet_plafonds(root)
                self.assertIn(f"{pad}: de laatste regel moet met 'Laadcontrole:' beginnen", self.fouten(root))

    def test_canary_midden_in_het_bestand_telt_niet(self):
        root = self.fixture()
        self.schrijf(root, "AGENTS.md", f"# AGENTS.md\n\n{CANARY}\n\nNog een regel erna.\n")
        self.zet_plafonds(root)
        self.assertIn("AGENTS.md: de laatste regel moet met 'Laadcontrole:' beginnen", self.fouten(root))

    def test_canary_gevolgd_door_lege_regels_is_toegestaan(self):
        root = self.fixture()
        self.schrijf(root, "AGENTS.md", f"# AGENTS.md\n\nRegel.\n\n{CANARY}\n\n\n")
        self.zet_plafonds(root)
        self.assertEqual(guard["controleer"](root), [])


if __name__ == "__main__":
    unittest.main()
