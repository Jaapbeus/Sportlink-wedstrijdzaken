# KNVB Speeldagenkalenders — archief

Dit archief bevat lokale kopieen van de KNVB speeldagenkalenders en de overzichtspagina,
voor het geval de bronnen op knvb.nl gewijzigd of verwijderd worden na afloop van een seizoen.

## Bron

- Overzichtspagina: <https://www.knvb.nl/assist-wedstrijdsecretarissen/veldvoetbal/seizoensplanning/speeldagenkalenders>
- Lokaal: [knvb-speeldagenkalenders-overzicht.html](knvb-speeldagenkalenders-overzicht.html)

## Inhoud per seizoen

### Seizoen 2025/'26

| Bestand | Brondocument |
|---|---|
| [speeldagenkalender-veld-landelijk-2025-2026.pdf](2025-2026/speeldagenkalender-veld-landelijk-2025-2026.pdf) | <https://www.knvb.nl/downloads/sites/bestand/knvb/29142/speeldagenkalender-veld-landelijk-2025-2026> |
| [speeldagenkalender-veld-landelijk-jeugd-2025-2026.pdf](2025-2026/speeldagenkalender-veld-landelijk-jeugd-2025-2026.pdf) | <https://www.knvb.nl/downloads/sites/bestand/knvb/29396/speeldagenkalender-veld-landelijk-jeugd-2025-2026> |
| [speeldagenkalender-veld-noord-oost-2025-2026.pdf](2025-2026/speeldagenkalender-veld-noord-oost-2025-2026.pdf) | <https://www.knvb.nl/downloads/sites/bestand/knvb/29143/speeldagenkalender-veld-noord-oost-2025-2026> |
| [speeldagenkalender-veld-west-2025-2026.pdf](2025-2026/speeldagenkalender-veld-west-2025-2026.pdf) | <https://www.knvb.nl/downloads/sites/bestand/knvb/29144/speeldagenkalender-veld-west-2025-2026> |
| [speeldagenkalender-veld-zuid-2025-2026.pdf](2025-2026/speeldagenkalender-veld-zuid-2025-2026.pdf) | <https://www.knvb.nl/downloads/sites/bestand/knvb/29145/speeldagenkalender-veld-zuid-2025-2026> |

### Seizoen 2026/'27

| Bestand | Brondocument |
|---|---|
| [speeldagenkalender-veld-landelijk-2026-2027.pdf](2026-2027/speeldagenkalender-veld-landelijk-2026-2027.pdf) | <https://www.knvb.nl/downloads/sites/bestand/knvb/29859/speeldagenkalender-veld-landelijk-2026-2027> |
| [speeldagenkalender-veld-landelijk-jeugd-2026-2027.pdf](2026-2027/speeldagenkalender-veld-landelijk-jeugd-2026-2027.pdf) | <https://www.knvb.nl/downloads/sites/bestand/knvb/29860/speeldagenkalender-veld-landelijk-jeugd-2026-2027> |
| [speeldagenkalender-veld-noord-2026-2027.pdf](2026-2027/speeldagenkalender-veld-noord-2026-2027.pdf) | <https://www.knvb.nl/downloads/sites/bestand/knvb/29861/speeldagenkalender-veld-noord-2026-2027> |
| [speeldagenkalender-veld-oost-2026-2027.pdf](2026-2027/speeldagenkalender-veld-oost-2026-2027.pdf) | <https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027> |
| [speeldagenkalender-veld-west-2026-2027.pdf](2026-2027/speeldagenkalender-veld-west-2026-2027.pdf) | <https://www.knvb.nl/downloads/sites/bestand/knvb/29863/speeldagenkalender-veld-west-2026-2027> |
| [speeldagenkalender-veld-zuid-2026-2027.pdf](2026-2027/speeldagenkalender-veld-zuid-2026-2027.pdf) | <https://www.knvb.nl/downloads/sites/bestand/knvb/29864/speeldagenkalender-veld-zuid-2026-2027> |

> KNVB merkt zelf op dat sommige kalenders na initiele publicatie zijn herzien.
> Bij twijfel altijd verifieren bij de actuele versie op knvb.nl.

## Structuur PDF (West/Districten)

Matrix met **datum (rij) x competitieschema (kolom)**. Voorbeeldwaarden:

