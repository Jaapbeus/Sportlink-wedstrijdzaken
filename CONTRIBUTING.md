# Bijdragen aan Sportlink Wedstrijdzaken

Welkom! Werk je met wedstrijdzaken en zie je iets dat handiger kan? Een duidelijke bugmelding,
een betere uitleg of een praktische verbetering is hier net zo welkom als een bijdrage in C#.
De code staat publiek op GitHub; er is nog geen `LICENSE`-bestand. Stem gebruiks- en
distributierechten met de eigenaar af voordat je de software voor je club gebruikt.

## Inhoudsopgave

- [Voor andere clubs — jouw eigen instantie opzetten](#voor-andere-clubs)
- [Bijdragen als developer](#bijdragen-als-developer)
- [Branch-strategie](#branch-strategie)
- [Commit-conventies](#commit-conventies)
- [Pull Request-proces](#pull-request-proces)
- [Afronding aan de eigenaar](#afronding-aan-de-eigenaar)
- [Security](#security)
- [Lokale ontwikkelomgeving](#lokale-ontwikkelomgeving)

---

## Voor andere clubs

Wil je deze software gebruiken voor jouw vereniging? Zie [SETUP-NIEUWE-CLUB.md](SETUP-NIEUWE-CLUB.md) voor de volledige installatie-instructies. Voor eigen hosting heb je een Azure-omgeving en een Microsoft Entra ID tenant nodig.
Bekijk eerst [de kosten](SETUP-NIEUWE-CLUB.md#9-kosten). Wil je vooral rondkijken, begin dan
[lokaal](docs/DEVELOPER-SETUP.md) met [AllStars-testdata](docs/TESTMODUS-ALLSTARS.md#een-eerste-proefrondje).

**Nooit** fork-specifieke configuratie (tenant-IDs, connection strings, API-keys) terugsturen als Pull Request naar dit project — die horen in jouw eigen GitHub Secrets/Variables.

---

## Een vraag of idee delen

Open een [issue](https://github.com/Jaapbeus/Sportlink-wedstrijdzaken/issues/new/choose) met wat je
probeert te doen, waar je vastloopt en wat je verwachtte. Fictieve teams en een korte beschrijving
van de stappen zijn vaak al genoeg. Laat clubgegevens, persoonsgegevens en secrets weg; ook een
screenshot of foutmelding kan die bevatten. Meld kwetsbaarheden via de private route in [SECURITY.md](SECURITY.md).

## Bijdragen als developer

### Hoe werkt het?

1. **Fork** deze repository naar jouw eigen GitHub-account
2. Maak een **feature-branch** aan (zie [Branch-strategie](#branch-strategie))
3. Implementeer je wijziging — inclusief tests en documentatie
4. Maak een **Pull Request** naar `develop` van dit project (de integratiebranch — zie [Branch-strategie](#branch-strategie); alleen een release of urgente productiefix gaat naar `main`)
5. De eigenaar beoordeelt de PR, eventueel samen met Claude Code
6. Na goedkeuring wordt de PR gemerged

### Wat zijn welkome bijdragen?

- Bugfixes (met reproductiestappen in de issue)
- Verbeteringen die multi-club werking verbeteren
- Documentatie-verbeteringen
- Performance-verbeteringen zonder architectuurwijziging

### Wat wordt niet geaccepteerd?

- Club-specifieke configuratie, namen of waarden in broncode
- Wijzigingen die de security-architectuur (5 auth-lagen) verzwakken
- Features die AVG/GDPR-compliance schenden
- Code zonder documentatie of met incomplete implementatie

---

## Branch-strategie

```
main     ←── develop            (via PR: release naar productie)
  └── hotfix/#<issue>-<slug>    (via PR: urgente productiefix)

develop  ←── feature/#<issue>-<slug>  (via PR: nieuwe features en bugfixes)
```

| Type | Basis | PR naar | Wanneer |
|---|---|---|---|
| `feature/#<nr>-<slug>` | `develop` | `develop` | Nieuwe features, bugfixes, docs |
| `hotfix/#<nr>-<slug>` | `main` | `main` | Urgente productiefixes |
| `develop` | — | `main` | Release naar productie (na lokaal testen) |

### Regels

- **Altijd** een GitHub Issue aanmaken vóór je begint — de branch-naam bevat het issue-nummer
- **Nooit** direct committen naar `main` of `develop`
- Hangt branch B af van branch A? Maak B vanuit A, merge A naar `develop`, en rebase daarna B op
  `develop` (`git rebase develop`)
- Feature-branches starten vanuit `develop` (niet vanuit `main`)
- Gebruik voor Claude Code en externe bijdragen `feature/` of `hotfix/`. Codex gebruikt de namen uit de S0-tabel hieronder.
- Na bevestigde merge kan de eigenaar van de worktree zijn afgeronde feature-branch verwijderen zodra alle lokale wijzigingen zijn verwerkt en de sessie is gestopt.
- External contributors: fork → branch in je fork → PR naar `develop` van de upstream

### Sessie-isolatie (S0)

Leg issue, implementer, reviewer, sessie, scope en worktree vast. Controleer met `git worktree list --porcelain` de unieke sessie, branch en het absolute pad. Voer `git fetch origin develop main` uit. Open een nieuwe worktree met expliciete basis, bijvoorbeeld `git worktree add -b "<branch>" "<pad>" origin/develop`; quote `#`. Schrijf alleen binnen het absolute pad (Claude Code: `EnterWorktree({ path })`). Bij naambotsing krijgt een nieuwe branch een sessiesuffix. Een bestaande PR houdt de vastgelegde branch. Voor een afhankelijke B: start op A, merge A en rebase B op develop.

| Werk | Codex | Claude Code | Basis en PR |
|---|---|---|---|
| Worktree | `.codex/worktrees/<nr>-<sessie>` | `.claude/worktrees/<nr>-<sessie>` | Eigen geverifieerd pad |
| Feature, fix, docs of chore | `codex/<nr>-<slug>` | `feature/#<nr>-<slug>` | Vanaf en naar develop |
| Hotfix | `codex/hotfix-<nr>-<slug>` | `hotfix/#<nr>-<slug>` | Vanaf en naar main |
| Releasevoorbereiding | `codex/<nr>-release-<versie>` | `feature/#<nr>-release-<versie>` | Vanaf en naar develop |

De release-PR `develop` → `main` komt uit de gereserveerde acceptatieomgeving. Houd de worktree bij sessie-einde (Claude Code: `ExitWorktree({ action: "keep" })`). Hervatten mag na vastgelegde overdracht en alleen wanneer de vorige sessie klaar is met schrijven.

### Voorbeeld

```bash
# 1. Fork + clone
git clone https://github.com/JOUW-NAAM/Sportlink-wedstrijdzaken.git
cd Sportlink-wedstrijdzaken

# 2. Branch aanmaken (na issue #42 aanmaken op GitHub)
git checkout -b feature/#42-wedstrijd-exportfunctie

# 3. Werk... commit... push
git push -u origin feature/#42-wedstrijd-exportfunctie

# 4. Pull Request openen via GitHub UI naar de develop-branch van de upstream repository
```

---

## Commit-conventies

Dit project gebruikt [Conventional Commits](https://www.conventionalcommits.org/):

```
<type>(#<issue>): <beschrijving>
```

| Type | Wanneer |
|---|---|
| `feat` | Nieuwe functionaliteit |
| `fix` | Bugfix |
| `security` | Beveiligingsfix |
| `docs` | Alleen documentatie |
| `refactor` | Code-herstructurering zonder gedragswijziging |
| `chore` | Builds, dependencies, CI-configuratie |

**Voorbeelden:**
```
feat(#42): wedstrijd-export als CSV toevoegen
fix(#67): null-reference in PlannerDataAccess.GetMatchesAsync
docs(#81): SETUP.md bijwerken voor Azure Free Tier
```

**Versie-impact.** Het versienummer heeft vier cijfers (`MAJOR.MINOR.PATCH.REVISION`) en wordt in
twee fasen opgehoogd. **[docs/VERSIONING.md](docs/VERSIONING.md) is de enige bron** — onderstaande
samenvatting is er een verkorte weergave van; wijkt iets af, dan geldt VERSIONING.md.

*Tijdens development, op je feature-branch:*

| Commit | Bump |
|---|---|
| `feat:` — nieuwe functionaliteit | PATCH (`3.5.3.0 → 3.5.4.0`) |
| `fix:` / `security:` / kleine fix met zichtbaar effect | REVISION (`3.5.3.0 → 3.5.3.1`) |
| `chore:` / `docs:` / `refactor:` zonder zichtbaar effect | geen bump |

*Bij de release (`develop` → `main`), eenmalig door de eigenaar:* MINOR-bump als `[Unreleased]`
minstens één `feat:` bevat, anders een PATCH-bump; `BREAKING CHANGE:` geeft een MAJOR-bump.
**MINOR gaat dus nooit omhoog op een feature-branch.**

Zet het nummer synchroon in **alle drie** de csproj's — `FunctionApp/fa-dev-sportlink-01.csproj`,
`FunctionApp.Postgres/FunctionApp.Postgres.csproj` en `BlazorAdmin/BlazorAdmin.csproj` — en in alle
drie de velden (`Version`, `AssemblyVersion`, `FileVersion`). De Postgres-csproj wordt het vaakst
vergeten wanneer een wijziging alleen die tier raakt.

Voeg bij elke feature of fix ook een regel toe onder `## [Unreleased]` in
[CHANGELOG.md](CHANGELOG.md), geschreven voor de gebruiker.

---

## Pull Request-proces

1. Zorg dat alle CI-checks groen zijn — de Security Gate is **verplicht**
2. Vul het PR-template volledig in
3. Link het bijbehorende GitHub Issue (`Closes #42`)
4. Beschrijf wat er getest is en hoe
5. Nooit persoonsgegevens in PR-beschrijving, issue-comments of code

De eigenaar beoordeelt PRs binnen redelijke tijd. Feedback wordt in de PR gegeven. Een PR kan worden afgewezen als het niet aansluit bij de projectdoelen of architectuurregels.

### Herkomstlabels en automatische meldingen (#1711)

Elk issue heeft precies één herkomst (AGENTS.md, "Labels"): `source: codex`, `source: claude-code` of
`source: owner` als een agent of de eigenaar het issue opstelde, of een `via:`-label als het issue
automatisch ontstond. Er zijn twee `via:`-labels: `via: feedback-widget` (melding uit de feedbackwidget)
en `via: auto-exception` (onafgevangen exception, gemeld door
`Planner.Shared/Infrastructure/GitHubIssueReporter.cs` op beide tiers). Een `via:`-issue krijgt geen
extra `source:`.

De exception-reporter maakt een issue met precies `type: bug`, `priority: medium` en
`via: auto-exception`, zonder `status:` (de automatiek zet `status: triage`) en zonder het oude
`bug`-label. Direct daarna plaatst hij een vaste opdrachtcomment: implementer Claude Code, reviewer
Codex, fase triage (eigenaarsbesluit op #1711). De eerstvolgende interactieve Claude Code-sessie pakt de
melding op en legt dan sessie, branch en worktree vast. De reporter zet bewust geen `turn: claude-code`:
dat label start de CI-bot als tweede implementer naast die sessie (zie hieronder), en de poort van de bot
weigert een issue zonder `source: claude-code` of `source: owner` toch (met een comment en `turn: owner`).

Een herhaling van dezelfde fout (dezelfde `[fp:…]`-markering in de titel) krijgt een comment op het
bestaande issue, dat zo nodig wordt heropend. De reporter zoekt achtereenvolgens issues met
`via: auto-exception`, issues met het oude `bug`-label (meldingen van vóór #1711) en, zonder labelfilter,
de 500 recentste issues en PR's. Labels van een melding mag je corrigeren; laat de `[fp:…]`-markering in
de titel staan, anders volgt bij de volgende melding een nieuw issue.

### Beurtlabels en de CI-bot (#1692)

`turn: claude-code` start de automatische issue-beurt (`claude-issue-turn.yml`). Zet dat label dus
alleen als je wilt dat de bot het issue oppakt of reviewcommentaar verwerkt. Het kan ook betekenen dat
de bot een Codex-PR read-only moet reviewen. Dan moet de laatste fasecomment op het issue de
reviewaanvraag zijn, met `Fase: review`, `PR: #<nr>`, `Implementer: Codex`, `Reviewer: Claude Code` en
`Aangeboden head-SHA: <volledige SHA>` (#1727, `docs/DEVELOPER-SETUP.md` §9.5). Een interactieve
Claude Code-sessie die zelf aan een issue werkt, zet het niet om te laten zien dat zij aan zet is:
dan werken de bot en de sessie tegelijk aan hetzelfde issue en dezelfde PR. Leg de sessie vast in de
opdrachtcomment op het issue (AGENTS.md, "Leg de opdracht vast bij het issue").

**Een schone Codex-review geeft de beurt aan de implementer.** Geeft de reviewer "geen bevindingen"
op de huidige head-SHA, dan gaat de beurt terug naar de implementer (fase `verwerking`), niet naar de
eigenaar. De implementer controleert de voorwaarden van de zelfmerge-regel en merget zelf naar
`develop` als hij dat mag (AGENTS.md, "Zelfmerge na schone review", #1637). Alleen als een voorwaarde
van die regel niet geldt, volgt fase `eigenaarsbesluit` met `turn: owner`. Was de CI-bot de implementer,
dan merget de eerstvolgende interactieve sessie volgens diezelfde regel, want de bot merget nooit.

**De bot schrijft zijn eindlabel als vergelijk-en-zet.** Hij zet `turn: codex` of `turn: owner` aan
het eind van zijn run alleen als het issue open is, geen `status: awaiting-release` heeft, het
turn-label nog `turn: claude-code` is en geen gekoppelde PR intussen is gemerged of gesloten. Een
issue dat een sessie tijdens de run heeft afgerond, krijgt dus geen verouderd label meer. Is een
gekoppelde PR al gemerged, dan start de bot helemaal niet. De derde uitkomst is **wacht op merge**
(#1702): onder dezelfde voorwaarden haalt hij alleen `turn: claude-code` weg, zet hij géén `turn:`-label
en plaatst hij een comment "Wacht op merge door de implementer". Uitwerking: `docs/DEVELOPER-SETUP.md` §9.5.

### Wat er na de merge met je issue gebeurt

Automatisering houdt precies één `status:`-label per issue bij. Zet er zelf nooit met de hand een
bij — `Closes #<nr>` in de PR-titel of -body is genoeg.

| Moment | Status wordt |
|---|---|
| Issue aangemaakt of heropend | `status: triage` |
| Draft-PR geopend | `status: in-progress` |
| PR *ready for review* | `status: review-needed` |
| Agent rondt Stap 5 af zonder escalatie (AGENTS.md) | `status: pr-aangemaakt` — de PR wacht op de merge, niet op de eigenaar, tenzij er een eigenaarspunt openstaat |
| PR gesloten zonder merge | `status: triage` |
| **PR gemerged naar `develop`** | **`status: awaiting-release`, geen `turn:`-label en één fasecomment `Fase: gemerged` — het issue blijft open** |
| Release-tag gepusht naar `main` | status-labels weg, issue gesloten |

**Waarom een PR als draft beginnen.** Zonder `--draft` zet de automatisering meteen `status:
review-needed`, terwijl CI nog moet bevestigen dat alles groen is. Open de PR dus als draft en haal hem
pas uit draft (`gh pr ready`) als CI groen is en de review is afgerond.

**Een merge naar `develop` sluit je issue dus niet, en dat is opzet.** `develop` is de
integratiebranch; er staat op dat moment nog niets van je wijziging live. Het issue blijft open met
`status: awaiting-release` tot de eerstvolgende release naar `main`, waarna
`close-released-issues.yml` het automatisch sluit. Je bijdrage is niet vergeten — ze wacht op een
releasemoment.

**Fasecomment, lifecycle-status en agentbezetting zijn drie aparte dingen (#1867).** De fasecomment op het issue
legt de overdracht vast (fase, implementer, reviewer, PR, head-SHA, volgende beurt). Het `status:`-label is de
lifecycle van het issue en is van de automatisering. Het `turn:`-label zegt wie nu aan zet is; dat is geen
aanwijzing welke agent op dat moment actief is of welke worktree bezet is. Een van de drie zegt niets over de
andere twee, dus wijzig er nooit één om een andere te "repareren".

**Na een merge naar `develop` staat er een `gemerged`-fase.** `label-awaiting-release.yml` plaatst naast de
status en het opschonen van `turn:` precies één comment `Fase: gemerged` met het PR-nummer, de volledige
merge-SHA (40 tekens) en `Volgende beurt: geen` (zonder een herkend overdrachtsveld negeert de bewaking de comment). De comment draagt een verborgen marker per PR, zodat een herhaald event niets dubbel
plaatst. `gemerged` is een eindfase zonder volgende beurt (`beurt-invariant.yml` leest hem zo); vervolgwerk
begint met een nieuwe overdracht met een nieuwe implementer, sessie en status. Ontbreekt de merge-SHA of is die ongeldig, dan
plaatst de workflow niets en faalt de run zichtbaar (`core.setFailed`).

**Een verouderde status herstel je alleen met `reconcilieer-issue-status.yml` (#1867).** Start die handmatig
(`gh workflow run reconcilieer-issue-status.yml -f issue_nummer=<nr>`) voor één open issue met **precies één**
sterk gekoppelde open PR (`fix(#nr): …` in de titel of `Closes #nr`): een draft-PR geeft `status: in-progress`,
een ready-PR `status: review-needed`. Er verandert niets bij geen of meerdere sterke koppelingen, een gesloten
issue, een PR zonder bewezen herkomst of een beschermde status (`blocked`, `wont-fix`, `waiting-owner`,
`awaiting-release`, `waiting-codex`). Een `turn:`-label wordt nooit aangeraakt en een herhaalde run verandert niets.
Een open-PR-status zet je dus nooit met de hand. Bij meerdere koppelingen los je eerst de koppeling op.

**Na een merge staat er alleen `status: awaiting-release`** (#1669). `label-awaiting-release.yml` zet die
status en verwijdert in dezelfde stap elk `turn:`-label: na de merge is niemand meer aan zet, alleen de
release resteert. Een issue blijft dus nooit onder `status: in-progress`, `status: waiting-owner` of
`turn: owner` staan. Heeft de PR geen sterke `#nr`-verwijzing (titel `fix(#nr): …` of `Closes #nr`), bijvoorbeeld
een Dependabot-batch met een registratie-issue, dan raakt de workflow het issue niet aan: zet de merger dan zelf
`status: awaiting-release` en verwijder het `turn:`-label.

### Zelfmerge door een agent (#1637, #1690)

De harde regel staat in `AGENTS.md` ("Zelfmerge na schone review"); hier staat de toelichting.
Sinds het eigenaarsbesluit van 2026-10-12 merget de implementer een PR zelf naar `develop` zodra hij
alleen nog op de merge wacht: de reviewer gaf "geen bevindingen" op de **huidige** head-SHA, alle
checks zijn groen (inclusief aanwezige `Build (PR)` en Security Gate op die head, zie #1641) en er staat
geen eigenaarspunt open. Een eigenaarspunt is een keuze, een acceptatie, een risico of een bevinding die
niet is verwerkt. Een controle die pas na de release kan (bijvoorbeeld een ingelogde browsercheck in
productie) is nazorg, geen besluit, en houdt de merge dus niet tegen.

**Altijd door de eigenaar gemerged:** merges naar `main` (release en hotfix alleen via `/release`), PR’s met wijzigingen aan Azure-resources of kosten, databaseschema’s of migraties, werkinstructies of skills (`AGENTS.md`, `.agents/skills/`), of automatiserings-/beveiligingscontroles (`.github/workflows/`, `.githooks/` en root `.gitleaks.toml`).
De eindlabelstap handhaaft deze grens bij wachten op een merge.
`scripts/ci/` en overige `.github/`-bestanden zijn op zichzelf niet eigenaar-only.
Auth-/Entra-wijzigingen en issues met `source: owner` volgen dezelfde drie zelfmergevoorwaarden, tenzij de PR ook een genoemd eigenaarspad raakt.

**Fase `eigenaarsbesluit`** (met `turn: owner`) is alleen voor een echt openstaand besluit of een van de
uitzonderingen hierboven. Een PR die alleen op de merge wacht, krijgt die fase niet.

**De CI-bot als implementer.** De automatische issue-beurt (`claude-issue-turn.yml`, zie
`docs/DEVELOPER-SETUP.md` §9.5) merget nooit, en een geplande reviewrun ook niet. Was de bot de
implementer, dan merget de eerstvolgende interactieve sessie de PR na dezelfde controles. Gaf de
reviewer "geen bevindingen" op de head en staat er geen eigenaarspunt of uitzondering open, dan sluit
de bot af met `Volgende beurt: merge door implementer` (#1702). De beurt blijft dan bij de implementer,
maar zonder label: `turn: claude-code` zou de bot opnieuw starten en `turn: owner` zou een wachtende
merge als besluit tonen. De job `eindlabel` haalt `turn: claude-code` weg en plaatst het comment "Wacht
op merge door de implementer". Zo'n issue heeft dus geen `turn:`-label, een open draft-PR en dat comment
als laatste workflowbericht; zoek het met
`gh issue list --state open --search '"Wacht op merge door de implementer" in:comments'`. De job controleert zelf de uitzonderingen die aan paden te zien zijn (base
niet `develop`; `AGENTS.md`/`CLAUDE.md`, `.agents/skills/`, `.claude/skills/`, `Database/`, `Database.Postgres/`,
`scripts/migrations/`, `infrastructure/`, `scripts/azure/`, `.github/workflows/`, `.githooks/`, root `.gitleaks.toml`) en maakt er dan `turn: owner` van; kosten of
een schemawijziging buiten die paden beoordeelt de bot in de prompt en de mergende sessie opnieuw. Fase
`eigenaarsbesluit` + `turn: owner` blijft voor een echt openstaand punt, voor alle bevindingen "niet
overgenomen" zonder codewijziging, voor een derde ronde zonder schone review en voor "CI niet bewezen".

**Parallelle schrijvers en de turn-labels (#1686).** `turn-label-exclusief.yml` houdt het laatst gezette
`turn:`-label en verwijdert de andere (laatste schrijver wint). Spreken de labels en de issue-events elkaar
tegen, of is niet vast te stellen welke toevoeging de laatste was, dan verwijdert de workflow niets (meer) en
faalt de run zichtbaar: zet het juiste `turn:`-label dan handmatig. Een handmatige sessie die een issue verwerkt
dat ook de CI-bot kan oppakken, leest eerst álle `turn:`-labels, vervangt ze in één `gh issue edit` (elk
bestaand `--remove-label` plus het nieuwe `--add-label`) en controleert daarna dat er precies één staat.
Verwijst een reviewteruggave naar een besloten notitie, dan start de poort van `claude-issue-turn.yml` geen
agent en gaat de beurt naar de eigenaar tot die notitie beschikbaar is. Beide workflows draaien op een
`issues`-event vanaf de default branch en zijn dus pas actief na de eerstvolgende release naar `main`.

**Overdracht en turn-label (#1858).** Een overdracht begint altijd met de fasecomment **op het issue**,
ook als de reviewaanvraag zelf op de PR staat. Die comment bevat `Fase`/`Phase`, `Implementer`,
`Reviewer`, `PR`, de volledige head-SHA van 40 tekens en `Volgende beurt`/`Next turn`. Pas daarna zet je
het `turn:`-label (verwijderen en toevoegen in één aanroep). Een `status:`-label zet je nooit met de
hand, behalve de gedocumenteerde Stap 5 uit `AGENTS.md`; `status: waiting-codex` bestaat niet meer.
De workflow `beurt-invariant.yml` vergelijkt elke 15 minuten het label met de nieuwste vertrouwde
overdracht (issue én gekoppelde PR) en plaatst bij een afwijking één signaalcomment: geen of meerdere
`turn:`-labels, een label dat afwijkt van de volgende beurt, een label dat nog staat terwijl de overdracht
geen volgende beurt noemt (merge door de implementer of eindfase), een onjuiste of verouderde head-SHA of een
verouderd statuslabel. Hij beoordeelt elk open issue met een `turn:`-label, een open gekoppelde PR of ten minste één comment, ook als de overdracht lang geleden is. Noemt de nieuwste overdracht een PR die niet meer open is (gemerged of gesloten), dan is een ontbrekend `turn:`-label geen afwijking: dat werk is afgerond; vervolgwerk begint met een nieuwe overdracht. Hij wijzigt zelf geen labels; herstel doe je volgens de volgorde hierboven.
Een schedule draait alleen vanaf de default branch: deze bewaking is dus pas actief na de eerstvolgende
release naar `main`; tot die tijd is de overdrachtsvolgorde hierboven niet automatisch gecontroleerd.

**Letterlijk sjabloon van de fasecomment (#2040).** De bewaking en de poort van `claude-issue-turn.yml`
lezen losse `Veld: waarde`-regels, geen vrije tekst. Een Markdown-kop (`## Fase: review`) of een
samenvattende zin (`PR #2036, head …, reviewer Codex`) wordt niet herkend: dan ontbreken `PR:`,
`Implementer:` en `Aangeboden head-SHA:` voor de parser. Gebruik daarom deze sjablonen letterlijk:
elk veld op een eigen regel, geen kop ervoor, de velden vooraan in de comment, de volledige SHA van
40 tekens (nooit afgekort). Een toelichting mag erna, na een lege regel. Een samenvattende zin vervangt
de velden niet. Gebruik in een waarde geen `;` en geen punt gevolgd door een spatie: de waarde stopt daar.

a. Reviewaanvraag aan Codex:

```text
Fase: review
Ronde: 1
Implementer: Claude Code
Reviewer: Codex
PR: #<nr>
Aangeboden head-SHA: <volledige SHA van 40 tekens>
Volgende beurt: turn: codex
```

b. Reviewaanvraag aan Claude Code (de bot let hierbij op `Implementer: Codex`):

```text
Fase: review
Ronde: 1
Implementer: Codex
Reviewer: Claude Code
PR: #<nr>
Aangeboden head-SHA: <volledige SHA van 40 tekens>
Volgende beurt: turn: claude-code
```

Bij een teruggave en bij de eindtoestand blijven `Implementer` en `Reviewer` precies zoals in de
reviewaanvraag. De teruggave geeft de beurt aan de **implementer**, nooit aan de reviewer. Kies dus het
sjabloon bij de route waarin de aanvraag stond: c1 en d1 horen bij a (Claude Code implementeert, Codex
reviewt), c2 en d2 bij b (Codex implementeert, Claude Code reviewt). Bij bevindingen is `Uitkomst`
bijvoorbeeld `bevindingen, zie PR-comment`.

c1. Teruggave door Codex na aanvraag a (beurt terug naar Claude Code):

```text
Fase: verwerking
Ronde: 1
Implementer: Claude Code
Reviewer: Codex
PR: #<nr>
Beoordeelde SHA: <volledige SHA van 40 tekens>
Uitkomst: geen bevindingen
Volgende beurt: turn: claude-code
```

c2. Teruggave door Claude Code na aanvraag b (beurt terug naar Codex):

```text
Fase: verwerking
Ronde: 1
Implementer: Codex
Reviewer: Claude Code
PR: #<nr>
Beoordeelde SHA: <volledige SHA van 40 tekens>
Uitkomst: geen bevindingen
Volgende beurt: turn: codex
```

d1. Eindtoestand na een schone review in route a (Claude Code merget zelf volgens de zelfmerge-regel;
er hoort dan geen `turn:`-label meer te staan):

```text
Fase: verwerking
Ronde: 1
Implementer: Claude Code
Reviewer: Codex
PR: #<nr>
Beoordeelde SHA: <volledige SHA van 40 tekens>
Uitkomst: geen bevindingen
Volgende beurt: merge door implementer
```

d2. Eindtoestand na een schone review in route b (Codex merget zelf onder dezelfde voorwaarden, geen
`turn:`-label):

```text
Fase: verwerking
Ronde: 1
Implementer: Codex
Reviewer: Claude Code
PR: #<nr>
Beoordeelde SHA: <volledige SHA van 40 tekens>
Uitkomst: geen bevindingen
Volgende beurt: merge door implementer
```

Een interactieve implementer zet tijdens de implementatie geen `turn:`-label op zijn eigen issue: met
`turn: claude-code`, `source: claude-code` en nog zonder open PR start de CI-bot een verse implementatie
(zie "Beurtlabels en de CI-bot (#1692)"). De beurt wisselt pas met de reviewaanvraag.

### CLI-review (#2086)

Een reviewronde mag lopen via de CLI van de reviewer. De implementer start de reviewer dan zelf,
headless en read-only. Dat geldt in beide richtingen (Claude Code start Codex, Codex start Claude
Code) en voor elk ander harnas met een headless modus waarin de reviewer alleen kan lezen. Het is de
uitvoering van één bewuste reviewaanvraag, geen extra of automatische dispatch. Alle andere
reviewregels uit `AGENTS.md` blijven gelden.

1. **Eerst de aanvraag.** Plaats de reviewaanvraag (sjabloon a of b) op het issue en de PR en bevries
   de head. Zet het `turn:`-label van de reviewer alleen als dat label geen bot start. `turn: claude-code`
   start `claude-issue-turn.yml`, dus een CLI-review door Claude Code krijgt dat label niet. Schrijf in de
   toelichting `Route: CLI`. `beurt-invariant.yml` kan tijdens de run één signaalcomment plaatsen; dat
   is verwacht.
2. **Read-only starten.** Het harnas moet schrijven technisch onmogelijk maken: met een read-only
   sandbox, of door de reviewer alleen leestools te geven, zonder shell, schrijftools, MCP-servers of
   instellingenbestanden. Een toolallowlist met shellopdrachten is niet genoeg: ook leesopdrachten als
   `git diff` kunnen schrijven (`--output`). Het prompt bevat geen geheimen. Geef mee: de letterlijke
   aanvraag, de opdracht om `AGENTS.md` en het teruggavesjabloon (c1 of c2) te volgen, de basis- en
   head-SHA en regel 4a. Heeft de reviewer geen shell, zet dan ook de volledige diff
   (`git diff <basis> <head>`) in het prompt. Vraag om twee delen: de teruggave volgens het sjabloon en
   de PR-comment met de bevindingen.
3. **Letterlijk plaatsen.** De implementer plaatst de teruggave op het issue en de PR-comment op de PR,
   ongewijzigd en met herkomst, bijvoorbeeld "Codex-review ronde 1 (via de Codex-CLI, read-only)".
   Niets weglaten of herschrijven. Bevat de uitvoer onveilige inhoud (regel 4a), publiceer dan niets en
   meld het alleen aan de eigenaar.
4. **Daarna de beurt.** Haal het `turn:`-label van de reviewer weg. Zet geen eigen `turn:`-label als dat
   een bot start. Bij een schone review volgt sjabloon d1 of d2 en de zelfmerge-regel. Bij bevindingen
   verantwoord je elke bevinding. Een herreview is een nieuwe aanvraag op een nieuwe SHA.
5. **Mislukt de run**, dan is er geen review. Bij een toegangsfout (inlogfout, geen toegang tot het
   model of de repository) geldt `AGENTS.md`, *Review en `turn:`*, punt 3: meld het alleen aan de
   eigenaar, publiceer niets en wijzig geen labels. Bij een andere fout (time-out, afgebroken run,
   onbruikbare uitvoer) meld je op de PR dat de CLI-run geen review opleverde. Dan start je hoogstens
   één nieuwe run op dezelfde SHA, of je valt terug op de gewone route. Eén geslaagde run per SHA is één
   ronde; de rondelimiet blijft gelden.

Voorbeelden (prompt in `<prompt>`, uitvoer naar `<uitvoer>`, beide buiten de checkout):

```bash
# Claude Code (of een ander harnas) start Codex:
codex exec -s read-only --ephemeral --color never -C <worktree> -o <uitvoer> - < <prompt>
# Codex (of een ander harnas) start Claude Code:
claude -p --restricted --strict-mcp-config --tools "Read,Grep,Glob" \
  --permission-mode dontAsk --no-session-persistence < <prompt> > <uitvoer>
```

`codex exec -s read-only` draait in een sandbox zonder schrijfrechten en zonder netwerk. Bij `claude
-p` geeft `--tools "Read,Grep,Glob"` alleen leestools (geen shell en geen schrijftools). `--restricted`
negeert de instellingenbestanden van gebruiker en project, waarin hooks of extra tools kunnen staan, en
`--strict-mcp-config` laat geen MCP-servers toe. Deze Claude-reviewer heeft geen shell, dus de diff
gaat in het prompt. Kies het model met `-m`/`--model` als de standaardinstelling headless niet
beschikbaar is (`codex debug models` toont de keuze). Controleer na de run ook dat werkboom en head
ongewijzigd zijn (`git status --short`). Dat is een extra controle: het read-only zijn zelf komt uit de
technische beperking.

Onbewaakt: dat de run read-only was, dat de uitvoer letterlijk is geplaatst en dat er per SHA maar één
ronde is gedraaid. Dat controleert alleen de implementer, de reviewer van een volgende ronde of de
eigenaar.

### Parallelle agentorkestratie (#1860)

De bestaande review- en mergevoorwaarden in `AGENTS.md` blijven leidend. Het nieuwe protocol v1
staat standaard in SHADOW: het registreert sessies, bevindingen en integratiebewijs, maar vervangt
geen exacte-head-review of CI-gate en geeft geen bevoegdheden. Een issuecomment/claim of `turn:`-label
is nooit een lock. De volledige staatsovergangen, verplichte join van verificaties, quota, herstel en
toekomstige activeringsvoorwaarden staan in [SAMENWERKING-AGENTS.md](docs/SAMENWERKING-AGENTS.md).

In shadow is er geen exclusieve technische lane of lock voor alle `develop`-schrijvers. Doe geen
parallelle develop-integraties op grond van een registratie. Een latere actieve fase vereist dat
iedere lokale, CI-, bot- en eigenaarsschrijver dezelfde lane kan gebruiken of aantoonbaar is gestopt.

Controleer bij elk orkestratiepunt de live agentbezetting en geef alleen veilige, vooraf toegewezen
scopes uit. Reken de orkestrator mee in de runtimelimiet. Verifieer acceptatie voordat je een slot als
actief meldt; annuleer geen verplichte verificatie om een review af te ronden.

Controleer vóór toewijzing de issue-eigenaar, reviewer, fase, beurt, worktree-eigenaar, afhankelijkheden
en grenzen tussen bestanden, API-contracten, schema's en gedeelde logica. Laat schrijvers niet overlappen
en neem geen werk over dat bij de eigenaar ligt of tijdens review bevroren is. Herhaal de scope- en
eigenaarschapscontrole bij uitbreiding en vóór commit of PR.

Een tekstverschil of aparte bestandslijst bewijst geen functionele isolatie; controleer ook gedeelde
aanroepers, contracten en gegevensstromen.

Is er geen veilige codetaak, doe alleen geautoriseerde status-/CI-controle of exacte-SHA-review. Per
reviewaanvraag is er één benoemde reviewer-sessie. Bewaar alle bevindingen, ook onverwachte; een
schone review wist geen eerdere finding. Na ronde drie gaat dispositie eerst naar implementer en dan
naar de eigenaar. Een base-update vraagt een apart integratieattest; dat attest vervangt geen nieuwe
inhoudelijke review bij gewijzigde/onzekere bijdrage. Rapporteer taak, sessie en bewijs.

### Security Gate

De Security Gate job in CI is **leidend**. Zolang deze rood is, wordt een PR niet gemerged — ook niet als andere checks groen zijn. De gate controleert:

- Wachtwoorden en tokens (gitleaks)
- Persoonsgegevens (PII-scan)
- Dependency vulnerabilities (Trivy)
- Statische analyse van de eigen code (CodeQL; faalt bij security-severity high/critical, #1470)

Dependabot houdt NuGet-pakketten en GitHub Actions wekelijks bij (PR's naar `develop`; QuestPDF altijd als eigen PR vanwege de licentie). Een release naar productie loopt uitsluitend via de eigenaarsskill `/release`, die begint met een verplichte securitypoort (`/security-review` op de releasediff plus nul open high/critical-alerts).

De gate draait op elke push én op elke pull request naar `main` of `develop` — ook op een PR vanuit
een fork. Een fork-PR krijgt van GitHub een read-only token zonder secrets; de scan is daar bewust
op ingericht en draait dus volledig (zie SECURITY.md, "Laag 2 — GitHub Actions").

---

## Afronding aan de eigenaar

De harde regel staat in `AGENTS.md` ("Afronding en overdracht aan de eigenaar", #1728); hier staat de
uitwerking. Rondt een agent een taak af, draagt hij werk over of sluit hij een sessie, dan krijgt de
eigenaar geen opsomming van feiten, status of opmerkingen, maar een **beslissurvey**: alleen wat de
eigenaar moet beslissen, zo gesteld dat hij in een paar minuten kan kiezen.

**Per besluit één vraag**, met:

- **Wat er beslist moet worden**, in gewone Nederlandse taal: geen jargon, commit-SHA's of
  labelnamen als het besluit ze niet nodig heeft. Eén onderwerp per vraag.
- **Context** in een of twee zinnen: alleen wat nodig is om te kunnen kiezen.
- **Drie tot vijf opties**, elk met voor en tegen. "Niets doen" of "later beslissen" is een optie als
  dat echt kan.
- **Een aanbeveling** van de agent, met de reden in één zin.

**Wat er wél in hoort:** keuzes, acceptaties van een risico of beperking, merge- of releasemomenten die
bij de eigenaar liggen, en bevindingen die niet zijn overgenomen en dus een oordeel vragen.

**Wat er niet in hoort:** feiten waar niets over te beslissen valt (welke checks groen zijn, welke
bestanden zijn gewijzigd, wat er is getest). Die staan in de PR of het issue. Is een feit toch nodig
voor een besluit, dan staat het als context bij die vraag. Is er niets te beslissen, dan is er geen
survey en volstaat de ene regel in de chat.

**Formaat.**

- Eén lokaal, self-contained HTML-bestand: geen externe scripts, stylesheets of lettertypen, zodat het
  zonder netwerk opent.
- Leesbaar in light én dark mode (`prefers-color-scheme`).
- Per besluit een keuzelijst met de opties; de aanbevolen optie is zichtbaar gemarkeerd.
- Een knop die de keuzes als compacte antwoordlijst kopieert (bijvoorbeeld `1A, 2C, 3B`), zodat de
  eigenaar die in één regel terug kan plakken.
- Keuzes mogen in `localStorage` bewaard worden, maar elke lees- en schrijfactie staat in een
  `try/catch`; de pagina werkt ook als opslag geblokkeerd is.
- Geen clubwaarden, persoonsgegevens, geheimen of andere waarden die AGENTS.md regel 4a uit GitHub weert.
- Opgeslagen **buiten de repository**, bijvoorbeeld in de privé onderzoeksmap van de eigenaar. Een
  survey wordt nooit gecommit en hoort niet in een issue of PR.

**Eindrapporten van skills.** De eindrapporten van `/autonoom`, `/sluitsessie` en `/release` blijven
bestaan als controlebewijs, maar staan niet in de chat. De agent plaatst het volledige eindrapport
(statustabellen, eindstatus, blokkades en niet-uitgevoerde controles, aanbevolen volgende actie en bij
`/sluitsessie` het afsluitbanner) als **één comment op het issue of de PR van de sessie**; bij
`/release` op het release-issue. Behandelde de run meerdere issues, dan staat het rapport bij het
eerste en verwijzen de andere ernaar. Heeft de sessie geen issue of PR (bijvoorbeeld een read-only
sessie), dan staat het rapport in de sessie-overdracht in memory. De comment is publiek: regel 4a uit
`AGENTS.md` geldt volledig. Details van een nog niet verholpen securitybevinding (zoals een HIGH uit
`/release`, R1-c) horen niet in de comment en niet in de survey; die meldt de agent de eigenaar in het
gesprek (de enige uitzondering op de ene regel hieronder), en het besluit erover loopt via de survey
zonder die details.

**In de chat** staat daarna één regel: de eindstatus in een paar woorden, de PR-URL en het issue als die
er zijn, de link naar de eindrapport-comment en, als er een besluit openstaat, het pad naar het
surveybestand. Het antwoord van de eigenaar (bijvoorbeeld `1A, 2C`) is het besluit; de agent legt het
vast op de plek waar het hoort (issue, PR-comment of memory) zonder de survey zelf te publiceren.

Deze regel is onbewaakt: geen guard controleert of een afronding een survey is, wat erin staat en
of het eindrapport als comment is geplaatst. Ze staat als `handmatig` in het register van
`docs/ARCHITECTUUR-CODEKWALITEIT.md` (onbewaakte onderwerpen), met de handmatige controle per afronding.

---

## Security

- **Nooit** secrets, API-keys, passwords of persoonsgegevens in code of commits
- Zie [SECURITY.md](SECURITY.md) voor het volledige security-protocol
- Git hooks activeren vóór eerste commit: `git config core.hooksPath .githooks`
- Security-issues melden via een **private** GitHub Security Advisory (niet als publiek issue)

---

## Lokale ontwikkelomgeving

Zie [docs/DEVELOPER-SETUP.md](docs/DEVELOPER-SETUP.md) voor de volledige lokale setup. Samenvatting:

**Vereisten:**
- .NET 10.0 SDK (alle projecten — net10.0)
- Azure Functions Core Tools v4
- Docker, voor de lokale database
- Azurite (Azure Storage Emulator)

Er zijn twee databasetiers. **Postgres is de standaard en de tier die in productie draait**; SQL
Server is een gelijkwaardige, volledig ondersteunde tweede tier die een fork bewust kan kiezen.
Werk je niet specifiek aan de SQL Server-tier, blijf dan op de standaard.

**Starten (Postgres — de standaard):**
```powershell
# Database starten. 'docker compose up -d' start Postgres; SQL Server staat achter een profile:
#   docker compose --profile sqlserver up -d sqlserver
docker compose up -d

# Configuratie aanmaken en POSTGRES_CONNECTION_STRING invullen
cp FunctionApp.Postgres/local.settings.template.json FunctionApp.Postgres/local.settings.json

# Alles starten (Azurite + FunctionApp :7094 + BlazorAdmin :5242)
.\scripts\dev\Start-Debug.ps1            # -Tier SqlServer voor de tweede tier

# Verifiëren (Start-Debug wacht zelf tot de services klaar zijn)
.\scripts\dev\Test-App.ps1
# → verwacht: alle checks groen (exit 0)
```

Werk je aan de SQL Server-tier, dan is het bijbehorende sjabloon
`FunctionApp/local.settings.template.json` met de sleutel `SqlConnectionString`. Gebruik daar altijd
een SQL-login tegen de Docker-container, nooit `Integrated Security`.

**Poorten:**
| Service | Poort |
|---|---|
| Azure Functions | http://localhost:7094 |
| Blazor Admin GUI | http://localhost:5242 |
| Azurite (Blob) | 10000 |

**Tip:** Voor lokaal testen heb je **geen** Azure-abonnement nodig. De FunctionApp werkt volledig lokaal met Postgres (Docker) + Azurite. De Blazor Admin GUI werkt lokaal zonder authenticatie (AlwaysAuthenticated mock).
