---
name: autonoom
description: "Autonome ontwikkelcyclus bij `/autonoom`: toegewezen issues triageren, in een eigen worktree bouwen, CI bewaken, de andere agent laten reviewen en naar develop mergen volgens de zelfmerge-regel. `main`, Azure/kosten, schema en werkinstructies/skills blijven bij de eigenaar; niets gaat naar `main` zonder `--release`."
disable-model-invocation: false
argument-hint: "[--dry-run] [--features] [--release]"
---

# Autonome ontwikkelcyclus

Doorloop voor de vooraf toegewezen scope: fase 0 → 0.5 → 1 → 2 ⇄ 2b → 3 → 3.5 (alleen `--release`) → 4 → 5 → eindrapport.

`AGENTS.md` is leidend en al geladen. Deze skill herhaalt die regels niet, geeft geen extra bevoegdheid
en geldt voor Codex en Claude Code. Links zijn relatief aan deze `SKILL.md`; open ze als de fase erom vraagt.
Wie deze skill bewerkt houdt commando's werkend op Windows én macOS (`AGENTS.md`); een regex over een pad
herkent beide scheidingstekens (`[\\/]`), nooit alleen de backslash.

## Grenzen

- **Scope.** Alleen vooraf toegewezen, functioneel gescheiden issues. Nieuw gevonden werk dat overlapt of door een andere sessie is geclaimd rapporteer je; je pakt het niet op.
- **Merge.** `/autonoom` autoriseert ontwikkeling en PR's. Naar `develop` alleen via de zelfmerge-regel. `main`, deploy en alleen-eigenaar-uitzonderingen vragen `--release` of een eigenaarsbesluit. Voldoet een PR niet: fase `eigenaarsbesluit` + `turn: owner`, met het eigenaarspunt.
- **Runtime.** Start, stop, clean en migraties alleen met een vooraf vastgelegde exclusieve reservering. Bij een andere of onbekende runtime-eigenaar: services intact laten en de open check melden. Leg reservering en vrijgave vast in de overdracht.
- **SHADOW (protocol v1).** Registratie geeft geen bevoegdheid of lock (`docs/SAMENWERKING-AGENTS.md`). Wacht alle verplichte verificaties af tot ze voltooid zijn (gejoined); annuleer er geen om een review af te ronden.
- **Publicatie.** Regel 4a geldt voor elk issue, elke PR-tekst en elk comment.

## Argumenten

- `--dry-run`: toon wat er zou gebeuren, wijzig niets.
- `--features`: neem ook grote feature-issues mee (fase 1); zonder dit argument sla je ze over.
- `--release`: voer fase 3.5 uit via de skill `release`. Zonder dit argument gaat niets naar `main`, zodat de eigenaar eerst lokaal kan testen.

Symbolen: ✅ in orde · ⚠️ aandachtspunt · ❌ harde blocker, stop en meld aan de eigenaar.

## Fase 0 — Wachtende PR's en eigen afgerond werk

**0a Zelfmerge.** Zoek kandidaten:

```
gh pr list --state open --base develop --json number,title,headRefName,isDraft,statusCheckRollup
gh issue list --state open --search '"Wacht op merge door de implementer" in:comments' --json number,title,labels
```

De tweede query vindt issues die de CI-bot afrondde en die alleen op de merge wachten: geen `turn:`-label en
als laatste workflowcomment "Wacht op merge door de implementer". Een zoekhit is slechts een kandidaat. Kandidaten zijn alleen je eigen PR's en PR's waarvan de CI-bot de
implementer was. Andermans PR's rapporteer je. Is er een kandidaat: lees [Zelfmerge](references/zelfmerge.md).

**0b Opruimen.** `git fetch origin main develop`, zonder een gedeelde checkout te wijzigen. Verwijder alleen
eigen, bevestigd gemergede branches en worktrees zonder actieve sessie of onverwerkt werk (S0). Geen
globale cleanup: een verdwenen remote-branch bewijst niet dat lokaal werk overbodig is.