- `R1`...`R26` — competitierondes (regulier)
- `WD 1 NJ`, `WD 5 VJ` — wedstrijddag najaar / voorjaar
- `Beker poule`, `Beker`, `Q1 Beker BV` — bekerwedstrijden
- `Inh. / Bek.` — inhaaldag of beker
- `Vrij` — geen competitie
- `Start Fase 1/2/3/4`, `Week 2`, `Fase 3 (West I)` — fase-systeem voor jeugd/meiden
- `NC` — nacompetitie
- `Final League`, `Finales Districtsbeker`
- `Inhaal` — pure inhaaldag
- Pupillen 7x7 kolom: vrijdagdata zoals `19/09`, `03/10` voor pupillentoernooien
- Opmerkingen: feestdagen, schoolvakanties per regio (M/N/Z = Midden/Noord/Zuid)

## Structuur PDF (Landelijk)

Vergelijkbaar, kolommen voor 2e/3e/4e divisie + KNVB-bekerronden (1/8, 1/4, 1/2 finale, bekerfinale).
Landelijke jeugd kan afwijken door interlands (voetnoot in PDF).

## Hoe wordt dit gebruikt?

De inhoud is samengevat in een databasetabel — per tier een andere naam en een ander seedbestand:

| Tier | Tabel | Aangemaakt en geseed door |
|---|---|---|
| Postgres (draait in productie) | `public.knvbkalenderdag` | [Database.Postgres/migrations/019_knvbkalenderdag.sql](../../Database.Postgres/migrations/019_knvbkalenderdag.sql) |
| SQL Server | `dbo.KnvbKalenderDag` | [Database/Script.PostDeployment1.sql](../../Database/Script.PostDeployment1.sql) |

Beide bevatten dezelfde gegevens; de Postgres-seed is mechanisch overgenomen uit de SQL
Server-versie. Werk bij een nieuw seizoen dus **beide** bij.

| Seizoen | Geseede regio's |
|---|---|
| 2025/'26 | West, Landelijk |
| 2026/'27 | West, Noord, Oost, Zuid, Landelijk, LandelijkJeugd (alle zes) |

De kolomstructuur van de PDF's verschilt per seizoen én per regio (zie de analyse in issue #71),
dus `DagType` wordt bepaald op basis van de **senioren-kolommen** als leidende signaal:

| PDF-celinhoud senioren-kolommen | DagType |
|---|---|
| alles `Vrij` | `Vrij` |
| meerderheid `WD` | `Competitie` |
| meerderheid `Inh. / Bek.` | `Inhaal` |
| alles `Beker poule` | `Beker` |
| `NC` of finale | `NC` |
| feestdag met beperkt programma | `Feestdag` |
| vrijdag-pupillentoernooi | `Toernooi` (aparte rij) |

Weekendrijen gebruiken de **zaterdagdatum**; vrijdagrijen zijn pupillen 7x7-toernooien
(`PupillenToernooi = 1`). Midweekse reeksen zonder één vaste datum (bijv. "1 - 3 juni") worden
niet geseed — de tabel is een weekend-overzicht.

De verplaatsingsdeadlines uit deze kalenders zijn daarnaast verwerkt in `KnvbRegelsContext`, dat in
**beide** tiers bestaat:
[FunctionApp.Postgres/Email/BerichtAiService.cs](../../FunctionApp.Postgres/Email/BerichtAiService.cs)
(de tier die in productie draait) en
[FunctionApp/Email/BerichtAiService.cs](../../FunctionApp/Email/BerichtAiService.cs).
De AI gebruikt die om te signaleren dat een herplanverzoek een KNVB-regel raakt. Bij het jaarlijkse
onderhoud moeten ze allebei bijgewerkt worden.
Zie [docs/ARCHITECTUUR-AI-SERVICES.md](../ARCHITECTUUR-AI-SERVICES.md) voor de jaarlijkse
onderhoudsplicht.

## Kalender per spoor voor het teamrooster (#2032)

Naast de weekendtabel hierboven heeft het teamrooster een kalender **per spoor**: per seizoen, regio en spoor
(`pupillen`, `junioren-a`, `junioren-a-divisie`, `junioren-b`, `meiden`, `o23-a`, `o23-b`; waar de KNVB schema of
niveau binnen een groep onderscheidt komt er een achtervoegsel, bijvoorbeeld `senioren-a-schema14`) de dagtypen en
fases. Tabellen: `public.knvbkalenderspoordag` en `public.knvbkalenderversie` (Postgres), `dbo.KnvbKalenderSpoorDag`
en `dbo.KnvbKalenderVersie` (SQL Server). Seed: `Database.Postgres/migrations/058_knvbkalenderspoor_seed.sql` en
`Database/Script.PostDeployment1.sql`, aangevuld met `059_knvbkalenderspoor_aanvulling.sql` (en het blok
"#2032 aanvulling" in hetzelfde SQL Server-script). Voor 2026/2027 is alleen regio West overgenomen, plus de
startdatums van 2027/2028. Tracks zonder kalender (`senioren-a`, `senioren-b` zonder bekend poulespeelschema) tonen *kalender ontbreekt*.

