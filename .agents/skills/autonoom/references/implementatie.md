# Fase 2 per issue

**Stap A — Implementeer**
- Controleer taakclaim, scope-overlap en eigen branch/worktree volgens S0 vóór wijzigingen.
- Lees het volledige issue: `gh issue view <nr>`
- Implementeer alle betrokken lagen tegelijk: DB → API → Blazor GUI (nooit één laag alleen)
- Controleer: ClubCode discriminator, UTC in DB, GUI synchroon met code, geen club-specifieke strings

**Stap B — Verificatielus (max 3 iteraties)**
```
a. dotnet build FunctionApp.Postgres/FunctionApp.Postgres.csproj -c Debug
   → fouten? Fix, terug naar a.
   Dit is de tier die in productie draait (#1060). Raak je ook de SQL Server-tier aan, bouw
   dan óók: dotnet build FunctionApp/fa-dev-sportlink-01.csproj -c Debug

b. ALLEEN als de BlazorAdmin dev server niet draait: dotnet build BlazorAdmin/BlazorAdmin.csproj
   → fouten? Fix, terug naar a.
   ⚠️ NOOIT terwijl `/startdebug` (dotnet watch op :5242) al draait of vlak nadat die gestart is —
   een tweede compilatiepas geeft een tweede set content-hash fingerprints naast de draaiende
   server → 404 op framework-JS → "An unhandled error has occurred. Reload". Draait de server
   al (controleer met `Test-PortListening` uit `scripts/dev/DevServices.psm1`)? Sla deze
   stap over — stap a dekt de compileerbaarheid van de FunctionApp-lagen al.

c. ./scripts/dev/Test-App.ps1
   → exit 1? Fix, terug naar a.
```

Alleen met exclusieve runtime-reservering: als FunctionApp C# gewijzigd is → stop eigen FunctionApp en herstart (geen hot reload op de
isolated worker):
```powershell
./scripts/dev/Stop-Debug.ps1
./scripts/dev/Start-Debug.ps1      # pollt zelf /api/health en faalt met exit 1 als de host niet opkomt
```

**Stap C — Documentatie bijwerken (verplicht vóór commit)**

Loop onderstaande twee categorieën na. Lees elk relevant bestand, vergelijk met de gemaakte wijziging, en update wat niet meer klopt. Verouderde informatie is erger dan geen informatie.

**Categorie 1 — Technische documentatie** (voor ontwikkelaars en agents):

| Bestand | Bijwerken bij |
|---|---|
| `AGENTS.md` | Architectuurregel, buildproces, conventie of deployment-constraint gewijzigd |
| `FunctionApp/AGENTS.md` | Endpoint, datamodel, API-veld of FunctionApp-configuratie gewijzigd |
| `docs/API.md` | Endpoint toegevoegd, gewijzigd of verwijderd |
| `docs/api-standaarden/openapi.yaml` | Idem — sync met API.md |
| `docs/ARCHITECTUUR-PLANNER.md` | Planner-logica, pipeline of kanaalstrategie gewijzigd |
| `docs/ENTRA-AUTH-BEHEER.md` | Auth-configuratie, Easy Auth, Entra of rollen gewijzigd |
| `docs/VERIFICATIE-SCRIPTS.md` | Testscript, schema-controle of endpoint-verificatie gewijzigd |
| `docs/MONITORING.md` | Alerting, KQL-queries of escalatiematrix gewijzigd |
| `docs/EMAIL-VERWERKING.md` | Email-pipeline, kanalen of AI-verwerking gewijzigd |
| `docs/VERSIONING.md` | Release-proces of semver-afspraken gewijzigd |
| `SECURITY.md` | Security-beleid, AVG-regels of secrets-protocol gewijzigd |

**Categorie 2 — Gebruikers-handleidingen** (voor beheerders die de Admin GUI gebruiken):

| Bestand | Bijwerken bij |
|---|---|
| `docs/BEHEERDER-HANDLEIDING.md` | **Altijd** als er een scherm, instelling, knop, workflow of tekst in de GUI gewijzigd is |
| `docs/DEVELOPER-SETUP.md` | Lokale setup of configuratiestappen gewijzigd |
| `README.md` | Publieke beschrijving, architectuuroverzicht of quick-start gewijzigd |

**CHANGELOG.md — altijd bijwerken:**
Voeg een entry toe onder `## [Unreleased]` in de juiste sectie (`### Added`, `### Fixed`, `### Changed`, `### Security`). Schrijf voor de gebruiker, niet de developer: "Beheerders kunnen nu X" in plaats van "Methode Y aangepast".