**0c Productie lezen** via `git show origin/main:<pad>`; wissel de hoofd-checkout niet.

**0d Deploy op `main`.** `gh run list --branch main --workflow deploy.yml --limit 3` toont de recente status.
Volg voor elke gemergde productie-PR [Productiedeploy controleren](../release/references/deploycontrole.md):
de `push`-run hoort bij de exacte merge-SHA, alle jobs en de actieve migratie zijn geslaagd, en de live
Playwright-check loopt tot de GUI na login foutvrij echte gegevens toont. Meld elke waargenomen live
browserfout direct aan de eigenaar als mogelijke productiestoring. Bij een bevestigde SHA volgt direct de
hotfixroute vanaf `main`; is de SHA verschoven of onbekend, herhaal dan eerst de deploycontrole op de
actuele `main`. Ontbrekend of mislukt bewijs blokkeert succesmelding en tag. De lokale
`http://localhost:7094/api/health` (alleen met gereserveerde runtime) is een debugversie, geen productiebewijs.

## Fase 0.5 — Securitytriage (verplicht, vóór ander werk)

Niet optioneel. De triage zelf moet slagen voordat je verdergaat. Elk open securityissue zonder
`status: awaiting-release` is een blokkade tot het is opgelost of de eigenaar anders beslist. Wat je in
de tussentijd nog mag doen hangt af van wie de eigenaar van dat issue is.

- Haal op: `gh issue list --state open --label "type: security" --json number,title,labels,body`, en herhaal de query voor het legacylabel `security`. Dat label is nog in gebruik, dus één lege query bewijst geen lege wachtrij. Maak geen nieuwe legacylabels.
- Een query- of toegangsfout is geen groene triage: ❌, stop en meld. Controleer daarnaast de Security Gate en open alerts via de releaseprocedure.
- Beoordeel elk open securityissue en bepaal per issue het geval uit de tabel. Prioriteit geeft geen eigenaarschap. Meld elke blokkade aan de eigenaar, zonder werkclaim en zonder andermans labels te wijzigen.

