# Sportlink-dataservice (lezen) — endpoints, synchronisatiestrategie en veldreferentie

Dit document beschrijft de **leesrichting**: de publieke club-dataservice van Sportlink waaruit de
nachtelijke synchronisatie de teams, wedstrijden en wedstrijddetails ophaalt. De schrijfrichting
(webapp → Sportlink Club) staat in [SPORTLINK-WEB-EXTENSION.md](SPORTLINK-WEB-EXTENSION.md), de
automatische login in [SPORTLINK-AUTOLOGIN.md](SPORTLINK-AUTOLOGIN.md).

> Bij #1580 uit `FunctionApp/AGENTS.md` en het rootbestand `AGENTS.md` hierheen verplaatst, zodat die
> instructiebestanden binnen het budget van de agents passen. De harde regels (nooit een request-URL
> loggen, `/uitslagen` voegt geen toekomstige wedstrijden toe, sync-bereik) staan daar nog compact; dit
> document is de uitwerking. Voorbeeldwaarden zijn bewust placeholders: echte teamnamen, plaatsnamen en
> namen van personen horen niet in de repository (AVG, zie `SECURITY.md`).

## Basis

- Basis-URL: `https://data.sportlink.com`. Authenticatie met de queryparameter `clientId=<waarde>`;
  de waarde staat in `dbo.AppSettings.SportlinkClientId` (SQL Server-tier) of
  `public.appsettings` (Postgres-tier), nooit in code of configuratiebestanden.
- De ingestelde basis-URL voor normale synchronisatie moet naar precies deze HTTPS-host op poort
  443 verwijzen, zonder gebruikersinformatie, query, fragment of extra pad. De applicatie gebruikt
  na controle de canonieke basis-URL en volgt geen HTTP-redirects. Een ongeldige instelling stopt
  de synchronisatie vóór uitgaand verkeer. Dit geldt ook voor het real-time leespad van de SQL
  Server-planner; de Postgres-planner gebruikt hier alleen de database. Geïsoleerde fixturetests
  geven hun eigen test-URL rechtstreeks aan de pipeline door.
