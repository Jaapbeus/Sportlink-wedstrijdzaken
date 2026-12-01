---
name: sluitsessie
description: "Sluit de sessie gestructureerd af — triage eerst, daarna gates, altijd memory schrijven."
disable-model-invocation: true
---

> **Gezamenlijke agentregels zijn leidend (AGENTS.md).** Deze skill geldt voor Codex
> en Claude Code. Werk uitsluitend aan de toegewezen taak in de eigen geverifieerde worktree;
> claim of wijzig geen taak, branch, worktree of services van een andere actieve sessie.
> Behoud `source:` als herkomst; registreer implementer, reviewer, fase en sessie afzonderlijk.
> Merge naar `develop` volgt de zelfmerge-regel (AGENTS.md, "Zelfmerge na schone review", #1690):
> de reviewer gaf "geen bevindingen" op de huidige head-SHA, alle checks groen (incl. `Build (PR)`
> en Security Gate op die head) en geen openstaand eigenaarspunt. Altijd naar de eigenaar: `main`
> (alleen via een door de eigenaar gestarte `/release`), Azure-resources/kosten,
> databaseschema/migraties en werkinstructies/skills. Deze skill omzeilt die grenzen niet.
> Start/stop/clean/migraties vereisen vooraf exclusief runtime-eigenaarschap. De huidige
> debugscriptset is gedeeld: onbekende of andere runtime-eigenaar betekent geen mutaties.
> Poorten vrij betekent niet dat databases/testdata vrij zijn. Leg reservering en vrijgave vast
> in de taak/sessie-overdracht; laat services intact als ze aan een andere sessie behoren.

> **Protocol v1:** SHADOW vervangt de bestaande afsluitgates niet. Gebruik de actuele changelog-,
> review- en exacte-head-CI-regels; ontbrekende of geannuleerde verplichte verificatie is geen
> geslaagde afronding. Zie `docs/SAMENWERKING-AGENTS.md`.


Voer de sessie-afsluiting uit als een gate-based pipeline. Elke fase is een poort:
als een harde blocker gevonden wordt, stop je bij die fase en rapporteer je wat er
nog moet gebeuren. Leg altijd implementer, reviewer, fase, branch, head-SHA, werkstatus, taak- en runtime-eigenaarschap vast
in de sessie-overdracht. Schrijf altijd een sessiesamenvatting naar eigen memory — ook bij
gedeeltelijke afsluiting.

Symbolen:
- ✅ In orde
- ⚠️ Aandachtspunt (kan nog gecorrigeerd worden)
- ❌ Harde blocker — sessie NIET veilig af te sluiten zolang dit open staat

> 🖥️ **CROSS-PLATFORM — altijd van toepassing (#800, #1286).**
> Deze skill draait op Windows én macOS. Twee regels bij het aanpassen ervan:
> 1. **`grep -E`, nooit `grep -P`.** De BSD-grep van macOS kent geen PCRE; in een pijplijn faalt
>    dat stil en lijkt het resultaat gewoon leeg.
> 2. **Geen hardgecodeerde paden met een gebruikersnaam of schijfletter.** De memory-map verschilt
>    per machine en per platform — neem hem over uit de sessie-instructies (zie Fase 4).

---

## FASE 0 — TRIAGE (altijd eerst, alleen lezen, geen wijzigingen)

**0a. Branch en worktree controleren**
Lees `git branch --show-current`, `git status --short` en `git worktree list --porcelain`.
- `feature/*`, `hotfix/*` of `codex/*` in de eigen geverifieerde worktree: correcte ontwikkelisolatie.
- `main`, `develop`, detached HEAD of een niet-eigen worktree: uitsluitend read-only afsluiting.
  Geen fallback naar gedeeld schrijven, branchwissel, cleanup of services wijzigen.

**0b. Werkstatus en eigenaarschap**
Onverwerkt eigen werk: rapporteer bestanden en overdracht, sluit de implementatie niet als af aan.
Andermans wijzigingen: laat ze intact; beoordeel ze niet als eigen werk dat moet worden opgeruimd.
Een read-only sessie mag worden afgesloten met vermelding dat er geen implementatie is gedaan;
sla de bouw-, changelog- en PR-gates voor niet-uitgevoerde ontwikkeling over, schrijf wel memory.

**0c. Ongepushte eigen commits**
Controleer uitsluitend de eigen taakbranch tegenover zijn upstream met
`git log --oneline @{upstream}..HEAD`. Zonder upstream: rapporteer dat expliciet, geen fallback
naar de laatste vijf historische commits alsof die ongepusht werk van deze sessie bewijzen.
Ongepushte eigen commits: overdracht vereist; push alleen de eigen toegewezen branch.

**0d. Open PR**
Voer uit: `gh pr list --head $(git branch --show-current) 2>/dev/null`
- PR aanwezig → noteer PR-nummer
- Geen PR → ⚠️

→ Rapporteer de triage. Bij onverwerkt eigen implementatiewerk blijft de afsluiting gedeeltelijk;
leg de overdracht en memory vast. Ga nooit andermans werk herstellen om de sessie groen te maken.

---

## FASE 1 — CODE-INTEGRITEIT (alleen als Fase 0 geen harde blockers heeft)

**1a. FunctionApp build (Postgres-tier eerst — draait in productie, #1060)**
`dotnet build FunctionApp.Postgres/FunctionApp.Postgres.csproj -c Debug --no-restore 2>&1 | tail -8`
- Exit 0 → ✅ | fouten → ❌ HARDE BLOCKER — stop hier.
- Zijn in deze sessie ook SQL Server-tier-bestanden (`FunctionApp/`) gewijzigd? Bouw die er dan
  ook bij: `dotnet build FunctionApp/fa-dev-sportlink-01.csproj -c Debug --no-restore 2>&1 | tail -8`

**1b. BlazorAdmin build — ALLEEN als de BlazorAdmin dev server niet draait**
> ⚠️ Draait `/startdebug` (dotnet watch op :5242) nog vanuit deze of een eerdere sessie?
> `lsof -nP -iTCP:5242 -sTCP:LISTEN` (macOS/Linux) of `Get-NetTCPConnection -LocalPort 5242`
> (Windows) laat dat zien. Een tweede `dotnet build` naast of vlak na die draaiende server
> genereert een tweede set content-hash fingerprints → 404 op framework-JS → "An unhandled
> error has occurred. Reload" (zie `docs/VERIFICATIE-SCRIPTS.md`, *Verificatielus vóór overdracht*, en de `startdebug`-skill).
>
> - Server draait niet → bouw gewoon: `dotnet build BlazorAdmin/BlazorAdmin.csproj --no-restore 2>&1 | tail -8`
> - Server draait wel → sla deze build over (Fase 1a dekt de compileerbaarheid al voor de
>   FunctionApp-lagen) óf herstart bewust via `./scripts/dev/Stop-Debug.ps1 -Clean` gevolgd door
>   `./scripts/dev/Start-Debug.ps1` — nooit een losse `dotnet build BlazorAdmin` ernaast.

- Exit 0 (of bewust overgeslagen omdat de server draait) → ✅ | fouten → ❌ HARDE BLOCKER — stop hier.

---

## FASE 2 — DOCUMENTATIE (alleen als Fase 1 volledig ✅)

**2a. Gewijzigde bestanden**
`git diff @{upstream}...HEAD --name-only`; ontbrekende upstream expliciet rapporteren, geen historische fallback.

**2b. CHANGELOG [Unreleased]**
Lees eerste 60 regels van `CHANGELOG.md` — entry aanwezig en passend? ✅ / leeg? ⚠️

**2c. Docs-matrix**

| Gewijzigd | Controleer |
|---|---|
| FunctionApp/**/*.cs | docs/API.md |
| FunctionApp/Planner/** | docs/ARCHITECTUUR-PLANNER.md |
| BlazorAdmin/**/*.razor | docs/BEHEERDER-HANDLEIDING.md |
| Architectuurregel/conventie | AGENTS.md |
| Setup/configuratie | docs/DEVELOPER-SETUP.md |
| Testscript | docs/VERIFICATIE-SCRIPTS.md |
| Email-pipeline | docs/EMAIL-VERWERKING.md |
| Auth/Entra | docs/ENTRA-AUTH-BEHEER.md |
| Security/AVG | SECURITY.md |

---

## FASE 3 — REPOSITORY-STAAT (alleen als Fase 1 ✅)

**3a.** Commits gepusht? → ✅ / ongepusht → ⚠️ push aanbevolen
**3b.** `gh pr list --head $(git branch --show-current) 2>/dev/null` + `gh pr checks <nr>`
- CI groen → ✅ | CI rood (Security Gate) → ❌ HARDE BLOCKER

**3c. Open issues die in deze sessie zijn afgerond**
Haal issue-nummers op uit recente commit-messages op de huidige branch:
```bash
git log @{upstream}..HEAD --pretty=format:"%s" 2>/dev/null \
  | grep -oE '#[0-9]+' | sort -u
```

> **`grep -E`, nooit `grep -P` (#800, #1286).** De BSD-grep van macOS kent geen PCRE en weigert
> `-P`. In deze pijplijn faalt dat *stil*: `grep` schrijft zijn foutmelding naar stderr, levert
> geen regels, en `sort` sluit daarna af met 0. De skill zou dan "geen afgeronde issues" melden
> in plaats van een fout. Let op dat de fout onzichtbaar blijft op een macOS met `ugrep` of
> GNU-grep uit Homebrew op `PATH` — die accepteren `-P` wél.
Neem issue-nummers uitsluitend uit het vastgelegde taakregister en de eigen PR;
geen inventarisatie van andermans integratiecommits. Voor elk gevonden nummer: controleer de GitHub-status én het statuslabel:
```bash
gh issue view <nr> --json number,title,state,labels 2>/dev/null
```
- `state: CLOSED` → ✅
- `state: OPEN` met label `status: awaiting-release` → ✅ **dit is de juiste eindtoestand** na een
  merge naar `develop` — NIET sluiten. `close-released-issues.yml` sluit het pas bij de
  eerstvolgende productie-tag op `main` (AGENTS.md, "Ontwikkelcyclus", alinea "Labels"; docs/VERSIONING.md §6b).
- `state: OPEN` zonder enig `status:`-label, terwijl de bijbehorende PR wél gemerged is → ⚠️
  noteer in het eindrapport en vraag de gebruiker het na te lopen — dit hoort niet voor te komen
  (`label-awaiting-release.yml` zet het label automatisch).
- Twijfel of werk nog open is? → noteer als ⚠️ met toelichting in het eindrapport.

> **Nooit `gh issue close` aanroepen na een merge naar `develop` (#1295).** Dat sluiten gebeurt
> uitsluitend automatisch bij een version-tag naar `main`. Reproduceert anders letterlijk het
> incident van 2026-07-26 waar deze regel voor is vastgelegd. Uitzondering: een **hotfix-PR
> rechtstreeks naar `main`** waarvan `close-released-issues.yml` al groen is gedraaid — dan is het
> issue al automatisch gesloten en hoeft hier niets te gebeuren.

---

## FASE 4 — MEMORY SCHRIJVEN (altijd)

Schrijf `session_latest.md` naar de **memory-map van deze sessie** — dat is de map die in de
sessie-instructies genoemd staat en waar `MEMORY.md` al in staat. Neem die map over zoals hij
daar vermeld wordt; schrijf hier nooit een pad met de hand uit.

> **Waarom geen vast pad (#1286).** De projectmap onder `~/.claude/projects/` is een slug van het
> checkout-pad, dus hij verschilt per machine én per platform — op macOS bijvoorbeeld
> `~/.claude/projects/-Users-<gebruiker>-Repo-Sportlink-wedstrijdzaken/memory/`, op Windows
> `%USERPROFILE%\.claude\projects\c--repo-<map>-Sportlink-wedstrijdzaken\memory\`. Hier stond een
> hardgecodeerd Windows-pad inclusief gebruikersnaam: op macOS bestaat dat niet, en de sessie-
> samenvatting belandde dan nergens of op een nieuw aangemaakt, verkeerd pad.

Twijfel je welke map het is, leid hem dan af in plaats van hem te gokken:

```bash
# PowerShell 7 (Windows + macOS)
Join-Path $HOME '.claude/projects'
# → zoek de submap die bij deze checkout hoort; daarin staat memory/MEMORY.md
```

```
---
name: session-latest
description: Samenvatting van de meest recente werksessie — branch, wijzigingen, open punten
metadata:
  type: project
---

**Branch:** <branch>
**Datum:** <datum>
**Status:** COMPLEET / GEDEELTELIJK

**Gedaan:**
- <punt>

**Openstaand:**
- <punt of: geen>

**Why:** Sessie-continuïteit.
**How to apply:** Lees bij sessiestart op dezelfde branch.
```

Update ook de `session_latest`-regel in MEMORY.md.

---

## EINDRAPPORT

| Fase | Check | Status |
|---|---|---|
| 0a | Branch geïsoleerd | |
| 0b | Geen uncommitted werk | |
| 0c | Commits gepusht | |
| 0d | PR zichtbaar | |
| 1a | FunctionApp build | |
| 1b | BlazorAdmin build | |
| 2b | CHANGELOG bijgewerkt | |
| 2c | Docs actueel | |
| 3b | PR + CI groen | |
| 3c | Afgeronde issues op de juiste eindstatus (`awaiting-release` of `closed`) | |

- Alle ✅ → `✅ Sessie volledig afgesloten`
- ⚠️ aanwezig → `⚠️ Afgesloten met aandachtspunten`
- ❌ aanwezig → `❌ NIET afgesloten — los blocker op en voer /sluitsessie opnieuw uit`

Sluit af met één aanbevolen volgende actie.

**Alleen eigen werk (#2049).** Rapport, chatregel en aanbevolen volgende actie noemen alleen werk
waarvan deze sessie volgens de vastgelegde fase implementer of reviewer is. Issues, PR's en
besluiten van de andere agent of een andere sessie noem je niet, ook niet als "wacht op de
eigenaar": die eigenaar meldt het zelf. Controleer vóór het rapport per genoemd issue of je daarin
implementer of reviewer bent; zo niet, weglaten.

**Waar het rapport staat (#1728).** Dit eindrapport (tabel, eindstatus, ⚠️/❌-toelichting,
aanbevolen volgende actie en eventueel het banner) gaat als één comment op het issue of de PR van de
sessie, niet in de chat; zonder issue of PR (read-only sessie) in de sessie-overdracht uit Fase 4.
Regel 4a uit `AGENTS.md` geldt voor die comment. Wat de eigenaar moet beslissen, staat in een
beslissurvey. In de chat komt één regel: eindstatus, link naar de comment en, als er een besluit
openstaat, het pad naar de survey (`CONTRIBUTING.md`, "Afronding aan de eigenaar").

**Alleen als alle checks ✅ zijn** (volledig groen, geen enkele ⚠️ of ❌): plaats na de
aanbevolen volgende actie, als allerlaatste in de eindrapport-comment, dit banner in een code block:

```
  ██████╗ ██╗  ██╗ █████╗ ██╗   ██╗
 ██╔═══██╗██║ ██╔╝██╔══██╗╚██╗ ██╔╝
 ██║   ██║█████╔╝ ███████║ ╚████╔╝
 ██║   ██║██╔═██╗ ██╔══██║  ╚██╔╝
 ╚██████╔╝██║  ██╗██║  ██║   ██║
  ╚═════╝ ╚═╝  ╚═╝╚═╝  ╚═╝   ╚═╝
```

Bij ⚠️ of ❌ dit banner NIET tonen — dat zou een onafgeronde sessie als voltooid voorspiegelen.