| Geval (beide query's geslaagd) | Wat je doet |
|---|---|
| `status: awaiting-release` | Geen blokkade: de fix staat in `develop` en gaat mee met de release. Het issue blijft terecht open; niet opnieuw implementeren. |
| Vooraf aan jou toegewezen, zonder overlap, autonoom oplosbaar | Eerst oplossen via fase 2, vóór ander werk. |
| Vastgesteld van een andere sessie (vastgelegde implementer of claim) | Melden. Je eigen toegewezen werk gaat door en de release blijft dicht. Bouw niet zelf andermans fix om dat op te heffen. |
| Aan jou toegewezen maar niet autonoom oplosbaar, of eigenaarschap niet vastgesteld of overlappend | Melden en stoppen (❌): geen ander werk tot de eigenaar beslist. |

- Niets open en beide query's geslaagd: ✅ voor de issue-triage. Dat bewijst niets over Security Gate of release-securitypoort; die blijven verplicht.

## Fase 1 — Triage

`gh issue list --state open --limit 50 --json number,title,labels,body`. Deel elk issue in en toon de indeling
vóór je implementeert, inclusief overgeslagen grote features met reden. Uitvoeren kan alleen binnen de
toegewezen scope, zonder overlap.

| Klasse | Kenmerken | Actie |
|---|---|---|
| Uitvoerbaar-klein | `type: bug`/`security`/`chore`/`docs` of kleine verbetering zonder nieuw scherm of endpoint; technisch helder, geen eigenaarsbesluit, alle gegevens in de codebase, binnen de gratis Azure-stack; ≤ ~3 bestanden, ≤ ~1 dag, geen nieuwe tabel of pagina | Uitvoeren |
| Uitvoerbaar-groot | `type: feature`, `enhancement` of `epic`; meerdere nieuwe bestanden, nieuwe tabel, Blazor-pagina of endpoints; helder en volledig gespecificeerd | Alleen met `--features`; anders overslaan zonder label (de eigenaar kiest het moment) |
| Wacht op eigenaar | `status: waiting-owner` of `turn: owner` (altijd overslaan); architectuurregel onduidelijk; AVG-/securityafweging; budget- of infrawijziging; te vaag om te bouwen | Overslaan, besluit rapporteren |
| Al gebouwd | `status: awaiting-release`: gemerged naar `develop`, wacht op de release | Overslaan, niet opnieuw implementeren |
| Geblokkeerd | Afhankelijk van een issue dat niet klaar is; CI of deploy rood op `main` (0d) | Overslaan |

Eigenaarsbesluit nodig bij een toegewezen issue: zet de open vraag in een comment en wissel alleen het
`turn:`-label naar `turn: owner` (remove+add in één operatie). Geen synoniemen of eigen wachtlabels;
wijzig `status:` niet met de hand.

## Fase 2 — Implementatie

Verwerk de uitvoerbare issues op prioriteit (laagste nummer eerst, tenzij afhankelijkheden anders vragen).
Volg per issue de Ontwikkelcyclus uit `AGENTS.md` (stap 1–5). Deze cyclus voegt toe:

- **Vooraf.** Controleer taakclaim, overlap en eigen branch/worktree (S0) en lees het hele issue (`gh issue view <nr>`).
- **Branches.** Kleine, samenhangende issues (zelfde laag, zelfde pagina) mogen in één branch en PR; een grote feature of architectuurwijziging krijgt een eigen branch. Eén implementer per batch.
- **FunctionApp-C# gewijzigd.** Herstart je eigen FunctionApp (`./scripts/dev/Stop-Debug.ps1`, dan `./scripts/dev/Start-Debug.ps1`, dat zelf op `/api/health` wacht): de isolated worker kent geen hot reload. Alleen met reservering.
- **Docs (stap 2b).** Een GUI-wijziging, ook alleen tekst, betekent altijd `docs/BEHEERDER-HANDLEIDING.md` nalopen. CHANGELOG in de juiste sectie (`Added`/`Fixed`/`Changed`/`Security`), geschreven voor de gebruiker: "Beheerders kunnen nu X", niet "Methode Y aangepast".
- **PR openen.** Zonder terminalinvoer, met een vooraf op regel 4a gecontroleerde tekst in een bestand: `gh pr create --draft --base develop --title "<type>(#<nr>): …" --body-file <pr-tekst>`. Alleen een urgente productiefix vanaf `origin/main` gebruikt `--base main`; volg daarna de backportregel.
- **Review en merge.** De PR blijft draft tot CI groen is en de andere agent de actuele head-SHA reviewde. Mergen naar `develop` volgens [Zelfmerge](references/zelfmerge.md); `main` alleen via fase 3.5. Bouw je een hotfix-PR naar `main`, doorloop dan ook [Stap F](references/main-checklist.md); de merge blijft bij de eigenaar.
- **CI rood.** Rode Security Gate of AVG-schending: stop en meld direct. Buildfouten na drie fixpogingen: stop. Behoud branch en worktree, laat de PR draft en rapporteer fout, checks, werkstatus en open besluit. Geen `checkout main`, branch- of remote-verwijdering of terugdraaien van andermans werk.
- **Issue sluiten.** Niet zelf (enige uitzondering: de hotfixregel in `AGENTS.md`, Labels): `close-released-issues.yml` doet dat bij de release-tag en ruimt ook de statuslabels op (een handmatige close laat `status: awaiting-release` achter). Meld een issue pas als gesloten na een groene run (`gh run list --workflow close-released-issues.yml --limit 1 --json conclusion`); tot dan blijft het open.

## Fase 2b — Hercheck

Haal na fase 2 altijd opnieuw de open issues op (query van fase 1, plus `createdAt`) en vergelijk: er kan
werk zijn bijgekomen via Dependabot, securityscans, CI-alerts of de eigenaar.

- Nieuwe issues: inventariseer; implementeer alleen binnen de toegewezen, niet-overlappende scope.
- Wachtte op de eigenaar en heeft nu genoeg context: herclassificeer.
- Nieuwe securityissues of -alerts: hoge prioriteit; rapporteer ze en pas per issue de gevallen van fase 0.5 toe.

Herhaal ophalen, classificeren en fase 2 zolang er toegewezen uitvoerbare issues zijn; ga pas naar fase 3
als die scope af is. Rapporteer wat verder openstaat en neem geen werk van anderen over om de lijst leeg
te krijgen. Geen maximum, maar meld het na meer dan vijf rondes zonder voortgang.

## Fase 3 — Synccontrole

Na afronding van de toegewezen PR's en groene CI:

- `git fetch origin main develop`. Vergelijk de versie in `git show origin/main:FunctionApp/fa-dev-sportlink-01.csproj` (productie) met die op `origin/develop` (integratie), zonder een gedeelde checkout te wijzigen. De lokale health is geen productiebewijs.
- Vergelijk je eigen branch met zijn upstream en push alleen die branch, nooit direct naar `main` of `develop`. Ontbreekt de upstream: leg hem vast bij de push.
- Herhaal voor elke gemergde productie-PR de deploycontrole van 0d (run op de merge-SHA, alle jobs, live browser na login).

## Fase 3.5 — Release (alleen met `--release`)

Zonder `--release`: sla over en meld "✅ Toegewezen ontwikkelscope afgerond. Start `/release` (of
`/autonoom --release`) als je klaar bent om naar productie te gaan." Rapporteer afzonderlijk welke PR's
via de zelfmerge-regel naar `develop` gingen en welke op een eigenaarspunt wachten, en noem een
openstaande securityblokkade uit fase 0.5.

