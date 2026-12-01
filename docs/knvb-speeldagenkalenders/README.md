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
`Database/Script.PostDeployment1.sql`. Voor 2026/2027 is alleen regio West overgenomen, plus de startdatums van
2027/2028; de kolom meiden categorie A, onduidelijke cellen en meerdaagse NC-blokken ontbreken bewust (een
ontbrekende rij is veilig, een foute niet). Tracks zonder kalender (`senioren-a`, `senioren-b`) tonen
*kalender ontbreekt*.

**Senioren: schema 12 of 14 uit de poule (#2045).** De kalender onderscheidt `senioren-a|b-schema12` en
`senioren-a|b-schema14`. Het schema volgt uit de poule van de reguliere competitie van het team: de sync haalt per
poulecode `/poule-indeling` op (zie [SPORTLINK-DATASERVICE.md](../SPORTLINK-DATASERVICE.md)) en neemt het **hoogste
`speelnummer`** in de poule (live gemeten op 2026-12-01: een poule van 11 teams heeft 12, 12 teams geeft 12, 14 teams
geeft 14; poules van 5, 6 of 8 teams hebben hoogstens 5, 6 of 8). Alleen 12 en 14 kiezen een schemaspoor; elke andere
waarde, een lege respons of een mislukte aanroep geeft geen schema en dus *kalender ontbreekt*. Nooit raden. Opslag per
club en poulecode in `public.poulespeelschema` (Postgres, migratie 059) en `dbo.PouleSpeelschema` (SQL Server), zodat een
team in een nieuwe poule nooit een oude waarde erft. Het schema is Sportlink-afgeleid en geen KNVB-bron: zie
`Planner.Shared/Knvb/PouleSpeelschema.cs`.

**Status per spoor** (in `knvbkalenderversie`):

| Status | Betekenis |
|---|---|
| `concept` | Overgenomen, nog niet gecontroleerd door de eigenaar. Telt niet als bruikbaar: elk KNVB-oordeel is `onbekend`. Alle geseede sporen staan hier |
| `gecontroleerd` | De eigenaar heeft de overname naast de PDF gelegd. Pas dan geeft het teamrooster een KNVB-oordeel |
| `alleen-startdatum` | Alleen de startdatum van het seizoen is bekend (bijvoorbeeld 2027/2028) |

**Steekproef door de eigenaar.** Leg per spoor een aantal datums (de dagtypen rond een fasewissel, een feestdag en
een inhaaldag) naast de PDF in `2026-2027/`. Klopt het, dan zet een **nieuwe migratie** de status op
`gecontroleerd` met de controledatum (plus de SQL Server-tegenhanger in `Script.PostDeployment1.sql`). Klopt het
niet, dan vervangt een nieuwe migratie in één transactie alle rijen van dat seizoen, die regio en dat spoor en werkt
de versierij bij. Een bestaande migratie wordt nooit gewijzigd.

**Een spoor vervangen** (nieuw seizoen of nieuwe regio): voeg bij het seizoenswissel per spoor de rijen toe met
status `concept`, laat de eigenaar de steekproef doen en markeer daarna als `gecontroleerd`, op beide tiers.

Toekomstige automatische import: zie open feature request op GitHub.