**Een ontbrekende rij is niet altijd veilig.** Voor een zaterdag levert een ontbrekende rij "onbekend" op, maar
een doordeweekse kandidaat op een KNVB-vrije feestdag zonder rij kreeg met een gecontroleerde kalender een
positief oordeel (Codex-broncontrole op PR #2042: Hemelvaartsdag 6 mei 2027). Daarom staan alle eenduidige cellen
erin, ook de vrije feestdagen; 059 voegde de negentien cellen toe die 058 miste (1 mei 2027, 6 mei 2027 en
10 oktober 2026 voor `junioren-a-divisie`). Blijft een feestdag op een doordeweekse dag zonder rij over, dan beoordeelt
`KnvbRegelset2026_2027` hem niet als gewone weekdag maar als `Onbekend` met akkoord van tegenstander en KNVB
(hulpklasse `NederlandseFeestdagen`; bron: de KNVB-kalenders markeren deze dagen als vrij of voorwaardelijk speelbaar,
bijvoorbeeld Tweede Paasdag 29 maart 2027 en Hemelvaartsdag 6 mei 2027).

**Bewust niet overgenomen cellen 2026/2027 West** (overige niet-lege posities in de geselecteerde kolommen; de
eigenaar beoordeelt ze bij de steekproef):

| Spoor | Datum(s) | Inhoud in de PDF | Waarom niet overgenomen |
|---|---|---|---|
| `senioren-a-schema14`, `senioren-a-schema12` | 1 mei 2027 | Gedeelde cel "Inh. / Evt. finale BK stand.teams" | Voorwaardelijk (alleen standaardteams); geen onvoorwaardelijke mapping |
| `senioren-a-schema14`, `senioren-a-schema12` | 6 mei 2027 | Gedeelde cel "Evt. bekerfinale stand.teams" | Optionele finale voor een deelgroep |
| `senioren-a-schema14`, `senioren-a-schema12` | 15 en 17 mei 2027 | "WD" in één samengevoegde cel per spoor | Niet af te leiden op welke van de twee datums de competitie valt |
| `senioren-b-schema14` | 15 en 17 mei 2027 | "WD (zat)" en "WD (zon)" | Dagafhankelijk; een zaterdagsleutel zou zondag verkeerd classificeren |
| `senioren-b-schema14`, `senioren-b-schema12` | 27 en 29 maart 2027 | "Vrij / Bek." | Is geen "Inh. / Bek."; er is geen dagtype "vrij of beker" |
| `o23-b` | 27 maart 2027 | "Vrij / Bek." | Idem |
| `o23-b` | 10 en 24 oktober 2026 | "WD NJ (M) / Inh." en "WD NJ (N) / Inh." | Afhankelijk van regio en schoolvakantie |
| `pupillen` | 12 december 2026 | "Uitwijk" | Niet letterlijk "Inhaal"; geen vastgelegde mapping |
| `meiden` | 5 juni 2027 | "Final League" | Geen vastgelegde mapping naar NC of competitie |

De meerdaagse nacompetitieblokken van senioren categorie A (1-3 en 8-10 juni 2027, schema 14 en 12) staan sinds
migratie `062_knvbkalender_nacompetitie.sql` per dag als `NC` in de kalender (#2045), zodat een doordeweekse
kandidaat daarin nooit een positief oordeel krijgt.

Ook niet overgenomen: de kolom meiden categorie A (eigenaarsbesluit: pas als de club zo'n team heeft), de
vrijdagtoernooien en de opmerkingenkolom. De kerstweekenden 26 december en 2 januari hebben geen PDF-rij.

**Senioren: schema 12 of 14 uit de poule (#2045).** De kalender onderscheidt `senioren-a|b-schema12` en
`senioren-a|b-schema14`. Het schema volgt uit de poule van de reguliere competitie van het team: de sync haalt per
poulecode `/poule-indeling` op (zie [SPORTLINK-DATASERVICE.md](../SPORTLINK-DATASERVICE.md)) en neemt het **hoogste
`speelnummer`** in de poule (live gemeten op 2026-12-01: een poule van 11 teams heeft 12, 12 teams geeft 12, 14 teams
geeft 14; poules van 5, 6 of 8 teams hebben hoogstens 5, 6 of 8). Alleen 12 en 14 kiezen een schemaspoor; elke andere
waarde, een lege respons of een mislukte aanroep geeft geen schema en dus *kalender ontbreekt*. Nooit raden. Opslag per
club en poulecode in `public.poulespeelschema` (Postgres, migratie 060) en `dbo.PouleSpeelschema` (SQL Server), zodat een
team in een nieuwe poule nooit een oude waarde erft. Het schema is Sportlink-afgeleid en geen KNVB-bron: zie
`Planner.Shared/Knvb/PouleSpeelschema.cs`.

**Status per spoor** (in `knvbkalenderversie`):

| Status | Betekenis |
|---|---|
| `concept` | Overgenomen, nog niet gecontroleerd door de eigenaar. Telt niet als bruikbaar: elk KNVB-oordeel is `onbekend`. Een nieuw geseed seizoen of een nieuwe regio begint hier; West 2026/2027 niet meer (zie hieronder) |
| `gecontroleerd` | De eigenaar heeft de overname naast de PDF gelegd. Pas dan geeft het teamrooster een KNVB-oordeel |
| `alleen-startdatum` | Alleen de startdatum van het seizoen is bekend (bijvoorbeeld 2027/2028) |

**Stand West 2026/2027: gecontroleerd (2026-12-01, #2045).** Alle 11 sporen staan op `gecontroleerd` met controledatum
2026-12-01 (migratie `061_knvbkalender_gecontroleerd.sql` en het blok "#2045 gecontroleerd" in
`Script.PostDeployment1.sql`). De controle bestond uit twee delen: Codex deed een volledige bronvergelijking van alle
11 sporen met de PDF (review ronde 4 op PR #2042: 450 cellen correct, 19 ontbrekende cellen, toegevoegd in 059) en de
eigenaar deed op 2026-12-01 een steekproef van 11 cellen, alle 11 correct. De hierboven genoemde bewust niet
overgenomen cellen blijven zonder rij; voor een doordeweekse feestdag zonder rij geldt de feestdagenregel van het
KNVB-regelset (alleen in overleg met de KNVB, `Onbekend`). Het teamrooster geeft nu KNVB-uitkomsten en het
e-mailantwoord doet ook bij direct verzenden voorstellen voor deze sporen.

**Oost 2026/2027, senioren categorie B, schema 12.** Alle 43 gedateerde cellen uit de derde seniorenkolom zijn
vergeleken met beide databasetiers. Een weekend staat op de zaterdag. Tweede paasdag en tweede pinksterdag hebben
een eigen rij. Het streepje op 17–19 november en de lege cellen op 1–3, 8–10, 12/13 en 19/20 juni leveren geen rij op.
De eigenaar bevestigde op 1 december 2026 de steekproef van 19 december (inhaal/beker), 9 januari (vrij),
24 april (WD, competitie) en 17 mei (inhaal/beker). Migratie 063 neemt de kalender over, migratie 064 markeert dit
spoor als gecontroleerd. Dezelfde gegevens staan in het SQL Server-postdeploymentscript.
[KNVB-speeldagenkalender Oost 2026/2027](https://www.knvb.nl/downloads/sites/bestand/knvb/29862/speeldagenkalender-veld-oost-2026-2027)

**Steekproef door de eigenaar.** Leg per spoor een aantal datums (de dagtypen rond een fasewissel, een feestdag en
een inhaaldag) naast de PDF in `2026-2027/`. Klopt het, dan zet een **nieuwe migratie** de status op
`gecontroleerd` met de controledatum (plus de SQL Server-tegenhanger in `Script.PostDeployment1.sql`). Klopt het
niet, dan vervangt een nieuwe migratie in één transactie alle rijen van dat seizoen, die regio en dat spoor en werkt
de versierij bij. Een bestaande migratie wordt nooit gewijzigd.

**Een spoor vervangen** (nieuw seizoen of nieuwe regio): voeg bij het seizoenswissel per spoor de rijen toe met
status `concept`, laat de eigenaar de steekproef doen en markeer daarna als `gecontroleerd`, op beide tiers.

Toekomstige automatische import: zie open feature request op GitHub.