Met `--release` van de eigenaar: herhaal eerst de securitytriage van fase 0.5. Staat er nog een blokkade
open (elk open securityissue zonder `status: awaiting-release`, van wie dan ook), dan start je de release
niet, ook niet als de controles van `/release` zelf groen zouden zijn: meld het aan de eigenaar. Een issue
met `status: awaiting-release` houdt de release niet tegen; de release levert die fix juist uit.

Is de triage vrij: lees [Stap F](references/main-checklist.md) en voer de skill `release`
volledig uit (Claude Code: `Skill({ skill: "release" })`; Codex: lees de `release`-skill uit de repository).
Hier staat bewust geen kopie van de releasestappen: één procedure op één plek loopt niet uit de pas.
Geef `--dry-run` door als de eigenaar om een proefrun vroeg. Toets vóór de merge naar `main` elk punt van
Stap F aan de actuele release-head; één rood punt of ontbrekend bewijs blokkeert. R6 gebruikt de
deploycontrole van 0d (juiste run, jobs, live pagina met gegevens na login) vóór R7 (tag).

Geslaagd als `/release` zijn eindrapport zonder ❌ afsluit. Een STOP uit de securitypoort van `/release`
stopt ook deze cyclus: niet door naar fase 4, stopconditie melden aan de eigenaar.

## Fase 4 — Volgende taak

Volgende vooraf toegewezen taak: controleer overlap en maak een nieuwe eigen worktree vanaf `origin/develop`
(S0, met issue- en sessie-identificatie). Geen generieke iteratiebranch, nooit de gedeelde checkout
wisselen. Zonder volgende opdracht: behoud de huidige worktree en rapporteer de eindstand.

## Fase 5 — Debugomgeving

Controleer eerst poorten, processen en de reservering. Start of herstart alleen de eigen, exclusief
gereserveerde runtime; rapporteer anders welke check ontbreekt en laat de services intact.

