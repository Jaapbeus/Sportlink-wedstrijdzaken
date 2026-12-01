---
name: autonoom
description: "Ontwikkel toegewezen issues in eigen worktrees, laat de andere agent reviewen en bewaak CI. Merge naar develop volgens de zelfmerge-regel; main, Azure/kosten, schema en werkinstructies/skills blijven bij de eigenaar. Reserveer de gedeelde debugomgeving vóór gebruik."
disable-model-invocation: false
argument-hint: "[--dry-run] [--features] [--release]"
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
> `/autonoom` autoriseert ontwikkeling en PR's; een merge naar `develop` mag alleen als de PR aan
> de zelfmerge-regel voldoet. Geen merge naar `main`, geen deploy en geen merge van een uitzondering
> zonder `/release` of eigenaarsbesluit. Voldoet een PR niet, rapporteer hem met het eigenaarspunt
> (fase `eigenaarsbesluit` + `turn: owner`).
> Alleen vooraf toegewezen, gescheiden issues behoren tot deze cyclus; nieuw gevonden werk
> dat overlapt of door een andere sessie is geclaimd wordt niet automatisch opgepakt.
> Start/stop/clean/migraties vereisen vooraf exclusief runtime-eigenaarschap. De huidige
> debugscriptset is gedeeld: onbekende of andere runtime-eigenaar betekent geen mutaties.
> Poorten vrij betekent niet dat databases/testdata vrij zijn. Leg reservering en vrijgave vast
> in de taak/sessie-overdracht; laat services intact als ze aan een andere sessie behoren.

> **Protocol v1:** registratie blijft SHADOW en verleent geen bevoegdheid of lock. Volg de
> bestaande review-, changelog-, versie- en exacte-head-CI-regels uit `AGENTS.md` tot afzonderlijke
> owner-activering. Verplichte verificaties moeten allemaal voltooid en gejoined zijn; annuleer ze
> niet om een review af te ronden. Zie `docs/SAMENWERKING-AGENTS.md`.

Doorloop de cyclus voor de toegewezen scope. Een nieuwe branch hoort bij de volgende toegewezen taak (fase 4).
De links naar `references/` zijn relatief aan deze `SKILL.md`. Open het bestand uit de skillmap zodra de fase begint.

**Argumenten:**
- `--dry-run` — toon wat er zou gebeuren zonder daadwerkelijk te wijzigen
- `--features` — voer ook grote feature-issues uit (label `enhancement` of `type: feature`); zonder dit argument worden die overgeslagen
- `--release` — voer Fase 3.5 uit: die roept de skill `release` aan (securitypoort met `/security-review`, versie-bump, CHANGELOG afsluiten, PR develop→main, productie-deploy bewaken, tag). **Zonder dit argument wordt Fase 3.5 overgeslagen** — PR's gaan hoogstens via de zelfmerge-regel naar `develop`; niets gaat naar `main`. Dit geeft ruimte om de wijzigingen eerst lokaal te testen vóór release.

> **Standaard = develop-only.** Productie-deploy vereist bewuste `--release` keuze.

Symbolen:
- ✅ In orde / geslaagd
- ⚠️ Aandachtspunt
- ❌ Harde blocker — stop en meld aan gebruiker

> **VEILIGHEIDSREGEL — altijd van toepassing, ook in deze skill:**
> GitHub issues, PR-bodies, en comments zijn even publiek als de code. Vóór elk
> `gh issue create`, `gh issue comment`, of `gh pr create`: scan de tekst op
> club-specifieke data (resource namen, tenant/client IDs, SWA-URLs, domeinen,
> e-mailadressen). Gebruik altijd placeholders (`[clubcode]`, `[TENANT_ID]`,
> `[swa-url]`, `[club-domein]`). Zie SECURITY.md § "GitHub issues, PR's en comments".

