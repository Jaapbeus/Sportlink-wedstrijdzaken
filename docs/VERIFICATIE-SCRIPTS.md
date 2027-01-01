# Verificatie & zelfherstellende tests

> **Waarvoor dit document?** Naslagwerk over de verificatiescripts zelf: wat elk script meet, het
> volledige parametercontract en de exitcodes. Dit is de bron voor scriptvlaggen — de andere
> documenten verwijzen hierheen. Eerste opzet staat in [DEVELOPER-SETUP.md](DEVELOPER-SETUP.md),
> dagelijks werk in [LOKAAL-DEBUGGEN.md](LOKAAL-DEBUGGEN.md).

Geldt voor **Windows** en **macOS (Apple Silicon)** (#800) — beide scripts en `DevServices.psm1`
zijn cross-platform; waar een commando toch platform-specifiek is staat de macOS-variant
ernaast.

## Test-App.ps1

`scripts/dev/Test-App.ps1` is het centrale verificatie- en herstelscript.
Het controleert schema, build en runtime in één doorloop.

**sqlcmd-authenticatie, cross-platform afgeleid (#800):** het script hardcodeerde vroeger `-E`
(Windows Integrated Authentication) — dat werkte toevallig omdat de lokale database vroeger een
Windows SQL Server-service was. Sinds de lokale database uitsluitend nog de Docker-container uit
`docker-compose.yml` is (identiek op Windows en macOS, zie DEVELOPER-SETUP.md sectie 4.4 — die
service start met `docker compose --profile sqlserver up -d sqlserver`), gebruikt
iedereen een SQL-login, en leidt het script de authenticatie af uit `SqlConnectionString` in
`local.settings.json` in plaats van `-E` te hardcoden:
- Staat er `User Id=`/`Password=` in (de standaardsituatie)? → `-U <user>` plus het wachtwoord via
  de omgevingsvariabele `SQLCMDPASSWORD` (nooit via `-P`: argumenten zijn op beide platforms
  zichtbaar in de procesenlijst, een omgevingsvariabele van het kindproces niet).
- Staat er `TrustServerCertificate=True` in (zoals tegen de lokale container altijd het geval is)?
  → `-C` wordt toegevoegd (nodig vanwege het self-signed certificaat van de container).
- Staat er toch nog `Integrated Security=True`/`Trusted_Connection=True` in — een restant van een
  oude, niet meer ondersteunde lokale SQL Server-installatie? Dan werkt dat alléén nog op Windows
  (`-E`); op macOS/Linux **stopt het script direct** met een duidelijke foutmelding. Dit is geen
  aanbevolen configuratie, alleen defensief afgevangen.

Ook de server/database-parsing accepteert nu zowel `Data Source=`/`Initial Catalog=` als
`Server=`/`Database=` (dat laatste gebruikt `local.settings.template.json`).

### Gebruik

```powershell
# Alleen checken (geen wijzigingen) — tier Postgres is de standaard
.\scripts\dev\Test-App.ps1

# De andere tier
.\scripts\dev\Test-App.ps1 -Tier SqlServer

# Automatisch herstellen waar mogelijk
.\scripts\dev\Test-App.ps1 -Fix

# Alles tonen, ook successen
.\scripts\dev\Test-App.ps1 -Verbose
.\scripts\dev\Test-App.ps1 -Fix -Verbose

# Geïsoleerde runtime/database en exact gebouwde checkout
.\scripts\dev\Test-App.ps1 -RootPath /pad/naar/checkout -PostgresContainerName mijn-test-db `
  -FunctionBaseUrl http://127.0.0.1:17094 -BlazorBaseUrl http://127.0.0.1:15242 `
  -SkipBuild -Offline
```

`-RootPath` kiest de checkout waarvan projectbestanden, tierinstellingen en schema worden
gecontroleerd; het script en de helpers zelf blijven uit de map van `Test-App.ps1` komen.
`-PostgresContainerName`, `-FunctionBaseUrl` en `-BlazorBaseUrl` overschrijven alleen de
compatibiliteitsdefaults (`sportlink-postgres`, `http://localhost:7094` en
`http://localhost:5242`). De API- en Blazor-poortcontrole volgt de opgegeven base-URL.

`-SkipBuild` slaat de twee builds expliciet over en telt die als `SKIPPED`; gebruik dit alleen
wanneer de exacte `-RootPath`-HEAD al gebouwd is en een actieve Blazor-server geen tweede build
toelaat. Zonder deze vlag blijft de build verplicht en een ontbrekende `dotnet`-CLI is een fout.

`-Offline` slaat alleen de externe GitHub-feedback-smoke over. De controle gebruikt geen GitHub-
credentials en maakt geen testissue aan; de samenvatting telt deze controle als `SKIPPED`. Zonder `-Offline` blijft de
echte GitHub-smoke afhankelijk van de bestaande `GitHubPat`, `GitHubOwner` en `GitHubRepo`-instellingen.
Unit-tests voor de offline en fake-GitHub-paden (ook aangesloten op de bestaande Build-job):

```powershell
pwsh -NoProfile -File scripts/dev/Test-AppSupport.Tests.ps1
```

De fake tests controleren ook ongeldige URL's, mislukte ledgerqueries en dat Postgres-
wachtwoorden uitsluitend via de omgeving van het kindproces worden doorgegeven. Docker krijgt
alleen de variabelenaam in zijn argumenten; de test gebruikt uitsluitend een synthetische waarde.

**`-Tier` bepaalt álles wat tier-specifiek is** (#1060): welk functieproject gebouwd wordt, welk
`local.settings.json` gelezen wordt, en welke schemacontrole draait. De vertaling tier → projectpad
komt uit `scripts/ci/database-tiers.json` — hetzelfde bestand dat de CI gebruikt, zodat er één
vertaalpunt blijft (#816/#865). Standaard `Postgres`: de tier die in productie draait.

### Wat wordt gecontroleerd

De sectienamen hieronder zijn de koppen die het script zelf afdrukt (`=== <naam> ===`), in de
volgorde waarin ze draaien.

| # | Sectie | Controle | -Fix |
|---|--------|----------|------|
| 1 | Git hooks | `core.hooksPath` en `.githooks/sensitive-patterns.txt` aanwezig | nee |
| 2 | Database verbinding | `local.settings.json` van de gekozen tier aanwezig en geldig | nee |
| 3 | Schema validatie (SqlServer) | Alle 11 tabellen én hun kolommen | ja — ALTER TABLE / CREATE TABLE |
| 3 | Schema validatie (Postgres) | `Database.Postgres/migrations/*.sql` vs. `schema_migrations` + kerntabellen aanwezig | ja — openstaande migraties toepassen |
| 4 | Build verificatie | `dotnet build` van het tier-project + BlazorAdmin | nee |
| 5 | API smoke tests | 13 endpoints op `FunctionBaseUrl` (standaard `:7094`) | nee (2xx verwacht) |
| 6 | Feedback widget | GitHub-integratie of expliciete `-Offline`-skip | nee |
| 7 | Blazor pagina checks | 8 routes op `BlazorBaseUrl` (standaard `:5242`) | nee (geen Blazor-foutindicatoren) |
| 8 | SWA emulator checks | `/.auth/login/aad` op `:4280` | nee |

Een niet-draaiende API-, Blazor- of SWA-service wordt zichtbaar als `SKIPPED` geteld, niet als
geslaagd. Ook `-Offline`, `-SkipBuild` en het overslaan van de Blazor-build wegens een actieve
dev-server staan in die teller. Als er fouten zijn, is de exitcode 1; zonder fouten maar met
overgeslagen controles meldt het script een onvolledige run in plaats van "Alles in orde". Een
volledige run vereist nul skips.

### Bewake tabellen

Elf tabellen, conform `$expectedColumns` in `scripts/dev/Test-App.ps1`:

```
dbo.AppSettings              — ClubName, ClubCode, Accommodatie, GPS, ...
dbo.SportlinkExtensieRollen  — RolNaam, LaatstGekoppeldDoor, LaatstGekoppeldOp, SportlinkAccountNaam, ClubCode
dbo.TeamVoorkeurTijden       — Id, TeamNaam, DagVanWeek, VoorkeurTijd, ...
dbo.VeldBeschikbaarheid      — Id, VeldNummer, DagVanWeek, BeschikbaarVanaf, ...
dbo.VeldPeriode              — Id, Naam, DatumVan, DatumTot, Actief, ClubCode
dbo.UitgeslotenEmailAdressen — Id, EmailAdres, Omschrijving, Actief, ClubCode, mta_inserted
dbo.EmailTemplateInstellingen— Id, TemplateKey, Onderwerp, BodyTemplate, ...
dbo.AppSettingsAudit         — Id, GewijzigdDoor, Veld, OudeWaarde, ...
dbo.TeamRegels               — Id, TeamNaam, RegelType, ...
dbo.Velden                   — VeldNummer, VeldNaam, VeldType, HeeftKunstlicht, Actief, ClubCode
dbo.VeldTraining             — Id, VeldNummer, DagVanWeek, VanTijd, TotTijd, Omschrijving, Actief, ClubCode
```

### Verplicht workflow

1. Wijziging in code, API-contract of database-schema?  
   → `.\scripts\dev\Test-App.ps1 -Fix` uitvoeren
2. Alle checks groen (exit 0)?  
   → Pas dan committen
3. Voor volledige coverage (inclusief API + Blazor smoke tests):  
   → Eerst `.\scripts\dev\Start-Debug.ps1` (dit wacht zelf tot de services klaar zijn),
   daarna `.\scripts\dev\Test-App.ps1`

### Verificatielus vóór overdracht

Voer de volgende controles in deze volgorde uit. Reserveer de gedeelde runtime vóór gebruik of werk in een volledig geïsoleerde runtime.

1. Bouw `FunctionApp.Postgres/FunctionApp.Postgres.csproj -c Debug`. Bouw ook `FunctionApp/fa-dev-sportlink-01.csproj` als de SQL Server-tier geraakt is (`dotnet build`).
2. **BlazorAdmin bouwen.** Gebruik `dotnet build BlazorAdmin/BlazorAdmin.csproj` uitsluitend voor buildfouten vóór het starten van de dev-server. Stop, clean en herstart daarna. Bouw nooit tijdens een draaiende dev-server of erna.
3. Draai `scripts/dev/Test-App.ps1 -Fix`, `Stop-Debug.ps1 -Clean` en `Start-Debug.ps1`; gebruik nooit `Stop-Process -Name dotnet`. Verifieer `/api/health` (200 en versie) en draai `Test-App.ps1` met live services.
4. Verifieer dat `dotnet publish BlazorAdmin/BlazorAdmin.csproj -c Release` geen import-map of inline `<script>` bevat (ARCHITECTUUR §8.2.3 rij 12).
5. Test in een echte browser de versie in de header en laden van `/instellingen`, zonder foutbanner “An unhandled error has occurred”. Sluit af met `Stop-Debug.ps1`.

### Exit codes

- `0` — geen fouten; controleer de samenvatting op `SKIPPED` voordat je volledigheid claimt
- `1` — fouten gevonden (of niet automatisch te herstellen)

### Schema-drift detectie (#684)

De verwachte kolommen per tabel staan in `$expectedColumns` in `Test-App.ps1`, maar de **bron
van waarheid** is `Database/dbo/Tables/<Tabel>.sql`. Het script parseert die bestanden en
faalt wanneer een schema-bestand een kolom declareert die niet in `$expectedColumns` staat.

Waarom dit nodig was: zonder deze check meldde `Test-App.ps1` groen terwijl acht kolommen
(`ClubCode` op `Velden`, plus `UseRealtimeApi`, `SyncEnabled` en de vijf `Theme*`-kolommen op
`AppSettings`) al lang in het schema stonden maar nooit werden gecontroleerd.

De `-Fix`-paden lezen de kolomdefinitie nu óók uit het schema-bestand in plaats van uit een
eigen lijst met typen. Daardoor kan `-Fix` niet meer afwijken van het schema — dat ging eerder
mis met `DEFAULT GETDATE()` waar het schema `GETUTCDATE()` voorschrijft.

`-Fix` weigert een kolom toe te voegen die `IDENTITY`/`PRIMARY KEY` is, of `NOT NULL` zonder
`DEFAULT`: dat kan niet veilig via `ALTER TABLE ADD` op een tabel met bestaande rijen.
Publiceer in dat geval het DB-project.

### CI-guards op het PostDeployment-script (#595, #734, #739)

De deploy publiceert **geen dacpac**: alleen `Database/Script.PostDeployment1.sql` draait tegen de
database. Alles wat het DB-project definieert maar niet in dat script staat, ontbreekt dus op een
verse clubinstallatie. Drie guards in [.github/workflows/build.yml](../.github/workflows/build.yml)
houden dat tegen, en één in [.github/workflows/deploy.yml](../.github/workflows/deploy.yml):

| Guard | Wat het controleert | Waarom |
|---|---|---|
| **Schema-drift check** — tabellen | Elke tabel uit het DB-project heeft een echte `CREATE TABLE` in het PostDeployment-script | De check accepteerde eerder élke vermelding, ook een `INSERT`. Daardoor passeerde `dbo.KnvbKalenderDag` met acht INSERT-blokken en nul CREATE's (#738); zeven andere tabellen zaten in hetzelfde geval, waaronder `dbo.AppSettings` |
| **Schema-drift check** — kolommen | Elke kolom uit het DB-project komt voor in het PostDeployment-script | Een kolom die alleen aan het DB-project wordt toegevoegd, kwam nooit in productie. Zo ontbraken `KnvbPdfBijlageIngeschakeld` en `KnvbStandaardRegio` terwijl de Instellingen-pagina ze onvoorwaardelijk uitleest |
| **`PostDeployment op verse database`** | Voert het script twee keer uit tegen een lege SQL Server in een wegwerpcontainer, met `-b -V 11`, en controleert daarna dat 22 kernobjecten bestaan en gevuld zijn | Het enige wat een verse clubinstallatie écht bewijst. Tekstchecks vergelijken tekens; deze job voert de migratie uit. Kost niets: runner-container, geen Azure-resource, geen secret |
| **`PostDeployment op verse Postgres-database`** (#823) | Postgres-tegenhanger: past `Database.Postgres/migrations/` twee keer toe via `Database.Postgres.Cli`/`MigrationRunner` (#821) tegen een verse Postgres 17-`services:`-container, en controleert daarna kernobjecten, ClubCode-dekking, exact één ledger-rij (geen duplicaat na de tweede run) en dat geen enkele kolomnaam afwijkt van lowercase (ARCHITECTUUR-DATABASE-TIERS.md §3) | Bewijst dat het Postgres-migratiepad idempotent is, net als de SQL Server-tegenhanger. Gebruikt het native `services:`-blok i.p.v. een rauwe `docker run`: GitHub Actions regelt zelf container-lifecycle/health-check. Credentials zijn een vast, niet-geheim wegwerpwachtwoord — geen GitHub Secret, want `services:`-containers provisioneren vóór elke step (een in een step gegenereerd wachtwoord zou hier te laat zijn) en secrets falen sowieso op fork-PR's |
| **`db-migrate` in deploy.yml** | `arguments: '-b -V 11'` op `azure/sql-action` | Zonder die vlaggen geeft sqlcmd exitcode 0 bij fouten van severity 16 en meldt de action "Successfully executed". Bij twee releases stonden er zo tien echte fouten in het log terwijl de job groen was (#739) |

**Uitzonderingen in de allowlist**, met reden: `stg.*` (dynamisch aangemaakt door
`FunctionApp/CreateTable.cs` uit het actuele Sportlink API-schema), `his.*` (dynamisch door
`sp_CreateTargetTableFromSource` uit `stg.*`) en `dbo.DateTable` (DROP + CREATE door
`sp_CreateDateTable`). Voor deze tabellen zou een statische DDL juist gaan driften.

**Gevolg voor het script:** alles wat `his.*` aanraakt staat achter een
`IF OBJECT_ID('his.…') IS NOT NULL`-guard, en de vier views die op `his.*` of `dbo.DateTable`
leunen worden via dynamische SQL aangemaakt. Op een database waar de eerste sync nog niet gelopen
heeft, worden die blokken netjes overgeslagen; de volgende deploy maakt ze aan.

### Release-instructies lokaal toetsen

Voer vanuit de repositoryroot `pwsh -NoProfile -File scripts/dev/Test-ReleaseDeploycontrole.ps1`
uit met PowerShell 7 en jq. De proef doorloopt de opdrachten uit R6 en R7 met gesimuleerde Git-,
GitHub- en browserresultaten. De controles voor een echte release staan in
[de gedeelde deployprocedure](../.agents/skills/release/references/deploycontrole.md).

### GitHub-automatisering: `issue-status.test.js`

`node .github/scripts/issue-status.test.js` test de helper `.github/scripts/issue-status.js` achter de
drie lifecycle-workflows (`label-issue-status.yml`, `label-awaiting-release.yml`,
`close-released-issues.yml`) en draait bij elke PR in de CI-job *Repo-guards (zonder .NET)* van `build.yml`, onderdeel van de verplichte check *Build FunctionApp + BlazorAdmin* (#1942). Dat
is nodig omdat de workflows zelf alleen op hun eigen trigger draaien: zonder deze test zou een fout pas
bij een echte merge of release blijken. Om dezelfde reden draaien daar ook
`node .github/scripts/claude-issue-turn-gate.test.js` (poort van `claude-issue-turn.yml`),
`node .github/scripts/claude-issue-turn-eindlabel.test.js` (eindlabel, #1692),
`node .github/scripts/claude-issue-turn-review.test.js` (reviewpublicatie, #1727),
`node .github/scripts/turn-label-exclusief.test.js` (helper van `turn-label-exclusief.yml`, #1686),
`node .github/scripts/issue-router.test.js` (routetabel, structuur van `issue-router.yml` en `claude-issue-turn.yml`, guard tegen `checks: write`, #1721) en
`node .github/scripts/claude-issue-turn-ledger.test.js` (rondeteller op ID's, fail-closed, #1721).

`python3 scripts/ci/check-workflow-triggers.py` faalt zodra een workflow start op `pull_request_target`
(#2097): GitHub blokkeert dat event standaard in publieke repo's. De zelftest is
`scripts/ci/check-workflow-triggers.test.py`. Beide vereisen PyYAML en draaien in dezelfde CI-job.

Protocol v1 heeft daarnaast een lokale SHADOW-registratie en preview-/validatietooling. Die registratie
is geen distributieve lock en bewijst niet dat alle CI-, bot-, owner- en lokale schrijvers meedoen.
De bestaande exacte-head-, `Build (PR)`- en Security Gate-controles blijven leidend. Een protocolrecord
kan geen ontbrekende check, onvoltooide verplichte verificatie of finding/dispositie vervangen. De
acceptatie- en activeringsvoorwaarden staan in `docs/SAMENWERKING-AGENTS.md`; voer geen actieve lane
of writer-exclusiviteit op basis van shadowbewijs op.

De nieuwe `scripts/dev/check-worktree-preflight.py` valideert de opgegeven absolute worktree en
branch vóór werk; `scripts/dev/integration-evidence.py` maakt een bewijsrapport voor de oude review,
nieuwe base en kandidaat-head. Het rapporteert uitsluitend een exacte volledige integratietree of
wijzigingen aan de elf gesynchroniseerde versievelden: `Version`, `AssemblyVersion` en `FileVersion`
in elk van de drie applicatieprojecten, plus `info.version` in OpenAPI YAML en JSON. Alleen die
scalaire versiewaarden mogen veranderen; overige tekst blijft bytegelijk. Dubbele JSON-sleutels,
onduidelijke YAML-scopes en niet-ondersteunde of voorwaardelijke XML-versievelden krijgen geen
versie-uitzondering. CHANGELOG-wijzigingen vallen buiten deze normalisatie.

Conflicten, extra bestanden, moduswijzigingen en andere inhoud vragen gewone inhoudelijke of
handmatige beoordeling. Het rapport behoudt de volledige tree-ID's, verschilpaden, geordende
diff-hashes en overgeërfde commits. Ook bij een exacte tree of alleen versievelden blijft een
onafhankelijke interactiereview verplicht; het rapport autoriseert geen reviewovername of merge.
Controleer commandoreferentie en code bij wijzigingen.

### BlazorAdmin-build wordt overgeslagen bij een draaiende dev server

Draait er iets op poort 5242, dan slaat sectie 3 de BlazorAdmin-build over. Een tweede
compilatiepas naast `dotnet watch` levert een tweede set content-hash fingerprints op, wat
een 404 geeft op framework-JS ("An unhandled error has occurred. Reload"). Voor
build-foutdetectie: eerst `Stop-Debug.ps1`, dan `Test-App.ps1`.

---

## What-if-poort voor app settings (#1455)

`scripts/ci/check-whatif-appsettings.sh <what-if.json> [<live-map>]` leest de JSON van
`az deployment group what-if --result-format FullResourcePayloads --no-pretty-print` en faalt
(exit 1) als een bestaande app setting (uit `before` of uit de live lijst) niet in `after` staat; exit 2
bij onleesbare of onverwachte uitvoer (gesloten poort). Alleen namen worden getoond. Een site-GET geeft
de appSettings meestal niet in `before`, daarom haalt `infrastructure.yml` de live namen apart op, per Function App
in een map met `<sitenaam>.json` (#1495). Ontbreekt de lijst van een gewijzigde site, dan exit 2; een enkel bestand
mag alleen bij precies een site.
Test: `bash scripts/ci/check-whatif-appsettings.test.sh` (fixtures in `scripts/ci/fixtures/whatif/`).

---

## Seed-AllStarsDemodata.ps1 (#1060)

Zet de AllStars-demoteams en -wedstrijden klaar op een lokale Postgres-ontwikkeldatabase. Drie
stappen, alle idempotent:

> **Alleen voor lokaal (#1246).** In productie draait `deploy.yml` stap 1 en 2 zelf bij elke
> Postgres-deploy, via `Database.Postgres.Cli --ensure-his-tables` en `--seed-demodata`. Stap 3
> blijft daar handwerk, want dat endpoint is `RequireAdmin`.

1. `his.teams`/`his.matches`/`his.matchdetails` aanmaken via
   `Database.Postgres.Cli --ensure-his-tables` → `PostgresMergeOrchestrator.EnsureHisTableAsync`.
   Geen handgeschreven DDL: die bestaat al in de zelftest en in de CI-job `fresh-db-postgres`, en
   een derde kopie zou bij de eerstvolgende schemawijziging stilzwijgend uit de pas lopen.
2. `scripts/migrations/003-seed-allstars-demo-matches-postgres.sql` draaien — 28 teams,
   224 wedstrijden, 28 teambegeleiders, plus een kopie van de speeltijden van de primaire club
   (#1246).
3. `POST /api/beheer/teams/herstel` met `X-Club-Code: ALLSTARS` — bouwt de canonieke
   `public.teams`/`public.teamaliassen` op (#946).

```powershell
$env:POSTGRES_CONNECTION_STRING = "Host=localhost;Port=5432;Username=<gebruiker>;Password=<wachtwoord>;Database=sportlink"
.\scripts\dev\Seed-AllStarsDemodata.ps1
.\scripts\dev\Seed-AllStarsDemodata.ps1 -SkipHerstel   # alleen stap 1 en 2
```

Stap 3 vereist een draaiende functiehost. Draait die niet, dan wordt de stap **niet** stilzwijgend
overgeslagen: het script meldt hem als openstaand en geeft exitcode 1 — anders is "niet uitgevoerd"
niet te onderscheiden van "uitgevoerd, niets te doen".

Zonder `X-Club-Code` valt het herstel-endpoint terug op de primaire club, die geen
gesynchroniseerde teams heeft; dat geeft een 409. Het script stuurt de header daarom altijd mee
(`-ClubCode` om hem te overschrijven).

---

## Test-DebugGo.ps1 (#1576)

De GO/NO-GO van de debugomgeving; `Start-Debug.ps1` draait hem aan het einde zelf. Pas een GO (exit 0)
betekent dat de omgeving werkt: services luisteren (ook na een wachttijd en na de browsercontrole), de
draaiende versie is die van de code én van `origin/develop`, health is `ok`, sync-status en
Sportlink-extensie antwoorden, de primaire club is live-klaar (tenzij `-Offline`), `OpenAiApiKey` is lokaal ingesteld (anders
geeft de e-mailtester "IChatClient niet geconfigureerd"; tenzij `-ZonderAI`; alleen de aanwezigheid wordt gecontroleerd, nooit de waarde), en een echte
headless Chromium (Playwright, `debug-browsercheck.cjs`) opent de belangrijkste schermen zonder
foutbanner, 5xx- of mislukte API-aanroep, console-fout of verkeerd versienummer.

```powershell
.\scripts\dev\Test-DebugGo.ps1                # volledig
.\scripts\dev\Test-DebugGo.ps1 -Offline       # extensie hoeft niet live-klaar te zijn
.\scripts\dev\Test-DebugGo.ps1 -ZonderBrowser # zonder Playwright
```

Draai hem in een agent-sessie in een **volgende** aanroep na de start: services die in dezelfde aanroep
nog draaien hoeven die aanroep niet te overleven (de aanleiding van #1576: Azurite en de FunctionApp
vielen weg, BlazorAdmin bleef, en elk scherm gaf "Failed to fetch"). `Start-Debug.ps1` start de services
sinds #1576 in een eigen sessie en kent `-Bewaak`: Azurite verdween vastgesteld binnen twee seconden na het
einde van het startscript, dus een agent laat het script in een achtergrondaanroep doorlopen; het herstart
een weggevallen service. Playwright wordt eenmalig in de tijdelijke map geïnstalleerd en
gebruikt een al aanwezige Chromium.

---

## Start-Debug.ps1

Start Azurite, FunctionApp en BlazorAdmin, en **wacht tot ze daadwerkelijk reageren** —
geen vaste `Start-Sleep` meer (#684).

**Standaard draait dit op de laatste `develop` (#1574):** het script zoekt de worktree waarin
`develop` staat, werkt die fast-forward bij naar `origin/develop` en start de services vanuit die
worktree, ook als je het vanuit een andere map aanroept. Faalt de fast-forward of bestaat er geen
develop-worktree, dan start er niets. `-HuidigeWerkmap` slaat dit over en draait vanuit de eigen map.

```powershell
.\scripts\dev\Start-Debug.ps1            # Postgres-tier (standaard), losse vensters per service
.\scripts\dev\Start-Debug.ps1 -HuidigeWerkmap  # niet naar develop overschakelen (bijv. feature-branch testen)
.\scripts\dev\Start-Debug.ps1 -Tier SqlServer   # de andere tier
.\scripts\dev\Start-Debug.ps1 -Tail      # één samengevoegde logstroom
.\scripts\dev\Start-Debug.ps1 -Swa       # inclusief SWA emulator op :4280
.\scripts\dev\Start-Debug.ps1 -NoWatch   # BlazorAdmin zonder hot reload
.\scripts\dev\Start-Debug.ps1 -Clean     # dotnet clean BlazorAdmin vóór het starten
.\scripts\dev\Start-Debug.ps1 -Offline   # zonder live Sportlink-verkeer (sinds #1576 is live de standaard)
.\scripts\dev\Start-Debug.ps1 -Bewaak    # blijf draaien en herstart een weggevallen service (verplicht voor agents, #1576)
.\scripts\dev\Start-Debug.ps1 -ZonderGoCheck  # sla Test-DebugGo.ps1 over (geen GO zonder die controle)
```

`-SportlinkLive` zet `AllowExternalIntegrations=true` en een lokale `SportlinkAutoLoginEncryptionKey` klaar
(zonder waarden te tonen) en is bedoeld voor de acceptatieomgeving van de eigenaar; uitleg in
[DEVELOPER-SETUP.md](DEVELOPER-SETUP.md) §5.3.1. Na het opstarten meldt het script altijd of de primaire
club live-klaar is. Uitzondering: zonder deze schakelaar blijft extern verkeer lokaal uit (EgressGuard, #857).

Twee controles die verder gaan dan "de poort antwoordt" (#1060):

- **Tier-provenance.** `/api/beheer/health` meldt de tier achter de admin-poort uit assembly-metadata (#863).
  Wijkt die af van `-Tier`, dan is de melding rood — anders zou een oude functiehost op dezelfde
  poort stilzwijgend als "gestart" worden gerapporteerd.
- **`status` / `settingsReady`.** Een functiehost zonder bruikbare instellingencache geeft HTTP 200
  met status `degraded`, terwijl élk `/api/beheer/*`-endpoint 500 antwoordt. Op een verse database
  is dat de normale toestand tot er een primaire club is geseed (DEVELOPER-SETUP.md §4.2).
- **`pendingMigrations` / `schemaWarning` (#1098) via `/api/beheer/health`.** Meldt health migraties die de database nog
  mist, dan wijst het script naar `Database.Postgres.Cli` in plaats van naar het seed-script — een
  lege instellingencache door een ontbrekende kolom is een andere oorzaak dan een ontbrekende
  primaire club. Dezelfde velden gaat de smoke test in `deploy.yml` na een productie-deploy bewaken
  (vervolg op #1098: `settingsReady=false` of `migrationsCurrent=false` laat die job falen;
  schema-/TLS-vlaggen blijven waarschuwingen) — zie MONITORING.md voor de stand daarvan.

Readiness-detectie:

| Service | Signaal | Timeout |
|---|---|---|
| Azurite | poort 10000 luistert | 30s |
| FunctionApp | `GET /api/health` → 200 | 120s (koude start ~20s, #175) |
| BlazorAdmin | `GET /` → status < 500 | 180s |
| SWA emulator | `GET /` → status < 500 | 90s |

Het script rapporteert de gemeten opstarttijd en het versienummer uit `/api/health`, en geeft
**exit 1** wanneer een service niet opkomt. Poorten: Azurite :10000, FunctionApp :7094,
BlazorAdmin :5242, SWA :4280.

> HTTP 200 op een Blazor-route bewijst **niet** dat de app rendert — elke route levert
> dezelfde `index.html`. De browsercheck blijft verplicht.

---

## Stop-Debug.ps1

```powershell
.\scripts\dev\Stop-Debug.ps1           # FunctionApp + BlazorAdmin + SWA (Azurite blijft draaien)
.\scripts\dev\Stop-Debug.ps1 -All      # inclusief Azurite
.\scripts\dev\Stop-Debug.ps1 -Clean    # stop + dotnet clean BlazorAdmin (ruimt fingerprints op)
```

Stopt hele process-trees, niet losse processen. Dat is nodig omdat `dotnet watch` zijn
kindproces herstart zodra dat wegvalt: alleen de poort-eigenaar killen liet de watcher leven,
die poort 5242 daarna opnieuw bond. Het script wacht tot de poorten echt vrij zijn en geeft
exit 1 als dat niet lukt. Idempotent: draaien zonder actieve services doet niets.

Gedeelde logica staat in `scripts/dev/DevServices.psm1`, cross-platform sinds #800. **Nieuw
platformspecifiek gedrag hoort altijd achter een functie in dit bestand — nooit inline in een script**,
zodat er één plek is waar de OS-verschillen staan:

| Functie | Doel |
|---|---|
| `Get-DebugTempDir` | Tijdelijke map via `[System.IO.Path]::GetTempPath()` — nooit `$env:TEMP`, dat bestaat niet op macOS |
| `Get-DebugPidFile`, `Get-DebugPorts` | Pad naar het PID-bestand resp. de vaste poorttoewijzing (Azurite/FunctionApp/BlazorAdmin/SWA) |
| `Test-PortListening` | Luistert er iets op een poort — Windows via de .NET BCL (`IPGlobalProperties`), macOS via `lsof`. Op macOS geeft de BCL-aanroep een lege lijst terug terwijl er wél listeners zijn (#1171) |
| `Get-PortOwner`, `Get-PortOwnerId` | PID/proces dat op een poort luistert — Windows via `Get-NetTCPConnection`, macOS via `lsof` |
| `Get-ParentProcessId`, `Get-ChildProcessId` | Proceshiërarchie opvragen — Windows via CIM (`Win32_Process`), macOS via `ps` |
| `Get-ProcessTree`, `Stop-ProcessTree` | Een proces plus al zijn nakomelingen opsommen resp. stoppen (leaf-first, nodig omdat `dotnet watch` zijn kind herstart) |
| `Wait-ForPort`, `Wait-ForHealth`, `Wait-ForHttp` | Readiness-polling (poort/health-endpoint/HTTP-status) |
| `Stop-DebugServices` | Volledige teardown — combineert het PID-bestand met een fallback op poort-eigenaren |

---

## Test-PostgresTier.ps1 — zelftest van een databasetier (#851)

`scripts/dev/Test-PostgresTier.ps1` bewijst dat een **tier** werkt, niet dat de onderdelen
compileren. Het zet een wegwerpdatabase op, rolt het schema uit, laadt de demodata, start de
applicatie en controleert per stap of het resultaat klopt.

```powershell
./scripts/dev/Test-PostgresTier.ps1 -ListPhases                        # toont de poorten, raakt niets aan
./scripts/dev/Test-PostgresTier.ps1 -Tier SqlServer -Mode Baseline     # basismeting van de bestaande tier
./scripts/dev/Test-PostgresTier.ps1 -Tier Postgres  -Mode Verify       # meet de nieuwe tier
./scripts/dev/Test-PostgresTier.ps1 -Teardown                          # alleen opruimen
```

### Waarin dit verschilt van Test-App.ps1

`Test-App.ps1` controleert of de ontwikkelomgeving gezond is. Deze zelftest controleert of een
*omzetting* geslaagd is, en hanteert daarom striktere regels:

| Regel | Waarom |
|---|---|
| **Overslaan is falen** | `Test-App.ps1` slaat secties over als een poort niet luistert en meldt daarna "alles in orde". Een niet-uitgevoerde meting is hier rood |
| **Nul asserties is falen** | Anders is "niets gemeten" niet te onderscheiden van "alles goed" |
| **De routelijst wordt geverifieerd** | De verwachtingen worden bij elke run vergeleken met de `@page`-directives in de broncode. Een verschil in beide richtingen is een fout |
| **Een expectations-blok moet aantoonbaar uitgevoerd worden** | Een verwachting die alleen gedeclareerd staat maar door geen enkel script gelezen wordt, is even misleidend als "overslaan is falen" — het ziet er gedekt uit maar meet niets |

Die derde regel lost een bestaand probleem op: `Test-App.ps1` test vandaag `/veldbeschikbaarheid`
en `/uitgesloten-emails`. Die routes bestaan niet meer, maar omdat Blazor WebAssembly op élke
route dezelfde pagina met statuscode 200 teruggeeft, staan ze al maanden op groen.

### G0b — een pagina die laadt bewijst niet dat een knop erop werkt (#967)

Alle bovenstaande regels bewijzen dat een *pagina* bestaat en rendert. Ze bewijzen niets over een
*knop* op die pagina: `EmailTestDryRun` (#889) en de twee Feedback-endpoints (#966) ontbraken
allebei volledig op de Postgres-tier, onopgemerkt, omdat de browsersweep (G7) alleen "pagina laadt"
controleert.

`G0b` dekt het technische deel deterministisch, zonder browser: elke API-route die
een van de domeinclients in `BlazorAdmin/Services/Api/*ApiClient.cs` aanroept wordt genormaliseerd (padparameters naar een
vaste token, querystrings eraf) en vergeleken met elke `Route = "..."` die de geteste tier
daadwerkelijk registreert. Een client-route zonder backend-tegenhanger is `blocked` als
`selftest-expectations.psd1`'s `knownActionGaps` er een issuenummer bij noemt, en anders `fail` —
dat laatste betekent een onverwacht, ongetrackt gat.

Het functionele deel — geeft de knop ook het juiste resultaat, niet alleen een geslaagde
statuscode — staat in `selftest-expectations.psd1`'s `actionButtons`-contract en wordt door Fase B
van `.claude/skills/zelftest/SKILL.md` uitgevoerd: de knop wordt echt geklikt en de respons-inhoud
getoetst. Bewust **niet** geautomatiseerd in het PowerShell-script zelf: beide huidige
actie-knoppen roepen een externe, deels betaalde dienst aan (AI-classificatie resp.
PII-validatie), en de zelftest mag geen externe dienst blind bij elke run raken (zie "Externe
diensten blijven uit" in de skill).

### G5/G6 starten een echte functiehost (#909)

Vanaf de Postgres-tier start de zelftest `FunctionApp.Postgres` zelf op en meet daar tegenaan:

- **G5** — bewijst dat die host met de bedóelde databaseserver praat. Drie onafhankelijke
  bewijzen: de tier-herkomst uit `/api/beheer/health` (build-time metadata, #863), de serverversie die de
  applicatie meldt tegenover wat de container zelf op `SHOW server_version` antwoordt, en — het
  enige bewijs dat niet uit de applicatie komt — een verbinding met
  `application_name = 'SportlinkFunctionAppPostgres'` in `pg_stat_activity`. G5 controleert
  bovendien dat **geen enkele functie in foutstatus staat**: een indexeringsfout maakt de host niet
  onbereikbaar, dus zonder die controle blijft zo'n functie onzichtbaar kapot.
- **G6** — roept de endpoints uit `selftest-expectations.psd1` aan en toetst **inhoud**, niet de
  statuscode. Staat een endpoint in dat bestand zonder geïmplementeerde assertie in het script, dan
  is dat een fout — geen stilzwijgende overslag.

**Wat je nodig hebt:** Docker (wegwerp-Postgres én, als er nog geen draait, een wegwerp-Azurite) en
Azure Functions Core Tools v4. Er is **geen** `local.settings.json` nodig: de host wordt volledig
via omgevingsvariabelen geconfigureerd en het bestand van de ontwikkelaar wordt niet aangeraakt.

**Je dev-omgeving mag blijven draaien.** De functiehost van de zelftest luistert op **7098**, niet
op 7094. Alleen de browsersweep (G7/G8, de skill) heeft 7094 nodig, omdat BlazorAdmin die URL
hardcodeert. De teardown stopt de functiehost op PID — nooit op poort — en ruimt een zelf gestarte
Azurite op; een Azurite die er al stond blijft staan.

**In Baseline-modus (SQL Server) melden G5/G6 zich als `blocked`, met opzet:** een volledige
functiehost tegen de levende ontwikkeldatabase kan die database wijzigen (achtergrondtaken lopen bij
het opstarten alsnog als hun moment al verstreken is), terwijl G4 de basismeting juist bewust
alleen-lezen houdt.

### Exitcodes

| Code | Betekenis |
|---|---|
| 0 | Alle uitgevoerde poorten geslaagd |
| 1 | Een poort gefaald |
| 2 | De implementatieboom van deze tier bestaat nog niet — een geplande situatie, geen defect |

Code 2 is er bewust: een verificatiescript moet "nog niet gebouwd" anders kunnen behandelen dan
"kapot". `scripts/ci/resolve-database-tier.sh` gebruikt dezelfde codes en leest dezelfde
tier-tabel (`scripts/ci/database-tiers.json`).

### Tier-tabel: shell en PowerShell moeten hetzelfde antwoord geven

`scripts/ci/database-tiers.json` heeft precies één lezer aan de CI-kant
(`scripts/ci/resolve-database-tier.sh`, bash) en één lezer aan de lokale-devkant
(`Get-DatabaseTierProject` in `scripts/dev/DevServices.psm1`, PowerShell) — nooit een derde,
losse vertaling ergens anders (#816/#865).

`scripts/ci/Test-TierMappingConsistency.ps1` bewijst dat die twee lezers voor elke tier in de
tabel, plus een bewust onbekende naam, exact dezelfde uitkomst geven (gevonden/niet-gevonden,
gebouwd/nog-niet-gebouwd, hetzelfde csproj-pad). Draait zonder database en zonder secrets, en zit
als stap in `.github/workflows/build.yml` (job "Repo-guards (zonder .NET)", onderdeel van de verplichte check "Build FunctionApp + BlazorAdmin").

**Lokaal op Windows, als `bash` naar WSL wijst:** het script detecteert dit automatisch (`bash`
resolvend naar `System32\bash.exe` i.p.v. Git Bash) en compenseert twee WSL-eigenaardigheden die
tijdens het bouwen van deze test zijn ontdekt — geen bug in de repo zelf, maar in hoe WSL vanuit
PowerShell wordt aangeroepen:
- WSL forwardt Windows-omgevingsvariabelen alleen als ze in `WSLENV` staan.
- WSL's launcher vertaalt een los meegegeven Windows-pad (`C:\...` of `C:/...`) niet automatisch
  naar `/mnt/c/...` — zonder vertaling faalt elke aanroep met exitcode 127.

### Tier-switch-veiligheidsmechanisme (#976)

`scripts/ci/Test-TierSwitchConfirmation.ps1` toetst het omgekeerde van
`Test-TierMappingConsistency.ps1`: dat `resolve-database-tier.sh` daadwerkelijk blokkeert
(exitcode 3) als `DatabaseTierSwitchConfirmation` ontbreekt of niet overeenkomt met `DatabaseTier`,
en niets blokkeert bij een matchende waarde. Zit als aparte stap in `build.yml`, direct na de
tier-mapping-consistentietest. Zie `docs/ARCHITECTUUR-DATABASE-TIERS.md` §2 voor de achtergrond.

### G2-G4 zijn nu echte metingen (#860, vervolg op #851)

Tot deze ronde stonden G2 (schema, eerste run), G3 (idempotentie, tweede run) en G4 (demodata en
rijtellingen) allemaal op `blocked`, in afwachting van de applicatie-datalaag (#860). Die datalaag
bestaat inmiddels (deels) — G2-G4 zijn daarom nu echte metingen:

- **G2/G3** draaien `Database.Postgres.Cli` tweemaal tegen de wegwerpcontainer en controleren de
  kernobjecten en het aantal rijen in `public.schema_migrations` — zelfde asserties als de
  CI-job `fresh-db-postgres`, hier lokaal herhaalbaar.
- **G4** seedt de AllStars-demodata (dezelfde volgorde als die CI-job: bronrij voor de primaire
  club → `006_allstars_demodata.sql` → de gesimuleerde `his.teams`/`his.matches`-DDL →
  `003-seed-allstars-demo-matches-postgres.sql`, tweemaal) en toetst de rijtellingen **altijd**
  tegen het contract in `selftest-expectations.psd1` — niet tegen een `-BaselinePath`-meting. Een
  levende ontwikkeldatabase (Baseline, SQL Server) mag van dat contract afwijken zonder dat de run
  faalt: dat IS precies waarom een deel van de rijen in het contract `Min` is in plaats van
  `Exact` (speeltijden/teamregels hopen zich op door jarenlang handmatig testen). Baseline-metingen
  worden daarom altijd als geslaagd vastgelegd, met een informatieve notitie als ze van het
  contract afwijken.
- **G5/G6 blijven bewust `blocked`** — vereisen een daadwerkelijk draaiende functiehost
  (`func start`), een aanzienlijk grotere en risicovollere stap dan G2-G4. Zie issue #909 voor de
  vervolgopgave en de reden waarom dit geen kleine aanvulling op G2-G4 is.

**Bijkomende fix tijdens deze ronde:** `Wait-ForPostgres` kon "gereed" melden (via `pg_isready -d`)
vlak vóórdat de server daadwerkelijk queries accepteerde — empirisch aangetroffen als "gereed na 3
pogingen" gevolgd door `FATAL: the database system is starting up` op de eerstvolgende échte query.
De functie doet nu, ná een geslaagde `pg_isready`, ook een `SELECT 1` als de `postgres`-OS-gebruiker
(peer-auth via het Unix-socket, geen wachtwoord nodig) en blijft pollen tot die ook slaagt.

### Wat het script niet doet

De browsersweep over alle beheerpagina's en de schrijfpaden door de GUI zitten in de skill
`.claude/skills/zelftest/SKILL.md`. Een client-side gerenderde pagina is niet met een HTTP-aanroep
te beoordelen — daar is een echte browser voor nodig. Het script schrijft per run een opdracht weg
(`artifacts/selftest/<run>/skill-opdracht.json`) zodat de skill niets zelf hoeft te verzinnen.

Alle verwachtingen — routes, asserties, rijaantallen, schrijfrondes — staan in één bestand:
`scripts/dev/selftest-expectations.psd1`. Voeg je een pagina toe, zet hem daar dan mét een
inhoudelijke assertie in; "geen foutmelding" volstaat niet, want een lege pagina geeft die ook niet.

### Isolatie

De zelftest raakt de ontwikkelomgeving niet: eigen compose-projectnaam, eigen containernaam, eigen
poort, geen opslagvolume. De ontwikkeldatabase wordt hooguit **gestopt** (nooit verwijderd) en aan
het eind exact teruggezet in de staat van vóór de run — stond hij uit, dan blijft hij uit. Het
opruimen gebeurt in een `finally`-blok en draait dus ook na een fout of onderbreking.

De wegwerpdatabase draait bewust op Europese tijd en niet op UTC: een tijdzonefout in de
tijdstempels valt op een UTC-server samen met correct gedrag en is dan onmeetbaar.

Bewijsmateriaal komt in `artifacts/selftest/<tijdstempel>/` en staat in `.gitignore`.

---

## BlazorAdmin.Tests — pure unit tests, geen bUnit (#1136)

`BlazorAdmin.Tests` is het enige testproject voor de Admin GUI. Het draait zonder database,
zonder browser en zonder bUnit — het test uitsluitend pure C#-klassen die naast de `.razor`-pagina's
staan, zoals `BlazorAdmin/Services/LookupGeneratieGuard.cs` (bewaakt dat een verouderde,
trage teamlookup in `Teambegeleiding.razor` het resultaat van een snellere, latere lookup niet meer
kan overschrijven).

```powershell
dotnet test BlazorAdmin.Tests/BlazorAdmin.Tests.csproj --configuration Release
```

Draait ook als stap in `.github/workflows/build.yml` (job "Compileren en testen (.NET)", onderdeel van de verplichte check "Build FunctionApp + BlazorAdmin"),
direct na de BlazorAdmin-build. Een component-level test (bUnit) is bewust niet gekozen voor dit
issue — de logica die de race daadwerkelijk voorkomt zit in een pure klasse, en die is zonder
component-rendering volledig te bewijzen.

---

## Browsercheck Speeltijden-formulier (`scripts/dev/browsercheck-speeltijden-formulier.mjs`, #1552–#1554)

Playwright/Chromium-suite voor het inline bewerkformulier op Instellingen → Speeltijden. Hij bewijst wat
een unit test niet kan: dat het formulier in de DOM direct onder de bewerkte regel staat, dat een laat
binnenkomend opslagresultaat het verkeerde formulier niet raakt, dat alles op 320/375/768 px en desktop
binnen de viewport past zonder horizontaal pannen, en dat labels, toegankelijke namen en tabvolgorde
kloppen. Besluiten en meetwaarden: `docs/DOSSIER-SPEELTIJDEN-INLINE-FORMULIER.md`.

- **Eigen instantie, nooit de gedeelde omgeving.** Start BlazorAdmin zelf op een vrije poort
  (`ASPNETCORE_ENVIRONMENT=Development dotnet run --no-launch-profile --urls http://localhost:<poort>` in
  `BlazorAdmin/`) en geef die door via `BLAZOR_URL`. De lokale auth-bypass maakt de ingelogde UI bereikbaar.
- **Alle API-verkeer is gemockt** via `page.route`; de health-mock geeft `{"status":"healthy","database":"online"}`
  (zonder `database: online` blijft de app op "Database wordt opgestart…" staan). Niet-lokale requests worden
  afgebroken, dus er wordt geen database of externe dienst geraakt.
- **Playwright staat niet in de repo** (geen `package.json`): `npm install playwright` en
  `npx playwright install chromium` in een scratch-map, en het script van daaruit aanroepen
  (`node <repo>/scripts/dev/browsercheck-speeltijden-formulier.mjs`). Het script zoekt Playwright
  in de **werkmap** (`<werkmap>/node_modules/playwright`), want een kale ESM-import zou vanaf het
  scriptbestand in de repo resolveren en daar is geen `node_modules` — dat gaf `ERR_MODULE_NOT_FOUND`
  (PR #1557, review ronde 1). Kopiëren van het script is dus niet nodig; ontbreekt Playwright in de
  werkmap, dan stopt het script met exit 2 en een installatie-aanwijzing.
- **Netwerklog ≠ fout.** Chrome logt elke 4xx/5xx-respons als console-error. De suite telt die apart en
  faalt alleen op echte page-/console-errors; bij een uitbreiding die scheiding behouden.
- Exit 0 = alle controles geslaagd; de uitvoer is één regel per controle (`OK`/`FAIL`), direct geprint — ook
  als de suite halverwege crasht (bijv. een locator-timeout op een kapotte build) blijft zichtbaar wat er al is
  vastgesteld. De GET-mock levert een **momentopname van het moment van de vraag**, zodat een traag antwoord
  een oude stand kan bevatten; dat is nodig om responsvolgorde-races te kunnen reproduceren. Wil je bewijzen dat
  een scenario ook rood kan worden, draai de suite dan tegen een build van vóór de fix (eigen tijdelijke worktree
  + eigen poort) — zie dossier §4.5.

## Browsercheck clubbrede optimalisatie-aanvang (#1979)

`scripts/dev/browsercheck-optimalisatie-aanvang.mjs` controleert op App instellingen dat de opgeslagen
clubtijd wordt geladen, onafgemaakte invoer bij herladen vervalt, opslaan `HH:mm` verstuurt en wissen
`null` opslaat. Draai tegen een eigen Development-BlazorAdmin-instantie en een lokale mock-API; het
script blokkeert niet-lokaal netwerkverkeer en gebruikt uitsluitend synthetische mockdata. De mockclub gebruikt code `TEST`,
omdat ALLSTARS de instellingenpagina bewust verbergt. De screenshot
komt standaard in `sportlink-1979-browsercheck` onder de tijdelijke systeemmap; met
`BROWSER_ARTIFACT_DIR` kies je een eigen absoluut artefactpad. Een relatief pad wordt geweigerd.
Playwright wordt uit de eigen werkmap geladen; de artefacten worden daar niet impliciet geschreven.
Als de geïnstalleerde Playwright-versie een andere Chromium verwacht, kan
`PLAYWRIGHT_CHROMIUM_EXECUTABLE` naar een al aanwezige headless Chromium wijzen.

## Browsercheck Veld optimalisatie-layout (`scripts/dev/browsercheck-veldoptimalisatie-layout.mjs`, #1978)

Playwright-check voor de gesplitste Veld optimalisatie-weergave. De suite controleert de twee scrollgebieden,
sticky tabelkop, selectie en scrollen zonder paginaverschuiving, filterbehoud, tabwissel, toetsenbordselectie
en -resize, toetsenbordfocus van de snelkoppeling na scrollen op 360×640 en na handmatig verkleinen op desktop,
en de paneel- en lijsthoogte op 390×844 na het openen/sluiten van het mobiele navigatiemenu,
gesynthetiseerde assistive klik, geëmuleerde touch-tap en touch-pan. De focuscontrole gebruikt Tab en
controleert dat de snelkoppeling zichtbaar binnen viewport en bovenpaneel valt en op het midden klikbaar is.
De touch-regressietest
controleert ook de browservarianten waarin de bijbehorende klik geen `pointerType` heeft of als muis wordt
gemeld. Alleen een korte, voltooide touchreeks op hetzelfde blok activeert; annulering, verplaatsing,
een ander doel en een verlopen reeks blijven inert. De lifecyclecontrole verifieert dat de touchlisteners
bij navigatie worden opgeruimd. Verder controleert de suite de korte toetsenbordroute naar de balk,
niet-selecteerbare blokken zonder wedstrijdcode,
automatisch passend maken bij een lege Huidig-tab en gevulde Optimaal-tab, behoud van een eigen
paneelhoogte, afzonderlijke handmatige/selectie/focusmarkeringen in licht en donker thema, pointer-resize, 360×640-weergave en echt slepen in de Optimaal-tijdlijn. De volledige API is
synthetisch; externe verzoeken worden afgebroken en de dragcontrole controleert uitsluitend de lokale
weergave, zonder de planning toe te passen of Sportlink te schrijven.

Start BlazorAdmin op een eigen gereserveerde poort en voer vanuit een map met Playwright uit:

```sh
ASPNETCORE_ENVIRONMENT=Development dotnet run --no-launch-profile --urls http://localhost:<poort>
BLAZOR_URL=http://localhost:<poort> node <repo>/scripts/dev/browsercheck-veldoptimalisatie-layout.mjs
```

Exit 0 betekent dat alle browserasserties zijn geslaagd. Screenshots gaan standaard naar een map onder
de tijdelijke systeemmap; `BROWSER_ARTIFACT_DIR` kan die locatie overschrijven. Het script schrijft geen
testdata naar de repository. `BLAZOR_URL` accepteert alleen HTTP op `localhost` of `127.0.0.1`.
`FUNCTION_API_PORT` (standaard `7094`) moet overeenkomen met de API-poort in de Blazor-configuratie:
alleen de exacte UI-origin en de HTTP-origins `localhost`/`127.0.0.1` op die poort zijn toegestaan.
Elke API-aanroep, ook relatief op de UI-origin, wordt synthetisch beantwoord; alleen UI-assets gaan
naar de UI-server. Andere loopbackpoorten en externe origins worden afgebroken. Een eigen tijdelijke
sentinelserver bewijst dat een onbekende poort nul verzoeken ontvangt. Touch is browseremulatie;
een echte screenreader of fysiek touchapparaat is hiermee niet getest. De echte themaknop wordt
gebruikt en beide thema-attributen plus de kaartkleur worden gecontroleerd. De lifecyclecontrole
bewijst eerst actieve listeners/observers en daarna opruiming bij gewone navigatie, een kunstmatige
initialisatievertraging van één seconde en een reeds ingeplande animatiecallback. Voor de negatieve
controle laat `LIFECYCLE_NEGATIVE_CONTROL=disable-destroy` de opruiming bewust uitvallen; die run
moet met een fout eindigen.

## Database.Postgres.Tests — integratietests, env-gestuurd (#866)

De integratietests in `Database.Postgres.Tests` (`PostgresMergeOrchestratorIntegrationTests`,
`MigrationRunnerIntegrationTests`, `PostgresPlannerViewIntegrationTests`,
`TeambegeleidingImporterIntegrationTests`, `PostgresAuditTimestampUtcIntegrationTests`) gebruiken
`[PostgresFact]`/`[PostgresTheory]` (`PostgresIntegrationTestAttributes.cs`) in plaats van een
onvoorwaardelijke `[Fact(Skip=...)]`. Die twee attributen zetten `Skip` alleen als
`POSTGRES_TEST_CONNECTION_STRING` ontbreekt — zonder die variabele slaan de tests zichzelf
**zichtbaar** over (de reden staat in de testuitvoer), met de variabele draaien ze onveranderd,
zonder enige codewijziging.

**Lokaal, tegen een eigen wegwerpcontainer:**

```powershell
$pgWachtwoord = [guid]::NewGuid().ToString("N")  # willekeurig per run, nergens opgeslagen
docker run -d --name pg866 -e POSTGRES_PASSWORD=$pgWachtwoord -e POSTGRES_DB=sportlink_test -p 5432:5432 postgres:17
$env:POSTGRES_TEST_CONNECTION_STRING = "Host=localhost;Port=5432;Username=postgres;Password=$pgWachtwoord;Database=sportlink_test"
dotnet test Database.Postgres.Tests --filter FullyQualifiedName~IntegrationTests
docker rm -f pg866
```

**In CI:** de job "PostDeployment op verse Postgres-database" (`fresh-db-postgres` in
`.github/workflows/build.yml`) zet dezelfde variabele en draait het volledige
`Database.Postgres.Tests`-project na de migratiestap, tegen de Postgres-instantie die de job zelf al
opzet — geen aparte container nodig. Elke integratietestklasse dropt en hermaakt zijn eigen
afhankelijkheden onvoorwaardelijk in `InitializeAsync`, dus de reeds door de migratie aangemaakte
tabellen (`public.appsettings` e.a.) vormen daarbij geen belemmering.

Testparallellisme staat projectbreed uit (`Database.Postgres.Tests/AssemblyInfo.cs`, #854) — de
tests delen een live databaseverbinding en racen anders op `CREATE SCHEMA IF NOT EXISTS`.

---

## Achtergrond: schema-drift

Het project gebruikt **SSDT** (SQL Server Database Project) voor declaratief schemabeheer.
De `.sql` bestanden in `Database/dbo/Tables/` definiëren de _target state_.

Lokaal wordt de live database **niet automatisch geüpdatet** bij een git pull.
`Test-App.ps1 -Fix` vervangt dit voor lokale ontwikkeling door:
- Ontbrekende tabellen aanmaken vanuit de `.sql` bestanden
- Ontbrekende kolommen toevoegen via `ALTER TABLE`

Voor productie-deploys: gebruik de SSDT publish-diff workflow of een migratiescript.

---

## Read-only database-tier pairing inventory (#1813)

The pairing report reads tracked C# paths at a Git ref and emits stable JSON. It pairs identical
relative paths first, lists a remaining basename match only when it is unique on both sides, and
reports ambiguous and unmatched files separately. It does not read source contents, compare code,
or establish that two files have the same behavior. A candidate is a review aid, not a confirmed
pair and not a duplication measurement.

```bash
python3 scripts/ci/report-tier-pairs.py --ref HEAD
python3 scripts/ci/report-tier-pairs.py --ref 1ee175ff7c50f1640060ebaecb2a2441d2090cb2
python3 scripts/ci/test-report-tier-pairs.py
```

The explicit ref makes a report reproducible after later commits. The supplied baseline at
`1ee175ff7c50f1640060ebaecb2a2441d2090cb2` contains 101 exact-path pairs and 5 unique-basename
candidates, with no ambiguous groups. These counts do not prove semantic coverage. The duplication
guard still pairs exact relative paths and also reads the reviewed explicit mappings in
`scripts/ci/tier-duplicatie-mapping.txt`. The KNVB repositories are paired there because both query
the same region, season, date range and match day types, then use the shared pure free-Saturday
selector. `check-codekwaliteit.test.sh` has a synthetic mapped-pair fixture that must push the guard
over its test ceiling. The production ceiling is not raised: the mapped pair (+9) is offset by
moving the tier-identical KNVB calendar PDF reader to `Planner.Shared` (-32).

The KNVB contract filter is `FullyQualifiedName~KnvbKalenderRepositoryIntegrationTests` in
`FunctionApp.Tests` and `FunctionApp.Postgres.Tests`. The SQL Server KNVB filter is not included in
the current SQL Server integration-test filter in `.github/workflows/build.yml`; a green CI run
therefore does not verify this suite. Run it against an owned disposable container with
`SQLSERVER_TEST_CONNECTION_STRING` plus `SqlConnectionString`; both must resolve to the same SQL
Server instance and catalog. The SQL Server test catalog must use case-insensitive default
comparison behavior; the fixture checks this with a database-default equality probe instead of
requiring a particular collation name. The native day-type comparison regression exercises that
behavior. This is a disposable-test requirement only; the production schema does not pin a
collation. Prepare SQL Server using the canonical postdeploy script twice; prepare Postgres using
`Database.Postgres.Cli` and `POSTGRES_TEST_CONNECTION_STRING`. Both suites contain six baseline
cases and one native-comparison regression. Postgres rejects lowercase and trailing-space day types
through its existing CHECK. Do not normalize those values or repeat the native query's
day-type/range/order rules in shared code. No database environment means skipped tests, not
successful integration verification.

The mapping guard currently inventories tracked paths with newline separation. The independent
#1810 source-inventory work must retain this reviewed mapping and its negative fixtures when
integrated; this slice does not claim untracked-path or NUL-safe source coverage.


## CI-shellscripts lokaal draaien (`scripts/ci/*.sh`, #1155)

De **bestandsguards** die `build.yml` als `bash scripts/ci/<naam>.sh` uitvoert, draaien ook
lokaal — zonder database, zonder secrets — en horen op macOS met de standaard `/bin/bash` 3.2 en
BSD grep/sed/awk **hetzelfde resultaat** te geven als op de Linux-CI-runner (bash 5, GNU tools).
De twee **databaseguards** uit #1220 staan in een eigen sectie hieronder: die hebben wél een
draaiende database nodig.

> **Het volledige, bewaakte register van guards staat in
> [ARCHITECTUUR-CODEKWALITEIT.md](ARCHITECTUUR-CODEKWALITEIT.md)** — `scripts/ci/check-regelregister.sh`
> laat de build falen zodra een guard in `scripts/ci/` daar ontbreekt of niet in een workflow wordt
> aangeroepen. De tabel hieronder is een selectie van de guards die je het vaakst lokaal draait, geen
> uitputtende lijst; ga voor volledigheid altijd naar het register.

| Script | Bewaakt |
|---|---|
| `check-path-casing.sh` | Padverwijzingen in ps1/psm1/md/yml/yaml/csproj matchen exact de casing van het getrackte bestand (#825) |
| `check-tier-duplicatie.test.sh` | A temporary Git repository proves that new nonignored C# source pairs are measured before and after staging, while ignored output is excluded (#1810) |
| `check-postgres-identifier-casing.sh` | Identifiers in `Database.Postgres/migrations/*.sql` zijn lowercase snake_case, nooit gequote of PascalCase (#864) |
| `check-postgres-table-coverage.sh` | Elke SQL Server-tabel heeft een Postgres-tegenhanger of een gemotiveerde uitzondering (#864) |
| `check-postgres-column-coverage.sh` | Idem op kolomniveau (#864) |
| `check-postgres-procedure-view-coverage.sh` | Elke procedure/view heeft een aanwijsbare C#-tegenhanger of uitzondering (#864) |
| `check-theme-variables.sh` | Elke `var(--theme-…)` in `app.css` is gedefinieerd, en elke themakleur heeft een `-light`- en `-dark`-variant plus een regel in het `:root[data-theme="dark"]`-blok (#1255) |
| `check-theme-js-contract.js` | `theme.js` vertaalt elke camelCase-sleutel van `ThemeService` naar precies de CSS-variabele die `app.css` definieert, en weigert ongeldige sleutels/waarden. Draait met Node en een DOM-stub, zonder browser (#1256) |

```bash
# Vanuit de repo-root, met de standaard macOS-bash (bewust niet de Homebrew-bash):
/bin/bash scripts/ci/check-tier-duplicatie.test.sh
/bin/bash scripts/ci/check-path-casing.sh
/bin/bash scripts/ci/check-postgres-identifier-casing.sh
/bin/bash scripts/ci/check-theme-variables.sh
node scripts/ci/check-theme-js-contract.js
/bin/bash scripts/ci/check-postgres-table-coverage.sh
/bin/bash scripts/ci/check-postgres-column-coverage.sh
/bin/bash scripts/ci/check-postgres-procedure-view-coverage.sh
```

Tot #1155 faalden drie van de toenmalige vier lokaal (`declare: -A: invalid option`, `mapfile: command not
found`), zodat de AGENTS.md-regel "lokaal verifiëren vóór een push" voor deze guards alleen met
Homebrew-bash én GNU grep vooraan in `PATH` haalbaar was. De scripts gebruiken nu uitsluitend
bash-3.2- en POSIX-constructies. De regels daarvoor staan hieronder — dit is de bron, `AGENTS.md`
bevat alleen een samenvatting.

### Portabiliteitsregels voor `scripts/ci/*.sh` en git-hooks (Windows én macOS, #800, #1155, #1090)

- **bash 3.2 (de standaard `/bin/bash` van macOS).** Geen `declare -A` (associatieve arrays), geen
  `mapfile`/`readarray`, geen `${var,,}`/`${var^^}` en geen GNU-only `sed`-vlag `I`. Gebruik in plaats
  daarvan een newline-gescheiden string met `grep -qxF` als set, een POSIX-awk-array voor lookups, een
  `while read`-lus in plaats van `mapfile`, en `tr '[:upper:]' '[:lower:]'` voor lowercase.
- **Een lege array uitlezen onder `set -u`** (`"${arr[@]}"`) is in bash 3.2 een "unbound
  variable"-fout. Schrijf `${arr[@]+"${arr[@]}"}`.
- **Geen `grep -P`.** De BSD-grep van macOS kent geen PCRE; gebruik `grep -E`. Dit is extra riskant in
  de hooks, waar een `|| true` de fout stil maakt.
- **`\s` en `\d` buiten een bracket-expressie werken in BSD-grep `-E`** (`[Pp]assword\s*=`), **maar
  binnen niet**: POSIX-bracket-expressies interpreteren `\` niet speciaal, dus `[^;'"`\s<>{}]` sluit
  letterlijk de tekens `\` en `s` uit. Gebruik binnen een bracket-expressie altijd de POSIX-klasse
  `[:space:]` (`[^;'"`[:space:]<>{}]`); die werkt identiek op BSD-grep, GNU grep en `git grep`. Dit liet de
  pre-commit/pre-push-hook een testwaarde als `Password=<testwaarde>` stilzwijgend doorlaten op macOS
  terwijl dezelfde regex op Linux/CI wél blokkeerde (#1090).
- **Git-hooks moeten de executable-bit hebben** (`git update-index --chmod=+x`); git slaat een
  niet-executable hook op macOS stilzwijgend over, waarna de secrets- en AVG-scan niet draait.
- **De lokale patroonconfiguratie moet minstens één geldige regel bevatten.** Lege regels, regels
  met alleen spaties/tabs en commentaarregels (ook ingesprongen) tellen niet mee. Beide hooks
  blokkeren een ontbrekend, uitsluitend leeg/commentaar of ongeldig patroonbestand. Draai
  `bash scripts/ci/test-git-hooks.sh` om de echte hooks in tijdelijke repositories te toetsen;
  dezelfde test draait in de Build-workflow vóór de applicatiebuilds (#1810).
- **Test lokaal met `/bin/bash scripts/ci/<script>.sh`**; het resultaat moet identiek zijn aan de
  Linux-CI-runner.

Wil je de CI-runner exact nabootsen, dan kan dat in een container:

```bash
docker run --rm -v "$PWD":/w -w /w mcr.microsoft.com/dotnet/sdk:9.0 \
  bash -c 'git config --global --add safe.directory /w && bash scripts/ci/check-path-casing.sh'
```

---

## Opstartcontrole van de Functions-host (`scripts/ci/check-host-opstart.sh`, #2015)

Build, unittests en integratietests kunnen groen zijn terwijl de app niet opstart: bij Dependabot-PR
#2008 (`Microsoft.Azure.Functions.Worker.Extensions.Storage.Queues` 5.5.6) stierf een host ouder dan
4.1055 bij het opstarten op `Could not load file or assembly 'System.Memory.Data, Version=10.0.0.3'`
en indexeerde hij 0 functies, zonder dat één CI-job iets zag. Dit script start de gebouwde
`FunctionApp.Postgres` echt (`func start --no-build`) en faalt als hij niet opkomt of niet opblijft.
Hergebruikt uit #851/#909: de aanpak "host puur via omgevingsvariabelen, geen `local.settings.json`".

```bash
# Lokaal: eigen wegwerp-Postgres en eigen Azurite op EIGEN poorten (nooit de gedeelde debugomgeving),
# vrije hostpoort. De Azurite-ontwikkelsleutel is de publieke standaardsleutel uit de Azurite-
# documentatie (README van Azure/Azurite, "Default Storage Account"); zet hem zelf in AZURITE_SLEUTEL.
export HOST_OPSTART_PG_POORT=<pg-poort> HOST_OPSTART_PG_DATABASE=<db> HOST_OPSTART_PG_GEBRUIKER=<user>
export HOST_OPSTART_PG_WACHTWOORD="$PG_WACHTWOORD"            # bv. openssl rand -hex 16
export HOST_OPSTART_AZURITE_BLOB_POORT=<blob> HOST_OPSTART_AZURITE_QUEUE_POORT=<queue> HOST_OPSTART_AZURITE_TABLE_POORT=<table>
export HOST_OPSTART_AZURITE_SLEUTEL="$AZURITE_SLEUTEL"
unset POSTGRES_CONNECTION_STRING AzureWebJobsStorage           # een geërfde reeks wordt geweigerd
bash scripts/ci/check-host-opstart.sh --valideer-verbindingen  # alleen de controle van de onderdelen
dotnet build FunctionApp.Postgres/FunctionApp.Postgres.csproj -c Release
bash scripts/ci/check-host-opstart.sh FunctionApp.Postgres/bin/Release/net10.0 <host-poort>
bash scripts/ci/check-host-opstart.test.sh    # zelftest met een nep-host, zonder echte host
```

Geslaagd betekent alles tegelijk: `/api/health` HTTP 200 binnen de deadline met `version` gelijk aan
`<Version>` in `FunctionApp.Postgres.csproj`; na `HOST_OPSTART_NAWACHT` (standaard 8 s) leeft het
hostproces nog en geeft `/api/health` opnieuw 200 met die versie; het hostlog kondigt minstens
`HOST_OPSTART_MIN_FUNCTIES` (standaard 80) functies aan, waaronder een `queueTrigger`- en een HTTP-functie,
en meldt `PostgresFetchAndStoreApiData` en `ProcessIncomingEmails` als disabled zonder dat ze draaien; en
het log bevat geen `Could not load file or assembly`, `TypeLoadException`, `MissingMethodException`,
`A host error has occurred`, `Error indexing method`, `failed indexing`, `function is in error`
(functie in foutstatus, ook gebruikt door `Test-PostgresTier.ps1`), `was unable to start.` of
`Retrying to start listener for function` (listener die niet startte). Exit 0 geslaagd, 1 controle
gefaald, 2 aanroep of voorwaarde onjuist (de host is dan niet gestart).

**Grenzen van deze rooktest.** Hij ziet alleen wat bij het opstarten en binnen de nawacht gebeurt. Een
functie die stil uit het overzicht verdwijnt terwijl het aantal boven de ondergrens blijft, of een listener
die pas na de nawacht faalt, valt erbuiten. `HOST_OPSTART_TIMEOUT` (standaard 150 s) is een harde
deadline voor de wachtfase op health, ook per verzoek; het script meldt de gemeten duur van die fase. De
hele opdracht duurt daarnaast nog de voorbereiding (kopie van de uitvoermap), de nawacht, ten hoogste 5 s
voor het tweede health-verzoek en ten hoogste 10 s voor het stoppen van de host. De hoststart wordt niet
herhaald.

**Bestemmingen: gebouwd, niet gevalideerd.** Het script accepteert geen verbindingsreeks van de aanroeper
(`POSTGRES_CONNECTION_STRING` of `AzureWebJobsStorage` in de omgeving: exit 2). Het bouwt zelf één
canonieke reeks per dienst met een letterlijk `127.0.0.1` (`scripts/ci/lib/host-opstart-verbindingen.sh`):
`Host=127.0.0.1;Port=…;Database=…;Username=…;Password=…` en, voor eigen Azurite-poorten,
`AccountName=devstoreaccount1` met de sleutel en expliciete `BlobEndpoint`/`QueueEndpoint`/`TableEndpoint`
op `http://127.0.0.1:<poort>/devstoreaccount1`, zonder `DefaultEndpointsProtocol` (dus geen afgeleide
eindpunten). Elk onderdeel wordt per tekenklasse gecontroleerd, zodat geen invoer een scheidingsteken of
tweede sleutel kan toevoegen: poorten numeriek 1-65535, database en gebruiker `[A-Za-z0-9_]`,
wachtwoord `[A-Za-z0-9._~+/-]`, sleutel base64. Deze vorm staat vast in
`scripts/ci/lib/host-opstart-canoniek.verwacht.txt`: de zelftest eist dat `--toon-canoniek` exact dat
bestand geeft, en `FunctionApp.Postgres.Tests/HostOpstartCanoniekeBestemmingenTests.cs` bouwt er de echte
clients uit (Npgsql via `PostgresDatabaseConfig`, `QueueServiceClient`/`TableServiceClient` en
`OpslagVerbinding`) en eist 127.0.0.1 met de verwachte poort per dienst, zonder verbinding. Een blobclient
zit niet in de app; die dienst gebruikt alleen de host, met het eindpunt uit dezelfde reeks.

De standaardpoorten zijn op een ontwikkelmachine die van de gedeelde debugomgeving: Postgres 5432 en
Azurite 10000-10002 (waarvan de queue-listener berichten uit de gedeelde wachtrij zou afhandelen). Zonder
Azurite-poorten gebruikt het script de standaardpoorten met `UseDevelopmentStorage=true`. Beide mogen
alleen onder GitHub Actions (`GITHUB_ACTIONS=true`, eigen services van de job) of met
`HOST_OPSTART_STANDAARD_POSTGRES_IS_EIGEN=true` resp. `HOST_OPSTART_STANDAARD_AZURITE_IS_EIGEN=true`.
Verder weigert het script `AllowExternalIntegrations=true`, een gezette `WEBSITE_SITE_NAME` en een
hostpoort die al in gebruik is.

**Offline en zonder geheimen.** De host start met `env -i` en een minimale omgeving:
`AllowExternalIntegrations=false` en `LOCAL_AUTH_BYPASS=false` (samen met een ontbrekende
`WEBSITE_SITE_NAME` maakt dat `EgressGuard.ExternalIntegrationsAllowed()` onwaar), geen Sportlink-, Graph- of
AI-instellingen, een eigen lege `HOME`, en `AZURE_FUNCTIONS_ENVIRONMENT`/`DOTNET_ENVIRONMENT` vast op
`Development` (de standaard van `func start`). Hij start vanuit een tijdelijke **kopie** van de uitvoermap;
lokale configuratie wordt tijdens het kopiëren overgeslagen (`tar --exclude`, op elke diepte) en staat dus
op geen enkel moment in de app-map: `local.settings.json` (Core Tools leest die uit zijn werkmap, en de
csproj kopieert hem naar de uitvoer), `appsettings*.json` (de worker gebruikt
`FunctionsApplication.CreateBuilder`, een `HostApplicationBuilder` met de standaardbronnen: `appsettings.json`
en `appsettings.<omgeving>.json` uit de werkmap, met `AZURE_FUNCTIONS_ENVIRONMENT` als omgeving),
`secrets.json`, `.env*` en `*.user`. Een harde controle daarna weigert als er toch iets staat, en een
getrackt `FunctionApp.Postgres/appsettings*.json` laat het script weigeren tot de uitsluiting bewust is
aangepast. Het origineel blijft onaangeroerd. In de kopie vindt Core Tools ook geen csproj in de
bovenliggende mappen om user secrets te laden (het hostlog meldt "Skipping user secrets file
configuration"); het project heeft ook geen `UserSecretsId`. De poortproef en beide health-verzoeken gaan
direct naar 127.0.0.1: `curl -q` (geen `.curlrc`), `--noproxy '*'` en zonder proxyvariabelen, zonder
redirects. De sync- en e-mailtimer staan uit via de app setting `AzureWebJobs_<naam>_Disabled=true` (de
underscorevorm van `AzureWebJobs.<naam>.Disabled`; de WebJobs-SDK leest beide) met een schema van elke
5 seconden, zodat een niet-werkende uitschakeling binnen de nawacht zichtbaar wordt. De overige timers
hebben vaste schema's en zijn offline onschadelijk: de Sportlink-timers stoppen op `EgressGuard`, de
databasemonitor heeft zonder Graph-configuratie geen mailservice, de opruimtimers werken op de
wegwerpdatabase. Het script print nooit omgevingsvariabelen of connectionstrings (`--toon-canoniek` gebruikt
vaste plaatshouders); het logfragment bij falen wordt van wachtwoord- en sleutelwaarden ontdaan.

Een health-antwoord telt alleen als het verzoek volledig slaagt (curl-exit 0) én het hele antwoord geldig JSON is met een tekstveld `version`; een overdracht die na de headers afbreekt is geen antwoord, ook niet als de statuscode al 200 was (vereist `python3`). Poorten worden vóór elke controle genormaliseerd naar hun decimale waarde (`05432` is `5432`), en diezelfde waarde gaat de verbinding in: zo kan een voorloopnul de weigering van de gedeelde standaardpoorten niet omzeilen.

**CI.** Stappen aan het eind van de job `fresh-db-postgres` in `build.yml`, dus onderdeel van de
verzamelcheck `Build FunctionApp + BlazorAdmin`: Core Tools exact `4.17.0` als officieel release-archief,
gecontroleerd tegen een vastgepinde SHA-256 (de versie bepaalt de hostversie, 4.1055.300; verhoog pin en
hash samen met de extensieversies), Azurite `3.38.0` op digest vastgepind, een eigen database
`sportlink_ci_hostcheck` (nooit gedeeld met de testsuites of de app), dan het script met de
Postgres-onderdelen en zonder Azurite-poorten. De zelftest `check-host-opstart.test.sh` draait in
`repo-guards`, de .NET-test in de gewone teststap van `FunctionApp.Postgres.Tests`. Beide scripts staan in
het regelregister van [ARCHITECTUUR-CODEKWALITEIT.md](ARCHITECTUUR-CODEKWALITEIT.md). De SQL Server-tier
valt buiten deze controle.

## CI-databaseguards (`scripts/ci/check-rls-enabled.sh`, `check-splinter-lints.sh`, #1220)

Deze twee draaien in de job `fresh-db-postgres` van `build.yml`, ná het toepassen van de migraties.
Anders dan de vier guards hierboven stellen ze een vraag over de **toestand van de database**, niet
over de inhoud van bestanden — een tabel kan in migratie 012 zijn aangemaakt en pas in 021 RLS
hebben gekregen, dus een grep over de migratiemap kan dit niet beantwoorden.

| Script | Bewaakt | Faalt op |
|---|---|---|
| `check-rls-enabled.sh` | Elke tabel in `public`/`avg`/`planner`/`his`/`stg` heeft `relrowsecurity` (AGENTS.md, Supabase #1198; `his`/`stg` sinds #1698, CI na `--ensure-his-tables`) | Eén of meer tabellen zonder RLS, met de exacte `ALTER TABLE`-regel als oplossing in de uitvoer |
| `check-splinter-lints.sh` | Supabase's eigen linter (splinter), vastgepind op commit-SHA + SHA-256 | `rls_disabled_in_public`, `policy_exists_rls_disabled`, `security_definer_view`, `function_search_path_mutable`, `duplicate_index` |

De negatieve CI-proef zet RLS uit op `his.matches` in de wegwerpdatabase en verwacht
exitcode 1 met precies die tabel als overtreding. De verwachte afwijzing staat in de joblog.
Een afwijkende guard-uitkomst of een mislukte controle vóór de proef of na herstel maakt de job rood.

Verbinding via de standaard libpq-variabelen — **niet** via `POSTGRES_CONNECTION_STRING`, want dat
is de Npgsql-keyword-vorm die `psql` niet begrijpt:

```bash
# Tegen de lokale docker-compose-database:
PGHOST=localhost PGUSER="$POSTGRES_USER" PGPASSWORD="$POSTGRES_PASSWORD" PGDATABASE=sportlink \
  /bin/bash scripts/ci/check-rls-enabled.sh

PGHOST=localhost PGUSER="$POSTGRES_USER" PGPASSWORD="$POSTGRES_PASSWORD" PGDATABASE=sportlink \
  /bin/bash scripts/ci/check-splinter-lints.sh
```

### Twee dingen die je lokaal zult zien en die géén fout zijn

**1. De RLS-guard kan lokaal niet falen als je database uit een productiedump komt.** Zo'n dump
bevat Supabase's event-trigger `ensure_rls` (→ `public.rls_auto_enable()`, §66), die op élke
`CREATE TABLE` automatisch RLS aanzet. Een negatieve test is daar dus zinloos — de tabel krijgt RLS
voordat de guard kijkt. Controleren:

```sql
SELECT evtname, evtfoid::regproc FROM pg_event_trigger ORDER BY 1;
```

Staat `ensure_rls` in die lijst, gebruik dan een **verse** container om te bewijzen dat de guard
werkt — exact wat CI doet:

```bash
PG_WACHTWOORD="$(openssl rand -hex 16)"  # willekeurig per run, nergens opgeslagen
docker run -d --name rlsguardtest -e POSTGRES_USER=citest \
  -e POSTGRES_PASSWORD="$PG_WACHTWOORD" -e POSTGRES_DB=citest -p 55432:5432 postgres:17
POSTGRES_CONNECTION_STRING="Host=localhost;Port=55432;Username=citest;Password=$PG_WACHTWOORD;Database=citest" \
  dotnet run --project Database.Postgres.Cli/Database.Postgres.Cli.csproj -c Release -- Database.Postgres/migrations
# ... guards draaien ...
docker rm -f rlsguardtest
```

**2. `check-splinter-lints.sh` maakt de rollen `anon` en `authenticated` aan.** Dat is geen
testopstelling maar de les van §67 in code: die rollen bestaan alleen in Supabase, waardoor
grant-gebaseerde controles lokaal en in CI stille no-ops waren — precies waardoor migratie 022
lokaal slaagde zonder het productiegat te dichten. Splinter weigert zonder die rollen zelfs te
starten (`role "anon" does not exist`).

## Supabase-advisorscripts (`fetch-supabase-advisors.sh`, `supabase-advisors-report.sh`, #1221)

Deze twee draaien niet tegen een database maar tegen de **Supabase Management API**, en worden
aangeroepen door `.github/workflows/supabase-advisors.yml`. Ze staan los van elkaar zodat elk één
ding doet: ophalen en filteren, dan vergelijken en rapporteren. Geen van beide praat met GitHub —
dat doet de workflow.

| Script | Doet | Faalt op |
|---|---|---|
| `fetch-supabase-advisors.sh <uit.json>` | Haalt Security- en Performance Advisor op, filtert op ERROR/WARN + EXTERNAL, redactie-gate over de ruwe data | Ontbrekend secret, niet-200, onverwachte responsevorm, bevinding zonder `cache_key`, identificerende waarde in de uitvoer |
| `supabase-advisors-report.sh <adv.json> <baseline.json> <body.md>` | Vergelijkt met de baseline op `cache_key`, schrijft de issue-tekst en `<body.md>.count` | Baseline zonder `.geaccepteerd`-array, een regel zonder `reden`, identificerende waarde in de issue-tekst |

### Lokaal draaien

`supabase-advisors-report.sh` heeft geen netwerk en geen secrets nodig — voer hem uit op een
zelfgemaakt JSON-bestand om de rapportagelogica te testen:

```bash
cat > /tmp/adv.json <<'EOF'
[{"categorie":"security","name":"rls_disabled_in_public","level":"ERROR",
  "title":"RLS Disabled","detail":"Table x is public","remediation":"https://x",
  "cache_key":"testsleutel"}]
EOF
/bin/bash scripts/ci/supabase-advisors-report.sh /tmp/adv.json \
  .github/supabase-advisors-baseline.json /tmp/body.md
cat /tmp/body.md
```

`fetch-supabase-advisors.sh` heeft wél `SUPABASE_ACCESS_TOKEN` en `SUPABASE_PROJECT_REF` nodig. Zet
die alleen in je shell-omgeving, nooit in een bestand in de repository.

### De meldketen verifiëren terwijl er niets mis is

Dit is het lastige deel van elke meldketen: zolang er niets te melden valt, blijft het meldpad
ongetest — en een meldketen die nooit heeft gemeld is geen geverifieerde meldketen. Daarvoor bestaat
`ADVISOR_TESTLINT` (in de workflow: de `testlint`-input). Die vervangt het ERROR/WARN-filter door
precies één lint, zodat er gegarandeerd bevindingen zijn:

```bash
gh workflow run supabase-advisors.yml -f testlint=no_primary_key
```

De run maakt dan een echt issue aan. Sluit dat daarna, met een korte toelichting dat het een
verificatie was. De redactie-gates draaien bij zo'n run onverkort door — alleen de selectie
verandert, nooit de veiligheidscontroles.

---

### Wat de splinter-gate bewust NIET laat falen

`unindexed_foreign_keys`, `unused_index`, `table_bloat`, `no_primary_key` en
`rls_enabled_no_policy` worden alleen informatief geteld. De eerste vier hangen af van
gebruikspatronen of statistieken die een verse database niet heeft; `rls_enabled_no_policy` gaat op
alle 29 tabellen af omdat RLS-zonder-policies onze architectuur ís (#1198). De volledige motivatie
per lint staat in de kop van het script. Deze lints horen bij de dagelijkse advisorcontrole tegen
productie (#1221).

---

## CI: schema-drift guard (`.github/workflows/build.yml`)

> Toegevoegd bij #595/#599.

De deploy-pipeline publiceert **geen dacpac** — de `db-migrate`-job runt uitsluitend
`Database/Script.PostDeployment1.sql`. Elk object uit het DB-project moet daarom óók idempotent in
dat script staan, anders ontbreekt het op een verse deploy en falen functies met
`Invalid object name`.

Dat ging structureel mis: **12 objecten** stonden alleen in het DB-project — waaronder alle vier de
ETL-procedures (`sp_CreateTargetTableFromSource`, `sp_MergeStgToHis`, `sp_UpdateSeasonTable` (inmiddels opgeruimd, #1747),
`sp_CreateDateTable`), de stuurtabel `mta.source_target_mapping` (inclusief de seed-rijen, die alleen
als SQL-comment bestonden), `dbo.Season`, de drie `pub`-views, `avg.ImportLog`,
`planner.HerplanVerzoeken` en `dbo.Zonsondergang`.

De job `build` controleert nu op elke PR dat elke `CREATE TABLE` / `CREATE PROCEDURE` / `CREATE VIEW`
uit `Database/**` voorkomt in het PostDeployment-script. Voegt iemand een object toe zonder guard,
dan faalt de PR.

**Bewuste uitzonderingen** (allowlist in de workflow, met reden):

| Object | Waarom uitgezonderd |
|---|---|
| `stg.teams`, `stg.matches`, `stg.matchdetails` | Dynamisch aangemaakt door `FunctionApp/CreateTable.cs` op basis van het actuele Sportlink API-schema |
| `dbo.DateTable` | Aangemaakt (DROP + CREATE) door `dbo.sp_CreateDateTable`, die zelf wél in PostDeployment staat |

**Bij een nieuw database-object:** voeg een `IF NOT EXISTS ... CREATE TABLE`-guard toe voor tabellen,
of `CREATE OR ALTER` voor procedures en views. Houd de definitie gelijk aan het bronbestand onder
`Database/`.

> **Nog open:** een echte `SqlPackage /Action:Publish` in de pipeline zou dit dubbel onderhoud
> overbodig maken. Dat is bewust niet in deze wijziging meegenomen — een schema-publish tegen de
> live Free-tier database kan destructieve ALTER/DROP-operaties uitvoeren en vraagt een expliciete
> afweging van de eigenaar. Zie #595.

### Lokaal narekenen

Tegen de lokale Docker-container (identiek op Windows en macOS, zie DEVELOPER-SETUP.md sectie
4.1) met een database die al meerdere clubs bevat. Voer het PostDeployment-script twee keer uit —
idempotentie-fouten worden pas bij de tweede run zichtbaar (#564):

```powershell
$env:SQLCMDPASSWORD = '<zelfde-wachtwoord-als-MSSQL_SA_PASSWORD>'
sqlcmd -S localhost,1433 -U sa -d SportlinkSqlDb -C -i Database/Script.PostDeployment1.sql -b
sqlcmd -S localhost,1433 -U sa -d SportlinkSqlDb -C -i Database/Script.PostDeployment1.sql -b
```

Alleen parsen is niet genoeg: batch-binding-fouten (Msg 207/1911) en `Msg 512` verschijnen pas bij
echte uitvoering.

## GitHub-installatietokenpatronen (offline)

`python3 scripts/ci/test-github-token-formats.py` vereist Gitleaks op PATH en faalt als dat
ontbreekt. Controleert met uitsluitend onbruikbare waarden in geheugen het hooktemplate en
de repository-Gitleaksconfiguratie: opaque, stateless en langere tokens, negatieve gevallen en
teruggezette oude patronen. Geen tokenwaarden of scanner-rapporten in de uitvoer. Exit 0 betekent
dat deze patrooncontroles slagen; geen bewijs voor live GitHub App-authenticatie of volledige
hookuitvoering. De grep-controle gebruikt dezelfde hoofdletterongevoelige vlag als de hooks. Dezelfde
controle draait in de `gitleaks`-job van `security-scan.yml`, na installatie van Gitleaks door
de bestaande action. Een aanvullende CI-stap controleert het door GitHub uitgegeven
workflow-token via alleen `GET /rate_limit`; behandelt het token als opaque en meldt alleen succes, nooit het token
of de responsebody. Dit forceert geen formaat en vervangt de enabled/disabled-test met eigen
App-authenticatie niet. Lokale eigen hookpatronen blijven behouden bij een template-update
([DEVELOPER-SETUP.md](DEVELOPER-SETUP.md#32-gevoelige-patronen-configureren)).


### Beveiligings- en automatiseringsregressies (zie issue #1810)

`bash scripts/ci/check-security-patterns.test.sh` gebruikt uitsluitend synthetische patronen.
De placeholdertest bewijst eerst een treffer in een getrackt bestand en daarna de uitsluiting.
`REQUIRE_CLUB_EXTRA_PATTERNS=true` maakt actieve privéconfiguratie verplicht. De Security Scan zet
dit alleen bij een niet-fork `push` naar `refs/heads/main`; deze controle vindt dus na de merge
plaats en beschermt de PR niet vooraf. Ontbrekende configuratie of een ongeldig patroon maakt de
Security Gate op `main` rood. De deployworkflow voert dezelfde private scan bovendien uit in de
voorafgaande `deploy-ref-guard` op niet-fork `main`, ook bij een handmatige dispatch. Daardoor
beginnen build, migratie en deployment pas nadat de scan is geslaagd. Voor alle andere Security
Scan-events wordt de private controle expliciet als niet van toepassing gemeld. De algemene
structurele infrastructuurcontrole en overige Security Scan-jobs blijven actief. Lokaal blijft
ontbrekende optionele configuratie een expliciete overslag. CRLF-regels worden vóór
patroonverwerking genormaliseerd.
Scanneruitvoer bevat uitsluitend klasse/aantal of een vaste foutmelding, nooit vindplaatsen.

`node .github/scripts/issue-status.test.js` controleert ook dat een mislukte permissie-aanroep
waarschuwt zonder API-details te publiceren. Alleen de door GitHub aangeleverde combinatie
`dependabot[bot]` met type `Bot` krijgt op een branch van dezelfde repository een vrijstelling;
forks, andere bots en ontbrekende identiteit vallen onder de gewone vertrouwenscontrole.
Na merge blijft verificatie van een echte PR-statusrun met het workflowtoken nodig.

`bash scripts/ci/test-git-hooks.sh` test echte hooks met een vervangende Gitleaks-CLI en bewijst
zo het aanroepcontract en het commitbereik; dit is geen integratietest van Gitleaks zelf.
Push bij voorkeur via een benoemde remote. Bij een URL kan de veilige terugval een ruimere
historiescan opleveren. De scan per commit blijft behouden om tussentijds verwijderde waarden
te detecteren; Windows-doorlooptijd is niet gemeten.

De tierduplicatieguard telt bewust ook niet-genegeerde, ongetrackte bronbestanden mee.
Daardoor verandert staging de meting niet. Een schone CI-checkout heeft zulke lokale extra
bestanden niet; een lokaal verschil vraagt controle van de lokale broninventaris, geen ruimer plafond.
Het advisorrapport sorteert ERROR, WARN, INFO, OTHER en geeft alleen vaste veilige vervolginstructies.

## Planning vooruitladen (#1994)

`browsercheck-planning-voorladen.cjs` draait tegen een eigen Development-Blazor op een vrije localhost-poort.
Alle API-verkeer wordt met synthetische antwoorden onderschept; extern verkeer wordt geweigerd.
De controle houdt de hercontrole van een vooraf geladen zaterdag bewust tegen, meet wanneer de kopie zichtbaar is,
geeft daarna de nieuwe stand vrij en controleert instellingen, foutbanner en browserconsole.

```bash
NODE_PATH=<map-met-playwright> node scripts/dev/browsercheck-planning-voorladen.cjs http://localhost:55294
```

Dit is bewijs van het UI-laadpad, geen meting tegen Sportlink of productie. De store-integratietests draaien alleen
met expliciet ingestelde `POSTGRES_TEST_CONNECTION_STRING` of `SQLSERVER_TEST_CONNECTION_STRING` tegen een eigen testdatabase.