```powershell
Import-Module ./scripts/dev/DevServices.psm1 -Force   # enige poortdetectie die op Windows én macOS werkt
$p = Get-DebugPorts
$p.FunctionApp, $p.BlazorAdmin, $p.Azurite | ForEach-Object { Test-PortListening -Port $_ }
```

- Draaien alle drie: `Invoke-RestMethod http://localhost:7094/api/health` en klaar.
- Ontbreekt er iets en ben jij de runtime-eigenaar: `./scripts/dev/Start-Debug.ps1 -Clean` (stopt, ruimt stale fingerprints op, start en wacht zelf tot alles gereed is). Daarna de health-check en `(Invoke-WebRequest http://localhost:5242/).StatusCode`.
- Nooit `Stop-Process -Name`: dat stopt elk dotnet- en node-proces op de machine, en `dotnet watch` herstart zijn kindproces meteen.
- BlazorAdmin volgt wijzigingen via hot reload zolang `Start-Debug` draait; de FunctionApp herstart je na elke C#-wijziging. Buildvolgorde: `docs/VERIFICATIE-SCRIPTS.md`, *Verificatielus vóór overdracht*.

## Eindrapport

Eén comment op het issue of de PR van de run, niet in de chat. Bij meerdere issues bij het eerste, met een
verwijzing vanuit de andere; zonder issue of PR in de sessie-overdracht in memory. Regel 4a geldt.
Eigenaarsbesluiten staan in een beslissurvey. In de chat één regel: eindstatus, link naar de comment en bij
een open besluit het pad naar de survey (`CONTRIBUTING.md`, "Afronding aan de eigenaar").

Kop `## Autonome cyclus — resultaat`, daaronder per onderdeel deze velden, en tot slot de aanbevolen
volgende actie voor de eigenaar (bijvoorbeeld iets testen, of een issue dat op een besluit wacht). Vul elk
veld in: ✅/⚠️/❌, issue- of PR-nummers, `geen` of `n.v.t.`. Een controle die niet is uitgevoerd meld je
als niet uitgevoerd, nooit als leeg of geslaagd.

| Onderdeel | Velden |
|---|---|
| Fase 0 — Voorbereiding | PR's gemerged · branches opgeruimd · main up-to-date · deploy-workflow (run, uitslag per job) · productie-GUI (rendercheck of "verificatie ontbreekt") |
| Fase 0.5 — Security | open bij start · opgelost · geblokkeerd (wacht op eigenaar) · status ✅ schoon / ⚠️ blokkade van een andere sessie, release dicht / ❌ gestopt, eigenaarsactie vereist |
| Fase 1 — Issues | uitgevoerd klein · uitgevoerd groot (`--features`) · overgeslagen groot · overgeslagen (wacht op eigenaar) · geblokkeerd |
| Fase 2 — Implementatie | per issue: wat gedaan, PR-URL, CI-status, gesloten ja/nee |
| Onvoltooid eigen werk | per issue: reden, behouden branch/worktree, overdracht en eigenaarsbeurt |
| Fase 2b — Hercheck | rondes · nieuwe issues |
| Fase 3 — Sync | lokaal = online · versie consistent |
| Fase 4 — Volgende taak | issue en eigen branch/worktree, of geen nieuwe opdracht |
| Fase 5 — Debug | FunctionApp :7094 · BlazorAdmin :5242 · Azurite :10000 |

## Escaleer naar de eigenaar bij, en alleen bij

- Rode Security Gate of AVG-schending: stop en meld direct.
- Mislukte deployjob, gemiste actieve migratie of mislukte rendercheck op de live Admin GUI.
- Meer dan drie build-iteraties zonder voortgang.
- Architectuurkeuze met meerdere gelijkwaardige paden.
- AVG- of CISO-blokkade die een codekeuze vereist.
- Issue vereist een betaalde Azure-resource.
- Versiebump-besluit (MAJOR of MINOR zonder duidelijk issue).
