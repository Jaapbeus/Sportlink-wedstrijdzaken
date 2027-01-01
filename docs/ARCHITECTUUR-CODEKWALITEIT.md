# Codekwaliteit — strikte regels met een exit-code

> Vastgelegd naar aanleiding van **#1248** (thema-logica woordelijk gedupliceerd over twee
> database-tiers) en **#1252** (de platformafhankelijke bug die daardoor maandenlang onzichtbaar
> bleef). Dit document is de bron voor alle codekwaliteitsregels in dit project. AGENTS.md vat ze
> samen en verwijst hierheen; AGENTS.md is de enige bron van de agentinstructies (#1579).

---

## 1. Wat er misging

`FunctionApp/Admin/AdminThemeFunction.cs` en `FunctionApp.Postgres/Admin/AdminThemeFunction.cs`
bevatten dezelfde regex-set voor kleur-, favicon- en logo-extractie, dezelfde hexvalidatie, dezelfde
SSRF-allowlist-orkestratie en dezelfde standaardkleuren. Het enige echte verschil was de
databaseclient en de kolomnaam-casing.

De duplicatie ontstond op 2026-08-30 in de Postgres-poort (#887, PR #897), drie maanden nadat de
oorspronkelijke thema-functie was gebouwd (#325). In het nieuwe bestand stond vanaf de eerste
commit letterlijk:

> *"De HTML-scraping/SSRF-allowlist-logica in `Extract` is ongewijzigd gekopieerd — die is
> databasetier-onafhankelijk."*

**De kopie was dus bewust, gedocumenteerd en zichtbaar voor iedere reviewer.** Ze werd niet
tegengehouden. Dat is de eigenlijke vraag die dit document beantwoordt: niet "hoe kon iemand dit
missen", maar "waarom was er geen grond om het af te wijzen".

### Wat het kostte

De prijs kwam bij #1252 binnen. `ResolveUrl` gebruikte `Uri.TryCreate(url, UriKind.Absolute, …)`
als test voor "is dit een absolute URL". Op Unix parseert `"/favicon.ico"` daarmee **succesvol**,
als `file:`-URI; op Windows niet. De relatieve tak was daardoor onbereikbaar, en élke
root-relatieve verwijzing gaf `null`. De Function App draaide toen op een Linux Consumption Plan (nu Linux Flex Consumption) en de
ontwikkelmachine is macOS — beide Unix. Favicon- en logo-extractie heeft dus **nooit gewerkt**,
vanaf #325 in mei. Zonder foutmelding: de beheerder zag "geen logo gevonden", niet te
onderscheiden van een site zonder logo.

De bug zat in beide kopieën, en in geen van beide een test.

---

## 2. Root cause — vijf lagen

**1. De tier-regel werd breder gelezen dan hij is.** CLAUDE.md zegt: *"Eén tier per
club-deployment, nooit een gedeelde C#-providerabstractie. […] nooit een runtime-switch in gedeelde
code."* Dat verbiedt één interface met `SqlConnection`/`NpgsqlConnection` achter een schakelaar. Het
zegt niets over pure, tier-onafhankelijke logica — `ARCHITECTUUR-DATABASE-TIERS.md` §2 staat het
delen daarvan expliciet toe. In de praktijk werd de regel toegepast op het *hele bestand*.

**2. De opdracht liet de vraag niet toe.** De scope van #887 was "vertaal de zestien
admin-endpointparen 1-op-1 naar de Postgres-tier". Binnen die formulering is "welk deel hiervan
hoort eigenlijk in `Planner.Shared`?" geen deelvraag maar scope-uitbreiding. Een agent die zijn
opdracht netjes uitvoert, dupliceert.

**3. Niets mat het.** Er bestond geen enkele controle op duplicatie, bestandsgrootte,
methodelengte, complexiteit of tier-drift. De CI bewaakte de databasekant wél
(`check-postgres-table-coverage.sh` en twee zusterscripts), de C#-kant niet.

**4. Geen test, dus geen signaal.** De thema-logica had nul tests tot #1248 er zelf tests bij
schreef. Een fout die stilzwijgend `null` teruggeeft, meldt zich niet.

**5. En daaronder, de eigenlijke oorzaak: proza is geen controle.** Dit patroon is in dit project
al vastgelegd voor security-regressies. Elke regel die hier standhoudt, heeft een exit-code. Elke
regel die alleen in CLAUDE.md staat, wordt gevolgd zolang het uitkomt — en dat is bij een
1-op-1-poort precies niet.

### Dit was de vierde keer

| Issue | Wat er gedupliceerd was | Hoe het aan het licht kwam |
|---|---|---|
| #692 → #889 | Teamnaam-normalisatie | Bij de Postgres-poort; daarna naar `Planner.Shared` |
| #1130 | `SsrfProtection`, `ReplyPolicy`, feedbackkern | Externe reviewronde (#1107), weken later |
| #1122 | Zes kopieën van de Sportlink-toggle-check, drie van de statusvertaling | Reviewronde na epic #986 |
| #1248 | Volledige thema-logica | Toevallig, tijdens onderzoek voor epic #1249 |

Vier keer hetzelfde mechanisme: **kopiëren bij de poort, centraliseren bij een latere review.**
Dat is geen reeks incidenten meer, dat is het normale gedrag van het systeem.

### Waarom dit bij AI-ondersteund ontwikkelen harder groeit

Kopiëren is voor een agent goedkoper dan hergebruiken: het vraagt geen begrip van de bestaande
abstractie en het risico op regressie in de bestaande tier is nul. GitClear mat over 211 miljoen
gewijzigde regels dat blokken met vijf of meer gedupliceerde regels in 2024 met een factor acht
toenamen, dat het aandeel gekloonde regels steeg van 8,3% (2021) naar 12,3% (2024), en dat het
aandeel verplaatste/geherstructureerde regels in dezelfde periode daalde van 25% naar onder de 10%
([bron](https://www.gitclear.com/ai_assistant_code_quality_2025_research)). De richting van dit
project is dus de richting van het gemiddelde — tenzij er iets tegenin duwt.

---

## 3. Nulmeting (develop `03865a9`, 2026-09-19 — na de merges van #1248 en #1254)

| Metriek | Waarde |
|---|---|
| Woordelijk identieke betekenisvolle regels tussen de twee tierbomen (77 paren) | **4.641** |
| jscpd-duplicatie over alle C#-broncode | **15,4%** (376 clones) |
| Regels logica in `@code`-blokken van Blazor-pagina's | **1.715** over 14 pagina's |
| Blazor-pagina's mét code-behind | 4 van 18 |
| `.cs`-bestanden boven 500 regels | 26 (waarvan 4 boven 800) |
| `.editorconfig` / `Directory.Build.props` / analyzers | afwezig — alleen `<Nullable>enable</Nullable>` |
| Architectuurtestproject | afwezig |
| Harde regels in CLAUDE.md zonder enige geautomatiseerde controle | **21** |
| Verschil CLAUDE.md ↔ AGENTS.md (moesten tweelingen zijn) | **280 regels, 9 ontbrekende secties** |

> **Stand sindsdien.** Deze tabel is een nulmeting op een genoemde commit en wordt niet
> bijgewerkt — dan zou hij geen nulmeting meer zijn. Wat er sindsdien is verschoven, staat hier:
>
> | Metriek | Nulmeting | Nu | Door |
> |---|---|---|---|
> | Regels logica in `@code`-blokken | 1.715 over 14 pagina's | **1.559** over 13 pagina's | #1270 (`Thema.razor`) |
> | Blazor-pagina's mét code-behind | 4 van 18 | **5 van 18** | #1270 |
>
> Het plafond in `scripts/ci/codekwaliteit-plafonds.txt` volgt de kolom "Nu"; de ratchet is de
> plek waar de actuele waarde hoort te staan, niet dit hoofdstuk.

Die laatste regel verdient aparte vermelding. AGENTS.md — het regelboek dat de tweede reviewer van
dit project leest — miste onder meer *"Multi-tier databasestrategie"*, *"Teamnaam → TeamId: één
vertaalpunt"* en *"Uitgaande integraties — altijd via EgressGuard"*. De twee regels die duplicatie
moeten tegenhouden en één beveiligingsregel. De reviewer die #1248 had kunnen tegenhouden, kende
de regel niet.

---

## 4. De regels

Elke regel hieronder heeft een guard, of staat expliciet als niet-afdwingbaar gemarkeerd. Er is
geen derde categorie: een regel zonder controle en zonder die markering hoort hier niet.

### Regel 1 — Tier-onafhankelijke logica staat in `Planner.Shared`

Een bestand in `FunctionApp/` of `FunctionApp.Postgres/` bevat uitsluitend: query's,
parameterbinding, en de vertaling van een kernstatus naar een HTTP-respons. Al het andere —
validatie, regex, formattering, businessregels, orkestratie van een externe aanroep — hoort in
`Planner.Shared`.

Precedenten: `ThemeCore` (#1248), `FeedbackCore` + `SsrfProtection` (#1130),
`TeamNaamNormalisatie` (#889), `SportlinkEndpointSupport` (#1122).

De vraag bij een tier-poort is nooit "vertaal ik dit bestand?" maar **"welk deel hiervan gaat over
de database, en welk deel niet?"** Alleen het eerste deel wordt vertaald.

**Uitzondering, met een eigen project: endpoint-orkestratie (#1271).** Niet alle tier-duplicatie is
databasetoegang. De routeparameter parsen, de client uit DI halen, de gedeelde kern aanroepen en
het resultaat naar `IActionResult` vertalen, leunt op ASP.NET Core en de Azure Functions Worker —
`Planner.Shared` blijft daarom bewust framework-vrij (zelfde grens als bij `ThemeCore`/
`FeedbackCore`). Voor precies dát soort logica bestaat sinds #1271 `Planner.Endpoints`: een tweede
gedeelde laag, met dezelfde discipline als `Planner.Shared`, maar wél met die afhankelijkheid.
Eerste precedent: `SportlinkEndpointSupportCore` (`Planner.Endpoints/Sportlink/`) — de twee
tier-`SportlinkEndpointSupport.cs`-bestanden zijn er nu een dun omhulsel om, met tier-specifieke
stukken (instellingenlezer, `EgressGuard`, auth-keten) als delegate. Een nieuwe klasse met dezelfde
soort orkestratie hoort in `Planner.Endpoints`, niet in `Planner.Shared` en niet nogmaals per tier.

*Guard: `scripts/ci/check-tier-duplicatie.sh` — ratchet op het totaal aantal woordelijk identieke
betekenisvolle regels.*

### Regel 2 — Duplicatie mag nooit stijgen

Het gemeten duplicatiegetal is een plafond, geen doel. Het staat in
`scripts/ci/codekwaliteit-plafonds.txt` en mag alleen omlaag. Verhogen kan, maar dan in een PR die
uitlegt waarom — de afweging wordt een diff die iemand goedkeurt.

Bestaande duplicatie wordt niet in één ronde opgeruimd: dat zou riskanter zijn dan het probleem.
De ratchet zorgt dat ze alleen nog kleiner wordt.

*Guard: idem regel 1, plus `scripts/ci/check-interne-duplicatie.sh` (#1263) voor duplicatie
**binnen** één boom — twee identieke methodes in hetzelfde bestand, of in twee bestanden binnen
dezelfde tier, komen niet voor in een tier-paar en dus niet in `check-tier-duplicatie.sh`. Meet
met jscpd op productiecode (geen testprojecten, zelfde reden als regel 7/8), met `FunctionApp/`
volledig uitgesloten zodat cross-tier duplicatie niet dubbel wordt geteld door twee guards
tegelijk.*

### Regel 2b — Tier-identieke wire-DTO's staan eenmalig in `GedeeldeBron/` (#1856)

**Besluit (eigenaar, 2026-11-11, #1856 optie B).** Een wire-DTO (een klasse met alleen eigenschappen
voor de JSON van één endpoint) die op beide gebouwde tiers token-identiek is, staat in één bronbestand
onder `GedeeldeBron/<domein>/`. Beide tier-projecten compileren dat bestand mee via
`<Compile Include="..\GedeeldeBron\<domein>\*.cs" Link="..." />`: één bron, twee compilaties.
Eerste toepassing: 21 planner-DTO's (`CheckAvailabilityRequest`, `AutoPlanResponse`,
`TeamScheduleResponse`, ...) in `GedeeldeBron/PlannerDto/` (vier domeinbestanden: Availability,
Match, TeamSchedule, AutoPlan). Zij stonden voorheen woordelijk in `FunctionApp/Planner/PlannerModels.cs`
en in vier Postgres-bestanden.

*Afbakening (21 van 23).* Het eigenaarsbesluit noemt 19 identieke declaraties: de 23 token-identieke
typen min de vier die bij de scope van #1807 voor open PR's waren vrijgehouden (`BevestigRequest` en
`HerplanBevestigRequest` voor PR #1848, `AutoPlanWedstrijdItem` voor PR #1823 en #1843,
`AutoPlanToepassenRequest` voor PR #1828). PR #1848 is gemerged, dus die twee gaan nu mee.
`AutoPlanWedstrijdItem` en `AutoPlanToepassenRequest` blijven per tier
(`FunctionApp/Planner/PlannerModels.cs` en `FunctionApp.Postgres/Planner/AutoPlanModels.cs`) zolang
die PR's open zijn, zodat hun wijzigingen geen verwijder/wijzig-conflict krijgen. Na hun merge volgen
ze naar `GedeeldeBron/PlannerDto/AutoPlanModels.cs` (vervolgstap, met de characterization-test
uitgebreid).

**Waarom link-compilatie en niet een verhuizing naar `Planner.Shared`.** De publieke naamruimten
verschillen per tier (`SportlinkFunction.Planner` tegenover `FunctionApp.Postgres.Planner`) en zijn
onderdeel van het contract met alle bestaande aanroepers, tests, reflectie en OpenAPI-weergave. Een
verhuizing naar één naamruimte in `Planner.Shared` zou elke `using`, elke typenaam in de tier-bomen en de
testbestanden raken (of een alias per type vragen) en maakt van twee tier-eigen typen één type: een
gedragswijziging in typeidentiteit. Link-compilatie laat de compiler precies dezelfde typen per tier
produceren als voorheen; alleen de bron is gedeeld. Het past bovendien bij het bestaande precedent
(regel 3c: BlazorAdmin linkt bestanden uit `Planner.Shared`; `FunctionApp.Postgres.Tests` linkt
fixtures uit `FunctionApp.Tests`) en is geen gedeelde providerabstractie
(`ARCHITECTUUR-DATABASE-TIERS.md` §2): er zit geen gedrag of databasetoegang in.

**Mechanisme.** Elk gedeeld bestand kiest zijn naamruimte met `#if PLANNER_DTO_POSTGRES`
(`namespace FunctionApp.Postgres.Planner;`, anders `namespace SportlinkFunction.Planner;`). De constante
staat alleen in `FunctionApp.Postgres.csproj` (en voor de test in `FunctionApp.Postgres.Tests.csproj`);
de SQL Server-tier heeft geen constante nodig. `GedeeldeBron/` bevat geen projectbestand, dus geen
project compileert het per ongeluk via de standaardglob.

**Grenzen.** Alleen wire-DTO's zonder gedrag en zonder tier-afhankelijkheid (alleen `Planner.Shared`
en BCL); alleen als de declaratie token-identiek is. Een DTO dat per tier verschilt (bijvoorbeeld
`VeldbezettingItem`, `WedstrijdRaw`, `TeamleiderContact`) blijft in zijn tierbestand. Een wijziging in
`GedeeldeBron/` werkt op beide tiers tegelijk: dat is de bedoeling (JSON op beide tiers identiek), dus
een veldwijziging hoeft maar op één plek, maar geldt ook voor beide tiers tegelijk (tierpariteit,
regel 1 van AGENTS.md).

**Bewijs dat de vorm niet veranderde.** `FunctionApp.Tests/Planner/PlannerDtoVormTests.cs` wordt in
beide testprojecten gecompileerd en legt per type vast: naamruimte, publieke eigenschappen met type en
nullability, publieke setter, geïmplementeerde interfaces en de JSON van een standaardinstantie
(System.Text.Json met standaard- en web-opties: zo schrijven de endpoints hun antwoord). De golden is
gemeten vóór de verhuizing, op beide tiers afzonderlijk, en bleek byte-voor-byte gelijk; ná de
verhuizing slaagt dezelfde test op beide tiers. Het inkomende contract is anders: de endpoints lezen
elke `*Request`-body met Newtonsoft (`JsonConvert.DeserializeObject`). Daarom leest een tweede test
per request-type een volledig gevulde camelCase-body met Newtonsoft in en controleert elke eigenschap;
een setter die niet meer publiek is of een Newtonsoft-attribuut dat een veld hernoemt, valt daar op.

**Meting.** `check-tier-duplicatie.sh` koppelt tierbestanden op gelijke bestandsnaam. De planner-DTO's
stonden onder verschillende bestandsnamen (`PlannerModels.cs` tegenover `AutoPlanModels.cs` e.a.) en
telden daarom nooit mee in het plafond: het getal verandert door deze verhuizing niet, de werkelijke
duplicatie (de Postgres-kopieën van 21 typen) is wel verdwenen. Het plafond is niet verhoogd en niet
verlaagd.

### Regel 3 — Geen logica in Blazor-pagina's

Elke `.razor` onder `BlazorAdmin/Pages/` met C#-logica heeft een code-behind: `<Pagina>.razor.cs`,
`public partial class`, `[Inject]` in plaats van `@inject`. Een pagina met een code-behind mag
daarnaast géén `@code`-blok hebben.

Reden is testbaarheid: `BlazorAdmin.Tests` kan een partial class instantiëren, een `@code`-blok
niet. Dat bij de nulmeting 1.715 regels logica in pagina's stonden, verklaart waarom dat
testproject met 14 tests het kleinste van de vijf is.

Dit is een eigen architectuurkeuze, geen Microsoft-voorschrift: Microsoft beschrijft beide vormen
als ondersteund en noemt geen grens
([bron](https://learn.microsoft.com/aspnet/core/blazor/components/#partial-class-support)).
Precedent in dit project: de vier Sportlink-extensiepagina's (#1122).

*Guard: `scripts/ci/check-blazor-codebehind.sh` — hard op dubbele logica, ratchet op het totaal.*

Alle twaalf pagina's die deze regel bij de nulmeting nog niet volgden, hebben sinds #1327 een
code-behind; het plafond staat sinds die migratie op 0. Diezelfde migratie maakte ook zichtbaar
wat #1322 al voorspelde: twaalf pagina's herhaalden woordelijk dezelfde clubwissel-lifecycle
(abonneren op `ClubSelectorService.OnChange`, `InvokeAsync`, `StateHasChanged`, afmelden bij
Dispose). Die is bij #1328 gecentraliseerd in `BlazorAdmin/Pages/ClubSelectorPageBase.cs` — een
pagina die op een clubwissel moet reageren, erft daarvan over en overschrijft alleen
`OnClubChangedAsync()`. Sinds #1578 gaat `OnChange` alleen af bij een echte wijziging van de
clubcode (naamsynchronisatie en de menuvlag Sportlink-extensie hebben eigen gebeurtenissen:
`OnClubNameChange`, `OnSportlinkExtensionChange`) en slaat de basis een herlaadronde over als de
club gelijk is aan die waarvoor de pagina is geladen (`ClubWisselTracker`).

### Regel 3b — CSS isolation, geen `<style>`-blok of statische inline style

Presentatie in een Blazor-pagina hoort in `<Pagina>.razor.css` (CSS isolation), niet in een
`<style>`-blok of een `style="..."`-attribuut in de markup. Een dynamische waarde (een berekende
positie, een gekozen kleur) mag inline blijven, maar dan uitsluitend als CSS custom property
(`style="--naam:@expressie;"`) — de daadwerkelijke CSS-eigenschap staat via `var(--naam)` in het
stylesheet.

Reden: dezelfde als regel 3, van de andere kant. Een `.razor.css`-bestand is met normale CSS-tools
te doorzoeken en te hergebruiken; 91 losse `style="..."`-attributen (waarvan sommige de hele
Gantt-tijdlijn van `Dagplanning.razor` positioneerden) zijn dat niet. Precedent:
`Dagplanning.razor.css` bestond al vóór deze regel werd afgedwongen; #1329 breidde dat patroon uit
naar alle pagina's.

Een uitzondering staat in `scripts/ci/blazor-inline-style-allowlist.txt`, per pad+regelnummer en
met reden — nooit een allowlist voor een hele pagina.

*Guard: `scripts/ci/check-blazor-inline-styles.sh` — hard, geen ratchet: een nieuwe overtreding is
altijd een fout, niet een meting die mag groeien.*

### Regel 3c — Gelinkte bronbestanden in BlazorAdmin hangen uitsluitend van de BCL af (#1461)

BlazorAdmin (WASM) refereert bewust niet aan `Planner.Shared`, maar compileert enkele bestanden
als `<Compile Include="../Planner.Shared/..." Link="..." />` (nu: `PlanningConflictRegels.cs`, #1430).
Zo'n bestand draait in de browser, dus: uitsluitend `using System*` (geen ander `Planner.Shared`-type,
geen NuGet) en nooit `RegexOptions.Compiled` (NullReferenceException tijdens renderen, geen
buildfout). Tot #1461 stond dit alleen als commentaar in het bestand zelf — een onbewaakte harde regel.

*Guard: `scripts/ci/check-gelinkte-bronbestanden.sh` — hard, geen ratchet; negatief getest in
`check-codekwaliteit.test.sh`.*

### Regel 4 — Platformafhankelijke valkuilen zijn verboden, tenzij gemotiveerd

Vier patronen die in dit project aantoonbaar stille fouten hebben opgeleverd:

| Patroon | Waarom | Incident |
|---|---|---|
| `UriKind.Absolute` als "is dit een URL"-test | Op Unix parseert `"/pad"` succesvol als `file:`-URI | #1252 |
| `DateTime.Now` waar `UtcNow` hoort | Lokale tijd opgeslagen, als UTC gemarkeerd, nog eens omgerekend | #246 |
| `GETDATE()` waar `GETUTCDATE()` hoort | Dezelfde fout, aan de databasekant | #246 |
| `<input type="time">` in plaats van `<TimeInput>` | "830" en "8:30" worden niet genormaliseerd | — |

Een uitzondering staat in `scripts/ci/codekwaliteit-valkuilen-allowlist.txt`, per pad **en met
reden**. Een regel zonder reden laat de guard falen: een uitzondering die niemand kan beoordelen,
groeit vanzelf uit tot gewoonte.

**Tijdinvoer gaat altijd via `<TimeInput>`.** Elk invoerveld voor een tijd in Blazor gebruikt het
component `BlazorAdmin/Shared/TimeInput.razor`. Dat roept `TimeHelper.Normalize()`
(`BlazorAdmin/Services/TimeHelper.cs`) aan en accepteert `830`, `0830` en `8:30`, allemaal omgezet naar
`HH:mm`. Een `<input type="time">` of een kale `<input @bind="...Tijd">` voor tijdinvoer is dus een
architectuurschending; een nieuw tijdveld schrijf je als `<TimeInput @bind-Value="..." />`. (Verplaatst
uit `AGENTS.md` bij #1580.)

*Guard: `scripts/ci/check-codekwaliteit-valkuilen.sh`.*


#### De `GETDATE()`-treffers zijn beoordeeld — wat overblijft is geen tijdstempel (#1301)

De drie mapbrede uitzonderingen (`Database/`, `FunctionApp/setup/`, `scripts/migrations/`) zijn
weg. Ze dekten samen honderden bestanden, dus een nieuwe tabel met `DEFAULT GETDATE()` was
stilzwijgend toegestaan — precies het tegenovergestelde van wat een allowlist hoort te doen.

Van de 34 ruwe treffers:

| Categorie | Aantal | Uitkomst |
|---|---:|---|
| Commentaar dat juist **waarschuwt** tegen `GETDATE()` | 5 | Telden al niet mee: de guard slaat `--`-regels over |
| Tijdstempelkolommen in `FunctionApp/setup/*.sql` | 8 | **Gecorrigeerd** naar `GETUTCDATE()`; allowlist-regel verwijderd |
| Seizoenskalender in `sp_UpdateClubSeasonTable` + zijn kopie in `Script.PostDeployment1.sql` | 20 | Blijft, met reden |
| `CAST(GETDATE() AS DATE)` in het AllStars-demoseedscript | 1 | Blijft, met reden |

**Waarom de seizoenskalender blijft.** `YEAR(GETDATE())` leidt daar af *in welk seizoen we zitten*.
Dat is een kalenderjaar, geen instant, en de afgeleide waarden zijn `DATE`-kolommen — er is niets om
naar UTC om te rekenen. Op Azure SQL is `GETDATE()` bovendien sowieso UTC; alleen een zelf gehoste
server in een andere zone wijkt af, en dan hooguit enkele uren rond een maandgrens midden in het
jaar. De procedure is idempotent en corrigeert zichzelf bij de volgende run.

De UTC-regel gaat over het **opslaan van tijdstempels**. Hem hier toepassen zou een stored procedure
op productie wijzigen voor nul effect — en dat is precies het soort wijziging dat een guard
ongeloofwaardig maakt.

**Wat de acht correcties waard waren.** De drie bestanden in `FunctionApp/setup/` bleken nergens
naar verwezen te worden en spraken bovendien de Docker-regel uit `CLAUDE.md` tegen. Dat is apart
opgepakt als issue #1309; de `GETUTCDATE()`-correctie was juist ongeacht die uitkomst.

> **Afloop (#1309).** De hele map is verwijderd — zeven bestanden, niet drie. De vier andere waren
> even ongebruikt en hoorden bij dezelfde kit: `update-appsettings.sql` documenteerde expliciet dat
> het ná `complete-database-setup.sql` draaide. Twee ervan (`fix-create-procedure.sql`,
> `fix-merge-procedure.sql`) waren losse patches op stored procedures waarvan de gezaghebbende
> definitie in het SSDT-project staat — een derde schemakopie die stil uit de pas kon lopen.

### Regel 5 — Eén regelboek: AGENTS.md is de enige bron

AGENTS.md is de enige bron van de agentinstructies, voor Codex én Claude Code. CLAUDE.md (in de
root en in elke submap met een AGENTS.md) is een stub met alleen de import `@AGENTS.md` en één
verwijzende zin. Claude Code leest een AGENTS.md niet zelf zodra er een CLAUDE.md is, ook niet in
een submap; de stub laadt de inhoud via de import (vastgesteld bij #1579). Skills volgen hetzelfde
principe: `.agents/skills/` is de bron en `.claude/skills/` een identieke kopie die
`scripts/ci/sync-skills.py --schrijf` schrijft.

Dit is regel 1, toegepast op de documentatie zelf. Twee documenten die hetzelfde moeten zeggen en
met de hand worden bijgehouden, lopen uiteen; dat is hier ook gebeurd, met negen ontbrekende regels
als gevolg. Tot #1579 werd AGENTS.md daarom uit CLAUDE.md gegenereerd; met één bron valt er niets
meer af te leiden en is de generator vervallen.

**Geen bekend tweede laadpad (#1580).** Een regel die alleen voor één agent leesbaar is, is een tweede
bron. De guard hanteert daarom een **toelatingsmatrix**, afgeleid uit de actuele documentatie van beide
clients (documentatie, geen runtimegarantie; een kanaal dat nog niet gedocumenteerd of bekend is, kan hij niet
zien). In de root en in elke submap, aanwezig of door git getrackt, weigert hij: `.claude/{rules,commands,
agents,output-styles}`, geneste skillmappen, `.codex/{skills,prompts,agents,rules,commands}` en
`.codex/hooks.json`, `AGENTS.override.md`, een instructiebestand direct onder een metadatamap (`.claude/`,
`.agents/`, `.codex/` — Claude leest `.claude/AGENTS.md`, een Codex-sessie in de root niet, lokaal vastgesteld),
en elke symlink op een instructiepad. Een getrackt `.claude/settings.json` mag alleen `$schema` en
`permissions` (daarbinnen `allow`/`deny`/`ask`) bevatten: een toelatingslijst, dus ook een nieuwe sleutel of
alias (hooks, outputstijl, agent, plugins en marketplaces, `pluginConfigs` dat bronselectie van AGENTS.md
instelt, `claudeMdExcludes`, `autoMemoryDirectory`, `env`, …) faalt. Een `.codex/config.toml` wordt als
TOML-structuur gelezen en mag UITSLUITEND `model`, `model_reasoning_effort`, `approval_policy` (een string, of de
`granular`-vorm met exact de vijf booleans `mcp_elicitations`, `request_permissions`, `rules`, `sandbox_approval` en
`skill_approval`),
`sandbox_mode` en de tabel `sandbox_workspace_write` bevatten (ook binnen een profiel): een toelatingslijst, geen
verbodslijst. Dat is bewust ruimer dan een lijst van bekende instructiesleutels: `model_catalog_json` laadt
via een modelcatalogus extra instructievelden en bleef bij een verbodslijst ongezien (Codex-review ronde 2,
lokaal met `codex debug prompt-input` bevestigd). De lezer is een structuurlezer, geen volledige
TOML-validator: dubbele sleutels, ongeldige waarden en tabelconflicten worden niet geweigerd. Voor
`pluginConfigs` in Claude-settings geldt een conservatief projectverbod: volgens de referentie telt het sinds
Claude Code 2.1.207 alleen in user- of managed-settings, dus dit is geen bewezen actuele injectieroute. `CLAUDE.local.md`, `.claude/settings.local.json` en
`.mcp.json` mogen in geen enkele vorm in de git-index staan (gewoon bestand, symlink, index-mode 120000, ook
als verwijderd uit de werkboom). Een kapotte Git-verwijzing is een fout. De volledige lijst staat in de kop van
`check-agent-instructies.py`; dat is de enige plek, zodat ze niet uit de pas kan lopen met wat de guard
afdwingt. Een legitieme toekomstige subagent, command, hook of config vraagt een eigenaarsbesluit én een
wijziging van die guard.

*Waarom git-tracking leidend is.* De doorloop slaat `bin`, `obj`, `packages`, `.venv`, `artifacts` en
`node_modules` over. Een bestand dat git trackt wordt toch gelezen — `git add -f` omzeilt zowel
`.gitignore` als een mapnaam. Symlinks volgt de guard niet: ze breken op Windows zonder Developer
Mode en een gevolgde symlink vraagt cyclus- en padgrenzen; weigeren is eenvoudiger en sluitender.

**Omvang (#1580, #2060).** Codex leest standaard maximaal 32.768 bytes over de projectketen.
Het werkplafond per bestand en per keten staat in `scripts/ci/agent-instructies-plafonds.txt`.
Voor de keten tellen twee scheidingsbytes per overgang mee. Tot en met 80% is de meting groen.
Daarboven verschijnt een waarschuwing. Overschrijding van het vaste plafond, een ontbrekend plafond
of een plafond zonder bestand geeft een fout. Een besparing blijft beschikbaar als onderhoudsruimte.
Verhogen van een plafond vraagt goedkeuring van de eigenaar.

*Structurele maxima, niet te verhogen via het plafondbestand.* De guard kent drie absolute grenzen:
root-`AGENTS.md` 27 KiB, een `AGENTS.md` in een submap 4 KiB en elke keten van root tot werkmap 30 KiB
inclusief scheidingstekens (2 KiB marge onder het Codex-budget van 32 KiB). Een plafond boven zo'n
maximum faalt, en een meting boven het maximum ook: ze staan in de guard omdat een
bestandswijziging alleen geen eigenaarsbesluit is. Wat boven het budget uitkomt, hoort in `docs/`
(zie §13.1 van `ARCHITECTUUR.md`) met een leesmoment in `AGENTS.md`. De route daarheen en de
regel→bestemming-matrix staan in `DOSSIER-AGENTINSTRUCTIES-BUDGET.md`.

*Leesbaarheid en laadcontrole (#1898).* Binnen het budget past niet automatisch goed gelezen: de guard
begrenst ook de regellengte (maximaal 600 tekens per regel, structureel, niet via het plafondbestand
te verhogen) en eist dat de laatste regel van elke `AGENTS.md` met `Laadcontrole:` begint (een canary, zie
`AGENT-INSTRUCTIES-LADEN.md`). De ketenmarge van 2 KiB onder het Codex-budget is een conservatieve
projectmarge (een globaal `~/.codex/AGENTS.md` wordt volgens de broncode afzonderlijk geladen; onbewaakt: een
bestand op andermans machine is voor de guard onzichtbaar, en de canary bewijst laden hooguit waargenomen, nooit naleving).

*Guards: `scripts/ci/check-agent-instructies.py` (stubs, bron, laadpaden, omvang, leesbaarheid, codeblokken en lokale skilllinks),
`scripts/ci/check-agent-instructies.test.py` (fixturetests; de verwachtingen over budget, onderhoudsruimte,
verplichte skills en verboden sleutels staan daar uitgeschreven en komen niet uit de guard) en
`scripts/ci/check-agent-instructies.mutaties.py` (geselecteerde mutaties: schakelt per genoemde guardregel
één mutant uit en eist dat de tests dan falen — dat bewijst regressiedetectie voor die mutanten, niet dat
elke regel of elke foutmelding gedekt is) en `scripts/ci/sync-skills.py` (skillkopieën).*

### Regel 6 — Een nieuwe regel krijgt een guard, of wordt als onbewaakt gemarkeerd

Dit is de regel die de andere zeven overeind houdt, en de directe les van dit onderzoek. Wie een
harde regel toevoegt aan AGENTS.md of aan dit document, doet één van twee dingen:

1. schrijft er een guard bij en zet die in het register hieronder; of
2. zet hem in het register met `handmatig` en één zin over waarom een controle niet kan.

Wat niet mag, is een regel zonder allebei. Dat is hoe er 21 onbewaakte regels ontstonden.

*Guard: `scripts/ci/check-regelregister.sh` — controleert dat elk genoemd script bestaat,
uitvoerbaar is en daadwerkelijk in een workflow wordt aangeroepen, en dat er geen guard bestaat die
niet in het register staat.*

### Regel 7 — Een productiebestand blijft onder de 500 regels

### Regel 8 — Een methode blijft onder de 80 regels

Beide zijn ratchets op een **aantal**, niet op een grens per bestand: geteld wordt hoeveel
bestanden en methodes er boven zitten, en dat aantal mag niet stijgen. Bestaande code mag dus
blijven; nieuwe code blijft eronder, of ruimt iets anders op.

Dat is een bewuste keuze, omdat er geen gezaghebbende drempel bestaat om naar te wijzen. Google's
reviewrichtlijnen noemen expliciet géén bestandsgrens en stellen dat "smallness" geen simpele
functie van regelaantal is
([bron](https://github.com/google/eng-practices/blob/master/review/developer/small-cls.md)).
SonarSource hanteert cognitieve complexiteit 15 per functie; Microsofts CA1502 staat op
cyclomatische complexiteit 25
([bron](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1502)). Drie
serieuze bronnen, drie andere antwoorden. Een zelfgekozen harde grens zou zevenentwintig bestaande
bestanden in één klap illegaal maken, en zo'n guard wordt uitgezet.

500 en 80 markeren niet "goed", maar "dit wordt moeilijk te lezen en te testen".

**Testbestanden tellen niet mee.** Een testbestand groeit door losse gevallen naast elkaar te
zetten; dat is geen verstrengeling en leest ook bij tweeduizend regels van boven naar beneden. Een
guard die het toevoegen van tests bestraft, werkt averechts.

Opvallend bij de nulmeting: van de acht grootste bestanden zijn er zes de twee helften van drie
tier-paren, en van de zes langste methodes zijn het er ook zes. Regel 7 en 8 wijzen dus naar
dezelfde schuld als regel 1, vanuit een andere hoek.

*Guard: `scripts/ci/check-bestandsgrootte.sh`.*

#### Aanvulling: de maintainability-analyzers meten dezelfde schuld, maar gezaghebbend (#1300)

Regel 7 en 8 tellen *regels*, omdat er voor die grens geen externe autoriteit bestaat. Voor
**complexiteit** bestaat die wel: Microsoft levert CA1502 (cyclomatische complexiteit), CA1505
(maintainability index) en CA1506 (class coupling) mee in `Microsoft.CodeAnalysis.NetAnalyzers`,
met hun eigen drempels. Sinds #1300 staan die drie aan.

Ze staan standaard uit, **ook bij `<AnalysisMode>All</AnalysisMode>`** — dat is geen vergissing van
ons maar een bewuste keuze van Microsoft, omdat de drempels projectafhankelijk zijn. Aanzetten
gebeurt per regel in `.editorconfig` in de repo-root, op `warning`.

Nulmeting (`develop` `b34e2b1`): **19 overtredingen**.

| Regel | Aantal | Waar |
|---|---:|---|
| CA1502 — cyclomatische complexiteit > 25 | 13 | zwaarste: `BindMatchDetailsParameters` (58), `BouwTemplateAntwoord` (46 / 43), `VerwerkMetPlannerAsync` (33 / 31) |
| CA1506 — class coupling | 6 | `EmailTestFunction.DryRun`, `EmailProcessorFunction.Run`, `Program.cs` — elk op beide tiers |
| CA1505 — maintainability index | 0 | — |

Twee dingen zijn hier het vermelden waard.

**CA1505 op nul betekent niet dat de regel niets doet.** De maintainability index is een
samengestelde maat die pas onder de 10 klaagt; geen enkel type zit daaronder. De regel blijft aan,
zodat de ratchet hem opvangt zodra er wél een bijkomt.

**Zes van de negentien zijn tier-paren.** Net als bij regel 7 en 8 wijst de meting naar dezelfde
schuld als regel 1: `BerichtPipeline`, `EmailTestFunction`, `EmailProcessorFunction` en `Program.cs`
staan tweemaal in de codebase, dus hun overtreding telt tweemaal. Die zes verdwijnen vanzelf zodra
de gedeelde endpoint-orkestratie (#1271) verder komt — zonder dat er één methode herschreven wordt.

**Waarom een ratchet en niet meteen `error`.** De zwaarste gevallen zitten in `BerichtPipeline`, dat
binnenkomende e-mail verwerkt. Een methode met cyclomatische complexiteit 46 daar herschrijven is
een echte refactor met productierisico, geen opruimwerk dat in een chore-PR hoort. Een gate die de
eerstvolgende PR rood maakt zonder dat iemand de overtredingen heeft gezien, wordt binnen twee PR's
weer uitgezet — en bewaakt dan niets meer.

**Testprojecten zijn uitgesloten in `.editorconfig` zelf**, niet in de guard. Zelfde redenering als
hierboven: `SportlinkClubClientTests` raakt 96 typen aan, en dat is dekking, geen verstrengeling.

*Guard (tot #1945): `scripts/ci/check-analyzer-complexiteit.sh` — bouwde de solution en telde. Weigerde te meten
als `.editorconfig` de drie regels niet aanzet: zonder die controle zou hij stilzwijgend nul tellen
en voor altijd groen staan, precies het no-op-patroon uit §67 van
`ARCHITECTUUR-DATABASE-TIERS.md`.*

**Afsluiting (2026-10-11, epic #1632).** De ratchet is afgerond: de 19 overtredingen uit de
nulmeting zijn in tien PR's verholpen (19 → 0; per PR is het plafond in
`scripts/ci/codekwaliteit-plafonds.txt` verlaagd). Sinds #1651 staan CA1502, CA1505 en CA1506 in
`.editorconfig` op `error` (testprojecten blijven `none`): een nieuwe overtreding is een buildfout.
De guard blijft als tweede slot: hij faalt als de sectie `[*.cs]` van `.editorconfig` een van de
drie regels niet meer op `error`/`warning` zet (de `none`-regels van de testsectie tellen niet mee;
voor een proef kan `EDITORCONFIG_PAD` naar een ander bestand wijzen) en bewaakt
dat het aantal op 0 blijft als de severity ooit teruggezet wordt; bij een overtreding meldt hij
"De build faalde" en toont de CA150x-regels. Nazorg (fase-skelet en tier-duplicatie): #1650.

**Vereenvoudigd bij #1945 (#1900 fase 3).** Bij severity `error` voegde de tweede, geforceerde
solutionbuild van de guard niets toe (ca. 30 s op het kritieke pad): de gewone Release-build van
`sportlink-wedstrijdzaken.slnf` in de job *Compileren en testen (.NET)* faalt al op elke
overtreding. De guard telt daarom niet meer en heeft geen .NET meer nodig (hij draait in
*Repo-guards*); het plafond `analyzer-overtredingen` is vervallen. Hij eist nu **strikt `error`** in
`[*.cs]`: `warning` is niet meer genoeg, want zonder teller zou een overtreding dan stilzwijgend
doorglippen. Omdat EditorConfig de **laatste** waarde neemt, is de controle fail-closed (review #1946): elke
severity-toewijzing van de drie regels buiten de testsectie moet `error` zijn (een latere `warning`
in `[*.cs]` of in een later productieblok faalt), de testsectie mag alleen `none`, en geen andere
bron (geneste `.editorconfig`, `.globalconfig`, `.ruleset`, csproj/props/targets, bijv. `NoWarn`) mag
ze noemen, hoofdletterongevoelig (`ca1502` werkt ook voor de compiler). Productiecode mag ze ook niet
onderdrukken met `#pragma warning disable` of `[SuppressMessage]`. `check-codekwaliteit.test.sh` bewijst al deze faalwijzen. Rood-bewijs van de build zelf
staat in de PR van #1945.

### Regel 9 — Elk HTTP-endpoint autoriseert via de wrapper, nooit via een eigen poort (#1350)

Een endpoint met de admin-rol loopt via `AdminEndpoint.ExecuteAsync` (of
`AdminEndpoint.ExecuteZonderDatabaseAsync` als het geen database nodig heeft); een
Sportlink-endpoint via `SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync`, dat daarop uitkomt.
Een losse `EasyAuthHelper.RequireAdmin(req)`-aanroep in een endpoint is een overtreding, en een
`HttpTrigger` op iets anders dan `AuthorizationLevel.Anonymous` ook: een Function- of Master key
is een tweede, identiteitsloze toegangsweg naast Easy Auth.

**Wat er misging.** Bij een inventarisatie van de 92 HTTP-endpoints op de Postgres-tier bleken 49
van de 80 admin-endpoints via de wrapper te lopen en 31 de poort zelf te bouwen — telkens dezelfde
vier regels (`ExtractOrCreateCorrelationId` → `RequireAdmin` → `BeginScope` → eigen try/catch),
soms met, soms zonder databasewacht. De SQL Server-tier had daarnaast nog een dérde patroon
(`PlannerFunction.HandleAsync`). Drie manieren om dezelfde poort te bouwen betekent drie plekken
waar de volgende wijziging er één kan vergeten — en een vergeten poort geeft niemand een
foutmelding. Bovendien stond `EasyAuthHelper.RequireAuthenticated` (rol `admin` óf `user`) al
jaren ongebruikt in de code: een poort die ruimer is dan alle gebruikte, is een uitnodiging om hem
per ongeluk te pakken. Die is verwijderd. En de twee handmatige sync-routes zaten als enige achter
een Azure master key in plaats van achter Easy Auth — zonder identiteit, zonder audittrail, met een
sleutel die de hele Function App beheert.

**Twee uitzonderingen, met reden.** `AdminThemeExtract` doet een goedkope URL-vormcontrole vóór de
databaseaanroep en `AdminGeocodeGet` raakt de database helemaal niet; de wrapper zou bij beide de
databasewacht vóór die controle zetten. Ze roepen dezelfde `RequireAdmin`-poort direct aan en staan
met die reden in `scripts/ci/endpoint-autorisatie-allowlist.txt`. `Health` is het enige anonieme
endpoint en staat daar als zodanig.

**Derde variant, sinds #1330: `AdminEndpoint.ExecuteAuthenticatedAsync`.** Zelfde poort, maar hij
accepteert elke ingelogde rol (`admin` én `user`) in plaats van uitsluitend `admin`. Uitsluitend voor
endpoints die een eigenaar expliciet heeft aangewezen als "voor alle gebruikers, niet beheerder-only":
de drie Teambegeleiding-lookup/doorstuur-endpoints (de CSV-import blijft bewust admin-only), de
Planning-/Sportlink-viewing-endpoints (#1400) en sinds #764 de drie `/api/feedback/*`-endpoints. De
nieuwe naam is bewust — geen parameter op `ExecuteAsync`, om dezelfde reden als bij de andere twee
varianten (#1272). `scripts/ci/check-endpoint-autorisatie.sh` herkent hem expliciet als wrapper, en
`EndpointAutorisatieTests.MetAlleenUserRol_Geeft403` (per tier) bewijst via de `AuthenticatedRoutes`-lijst
zowel dat de aangewezen endpoints de rol `user` doorlaten als dat elk ander endpoint hem nog steeds
weigert. Een nieuw endpoint op deze variant vraagt dus een eigenaarsbesluit én een regel in die lijst.

**De test bewijst het per endpoint, zonder database.** `EndpointAutorisatieTests` (één per tier)
vindt via reflectie élk `[Function]` met een `HttpTrigger` en roept het aan: zonder principal moet
dat `401` geven, met alleen de rol `user` `403`, en met de vereiste rol(len) moet de aanroep de
poort passeren. Dat laatste wordt bewezen met een `internal` testhaak in `AdminEndpoint`
(`PoortGepasseerdVoorTests`) die ná de rolcontrole en vóór de databasewacht een sentinel
teruggeeft — alleen de wrapper kan dat resultaat opleveren, dus een endpoint met een eigen poort
valt door de mand. De haak zit ná de poort en kan die nooit verzwakken. Een echte aanroep mét
admin was geen optie: in de CI-job met een levende database zou een DELETE- of sync-endpoint dan
écht werk doen.

*Guard: `scripts/ci/check-endpoint-autorisatie.sh` — knipt elk tierbestand per `[Function(...)]`,
houdt de blokken met een `HttpTrigger` over en eist per blok: geen directe `Require*`-aanroep
(tenzij op de allowlist), wél een van de bekende wrappers (tenzij als `anoniem` op de allowlist),
en `AuthorizationLevel.Anonymous`. Een allowlist-regel zonder reden of naar een niet-bestaand
endpoint laat hem ook falen. Dezelfde knip als de Layer-5-scan in
`scripts/azure/Verify-AzureAuthSetup.ps1`, maar in CI.*

---

## 5. Register

<!-- REGELREGISTER-BEGIN -->

| Regel | Afgedwongen door | Draait in |
|---|---|---|
| 1, 2 — tier-duplicatie stijgt niet | `scripts/ci/check-tier-duplicatie.sh` | `build.yml` |
| 1, 2 — negatieve fixturetests voor de tier-duplicatiemeting (#1810) | `scripts/ci/check-tier-duplicatie.test.sh` | `build.yml` |
| 1, 2 — interne duplicatie stijgt niet (#1263) | `scripts/ci/check-interne-duplicatie.sh` | `build.yml` |
| 3 — geen logica in Blazor-pagina's | `scripts/ci/check-blazor-codebehind.sh` | `build.yml` |
| 3b — geen `<style>`-blok of statische inline style in Blazor-pagina's (#1329) | `scripts/ci/check-blazor-inline-styles.sh` | `build.yml` |
| 3c — gelinkte bronbestanden in BlazorAdmin: alleen `using System*`, geen `RegexOptions.Compiled` (#1461) | `scripts/ci/check-gelinkte-bronbestanden.sh` | `build.yml` |
| 4 — platformafhankelijke valkuilen | `scripts/ci/check-codekwaliteit-valkuilen.sh` | `build.yml` |
| 5 — AGENTS.md enige bron, CLAUDE.md-stubs leeg, skills één bron, codeblokken afgesloten (#1579), lokale procedurelinks en codeblokken in skillreferenties gecontroleerd (#2060); geen bekend tweede laadpad (toelatingsmatrix), geen symlinks, ook niet in uitgesloten mappen; omvangplafond per bestand en per keten (#1580); maximale regellengte en canary als laatste regel (#1898) | `scripts/ci/check-agent-instructies.py` | `build.yml` |
| 5 — negatieve/positieve fixturetests van de agentinstructiecontrole | `scripts/ci/check-agent-instructies.test.py` | `build.yml` |
| 5 — mutatietest: geselecteerde guardregels afzonderlijk uitschakelen maakt de tests rood (#1580) | `scripts/ci/check-agent-instructies.mutaties.py` | `build.yml` |
| 5 — skillkopieën in `.claude/skills/` identiek aan de bron in `.agents/skills/` (#1579) | `scripts/ci/sync-skills.py` | `build.yml` |
| 6 — elke regel heeft een guard | `scripts/ci/check-regelregister.sh` | `build.yml` |
| 7, 8 — bestandsgrootte en methodelengte stijgen niet | `scripts/ci/check-bestandsgrootte.sh` | `build.yml` |
| 7, 8 — maintainability-analyzers: ratchet op 0 afgerond, severity `error` (#1300, #1651); guard eist `error` in `[*.cs]`, de solutionbuild vangt de overtreding (#1945) | `scripts/ci/check-analyzer-complexiteit.sh` | `build.yml` |
| 9 — elk HTTP-endpoint autoriseert via de wrapper, op Anonymous (#1350) | `scripts/ci/check-endpoint-autorisatie.sh` | `build.yml` |
| Alle regels — de guards worden zelf getest | `scripts/ci/check-codekwaliteit.test.sh` | `build.yml` |

De guards die al bestonden staan hier ook in. Het register is daarmee de volledige lijst: een
guard die er niet in staat, laat `check-regelregister.sh` falen — zodat een controle niet stilletjes
uit een workflow kan verdwijnen zonder dat iemand het merkt.

| Regel | Afgedwongen door | Draait in |
|---|---|---|
| Padverwijzingen exact in casing (#825) | `scripts/ci/check-path-casing.sh` | `build.yml` |
| Postgres-identifiers lowercase snake_case | `scripts/ci/check-postgres-identifier-casing.sh` | `build.yml` |
| Identifier-casing guard: portable positive/negative fixtures (#1810) | `scripts/ci/check-postgres-identifier-casing.test.sh` | `build.yml` |
| Production ref and active database jobs gate publication (#1810) | `scripts/ci/check-deploy-readiness.sh` | `deploy.yml` |
| Production preflight rejects missing, failed and inactive-tier results (#1810) | `scripts/ci/check-deploy-readiness.test.sh` | `build.yml` |
| Security scanners fail closed and publish class counts only (#1810) | `scripts/ci/check-security-patterns.sh` | `security-scan.yml` |
| Security scanner negative and positive fixtures (#1810) | `scripts/ci/check-security-patterns.test.sh` | `build.yml` |
| Advisor reports publish severity-class counts only (#1810) | `scripts/ci/supabase-advisors-report.test.sh` | `build.yml` |
| Migratievolgnummers uniek in Database.Postgres/migrations (#1485) | `scripts/ci/check-migratie-volgnummers.sh` | `build.yml` |
| Migratievolgnummers zelf getest (#1485) | `scripts/ci/check-migratie-volgnummers.test.sh` | `build.yml` |
| Tabellen gedekt in beide tierbomen | `scripts/ci/check-postgres-table-coverage.sh` | `build.yml` |
| Kolommen gedekt in beide tierbomen | `scripts/ci/check-postgres-column-coverage.sh` | `build.yml` |
| Procedures/views gedekt in beide tierbomen | `scripts/ci/check-postgres-procedure-view-coverage.sh` | `build.yml` |
| RLS aan op elke tabel (#1198, #1220) | `scripts/ci/check-rls-enabled.sh` | `build.yml` |
| Supabase-lints (#1220) | `scripts/ci/check-splinter-lints.sh` | `build.yml` |
| Thema-CSS-variabelen consistent (#1255, #2039). De guard geeft de zoektekst rechtstreeks aan `grep -q`, zodat een vroege treffer onder `pipefail` geen schrijffout veroorzaakt. | `scripts/ci/check-theme-variables.sh` | `build.yml` |
| Beide tiers bieden dezelfde routes en timers. Elk bekend naampaar in `tier-pariteit-allowlist.txt` vereist beide namen uitsluitend op hun eigen tier. Eenzijdige, gemotiveerde uitzonderingen blijven zichtbaar als openstaande schuld (#1266, #1268, #2064) | `scripts/ci/check-tier-pariteit.sh` | `build.yml` |
| De pariteitsguard accepteert geldige naamparen zonder notice, meldt echte schuld en weigert een ontbrekende route of een verouderd naampaar (#2064) | `scripts/ci/check-tier-pariteit.test.sh` | `build.yml` |
| Bestanden met uitgaand-verkeertypen of HttpClient-methoden in FunctionApp*, Planner.Shared en Planner.Endpoints controleren EgressGuard of staan met reden op de allowlist (bestandsniveau); de geclaimde syncjob-worker controleert EgressGuard vóór de sync-aanroep (#857, #1676) | `scripts/ci/check-egressguard-dekking.sh` | `build.yml` |
| De EgressGuard-dekkingsguard kan ook rood worden (#1676) | `scripts/ci/check-egressguard-dekking.test.sh` | `build.yml` |
| Planning en Veld optimalisatie gescheiden: optimalisatiecode gebruikt geen Sportlink-duur, overlay of Planning-duurregel; Planning-code (ook `VeldbezettingAsync`) geen scheduler, bufferregels of planningsdoel (WZ-ADR-014, #1960) | `scripts/ci/check-planning-optimalisatie-scheiding.sh` | `build.yml` |
| De scheidingsguard Planning/optimalisatie kan ook rood worden (#1960) | `scripts/ci/check-planning-optimalisatie-scheiding.test.sh` | `build.yml` |
| De gebouwde Postgres-Function App start echt en blijft op (`func start --no-build`, offline: bestemmingen door het script zelf gebouwd met 127.0.0.1 in `scripts/ci/lib/host-opstart-verbindingen.sh`, vorm vast in `host-opstart-canoniek.verwacht.txt` en met de echte clients getoetst in `FunctionApp.Postgres.Tests`, kopie zonder lokale configuratie, health-client zonder `.curlrc`/proxy, sync- en e-mailtimer uitgeschakeld): `/api/health` twee keer 200 met de csproj-versie, een niet-lege functielijst met een queueTrigger-functie en geen laad-, indexerings- of listenerfout of functie in foutstatus in het hostlog (#2015) | `scripts/ci/check-host-opstart.sh` | `build.yml` |
| De hostopstartcontrole kan ook rood worden: laadfout, functie in foutstatus, listener die niet start, uitgevoerde uitgeschakelde timer, foute versie, host die stopt of te traag antwoordt, onveilig bestemmingsonderdeel, afwijkende canonieke vorm, doorgelekte lokale configuratie, health-client omgeleid via `.curlrc`/proxy (nep-host, #2015) | `scripts/ci/check-host-opstart.test.sh` | `build.yml` |
| Verify-AzureAuthSetup.ps1 lekt geen PII bij lege parameter (#1474) | `scripts/ci/check-verify-script-guards.sh` | `build.yml` |
| Een infra-deploy mag geen bestaande app setting wissen (#1455) | `scripts/ci/check-whatif-appsettings.sh` | `infrastructure.yml` |
| De what-if-poort kan ook rood worden (#1455) | `scripts/ci/check-whatif-appsettings.test.sh` | `build.yml` |
| csproj-versies (Version/AssemblyVersion/FileVersion in alle drie de csproj's) synchroon; OpenAPI-versie YAML = JSON (#1717) | `scripts/ci/check-versie-synchroon.sh` | `build.yml` |
| Geen inline script in de gepubliceerde `index.html` (CSP, #659) | inline-stap: `CSP-guard — geen inline scripts in gepubliceerde index.html` | `build.yml` |
| Elke tabel staat in PostDeployment tenzij bewust uitgezonderd | inline-stap: `Schema-drift check (DB-project vs PostDeployment)` | `build.yml` |
| Infra-drift zichtbaar maken (informatief, faalt niet op drift; de poort is de regel hierboven) | inline-stap: `What-if — drift detecteren (geen wijzigingen)` | `infrastructure.yml` |
| Lock-bestanden aanwezig en gevuld voor de NuGet-scan | inline-stap: `Guard — lock-bestanden aanwezig en gevuld` | `security-scan.yml` |
| Trivy heeft daadwerkelijk NuGet-manifesten gescand | inline-stap: `Guard — Trivy heeft daadwerkelijk NuGet-manifesten gescand` | `security-scan.yml` |
| CodeQL: geen bevinding met security-severity >= 7.0 | inline-stap: `Drempel — geen bevindingen met security-severity >= 7.0` | `security-scan.yml` |
| Nieuw geschreven GitHub-tekst is Nederlands (#1896) | onbewaakt: natuurlijke taal is niet betrouwbaar te classificeren zonder vals-positieven; controle bij review | Handmatig: controleer titel, body, comments en workflow-uitvoer vóór publicatie |
| AI: `IChatClient`, systeemprompt begint met de datumzin, geen vast jaar in few-shots (#1717) | onbewaakt: semantisch oordeel over promptinhoud; een tekstguard zou alleen de eerste regel zien, beoordeling bij review | n.v.t. |
| Multi-club: geen clubwaarde in een `?? "…"`-fallback (#1717) | onbewaakt: vergt dataflow- of semantische analyse; alleen de `sensitive-patterns`-scan (security-scan.yml) vangt letterlijke clubwaarden | n.v.t. |
| Multi-club: nieuwe tabel heeft `ClubCode` of komt via de instellingentabel (#1717) | onbewaakt: de ClubCode-dekking in `build.yml` geldt alleen voor bestaande configuratietabellen, niet voor nieuwe tabellen in het algemeen; beoordeling bij review | n.v.t. |
| Teamnaam-normalisatie alleen in `TeamNaamNormalisatie.cs` (geen nieuwe teamnaam-regex elders, #1717) | onbewaakt: een regex is niet betrouwbaar als teamnaam-regex te herkennen zonder veel vals-positieven; beoordeling bij review | n.v.t. |
| Geen workflow start op `pull_request_target`: GitHub blokkeert dat event in publieke repo's (#2097) | `scripts/ci/check-workflow-triggers.py` | `build.yml` |
| De triggercontrole kan ook rood worden, ook bij quotes, escapes, ankers en flow-notatie (#2097) | `scripts/ci/check-workflow-triggers.test.py` | `build.yml` |
| Endpoint-wijziging werkt `openapi.yaml`, `openapi.json` (uit de YAML) en `docs/API.md` bij: operatieset van `openapi.json` = endpointtabel van `API.md` (#1717) | `scripts/ci/check-api-md-sync.py` | `build.yml` |
| Idem: inhoud van de beschrijvingen en parameters in `API.md` en de YAML-JSON-gelijkheid buiten de versie (#1717) | onbewaakt: handgeschreven tekst; alleen de operatieset en de versie zijn machineleesbaar te vergelijken, de rest beoordeelt de reviewer | n.v.t. |
| Elke feature/fix een entry onder `[Unreleased]` in `CHANGELOG.md` (#1717) | onbewaakt: of een wijziging een entry verdient is een inhoudelijk oordeel; `pre-release-check.yml` bewaakt alleen de versiekopjes | n.v.t. |
| 2b — tier-identieke wire-DTO's staan eenmalig in `GedeeldeBron/` (#1856) | onbewaakt: een guard (type-niveau-vergelijking van beide tierbomen) valt buiten de scope van #1856; `check-tier-duplicatie.sh` koppelt op bestandsnaam en ziet dit niet; wel gedekt door `PlannerDtoVormTests` voor de verhuisde typen, een nieuw tier-identiek DTO beoordeelt de reviewer (zie 'Eerlijk vermeld') | n.v.t. |
| Vrije agentslots vullen en voltooide agents hergebruiken (#1860) | onbewaakt: alleen de actieve sessie kent de runtime-roster, taakautorisatie en acceptatie; geen guard of scheduler beheert dit | Handmatig per orkestratiecheckpoint: controleer de live roster, vul veilige vrije slots en verifieer dat de agent de taak heeft aangenomen |

| Samenwerkingsroute, afronding en exclusieve lokale schrijver (#1940) | `.github/scripts/samenwerking-poort.test.js`, `scripts/samenwerking/` | `build.yml` |
| Volledige integratietree en genegeerde lokale hookconfiguratie (#1940) | `scripts/dev/test_collaboration_tools.py` | `build.yml` |
| Deterministische releasefragmenten en versievelden (#1940) | `scripts/release/` | `build.yml` |

<!-- REGELREGISTER-EINDE -->

`check-egressguard-dekking.sh` werkt op bestandsniveau. **Gescand:** elk `.cs`-bestand (behalve `bin/`/`obj/`) in
`FunctionApp/`, `FunctionApp.Postgres/` (inclusief `Infrastructure/`), `Planner.Shared/` en `Planner.Endpoints/` waarvan de
code zonder commentaar en preprocessorregels een type voor uitgaand verkeer bevat (`HttpClient`, `IHttpClientFactory`,
`AddHttpClient`, `SocketsHttpHandler`, `HttpClientHandler`, `HttpMessageHandler`, `HttpMessageInvoker`, `HttpRequestMessage`,
`WebClient`, `WebRequest`, `HttpWebRequest`, `TcpClient`, `UdpClient`, `Socket`, `ClientWebSocket`, `SmtpClient`) of een
HttpClient-specifieke methode (`GetStringAsync`, `GetFromJsonAsync`, `PostAsJsonAsync` en verwanten; die vangen een client die
in een ander bestand getypeerd is, zoals bij een partial class). Tekst in strings telt hier mee. **Geëist:** de naam `EgressGuard.ExternalIntegrationsAllowed` als geheel woord in code
(aanroep of methodereferentie), of een regel met reden in `scripts/ci/egressguard-allowlist.txt` die de gepoorte aanroepers
noemt; `Planner.Shared` kent de tier-eigen poort niet en staat daarom altijd met reden op de lijst. Een awk-toestandsmachine
bepaalt wat code is. Niet als code tellen: commentaar (`//`, `/* … */`, ook meerregelig), stringliterals (gewoon, verbatim met
`""` als escape, raw `"""…"""`, interpolated, inclusief de interpolatiegaten), karakterliterals, preprocessorregels en alles
tussen `#if` en `#endif` (elke tak), en `nameof(...)` op één regel. Interpolatiegaten worden als code ontleed op een stapel
(geneste strings, opmaak na `:`, `{{`-escapes, raw `$$`, gaten over meerdere regels), zodat een string in een gat de omringende
string niet afsluit (#1676 ronde 3). Een allowlistregel zonder reden, dubbel, voor een verdwenen
bestand, een bestand zonder HTTP-token of mét eigen poort, faalt. Daarnaast eist de guard dat beide geclaimde
`SyncJobProcessor`-workers de tier-eigen poortbeslissing aanroepen vóór de sync-call: in SQL Server
`BlokkeerBuitenProductieAsync` vóór `RunSyncAsync`, in Postgres `OverslaanZonderUitgaandVerkeerAsync` vóór
`RunConfiguredSyncAsync` (volgorde in de brontekst, niet of het resultaat tot een `return` leidt). **Niet bewezen:** de guard ontleedt geen C# (de naam wordt gecontroleerd, niet het type of de
bereikbaarheid); dekking per codepad (één poort maakt het hele bestand groen); poorten in bestanden zonder HTTP-token
(bijvoorbeeld de endpoints die een pipeline of client in een ander bestand aanroepen; daarvoor zijn de allowlistredenen en,
waar redelijk, unit-tests de borging; de sync-trigger en de HTTP-sync hebben geen route-test omdat
`AdminEndpoint.ExecuteAsync` eerst op de database wacht); uitgaand verkeer via andere typen (Graph- of Azure-SDK-clients) of via generieke methoden zoals `SendAsync`/`GetAsync` op een client die in een ander bestand getypeerd is.

---

## 6. Wat bewust (nog) niet wordt afgedwongen

Eerlijk vermeld, zodat niemand denkt dat het gedekt is.

| Onderwerp | Waarom niet | Vervolg |
|---|---|---|
| Testdekking per productiemap | `BlazorAdmin.Tests` heeft weinig tests tegenover bijna 7.000 regels Razor; dat groeit pas als regel 3 (code-behind) verder is doorgevoerd. De drie mappen zonder testproject zijn bij #1302 wél voorzien — zie hieronder. | Regel 3 |
| Expressie-index bij een `UPPER()`-vergelijking (#1232) — **deels bewaakt sinds #1280** | In het algemeen niet schema-statisch te bepalen zonder de queries te parsen; de splinter-gate sluit `unused_index` bewust uit (§68 van `ARCHITECTUUR-DATABASE-TIERS.md`). De regel staat in `AGENTS.md`, de meting per tier in §69 en §75 daarvan. Voor de drie sleutelkolommen van de teamresolutie is het wél afdwingbaar gebleken, omdat de vergelijkingen op één plek staan. | `FunctionApp.Tests/TeamResolution/TeamCandidateIndexSargabilityTests.cs` voor de teamresolutiekolommen; daarbuiten handmatig: `EXPLAIN (ANALYZE, BUFFERS)` resp. `SHOWPLAN_TEXT` bij zo'n wijziging |
| Tier-identieke DTO onder een andere bestandsnaam per tier (#1856) | `check-tier-duplicatie.sh` koppelt tierbestanden op gelijke bestandsnaam: dezelfde klasse in `PlannerModels.cs` (SQL Server) en `AutoPlanModels.cs` (Postgres) valt buiten de meting, en een ongelijk gesplitste kopie voegt ongemerkt duplicatie toe of verbergt ze. Regel 2b voorkomt het voor de planner-DTO's; een nieuw tier-identiek DTO volgt dezelfde route, maar geen script dwingt dat af. | Beoordelen bij review van elke nieuwe wire-DTO per tier; eventueel de guard uitbreiden met een type-niveau-vergelijking (los issue) |
| Services, autorisatieregels (#1272) en achtergrondlogica zonder trigger in de tier-pariteit | `check-tier-pariteit.sh` bewaakt routes en timers in beide richtingen, niet wat geregistreerd wordt of draait zonder trigger. Een ontbrekende service of timer geeft niemand een 404; de database-uitvalmonitor (#831) stond zo jarenlang alleen op de SQL Server-tier. | Bij twijfel is een handmatige vergelijking van beide `Program.cs`-bestanden de snelste toets |
| Precies één `source:`-label per issue (#1336) | Herkomst is een label en geen auteursveld: Codex en Claude Code werken via `gh issue create`/`gh api` onder credentials die niet per se een uniek account per assistent zijn, dus `issue.user.login` onderscheidt ze niet betrouwbaar. Herkomst wordt handmatig gezet door de opsteller (Codex of Claude Code) — er is geen `setIssueStatus()`-achtige helper die dit afdwingt, en geen periodieke scan die een issue zonder of met dubbel `source:`-label signaleert. | Los issue indien gewenst: een periodieke workflow (zelfde vorm als `supabase-advisors.yml`) die open issues zonder precies één `source:`-label rapporteert |
| Verweesde `status: waiting-codex` (#1336, gedeprecieerd sinds #1343) — **bewaakt sinds #1858, signalerend** | Het label is uit `.github/labels.json` verwijderd; de `PROTECTED`-vermelding in `issue-status.js` volgt na PR #1825, dat dat bestand ook wijzigt. Staat het label toch (weer) op een issue, dan signaleert `beurt-invariant.yml` dat binnen 15 minuten als `VEROUDERDE_STATUS` (pas actief na de eerstvolgende release naar `main`, want een schedule draait alleen vanaf de default branch). Alleen signaleren: het label wordt niet automatisch verwijderd. | `beurt-invariant.test.js`; het label zelf uit de repository verwijderen is handwerk na merge en controle |
| Precies één `turn:`-label per issue (#1343) — **bewaakt sinds #1858 (signalerend); dubbel label bewaakt sinds #1686** | Een dubbel `turn:`-label lost `turn-label-exclusief.yml` op bij elk nieuw `turn:`-label (het laatst gezette blijft; actief sinds v3.14.0.0). Sinds #1858 vergelijkt `beurt-invariant.yml` elke 15 minuten het `turn:`-label met de volgende beurt uit de nieuwste vertrouwde overdrachtscomment (issue én gekoppelde PR) en signaleert met één gededupliceerde comment: geen of meerdere `turn:`-labels, een label dat afwijkt na de wachttijd, een label dat nog staat terwijl de nieuwste overdracht geen volgende beurt noemt (merge door de implementer of eindfase), een onjuiste of verouderde head-SHA in een reviewaanvraag en `status: waiting-codex`. Hij wijzigt nooit labels (herstel blijft handwerk, `CONTRIBUTING.md`). Een schedule draait alleen vanaf de default branch: de bewaking is pas actief na de eerstvolgende release naar `main`. Labels die met de `GITHUB_TOKEN` worden gezet starten die workflow niet. Wanneer de poort van `claude-issue-turn.yml` zelf de beurt naar de eigenaar teruggeeft, gebeurt dat via `setTurnLabel()` in `.github/scripts/claude-issue-turn-gate.js` (eerst toevoegen, dan elk ander `turn:`-label verwijderen). Lokale wissels blijven `gh issue edit`-aanroepen volgens `AGENTS.md`; in die CI-run schrijft de agent zelf geen label meer en vervangt de job `eindlabel` uitsluitend `turn: claude-code` als vergelijk-en-zet, zonder `setTurnLabel()` en met terugdraaien bij een veranderde nacontrole (#1692, `claude-issue-turn-eindlabel.js`). | `turn-label-exclusief.test.js` (dubbel label), `claude-issue-turn-gate.test.js` voor het poortpad en `claude-issue-turn-eindlabel.test.js` voor het eindlabel, `beurt-invariant.test.js` voor de signalering; een issue zonder `turn:`-label én zonder overdrachtscomment blijft onzichtbaar, evenals de `source:`-controle (rij hierboven) |
| `/security-review` vóór elke release (#1470) | Afgedwongen door de skill `/release` (stap R1), niet door CI: een review in GitHub Actions vraagt een Anthropic API-sleutel en dus API-kosten. Een release buiten `/release` om (handmatig mergen van een `develop` → `main`-PR) slaat de review over. De automatische ondergrens is de Security Gate met CodeQL, die wél verplicht is op `main`. | Geen; bewust zo gelaten. Vangrail is de verplichte Security Gate |
| Samenwerking protocol 1: echte sessie-identiteit, inhoudelijke bevindingenafhandeling, basisinteracties en exclusiviteit buiten de lokale coördinator (#1940) | `handmatig`: transacties, taskbarrière, teller en routering worden getest, maar losse credentials kunnen het lokale register omzeilen; aangeleverd CI-/eigenaarbewijs is geen cryptografische authenticatie. Shadow verandert bestaande merge-eisen niet. | Per aanvraag/merge de exacte sessie, actuele GitHub-toestand, alle bevindingen en bevoegdheid onafhankelijk toetsen. Activering vereist eigenaar, passende protocolversies en default-branchcontrole; lokale preflight vóór elke nieuwe worktree. |
| Afronding aan de eigenaar is een beslissurvey, het eindrapport een comment en de chat één regel (#1728) | `handmatig`: of iets een echt besluit is en of een rapport feiten of een besluit bevat is inhoud, geen structuur; geen script beoordeelt de survey of het uitvoerkanaal (comment versus chat). De regel staat in `AGENTS.md` (afronding en overdracht), uitgewerkt in `CONTRIBUTING.md`, "Afronding aan de eigenaar". | Handmatig bij elke review van een afronding: (1) zonder besluit is de chat één regel met link naar de eindrapport-comment, geen survey; (2) met besluit of blokkade komt het pad naar de lokale survey (3–5 opties met voor en tegen, aanbeveling) erbij; (3) niet-uitgevoerde controles staan in de eindrapport-comment; (4) geen details van een onverholpen securitybevinding in comment of survey |
| Maximaal drie wederzijdse reviewrondes per PR zonder eigenaarsbesluit — **deels bewaakt sinds #1601** | De rondelimiet uit de wederzijdse reviewworkflow in `AGENTS.md` geldt voor beide agents; CI houdt nog geen teller per PR bij. Voor de automatische issue-beurt (`claude-issue-turn.yml`) is er wél een harde bovengrens: na drie eerdere runs voor hetzelfde issue start de poort geen run meer en gaat de beurt naar de eigenaar (`MAX_RUNS` in `claude-issue-turn-gate.js`). Het tellen van de reviewrondes zelf ("Fase: review"-aanvragen op het issue) staat bij een verwerkingsrun van de bot in de prompt, niet in code. Bij een review door de bot van een Codex-PR telt de poort de rondes wél in code (verschillende aangeboden SHA's, `MAX_REVIEW_ROUNDS`, #1727). | `claude-issue-turn-gate.test.js` voor de runbovengrens en de reviewrondes van de bot; de teller per PR blijft een los issue indien gewenst |

### Agent-isolatie — afspraken, nog geen technische locks

Sinds de instructiewijziging van 2026-10-04 mogen Codex en Claude Code beide ontwikkelen.
`AGENTS.md` legt één implementer per taak, een eigen branch/worktree per sessie, gescheiden
scopes en wederzijdse review op een vastgelegde head-SHA vast; een release via `/release` is
uitgezonderd en gaat one-shot zonder review van de andere agent (#1604). `source:` blijft herkomst;
implementer, reviewer en fase staan afzonderlijk bij de taak. De taak-/runtime-afspraken zijn geen technische locks. De CI-guard `check-agent-instructies.py`
bewaakt wel dat CLAUDE.md-stubs leeg blijven, skillkopieën gelijk zijn aan hun bron, codeblokken zijn afgesloten, er geen bekend tweede laadpad bestaat en de omvang binnen het plafond blijft; negatieve tests en een mutatietest bewijzen voor die gevallen dat overtredingen falen.

Een issuecomment is geen atomische taakclaim; voorlopig mogen alleen vooraf toegewezen,
gescheiden taken parallel starten. Gedeelde contracten/schema's tellen als overlap, ook zonder
Git-conflict. Een technische claimvoorziening zou afzonderlijk moeten worden gerealiseerd.

De debugscriptset is nog niet per sessie geïsoleerd: `Start-Debug.ps1` stopt bestaande services.
Daarom is één vooraf gereserveerde runtime-eigenaar vereist voor services, migraties en gedeelde
testdata. Parallelle runtimes wachten op geverifieerde isolatie van poorten, processen, PID/log/
tempbestanden, databases en externe integraties. Deze wijziging realiseert die isolatie niet.

Geplande reviewruns mogen alleen een expliciet aangevraagde review uitvoeren; label plus fase,
implementer/reviewer, gekoppelde PR en head-SHA moeten overeenkomen. Bestaande automatiseringen
moeten vóór gebruik aan dat contract worden getoetst. Betrouwbare polling, rondetelling en
exclusiviteit zijn niet door deze instructiewijziging bewezen.

### Drie mappen zonder testproject, nu met een startpunt (#1302)

`Database.Postgres.Cli/`, `MigrationTools/` en `Tools/` hadden geen enkele test. Per map is bepaald
welke logica testbaar én risicovol genoeg is; een CLI-wrapper die alleen argumenten doorgeeft is dat
niet, parsing- en vertaallogica wel.

| Project | Wat er getest wordt | Waarom juist dat |
|---|---|---|
| `Database.Postgres.Cli.Tests` (11) | `CliArgumentParser` | Bepaalt of `deploy.yml` migraties toepast, `his`-tabellen aanmaakt of demodata seedt. Een verkeerde uitkomst is een verkeerde deploy. |
| `MigrationTools.Tests` (11) | `IdMapRegistry`, `TableCopier.ResolveValue` | De enige plek in de cutover-kopie waar een fout **stil** is: geen exception, maar een rij die naar het verkeerde bovenliggende record wijst. |
| *(retired in #1411)* | Token-capturetool en tests verwijderd; zie [`docs/SPORTLINK-AUTOLOGIN.md`](SPORTLINK-AUTOLOGIN.md). | |

Drie dingen die daarvoor nodig waren, en die de moeite van het onthouden waard zijn:

**Top-level statements zijn niet testbaar.** `Database.Postgres.Cli/Program.cs` gebruikt ze, en die
compileren naar een onbereikbare `<Main>$`. De argumentafhandeling is daarom verhuisd naar
`CliArgumentParser`. Dat is geen stijlkeuze: zonder die verplaatsing valt er niets te asserten
zonder het programma daadwerkelijk te starten — dezelfde reden als regel 3 voor `@code`-blokken.

**`internal` plus `InternalsVisibleTo`, niet `public`.** `TableCopier.ResolveValue` en de twee
helpers in de inmiddels verwijderde token-capturetool waren van `private` naar `internal` gegaan. Ze hoorden niet bij het
publieke oppervlak van die programma's; ze horen alleen bevraagbaar te zijn door hun eigen tests.

**De eerste test was meteen rood, en terecht.** `WriteRefreshTokenToSettings` schreef een
`local.settings.json` zónder `Values`-object gewoon terug — zonder het token, zonder foutmelding,
met een succesmelding aan de aanroeper. Dat is nu een expliciete `InvalidOperationException`, met
een vangnet achteraf voor elk toekomstig pad waarlangs de schrijfactie wordt overgeslagen.

---

## 7. Hoe je hiermee werkt

```bash
# Alle codekwaliteitsguards lokaal, zelfde volgorde als CI:
bash scripts/ci/check-tier-duplicatie.sh
bash scripts/ci/check-interne-duplicatie.sh
bash scripts/ci/check-blazor-codebehind.sh
bash scripts/ci/check-blazor-inline-styles.sh
bash scripts/ci/check-gelinkte-bronbestanden.sh
bash scripts/ci/check-codekwaliteit-valkuilen.sh
bash scripts/ci/check-bestandsgrootte.sh
bash scripts/ci/check-regelregister.sh
python3 scripts/ci/check-agent-instructies.py
python3 scripts/ci/check-agent-instructies.test.py
python3 scripts/ci/sync-skills.py

# Alleen als je de guard zelf wijzigt (draait ~40 s): mist een test voor een regel, dan overleeft een mutant
python3 scripts/ci/check-agent-instructies.mutaties.py

# Controleert alleen dat CA1502/1505/1506 in .editorconfig op error staan (#1945); de overtreding
# zelf vangt `dotnet build sportlink-wedstrijdzaken.slnf -c Release`:
bash scripts/ci/check-analyzer-complexiteit.sh

# Skill in .agents/skills/ gewijzigd? Schrijf de kopie voor Claude Code:
python3 scripts/ci/sync-skills.py --schrijf
```

Alle guards lezen enkel bestanden — geen database, geen secrets, geen SDK. Sinds #1945 geldt dat ook
voor `check-analyzer-complexiteit.sh`: CA1502/1505/1506 zijn compileertijd-analyzers op severity
`error`, dus de gewone solutionbuild vangt een overtreding; de guard bewaakt alleen dat
`.editorconfig` ze op `error` laat staan (anders glipt een overtreding stilzwijgend door).

Een guard die faalt omdat je iets hebt verbeterd, zegt welk getal in
`scripts/ci/codekwaliteit-plafonds.txt` moet. Neem dat over in dezelfde PR — winst die niet wordt
vastgezet, lekt binnen een paar PR's weg.

**Over de nultolerantie naar boven.** Bij een getal van vier cijfers verschuift de tier-meting soms
een of twee regels door toeval: twee bestanden krijgen onafhankelijk van elkaar een identieke
regel. Dat is tijdens het invoeren zelf gebeurd — de merge van #1254 haalde 73 gedupliceerde regels
uit het thema-paar en bracht er elders netto 2 terug. Het antwoord daarop is het plafond opnieuw
vastleggen, met de reden erbij, en **niet** een marge naar boven inbouwen. Zo'n marge is precies de
ruimte waarin echte groei ongemerkt past: vijf PR's van elk twee regels zijn samen een nieuw
gekopieerd blok, en geen van vijf zou zijn opgevallen.

### Grenzen van instructiehandhaving

**Instructies versus memory.** Het expliciete eigenaarsbesluit is leidend. Een memory-notitie over
een besluit vermeldt besluitdatum, PR, geldende afspraak en uitrolstatus (draft/ongemerged, develop,
main): een nog ongemergede PR betekent dat de gedeelde branches nog de vorige tekst bevatten. Bij
sessiestart wordt die status gecontroleerd en worden oude verboden niet als actuele instructie herhaald.
Memory geeft geen extra merge- of deploybevoegdheid. (Verplaatst uit `AGENTS.md` bij #1580; de
kernregel staat daar nog.)

De skillguard vergelijkt alle bestanden van elke skill met zijn kopie; skills die uitsluitend voor
Claude Code bestaan staan op `scripts/ci/skills-alleen-claude.txt` en hebben geen kopie. De stubguard
bewijst dat een stub leeg is, niet dat Claude Code de import laadt (handmatig vastgesteld bij #1579)
en niet dat Codex het hele bestand ziet: Codex leest standaard maximaal 32 KiB aan projectinstructies
(`project_doc_max_bytes`, zie #1580). De omvangcontrole bewaakt de bytes in de repository; ze bewijst
niet wat een gebruikersinstelling op een andere machine doet, en een vertrouwd project met een
projectconfig kan het budget wél verhogen — daarom weigert de guard die sleutels in `.codex/config.toml`:
het budget moet binnen de standaard passen. Zie regel 5, *Omvang*, voor het onderhoudsdoel en de vaste werkplafonds.
De toelatingsmatrix hierboven volgt de documentatie van de clientversies waartegen is getoetst (Claude Code 2.1.x,
Codex 0.158.0); native Windows, junctions en case-insensitieve bronselectie zijn niet beproefd. De
fencecheck toetst `AGENTS.md` en alle Markdown in de skillmappen, ook de faseprocedures.
De guard controleert lokale procedurelinks in de lopende tekst, ook op ingesprongen vervolgregels
in lijsten. Fixtures onderscheiden die tekst van ingesprongen en afgebakende codevoorbeelden.
De controle dekt de geteste Markdown-vormen. Ankers, externe URLs, andere samengestelde
Markdown-constructies en het daadwerkelijk lezen door de agent vallen buiten dit bewijs.
De guard leest UTF-8 expliciet voor Windows/macOS; zijn tests en registervermelding draaien in CI.

De gedeelde Claude-allowlist geeft geen algemene automatische toestemming meer voor merge,
release, API-mutaties, push/tag, checkout/stash of branch-/bestandsverwijdering. Native permissies
zijn aanvullend: eigenaarsautorisatie blijft vereist. Dit is geen OS-vergrendeling, GitHub branch
protection of handhaving van de Codex-toolpermissies; persoonlijke overrides en handmatige shell-
commando's kunnen ruimer zijn. Zulke overrides heffen de gezamenlijke werkinstructies niet op.