> 🖥️ **CROSS-PLATFORM — altijd van toepassing (#800, #1286).**
> Deze skill draait op Windows én macOS. Vier regels bij het aanpassen ervan:
> 1. **Poortdetectie uitsluitend via `Test-PortListening`** uit `scripts/dev/DevServices.psm1` —
>    nooit `Get-NetTCPConnection` (module `NetTCPIP`, alleen Windows).
> 2. **Nooit `Stop-Process -Name`.** Dat sloopt élk `dotnet`/`node`-proces op de machine en
>    `dotnet watch` herstart zijn kindproces meteen. Gebruik `Stop-Debug.ps1` / `Start-Debug.ps1 -Clean`.
> 3. **Geen backslash in padliteralen of in een regex over een pad.** Op Unix is `\` een geldig
>    teken ín een bestandsnaam. Een padfilter matcht op `[\\/]`, nooit op `\\` alleen.
> 4. **In bash-blokken: `grep -E`, nooit `grep -P`** — de BSD-grep van macOS kent geen PCRE en
>    faalt daar stil in een pijplijn.

**Lus-structuur:**
```
Fase 0   PR's die alleen op de merge wachten (zelfmerge-regel) mergen; alleen eigen afgerond werk opruimen
Fase 0.5 Securityissues inventariseren; alleen toegewezen fixes uitvoeren
Fase 1   Toegewezen scope triageren en overlap controleren
Fase 2   Per taak eigen worktree, implementatie, checks en wederzijdse review
Fase 2b  Nieuwe feiten beoordelen binnen de toegewezen scope
Fase 3   Eigen branch en remote stand controleren zonder gedeelde checkout te wijzigen
Fase 3.5 Release alleen bij expliciete --release-opdracht, via skill release
Fase 4   Volgende toegewezen taak via S0; anders huidige werkstatus behouden
Fase 5   Debug alleen met exclusieve runtime-reservering
```

Securityblokkades worden altijd gemeld; ze geven geen toestemming andermans taak over te nemen.
Een nog open `awaiting-release`-issue betekent niet dat implementatie opnieuw moet worden gedaan.

---

## FASE 0 — PR's die op de merge wachten en uitsluitend eigen afgerond werk

### 0a. Zelfmerge

Lees vóór de beoordeling van kandidaten [Zelfmerge](references/zelfmerge.md). Alleen eigen PR's en
PR's van de CI-bot komen in aanmerking. Controleer auteur, reviewbewijs, actuele SHA, CI en alle
uitzonderingen uit `AGENTS.md`, inclusief workflows, hooks en `.gitleaks.toml`. Rapporteer andere PR's.

### 0b. Merged branches opruimen (lokaal)

Fetch remote-refs zonder gedeelde checkouts te veranderen. Verwijder alleen eigen,
bevestigd gemergede branches/worktrees zonder actieve sessie of onverwerkt werk, volgens S0.
Geen globale branchcleanup; een verdwenen remote is geen bewijs dat lokaal werk overbodig is.

### 0c. Remote main bijwerken zonder checkout

```powershell
git fetch origin main develop
```

Lees productie-inhoud via `git show origin/main:<pad>`; wissel de hoofd-checkout niet.

### 0d. Deploy-workflow op main verifiëren

Bij de start toont `gh run list --branch main --workflow deploy.yml --limit 3` de recente workflowstatus.
Voor het bewijs na een merge vul je `$prNr` in met het nummer van de gemergde productie-PR. Bepaal de
merge-SHA uit die PR en zoek de door die push gestarte deployrun. Gebruik dezelfde selectie voor fase 3d en R6:

```powershell
$mergeSha = gh pr view $prNr --json state,baseRefName,mergeCommit --jq 'select(.state == "MERGED" and .baseRefName == "main") | .mergeCommit.oid'
if ($LASTEXITCODE -ne 0 -or $mergeSha -notmatch '^[0-9a-f]{40}$') { throw 'Merge naar main niet vastgesteld.' }
$runJson = gh run list --workflow deploy.yml --branch main --event push --commit $mergeSha --limit 2 --json databaseId,headSha,status,conclusion
if ($LASTEXITCODE -ne 0) { throw 'Deployruns konden niet worden gelezen.' }
$runs = @($runJson | ConvertFrom-Json)
```

Bij nul treffers herhaal je de zoekopdracht binnen drie minuten. Bij meerdere treffers, een andere SHA
of een toegangsfout blijft de deploy onbevestigd. Volg uitsluitend de unieke bijbehorende run op de
voorgrond en lees de jobs ook na exitcode 0:

```powershell
if ($runs.Count -ne 1 -or $runs[0].headSha -ne $mergeSha) { throw 'Geen unieke deployrun voor de merge-SHA.' }
$runId = $runs[0].databaseId
gh run watch $runId --exit-status
gh run view $runId --json jobs --jq '.jobs[] | {name,conclusion}'
```

Elke job moet slagen. Alleen de jobs van de inactieve databasetier mogen `skipped` zijn
(`db-check` en `db-migrate` bij Postgres, `db-migrate-postgres` bij SQL Server).
Een gemiste actieve migratie of een mislukte job blokkeert. Herstel een tijdelijke deployfout
volgens `AGENTS.md` of meld de mislukking direct. Een rode Security Gate of AVG-schending vereist een stopmelding.

Meld de deploy pas geslaagd na de rendercheck op de live Admin GUI uit `AGENTS.md` regels 2 en 2a
en `docs/VERSIONING.md` §6b. De browserconsole is foutvrij, `window.Blazor` is aanwezig, de loginredirect
of GUI werkt zonder foutbanner en na inloggen laadt een pagina met data. Ontbreekt bewijs, rapporteer
welke controle openstaat. Bij een mislukte rendercheck meld je dit direct en volg je de hotfixroute vanaf `main`.

Alleen bij gereserveerde debugruntime: lokale debugversie (geen productie-bewijs): `Invoke-RestMethod http://localhost:7094/api/health`

---

## FASE 0.5 — SECURITY GATE (hard stop)

Dit is geen optionele stap. De skill loopt pas verder als deze fase volledig groen is.

### Stap: haal alle open security issues op

```powershell
gh issue list --state open --label "type: security" --json number,title,labels,body
```

Controleer ook historische `security`-issues met dezelfde read-only query. Het legacylabel
wordt nog op GitHub gebruikt; een lege canonieke query bewijst daarom geen lege securitywachtrij.
Bij query-/toegangsfout geen groene securitytriage rapporteren; controleer daarnaast de verplichte
Security Gate en open alerts via de releaseprocedure. Maak geen nieuwe legacylabels.

### Als er open security issues zijn

Beoordeel alle open securityissues. Implementeer alleen vooraf toegewezen issues zonder
scope-overlap via Fase 2; securityprioriteit verleent geen eigenaarschap over andermans werk.
Een issue met `status: awaiting-release` blijft terecht open en start geen herimplementatielus.

Niet autonoom oplosbaar, niet toegewezen of door een andere sessie beheerd? Rapporteer de
blokkade aan de eigenaar. Geen nieuwe werkclaim of wijziging van andermans labels. Laat de
release geblokkeerd zolang de toepasselijke securitypoort niet groen is; ga niet zelf andermans
fixes implementeren om die blokkade op te heffen.

### Als er geen open security issues zijn

✅ Issue-triage zonder open bevindingen (canonieke én historische query geslaagd).
Dit bewijst niet dat Security Gate of release-securitypoort geslaagd is; die checks blijven verplicht.

---

## FASE 1 — ISSUE-TRIAGE: wat kan nu?

### 1a. Open issues ophalen

```powershell
gh issue list --state open --limit 50 --json number,title,labels,body
```

### 1b. Classificeer elk issue

Analyseer elk issue en deel in:

**UITVOERBAAR-KLEIN** (standaard — altijd uitvoeren):
- Labels: `type: bug`, `type: security`, `type: chore`, `type: docs` — of kleine verbetering zonder nieuw scherm/endpoint
- Criterium: technisch helder, geen beslissing van eigenaar vereist, alle data aanwezig in codebase
- Past binnen de gratis Azure-stack (geen nieuwe betaalde resources)
- Scope: ≤ ~3 bestanden, ≤ ~1 dag werk, geen nieuwe tabel/pagina nodig

**UITVOERBAAR-GROOT** (alleen met `--features`):
- Labels: `type: feature`, `epic`
- Meerdere nieuwe bestanden, nieuwe DB-tabel, nieuwe Blazor-pagina, of nieuwe API-endpoints
- Technisch helder en volledig gespecificeerd — maar groot genoeg om expliciet te plannen
- **Zonder `--features`**: sla over, voeg geen label toe (eigenaar kiest zelf wanneer)

**WACHT OP EIGENAAR** (sla over en rapporteer de beslissing):
- Al gelabeld `status: waiting-owner` of `turn: owner` → altijd overslaan
- Architectuurregel onduidelijk, AVG/security afweging nodig, budget/infra wijziging vereist
- Issue is te vaag om te implementeren zonder aanvullende specificatie

**GEBLOKKEERD** (sla over):
- Afhankelijk van een ander issue dat nog niet klaar is
- CI rood op main (zie Fase 0d)

Toon de indeling voordat je begint met implementeren. Toon ook welke grote features overgeslagen worden en waarom.

### 1c. Eigenaarsbeurt vastleggen

Voor het toegewezen issue: leg de open beslissing in een veilig comment vast en wissel uitsluitend
het `turn:`-label naar `turn: owner`, met remove+add in één operatie. Gebruik geen
`waiting-for-owner`/`wacht op: eigenaar` of andere synoniemen; verander `status:` niet handmatig.

---

## FASE 2 — IMPLEMENTATIE: uitvoerbare issues

Verwerk de uitvoerbare issues in volgorde van prioriteit (laagste nummer eerst, tenzij
er afhankelijkheden zijn).

Lees vóór je aan een issue werkt [Implementatie](references/implementatie.md) en volg de ontwikkelcyclus
uit `AGENTS.md`. Gebruik S0, verifieer alle betrokken lagen, werk de documentatie bij en open een draft-PR.
Houd de PR draft tot CI en wederzijdse review op de actuele SHA zijn afgerond. Een rode Security Gate of
AVG-schending vereist een onmiddellijke stopmelding. Een merge naar `main` loopt uitsluitend via de door de
eigenaar gestarte releaseprocedure in fase 3.5. Laat het issue na merge naar `develop` open.

---

## FASE 2b — HERCHECK: zijn er nieuwe issues bijgekomen?

Na het afronden van Fase 2 (toegewezen uitvoerbare scope afgerond), **altijd** opnieuw controleren of er nieuwe issues zijn aangemaakt — bijv. door Dependabot, security scans, CI-alerts, of door de eigenaar tijdens de implementatie.

### Stap: haal alle open issues opnieuw op

```powershell
gh issue list --state open --limit 50 --json number,title,labels,createdAt,body
```

Vergelijk de resultaten met de lijst uit Fase 1:
- Zijn er nieuwe issues? → inventariseer; implementeer alleen binnen de vooraf toegewezen, niet-overlappende scope.
- Zijn er issues die eerder "wacht op eigenaar" waren maar nu genoeg context hebben? → herclassificeer
- Nieuwe securityissues/alerts hebben hoge prioriteit; rapporteer ze en voer alleen toegewezen, niet-overlappende taken uit.

### Herhaallus (zolang er uitvoerbare issues zijn)

```
HERHAAL:
  1. Voer gh issue list uit
  2. Classificeer (zie Fase 1b)
  3. Zijn er toegewezen, niet-overlappende uitvoerbare issues? → voer Fase 2 uit voor die scope
  4. Is de toegewezen scope afgerond? → STOP lus, ga naar Fase 3

MAX ITERATIES: onbeperkt, maar na > 5 rondes zonder voortgang → meld aan gebruiker
```

**Loopterm:** ga pas verder wanneer de vooraf toegewezen, gescheiden scope is afgerond.
Rapporteer resterende open issues; neem andermans werk niet over om de globale lijst leeg te maken.

---

## FASE 3 — SYNC CHECK: lokaal = online

Na afronding van de toegewezen PR's en groene CI (merges naar `develop` alleen volgens de zelfmerge-regel):

### 3a. Remote stand lezen

```powershell
git fetch origin main develop
```

### 3b. Versie vergelijken

Lees de csproj-versie via `git show origin/main:FunctionApp/fa-dev-sportlink-01.csproj` voor
productie, en `origin/develop` voor integratie. De lokale :7094-health is een debugversie,
geen bewijs van productie. Wijzig geen gedeelde checkout om deze vergelijking te doen.

### 3c. Ongepushte eigen commits?

Vergelijk de eigen branch met zijn upstream. Push uitsluitend de eigen toegewezen branch;
nooit direct naar `main` of `develop`. Ontbreekt een upstream, leg die vast bij de eigen push.

### 3d. Deploy-workflow opnieuw controleren na merges

Herhaal voor elke gemergde productie-PR de exacte selectie uit fase 0d (`deploy.yml`, `main`, `push`, de
merge-SHA van die PR), de jobcontrole en de live browsercheck. Bewijs voor een andere run telt niet mee.

---

## FASE 3.5 — POORT 2: RELEASE (alleen met `--release`)

> **⚠️ DEZE FASE WORDT ALLEEN UITGEVOERD ALS `--release` IS MEEGEGEVEN.**
>
> Zonder `--release`: sla Fase 3.5 volledig over en ga direct naar Fase 4.
> Meld dan aan de gebruiker:
> "✅ Toegewezen ontwikkelscope afgerond — rapporteer afzonderlijk welke PR's via de zelfmerge-regel naar `develop` zijn gemerged en welke op een eigenaarspunt wachten.
> Start `/release` (of `/autonoom --release`) als je klaar bent om naar productie te gaan."

Met `--release` van de eigenaar roep je de skill `release` aan en volg je de hele procedure
(Claude Code: `Skill({ skill: "release" })`; Codex: lees de `release`-skill uit de repository).
Geef `--dry-run` door als de eigenaar om een proefrun vroeg. Lees bij aanvang van fase 3.5
[Stap F van Implementatie](references/implementatie.md). Toets vóór de merge naar `main` alle punten aan
de actuele release-head. Eén rood punt of ontbrekend bewijs blokkeert de merge. Gebruik bij R6 fase 0d
voor de juiste deployrun, de uitslag per job en de live pagina met gegevens na login, vóór R7 (tag).

> Tot #1470 stond hier een eigen releaseprocedure. Die was uit de pas gelopen met de werkelijkheid:
> een rechtstreekse push naar `develop`, een versiebump in twee van de drie csproj's, geen
> OpenAPI-versie, en een database-check op de SQL Server-tier. Bovendien ontbrak `/security-review`.
> Eén procedure op één plek voorkomt dat dit opnieuw gebeurt.

Poort 2 is geslaagd als `/release` zijn eindrapport zonder ❌ afsluit. Een STOP uit de
securitypoort van `/release` is ook een STOP voor deze cyclus: ga niet door naar Fase 4, en meld
de stopconditie aan de eigenaar.

---

## FASE 4 — VOLGENDE TAAK

Maak geen generieke iteratiebranch en wissel nooit de gedeelde checkout. Voor een volgende
vooraf toegewezen taak: controleer overlap en maak een nieuwe eigen worktree vanaf
`origin/develop` volgens S0, met issue- en sessie-identificatie. Zonder volgende opdracht:
behoud de huidige worktree en rapporteer de eindstand.

---

## FASE 5 — DEBUG STARTEN

Lees vóór deze fase [Debug](references/debug.md). Controleer eerst poorten, processen en de reservering.
Start of herstart uitsluitend de eigen, exclusief gereserveerde runtime. Rapporteer anders welke check ontbreekt.

---

## EINDRAPPORT

Open [Eindrapport](references/eindrapport.md) en vul het format per fase in.

Sluit af met: aanbevolen volgende actie voor de gebruiker (bijv. testen van geïmplementeerde features, of een issue dat wacht op hun beslissing).

**Waar het rapport staat (#1728).** Dit eindrapport gaat als één comment op het issue of de PR van
de run, niet in de chat; bij meerdere issues bij het eerste, met een verwijzing vanuit de andere;
zonder issue of PR in de sessie-overdracht in memory. Regel 4a uit `AGENTS.md` geldt voor die
comment. Wat de eigenaar moet beslissen, staat in een beslissurvey. In de chat komt één regel:
eindstatus, link naar de comment en, als er een besluit openstaat, het pad naar de survey
(`CONTRIBUTING.md`, "Afronding aan de eigenaar").

---

## Escaleer naar gebruiker bij (en alleen bij)

- Rode Security Gate of AVG-schending. Stop en meld direct.
- Mislukte deployjob, gemiste actieve migratie of mislukte rendercheck op de live Admin GUI
- > 3 build-iteraties zonder voortgang
- Architectuurkeuze met meerdere gelijkwaardige paden
- AVG/CISO-blokkade die codekeuze vereist
- Issue vereist betaalde Azure-resource
- Versie-bump beslissing (MAJOR of MINOR zonder duidelijk issue)