**Stap D — Commit + PR**
```powershell
git add <specifieke bestanden>   # NOOIT git add -A of git add .
git commit -m "fix(#<nr>): ..."   # of feat(#<nr>): voor features

git push -u origin <branch-naam>
gh pr create --draft --base develop --title "..." --body-file <pr-body>
# Alleen urgente productiefix vanuit origin/main: --base main. Volg daarna de backportregel.
```

**Stap E — CI bewaken**
```powershell
gh pr checks <pr-nr> --watch
```

**Als CI rood (Security Gate ❌ of buildfouten na 3 fixpogingen):**
Stop, behoud eigen branch/worktree en maak de PR niet ready. Rapporteer fout, checks,
werkstatus en open beslissing aan de eigenaar. Geen `checkout main`, branchverwijdering,
remote-delete of terugdraaien van andermans werk. Een rode Security Gate blokkeert merge.

**Stap F — Controle vóór een release of hotfix naar `main`**

Elke merge naar `main` activeert de productiedeploy. Een feature volgt de zelfmergeregel naar `develop`.
Deze checklist is verplicht vóór iedere merge naar `main` binnen de door de eigenaar gestarte `/release` (fase 3.5).
Laat de andere agent een hotfix op de actuele head-SHA reviewen en verwerk de bevindingen. De release zelf volgt de one-shotprocedure.

```
□ CI volledig groen op de actuele head: alle Actions-checks gecontroleerd, inclusief geslaagde Security Gate en CodeQL.
  Alleen een aantoonbaar niet-toepasselijke job mag `skipped` zijn.
□ Geen hardcoded club-identifiers: scan op resourcenamen, tenant/client IDs,
  Azure URLs, SWA-URLs, domeinnamen
    → gh pr diff <nr> | grep -iE "(func-|swa-|\.azurewebsites\.|\.database\.windows\.|[0-9a-f]{8}-[0-9a-f]{4})"
    → Resultaat leeg? ✅ | Iets gevonden? ❌ fix eerst
□ Geen persoonsgegevens in gewijzigde code/docs/comments (namen, e-mailadressen)
□ CHANGELOG bevat de entry voor dit issue onder [Unreleased], na de versieafsluiting in R4 onder het juiste releaseversienummer.
□ Geen nieuwe betaalde Azure-resources toegevoegd (kosten check)
□ API-responses bevatten geen velden die e-mail/telefoon/naam lekken naar de client
  (controleer gewijzigde Function-bestanden — zoek op: EmailAdres, Telefoonnummer,
   naam-velden in SQL-queries die als JSON teruggaan)
```

Eén rood, openstaand of onbewezen punt blokkeert de merge naar `main`. Een overgeslagen Security Gate blokkeert ook.
Bij een rode Security Gate of AVG-schending stop je en meld je het. Herstel een gewone buildfout op de
eigen branch en controleer de nieuwe push, of behoud de draft-PR voor het eigenaarsbesluit.
Na een groene checklist voert alleen de geautoriseerde `/release` de procedure voor de merge naar
`main` uit. Gebruik bij R6 de exacte runselectie en jobcontrole uit fase 0d van `/autonoom`. Verifieer in de
live Admin GUI ook de pagina met gegevens na login. Ontbrekend bewijs blokkeert de tag en de succesmelding.

> **Nooit hier zelf `gh issue close` aanroepen (#1295).** Dat sluiten hoort bij een version-tag op
> `main` en gebeurt automatisch via `close-released-issues.yml` — die workflow verwijdert ook de
> status-labels, wat een handmatige `gh issue close` niet doet en dan een `status:
> awaiting-release`-label op een gesloten issue achterlaat. Rapporteer dit issue pas als gesloten
> zodra die workflow na een release-tag daadwerkelijk groen is gedraaid
> (`gh run list --workflow close-released-issues.yml --limit 1 --json conclusion`) — conform de
> hotfix-uitzondering in AGENTS.md, "Ontwikkelcyclus" (alinea "Labels") en docs/VERSIONING.md §6b. Is er nog geen release-tag
> gepland? Dan blijft het issue open met `status: awaiting-release` totdat die er komt.

### Één branch per batch of per issue?

- Meerdere kleine gerelateerde issues (zelfde laag, zelfde pagina): één branch, één PR
- Grote feature of architectuurwijziging: eigen branch
- Branch en worktree volgens S0: Codex `codex/<nr>-<slug>`, Claude Code `feature/#<nr>-<slug>`; één implementer per batch.
