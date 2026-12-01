# Planner API — Architectuur & Richtlijnen

Dit document definieert de regels, beperkingen en API-contract voor de Veldplanner API. Het is de enige bron van waarheid voor de planningslogica.

> **Twee leesaanwijzingen.**
>
> 1. **Schema- en typenotatie volgt de SQL Server-tier** (`dbo.Velden`, `NVARCHAR`, `DATETIME2`).
>    Op de Postgres-tier bestaan dezelfde objecten onder lowercase snake_case-namen met
>    Postgres-types (`public.velden`, `text`, `timestamptz`) — zie
>    [ARCHITECTUUR.md](ARCHITECTUUR.md) §5.4. Beide tiers zijn gelijkwaardig en dragen dezelfde
>    elf `planner/*`-routes.
> 2. **Velddefinities, dagvensters en speeltijden hieronder zijn voorbeeldconfiguratie van één
>    club**, geen architectuurregel. Ze komen uit `dbo.Velden` / `dbo.VeldBeschikbaarheid` /
>    `dbo.Speeltijden` en zijn per club instelbaar via de Admin GUI. De buffers, de
>    veldcapaciteitsregel en de rangorde van de auto-planner zijn wél regels.

## Laadpad van de veldbezetting (#1994)

Het contract van `planner/veldbezetting` blijft gelijk: Sportlink is leidend en de bronstatus bewaart het werkelijke
raadpleegtijdstip. De overlay hergebruikt de geverifieerde `(PublicMatchId, wedstrijdnummer)`-paren uit de eigen dagregels;
alleen onbekende of tegenstrijdige paren vragen een extern detail op. De dagrepositories koppelen op club + wedstrijdcode
en leveren uitsluitend `PublicMatchId == VerifiedPublicMatchId`; die cache wordt gevuld na `VindEenduidigeMatch` in
de warmup of de paneellookup. Nummer 1 (clubwedstrijd), nul en ontbrekende nummers blijven via de detailaanroep lopen.
Een reeds opgeslagen nummer blijft leidend.
SQL Server en Postgres voeren alle bestaande upserts/verwijderingen/retentie in één providerbatch binnen dezelfde
transactie uit. Dit beperkt netwerk-wachtrondes zonder schemawijziging.

De bestaande voorbereidingstimer houdt zijn twee dagelijkse runs en het 28-dagenvenster. Eerst komen bekende speeldagen;
daarna volgen ontbrekende dagen uit de eerstvolgende vier zaterdagen, ontdubbeld en begrensd. Zo is voorbereiding niet
meer afhankelijk van aanwezigheid van die zaterdagen in de wedstrijdentabel. Bij databasefouten blijft de timer stoppen;
drie opeenvolgende fouten stoppen de run. Extra zaterdagen verdringen zo geen bekende speeldagen. Een succesvolle lege
lijst is geldig; een foutrespons wordt niet als lege dag opgeslagen. Per run worden aantallen en duur in ms gelogd.

De Blazor-pagina bezit een cache van maximaal acht succesvolle dagen, maximaal twee minuten oud. Alleen antwoorden met
een geslaagde Sportlink-raadpleging en tijdstip zijn bruikbaar. Een datumwissel toont de kopie vóór het opnieuw ophalen;
het scherm vermeldt dat de actuele stand wordt gecontroleerd. De bestaande servercache geldt maximaal 60 seconden;
het weergegeven raadpleegtijdstip blijft dat van de bronrespons, ook bij een cachetreffer. Een mislukte hercontrole wist de cache-entry. Per datum
worden lopende aanvragen gedeeld; er draait hooguit één achtergrondaanvraag tegelijk. De voorgrond wacht niet op de
hele vooruitlaadrij. Nieuwe datumkeuze stopt de oude rij na de lopende aanvraag. Clubwisseling, eigen mutatie en dispose
verhogen de generatie, wissen de cache en annuleren de clubgebonden aanvragen. Bij een veldwijziging blijft de zichtbare
tabel tijdens de hercontrole staan zodat de bevestiging in het paneel zichtbaar blijft. Vooruitladen stopt bij een verlopen
token zonder een interactieve login te starten. Geen localStorage of serviceworker-cache.

Een compleet koude dag zonder bekende sleutels kan nog op Sportlink wachten. De verbetering belooft geen vaste
productielatentie; browsermetingen met vertraagde synthetische antwoorden en database-integratietests onderscheiden we
van live acceptatie. Er zijn geen nieuwe Azure-resources, tiers of timers. Vooruitladen kan maximaal drie extra aanvragen
na de eerste zaterdag opleveren (vier bij een andere weekdag). De timer voegt maximaal vier datumaanvragen per run toe
als alle zaterdagen ontbreken (maximaal acht per dag, exclusief detailaanroepen voor nieuwe blokken). Uitvoertijd wordt
gemeten; werkelijk Azure-verbruik en beschikbare gratis quota moeten vóór productie-uitrol worden gecontroleerd.

## Doel

Geautomatiseerde veldbeschikbaarheidscontrole voor oefenwedstrijden op **[Sportparklocatie]**. Wanneer iemand (via email, WhatsApp of andere kanalen) een wedstrijd wil plannen, controleert de API de beschikbaarheid en geeft aan of de gewenste datum/tijd mogelijk is — of stelt alternatieven voor.

---

## Velddefinities — voorbeeldconfiguratie van één club