- **Log of commit nooit een Sportlink-request-URL.** De `clientId` is geclassificeerd als publieke identifier
  (restrisico, geen secret; besluit eigenaar 2026-10-05, zie `SECURITY.md`, "Classificatie: Sportlink-clientId"),
  maar die classificatie is geen vrijstelling: de waarde komt niet in git, logs of telemetrie. De URL bevat
  de `clientId`; log daarom het endpoint plus de `wedstrijdcode` (of een andere niet-identificerende
  aanduiding). CI blokkeert een logtemplate met een URL-placeholder (#1200).
- Documentatie van Sportlink:
  - alle endpoints: <https://sportlinkservices.freshdesk.com/nl/support/solutions/articles/9000062942-lijst-met-artikelen-van-club-dataservice>
  - online testtool: <https://sportlinkservices.github.io/navajofeeds-json-parser/article/?programma>
  - JSON-parserdocumentatie: <https://sportlinkservices.github.io/navajofeeds-json-parser/article/>

## Endpoints in gebruik

| Endpoint | URL | Betekenis |
|---|---|---|
| teams | `/teams?clientId=` | Alle teams van de club |
| programma | `/programma?clientId=&weekoffset=` | **Primaire bron** voor alle wedstrijden (competitie, beker, oefenwedstrijden). Bevat scheidsrechter, veld, kleedkamers, logo's, vertrek- en verzameltijd |
| uitslagen | `/uitslagen?clientId=&weekoffset=` | **Alleen scoreverrijking** voor verleden wedstrijden: voegt uitslag, uitslag-regulier enzovoort toe aan bestaande programma-rijen. Voegt **geen** nieuwe toekomstige wedstrijden toe |
| wedstrijd-informatie | `/wedstrijd-informatie?clientId=&wedstrijdcode=` | Volledig detail per wedstrijd |
| poule-indeling | `/poule-indeling?clientId=&poulecode=` | Alle teams van één poule (#2045); de sync leest er het speelschema van seniorenpoules uit (zie hieronder) |

Beschikbaar maar niet in gebruik: `/poulestand?clientId=&poulecode=` (de stand van een poule) en
`/spelers?clientId=` (spelerslijst). Een endpoint `/standen` bestaat **niet** (404, live vastgesteld op 2026-12-01);
eerdere tekst die het noemde was onjuist.

### Poule-indeling (#2045)

`GET /poule-indeling?clientId=&poulecode=` geeft een JSON-lijst met één object per team in de poule (live gemeten op
2026-12-01, alleen lezen met de publieke `clientId`):

| Veld | Betekenis |
|---|---|
| `teamnaam` | Naam van het team in de poule |
| `clubrelatiecode` | Relatiecode van de club van het team |
| `eigenteam` | Of het een team van de eigen club is |
| `speeldag` | Speeldag in kleine letters (bijvoorbeeld `zaterdag`, `vrijdag`) |
| `speelnummer` | Nummer van het team in het speelschema; tekst of getal |
| `starttijd` | Starttijd van de thuiswedstrijden |

De poulecode komt uit `/teams` (`his.teams.poulecode`). Het **speelschema** van een poule is het hoogste `speelnummer`:
een poule van 11 teams heeft 12, 12 teams geeft 12, 14 teams geeft 14, en poules van 5, 6 of 8 teams hebben hoogstens
5, 6 of 8. Alleen 12 en 14 hebben een KNVB-kalenderspoor (`senioren-a|b-schema12|14`); alles anders, een lege respons of
een mislukte aanroep geeft geen schema (`Planner.Shared/Knvb/PouleSpeelschema.cs`).

**Sync.** Na de merge van `his.teams` haalt de sync (beide tiers, alleen als de teamsfase slaagde) per poulecode van de
reguliere seniorencompetitie van de club `/poule-indeling` op, via `SportlinkDataserviceHttp` (begrensde herhaling,
nooit de URL loggen) en achter dezelfde `EgressGuard`-poort als de rest van de sync. De uitkomst staat per club en
poulecode in `public.poulespeelschema` (Postgres) en `dbo.PouleSpeelschema` (SQL Server): speelschema, aantal teams en
opgehaald-op (UTC). Een mislukte aanroep is een waarschuwing zonder poulecode of naam; de sync gaat door en de rij van
die poule blijft ongemoeid. Een lege respons wist het schema van die poule.

## Synchronisatiestrategie: programma versus uitslagen

`/programma` is de **single source of truth** voor toekomstige wedstrijden. `/uitslagen` mag:

- bestaande rijen verrijken met scorevelden (alleen de score-kolommen bijwerken);
- nieuwe rijen toevoegen voor verleden wedstrijden die niet via `/programma` binnenkwamen.

`/uitslagen` mag **niet**:

- gedeelde velden overschrijven (wedstrijd, thuisteam, uitteam, veld, aanvangstijd, enzovoort);
- nieuwe rijen toevoegen voor toekomstige wedstrijden.

De timer (`FETCH_SCHEDULE`, standaard `0 0 4 * * *`) en de handmatige sync halen standaard vorige week
tot en met het einde van het seizoen op (uit `dbo.Season`); `?reset=true&season=YYYY` haalt een heel
seizoen opnieuw op.

`/teams` kan een team meer dan eens leveren met dezelfde sleutel (`teamcode`, `lokaleteamcode`,
`poulecode`; een ontbrekende `poulecode` telt als één waarde). De merge naar `his.teams` raakt per
sleutel precies één rij, dus beide tiers voegen die vermeldingen vóór staging samen: de laatste
vermelding in de respons wint en het aantal samengevoegde vermeldingen staat als waarschuwing in het
log, zonder sleutels of namen (`Planner.Shared/Sync/StagingOntdubbeling.cs`, #1712).

De SQL Server-seizoensdoorrol gebruikt de strikte Nederlandse bedrijfsklok. Ontbrekende tijdzonegegevens breken de sync af vóór seizoenswijzigingen, vensteropbouw, providerverkeer en timestamp-opslag. De conservatieve datumfallback van `ReconciliatieOndergrens` blijft uitsluitend bedoeld voor de ondergrens van verwijderreconciliatie; die is geen bron voor de huidige seizoensdatum. Opgeslagen offsets van wachtrijtaken blijven ongewijzigd.

### Plafond van 100 rijen per `/programma`-aanroep (#1915)

`/programma` geeft per aanroep **maximaal 100 rijen** terug, oplopend in tijd; de rest valt zonder foutmelding weg (live vastgesteld, ook met `aantalrecords`). Het venster loopt vanaf het **aanroepmoment**: `nu + 7 dagen × weekoffset`, daarna `aantaldagen × 24 uur`. **Zonder `aantaldagen` is het venster 28 dagen**, terwijl `weekoffset` maar 7 dagen opschuift: de vensters overlappen en elk kapt af op de eerste 100. Er is geen datumparameter (`datum`, `startdatum`, `vanaf`, `dagoffset` en vergelijkbare worden genegeerd), dus een afgekapte speeldag is niet gericht opnieuw op te vragen. Wel bruikbaar als filter: `thuis=JA&uit=NEE`, `thuis=NEE&uit=JA` en `teamcode=<KNVB-teamcode>`.

De sync gaat hier als volgt mee om (`Planner.Shared/Sync/ProgrammaAfkapping.cs`, beide tiers):

- Elke weekoffset vraagt een venster van `aantaldagen=8` op: een dag meer dan de 7 dagen die `weekoffset` opschuift, zodat de vensters aansluiten ook als de aanroepen een paar seconden na elkaar komen.
- Geeft een aanroep 100 rijen, dan volgt hetzelfde venster als alleen thuis en alleen uit. Dat zijn twee disjuncte verzamelingen die samen het hele venster dekken; een wedstrijd tussen twee eigen teams staat in beide, de opslag ontdubbelt op `wedstrijdcode`.
- Is thuis of uit dan nog afgekapt, dan volgt per team een aanroep met `teamcode` (de teamcodes komen uit de zojuist geladen `stg.teams`).
- Is ook dat nog afgekapt, dan is het venster onvolledig: de run telt als gedeeltelijk mislukt en **reconcilieert niet** (een afgekapte lijst is geen bewijs dat een wedstrijd verdwenen is).
- Zelfherstel: een eerder ten onrechte verwijderde wedstrijd wordt door de upsert hersteld (`mta_deleted = NULL`) zodra Sportlink hem weer levert.

Gemeten op 2026-11-13: met deze aanpak kwamen alle wedstrijden van de komende vier weken binnen (361), identiek aan een onafhankelijke ophaling per team. De oude aanpak (28-daagse vensters, alleen de eerste 100) miste de wedstrijden na de 100e van elke drukke zaterdag.

## Reguliere teamindelingen per seizoen

De sync vraagt `/teams` op met `competitieperiode=ALLES`. Een bondsteam kan meerdere reguliere indelingen hebben. `TeamFaseIndeling` bewaart de klasse, poule, fase of reeks en de herkomst van de categorie en kalender. Bij een inhoudelijke correctie sluit de oude versie. De categorie komt bij voorkeur uit `wedstrijd-informatie` van dezelfde club, hetzelfde team, seizoen en dezelfde poule. Bij een eenduidige combinatie kan de gedocumenteerde KNVB-jaarregel het veld al vóór het eerste duel vullen. [KNVB-categorieën veldvoetbal](https://www.knvb.nl/assist-wedstrijdsecretarissen/veldvoetbal/regelgeving/categorie-a-en-b)

Verschijnt een volgende fase al in de teamindeling terwijl de poule nog geen wedstrijd heeft, dan kan de sync het seizoen vaststellen via de direct voorafgaande fase. Dat vereist een unieke, definitieve en gedateerde voorganger bij hetzelfde team en dezelfde leeftijd in het lopende clubseizoen. Dit geldt ook voor een voorjaarsreeks na de najaarsreeks. Categorie en district van de nieuwe fase krijgen hun eigen bronbewijs.

Voor het organiserende district gebruikt de bestaande bevoegde Club-client `competition/match/MatchCompetitionData`. Hij leest alleen `CompetitionData.OrganizingDistrictName` bij een geverifieerde wedstrijd of een eenduidig herkend wedstrijdnummer op de bijpassende wedstrijddag. Dezelfde poule profiteert van eerder bevestigd bewijs. Per run tellen alle opzoek-, detail- en herhaalverzoeken naar Club-entiteiten mee bij de grens van tien GET-verzoeken. Een eventueel benodigde tokenverversing loopt via de bestaande authenticatievoorziening. Bij een 429 geldt de wachttijd voor de hele club. Een geldige wachttijd wordt tot maximaal dertig dagen na ontvangst gerespecteerd. Bij een onbruikbare of verstreken termijn wacht de sync één dag. De bestaande dagelijkse timer en de gewone handmatige synchronisatie gebruiken dezelfde selectie. Lokale brongegevens volstaan voor categorie en klasse wanneer toegang tot Sportlink Club ontbreekt.

De logregel voor teamfasen meet de duur vanaf het lezen tot en met het opslaan, het aantal Club-GET-pogingen, het aantal unieke poules bediend uit de cache en het aantal poules dat door het verzoekbudget is uitgesteld. Vergelijk een gewone week en een herindelingsweek om de frequentie van de aanvullende districtcontrole te beoordelen.

De vertaling van een landelijke competitie naar de juiste kalender is gebonden aan doelgroep, divisie en seizoen. De O23 in de landelijke eerste en tweede divisie gebruikt in 2026/2027 de seniorenkalender. Bewaar veldregio, organiserend district en kalender als afzonderlijke begrippen. [Landelijke kalender](https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027) · [Landelijke jeugdkalender](https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027)

## Programma-endpoint — alle beschikbare velden

Live opgehaald uit `/programma`. De voorbeeldwaarden zijn placeholders.

| Veld | Type | Betekenis | Voorbeeld |
|---|---|---|---|
| `wedstrijddatum` | datetime | Wedstrijdmoment, ISO 8601 | `2026-03-30T20:15:00+0200` |
| `wedstrijdcode` | int | Unieke wedstrijd-ID (8 cijfers) | `19816434` |
| `wedstrijdnummer` | int | Wedstrijdnummer | `19780` |
| `teamnaam` | string | Eigen teamnaam | `[ClubCode] 8` |
| `thuisteamclubrelatiecode` | string | Clubcode thuisteam | `BBBZXXXX` |
| `uitteamclubrelatiecode` | string | Clubcode uitteam | `BBBZYYYY` |
| `thuisteamid` | int | Thuisteam-ID | `99007` |
| `thuisteam` | string | Naam thuisteam | `[ClubCode] 8` |
| `thuisteamlogo` | string | Logo-URL thuisteam | `https://binaries.sportlink.com/...` |
| `uitteamid` | int | Uitteam-ID | `222309` |
| `uitteam` | string | Naam uitteam | `[Tegenstander] 8` |
| `uitteamlogo` | string/null | Logo-URL uitteam | `https://binaries.sportlink.com/...` |
| `teamvolgorde` | int | Volgorde van het team | `8` |
| `competitiesoort` | string | Soort competitie | `regulier`, `Oefenwedstrijd` |
| `competitie` | string | Naam van de competitie | `0214 Mannen Zaterdag reserve` |
| `klasse` | string | Klasse | `7e klasse` |
| `poule` | string | Poule | `07 (M)` |
| `klassepoule` | string | Klasse en poule | `7e klasse 07 (M)` |
| `kaledatum` | datetime | Kalenderdatum (SQL-formaat) | `2026-03-30 00:00:00.00` |
| `datum` | string | Leesbare datum | `30 mrt.` |
| `vertrektijd` | string | Vertrektijd | `08:35` |
| `verzameltijd` | string | Verzameltijd | `19:30` |
| `aanvangstijd` | string | Aanvangstijd | `20:15` |
| `wedstrijd` | string | Omschrijving | `[ClubCode] 8 - [Tegenstander] 8` |
| `status` | string | Status | `Te spelen` |
| `scheidsrechters` | string | Volledige omschrijving scheidsrechter | `[Naam scheidsrechter] (Scheidsrechter)` |
| `scheidsrechter` | string | Naam scheidsrechter | `[Naam scheidsrechter]` |
| `accommodatie` | string | Naam van de accommodatie | `[Sportparklocatie]` |
| `veld` | string | Veldaanduiding | `veld 3` |
| `locatie` | string | Soort locatie | `Veld`, `Outdoor` |
| `plaats` | string | Plaats | `[PLAATS]` |
| `rijders` | string/null | Rijders | `null` |
| `kleedkamerthuisteam` | string | Kleedkamer thuisteam | `1` |
| `kleedkameruitteam` | string | Kleedkamer uitteam | `8` |
| `kleedkamerscheidsrechter` | string | Kleedkamer scheidsrechter | (leeg) |
| `meer` | string | Link naar het wedstrijddetail | `wedstrijd-informatie?wedstrijdcode=19816434` |

`/programma` is dus de primaire bron voor alle wedstrijden (competitie, beker én oefenwedstrijden);
`/uitslagen` verrijkt alleen bestaande rijen met scores en voegt historische rijen toe voor verleden
wedstrijden.

## Een nieuwe databron toevoegen (SQL Server-tier, `FunctionApp/`)

1. Maak een entiteitsklasse in `Enitities.cs` (de typefout in de bestandsnaam is legacy).
2. Voeg een mappingrij toe in de tabel `mta.source_target_mapping`.
3. Voeg de fetch-logica toe in `Function1.cs`.
4. Voeg een mergeprocedure toe aan het databaseproject.
5. Werk `Utilities.cs` bij als er nieuwe instellingen nodig zijn.
6. **Doe hetzelfde op de Postgres-tier** (`FunctionApp.Postgres/Sync/` en `Database.Postgres/`): een feature
   bestaat op alle gebouwde tiers of op geen (zie `docs/ARCHITECTUUR.md` §8.4).

## Databaseproblemen onderzoeken (alleen lokaal)

```sql
-- Laatste rijen in de historietabel bekijken
SELECT TOP 10 * FROM [his].[teams] ORDER BY mta_inserted DESC;
EXEC sp_MergeStgToHis @sourceTable='teams', @targetTable='teams';
```

> **Destructief — alleen op de lokale ontwikkeldatabase, nooit in productie:** de historietabellen
> verwijderen laat ze bij de volgende run opnieuw aanmaken en wist alle historie.
>
> ```sql
> DROP TABLE IF EXISTS [his].[teams];
> DROP TABLE IF EXISTS [his].[matches];
> DROP TABLE IF EXISTS [his].[matchdetails];
> ```

Een geplande uitvoering controleer je in de logs van de Function App (Azure Portal) of lokaal in de
console. Handmatig starten: `GET http://localhost:7094/api/sync-matches` (SQL Server-tier; vereist een
Entra ID-Bearer-token met de rol `admin`, sinds #1350 werkt de Azure master key niet meer).

## Sync-logboek per job (#1912)

De beheerpagina volgt de job en de fasen, onafhankelijk van de health-badge. De faseopslag bevat alleen vaste codes, UTC-tijden en getelde resultaten; nooit request-URL's, tokens, namen of vrije foutteksten. Een logschrijffout verandert de synchronisatie-uitkomst niet. De schrijver begrenst voortgangsupdates; begin en einde worden direct aangeboden.

Beide tiers koppelen de regels aan club, job en poging. Een oude worker mag geen actuele poging overschrijven. De bewaartermijn is 30 dagen; opruimen loopt mee met bestaande activiteit, zonder nieuwe timer of Azure-resource. De bestaande geplande sync ruimt ook fasegegevens van inactieve clubs op. Een gedeeltelijke uitkomst blijft als jobstatus bewaard wanneer de fasegegevens zijn opgeruimd. Een eerste queuebericht ouder dan 30 minuten wordt niet meer geclaimd; de beheerder kan een nieuwe job starten, terwijl de historische rij zichtbaar blijft. De UI toont een onvolledig programma en overgeslagen reconciliatie expliciet.