De onderstaande indeling is seeddata uit `dbo.Velden`/`dbo.VeldBeschikbaarheid`, beheerbaar via
**WZ Instellingen → Velden** (#679). Een fork vult hier zijn eigen sportpark in.

| Veld | Kunstlicht | Beschikbaar voor planner | Opmerkingen |
|------|-----------|-------------------------|-------------|
| Veld 1 | Ja | Alleen zaterdag | Training ma-do |
| Veld 2 | Ja | Alleen zaterdag | Training ma-do |
| Veld 3 | Ja | Alleen zaterdag | Training ma-do |
| Veld 4 | Ja | Alleen zaterdag | Training ma-do |
| Veld 5 | **Nee** | Ma-do + zaterdag | Geen licht, zonsondergang-limiet |
| Veld 6 | — | **Nooit** | Niet functioneel |

**Voorkeursvolgorde velden:** Veld 1 > Veld 2 > Veld 3 > Veld 4 > Veld 5

Veld 5 wordt alleen toegewezen als veld 1–4 volledig bezet zijn in het gevraagde tijdvenster.

---

## Beschikbaarheidsregels per dag — voorbeeldconfiguratie van één club

| Dag | Beschikbare velden | Tijdvenster | Bijzonderheden |
|-----|-------------------|-------------|----------------|
| Maandag–Donderdag | Veld 5 alleen | 18:00 – zonsondergang | Geen kunstlicht, sportpark overdag gesloten |
| Vrijdag | **Geen** | — | Geen wedstrijden toegestaan |
| Zaterdag | Veld 1–4 + Veld 5 | 08:30 – 22:00 (veld 1–4) / 08:30 – 17:00 (veld 5) | 10 min buffer tussen wedstrijden |
| Zondag | **Geen** | — | Geen wedstrijden toegestaan |

---

## Planningsregels

### Buffer tussen wedstrijden
- **Standaard buffer:** 15 minuten tussen opeenvolgende wedstrijden op hetzelfde veld. In Veld optimalisatie is
  het de waarde in het veld **Buffer (min)** op de pagina en geldt hij voor elke wedstrijd (WZ-ADR-014)
- **Uitzondering:** 10 minuten voor overvolle programma's (configureerbaar via `dbo.AppSettings` of API parameter)
- **Dynamische buffer:** bij optimalisatie wordt resterende ruimte tot de gewenste eindtijd (16:15) verdeeld als extra buffer (max 30 min)
- **Team-specifieke buffers:** Configureerbaar via `dbo.TeamRegels` tabel
- **Afronden:** alle aanvangstijden worden naar boven afgerond op 5 minuten (voetbalconventie)

### Teamspecifieke uitzonderingen (dbo.TeamRegels)

| Team | Regel | Waarde | Toelichting |
|------|-------|--------|-------------|
| [Heren 1] | BufferVoor | 60 min | 1 uur voor de wedstrijd geen andere wedstrijden op hetzelfde veld |
| [Heren 1] | BufferNa | 30 min | 30 min na de wedstrijd geen andere wedstrijden op hetzelfde veld |

Ook ondersteund:
- `VoorkeurVeld`: team speelt bij voorkeur op een bepaald veld, optioneel met een tijd. Sinds #666 wordt
  deze regel daadwerkelijk toegepast door de auto-planner (als eerste laag in de rangorde); daarvoor werd
  hij opgeslagen en in de GUI getoond zonder enig effect op de planning.

Voorkeurstijden per team staan niet in `dbo.TeamRegels` maar in `dbo.TeamVoorkeurTijden` (per `DagVanWeek`).

### Zonsondergang-beperking (velden zonder kunstlicht)
- Wedstrijd moet eindigen uiterlijk **15 minuten na zonsondergang** (#1409, `PlannerShared.SunsetUitloopMinuten`; één constante voor beide databasetiers). Het veld wordt tot zonsondergang + 15 min begrensd
- Zonsondergang berekend via NOAA solar algorithm voor de clublocatie ([breedtegraad]°N, [lengtegraad]°E) — coördinaten configureerbaar in `dbo.AppSettings`
- Opgeslagen in `dbo.Zonsondergang` tabel (handmatige overrides mogelijk)
- Een wedstrijd die binnen 20 minuten vóór zonsondergang of (binnen de uitloop) erna eindigt, krijgt een waarschuwing; na zonsondergang als "N min ná zonsondergang" in plaats van een negatieve marge

### Standaard voorkeurstijd per leeftijdscategorie (zachte regel)

Per leeftijdscategorie staat een standaard voorkeurstijd in `dbo.Speeltijden.StandaardVoorkeurTijd`,
instelbaar per club via **WZ Instellingen → Speeltijden** (#666). De auto-planner gebruikt die tijd
voor teams die géén eigen rij in `dbo.TeamVoorkeurTijden` hebben.

Leeg laten betekent: geen streeftijd — de planner kiest dan het eerst beschikbare slot. De waarden zijn
clubbeleid en staan bewust **niet** hardcoded in C#; vóór #666 stond er wel een vaste staffel in code,
die alleen als sorteersleutel werd gebruikt en nooit als streeftijd.

Dit zijn voorkeuren, geen harde beperkingen.

---

## Veldcapaciteit (deelveld-wedstrijden)

Een veld heeft capaciteit **1.00**.

| Veldafmeting | Betekenis | Gelijktijdig op 1 veld |
|-------------|-----------|----------------------|
| 0.25 | Kwart veld | 4 wedstrijden |
| 0.50 | Half veld | 2 wedstrijden |
| 1.00 | Heel veld | 1 wedstrijd |

**Regel:** som van overlappende `Veldafmeting` op hetzelfde veld op hetzelfde moment moet ≤ 1.00 zijn.

> **Bron van `Veldafmeting`: per-wedstrijd Sportlink-subpositie, leeftijdscategorie alleen als
> terugval (#1194).** Vóór deze fix kwam `Veldafmeting` uitsluitend uit de tabel hieronder
> ("Speeltijden per leeftijdscategorie") — een teaminstelling, niet een per-wedstrijd gegeven. Een
> team kan bij Sportlink echter ad-hoc een halve-veld-boeking krijgen, ook als de standaard voor die
> leeftijdscategorie een heel veld is (of, zoals bij vlaggen-/veteranenteams zoals "V+1", er
> helemaal geen `speeltijden`-rij bestaat). Sportlink geeft die halve-veld-boeking door als suffix
> in de bestaande `veld`-tekst zelf ("veld 3 A" versus kaal "veld 3") — exact dezelfde
> `A`/`B`/`A1`/`A2`/`B1`/`B2`-subpositie die de Kwartbanen-sectie hieronder al beschrijft.
>
> `FunctionApp.Postgres.Planner.AutoPlanService.VeldafmetingVoorWedstrijd` (`VeldbezettingAsync` en
> `PlanWedstrijden`/`AutoPlanAsync`) resolveert daarom eerst de subpositie via de bestaande
> `Planner.Shared.VeldResolver.Resolve`, en vertaalt die met de nieuwe
> `VeldResolver.SubpositieFractie` naar een `Veldafmeting` — hetzelfde ene vertaalpunt als de
> Kwartbanen-matching hieronder, geen tweede kopie. Alleen wanneer Sportlink geen suffix meegeeft
> valt dit terug op de leeftijdscategorie-tabel. `veld_subpositie`
> (`Database.Postgres/KnownEntities.cs`) wordt bewust **niet** tijdens de sync gevuld voor deze fix:
> de resolutie gebeurt al bij het lezen (dezelfde "C#-only, niet SQL-side/sync-side herbouwd"-regel
> als de rest van deze sectie), dus een extra opgeslagen kolom zou een tweede, potentieel
> verouderende bron naast de altijd-actuele `veld`-tekst zijn geweest.
>
> **Blazor-kant (`BlazorAdmin/Services/GanttLayout.cs`):** de Dagplanning-Gantt had daarnaast een
> eigen bug — de verticale positie van een balk kwam al uit de subpositie-suffix, maar de hoogte
> kwam los daarvan uit de server-`Veldafmeting`. Bij een team met "heel veld" als standaard dat een
> halve-veld-boeking kreeg, positioneerde de balk half maar tekende hij heel hoog: hij liep door in
> de rij van het volgende veld. `GanttLayout.Bereken` leidt top én hoogte nu uit dezelfde
> subpositie af (met een defensieve clamp die een balk sowieso nooit buiten zijn rij laat renderen).

**Voorbeeld efficiënt plannen:**
- 2× JO9 (0.25) op één helft + 1× JO11 (0.50) op de andere helft = 1.00 → veld vol

### Kwartbanen: hoe een veld verdeeld wordt (#666)

Een veld bestaat uit **vier kwartbanen**: `A1`, `A2`, `B1`, `B2`. Die labels zijn de `VeldSubpositie` en
komen terug in de Sportlink-veldstring ("Kunstgras 1 A2").

> **Veldstring → veldnummer: één matching, op drie plekken identiek (#707, #719).** Sportlink levert het
> veld als `<veldnaam>[ <subpositie>]`; `dbo.Velden` bevat alleen de veldnaam. Een treffer is een exact
> gelijke veldnaam, óf een veldnaam gevolgd door een spatie en de subpositie — **langste veldnaam eerst**,
> zodat `veld 1 achter B` bij "veld 1 achter" hoort en niet bij "veld 1".
>
> Dit stond ooit als `LEFT(veld, 6)` in de SQL-paden. Die afkap vereist dat élke veldnaam maximaal zes
> tekens is én in de eerste zes uniek, en dat is twee keer niet waar: `veld 10` werd `veld 1` (bezetting
> op het verkeerde veld, waarna veld 10 vrij leek → **dubbele boeking**) en `hoofdveld` matchte niets en
> viel volledig uit de bezetting. De matching zit nu in `Planner.Shared.VeldResolver.Resolve` (C#,
> tier-agnostisch — sinds #819 verplaatst uit `PlannerShared.ResolveVeld`; die methode en
> `AutoPlanService.NormaliseerVeld` zijn nu dunne delegaties, gedrag ongewijzigd),
> `VeldResolutie.SqlOuterApply` (SQL Server-specifieke SQL-generatie vanuit C#) en de view
> `planner.AlleWedstrijdenOpVeld`.
>
> De view staat op **twee** plekken — het DB-project én `Script.PostDeployment1.sql` — en CI rolt alleen
> dat laatste uit. `VeldResolutieDriftTests` faalt als ze uiteenlopen of als de zes-tekens-afkap
> terugkomt.
>
> **Postgres-tier (#819):** de Postgres-vertaling van deze view (`Database.Postgres/PostgresPlannerViewGenerator.cs`)
> bouwt de veldresolutie bewust **niet** opnieuw in SQL na — dat zou een derde, onafhankelijke kopie
> van deze matching zijn. De view levert daar de ruwe, ongeresolveerde veldstring terug;
> `PostgresPlannerAvailabilityReader` resolveert die met exact dezelfde `Planner.Shared.VeldResolver`
> die ook de SQL Server-tier gebruikt. Zie de doc-comment op `PostgresPlannerViewGenerator` voor de
> volledige motivatie en voor een empirisch gevonden hoofdlettergevoeligheidsverschil tussen SQL
> Server's collatie en Postgres' regex-operator (opgelost met `~*`; gerelateerd aan #820).

| Veldafmeting | Banen | Toegestane plekken |
|---|---|---|
| 0.25 | 1 | `A1`, `A2`, `B1` of `B2` |
| 0.50 | 2 aangrenzend | `A` (banen 1+2) of `B` (banen 3+4) — niet dwars door het midden |
| 1.00 | 4 | geen subpositie |

`FieldScheduler.PastOpVeld` houdt per kandidaattijd bij welke banen al bezet zijn door wedstrijden die op
dat moment overlappen, en kiest daaruit de eerste vrije plek (`EersteVrijeSubpositie`).

**Waarom dit zo moest:** de oude toewijzing keek alleen naar het *aantal* gelijktijdige wedstrijden — de
eerste kreeg `A1`, de tweede `A2`, de derde `B1`. Twee fouten volgden daaruit. Een halfveldwedstrijd op
`A` (banen 1+2) plus een kwartveldwedstrijd leverde `A2` op, precies bovenop de eerste. En met `A1` en `B1`
bezet en `A2` vrij koos hij alsnog `B1`. De capaciteitscheck telde uitsluitend de fracties op, dus
numeriek leek dat te passen (0,5 + 0,25 = 0,75 ≤ 1,00) terwijl de banen botsten.

Bij handmatig verslepen bepaalt de verticale droppositie in de rij welke baan het wordt, zodat een
kwartveldwedstrijd bewust op `A2` gezet kan worden in plaats van op de eerste vrije plek.

### Speeltijden per leeftijdscategorie

> **Dit is seeddata, geen architectuurregel.** De waarden hieronder zijn de seed uit
> `Database/Script.PostDeployment1.sql` (`dbo.Speeltijden`); elke club past ze aan via
> **WZ Instellingen → Speeltijden**. Ze staan hier zodat het algoritme hieronder leesbaar is.

| Categorie | Veldafmeting | Helften | Helft (min) | Rust (min) | Totaal (min) |
|-----------|-------------|---------|-------------|------------|-------------|
| JO6 | 0.25 | 2 | 15 | 10 | 40 |
| JO7 / JO8 / JO9 | 0.25 | 2 | 20 | 10 | 50 |
| MO7 / MO8 / MO9 | 0.25 | 2 | 20 | 10 | 50 |
| JO10 | 0.25 | 2 | 25 | 15 | 65 |
| MO10 | 0.25 | 2 | 25 | 15 | 65 |
| JO11 / JO12 | 0.50 | 2 | 30 | 15 | 75 |
| MO11 / MO12 | 0.50 | 2 | 30 | 15 | 75 |
| JO13 | 1.00 | 2 | 30 | 15 | 75 |
| MO13 | 1.00 | 2 | 30 | 15 | 75 |
| JO14 / JO15 | 1.00 | 2 | 35 | 15 | 85 |
| MO14 / MO15 | 1.00 | 2 | 35 | 15 | 85 |
| JO16 / JO17 | 1.00 | 2 | 40 | 15 | 95 |
| MO16 / MO17 | 1.00 | 2 | 40 | 15 | 95 |
| JO18 / JO19 / JO23 | 1.00 | 2 | 45 | 15 | 105 |
| MO18 / MO19 / MO20 / MO23 | 1.00 | 2 | 45 | 15 | 105 |
| G | 0.50 | 2 | 30 | 15 | 75 |
| VR | 1.00 | 2 | 45 | 15 | 105 |
| 1-99 | 1.00 | 2 | 45 | 15 | 105 |
| 35+ | 0.50 | 1 | 20 | 0 | 20 |
| VR30+ | 0.50 | 1 | 20 | 0 | 20 |

**Totaal = helften × helft + rust, zonder buffer** (#1962, WZ-ADR-014). De server berekent het totaal bij elke
opslag (`Planner.Shared.SpeeltijdBerekening`); de buffer staat op de optimalisatiepagina. 35+ en VR30+ zijn
KNVB-toernooivormen op vrijdagavond (1 × 20 minuten, half veld, standaard voorkeurstijd 20:00); migratie 054 en de
SQL Server-PostDeployment voegen ze toe voor elke club die al speeltijden heeft (de democlub krijgt ze via zijn kopie van
de primaire club). Sportlink levert deze teams als "Senioren"/"Senioren
Vrouwen" aan; de optimalisatie herkent ze aan de teamnaam (`TeamNaamNormalisatie.VeteranenSpeeltijdSleutel`,
`AutoPlanRegels.OptimalisatieSpeeltijdSleutel`). Tot #1962 telden de senioren 10 minuten buffer mee (115, #291).

---

## Algoritme (verwerkingsvolgorde)

```
1. Resolve match parameters from Speeltijden (duration, field fraction)
2. TEAM CONFLICT CHECK — does this team already have a match on this date?
   → If yes: return immediately with conflict info, stop.
3. Load available fields for this day-of-week from VeldBeschikbaarheid
   → If no fields (Friday/Sunday): return "no matches on this day", stop.
4. Load all existing field occupations on this date
   (competition matches from his.matches + planner bookings from planner.GeplandeWedstrijden)
5. Load team-specific rules from TeamRegels (buffers, preferences)
6. Get sunset time for fields without lights
7. If preferred time given:
   → Try to assign at that exact time on best available field
8. If no time, or preferred time fails:
   → Scan all time slots, return best options as alternatives
9. Apply scheduling preferences (morning-first for youth, field priority)
```

---

## Codestructuur (intern)

`PlannerService` is een dunne facade die delegeert naar use-case services. Bestaande callers (PlannerFunctions, EmailProcessorFunction) roepen `PlannerService.*Async(...)` aan — de interne indeling is transparant.

De paden hieronder zijn relatief aan `FunctionApp/` (SQL Server-tier). Op de Postgres-tier staan
dezelfde services direct in `FunctionApp.Postgres/Planner/`, zonder `Services/`-submap.

| Service | Locatie | Verantwoordelijkheid |
|---|---|---|
| `PlannerService` | `Planner/PlannerService.cs` | Facade — delegeert naar services |
| `AvailabilityService` | `Planner/Services/` | CheckAvailabilityAsync, Doordeweeks |
| `AutoPlanService` | `Planner/Services/` | AutoPlanAsync, Toepassen, Veldbezetting — de enige dagplanning-optimalisatie |
| `RescheduleService` | `Planner/Services/` | CheckRescheduleAvailabilityAsync |
| `TeamScheduleService` | `Planner/Services/` | GetTeamScheduleAsync |
| `PlannerShared` / `FieldScheduler` | `Planner.Shared/FieldScheduler.cs` (tier-agnostisch, #888) | CanFitMatch, ValidateBevestigInterval, FindBezettingsConflict, constanten |
| `PlannerDataAccess` | `Planner/PlannerDataAccess.cs` | Facade → repositories in `Planner/Repositories/` |
| `ClubScope` | `Planner/ClubScope.cs` | ClubCode-resolutie + SQL-predicaten voor clubisolatie |

`FieldScheduler` is de pure scheduling engine — geen DB of API-calls, alleen slot-berekening op basis van beschikbaarheid en buffers.

---

## ClubCode-isolatie — harde eis (#573, #580)

> **Elke planner- en bezettingsquery is hard gescoped op ClubCode.** Een database bevat de
> productieclub én de ALLSTARS-demoklub; zonder filter belandt clubvreemde data in
> zoekresultaten *en* in beslislogica. Dat is zowel een planningsfout (onjuiste bezetting →
> foutieve "niet mogelijk"-antwoorden) als een data-isolatieprobleem.

Twee predicaten, omdat de tabellen verschillen:

| Tabelgroep | ClubCode | Predicaat |
|---|---|---|
| `planner.*`, `dbo.*` | NOT NULL | `[ClubCode] = @clubCode` |
| `his.*` | NULLABLE (migratie 001) | `ISNULL(x.[ClubCode], @primaireClubCode) = @clubCode` — via `ClubScope.HisFilter("x")` |

De NULL-tolerantie op `his.*` is bewust: niet-gestempelde legacy-rijen horen bij de primaire
club, precies zoals de backfill in migratie 001. Zonder die tolerantie zouden die wedstrijden
uit de bezetting vallen → **onderschatte bezetting → dubbele boekingen**.
ALLSTARS-rijen zijn altijd expliciet gestempeld en lekken dus nooit mee.

**Regels bij nieuwe of gewijzigde queries:**

1. Elke repository-methode die clubdata leest heeft een `string? clubCode = null` parameter.
2. Resolutie loopt via `ClubScope.Resolve(...)`: geen expliciete waarde → de primaire club van
   deze deployment. Nooit een lege string — dat schakelt het filter uit. Ontbreekt de instelling,
   dan volgt een `InvalidOperationException` (fail-explicit).
3. De view `planner.AlleWedstrijdenOpVeld` levert `ClubCode` en `Wedstrijdcode` per rij; consumers
   filteren zelf op club. Wijzig de view **op twee plekken tegelijk**:
   `Database/planner/Views/AlleWedstrijdenOpVeld.sql` (DB-project) én
   `Database/Script.PostDeployment1.sql` (`CREATE OR ALTER` — dit is het pad dat productie bereikt).
4. Uitzondering, bewust: `Speeltijden` en `TeamRegels` in `AutoPlanService` lezen de primaire club.
   Dat is KNVB-referentiedata en clubconfiguratie die de demomodus hergebruikt; er zijn geen
   ALLSTARS-rijen. Deze richting kan productie-antwoorden niet vervuilen.

---

## API-contract

### Endpoint: `POST /api/planner/check-availability`

#### Request
```json
{
  "datum": "2026-04-18",
  "aanvangsTijd": "10:00",
  "dagdeel": null,
  "leeftijdsCategorie": "JO11",
  "teamNaam": "[ClubCode] JO11-1",
  "tegenstander": "[Tegenstander] JO11-2",
  "wedstrijdDuurMinuten": null
}
```

| Veld | Verplicht | Beschrijving |
|------|-----------|-------------|
| datum | Ja | Gewenste datum (ISO format) |
| aanvangsTijd | Nee | Gewenste aanvangstijd ("HH:mm"), null = zoek beste slot |
| dagdeel | Nee | "ochtend" (08:30-12:00), "middag" (12:00-17:00) of "avond" (17:00-22:00) — beperkt vensters en alternatieven tot dat dagdeel; de grenzen staan in `Planner.Shared/DagdeelVenster.cs` (#1587). De response meldt het toegepaste dagdeel in `gecontroleerdDagdeel` |
| leeftijdsCategorie | Nee | Bepaalt de standaardduur en veldfractie. Zonder leeftijdscategorie is een positieve `wedstrijdDuurMinuten` vereist; zonder bekende positieve duur stopt de controle met een reden en zoekt zij geen slot of venster |
| teamNaam | Nee | Voor team-conflictcheck en team-specifieke regels |
| tegenstander | Nee | Administratief |
| wedstrijdDuurMinuten | Nee | Positieve duur die de standaardduur uit Speeltijden overschrijft |

#### Response Mode 1 — Met leeftijdsCategorie (specifieke toewijzing)

**Beschikbaar:**
```json
{
  "beschikbaar": true,
  "toewijzing": {
    "datum": "2026-04-18",
    "aanvangsTijd": "10:00",
    "eindTijd": "11:15",
    "veldNummer": 2,
    "veldNaam": "veld 2",
    "veldDeelGebruik": 0.50,
    "wedstrijdDuurMinuten": 75
  },
  "alternatieven": [],
  "waarschuwingen": []
}
```

**Niet beschikbaar:**
```json
{
  "beschikbaar": false,
  "toewijzing": null,
  "reden": "Alle velden bezet om 10:00 op zaterdag 18 april.",
  "alternatieven": [
    {
      "datum": "2026-04-18",
      "aanvangsTijd": "11:30",
      "eindTijd": "12:45",
      "veldNummer": 3,
      "veldNaam": "veld 3",
      "veldDeelGebruik": 0.50,
      "wedstrijdDuurMinuten": 75
    }
  ],
  "waarschuwingen": ["Veld 5 niet beschikbaar na 17:23 (zonsondergang)."]
}
```

#### Response Mode 2 — Zonder leeftijdsCategorie (beschikbare vensters)

```json
{
  "beschikbaar": true,
  "beschikbareVensters": [
    {
      "veldNummer": 5,
      "veldNaam": "veld 5",
      "van": "17:00",
      "tot": "19:20",
      "maxDuurMinuten": 140,
      "opmerking": "Zonsondergang 21:20, geen kunstlicht"
    }
  ],
  "waarschuwingen": ["Maandag: alleen veld 5 beschikbaar (veld 1-4 training)."]
}
```

#### Response — Team conflict

```json
{
  "beschikbaar": false,
  "teamConflict": {
    "wedstrijd": "[ClubCode] JO11-9 - [Tegenstander] JO11-3",
    "aanvangsTijd": "11:30",
    "eindTijd": "12:45",
    "veldNaam": "veld 4"
  },
  "reden": "[ClubCode] JO11-9 heeft al een wedstrijd op 16 mei: [ClubCode] JO11-9 - [Tegenstander] JO11-3 om 11:30 (veld 4).",
  "alternatieven": [],
  "waarschuwingen": []
}
```

### Endpoint: `POST /api/planner/bevestig`

Bevestigt een slot en schrijft naar `planner.GeplandeWedstrijden`.

```json
{
  "datum": "2026-04-18",
  "aanvangsTijd": "11:30",
  "veldNummer": 3,
  "leeftijdsCategorie": "JO11",
  "teamNaam": "[ClubCode] JO11-1",
  "tegenstander": "[Tegenstander] JO11-2",
  "aangevraagdDoor": "trainer@voorbeeld.nl"
}
```

**Server-side validatie en atomaire bezettingscontrole (#1134).** Dit endpoint parseert niet
alleen datum/tijd en slaat het interval op — vóór elke schrijfactie:

1. **Duur- en grenscontrole** (`Planner.Shared.PlannerShared.ValidateBevestigInterval`, gedeeld
   tussen beide databasetiers): duur moet positief zijn, mag niet onwaarschijnlijk groot zijn
   (max 480 minuten), en de eindtijd mag niet over middernacht heen wrappen. Faalt dit → 400.
2. **Atomaire bezettingscontrole vóór insert**, binnen één transactie met een
   transactiegebonden lock op (club, veld, datum) — `pg_advisory_xact_lock` op de Postgres-tier,
   `sp_getapplock` op de SQL Server-tier. Dit serialiseert gelijktijdige bevestigingen voor
   hetzelfde veld/dezelfde datum, zodat de bezettingscheck en de insert atomair zijn ten opzichte
   van een tweede, gelijktijdige aanvraag. De check zelf (`PlannerShared.FindBezettingsConflict`)
   gebruikt dezelfde volledig-vs-gedeeld-veld-semantiek als `check-availability`: twee gedeelde
   velden mogen naast elkaar zolang de som van hun veldfracties binnen 1.00 blijft, maar een
   overlappende volledige-veldbezetting is altijd een conflict. Twee reserveringen die elkaar
   precies aanraken (10:00–11:00 gevolgd door 11:00–12:00) zijn GEEN conflict — dat is bewust
   een ander (losser) regime dan de buffer die de planner-suggesties (`CanFitMatch`) hanteren voor
   nieuw voor te stellen sloten. Bij een conflict: 409 met een samenvatting van de botsende
   reservering, en er wordt niets opgeslagen.

Vóór deze fix ontbrak zowel de duurcontrole als de bezettingscontrole: twee overlappende
volledige-veldreserveringen kregen allebei HTTP 200 en werden allebei opgeslagen, en een duur
van 0 minuten gaf stilzwijgend een lege reservering.

---

## Beveiliging

> **De planner gebruikt geen function keys.** Het volledige vijf-lagen-model staat in
> [ARCHITECTUUR.md](ARCHITECTUUR.md) §8.2; hieronder alleen wat voor de planner-endpoints afwijkt.

### Endpoint-indeling

| Endpoint | Poort | Toelichting |
|----------|-------|-------------|
| Alle elf `planner/*`-endpoints, inclusief `populate-sunset` | Easy Auth + rol `admin` | De `HttpTrigger` staat op `AuthorizationLevel.Anonymous`; de autorisatie loopt via `EasyAuthHelper.RequireAdmin()`, niet via een function key. Op beide tiers via `AdminEndpoint.ExecuteAsync` (#1350; tot dan een eigen `HandleAsync`-wrapper op SQL Server en elf losse aanroepen op Postgres) |
| `sync-matches` | Easy Auth + rol `admin` (sinds #1350; tot dan een Function master key) | Sportlink-sync, alleen handmatig door de coördinator. Op de Postgres-tier heet de route `postgres/sync-matches` |
| `health` | Anoniem | Bewust publiek; geeft geen foutdetails prijs |

### Bescherming tegen misbruik

- Zonder geldig Bearer-token of zonder de rol `admin` → 401/403 (geen verwerking, geen kosten)
- Sinds #1350 accepteert geen enkel endpoint nog een Function key of Master key
- Server is de waarheid: de Blazor-rolgate is UX, `RequireAdmin()` is de datagrens

---

## Database schema (nieuwe tabellen)

### dbo.Velden
Velddefinities met type (vrije tekst, bijv. kunstgras/natuurgras) en verlichting. Elke vereniging
configureert dit naar eigen situatie — inclusief clubs met een ander aantal velden of uitsluitend
natuurgras. Volledig beheerbaar via WZ Instellingen → Velden in de Admin GUI (#679); daarvoor kon een
veld alleen via een directe database-wijziging worden toegevoegd.

| Kolom | Beschrijving |
|-------|-------------|
| VeldNummer | Uniek nummer (PK — deployment-breed, niet per club, zie `docs/ARCHITECTUUR.md` §2.1) |
| VeldNaam | Weergavenaam (bijv. "veld 1") |
| VeldType | Vrije tekst (bijv. `kunstgras` of `natuurgras`) — bepaalt welke velden ontlast worden bij de grasveld-ontlasten optimalisatie. Puur beschrijvend, geen vaste enum. |
| HeeftKunstlicht | Verlichting beschikbaar — bepaalt zonsondergang-beperking |
| Actief | Of het veld in gebruik is |

Voorbeeld seeddata: veld 1–4 kunstgras + kunstlicht, veld 5 natuurgras zonder kunstlicht, veld 6 inactief — elke club configureert dit naar eigen situatie.

### dbo.VeldBeschikbaarheid
Beschikbaarheidsvensters per dag van de week per veld. Bepaalt welke velden op welke dagen
beschikbaar zijn. Beheerbaar via WZ Instellingen → Velden (#679).

Optioneel gekoppeld aan een `dbo.VeldPeriode` via `PeriodeId` (#581): `NULL` is het
standaardregime en geldt buiten elke actieve periode (exact het gedrag van vóór #581). Is er voor
de club een actieve periode op de gevraagde datum, dan gelden uitsluitend de rijen met dat
`PeriodeId` — nooit een samenvoeging met het standaardregime, want periodes zoals "Zomerstop" en
"Competitie" zijn expliciet tegengestelde regimes. `PlannerAvailabilityRepository.GetAvailableFieldsAsync`
bepaalt dit per aanroep opnieuw aan de hand van de opgevraagde datum.

### dbo.VeldPeriode
Herbruikbaar regime met een vaste geldigheidsrange (`DatumVan`/`DatumTot`), bijv. "Zomerstop" of
"Competitie" (#581). Er mag nooit meer dan één actieve periode van dezelfde club tegelijk lopen —
overlap wordt bij het opslaan geweigerd (`AdminVeldPeriodeRepository.OverlaptMetAndereAsync`). Een
club zonder periodes heeft hier geen rijen; dat verandert niets aan het bestaande gedrag.

### dbo.VeldTraining
Terugkerende trainingsbezetting per veld per weekdag — een tweede, club-vrij-instelbare
bezettingsbron naast wedstrijden (#679, uitwerking van #581). Elke club legt zelf vast welke velden
op welke dag door training bezet zijn, en dat mag per dag verschillen (bijv. maandag ruim,
donderdag vol). Heeft (nog) geen periode-begrip: een trainingsblok geldt het hele jaar. Wil een
club dat trainingen tijdens de zomerstop niet meetellen, dan is dat vandaag nog handwerk (het
trainingsblok tijdelijk op `Actief = 0` zetten) — periode-scoping van trainingsblokken is bewust
buiten de scope van #581 gehouden en zou een vervolgissue zijn.

| Kolom | Beschrijving |
|-------|-------------|
| VeldNummer | FK naar dbo.Velden |
| DagVanWeek | ISO-dag 1–7 |
| VanTijd / TotTijd | Tijdvenster dat door training bezet is |
| Omschrijving | Vrije tekst (bijv. "JO15-2 training"), optioneel |
| Actief | Blok tijdelijk uitschakelen zonder te verwijderen |

`PlannerAvailabilityRepository.GetFieldOccupationsAsync` voegt actieve trainingsblokken toe als
derde bezettingsbron naast `his.matches` en `planner.GeplandeWedstrijden` — zowel de planner als de
e-mailpijplijn zien hierdoor automatisch een kleiner beschikbaar venster, zonder aparte integratie.
Een club zonder rijen in deze tabel houdt exact het gedrag van vóór deze feature.

### dbo.TeamRegels
Configureerbare teamspecifieke uitzonderingen (buffers, veld-/tijdvoorkeuren). Geen codewijzigingen nodig om regels toe te voegen.

### dbo.Zonsondergang
Vooraf berekende zonsondergangstijden per datum. Gevuld door NOAA-calculator, handmatig aan te passen.

### planner.GeplandeWedstrijden
Geplande wedstrijden geboekt via de API. Bevat status (Gepland/Bevestigd/Geannuleerd).

### planner.AlleWedstrijdenOpVeld (view)
Gecombineerde weergave van competitiewedstrijden (`his.matches`) met planner-boekingen. Enige bron voor veldbezettingsqueries.

### planner.HerplanVerzoeken
Reschedule requests with status tracking (Aangevraagd/InOverleg/Bevestigd/Afgewezen). Records the original match details and desired new time. Does NOT modify the actual match — that is a manual process in Sportlink.

---

## Auto-planner (`POST /api/planner/auto-plan`) — de enige dagplanning-optimalisatie

De auto-planner verdeelt alle wedstrijden van een dag over de beschikbare velden. **Sinds #666 is dit
de enige optimalisatie**: het losse endpoint `POST /api/planner/optimaliseer` en de bijbehorende
`OptimizationService` zijn vervallen. Dat tweede pad negeerde voorkeurstijden en prioriteiten volledig,
waardoor de twee knoppen in de GUI verschillende — en onderling tegenstrijdige — planningen opleverden.

### Definitie van "optimaal"

> Een planning is optimaal als elk team op zijn voorkeurstijd staat, en anders zo dicht mogelijk daarbij.

Compact plannen is expliciet **geen** doel. Tot #666 was het omgekeerde geïmplementeerd: lag het vroegste
vrije slot meer dan één buffer vóór de voorkeurstijd, dan pakte de planner dát slot. Een team met
voorkeur 14:30 belandde zo op 09:00 — vijf en een half uur ernaast — terwijl de tabel "OK" meldde.

### Rangorde: regels → voorkeuren → defaults

Per wedstrijd bepaalt `AutoPlanService.BepaalPlanDoel` het planningsdoel in deze vaste rangorde:

| Laag | Bron | Wat het oplevert |
|---|---|---|
| **0 — regels** | `dbo.TeamRegels`, `RegelType = 'VoorkeurVeld'` | Voorkeursveld + optioneel een tijd op die regel |
| **1 — voorkeuren** | `dbo.TeamVoorkeurTijden` voor de betreffende `DagVanWeek` | Voorkeurstijd van het team zelf |
| **2 — defaults** | `dbo.Speeltijden.StandaardVoorkeurTijd` | Standaardtijd van de leeftijdscategorie |
| **3 — niets** | — | Geen streeftijd: eerst beschikbare slot |

`BufferVoor`/`BufferNa` uit `dbo.TeamRegels` zijn geen laag maar een **randvoorwaarde**: die gelden altijd.

**Prioriteit beslist conflicten tussen teams.** Binnen elke laag worden wedstrijden verwerkt op
`Prioriteit` oplopend — **laag getal = belangrijker**, dezelfde conventie in `TeamVoorkeurTijden` én
`TeamRegels`. Wie eerder verwerkt wordt, claimt zijn plek eerst. Vóór #666 werd `Prioriteit` alleen
gebruikt om binnen één team de primaire voorkeursrij te kiezen, en dus nooit om te bepalen welk team
voorrang krijgt: een team met prioriteit 1 kon zijn voorkeurstijd verliezen aan een team met
prioriteit 10.

### Algoritme (FieldScheduler)

1. **Sorteervolgorde** — `(laag, prioriteit, streeftijd, leeftijdscategorie, teamnaam)`.
2. **Plaatsing** — met streeftijd loopt `FindAndOccupyNearTime` de kandidaattijden van de streeftijd naar
   buiten af (voorkeur, ±5, ±10, … tot ±90 min) en pakt het eerste haalbare slot; eerder gaat vóór later
   bij gelijke afstand. Is er een voorkeursveld, dan wordt dat veld bij élke kandidaattijd als eerste
   geprobeerd — een **zachte** voorkeur, zodat een team niet onplanbaar wordt als het veld vol zit.
   Zonder streeftijd valt de planner terug op het eerst beschikbare slot (`FindAndOccupyNextSlot`),
   met 09:00 als ondergrens.
3. **Ondergrens** — met een streeftijd is de ondergrens de veldbeschikbaarheid zelf, niet de vaste
   09:00-dagstart. Een team dat 08:30 wil en een veld dat om 08:00 opengaat, krijgt 08:30.
4. **Buffers** — `PastOpVeld` is de enige plek die bepaalt of een wedstrijd op een veld past, en bewaakt
   drie dingen tegelijk:
   - **Teamconflict** (#939) — het team van de kandidaat mag op géén enkel veld al ingepland staan
     binnen dit tijdvak. Deze check gaat vóór de capaciteitscheck en scant alle velden, niet alleen het
     veld dat op dat moment beoordeeld wordt: een team kan zichzelf niet dubbel boeken, ongeacht hoeveel
     andere velden er nog vrij zijn. Vóór #939 hield `FieldScheduler` bezetting alleen per veld bij, dus
     kon AutoPlan hetzelfde team tweemaal op hetzelfde tijdstip inplannen, op twee verschillende velden.
   - **Capaciteit** — wedstrijden die elkaar in tijd overlappen delen het veld; toegestaan zolang de som
     van de veldfracties binnen 1.00 blijft. Tussen zulke gelijktijdige wedstrijden hoort géén buffer:
     die staan naast elkaar, niet achter elkaar.
   - **Buffer** — wedstrijden die elkaar niet overlappen gebruiken het veld ná elkaar; daartussen geldt
     de grootste van de standaardbuffer en de teamspecifieke `BufferNa`/`BufferVoor` uit `dbo.TeamRegels`.
     Dezelfde buffer geldt ook tussen twee niet-overlappende wedstrijden van hetzelfde team, ook als die
     op verschillende velden staan.

   Deze controle zat vóór #666 alleen in `FindEarliestSlot`. Het pad dat op een voorkeurstijd plant keek
   uitsluitend naar capaciteit, waardoor wedstrijden rug-aan-rug werden ingepland met nul minuten ertussen
   en de 60-minutenregel van een eerste elftal simpelweg werd overgeslagen. Dat viel pas op toen dat pad
   door de precedence-wijziging de normale route werd.

### Bronnen van de optimalisatie: alleen app-instellingen (WZ-ADR-014)

Eigenaarsbesluit 2026-11-14, vastgelegd als **WZ-ADR-014** in [ARCHITECTUUR.md](ARCHITECTUUR.md) §9.
Veld optimalisatie is een rekenmodel van de club en staat los van de Planning. De Planning laat zien hoe
het in Sportlink staat (WZ-ADR-013, §8.8); de optimalisatie stelt voor hoe het beter kan.

| Wat | Bron in de optimalisatie |
|---|---|
| Welke wedstrijden, huidig veld en huidige tijd | Sportlink (via de synchronisatie); alleen voor het tabblad "Huidig" en als startpunt |
| Duur van een wedstrijd | **Speeltijden** (WZ Instellingen → Speeltijden): helften × helftduur + rust |
| Buffer tussen wedstrijden | Het veld **Buffer (min)** op de pagina, altijd, voor elke wedstrijd |
| Teambuffers en voorkeursveld | Teamregels (`BufferVoor`, `BufferNa`, `VoorkeurVeld`), altijd |
| Streeftijd | Clubbrede `OptimalisatieAanvang`, daarna teamregel of teamvoorkeur; als de clubtijd leeg is, blijft de standaardtijd van de leeftijdscategorie de terugval (#1979) |
| Velden en openingstijden | WZ Instellingen → Velden en de veldbeschikbaarheid |

Sportlinks speelduur, de "+ 15" van de Sportlink-veldplanner en de veldplanner-overlay worden in de
optimalisatie **niet** gebruikt. De speeltijd bevat geen buffer; de buffer staat alleen op de pagina.

`OptimalisatieAanvang` is één optionele starttijd per club. Een teamvoorkeur later dan deze tijd blijft
het doel; een eerdere voorkeur wordt tot deze tijd begrensd. Zonder clubtijd blijven de bestaande
standaardtijden per categorie gelden. De reguliere Planning en directe Sportlink-planning gebruiken de instelling niet.

**Volgorde.** Harde grenzen gaan voor: veldbeschikbaarheid, paginabuffer, `BufferVoor`/`BufferNa` en
geen team dubbel geboekt. Daarna bepaalt de rangorde hierboven de streeftijd (laag 0 teamregel, laag 1
teamvoorkeurstijd, laag 2 standaardtijd, laag 3 eerste vrije slot), binnen een laag op `Prioriteit`.

**Uitvoering.** #1960: duur alleen uit de speeltijden, paginabuffer en teamregels voor elke wedstrijd,
teambuffers via `TeamSleutelLookup` (`AutoPlanRegels.TeamBuffersVoorWedstrijden`), en de CI-guard
`check-planning-optimalisatie-scheiding.sh`. #1962: speeltijden met aantal helften, totaal zonder buffer, en
35+/VR30+ met hun eigen speeltijd (zie "Speeltijden per leeftijdscategorie").

**Teamsleutel.** Alle teamregels (voorkeursveld, voorkeurstijd, `BufferVoor`/`BufferNa`) vinden het team via
`TeamSleutelLookup`: een regel op "1" geldt ook voor "[club] 1". Vóór #1960 zochten de buffers op de exacte
schrijfwijze.

### Bezettingsduur bij de beschikbaarheidscontrole (#1814)

Dit gaat over het inplannen van een nieuwe wedstrijd naast de bestaande bezetting, niet over de
optimalisatie en niet over de Planning.

Ontbreekt in de databasebezetting zowel een positieve Sportlink-duur als een speeltijdenrij,
dan blijft de bronwedstrijd in de bezettingsview met een onbekende eindtijd. De lezers blokkeren
planning voor een herkenbaar veld met een getypeerde fout; de adminpoort geeft HTTP 409 met een
vaste, niet-identificerende melding. Zo wordt een onbekende duur nooit als vrij veld uitgelegd (#1814).
De niet-HTTP e-mailcaller laat dezelfde fout door naar de bestaande verwerkingsfoutafhandeling:
de trace wordt altijd bewaard, de verwerking krijgt status `Fout` en blijft voor de normale
begrensde retry beschikbaar. Er gaat geen beschikbaarheidsantwoord, generiek foutantwoord of
vervolgnotificatie uit; een verzendintentie en gelezen-markering worden niet gezet. De regressies
voor beide concrete tiers gebruiken een echte bronwedstrijd zonder beide duurbronnen.

### Handmatig verslepen in de tijdlijn

De berekende planning is met de muis aan te passen: een wedstrijdblok kan naar een andere tijd (stappen
van 5 minuten, zelfde afronding als de planner) of naar een ander veld gesleept worden. Dat gebeurt
volledig client-side in de code-behind `VeldOptimalisatie.razor.cs` (#1361; vóór die splitsing
`Dagplanning.razor.cs`); er is geen extra endpoint.

- Alleen de **optimale planning** is sleepbaar. De tab "Huidige situatie" is de stand uit Sportlink en
  blijft read-only.
- Na een zet worden `Status`, `VoorkeurAfwijkingMinuten`, `VoorkeurStatus`, het aantal te wijzigen
  wedstrijden en de geschatte eindtijd opnieuw bepaald met dezelfde regels als de server, zodat een
  handmatige zet net zo eerlijk beoordeeld wordt als een berekende.
- Na een zet controleert de pagina de hele planning opnieuw op conflicten: velddeeloverlap bij
  gelijktijdigheid, buffer bij opeenvolging op hetzelfde veld, en (#939) per team over alle velden heen
  gelijktijdigheid en buffer. Per overtreding toont hij welke twee wedstrijden het betreft. Een
  handmatige zet kan dus wel een onmogelijke planning opleveren, maar niet stilzwijgend.
- **Eén bron van waarheid (#1430).** Die controle en `FieldScheduler.PastOpVeld` gebruiken dezelfde code:
  `Planner.Shared/Planning/PlanningConflictRegels.cs` (`PlanningBufferRegels` voor de buffer-, overlap-
  en baanregels, `PlanningConflictDetectie` voor de controle over een hele planning). Blazor WASM
  refereert niet aan `Planner.Shared` (dat trekt Azure.Identity/AngleSharp/Newtonsoft.Json mee), dus
  `BlazorAdmin.csproj` compileert dít ene bestand mee als gelinkt bronbestand; het hangt daarom
  uitsluitend van de BCL af. `VeldOptimalisatie.razor.cs` roept alleen
  `BlazorAdmin/Services/VeldplanningConflictMeldingen` aan, dat DTO's naar invoer en conflicten naar
  tekst vertaalt. `PlannerConflictPariteitTests` bewijst in beide richtingen dat planner en controle
  niet uit elkaar lopen.
- **Teamspecifieke buffers na slepen (#1430).** Vóór #1430 vergeleek de client alleen met de algemene
  buffer: een teamregel `BufferNa = 60` werd na een handmatige zet genegeerd. Het auto-plancontract
  levert nu per wedstrijd `teamBufferVoor`/`teamBufferNa` (ruwe actieve teamregels, beide tiers); de
  effectieve buffer is per kant het maximum met de algemene buffer van dat moment, en tussen voorganger
  en opvolger telt de grootste van `BufferNa(voorganger)` en `BufferVoor(opvolger)`. Een melding die door
  een teamregel komt, noemt "de vereiste teambuffer van N min" in plaats van "de ingestelde buffer".
- **Toepassen in testmodus** (`/planner/auto-plan/toepassen`) stuurt alle getoonde preview-rijen
  inclusief hun handmatig gekozen baan mee (#1802). Beide tiers lezen bronwedstrijden, actieve
  demovelden, speeltijden en teambuffers opnieuw binnen één serialiseerbare transactie. De gedeelde
  `AutoPlanExactApply` valideert de volledige bronset en exacte slots via `FieldScheduler`; pas daarna
  worden de gewijzigde ALLSTARS-rijen binnen diezelfde transactie opgeslagen. Bij een conflict
  volgt `409` zonder gedeeltelijke updates. Een afwezige `toewijzingen`-lijst blijft het expliciete
  legacy-pad dat opnieuw berekent.

### Twee losse statussen — bewust gescheiden

| Veld | Betekenis |
|---|---|
| `Status` | Verplaatst de planner deze wedstrijd t.o.v. de huidige stand? (`ongewijzigd` / `wijziging` / `nieuw-slot` / `niet-inplanbaar` / `onbekend-team`) |
| `VoorkeurStatus` | Staat de wedstrijd op de gewenste tijd? (`op-tijd` / `kleine-afwijking` ≤15 min / `grote-afwijking` >15 min / `geen-voorkeur`) |

Deze twee werden vóór #666 door elkaar gehaald: de groene "OK"-badge kwam uit `Status == "ongewijzigd"`,
dus een wedstrijd die de planner niet verplaatste toonde "OK" ongeacht een afwijking van 60 minuten.
`VoorkeurBron` (`regel` / `team` / `leeftijd`) laat zien uit welke laag de streeftijd komt.

### Club-scoping

`TeamRegels` wordt opgehaald **voor de opgevraagde club** (`X-Club-Code`). Dat stond eerder op de
primaire club onder de aanname "er zijn geen ALLSTARS-rijen" (#573); die aanname klopt niet meer, waardoor
buffers en voorkeursveld in de testmodus stilzwijgend werden genegeerd — precies de modus waarin je het
test. `Speeltijden` gebruikt de eigen club met terugval op de primaire club, omdat zonder speeltijden
geen enkele wedstrijd een duur heeft.

---

## Teamrooster: vooranalyse vóór de beschikbaarheidscheck (#2032)

Het teamrooster (`GET /api/planner/team-schedule?weergave=speeldagen`, pagina *Teamrooster*) beantwoordt vóór de
beschikbaarheidscheck: op welke speeldagen is een nieuwe datum voor een wedstrijd van dit team denkbaar? Het
vervangt `POST /api/planner/check-availability` nooit; dat blijft de definitieve controle.

**Opbouw.** Alle beslislogica zit tier-onafhankelijk in `Planner.Shared/Teamrooster/` en `Planner.Shared/Knvb/`;
`Planner.Endpoints/Teamrooster/TeamRoosterOrkestratie` roept die aan. Een databasetier levert alleen de
gegevenspoort `ITeamRoosterPoort` (`PostgresTeamRoosterPoort`, `SqlServerTeamRoosterPoort`: team, seizoenen,
wedstrijden in elke status, dekkingsjobs, KNVB-kalender, clubinstellingen, snipperdag, programmahorizon van de
club en de bestaande veldcontrole).

**Per speeldag** (de weekdag uit de clubinstelling `Speeldag`, doordeweeks alleen bij `DoordeweeksToegestaan`):
1. Heeft het team die dag een competitie- of bekerwedstrijd (thuis of uit)? Dan `bezet`, zonder veldcheck. Een
   oefenwedstrijd telt als vrij, met een notitie.
2. **Dekking en publicatie.** Is het programma van de dag gepubliceerd? Met een gecontroleerde kalender beslist de
   programmaperiode van de datum; zonder bruikbare kalender telt alleen een datum tússen twee wedstrijden van
   dezelfde competitie. Gegevens van een synchronisatie die langer dan 48 uur geleden klaar was, tellen niet als
   dekking. Zonder dekking of publicatie is de status `programma-onbekend`, nooit `vrij`.
3. **Veld**: de bestaande beschikbaarheidsberekening, voor hoogstens `veldAantal` dagen (standaard 8, maximaal 12). Na
   de programmahorizon van de club is het oordeel hooguit `voorlopig`. Een eigen oefenwedstrijd op die dag wordt
   uitgesloten (interne, optionele invoer; het publieke verzoek en de standaardwerking blijven gelijk).
4. **KNVB**: spoor en categorie (A of B; leeg telt als B, standaard) bepalen de regelset
   (`KnvbRegelsets.VoorSeizoen`). Alleen een kalender met status `gecontroleerd` geeft een oordeel; `concept`,
   `alleen-startdatum` of geen kalender geeft `onbekend`. Voor senioren kiest het speelschema van de poule van de
   reguliere competitie het spoor (`senioren-a|b-schema12|14`, #2045): de sync haalt per seniorenpoule
   `/poule-indeling` op en `PouleSpeelschema` neemt het hoogste speelnummer, alleen 12 of 14 telt. Is het schema
   onbekend, dan blijft het spoor `senioren-a|b` zonder kalender (*kalender ontbreekt*); de poort levert het via
   `ITeamRoosterPoort.HaalSpeelschemaOpAsync`.
   **Feestdagenregel (#2045).** Een doordeweekse kandidaat zonder rij in de kalender die op een Nederlandse feestdag
   valt (`Planner.Shared/Knvb/NederlandseFeestdagen.cs`: Nieuwjaarsdag, Goede Vrijdag, Tweede Paasdag, Koningsdag,
   Bevrijdingsdag, Hemelvaartsdag, Tweede Pinksterdag, Eerste en Tweede Kerstdag) krijgt `onbekend` met akkoord van
   tegenstander en KNVB ("Feestdag zonder vermelding in de speeldagenkalender; alleen in overleg met de KNVB."). De KNVB-kalenders
   markeren deze dagen als vrij of voorwaardelijk speelbaar; een feestdag mét rij volgt de rij. De kalender West 2026/2027 is
   sinds migratie 061 `gecontroleerd` (Codex-broncontrole plus eigenaar-steekproef), dus daar geldt het concept-uitzonderingspad
   hieronder niet meer.

**Andere speeldag (#2045).** Een team waarvan de speeldag in Sportlink (`his.teams.speeldag`, reguliere competitie) een
andere dag is dan de clubinstelling Speeldag (vrijdag, "Week", ...) staat niet in de teamkeuze van de pagina (opt-in
`GET /beheer/teams/keuzelijst?voor=teamrooster`; andere pagina's houden de volledige lijst) en krijgt in het
e-mailantwoord geen voorstellen. Een lege of onbekende speeldag verbergt niets. De regel staat in
`Planner.Shared/Teamrooster/TeamSpeeldag.cs`; de poort levert de teksten via `HaalTeamSpeeldagenOpAsync`.

**Voorstelbaar en rang.** Een dag is voorstelbaar als hij vrij is, het veldoordeel `slot` of `uitwedstrijd` is
(niet `vol`, `voorlopig` of `niet-gecontroleerd`), het KNVB-oordeel `past` is en de clubs onderling beslissen
(`wieBeslist` = `clubs`). Met een `concept`-kalender is dus geen enkele dag voorstelbaar, ook niet op de pagina. Enige
uitzondering (#2045): het e-mailantwoord in **reviewmodus** (een beoordelaar ziet elk antwoord) behandelt een
`concept`-kalender voor de voorstellen als bruikbaar (`HaalVoorstellenOpAsync`, `ConceptKalenderGebruikt`) en doet hoogstens
drie voorstellen; de reviewmail waarschuwt dat de KNVB-kalender niet is gecontroleerd en dat de beoordelaar de KNVB-regels zelf
naloopt. Rechtstreeks verzenden blijft zonder voorstellen bij `concept`, en `alleen-startdatum` geeft nooit voorstellen. `RoosterVoorstellen.Kies` sorteert op `rang`, laat doordeweekse dagen weg en geeft bij
rechtstreeks verzenden voor een team met standaardcategorie niets terug. Pagina en e-mail gebruiken dezelfde keuze.

**Besluiten.** WZ-ADR-013 (Sportlink is bron van waarheid): het rooster leest alleen de Sportlink-kopie en
schrijft niets terug; een ontbrekend gegeven wordt `onbekend`, niet geraden. WZ-ADR-014 (Planning is geen
optimalisatie): het rooster gebruikt de bestaande Planning-berekening en voegt geen optimalisatie, buffer of
Sportlink-speelduur toe. Zie ook `Planner.Shared/Knvb/` voor de regelbronnen en
[ARCHITECTUUR-DATABASE-TIERS.md](ARCHITECTUUR-DATABASE-TIERS.md) voor het schema.

## Reschedule Flow (Herplannen)

When an opponent requests to reschedule an existing competition match:

```
1. zoek-wedstrijd     → Find match by team + date
2. herplan-check      → Simulate: what slots are free if this match moves?
                         (current slot treated as free, nothing is modified)
3. [Human decision]   → Own team must confirm the change
4. herplan-bevestig   → Register the request (status: Aangevraagd)
5. [Manual in Sportlink] → Actually reschedule the match
```

**Key principle:** `herplan-check` is a pure simulation. `herplan-bevestig` only records the request. No match data is ever modified by the API.

---

## Email-integratie

Automatische verwerking van inkomende emails op de coordinator-mailbox. Leest verzoeken, interpreteert ze met AI, roept PlannerService aan, en stuurt een antwoord.

### Gekozen aanpak

| Component | Keuze | Reden |
|-----------|-------|-------|
| Email lezen/sturen | **Microsoft Graph API + Application Permissions** | Gratis (onderdeel M365), volledig unattended via client credentials flow |
| AI/LLM | **OpenAI gpt-6-luna** (direct, niet Azure OpenAI) | ~EUR 0.03/maand, geen goedkeuringsproces, later migreerbaar naar Azure OpenAI |
| Trigger | **Timer, interval configureerbaar via `EMAIL_POLL_SCHEDULE`** (sjabloonwaarde `0 */10 * * * *` = elke 10 minuten) | Zelfde patroon als FetchAndStoreApiData, simpel en betrouwbaar |
| Secrets opslag | **Azure Function Application Settings** | Gratis, encrypted at rest (AES-256), standaard Azure Functions patroon |

**Verworpen alternatieven:**
- Power Automate: gratis tier te beperkt voor deze frequentie. Microsoft Learn noemt voor Free-plannen een frequentiebeperking: een flow die sneller dan elke 15 minuten wordt geactiveerd, kan in de wachtrij terechtkomen ([frequentie en wachtrijgedrag](https://learn.microsoft.com/en-us/power-automate/billing-questions#what-happens-if-i-try-to-run-flows-too-frequently)). Een poll per 10 minuten (~4.320 polls/maand) of per vijf minuten (~8.640) valt daaronder. Het getal 600 uit Microsoft Learn is het maximale aantal flows per gebruiker, geen runlimiet, en wordt hier niet gebruikt
- Graph webhooks: subscription verloopt elke 3 dagen, complexe renewal + cold start problemen
- Azure OpenAI: langere setup door goedkeuringsproces, zelfde model/prijs
- Key Vault: niet gratis ($0.03/10K operaties), overkill voor 2 secrets in verenigingsproject

### Architectuur

```
Timer (interval uit EMAIL_POLL_SCHEDULE)
       |
       v
EmailProcessorFunction
       |
  +----+----+
  |         |
  v         v
Graph API   OpenAI gpt-6-luna
(inbox)     (classificeer email)
  |                |
  v                v
Ongelezen     Gestructureerd verzoek (JSON)
emails             |
                   v
            PlannerService (bestaand, directe C# call)
                   |
                   v
            OpenAI (genereer antwoord)
                   |
                   v
            Graph API (stuur email)
            Fase 1: naar review-mailbox
            Fase 2: naar afzender
```

### Verwerkingsflow per email

1. **Poll inbox** — `GET /users/{mailbox}/mailFolders/inbox/messages?$filter=isRead eq false`
2. **Deduplicatie** — check MessageId tegen `planner.EmailVerwerking` tabel
3. **Classificeer** — gpt-6-luna structured output → type verzoek + parameters
4. **PlannerService aanroepen** — directe C# method call (geen HTTP roundtrip)
5. **Antwoord genereren** — gpt-6-luna met communicatierichtlijnen als systeemprompt
6. **Verstuur** — Graph API sendMail (Fase 1: review-mailbox, Fase 2: afzender)
7. **Markeer als gelezen** — Graph API PATCH isRead=true

### Bestanden (in `FunctionApp.Postgres/Email/`, met een gelijknamige kopie in `FunctionApp/Email/`)

| Bestand | Verantwoordelijkheid |
|---------|---------------------|
| `EmailProcessorFunction.cs` | Timer trigger + orchestratie |
| `EmailGraphService.cs` | Graph API wrapper (lezen, sturen, markeren) |
| `BerichtAiService.cs` | OpenAI classificatie (kanaal-agnostisch) |
| `BerichtModels.cs` | `InkomendBericht` (per tier); `BerichtClassificatie`, `VerzoekType` en `EmailStatus` staan sinds #1716 slice 5 in `Planner.Shared/Email/` |
| `BerichtResponseGenerator.cs` | Template-gebaseerde antwoord-opbouw (kanaal-agnostisch); sinds #1758 een tier-omhulsel van `Planner.Shared/Email/BerichtAntwoordGenerator` |

### AI classificatie (structured output)

```json
{
  "type": "beschikbaarheid_check | herplan_verzoek | bevestiging | buiten_scope",
  "datum": "yyyy-MM-dd",
  "aanvangsTijd": "HH:mm",
  "teamNaam": "string",
  "leeftijdsCategorie": "string",
  "tegenstander": "string",
  "samenvatting": "korte samenvatting van het verzoek",
  "namensWie": "afzender | tegenstander | onbekend"
}
```

### Database: planner.EmailVerwerking

Audit trail en conversatie-tracking voor alle verwerkte emails.

| Kolom | Type | Beschrijving |
|-------|------|-------------|
| Id | INT IDENTITY | PK |
| MessageId | NVARCHAR(500) | Graph message ID (deduplicatie) |
| ConversationId | NVARCHAR(500) | Voor threading |
| Afzender | NVARCHAR(200) | Email afzender |
| Onderwerp | NVARCHAR(500) | Email onderwerp |
| OntvangstDatum | DATETIME2 | Ontvangstmoment |
| EmailBody | NVARCHAR(MAX) | Platte tekst van email |
| VerzoekType | NVARCHAR(50) | Classificatie door AI |
| GeextraheerdeData | NVARCHAR(MAX) | JSON van AI extractie |
| PlannerResponse | NVARCHAR(MAX) | JSON response van PlannerService |
| AntwoordEmail | NVARCHAR(MAX) | Gegenereerde antwoordtekst |
| VerstuurdNaar | NVARCHAR(200) | Ontvanger antwoord |
| Status | NVARCHAR(30) | Ontvangen → Geclassificeerd → Verwerkt → Antwoord_Verstuurd / Fout / Buiten_Scope |
| FoutMelding | NVARCHAR(1000) | Bij status Fout |

### Configuratie (Azure Function Application Settings)

| Setting | Beschrijving |
|---------|-------------|
| `GraphTenantId` | Azure AD tenant ID |
| `GraphClientId` | Application (client) ID |
| `GraphClientSecret` | Client secret (encrypted at rest in App Settings) |
| `GraphMailbox` | Coordinator mailbox adres |
| `OpenAiApiKey` | OpenAI API key (encrypted at rest in App Settings) |
| `EMAIL_POLL_SCHEDULE` | CRON-expressie; sjabloonwaarde `0 */10 * * * *` (elke 10 minuten; kostenschatting: `MONITORING.md`, Flex-tegoed) |

De schakelaars voor verwerking en review en het optionele reviewadres staan per club in
**Admin → App instellingen → E-mailantwoorden**. De timer leest de instellingen van de primaire
club en de e-mailtester die van de geselecteerde club. Zie [E-mailverwerking](EMAIL-VERWERKING.md).

### Kostenanalyse (maandelijks)

| Component | Kosten |
|-----------|--------|
| Microsoft Graph API | EUR 0 (onderdeel M365) |
| Azure Functions | EUR 0 (binnen free tier) |
| OpenAI gpt-6-luna | EUR ~0.03 (100 emails/maand) |
| **Totaal** | **EUR ~0.03/maand** |

### Azure AD / Entra ID vereisten (eenmalige configuratie)

1. **App Registration** `[ClubCode]-Veldplanner-EmailProcessor` (daemon, geen redirect URI)
2. **API Permissions** (Application type): `Mail.Read`, `Mail.ReadWrite`, `Mail.Send` + admin consent
3. **Client Secret** aanmaken (24 maanden geldigheid)
4. **Application Access Policy** — beperk tot coordinator-mailbox via mail-enabled security group

### Uitrolfasen

| Fase | Beschrijving | Email-bestemming |
|------|-------------|-----------------|
| Fase 1 | Review mode — controle door coördinator | Review-mailbox |
| Fase 2 | Productie — direct antwoord | Originele afzender |

### Thuis/uit-herkenning bij herplanverzoeken

Bij herplanverzoeken kan de email binnenkomen via een intern clubcontact (doorgestuurd namens de tegenstander) of rechtstreeks van de tegenstander. De communicatie-flow verschilt per situatie.

#### Stap 1 — Afzender herkennen

De `InternDomein`-instelling bestaat niet meer: die is met issue #148 verwijderd (PR #151). Wat er
voor in de plaats kwam is een expliciete uitsluitingslijst: afzenders die nooit verwerkt mogen worden staan in
`UitgeslotenEmailAdressen` (SQL Server: `dbo.UitgeslotenEmailAdressen`; Postgres:
`public.uitgeslotenemailadressen`), beheerbaar via **Beheer → Uitgesloten e-mailadressen**.
`EmailProcessorFunction` filtert die lijst vóór classificatie
(`LaadUitgeslotenAdressenAsync` / `FilterUitgeslotenAdressen`).

Of een verzoek namens de eigen club of namens de tegenstander is, bepaalt de AI-laag in stap 2
hieronder (`namensWie`) — niet een domeinvergelijking.

#### Stap 2 — Namens wie is het verzoek?

De AI-laag analyseert de tekst op patronen:

| Patroon in tekst | Conclusie |
|-----------------|-----------|
| "[Tegenstander] vraagt of...", "zij willen..." | Doorgestuurd door intern clubcontact, verzoek namens uitteam |
| "Wij kunnen niet om...", "Is het voor ons mogelijk..." | Afzender zelf is de vragende partij |
| "Kunnen we de wedstrijd verplaatsen" | Afzender = vragende partij |

#### Stap 3 — Thuis/uit bepalen uit wedstrijddata

Altijd betrouwbaar uit de database: `his.matches.teamnaam` = thuisteam (de eigen club). De andere partij in het `wedstrijd`-veld is het uitteam. Dit is harde data, geen interpretatie nodig.

#### Stap 4 — Communicatie-flow per scenario

| Afzender | Verzoek namens | Flow |
|----------|---------------|------|
| Club-intern | Tegenstander | Check planning → Overleg eigen team → Antwoord via intern contact terug naar tegenstander |
| Tegenstander direct | Zichzelf | Check planning → Overleg eigen team → Antwoord naar tegenstander |
| Club-intern | Eigen team | Check planning → Direct overleg met tegenstander |

#### Afzender geautomatiseerde berichten

Geautomatiseerde antwoorden worden verstuurd onder de naam zoals ingesteld in `PlannerAfzenderNaam` (bijv. `[ClubNaam] Veldplanner`). De afzendernaam staat **nooit hardcoded in de code**. De handtekening verwijst naar de verantwoordelijke contactpersoon:

```
Met vriendelijke groet,

[PlannerAfzenderNaam]
Geautomatiseerd antwoord namens [CoordinatorNaam]
[CoordinatorFunctie]
```

De afzendergegevens worden **niet hardcoded** maar opgeslagen in `dbo.AppSettings`:

| Instelling | Beschrijving | Voorbeeld |
|-----------|-------------|-----------|
| `PlannerAfzenderNaam` | Naam van het geautomatiseerde systeem | `[ClubNaam] Veldplanner` — invullen per club |
| `CoordinatorNaam` | Naam verantwoordelijke contactpersoon | Uit database, niet in code |
| `CoordinatorFunctie` | Functietitel contactpersoon | Coördinator thuiswedstrijden |
| `PlannerEmailAdres` | Emailadres voor verzending | Configureerbaar per omgeving |

Zo blijven persoonsgegevens buiten de code (AVG/GDPR-conform) en zijn ze wijzigbaar zonder deployment.

#### Communicatiestijl geautomatiseerde berichten

Antwoorden moeten **kort en duidelijk** zijn, zonder technische details over het algoritme. De ontvanger hoeft niet te weten hoe de berekening werkt.

**Niet beschikbaar — voorbeeld:**

> Maandag 18 mei is er geen mogelijkheid omdat er al een andere wedstrijd op veld 5 staat gepland. Mogelijkheden om voor of na deze wedstrijd te spelen is niet mogelijk vanwege het ontbreken van verlichting en zonsondergang (21:31).

**Wel beschikbaar — voorbeeld:**

> Woensdag 20 mei is veld 5 beschikbaar om 18:30. De wedstrijd eindigt om 19:45, ruim voor zonsondergang (21:31).

**Richtlijnen:**
- Geef alleen aan of het wel of niet kan, niet waarom het algoritme bepaalde tijden heeft geprobeerd
- Bij "niet mogelijk": vermeld kort de reden (ander wedstrijd, geen verlichting, veld vol)
- Bij "wel mogelijk": vermeld het tijdstip, veld en eindtijd
- Vermeld zonsondergang alleen als het relevant is (velden zonder kunstlicht)
- Bij datum-discrepanties (bijv. "maandag 20 mei" terwijl dat een woensdag is): corrigeer vriendelijk en geef beide opties
- Geef niet meer dan 2-3 alternatieven — te veel keuze werkt verwarrend
- Beantwoord alleen de expliciete vraag — bied niet zelf extra opties aan tenzij het gevraagde niet mogelijk is
- Gebruik een tijdsgebonden aanhef: voor 12:00 = "Goedemorgen", 12:00-18:00 = "Goedemiddag", na 18:00 = "Goedenavond"
- Als de genoemde aanvangstijd afwijkt van het systeem (wedstrijd al verplaatst): meld dit en geef aan dat een nieuw verzoek ingediend kan worden

#### Verzoeken buiten scope

Niet alle verzoeken gaan over veldbeschikbaarheid. De volgende typen verzoeken vallen **buiten de scope** van de Veldplanner en worden ter beoordeling bij de coördinator neergelegd:

| Type verzoek | Voorbeeld | Actie |
|-------------|-----------|-------|
| Persoonlijk roosterconflict | "Ik coach twee teams die tegelijk spelen" | Ter beoordeling bij coördinator |
| Sportlink platform problemen | "De veldplanner laadt traag" | Doorsturen naar Sportlink support |
| Verzoeken over niet-thuiswedstrijden | "Kunnen we onze uitwedstrijd verplaatsen?" | Doorsturen naar tegenstander/KNVB |
| Verzoeken zonder duidelijke wedstrijd | "Kunnen we een keer oefenen?" | Ter beoordeling bij coördinator |
| Handmatige actie vereist | "Kun jij contact opnemen met Achterberg?" | Ter beoordeling bij coördinator |

**Standaard antwoord bij buiten-scope verzoeken:**

> Bedankt voor je bericht. Dit verzoek vereist handmatige afhandeling en is ter beoordeling bij de coördinator neergelegd.

**Standaard antwoord bij herplanverzoek met beschikbaar alternatief:**

> De wedstrijd [wedstrijd] staat gepland op [datum] om [tijd] op [veld].
>
> Er is een mogelijkheid om de wedstrijd te verplaatsen naar [nieuwe tijd] op [nieuw veld].
>
> Wil je dat wij dit voor je in gang zetten? De coördinator thuiswedstrijden beoordeelt het verzoek en je ontvangt daarna een bevestiging.

**Standaard antwoord bij herplanverzoek zonder beschikbaar alternatief:**

> De wedstrijd [wedstrijd] staat gepland op [datum] om [tijd] op [veld].
>
> Helaas is er op [datum] geen mogelijkheid om de wedstrijd te verplaatsen. [Korte reden: velden bezet / geen verlichting / etc.]

**Standaard antwoord bij bevestiging verplaatsing (aanvrager zegt "ja"):**

> Het verzoek om de wedstrijd [wedstrijd] te verplaatsen naar [nieuwe tijd] op [nieuw veld] is ingediend. De coördinator thuiswedstrijden beoordeelt het verzoek en je ontvangt daarna een bevestiging.

**Standaard antwoord bij afwijzing verplaatsing (aanvrager zegt "nee"):**

> Begrepen. De wedstrijd [wedstrijd] blijft staan op [datum] om [tijd] op [veld].

## Planning leest veld, tijd en blokduur uit Sportlink (#1563, #1582)

> **Sinds #1582 is Sportlink leidend, geen overlay meer (WZ-ADR-013, ARCHITECTUUR.md §8.8).** `GET /api/planner/veldbezetting`
> voegt onze regels samen met de Sportlink-veldplanner via `SportlinkVeldbezettingSamenvoeging` (`Planner.Shared/Planning/`):
> een gekoppelde regel neemt veld, tijd, afmeting en duur over (`bron` = `Sportlink`); een Sportlink-blok zonder eigen regel
> wordt zelf een regel (`wedstrijdCode` leeg, `bron` = `Sportlink`; bijvoorbeeld een wedstrijd van een andere club op hetzelfde
> park); een eigen regel die Sportlink niet kent blijft staan met `nietInSportlink` = `true`. Sportlink onbereikbaar of
> democlub: de eigen regels ongewijzigd, **maar sinds #1774 nooit stil**: het antwoord is op aanvraag (`?status=true`; zonder die parameter blijft de route de kale array leveren voor oudere clients) een envelop
> `{ "sportlink": { "geraadpleegd", "reden", "toelichting", "geraadpleegdOpUtc" }, "wedstrijden": [...] }`
> (`SportlinkVeldplannerStatus`, `Planner.Shared/Planning/`), de pagina toont bij een terugval een rode waarschuwing met de
> reden (bij een verlopen koppeling met een verwijzing naar de beheerpagina), de HTML/PDF-deelweergave dezelfde
> bronmelding, en het log dezelfde redencode. Een mislukte locatielijst (bijvoorbeeld `HerkoppelingVereist`) is daarbij
> géén "accommodatie onbekend" meer. Per aanroep logt de Planning de aantallen gekoppeld / niet in Sportlink / alleen in
> Sportlink, zodat koppelingsproblemen op sleutel meetbaar zijn. Elke dag wordt ook gevraagd als onze database geen enkele wedstrijd heeft. De kolom
> Tegenstander is de andere kant van het label (`tegenstander`), niet meer de uitploeg. De tekst hieronder beschrijft de koppeling
> zelf, die ongewijzigd is.


De weergave `GET /api/planner/veldbezetting` is sinds #1563 een **overlay**: de eigen regels (uit `his.matches`) worden
gekoppeld aan de blokken van de Sportlink-veldplanner, en wat Sportlink levert overschrijft veld, aanvangstijd,
veldafmeting en `DuurMinuten`. Sportlink tekent een blok als `StartUpInterval + Duration + Interval + FollowUpInterval`;
precies die som is `DuurMinuten`, en de starttijd schuift met het inloopdeel mee.

| Onderdeel | Plaats |
|---|---|
| Leesaanroep `competition/facilityoccupation/FacilityOccupation` (alleen GET) | `Planner.Shared/Integrations/SportlinkClub/SportlinkWedstrijdLezer.cs`, via `SportlinkClubTransport.ExecuteWithTokenRetryAsync` |
| Respons naar blokken (`SportlinkVeldplannerParser`) | `Planner.Shared/Integrations/SportlinkClub/SportlinkVeldplannerBlok.cs` |
| Koppeling aan onze regels | `Planner.Shared/Planning/SportlinkVeldplannerKoppeling.cs` |
| Tabel met veldplanner-blokken, hash en synchronisatie (#1915) | `Planner.Shared/Planning/VeldplannerBlokOpslag.cs`, `VeldplannerBlokSynchronisatie.cs`; opslag per tier in `Planner/Repositories/*VeldplannerBlokStore.cs` |
| Orkestratie: facility-opzoeking, cache, toggle, EgressGuard, terugval | `Planner.Endpoints/Sportlink/VeldplannerOverlayCore.cs` |
| Toepassing op het tier-eigen item | `Planner/VeldbezettingSportlinkOverlay.cs` op beide tiers |

- **Koppeling op sleutel, nooit op naam (#1915).** Een teamnaam is geen identiteit: Sportlink noemt een club in de dataservice
  anders dan in de veldplanner, en elke nieuwe afwijking gaf een dubbele regel. Ronde 1 koppelt op `PublicMatchId`, het ID dat
  Sportlink aan elk blok geeft en dat onze eigen regel uit de geverifieerde cache kent (`verifiedpublicmatchid`). Ronde 2, voor
  wat overbleef, koppelt op het bondswedstrijdnummer (`his.matches.wedstrijdnummer` = `ExternalMatchId`), als dat nummer
  aan beide kanten precies één keer voorkomt. Elk blok koppelt aan hooguit één regel; wat niet eenduidig koppelt blijft
  zichtbaar als afwijking (*Niet in Sportlink* / *Alleen in Sportlink*).
- **Ronde 3: hetzelfde wedstrijdnummer vaker op één dag (#2012).** Het nummer van een clubwedstrijd kiest de club zelf en hoeft
  niet uniek te zijn: een toernooi dat per veld als aparte wedstrijd is ingevoerd draagt vaak op elk veld hetzelfde nummer.
  Ronde 2 sloeg zo'n nummer over en ronde 1 kan het niet opvangen, omdat de PublicMatchId-cache bij een dubbel nummer bewust
  niets kiest (`SportlinkPublicMatchIdKoppeling.VindEenduidigeMatch`). Die wedstrijden stonden daardoor blijvend dubbel in de
  Planning, ook na elke synchronisatie. Binnen één nummer beslist daarom, in deze volgorde en telkens alleen als het kenmerk
  binnen wat nog over is aan beide kanten precies één keer voorkomt: (1) veld én aanvangstijd gelijk; (2) alleen het veld
  gelijk (de tijd in onze kopie kan achterlopen); (3) blijft er precies één regel en precies één blok over, dan horen die
  bij elkaar. De tijd is de aftraptijd van Sportlink (`SportlinkVeldplannerBlok.AanvangsTijd`), niet het blokbegin: dat
  schuift met het inloopdeel naar voren en zou bij twee wedstrijden op hetzelfde veld nooit passen. Velden worden vergeleken
  met `VeldNormalisatie.Normaliseer`, zoals de veldresolver doet: "veld 1-2" is niet "veld 12". Veld en tijd zijn geen sleutel maar een onderscheid bínnen de sleutel
  (`EigenSleutel.Veld` / `AanvangsTijd`); een naam speelt nooit mee. Is het niet eenduidig (zelfde veld en zelfde tijd, of bij
  meer dan één rest geen enkele overeenkomst), dan koppelt er niets en blijft de afwijking zichtbaar. De koppeling vult de
  PublicMatchId-cache niet: acties die een `PublicMatchId` nodig hebben blijven voor zulke wedstrijden van de cache afhangen.
- **Sportlink-knoppen bij een dubbel nummer (#2022).** De knoppen *Toon* en *Open in Sportlink* werken op de eigen wedstrijdcode en
  laten het endpoint het `PublicMatchId` zoeken (cache, anders het dagoverzicht van Sportlink). Bij een dubbel nummer kiest
  `VindEenduidigeMatch` niets, en hetzelfde pad levert het ID ook aan de schrijfacties van het paneel (kleedkamers, veld, officials,
  wijzigingsverzoek): een ID dat op veld en tijd gegokt is hoort daar nooit terecht te komen. `SportlinkKnoppenRegel`
  (`Planner.Shared/Planning/`) markeert daarom een eigen regel als `NummerDubbel` als haar nummer die dag vaker voorkomt (bij de
  eigen regels of bij de blokken) én zij geen geverifieerd `PublicMatchId` heeft; een geverifieerd ID werkt via de cache zoals altijd.
  De Planning verbergt dan *Toon* en de zoekende knop. Is de regel aan een Sportlink-blok gekoppeld, dan staat het ID van dat blok in
  `SportlinkDeeplinkId` en houdt de regel alleen *Open in Sportlink* (alleen lezen, nieuw tabblad, `SportlinkKnoppenWeergave`); een
  regel zonder blok toont geen knoppen. Het schrijfpad ziet dat ID nooit. Is Sportlink onbereikbaar (terugval), dan zijn er geen
  blokken: de dubbele nummers uit de eigen regels worden dan toch beperkt (alleen bepaalbaar uit onze eigen regels, zonder
  deeplink), en geen regel wordt als *Niet in Sportlink* gemarkeerd. Veld optimalisatie gebruikt een ander model en is niet aangepast.
- **De tabel `sportlinkveldplannerblok` (#1915)** is een afgeleide kopie van de veldplanner, met `PublicMatchId` als sleutel per
  club en een hash (`VeldplannerBlokHash`) over label, veld, starttijd, afmeting en duur. Bij elke planningsaanvraag wordt per
  sleutel de hash vergeleken en alleen het verschil geschreven (toevoegen, wijzigen, verwijderen); Sportlink blijft leidend.
  Het veldplanner-antwoord draagt het wedstrijdnummer niet. Het wordt daarom eenmalig per nieuwe sleutel via `GetMatchAsync`
  opgevraagd (hooguit 150 per aanvraag, 10 tegelijk), bewaard en nooit overschreven met "onbekend". Een timer legt de blokken en nummers vooraf vast (#1917, hieronder), zodat die opvraag zelden nog in een planningsaanvraag plaatsvindt. Mislukt dat, of mislukt de
  database, dan werkt de Planning gewoon door zonder nummers: de koppeling loopt dan alleen via `PublicMatchId` en een niet
  gekoppelde wedstrijd is een zichtbare afwijking. Rijen ouder dan 14 dagen worden opgeruimd.
- **Vooraf vastleggen op een timer (#1917).** De eerste keer dat een datum werd geopend duurde ±15 s (±40 opvragen van het
  wedstrijdnummer), de tweede keer 2,8 s. De timer `SportlinkVeldplannerVoorbereiding` (`FunctionApp.Postgres/Sportlink/` en
  `FunctionApp/Sportlink/VeldplannerVoorbereidingTimerFunction.cs`, gedeelde kern `Planner.Endpoints/Sportlink/VeldplannerVoorbereidingCore.cs`)
  draait twee keer per dag (06:30 en 18:30 UTC, buiten de sync en de PublicMatchId-warmup) en doorloopt de datums met eigen wedstrijden op de
  accommodatie in de komende `SportlinkEndpointCore.VeldplannerVoorbereidDagen` = 28 dagen. Per datum dezelfde stappen als een planningsaanvraag
  (blokken ophalen, hash vergelijken, alleen het verschil schrijven, onbekende nummers opvragen), dus een run zonder wijzigingen kost één
  veldplanner-aanroep per datum. Toegang als de andere timers (`ClientVoorTimer`: extensie-toggle en EgressGuard); de democlub doet niets; een fout bij één datum stopt de
  rest niet en na drie opeenvolgende mislukte datums stopt de run (verlopen koppeling of storing). Alleen aantallen in het log. Bewust niet vaker:
  de nummers zijn onveranderlijk, de aanvraag ververst de tabel toch live, en elke run kost GB-seconden van het gratis tegoed.
- **Altijd een terugval, nooit een fout, nooit stil (#1774).** Extensie uit, EgressGuard dicht, koppeling verlopen, Sportlink
  onbereikbaar, onbekende accommodatie of onbekende wedstrijd: de regel behoudt `VeldbezettingDuur.Bepaal` (Sportlinks
  speelduur + 15, dan Speeltijden) en het antwoord draagt de reden. De democlub `ALLSTARS` vraagt nooit naar Sportlink.
- **Facility-ID** komt uit de Sportlink-locatielijst op naam van de instelling `accommodatie` (6 uur onthouden); de blokken van
  een dag worden 60 seconden onthouden. Het FacilityId staat nergens in code of configuratie.
- **Bekende grens:** Sportlinks veldplanner toont ook wedstrijden tussen andere clubs op uw accommodatie. Die staan niet in onze
  database en worden niet toegevoegd; dat is een afzonderlijk productbesluit.
- **Veld optimalisatie** gebruikt deze regels niet: die rekent alleen met app-instellingen (WZ-ADR-014); zie "Bronnen van de optimalisatie".
- **Besloten, nog niet uitgevoerd (WZ-ADR-014):** is Sportlink onbereikbaar, dan blijft de Planning staan zoals hij is, kan er niets
  aangepast worden en toont de pagina "Synchronisatie mislukt - planning mogelijk niet actueel"; geen terugval op app-tabellen. Vraagt
  een eigen issue; de reeks #1960/#1962 raakt de Planning niet.
