# Changelog

Alle noemenswaardige wijzigingen in dit project worden bijgehouden in dit bestand.

De indeling volgt [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).
Versienummering volgt het 4-cijferig schema `MAJOR.MINOR.PATCH.REVISION` — zie [docs/VERSIONING.md](docs/VERSIONING.md).

> **Definities en beslisregels** -- wat is een bug, wat is een feature, wat hoort hier wel/niet in:  
> zie [docs/VERSIONING.md](docs/VERSIONING.md).

> **Conventie voor versies:**
> - `MAJOR` (x.0.0.0) -- grote nieuwe laag of breaking change (bijv. Admin GUI, nieuwe auth-laag)
> - `MINOR` (2.x.0.0) -- nieuwe feature, backwards compatible (nieuw endpoint, nieuw scherm, nieuwe instelling)
> - `PATCH` (2.0.x.0) -- bugfix of beveiligingspatch
> - `REVISION` (2.0.0.x) -- kleine fix, CSS/UX-verbetering of aanpassing met zichtbaar effect; elke commit die de beheerder merkt

---

## [Unreleased]

## [3.24.0.0] — 2027-01-02

### Added
- E-maillog: per bericht een detailweergave met de volledige tekst, een link naar het bericht in Outlook, het verloop in gewone taal, de technische gegevens met de beslissingstrace en de knop *Kopieer voor Claude* (met eigen opmerking). Nieuwe beheerendpoints voor het detail en de Outlook-link (#2107).
- E-maillog: knop *Opnieuw beoordelen* draait een ontvangen bericht als proefrun door de huidige versie en zet de uitkomst en het antwoord van toen en nu naast elkaar. Datums tellen vanaf de ontvangst; er wordt niets verstuurd of bewaard. Berichten van uitgesloten of automatische afzenders gaan ook hier niet naar de AI (#2112).
- Berichten die in de eerste fase afvallen (buiten scope, automatische afzender, uitgesloten adres) staan nu in het e-maillog, met afzender, onderwerp en tekst; uitgesloten en automatische berichten gaan nog steeds niet naar de AI (#2107).

### Changed
- **Bewaartermijn e-mail: na 30 dagen wordt alles verwijderd** — bericht, beslissingstrace en reply-leermomenten. De anonimiseringsfase en de permanente trace zijn vervallen; de opruiming draait dagelijks in plaats van wekelijks. Ook rijen van handmatig doorgestuurde teamcontactvragen verdwijnen na 30 dagen (#2107).
- Gevolg van die termijn: replyherkenning, de antwoordlimiet per gesprek en het leren van replies kijken hoogstens 30 dagen terug. Ongelezen mail van ouder dan 29 dagen (één dag korter dan de bewaartermijn) wordt niet meer opgehaald of beantwoord; een bestaande verwerking wordt exclusief geclaimd, zodat twee gelijktijdige runs niet allebei doorgaan (#2107).
- Het e-maillog toont beheerders afzender, onderwerp en ontvanger volledig, in plaats van gemaskeerd (#2107).

### Fixed
- Het statuspaneel van de Sportlink Web Extension toont bij een mislukte controle nu de foutmelding in plaats van een lege "Afwijking:", en toont "laatst ververst" alleen als dat moment bekend is (#2114).
- De beslissingstrace bewaart nu ook de stap over het eigen team via de afzender en de reden als de antwoordlimiet een antwoord tegenhield; die vielen bij opslag weg (#2107).

### Removed
- De infrastructuurcode beschrijft de verwijderde Function App op het oude Linux Consumption-plan niet meer. Een handmatige infrastructuur-deploy kan die app daardoor niet opnieuw aanmaken. Het storage account dat de productie-app gebruikt, staat nu in een eigen module en is inhoudelijk ongewijzigd (#2105).

## [3.22.2.0] — 2027-01-02

### Fixed
- De koppeling met Sportlink Club werkt weer. Sportlink is verhuisd van `club.sportlink.com` naar `clubweb.sportlink.com`, waardoor wijzigingsverzoeken, wedstrijddetails en de veldbezetting in de planning de melding "Sportlink is momenteel niet bereikbaar" gaven. Aanroepen, automatisch inloggen en de links naar Sportlink gebruiken nu het nieuwe adres (#2109).

## [3.22.1.0] — 2027-01-01

### Added
- Skill `ciso-review`: een read-only CISO/DPO-review die elke agent of geplande run kan aanroepen, voor de hele repository of voor één PR. Hij controleert wat CI niet ziet (levensloop van persoonsgegevens, juiste rol, verzwakte of stilgevallen controles), vermeldt altijd wat niet gecontroleerd kon worden en publiceert standaard niets. Details van onverholpen bevindingen staan alleen in de besloten vorm van het rapport (#2095).

### Changed
- Een reviewronde mag via de CLI van de reviewer lopen: de implementer start de reviewer zelf read-only (Codex via `codex exec`, Claude Code via `claude -p`, of een ander harnas met een headless modus) en plaatst de uitvoer letterlijk, met herkomst. De gewone reviewaanvraag, het bevriezen van de head en de rondelimiet blijven gelden (#2086).
- Dependabot biedt geen .NET 11-versies van `Microsoft.Bcl.Cryptography` meer aan; updates binnen .NET 10 blijven binnenkomen (#2100).

### Fixed
- De beschikbaarheidscheck in een herplanantwoord rekent met dezelfde datum als het teamrooster, op beide databasetiers. Een datumafhankelijke test blokkeert CI daardoor niet meer (#2079).
- Drie Postgres-testklassen (de herplantests en twee teamresolutietests) maken nu zelf de `his`-tabellen aan die ze gebruiken. Ze falen daardoor niet meer af en toe, afhankelijk van de volgorde waarin testklassen draaien (#2083).
- De tests voor de maximale grootte van een teambegeleidingsimport op de Postgres-tier gebruiken nu hun eigen testclub. Ze falen daardoor niet meer af en toe, afhankelijk van de volgorde waarin testklassen draaien (#2089).
- De status van een issue volgt weer de gekoppelde PR. GitHub blokkeert sinds 2 december 2026 het gebruikte event `pull_request_target` standaard in publieke repository's; de workflow gebruikt nu `pull_request`. Een controle in CI voorkomt dat het geblokkeerde event terugkomt (#2097).

### Security
- Pakketten uit .NET 10 bijgewerkt naar 10.0.16, ook waar ze alleen indirect meekomen (#2079).
- Het commentaar in drie testbestanden bevat geen wachtwoord van een lokale wegwerpcontainer meer en verwijst naar de documentatie. De voorbeelden daar maken het wachtwoord van de wegwerpcontainer per run willekeurig aan, slaan het nergens op en geven het niet mee op de opdrachtregel van `sqlcmd` (#2076).
- De pre-commit- en pre-push-hook laten de oude, vaste wachtwoorden van de lokale wegwerpcontainer niet meer door als "bekend en niet geheim". Zo valt ook een later echt gebruik van die waarden op. `scripts/ci/test-git-hooks.sh` bewaakt dat (#2084).

## [3.22.0.0] — 2026-12-02


### Changed
- Compiler- en analyzerwaarschuwingen bij de PR-build opgeruimd in de applicatie en de tests. De tests delen één Blazor-renderer voor bestaande pagina-instanties (#2058).
- De gedeelde werkinstructies van Codex en Claude Code hebben ruimte voor onderhoud. CI waarschuwt boven 80% en blokkeert bij overschrijding van de vaste plafonds. De autonome workflow laadt fase-instructies wanneer ze nodig zijn. De release controleert de deploy en een pagina met gegevens na login op dezelfde merge-SHA vóór het taggen (#2060).
- De autonome workflow (`/autonoom`) is ingekort: verouderde toelichting is weg en regels uit de gedeelde werkinstructies worden niet meer herhaald, zodat een gewone run ruim 40% minder tekst laadt. Bij een open beveiligingsissue van een andere sessie gaat het eigen toegewezen werk door en blijft alleen de release geblokkeerd (#2068).

### Added

- Teamkenmerken kan de gepubliceerde Sportlink-indeling per fase volgen. De wedstrijdsecretaris ziet competitieklasse, A/B, kalenderregio, bron en historie, kan afwijkingen vastzetten en bestaande bevestigde waarden in één selectie aan de sync koppelen. Teams zonder eigen regiokeuze behouden de ingestelde clubkalender totdat hun fase een bevestigde kalender heeft (#2063).
- In Teamkenmerken kan een beheerder of wedstrijdzaken voor één team en seizoen een KNVB-regio kiezen. Het teamrooster en de kalenderbijlage bij een herplanantwoord gebruiken die keuze. Overige teams volgen de clubregio. Voor Oost 2026/2027 is senioren categorie B, schema 12, gecontroleerd. Zie issue #2052.
- Het KNVB-kalendergrid zet West en Oost per speeldatum naast elkaar voor hetzelfde competitieschema. Het markeert verschillen in dagtype en fase. Met het teamfilter ziet u het schema van één team. Vanuit de kolomkop opent u de meegeleverde KNVB-PDF van de regio voor het gekozen seizoen (#2052).

### Fixed
- CI bewaakt het gemeten tierduplicatieplafond van 3711 regels. Twee bestaande naamparen voldoen aan de tierpariteitscontrole zonder notice (#2064).
- De negatieve RLS-zelftest in CI accepteert alleen de verwachte afwijzing van `his.matches`. Een geslaagde proef geeft geen rode GitHub-annotation meer (#2056).

## [3.21.0.0] — 2026-12-01

### Added
- **Teamrooster** (#2032). De nieuwe pagina *Teamrooster* en `GET /api/planner/team-schedule?weergave=speeldagen` tonen als vooranalyse vóór de beschikbaarheidscheck per speeldag of het team al een competitie- of bekerwedstrijd heeft, of de dag vrij is of het programma nog onbekend is, met per vrije dag het veldoordeel, het KNVB-oordeel en een rang voor de voorstelbare dagen. Elke ingelogde gebruiker mag het rooster lezen; een onbekende kalender, spoor of regel geeft altijd *onbekend*. Op beide databasetiers.
- **KNVB-regels en kalender per spoor** (#2032). De regels voor 2026/2027 staan als gegevens met bronnen in `Planner.Shared/Knvb/`; de speeldagenkalender is per spoor opgeslagen (`knvbkalenderversie`, `knvbkalenderspoordag`). De overgenomen kalender (regio West) heeft de status *concept* tot de eigenaar hem heeft gecontroleerd; zolang is elk KNVB-oordeel *onbekend*. De kalender is na een volledige broncontrole aangevuld met negentien eenduidige cellen (1 mei 2027, Hemelvaartsdag 6 mei 2027 en 10 oktober 2026 voor junioren A divisie; Postgres migratie `059_knvbkalenderspoor_aanvulling.sql`, SQL Server in `Script.PostDeployment1.sql`); de bewust niet overgenomen cellen staan met reden in `docs/knvb-speeldagenkalenders/README.md`.
- **Clubinstellingen Speeldag en Doordeweeks toegestaan** (#2032) op de pagina App instellingen: de vaste speeldag (zaterdag of zondag) en of een doordeweekse datum op het rooster mag staan.
- **Teamkenmerken** (#2032). De pagina *Teamkenmerken* en de endpoints `GET /api/beheer/teams/kenmerken`, `PUT /api/beheer/teams/{teamId}/categorie` en `PUT /api/beheer/teams/{teamId}/snipperdag` leggen per team de KNVB-categorie (A of B; leeg telt als B, standaard) en of de snipperdag is gebruikt vast. Wijzigen kan alleen een beheerder of wedstrijdzaken. Twee nieuwe menusleutels: `menu.teamrooster` en `menu.instellingen.teamkenmerken`.

- **Speelschema van seniorenteams uit de poule** (#2045). De sync haalt per poulecode van de reguliere seniorencompetitie `/poule-indeling` op en bewaart per club en poule het speelschema (het hoogste speelnummer; alleen 12 of 14 telt) in `poulespeelschema` (Postgres, migratie 060) en `PouleSpeelschema` (SQL Server). Het teamrooster kiest daarmee `senioren-a|b-schema12|14` en geeft een seniorenteam een KNVB-oordeel zodra die kalender gecontroleerd is; bij een onbekend schema blijft het *kalender ontbreekt*. Een mislukte aanroep breekt de sync niet af. Op beide databasetiers.
- **Teams met een andere speeldag in de teamkeuze van het Teamrooster** (#2045). Een team waarvan de speeldag in Sportlink een andere dag is dan de clubinstelling Speeldag (bijvoorbeeld vrijdag of "Week") staat niet meer in de teamkeuze van de pagina Teamrooster; een lege of onbekende speeldag verbergt niets. Het e-mailantwoord stelt voor zo'n team geen datums voor en zegt waarom (nieuwe placeholder `{{reden_zin}}` in het sjabloon `herplan_geen_voorstellen`). `GET /beheer/teams/keuzelijst` kent daarvoor de optionele parameter `voor=teamrooster`; zonder blijft de lijst ongewijzigd. Op beide databasetiers.
- **Voorstellen in reviewmodus bij een conceptkalender** (#2045). Heeft de KNVB-kalender van het spoor de status *concept*, dan stelt het e-mailantwoord in reviewmodus (een beoordelaar ziet elk antwoord) hoogstens drie data voor op basis van die conceptkalender; de reviewmail waarschuwt dat de kalender niet is gecontroleerd en dat de beoordelaar de KNVB-regels zelf naloopt, en de tekst aan het team beweert geen gecontroleerd KNVB-oordeel. Rechtstreeks verzenden blijft bij *concept* zonder voorstellen, *alleen-startdatum* geeft nooit voorstellen en de pagina Teamrooster toont bij *concept* nog steeds *onbekend*. Op beide databasetiers.
- **KNVB-kalender West 2026/2027 gecontroleerd** (#2045). Alle 11 sporen staan op status *gecontroleerd* (migratie 061 en een idempotent blok in het SQL Server-script): Codex deed een volledige bronvergelijking (450 cellen correct, 19 ontbrekende cellen aangevuld in 059) en de eigenaar een steekproef van 11 van 11 correct op 2026-12-01. Het teamrooster geeft daarmee KNVB-uitkomsten en het e-mailantwoord stelt ook bij direct verzenden data voor. De meerdaagse nacompetitieblokken van senioren categorie A (1-3 en 8-10 juni 2027) staan per dag als nacompetitie in de kalender (migratie 062 en een idempotent SQL Server-blok), zodat een doordeweekse datum daarin geen positief oordeel krijgt.
- **Feestdagenregel in de KNVB-regels** (#2045). Een doordeweekse kandidaat zonder rij in de speeldagenkalender die op een Nederlandse feestdag valt (Nieuwjaarsdag, Goede Vrijdag, Tweede Paasdag, Koningsdag, Bevrijdingsdag, Hemelvaartsdag, Tweede Pinksterdag, Kerst) krijgt de uitkomst *onbekend*, alleen in overleg met tegenstander en KNVB, in plaats van het oordeel van een gewone weekdag. Een feestdag mét rij volgt de rij.

### Changed
- Op **Planning** blijft bij Sportlink-uitval de laatst opgehaalde stand voor dezelfde club en dag zichtbaar zolang de pagina openstaat. Wedstrijdwijzigingen en delen pauzeren totdat opnieuw ophalen lukt (#1964).
- De skill `/sluitsessie` noemt in rapport, chatregel en aanbevolen volgende actie alleen werk waarvan de sessie zelf implementer of reviewer is, nooit issues van de andere agent of een andere sessie (#2049).
- De fasecomment van een overdracht heeft nu letterlijke sjablonen in `CONTRIBUTING.md` (reviewaanvraag aan Codex of Claude Code, reviewteruggave, eindtoestand vóór de merge), met de regel dat een kop of samenvattende zin de velden niet vervangt. Een reviewaanvraag als kop plus zin werd door de beurtbewaking niet herkend (#2040).
- De bewaartermijn van het mutatie-auditlog (365 dagen, per club instelbaar) is door de eigenaar bevestigd als definitief beleid; de DPO-besluiten over de relatiecode-prefill in `docs/SPORTLINK-WEB-EXTENSION.md` §8 zijn daarmee vastgelegd. Alleen documentatie en een commentaarwijziging, geen gedragswijziging (#2033).
- `HANDOFF.md` bevat alleen nog de open punten na release v3.20.1.0; oudere overdrachten staan in de git-geschiedenis en in de gesloten issues (#2035).
- De SQL Server-integratietests van de teambegeleiding-import (`TeambegeleidingImportRequestLimitTests`) draaien nu ook in de CI-stap tegen de wegwerpdatabase, zodat ze niet meer alleen lokaal worden gecontroleerd (#2034).
- **E-mailantwoord op een herplanverzoek** (#2032). De wedstrijd wordt bepaald uit alle wedstrijden van het team (thuis én uit, ook afgelast); bij meerdere kandidaten vraagt het antwoord welke wedstrijd bedoeld is. Zonder gewenste datum geeft het antwoord hoogstens drie voorstelbare data uit het teamrooster met veld, tijd en benodigd akkoord, of meldt dat de KNVB opnieuw inplant of dat nog niets automatisch voor te stellen is; met een gewenste datum noemt het antwoord die datum alleen positief als hij vrij is, binnen de KNVB-regels valt, de clubs zelf beslissen en er een veld is; anders zegt het dat de datum nog niet bevestigd kan worden en noemt het alternatieven. Bij een uitwedstrijd wordt geen eigen veld gecontroleerd. De "te laat"-controle geldt alleen voor een geplande wedstrijd. Vier nieuwe overschrijfbare sjablonen (`herplan_wedstrijd_onduidelijk`, `herplan_knvb_plant_opnieuw`, `herplan_voorstellen`, `herplan_geen_voorstellen`); de reviewmail noemt team en wedstrijd en verwijst naar de pagina Teamrooster. Op beide databasetiers.
- `GET /api/beheer/teams/keuzelijst` is leesbaar voor elke ingelogde gebruiker, zodat het Teamrooster het teamkeuzeveld kan vullen (#2032).
- De ongebruikte Sportlink-duurhelper en het achterhaalde commentaar over Veld optimalisatie zijn verwijderd (zie issue #1964).

### Fixed
- Het vakje *snipperdag gebruikt* op de pagina's Teamrooster en Teamkenmerken staat uit voor een team van categorie A (een snipperdag geldt alleen voor categorie B); een al aangevinkte waarde blijft zichtbaar. De server accepteert de PUT voor categorie A ongewijzigd (#2045).
- `docs/SPORTLINK-DATASERVICE.md` noemde een dataservice-endpoint `/standen` dat niet bestaat (404); het document beschrijft nu `/poule-indeling` en `/poulestand` (#2045).
- `seizoenEinde` van `GET /api/planner/team-schedule` is nu het einde van het seizoen dat de datum van vandaag bevat; eerder was het het laatste einde in de seizoenstabel, waardoor het schema te ver doorliep (#2032).
- De CI-guard voor themavariabelen meldt aanwezige CSS-variabelen niet meer sporadisch als ontbrekend (#2039).

## [3.20.1.0] — 2026-11-30

### Fixed
- Een synchronisatie die volledig is gelukt, wordt niet meer als databasefout gemeld wanneer de database de langlopende verbinding aan het einde verbreekt. De sync-vergrendeling vervalt vanzelf met de sessie; een mislukte vrijgave wordt nu alleen als waarschuwing gelogd, op beide databasetiers (#2005).
- De Planning toont clubwedstrijden die op dezelfde dag hetzelfde wedstrijdnummer dragen niet meer dubbel (één regel *Niet in Sportlink* naast één regel *Alleen in Sportlink*), bijvoorbeeld een toernooi dat per veld als aparte wedstrijd is ingevoerd. Zulke wedstrijden koppelen nu binnen hun nummer op veld en aanvangstijd; opnieuw synchroniseren hielp niet, omdat de gegevens al gelijk waren en alleen de koppeling ze oversloeg. Op beide databasetiers (#2012).
- De sync-leasetests op Postgres en SQL Server geven de lease ook vrij wanneer het sluiten van de tweede testsessie faalt (#2014).
- De Planning toont bij clubwedstrijden met hetzelfde wedstrijdnummer op één dag niet meer de knoppen *Toon* en *Open in Sportlink* die geen Sportlink-ID kunnen vinden en een misleidende melding gaven. Een regel die aan de veldplanner van Sportlink gekoppeld is houdt *Open in Sportlink* (alleen lezen); een regel die Sportlink niet kent krijgt geen knoppen. Het API-antwoord krijgt twee optionele velden (`nummerDubbel`, `sportlinkDeeplinkId`), op beide databasetiers (#2022).
- Vier clubcode-tests op SQL Server faalden wisselend, afhankelijk van de volgorde waarin testklassen draaiden: de importtests van de teambegeleiding vulden de gedeelde instellingencache vanuit de database en lieten hem gevuld achter. Die tests ruimen de cache nu op (op beide databasetiers) en de tests die een lege cache verwachten maken hem zelf leeg (#2017).

### Changed
- De testconventie voor de gedeelde instellingencache staat in `docs/DEVELOPER-SETUP.md` §7.3: een test die de cache vult ruimt hem na afloop weer op, en een test die een lege cache verwacht maakt hem eerst leeg. De regel wordt niet automatisch gecontroleerd (#2027).
- CI start de gebouwde Postgres-Function App nu echt (Core Tools 4.17.0, Azurite, eigen gemigreerde database, offline) en faalt als `/api/health` geen 200 met de csproj-versie geeft, de functielijst leeg is of het hostlog een laadfout bevat; zo wordt een extensie die een nieuwere host vraagt in de PR zichtbaar (#2015).
- De beheerdershandleiding en installatie-instructies verwijzen naar **App instellingen → E-mailantwoorden** voor het beheren van de e-mailverwerking en review per club (#2011).
- `HANDOFF.md` beschrijft de eindstand van de triage van 30 november 2026: de fix voor de sync-vergrendeling is samengevoegd en wacht op de release (#2020).
- Documentatie en afhankelijkheden opgeruimd na de dependency-updates van 30 november 2026: de bestandsnamen en groottes van de native QuestPDF-bibliotheken in `docs/ARCHITECTUUR-PDF-EXPORT.md` kloppen weer met pakket 2026.9.2, `docs/DEVELOPER-SETUP.md` noemt Azure Functions Core Tools 4.17.0 als minimale versie, en de overbodige directe pin op `System.Security.Cryptography.Pkcs` is verwijderd omdat `Microsoft.Data.SqlClient` 8.0.0 zelf de gefixte versie declareert (zie issue #1748) (#2016).

## [3.20.0.0] — 2026-11-16

- De gedeelde leesroute voor instellingen behoudt de auditnormalisatie van de optimalisatie-aanvang op beide databasetiers (zie issue #1977 en issue #1979).

- E-mailkarakterisatietests kiezen reviewmodus expliciet per clubsnapshot; de instellingenloader-guard volgt ook gedeelde adapters en bewaakt ontbrekende mappings op beide tiers (zie issue #1977).

- Clientcontracttests bewaken de expliciete bevestiging voor het uitzetten van e-mailreview, zowel zonder als met bevestiging (zie issue #1977).

- Private import van mailinstellingen behoudt hoofdletterongevoelige legacy-booleans en weigert afwijkende witruimte veilig (zie issue #1977).

### Added
- **E-mailverwerking per club** (#1977). De beheerder stelt verwerking, reviewmodus en één review-ontvanger per club in. Ontbrekende of onleesbare instellingen zetten verwerking veilig uit en review aan; review uitzetten vergt bevestiging en audit zonder adreswaarde. Een privé-importpad kan bestaande procesinstellingen eenmaal naar een expliciet gekozen club overnemen, zonder beheerderwijzigingen te overschrijven. Beide databasetiers; geen automatische productie-import.
- **Clubbrede optimalisatie-aanvang** (#1979). Beheerders stellen op App instellingen één nullable starttijd voor de veldoptimalisatie in. Latere teamvoorkeuren blijven leidend; bij een lege instelling blijven de standaardtijden per leeftijdscategorie gelden. Op beide databasetiers; de reguliere Planning blijft ongewijzigd.

- **Veld optimalisatie: vaste bediening en zelfstandig scrollende wedstrijdenlijst** (#1978). De samenvatting en veldplanning blijven boven de lijst; de lijstkop blijft zichtbaar. Dubbelklik op een wedstrijdblok om de selectie in Huidig en Optimaal te volgen en de lijst ernaartoe te scrollen. De lijst behoudt het actieve filter en toont een geselecteerde wedstrijd buiten dat filter tijdelijk met een duidelijke melding. De paneelhoogte volgt de inhoud tot u deze met muis of toetsenbord aanpast. Een toetsenbordsnelkoppeling slaat de wedstrijdblokken over. Handmatige verplaatsing, selectie en toetsenbordfocus blijven afzonderlijk herkenbaar.

### Changed
- E-mailpoll controleert eerst alleen het aantal ongelezen inboxitems; een lege inbox wekt de database niet. Bij ongelezen mail blijft een verse, veilige clubinstelling verplicht. Beheeracties auditen alleen gewijzigde e-mailvelden en geven bij ontbrekend e-mailschema een duidelijke conflictrespons (zie issue #1977).
- **Planning sneller bij de eerste aanvraag en volgende zaterdagen:** hergebruik van reeds geverifieerde wedstrijdnummers vermijdt overbodige Sportlink-detailaanroepen; beide databasetiers schrijven veldplannerblokken in één batch. De bestaande timer bereidt vier zaterdagen ook zonder gesynchroniseerde wedstrijden voor. Planning haalt volgende zaterdagen serieel vooraf op, toont een recente kopie direct en controleert de actuele stand opnieuw; clubwissels, navigatie en eigen mutaties wissen of annuleren oude gegevens. (#1994)
- Architectuur/CI: .NET 11 is geen LTS en wordt voorlopig niet overgenomen; de stack blijft op .NET 10 (WZ-ADR-015). Dependabot negeert voortaan major-versies >= 11 voor aan .NET gekoppelde pakketten, zodat alleen .NET 10-updates binnenkomen; zie issue #1992 (onderzoek: #1988)

### Changed
- De elf eerder geteste minor- en patchupdates van AngleSharp, Coverlet, Blazor WebAssembly/MSAL, SqlClient, Logging, Microsoft Graph, Test SDK, OpenAI en Pkcs hersteld na het sluiten van de ongeïntegreerde Dependabot-PR (#1983).
- De gerelateerde Microsoft.Extensions.AI.Abstractions-, Microsoft.Extensions.AI.OpenAI- en Microsoft.Extensions.Logging.Abstractions-pakketten gezamenlijk bijgewerkt naar 11.0.0; BlazorAdmin declareert Logging.Abstractions direct (#1986).
- De Claude Code Action-pinnen bijgewerkt en de issue-labeltrigger expliciet afgestemd op `turn: claude-code`; de eerder bewust uitgesloten gh-commando's (`api`, `issue view`, `pr view`, `pr review`, `pr merge`, `pr ready`, `issue edit`) ook in auto mode expliciet geweigerd (#1989).

### Fixed
- Review-ontvangers voor e-mailinstellingen worden na trimmen begrensd op 320 tekens, gelijk aan de databasekolom; de gedeelde beheerdervalidatie en het invoerveld hanteren dezelfde grens (#1977).
- De e-mailpoll bewaart de bestaande, persistent begrensde database-noodmail bij uitgeputte verbindingspogingen, met het echte aantal ongelezen inboxitems uit metadata. Verbindingsherstel wist de uitvalregistratie. Instellingen- en schemafouten blijven veilig stoppen zonder valse uitvalmelding; beide tiers gebruiken dezelfde pollbinding. Beheeracties en de private import auditen alleen werkelijk gewijzigde e-mailvelden; schakelaars gebruiken consequent `0`/`1` en ontvangerwaarden blijven ingesteld/niet ingesteld (#1977).
- De voorwaarden voor een e-mailpoll staan eenmalig in de gedeelde kern: een lege inbox blijft zonder databasewake, en een mislukte instellingenlezing stopt de verwerking vóór berichtinhoud of mailboxmutaties. Dit verwijdert de nieuwe tierduplicatie zonder gedragswijziging (#1977).
- Veld optimalisatie toont de toetsenbordsnelkoppeling naar de wedstrijdenlijst ook na scrollen in het bovenpaneel; de browsercheck controleert dit met echte Tab-navigatie op mobiel en na handmatig verkleinen op desktop (#1978).
- Veld optimalisatie past de beschikbare paneelhoogte ook opnieuw toe wanneer het mobiele navigatiemenu sluit; de browsercheck controleert dit na het uitklappen van de Admin-groep (#1978).
- Veld optimalisatie activeert een touchselectie alleen na een voltooide tik op hetzelfde blok; pan, annulering, beweging, een ander doel, een tweede pointer en een verlopen tik blijven inert. Ook browsers die de touchklik als muisklik melden worden ondersteund. Dubbelklik met de muis en gesynthetiseerde schermlezeractivering blijven werken; listeners worden ook na vertraagde initialisatie en navigatie opgeruimd. De browsercheck blokkeert onbekende loopbackpoorten en onderschept relatieve API-aanroepen (#1978).
- Veld optimalisatie behoudt de wedstrijdselectie na een mislukte herberekening en wist haar alleen bij een geaccepteerd nieuw plan; een verouderd antwoord wijzigt de selectie niet (#1978).
- De Veld optimalisatie-browsercheck wacht nu na een schermhoogtewijziging tot de nieuwe paneelmaat is berekend en herstelt de volledige testplanning vóór de touchcontrole; zo vergelijken de scroll- en touchcontroles de bedoelde scherm- en testgegevens (#1978).
- Auditwaarden voor de clubbrede optimalisatie-aanvang gebruiken op beide tiers consequent `HH:mm`. Het OpenAPI-schema is aangevuld met het al bestaande antwoordveld `StandaardVoorkeurTijd` van de speeltijden-API; dit documenteert bestaand gedrag en voegt geen responseveld toe (#1979).
- Private infrastructuurpatronen worden alleen bij een push naar `main` in de basisrepository gecontroleerd; dit gebeurt na de merge en beschermt de PR niet vooraf. De deployworkflow controleert dezelfde patronen vóór build, migratie en deployment, ook bij een handmatige productiestart. Algemene securityscans blijven op alle bestaande events actief. Negatieve workflowmutaties bewaken deze koppeling en ontbrekende of ongeldige privéconfiguratie blokkeert de productiecontrole (#1980).


## [3.19.0.0] — 2026-11-15

- **Speeltijden met aantal helften; 35+ en VR30+ met hun eigen speeltijd** (#1962). Op Instellingen > Speeltijden kiest u 1 of 2 helften; het totaal wordt berekend als helften × helft + rust, zonder buffer (de buffer stelt u in bij Veld optimalisatie). De senioren gaan daardoor van 115 naar 105 minuten. De KNVB-categorieën 35+ en VR30+ (1 × 20 minuten, geen rust, half veld, standaardtijd 20:00) worden toegevoegd voor elke club die al speeltijden heeft (de democlub krijgt ze via zijn kopie), en een team als `35+1` of `VR30+1` krijgt die speeltijd in de optimalisatie. Schemawijziging op beide databasetiers (Postgres-migratie 054, SQL Server `dbo.Speeltijden.WedstrijdHelften`); `wedstrijdHelften` in de speeltijden-API.
- **Veld optimalisatie rekent weer met de buffer en de teamregels** (#1960). De buffer op de pagina en de teamregels (`BufferVoor`, `BufferNa`) gelden voor elke wedstrijd; sinds #1559 kreeg elke wedstrijd met een Sportlink-speelduur buffer 0, waardoor de bufferinstelling en de teamregels niets meer deden. De duur komt alleen uit de speeltijden van de club, niet meer uit Sportlink (WZ-ADR-014). Teambuffers zoeken het team nu op dezelfde manier als voorkeursveld en voorkeurstijd, dus een regel op `1` geldt ook voor `[club] 1`. Het veld `sportlinkLeidend` is uit het auto-plancontract verwijderd. Een nieuwe CI-guard bewaakt dat de optimalisatie geen Sportlink-duur gebruikt en de Planning geen optimalisatieregels. De Planning is niet gewijzigd. Beide databasetiers.
- Vastgelegd als architectuurbesluit WZ-ADR-014: de Planning toont Sportlink zoals het is, Veld optimalisatie rekent alleen met de eigen instellingen (speeltijden, buffer van de pagina, teamregels, voorkeurstijden, velden). Vervangt #1559 voor de optimalisatie; de uitvoering volgt in #1960 en #1962. Alleen documentatie en werkinstructies, geen gedragswijziging (#1961).
- De e-mailtester en andere AI-aanroepen falen niet meer met "Dry-run mislukt" als bij een model met reasoning (zoals `gpt-6-luna`) de instelling `AiReasoningEffort` ontbreekt: dan geldt automatisch `none` (#1958).

## [3.18.0.0] — 2026-11-14

- Samenwerking tussen ontwikkelagents krijgt een expliciete reviewroute, vooraf verplichte verificatie en een blijvend bevindingenregister dat ook latere rondes blokkeert bij open punten. Releasevoorbereiding is herstelbaar en herhaalbaar; invoering begint in schaduwmodus met behoud van bestaande waarborgen (#1940).

- De kop van de veldbezetting op Planning toont het aantal wedstrijden. De lijst sorteert op aanvangstijd en daarna op basisveld en subpositie (#1952).
- Nooit gestarte sync-jobs krijgen na de hersteltermijn op beide databasetiers de eindstatus `failed` met een vaste melding en UTC-eindtijd. Ze worden niet opnieuw ingepland; late queueberichten kunnen niets uitvoeren of overschrijven (#1912).

- De timeouttest van de Azure Management-client faalde soms in CI door de volgorde van annuleringscallbacks. De test is nu op beide tiers deterministisch; het productiegedrag is ongewijzigd (#1941).
- Beheerders zien op Instellingen een sync-logboek met voortgang per fase, recente resultaten en redenen bij een onvolledige run. Een tweede klik volgt de lopende synchronisatie. Het logboek bewaart alleen codes, tijden en aantallen, gedurende 30 dagen op beide databasetiers; de bestaande syncactiviteit ruimt ook inactieve clubs op. Gedeeltelijke resultaten blijven als jobstatus behouden en een verlopen eerste queuebericht kan geen nieuwe run doorkruisen (#1912).
- CI: de .NET-job doet één restore en één Release-build van de hele solution; de testsuites draaien daarna zonder opnieuw te bouwen. De maintainability-analyzerguard bouwt niet meer apart: hij controleert alleen nog dat CA1502/1505/1506 op `error` staan, zodat de gewone build elke overtreding vangt; het plafond `analyzer-overtredingen` is vervallen (#1945).

- Een synchronisatie die door een gecrashte of herstarte host blijft hangen, wordt nu automatisch hersteld (beide databasetiers, zie issue #1839): een job die 30 minuten op "running" staat geldt als onderbroken en wordt hoogstens 2 keer opnieuw aangeboden; daarna staat hij op "failed" met een melding. Het herstel heeft geen eigen timer en dus geen extra kosten of database-wake-ups: het loopt mee wanneer een sync wordt gestart, de syncstatus wordt opgevraagd of de geplande sync draait. Elke afronding is aan het pogingnummer gebonden, zodat een verouderde worker een herstarte poging niet kan overschrijven. Nieuwe kolom `Attempt`/`attempt` op de sync-jobtabel (additief; een bestaande lopende job telt als poging 1).
- CI: de Build-workflow draait de guards, de zware guard-zelftests en de .NET-build nu in parallelle jobs. De verplichte check *Build FunctionApp + BlazorAdmin* is een aggregatiejob die op alle jobs wacht, ook op de twee verse-databasejobs, en faalt bij elke uitkomst anders dan geslaagd (#1942).

- Het resultaatpaneel van **Wedstrijd aanmaken** toont nu het thuis- en uitteam zoals die naar Sportlink zijn gestuurd, met erbij of het uitteam aan een team is gekoppeld. Na een echte aanmaak leest de app de wedstrijd bij Sportlink terug en waarschuwt als Sportlink een ander uitteam toont dan opgegeven; een dry-run of een mislukte teruglezing geeft geen waarschuwing. Op beide databasetiers. Vervolg op #1871 (#1892).
- Het clubneutrale seizoensschema van vóór de seizoensstartmaand per club is opgeruimd (#1747): `public.season` (migratie 051) en op SQL Server `dbo.Season` en `dbo.sp_UpdateSeasonTable`. De seizoenen staan al sinds #1715 per club in `public.clubseason` / `dbo.ClubSeason`; geen gedragswijziging, wel een schemawijziging op beide databasetiers.
- De merge-automatisering laat na een merge naar `develop` ook één `Fase: gemerged`-comment op het issue achter (PR-nummer en merge-SHA, per PR hoogstens één keer), zodat een issue niet op een oude `verwerking`- of `eigenaarsbesluit`-comment blijft staan. Nieuw is de handmatig startbare workflow `reconcilieer-issue-status.yml`, die de status van één issue met precies één sterk gekoppelde open PR herstelt en beschermde statussen en `turn:`-labels ongemoeid laat. Alleen CI-automatisering, geen versiebump (zie issue #1867).

- De zes gelijke velden van een inkomend bericht staan in `InkomendBerichtBasis`; de concrete tiermodellen behouden hun naamruimte, sealedness en eigen nullability/defaults voor `ConversationId` en `Body`. De JSON-volgorde blijft gelijk voor Newtonsoft en System.Text.Json (zie issue #1937).
- De instellingen-snapshot, het e-mailsjabloon en de verwerkingsstand zijn gedeelde records in `Planner.Shared/Email/`; hun veldvorm en defaults blijven gelijk. `EmailVerwerkingStand` is publiek zoals op Postgres; op SQL Server was het record intern en de opslaginterfaces en callers zijn nog steeds intern (zie issue #1934).
- De volledige verwerking van één geclassificeerd e-mailbericht staat eenmalig in `Planner.Endpoints`, met behoud van de bestaande buiten-scope-afhandeling, correctiedetectie, lazy reply-instellingen, traceopslag en notificatievolgorde; beide tiers leveren alleen hun adapters (zie issue #1929).
- De e-mailbatchfilters delen nu `EmailBatchFilterKern` in `Planner.Shared`; beide tieromhulsels leveren hun eigen berichtheaders en Graph-adapter aan. Filtervolgorde, acties en foutafhandeling blijven gelijk (zie issue #1927).
- **E-mailclassificatiebatch gedeeld** (#1925): batchafhandeling staat eenmalig in `Planner.Endpoints`; SQL Server en Postgres behouden hun eigen body- en datumvalidatie-adapter.
- CI: de Build-job toont de duur van guard, fixturetests en mutatietests van de agentinstructies afzonderlijk, net als die van de EgressGuard-guard en zijn zelftest. Commando's en volgorde zijn gelijk gebleven (#1930).
- CI: de mutatietest van de agentinstructieguard stopt per mutant bij de eerste rode test, zodat hij lokaal ruim de helft sneller klaar is; de basislijn draait nog volledig en elke mutant moet nog steeds rood worden (#1931).

## [3.17.1.1] — 2026-11-13

- **Planning: de eerste keer dat een datum wordt geopend duurde ±15 seconden** (zie issue #1917). Sinds 3.17.1.0 vraagt de Planning het bondswedstrijdnummer van elk nieuw veldplanner-blok eenmalig bij Sportlink op (±40 opvragen, 6 tegelijk); de tweede keer duurde het openen 2,8 seconden. Een nieuwe timer (`SportlinkVeldplannerVoorbereiding`, twee keer per dag om 06:30 en 18:30 UTC, beide databasetiers) legt de blokken en wedstrijdnummers vooraf vast voor de komende 28 dagen, zodat de Planning ze al in de tabel vindt. Daarnaast lopen nu 10 opvragen tegelijk in plaats van 6, voor een datum die de timer nog niet kende. De timer doet niets voor de democlub of bij een uitgeschakelde extensie, stopt na drie opeenvolgende mislukte datums, en schrijft alleen het verschil. Geschat verbruik: circa 3% van het gratis maandtegoed aan GB-seconden (zie `docs/MONITORING.md`). Na de Codex-review: de SQL Server-datumquery van de timer sluit nu ook zacht-verwijderde wedstrijden uit (net als Postgres), en de Sportlink-keten (veldplanner-opvraag, wedstrijdnummer-opvraag, tokenbeheer en de opslag-stap) logt alleen het uitzonderingstype en nooit het uitzonderingsobject, omdat dat een host of querystring met de publieke `clientId` kan dragen.

## [3.17.1.0] — 2026-11-13

- **Wedstrijden verdwenen uit de Planning en uit `his.matches` op drukke speeldagen** (zie issue #1915). Sportlinks `/programma` geeft per aanroep maximaal 100 rijen terug en laat de rest zonder foutmelding weg; zonder `aantaldagen` is het venster 28 dagen terwijl `weekoffset` maar 7 dagen opschuift, dus de vensters overlapten en elk kapte af. De reconciliatie las dat als "deze wedstrijden bestaan niet meer" en markeerde ze als verwijderd, waarna Sportlink ze nooit meer teruggaf. De sync vraagt nu aansluitende vensters van 8 dagen op en splitst een venster dat het plafond raakt in thuis en uit, en zo nodig per team. Blijft een venster toch afgekapt, dan telt de sync als onvolledig en reconcilieert hij niet. Beide databasetiers. De eerstvolgende sync na deze release zet ten onrechte verwijderde wedstrijden terug.
- **Planning: geen dubbele regels meer door verschillende clubnamen** (issue #1915). De Planning koppelde een eigen wedstrijd aan het veldplanner-blok van Sportlink op teamnaam. Sportlink noemt een club in de dataservice anders dan in de veldplanner, dus dezelfde wedstrijd stond dubbel (*Niet in Sportlink* naast *Alleen in Sportlink*). De koppeling loopt nu uitsluitend via ID's die Sportlink zelf uitgeeft (`PublicMatchId`, en het bondswedstrijdnummer). Nieuwe tabel `sportlinkveldplannerblok` (Postgres-migratie 050, SQL Server `dbo.SportlinkVeldplannerBlok`): een afgeleide kopie van de veldplanner met per wedstrijd een hash, zodat een planningsaanvraag alleen het verschil wegschrijft. Het bondswedstrijdnummer wordt eenmalig per wedstrijd bij Sportlink opgevraagd en bewaard. Een wedstrijd waarvan het nummer (nog) niet bekend is, blijft zichtbaar als afwijking.

## [3.17.0.2] — 2026-11-12

- De pagina Planning gaf bij Veldbezetting "Interne fout" op productie. Oorzaak: sinds 3.17.0.0 las de gedeelde speeltijden-lookup de kolom `standaardvoorkeurtijd` met een harde cast naar `TimeSpan`, terwijl Npgsql 10 voor een `time`-kolom een `TimeOnly` levert; elke rij met een voorkeurstijd gaf daardoor een `InvalidCastException`. De lookup herkent nu beide typen (Postgres en SQL Server). Nieuw: een test tegen de echte Postgres-driver, een unit-test per drivertype, en een leesproef in `/api/health` (`readPathsOk`, beide databasetiers) waarop de deploy-smoke-test faalt, zodat zo'n fout bij een volgende uitrol de deployment onderschept (#1911). De zichtbaarheid van sync-runs voor beheerders staat in issue #1912.

## [3.17.0.1] — 2026-11-12

- De Admin GUI werd bij de uitrol van 3.17.0.0 niet vernieuwd: de deploy-pipeline sloeg de Blazor-uitrol ten onrechte over, waardoor alleen de API en de database waren bijgewerkt. Dat is hersteld, en de pipeline meldt een overgeslagen GUI-uitrol voortaan als fout (#1908).

## [3.17.0.0] — 2026-11-12

- De auditregistratie van een aangemaakte clubwedstrijd legt nu het echte `PublicMatchId` van Sportlink vast in plaats van de tijdelijke waarde, op beide databasetiers. Daardoor is een latere wijziging of verwijdering aan de aanmaak te koppelen. Alleen bij een geslaagde, echte aanmaak; een fout bij het bijwerken breekt de aanmaak niet af (#1879).
- Het standaard AI-model in de lokale instellingsvoorbeelden en de documentatie is `gpt-6-luna`, de door de provider aangewezen opvolger van `gpt-4o-mini`, dat op 14 januari 2027 uit de API verdwijnt. Een model met reasoning weigert de vaste temperatuur van de AI-aanroepen. Daarom is er een nieuwe optionele app setting `AiReasoningEffort` (`none`, `low`, `medium`, `high`, `extra-high`): als die is ingesteld, laat de app de temperatuur weg en stuurt de gekozen reasoning-inspanning mee, op beide databasetiers. Leeg laat het gedrag voor `gpt-4o-mini` ongewijzigd. De code heeft geen vaste modelnaam; de eigenaar zet nog `AiModelName` (`gpt-6-luna`) samen met `AiReasoningEffort=none`, zet de GitHub Variable `AI_MODEL_NAME` en test het model op geanonimiseerde berichten (zie issue #1756).
- Het DPO-besluit over de relatiecode van officials staat vast in de documentatie: gerechtvaardigd belang als rechtsgrond, geen aparte bewaartermijn voor de prefill, en het mutatie-auditlog mag de ingevoerde relatiecode houden, met een bewaartermijn van 365 dagen (de bestaande standaard, per club instelbaar). Er is geen codewijziging (#1869).
- PR-statusautomatisering waarschuwt concreet bij een mislukte permissiecontrole; de geïsoleerde lokale verificatiehelpers draaien ook in CI (#1810).

- Agentinstructies zijn beter laadbaar en leesbaar: veiligheids- en kostenregels staan bovenaan `AGENTS.md`, lange alinea's zijn opgesplitst, elke `AGENTS.md` eindigt met een laadcontrole (canary) en de guard bewaakt een maximale regellengte; `FunctionApp/AGENTS.md` herhaalt de harde stops kort (zie issue #1898).
- Nieuwe GitHub-titels, bodies, comments, reviewcomments en workflow-uitvoer moeten in het Nederlands worden geschreven (#1896).
- Clubgebonden beheerpagina's (Planning, Veld optimalisatie, Leermomenten, Teamaliassen, Rolrechten, Thema, Sportlink Web Extension, Feedback) passen een te late response van de vorige club niet meer toe na een clubwissel, en slaan nooit een thema of instellingen van een andere club op. Ook de uitkomst van een actie die nog voor de vorige club liep (opslaan, kleuren ophalen van de website, publiceren, teamlijst opnieuw opbouwen, alias- of leermomentactie, koppeling) verschijnt niet meer onder de nieuwe club; een late verwijderactie van de vorige club sluit geen verwijderbevestiging meer die intussen voor de nieuwe club is geopend, en de knop 'Ophalen van website' blijft na een clubwissel niet hangen. Planning en Veld optimalisatie laden de Sportlink-extensievlag opnieuw bij een clubwissel (#1872).
- Veldoptimalisatie past de getoonde planning exact toe, inclusief handmatig gekozen deelvelden. Onbekende teams zonder betrouwbare speelduur blokkeren andere geldige wijzigingen niet.
- The orchestration workflow now fills each available agent slot with safe assigned work, reuses completed agents, and reports verified capacity without bypassing ownership or review holds (#1860).
- De clubkiezer, startpoort en initialisatie van de hoofdindeling staan nu in het aangrenzende partial-bestand; gedrag blijft gelijk (zie issue #1807).
- API-bodybegrenzing hergebruikt de gedeelde uitvoeringspoort met behoud van bestaande parsers en endpointvalidatie (zie issue #1811).
- Clubcodevalidatie vereist nu het volledige invoerformaat en clubcodes worden veilig gemaakt vóór logging op beide databasetiers (zie issue #1811).
- De SQL Server-deadlocktest van het exact toepassen van een planning is niet langer afhankelijk van welke taak na de deadlock het eerst klaar is, en de vertaling van een deadlock (fout 1205/3960) naar een veilig conflict (409) heeft nu ook een deterministische unittest zonder database; geen gedragswijziging (#1888).
- O23-teams gebruiken overal de speeltijd van JO23 in plaats van de seniorenduur, ook als Sportlink het team als "Senioren" levert: in de veldbezetting, dagplanning, wedstrijdopzoeking, planner-view, automatische planning, het aanmaakformulier en de beschikbaarheidscheck per e-mail, op beide databasetiers. In de automatische planning volgen O23-teams daardoor ook de standaard voorkeurstijd en de sorteervolgorde van JO23. Ontbreekt de JO23-speeltijd of is de duur 0, dan geldt de huidige sleutel; seniorenteams (eerste elftal, vrouwen, veteranen) houden hun eigen sleutel. Een herkend seniorenteam krijgt in de beschikbaarheidscheck per e-mail nu de speeltijd uit zijn Sportlink-categorie (`Senioren` → 1-99, `Senioren Vrouwen` → VR) in plaats van handmatige planning; een onbekende categorie blijft handmatige planning en jeugdteams blijven ongewijzigd. Ook de real-time Sportlink-bezetting op de SQL Server-tier geeft een O23-team zonder teamrij de JO23-duur, net als het databasepad. G-teams houden hun eigen speeltijdsleutel. De gesynchroniseerde data verandert niet; op Postgres wordt de planner-view pas bij de eerstvolgende synchronisatie vernieuwd (#1863).

### Breaking
- `/api/health` exposeert niet langer database-, schema-, migratie-, TLS-, sync- of tierdiagnostiek. Deploy- en readinessvelden zijn geaggregeerd; details zijn beschikbaar via admin-only `GET /api/beheer/health` (#1811). Dit is een contractwijziging; op eigenaarsbesluit (#1811) zonder MAJOR-versiesprong.

### Added
- Een bericht zonder herkenbaar eigen team gebruikt nu het team van de afzender als die in de teambegeleiding bij precies één team staat; het antwoord noemt dat team met een controleregel. Bij meerdere teams, een onbekende afzender of een afwijkend Reply-To blijft de wedervraag om het team. Een genoemd team wint altijd. Beide databasetiers, met een index op het genormaliseerde e-mailadres (Postgres-migratie 049, SQL Server persisted computed column); het adres komt nooit in trace of log en de opzoeking schrijft geen inzageregel. De beheerderstester doet de opzoeking niet, en de SQL Server-demoseed zet `QUOTED_IDENTIFIER` aan voor de nieuwe kolom (#1862).

### Changed
- De Sportlink contract-check-noodmail wordt nu hoogstens één keer per Nederlandse kalenderdag (Europe/Amsterdam) verstuurd, ongeacht het tijdstip van de check; het vaste 24-uursinterval (in de praktijk om de twee dagen) vervalt. Geen schemawijziging; beide databasetiers gebruiken dezelfde gedeelde beslissing. Een geslaagde check wist het laatste verzendmoment niet meer, zodat afwijking, geslaagd, afwijking op dezelfde dag geen tweede mail geeft (zie issue #1815).
- 21 planner-wire-DTO's die op SQL Server en Postgres woordelijk gelijk waren staan nu eenmalig in `GedeeldeBron/PlannerDto/` en worden per tier link-gecompileerd; naamruimten, JSON-vorm, het inlezen van requests en gedrag blijven gelijk, vastgelegd in characterization-tests die op beide tiers draaien. Twee auto-plan-typen volgen na de open PR's die ze wijzigen (#1856).
- Nieuwe workflow `beurt-invariant.yml` bewaakt elke 15 minuten dat het `turn:`-label overeenkomt met de volgende beurt uit de nieuwste overdrachtscomment (issue én gekoppelde PR, Nederlands en Engels) en signaleert afwijkingen met één comment, zonder labels te wijzigen; het gedeprecieerde label `status: waiting-codex` is uit `labels.json` verwijderd en `CONTRIBUTING.md` legt de overdrachtsvolgorde vast; de bewaking beoordeelt elk open issue met een `turn:`-label, een open gekoppelde PR of ten minste één comment, ongeacht de leeftijd van de overdracht, en meldt geen ontbrekend `turn:`-label als de nieuwste overdracht een PR noemt die niet meer open is (#1858).
- Unused authentication members were removed from the shared auth interface and implementations; synthetic tests preserve existing role and logout behavior (see issue #1808).
- Removed an unreferenced email HTML generation method and its dedicated tests; active browser and export renderers are unchanged (see issue #1808).
- Remove the unused optional time normalizer, five unreferenced SQL planner facade forwards and four no-op test placeholders; keep their active repository implementations and maintained tooling. Update current test documentation and annotate historical references to the removed placeholders. (zie issue #1808)
- De bestaande veldeditor is naar een gedeelde Razor-component verplaatst; modelbinding, validatie en de bestaande save-/annuleerhandlers blijven gelijk (zie issue #1807).
- In deze deelscope documenteren Blazor- en themahelpers hun huidige rol; verouderde Dagplanning- en verplaatsingsverwijzingen zijn gecorrigeerd in de bijgewerkte bestanden, zonder gedrag te wijzigen (zie issue #1806).
- Verouderde port- en incidentgeschiedenis en plan-/kostenverwijzingen in de monitoring-noodmailcommentaren vervangen door actuele uitleg van throttle-opslag en de provider-eigen uitvalmonitor; de reden voor een letterlijke timer-cron blijft bij beide tiers behouden; codegedrag ongewijzigd (zie issue #1805).
- Postgres-beheerfuncties en repositories beschrijven hun huidige verantwoordelijkheden; de toelichting op datumformattering, gegenereerde ids, response-casing en auditretentie blijft behouden (zie issue #1805).
- De gedeelde HTML-generator voor de veldplanner is per verantwoordelijkheid in partial-bestanden opgesplitst; de publieke aanroepen en de gegenereerde browser- en e-mail-HTML blijven gelijk (zie issue #1807).
- De fingerprint-, publieke titel-/diagnostiek- en foutclassificatiehelpers van `GitHubIssueReporter` staan in een eigen partial-bestand; de bestaande methoden en werking blijven gelijk (zie issue #1807).
- De bestaande beheer-DTO's zijn per domein in modelbestanden gegroepeerd; JSON-contracten en type-inhoud zijn ongewijzigd (zie issue #1807).
- Removed the unused API status service and placed existing shared-logic tests in `Planner.Shared.Tests` (see issue #1808).
- Removed unreferenced Bootstrap JavaScript assets and unused starter-menu icon selectors; the linked Bootstrap CSS remains (see issue #1808).
- Clarified the Postgres error-reporting adapter documentation while retaining its tier-specific egress and fingerprint rationale (see issue #1805).
- In Planner.Shared, removed planning-comment provenance while retaining the tier-independent logic and planning invariants (see issue #1806).
- Clarified planner comments to match current implementations and documented decisions while retaining their scheduling and tier-parity rationale (see issue #1805).
- Het reviewrondelimiet voor Codex en Claude Code (AGENTS.md en de automatische issue-beurt van de bot) is van twee naar drie rondes per PR gegaan; pas daarna beslist de eigenaar, zie issue #1835.
- BlazorAdmin: XML-documentatie voor tijdnormalisatie en Gantt-layout bijgewerkt; gedrag ongewijzigd (zie issue #1806).
- De SQL Server-planner geeft voor de niet-opgeslagen optionele eerste-elftalnaam nu expliciet `null` door, gelijk aan Postgres; de settings-loader guard hoeft deze ontbrekende sleutel niet meer uit te zonderen (#1821).
- Fixture filtering and planner classification preparation now share one implementation across database tiers (#1816).
- The SQL Server and Postgres KNVB repositories keep their native query rules while sharing the pure free-Saturday selector; the explicit tier-pair mapping, read-only pair report and contract tests document this bounded implementation (zie issue #1813).
- The SQL Server KNVB contract test now verifies case-insensitive behavior in its disposable catalog and that both connection settings resolve to the same database target; Postgres retains its strict CHECK (zie issue #1813).
- De KNVB-kalender-PDF-lezer (`KnvbPdfService`) stond woordelijk in beide databasetiers en staat nu eenmalig in `Planner.Shared/Email/`; bestandsnaam, cache en fail-safe gedrag blijven gelijk, met unit-tests op slug, seizoen, cache en leesfout (zie issue #1813).

### Security
- Providerinvoer in leermomenten behoudt nu ook een tijdbereik (`10:30-12:00`, ook met gedachtestreepje, compact of met spaties: `10:30–12:00`, `10:30 - 12:00`) en dag-maand (`14-11`) als planningsnotatie; telefoonnummers met dezelfde scheidingstekens blijven `[nummer]`, opslag-/tracesanering ongewijzigd (#1870).
- Providerinvoer maskeert lange nummerreeksen in leermomenten en behoudt geldige datum- en tijdnotatie (zie issue #1809).
- Email answers use a neutral greeting when no safe display name is available; authorized internal review retains a bounded, escaped original sender address. Contact-pattern masking and both-tier output coverage are strengthened, with captured-provider regressions preserving numeric planning data. Provider body processing stays bounded and omits unfinished boundary fragments while preserving the truncation marker and whole masking tokens (#1809).
- The availability API contract now documents normalized, bounded warning output and the team-name display fallback on both database tiers (#1809).
- E-mailverwerking verhard vóór review mode uit gaat (#1809, beide tiers): alleen exact `false` (hoofdletterongevoelig) schakelt review uit; afzendercontrole is syntactisch en blokkeert ongeschikte adressen voor automatisch antwoorden. Onderwerp-, naam- en waarschuwingsuitvoer wordt begrensd en gesaneerd; de provider ontvangt geen afzenderidentiteit en herkenbare contactpatronen in onderwerp, berichttekst en correctiecontext worden gemaskeerd. Dit beperkt geen andere persoonsgegevens en vervangt de open verwerkingsafspraken (zie issue #1736) niet; #43 blijft afhankelijk van eigenaaracceptatie.

### Fixed
- Een tijdelijke fout (HTTP 5xx, 429 of time-out) van de Sportlink-dataservice laat de dagelijkse sync niet meer meteen mislukken: op beide databasetiers proberen alle dataservice-aanroepen (teams, programma, uitslagen, wedstrijddetails) het maximaal driemaal, binnen een gedeeld budget van zes extra pogingen per run. Een herhaalde poging duurt hoogstens 30 seconden en na vijf minuten looptijd start geen herhaling meer (de `functionTimeout` is tien minuten), zodat ook een hangende dataservice de run via herhalingen niet over de tijdslimiet duwt. Een melding "sync gedeeltelijk mislukt" heeft nu een eigen categorie met overzicht van de mislukte fases (in plaats van "Configuratie/status"), met één vaste fingerprint voor alle fasecombinaties. De SQL Server-timer, `/sync-matches` en de syncjob gedragen zich gelijk aan de Postgres-tier (fout bij gedeeltelijk mislukt, `207`, ook bij een ontbrekende `sportlinkApiUrl` als fase `configuratie`). De bewuste stop van #1081 blijft (#1779).
- The SQL Server forwarding integration test uses an explicit test connection for the production persistence repository; runtime configuration remains lazy and unchanged (#1799).
- Een teamcontactvraag krijgt pas een automatische bevestiging nadat de eenmalige doorstuuractie door Graph is geaccepteerd en die uitkomst duurzaam is opgeslagen. Onbekende uitkomsten en oude verwerkingsrijen gaan ter beoordeling zonder tweede doorstuurpoging; het reviewvoorstel beschrijft de uitkomst neutraal (#1799, beide databasetiers).
- Both database-tier reply adapters now carry the incoming sender name and message body into the team-contact forwarding request; their focused regressions use approved synthetic fixtures (#1799).
- E-mail: een beschikbaarheidsvraag zonder herkend eigen team gaat niet meer naar de planner, maar krijgt de wedervraag om welk team het gaat. Het team wordt niet meer afgeleid uit een wedstrijd tegen dezelfde tegenstander op een andere datum (daar werd stil de oudste van meerdere eigen teams gekozen), en alleen de eigen clubnaam telt niet als genoemd team. Een herkend team zonder bekende speelduur gaat naar handmatige planning in plaats van "geen veld beschikbaar" met een interne beheerinstructie; zo'n niet-uitgevoerde check maakt de zekerheidspoort onzeker. Een losse categorie als "O23" vindt de speeltijd van JO23 (beide tiers) (#1861).
- GitHubIssueReporter begrenst elke afzonderlijke GitHub HTTP-aanroep op vijftien seconden; annulering is optioneel beschikbaar, maar de tieradapters geven het Function-annuleringstoken niet door. Een afgebroken issue-aanmaak wordt niet automatisch opnieuw verzonden (zie issue #1803).
- De Azure Management-aanroep die het FetchSchedule-schema toepast heeft nu dezelfde expliciete time-out van tien seconden als de andere uitgaande beheerrequests (zie issue #1803).
- Feedbackpublicatie en GitHub-statuscontrole stoppen na 15 seconden en gebruiken functieannulering waar die aan de aanroep is doorgegeven; een afgebroken of HTTP 408/5xx issue-POST laat de melding op `publiceren` staan, en "Publiceer" herstelt dat automatisch: eerst wordt via de GitHub-issuelijst (niet de search-API) gezocht naar een issue met de unieke, niet-herleidbare publicatiereferentie van de melding en dat wordt gekoppeld, anders wordt opnieuw geplaatst; bij onbereikbaar GitHub blijft de melding herstelbaar. De zoekgrens is het begin van de publicatiepoging (nieuwe kolom `PublicatieGestartOpUtc`, Postgres-migratie 048 en `Script.PostDeployment1.sql`) en schuift door mislukte herstelpogingen niet op, ook niet voor een melding die al vóór deze kolom bleef hangen; een tweede klik kan pas herclaimen na 4 minuten, langer dan één volledige herstelpoging; de referentie staat altijd aan het einde en kan door een melder niet worden vervalst, en een oudere melding zonder referentie krijgt er vóór haar eerste POST een, op beide databasetiers (zie issue #1803). Het herstel koppelt alleen een issue dat de uitgever zelf heeft aangemaakt (herkomstcontrole via het account achter het token); is die niet vast te stellen, dan blijft de melding herstelbaar.
- De reflectieve autorisatietests ondersteunen functieannulering met een neutrale token en blijven alle rollen op beide databasetiers controleren (zie issue #1803).
- Ontbrekende herplandatums worden uit expliciete tekst aangevuld; directe dagnaamvragen met onder meer "op zaterdag" en "Is zaterdag mogelijk?" corrigeren de modeldatum zonder losse beschikbaarheidsmededelingen of expliciet bevestigde datums te verschuiven (zie issue #1817).
- De AI-adapters, gedeelde e-maildatumherkenning en e-mailherplandeadline gebruiken de Nederlandse kalenderdatum; bredere hostlokale datumgrenzen in de beschikbaarheidsplanner blijven uitgesteld onder issue #1803 (zie issue #1817).
- Datumcorrectie in inkomende planningsmail gebruikt een losse dagnaam alleen bij een direct planningsverzoek, behoudt bij herplannen de huidige wedstrijddatum en houdt een overeenkomende enkelvoudige `datums`-lijst gelijk aan `datum` (zie issue #1817).
- Ontvangers met een komma of puntkomma in een gequote weergavenaam worden niet onbedoeld gesplitst; structuurfouten wijzen de volledige regel af met een algemene melding zonder invoergegevens (zie issue #1817).
- Beide Functions-workers gebruiken een eindig transportplafond naast de ongewijzigde applicatielimieten, zodat de HTTP-proxy een gecontroleerd 413-antwoord voor te grote uploads kan teruggeven en de bestaande CSV-uploadruimte behouden blijft (zie issue #1811).
- De resterende beheer- en planner-JSON-bodies zijn op beide databasetiers begrensd op 1 MiB; teambegeleiding behoudt de bestaande CSV-upload tot 5 MiB via een afgeleide JSON-envelope. Ongeldige JSON/UTF-8 geeft 400, overschrijding 413 vóór verwerking. Lokale databasepoorten luisteren alleen op loopback (zie issue #1811).
- De bestaande CSV-limiet van 5 MiB UTF-8 wordt nu ook op de gedecodeerde inhoud gecontroleerd vóór parsing, op beide databasetiers (zie issue #1811).
- Sync-statusmeldingen bewaren alleen het uitzonderingstype; providerfouttekst en URL blijven uit de beheerstatus (zie issue #1811).
- De negatieve tier-duplicatietest gebruikt een vaste synthetische grens en blijft daardoor betrouwbaar wanneer productierefactorings duplicatie verminderen (zie issue #1811).
- Graph-fouten bij het ophalen, labelen en als gelezen markeren van e-mail worden niet meer als lege inbox of succes afgehandeld; de bestaande aanroeper bepaalt de foutafhandeling (#1800).
- Berichten die na drie mislukte verwerkingspogingen worden opgegeven, krijgen nu best-effort het Outlook-label "Geen AI antwoord" voordat ze als gelezen worden gemarkeerd; een mislukte labelpoging verhindert het markeren als gelezen niet (#1800).
- **Wedstrijd aanmaken:** de tegenstander komt nu als uitteam in Sportlink Club. Voorheen ging het eigen team-ID ook als uitteam mee, waardoor Sportlink het eigen team als thuis- én uitteam toonde, de tegenstander verdween en het uitteam in Sportlink Club niet meer te wijzigen was. Het thuisteam gaat nu met Sportlinks eigen teamnaam mee, en een vrije thuisteamnaam werkt ook als Sportlink geen standaardteam teruggeeft. Bestaande, via de app aangemaakte oefenwedstrijden blijven fout: verwijderen en opnieuw aanmaken (#1871).
- Planneraanvragen op beide databasetiers slaan de aanvrager op uit de ingelogde principal; een clientwaarde wordt genegeerd en e-mailadressen worden niet als aanvrager opgeslagen; zie issue #1812.
- Een mislukte gelezen-markering van eigen of uitgesloten mail blijft per bericht begrensd; overige berichten blijven beschikbaar voor classificatie zonder het gefilterde bericht alsnog naar AI te sturen (#1800).
- De negatieve tier-duplicatietest gebruikt een geïsoleerde minimale fixture en controleert de exacte foutcode en groeimelding, zodat minder productieduplicatie de test niet laat slagen (#1800).
- Een onbeschikbare leermomentbron pauzeert e-mailverwerking vóór het voorfilter, classificatie en alle label-/gelezen-mutaties via de bestaande database-uitvalmelding; alleen een succesvol geladen lege set mag zonder voorbeelden classificeren (#1800).
- Ontbreekt `AiModelName`, dan wordt geen AI-client met een hardcoded terugval geregistreerd; e-mailverwerking stopt veilig vóór de databasefase en de handmatige e-mailtester geeft een gecontroleerde 503. Niet-AI-functies blijven beschikbaar (#1800).
- Goedgekeurde leermomenten worden al vóór de eerste e-mailclassificatie toegepast, zodat een correctie naar een herplanverzoek niet als buiten scope wordt afgesloten. Herhaalde niet-quota-classificatiefouten geven één privacyveilige, afzonderlijk gethrottlede melding; mislukte berichten blijven ongelezen en worden opnieuw geprobeerd (#1800).
- Settings restart decisions now have paired SQL Server and Postgres persistence regression tests for unchanged and changed schedules alongside another saved field (#1819).
- Begrens JSON-requestbody's voor voorkeurstijden, teamregels, veldtrainingen en veldperiodes op maximaal 1 MiB UTF-8-bytes; ongeldige UTF-8/JSON geeft 400 en te grote bodies 413 vóór verwerking (#1811).
- Begrens JSON-requestbody's voor de rol-featurematrix en uitgesloten e-mailadressen op maximaal 1 MiB UTF-8-bytes; ongeldige UTF-8/JSON geeft 400 en te grote bodies 413 vóór verwerking (#1811).
- De Postgres-instellingenloader laadt nu ook de vijf bestaande e-mailinstellingen voor de mailboxverwerking en wist ze bij herladen na `NULL`, gelijk aan het gedrag van de SQL Server-tier (#1798).
- Synchronization uses a database-wide lease while shared staging is in use. Concurrent manual requests receive `409`, timer runs skip explicitly, and queued jobs fail without a second attempt. Queue workers also claim each pending job atomically, so duplicate deliveries do not start duplicate sync work. SQL Server rolls configured club seasons forward before choosing a timer, manual or queued sync window; rollover failure aborts before provider calls and leaves the previous successful timestamp unchanged. Existing queued offsets remain intact, and merge errors still stop reconciliation and timestamp advancement (#1818). Current-season dates use the strict Dutch business clock; unavailable time-zone data stops the sync instead of reusing the conservative reconciliation date fallback.
- SQL Server now separates composite team business-key components with the PostgreSQL tier's existing separator, while preserving single-column formatting and already stored keys (#1818).
- De tier-onafhankelijke regels van de atomaire sync-job-claim en -afronding (afrondstatus, lezen van het claimresultaat, begrenzen van de foutmelding) staan nu eenmalig in `Planner.Shared/Sync/SyncJobTransitions.cs`; beide databasetiers houden alleen SQL-tekst en parameterbinding en het plafond voor tier-duplicatie is verlaagd naar 3891 (gedrag ongewijzigd, #1818).
- De instellingenopslag meldt alleen een herstart als de opgeslagen FetchSchedule-waarde echt verandert; SQL Server ondersteunt nu ook het opslaan en teruglezen van SportlinkDryRun (#1819)
- Een teambegeleiding-CSV met ongeldige UTF-8-bytes wordt vóór de import geweigerd in plaats van stilzwijgend met vervangtekens in de preview te verschijnen (#1819)
- Veldbeschikbaarheid kan niet meer naar een periodecombinatie worden bijgewerkt die al bestaat (#1819)
- E-maildashboardtellers gebruiken de echte laatste 24 uur en tellen alle passende berichten, ook als de detailweergave de limiet bereikt. Bij een oudere API zonder volledige tellingen toont het dashboard "Niet beschikbaar" in plaats van onjuiste nullen; werk de API bij vóór de Blazor-app (#1819)
- De email-log OpenAPI-parameters documenteren nu de drie parser-ondersteunde datumvormen; de SQL Server-beschikbaarheidstest ruimt ook op als het fixture-opzetten faalt (#1819, reviewronde 3)
- De zelfmergepoort verwijst wijzigingen aan workflows, hooks en de rootconfiguratie voor secretscans naar de eigenaar; CI-scripts en overige GitHub-bestanden volgen de gewone zelfmergevoorwaarden. PR-statusovergangen vereisen een repositorybranch en bewezen schrijfrechten, met een beperkte uitzondering voor de ingebouwde Dependabot-identiteit; beschermde releasestatussen blijven behouden. De duplicatieguard telt niet-genegeerde lokale Postgres-bronbestanden al vóór staging mee, met een geïsoleerde regressietest in Build (#1810).
- Het codekwaliteitsregister bewaakt dat de regressietest voor tierduplicatie aangesloten blijft op Build (#1810).
- Git-hooks blokkeren als hun verplichte lokale patroonconfiguratie ontbreekt, leeg is, alleen witruimte/commentaar bevat of ongeldig is; Build test beide echte hooks. Nieuwe branchpushes scannen iedere nog niet gepubliceerde commit; vóór commit worden de gestagede applicatieversies gecontroleerd (#1810).
- `Test-App.ps1` ondersteunt expliciete projectroot-, Postgres-container- en runtime-URL-overrides; offline feedback en bewust overgeslagen builds worden apart als `SKIPPED` geteld. Een databasequeryfout wordt niet meer als lege migratieledger of ontbrekende migraties gepresenteerd (#1810).
- Het publieke advisorrapport toont alleen aantallen per ernstklasse in ernstvolgorde, met vaste veilige vervolginstructies; synthetische tests bewaken dat advisorgegevens niet in issues of workflowsamenvattingen belanden (#1810).
- De Postgres-identifierguard werkt op Bash 3.2/BSD, controleert ook arraykolommen en blokkeert als migratie-invoer of scannertools ontbreken (#1810).
- Beveiligingspatroonscans verwerken bijzondere tracked paden, blokkeren bij scannerfouten en publiceren alleen aantallen per klasse. Basisrepository-pushes blokkeren ook bij ontbrekende privéconfiguratie; lokale en forkcontroles melden een expliciete overslag. CRLF-patroonregels worden correct verwerkt (#1810).
- Productiedeployment vereist de main-ref en geslaagde actieve-tiercontroles vóór publicatie; deployments worden geserialiseerd en Blazor wacht op de Function App-deploy (#1810).
- Sportlink-wedstrijdkoppelingen accepteren alleen een unieke match op de beschikbare dag- en wedstrijdnummergegevens; oude cachekoppelingen zonder deze controle worden genegeerd. Een wijzigingsverzoek krijgt geen lokale wedstrijddetails uit zo'n onbevestigde cachemapping (#1815)
- Een lokale automatische-loginlease die bezet is wordt als lokale tijdelijke blokkade teruggegeven, zonder de upstream-foutstatus te gebruiken. Bij een bevestigde mutatie waarvan de auditafronding faalt, meldt de API dat de wijziging al is verwerkt en dat de gebruiker niet opnieuw moet proberen; de veldplannercache wordt na een geslaagde live-mutatie geleegd (#1815)
- Het oefenwedstrijdformulier serialiseert een datum/tijd als lokale wandklokwaarde zonder machine-offset. De automatische periodieke herlogin start eerder zodat een uur-tickmarge blijft vóór de absolute sessiegrens; de bestaande dagelijkse limiet blijft gelijk (#1815)
- Het API-contract beschrijft de lokale Sportlink-leaseblokkade (409) en de veilige 500-melding bij een al verwerkte live-mutatie met mislukte auditafronding, inclusief het advies om die mutatie niet te herhalen (#1815)
- Veldplanning vindt bij vervroegen ook open ruimtes na de eerste wedstrijd; beschikbaarheidsvensters blijven binnen het gevraagde dagdeel en lopen niet terug bij overlappende bezettingen. De handmatige conflictcontrole gebruikt dezelfde Sportlink-bufferregel als de planner, de huidige HTML-weergave herkent volledige veldnamen, en vervallen plannerregels negeren afgelaste of verwijderde bronwedstrijden. Ontbreekt een betrouwbare duur voor een bestaande wedstrijd, dan blokkeert de planning expliciet in plaats van de bezetting stilzwijgend weg te laten. Late tijdsloten wikkelen niet over middernacht. SQL Server-runtime-regressietests bewaken de bronduur, terugvalduur, ontbrekende duur en veldkoppeling naast de Postgres-tests. De Postgres-plannerfixtures maken zelf alle drie de benodigde historietabellen aan, onafhankelijk van de testvolgorde. Concrete e-mailcaller-regressies op beide tiers bewaken dat een onbekende bezettingsduur de bestaande trace-/foutregistratie en retry behoudt zonder antwoord, verzendintentie of gelezen-markering. De SQL Server-CI-testaanroep bindt zowel de fixture als de concrete productiecaller aan dezelfde wegwerpdatabase; de caller-regressie controleert expliciet alle zeven weekdagen en de fixture gebruikt zondagcode 7 (#1814).
- Plannerbezetting op SQL Server sluit zacht-verwijderde wedstrijden en teamrijen uit, gelijk aan Postgres. De kolomdekking guard vergelijkt nu ook de Postgres-tegenhangers voor zonsondergang en herplanverzoeken (zie issue #1801).
- Beheerpagina's onderscheiden een mislukte API-lading van een geslaagde lege lijst. Verouderde laadantwoorden overschrijven niet langer de gekozen club voor e-mailtemplates en voetnoot, instellingen en uitgesloten adressen, velden, voorkeurstijden en de PDF-exportstatus op Planning en Veldoptimalisatie. Het verwijderen van uitgesloten e-mailadressen vraagt eerst inline om bevestiging; annuleren of een mislukte verwijdering laat de huidige lijst staan (#1802). Ook bij een vooraf geselecteerde gewone club wordt de interne laadstatus van de testwedstrijdenpagina afgerond, zonder testdata op te halen. De tabel met uitgesloten adressen is een apart weergavecomponent; bevestiging en opslag blijven bij de instellingenpagina.
- BlazorAdmin vangt fouten in gerouteerde pagina's af met een Nederlandse foutmelding en een herlaadactie in plaats van de standaard Engelstalige foutbanner (#1802).
- Team resolution now checks both own-team fields against source-owned fixture context; inconclusive or ambiguous evidence requires terminal manual review without automatic planning or sending (#1816). Whole-date uniqueness includes incomplete and duplicate native-visible source rows; cancellation follows each database's planner predicate, and equivalent time formats compare without losing seconds. API metadata matches application version 3.16.0.3. An additive Postgres expression index supports the native fixture/planner status predicate on both installed and newly created history tables.
- Deleting a Sync alias persistently rejects the association across canonicalization; other alias origins remain physically deletable (#1816).
- Query-free planner exits no longer initialize database configuration; fixture-repository creation and query failures both lead to manual review on both tiers (#1816).
- Teamherkenning respecteert expliciete JO/MO-prefixen in C# en beide SQL-tiers, herkent JM-suffixen en samengestelde meisjesaanduidingen, houdt categorie-normalisatie idempotent, bewaart afgewezen Sync-aliassen bij volgende synchronisaties en gebruikt één categorie-instelling voor beide handmatige planningspaden (#1816)
- Gedeelde API-endpoints lezen JSON-bodies begrensd op UTF-8-bytes, weigeren ongeldige UTF-8/JSON met een vaste 400 en te grote bodies met een vaste 413 vóór de actie. De bestaande Feedback- en planningsdeel-limieten blijven behouden, met een aanvullend byteplafond (zie issue #1811).
- De POST- en PUT-endpoints voor speeltijden verwerken alleen begrensde UTF-8-JSON-bodies (maximaal 1 MiB); ongeldige UTF-8/JSON geeft een vaste 400 en een te grote body een vaste 413, op beide databasetiers (zie issue #1811).
- De instelling `FetchSchedule` accepteert alleen een uitvoerbare zesvelden-CRON van maximaal 50 tekens. Lege waarden en schema's zonder volgend uitvoermoment geven een 400 zonder de ingevoerde waarde in de foutmelding; een weggelaten veld blijft ongewijzigd (zie issue #1811).
- Normale synchronisatie gebruikt alleen de vaste Sportlink-dataservice als bron; een afwijkende opgeslagen basis-URL stopt vóór uitgaand verkeer. De Sportlink-leesclients volgen geen redirects. Het real-time leespad van de SQL Server-planner volgt dezelfde regel (zie issue #1811).
- Sportlink Club-clientconstructie vereist nu expliciet een `isDryRun`-delegate en weigert `null`, zodat ontbrekende configuratie niet stilzwijgend live-mutaties activeert (#1804).
- Verouderde Sportlink-opmerkingen, documentatie (ook over het verwijder- en aanmaakpad) en OpenAPI-beschrijvingen over een actieve code-lock zijn bijgewerkt, ook de 200-respons van het wijzigingsverzoek; de documentatie noemt nu dat de audit bij een live aanmaak alleen de placeholder `NIEUW` vastlegt en niet het echte `PublicMatchId`. De DPO-vragen en veldcontracten blijven onbevestigd (#1804).

## [3.16.0.0] — 2026-11-10

### Added
- "Wedstrijd aanmaken", "Wijzigingsverzoeken", Planning en Veld optimalisatie (de laatste twee alleen met de Sportlink Web Extension aan) tonen bij het laden een rode melding als de Sportlink-koppeling van rol Wedstrijdzaken verbroken is (niet gekoppeld, automatisch inloggen geblokkeerd of sessie verlopen zonder herstelpad) en een gele als automatisch inloggen tijdelijk mislukte — in plaats van pas ná de bevestigstap de fout "koppeling is verlopen". Nieuw endpoint `GET /api/sportlink/koppeling-status` (beide tiers, Wedstrijdzaken-poort) leest alleen de opgeslagen automatische-loginstatus, doet geen Sportlink-aanroep en geeft nooit een tokenwaarde terug; de bepaling staat in `Planner.Shared` (`SportlinkKoppelingStatusCore`), het gedeelde Blazor-component is `SportlinkKoppelingMelding` (#1773)
- Beheer > E-mailtemplates: alle twaalf automatische antwoordteksten van de e-mailverwerker zijn te overschrijven, niet alleen de vijf bestaande. Nieuw zijn `wedstrijd_al_ingepland`, `team_onbekend`, `datum_onbekend`, `multi_datum`, `herplan_te_laat`, `verzet_zonder_datum` en `herplan_gewenste_datum`; zonder actief sjabloon blijft de ingebouwde tekst gelden. Elke sleutel kent eigen placeholders voor de gegevens van het antwoord (onder meer `{{wedstrijd}}`, `{{deadline_dagen}}`, `{{vrije_zaterdagen}}`, `{{overzicht}}`, `{{mogelijkheden}}`), en `{{coordinator}}` is nieuw voor alle sjablonen. Het formulier toont per sleutel wanneer het antwoord gekozen wordt, de beschikbare placeholders en een standaardtekst die gelijk is aan de ingebouwde tekst. Beide tiers; sleutels, uitleg en standaardteksten staan in één gedeelde catalogus (`AntwoordSjabloonCatalogus`) die ook in de beheerpagina wordt gecompileerd. Een eigen tekst voor "team onbekend" of "datum onbekend" laat de zekerheidspoort het antwoord nog steeds ter review houden. Een eigen sjabloon voor een antwoord dat een wedstrijd nodig heeft geldt alleen als de planner de wedstrijd vond; anders blijft de ingebouwde uitleg staan (#1780)

### Fixed
- Planning (beide tiers, Blazor): een terugval op de databasekopie is niet langer stil (#1774, WZ-ADR-013). `GET /api/planner/veldbezetting?status=true` (opt-in; zonder die parameter blijft het antwoord de kale array, zodat een reeds geopende of oudere client blijft werken) geeft `{ "sportlink": {...}, "wedstrijden": [...] }` terug met of, en zo niet waarom niet, de Sportlink-veldplanner is geraadpleegd (koppeling verlopen, time-out, extensie uit, accommodatie onbekend, …); de Planning-pagina en de HTML/PDF-deelweergave tonen die reden, en het log noemt dezelfde reden in plaats van "accommodatie niet gevonden" bij een mislukte locatielijst. Tokenbeheer: een mislukte periodieke herlogin zet de koppeling niet meer op "verlopen" zonder het opgeslagen refresh-token te proberen; de contract-check-noodmail benoemt een verlopen koppeling expliciet. Per aanroep logt de Planning hoeveel wedstrijden gekoppeld, niet in Sportlink of alleen in Sportlink zijn
- Teams die in Sportlink alleen als lokaal team bestaan (geen bondsteam), zijn na de sync standaard inactief, op beide databasetiers. Daardoor wint een lokaal team zonder competitiewedstrijden (bijv. lokaal `JO14-1` naast bond `O14-1JM`) niet meer van het bondsteam: een herplanverzoek vindt de wedstrijd weer en een alias naar het bondsteam werkt. Seniorenteams die onder dezelfde naam zowel bond als lokaal zijn, blijven actief. De eerstvolgende sync na de release past dit toe op bestaande teams (#1785)
- Een herplanantwoord aan de afzender bevat geen "Let op: …"-zin met een KNVB-verplaatsingsdeadline meer. Het AI-model wist niet in welke KNVB-categorie (A/B) het team speelt en noemde bijvoorbeeld bij een regionaal jeugdteam de deadline van de jeugddivisies. De notitie staat nu alleen in het reviewblok voor de coördinator, gemarkeerd als niet-gecontroleerde AI-inschatting. Teams hebben alvast een lege kolom `Categorie` (`A`/`B`) voor later gebruik: Postgres-migratie 044, idempotent in `Script.PostDeployment1.sql`; de SQL Server-CHECK is hoofdlettergevoelig (BIN2), dus alleen `A`/`B` (#1787)

### Security
- E-mailantwoorden: placeholders in een sjabloon worden in één ronde ingevuld. Een ingevoegde waarde, zoals de naam van de afzender, wordt niet meer opnieuw als placeholder gelezen. Geldt voor beide tiers, zowel voor eigen sjablonen als voor sjablonen in Beheer (#1793)

### Changed
- Het automatische antwoord op een te laat ingediend herplanverzoek eindigt niet meer met "Neem voor uitzonderingen rechtstreeks contact op met de coördinator." (het antwoord komt al uit de mailbox van de coördinator), maar met "De e-mail zal door de coördinator beoordeeld moeten worden." Geldt voor de ingebouwde tekst en de standaardtekst van sjabloon `herplan_te_laat`; een eigen sjabloon in Beheer blijft ongewijzigd (#1789)
- Een eigen e-mailsjabloon laat geen rij lege regels meer achter vóór de handtekening als de tekst eindigt op een lege placeholder (#1780)
- De sjabloonwaarde van `EMAIL_POLL_SCHEDULE` (e-mailscanner) is in beide `local.settings.template.json`-bestanden en in de documentatie `0 */10 * * * *` (elke 10 minuten, eigenaarsbesluit) in plaats van elk uur; `docs/MONITORING.md` heeft een schatting van het GB-s-verbruik per interval. De productie-instelling staat alleen in Azure en wordt door de eigenaar gezet (zie issue #1768)

## [3.15.0.0] — 2026-10-14

### Added
- Beheer > Instellingen: de seizoensstartmaand is per club instelbaar met een keuzelijst van twaalf maanden (standaard juli). De seizoenen staan per club in een nieuwe tabel (`public.clubseason` / `dbo.ClubSeason`, Postgres-migratie 043, idempotent in `Script.PostDeployment1.sql`); de oude clubneutrale tabel blijft voor de overgang ongewijzigd staan, zodat de vorige codeversie tijdens de deploy blijft werken (opruimen: zie issue #1747). Het seizoen wordt niet meer uit `MIN(seasonstartmonth)` over alle clubs afgeleid; het synchronisatievenster, de KNVB-seizoenskeuze, de planner en de bewaartermijn van persoonskolommen in de historietabellen (#1698) gebruiken het seizoenseinde van de eigen club. Een wijziging van de maand, de auditregel en het opnieuw opbouwen van de seizoenen van die club gebeuren in één transactie met een lock op de clubinstellingen. Bij een start in januari of februari wordt het seizoen van volgend jaar al vanaf 1 november resp. 1 december aangemaakt. Bestaande installaties behouden hun gedrag (standaard 7) (#1715)
- CI: fase 1 van de issue-router voor de automatische issue-beurt (zie issue #1721). `issue-router.yml` is een testroute met alleen `workflow_dispatch` (inputs `issue_number` en `dry_run`) en geen trigger op issue-events; hij roept `claude-issue-turn.yml` aan als herbruikbare workflow (`workflow_call`, secret expliciet, één lock over de hele beurt op de aanroep-job). Het productiepad (`issues: labeled`) blijft ongewijzigd. De poort weigert een aanroep buiten een `issues`-event zonder `dry_run`; met `dry_run` schrijft hij alleen in een aparte testledger, draait de agent met een vaste prompt zonder tools en rekent het eindlabel alleen uit. De rondeteller op ID's (`claude-issue-turn-ledger.js`: sleutel `run` + `run_attempt`, bewijs per poging, fail-closed, reset alleen via een eigenaarscomment) is als module met tests opgenomen en in fase 1 alleen in de testmodus actief. Nieuwe tests `issue-router.test.js` en `claude-issue-turn-ledger.test.js` draaien in `build.yml`; een guardtest bewaakt dat geen enkele workflow `checks: write` krijgt (behalve de bestaande allowlist). Proefcommando: `docs/DEVELOPER-SETUP.md` §9.5.

### Security
- Een transitieve NuGet-dependency van de SQL Server-client (`Microsoft.Data.SqlClient`) is via een directe, centraal beheerde pin (`Directory.Packages.props`) op de gefixte versie gezet in de projecten die de SQL Server-client gebruiken (`FunctionApp`, `MigrationTools/SqlServerToPostgresCopy`); de `Dependency Vulnerability Scan` en daarmee de Security Gate zijn weer groen, zonder ignore-regel (#1748).
- GitHub-installatietokenpatronen bijgewerkt voor opaque en stateless formaten, met synthetische regressiecontrole in de Security Gate; de leescontrole behandelt het token als opaque en de foutmelding onderscheidt een mislukte controle van een bevestigde secretbevinding (#1723).

### Fixed
- Infrastructuur: Easy Auth-parameters (tenant en client) zijn nu ook voor de Consumption-module verplicht en worden in de infrastructure-workflow uit bestaande secrets meegegeven; geen stille uitrol zonder platform-auth meer (#1731)
- CI: de overgangsstap in 'PostDeployment op verse database' draait zijn generieke deel (PostDeployment van de basis 2x, daarna van de PR 2x op dezelfde bestaande database) voor elke PR en blijft rood kunnen worden voor een volgende overgang; alleen de #1715-specifieke metingen (dbo.Season, ClubSeason per club) vervallen zodra de basis dbo.ClubSeason al bevat; zonder die voorwaarde faalde de stap op elke PR sinds #1743 op `develop` staat (zie issue #1751).
- Skill `autonoom`: de slotzin 'wacht op merge' telt alleen van `github-actions[bot]` (type Bot) met de exacte kop uit `claude-issue-turn-eindlabel.js`, reviewbewijs alleen van een vertrouwde auteur (OWNER/MEMBER/COLLABORATOR of `claude[bot]`), gelezen via REST omdat `gh --json comments` het `[bot]`-suffix en `user.type` weglaat (#1733)
- Foutmelding-deduplicatie (`GitHubIssueReporter`): in elke zoekslag, ook die zonder labelfilter, tellen alleen issues van een vertrouwde auteur (`author_association` OWNER, MEMBER of COLLABORATOR) mee, zodat onvertrouwde invoer niet bepaalt waar een productiemelding terechtkomt; het eigen PAT-account van de reporter valt daar altijd onder, een bot-/app-account bewust niet (#1732)
- Tier-pariteit: database-uitvalmonitor op de SQL Server-tier draait met een vaste cron in code (geen `%…%`-verwijzing die het indexeren kan blokkeren, app setting `DATABASE_STATUS_MONITOR_SCHEDULE` vervalt); de Postgres-tier krijgt `ITeamResolver` via DI zoals de SQL Server-tier (#1718)
- De automatische issue-beurt (`claude-issue-turn.yml`) voert nu een read-only review van een Codex-PR uit als Codex een geldige reviewaanvraag aan Claude Code plaatst, ook op een `source: codex`-issue. De review-agent heeft alleen leesrechten en geen shell (de diff staat vooraf als bestand klaar); de workflow controleert de oorspronkelijke aanvraag (identiteit, implementer, PR en SHA) tot en met de laatste labelcontrole opnieuw vóór hij de teruggave publiceert en het beurtlabel zet. Ook de implementatie-agent laadt geen instellingen meer uit de uitgecheckte branch. Voorheen weigerde de poort zo'n issue. Op een `source: owner`-issue zou de bot zelfs een tweede implementatie naast de Codex-PR zijn gestart; zonder geldige aanvraag gaat zo'n issue nu naar de eigenaar (#1727).
- Wedstrijd aanmaken: een team uit de dropdown (bondsnotatie, bijv. `[club] O14-2`) wordt nu gevonden in Sportlinks teamlijst (lokale notatie, bijv. `JO14-2`) in plaats van de fout "niet (eenduidig) gevonden" (#1737)
- Automatisch antwoord op een inkomend bericht: alle datumvelden uit het model (`datum`, `gewensteDatum`, `datums`) gaan op beide tiers door één strikte grens (`jjjj-MM-dd`, `Planner.Shared` `ModelDatum.Grens`) vóór trace, teamherkenning en verwerking; de beschikbaarheidscheck en het herplanpad lezen een datum alleen nog strikt (geen cultuurafhankelijke lezing). Ongeldige modeltekst komt niet meer letterlijk in het antwoord of in de beschikbaarheidsreden terecht (#1730)

### Changed
- De datumherkenning in de tekst van een inkomend bericht (expliciete datum in onderwerp of tekst, dagnaamcorrectie, "doordeweeks", citaat-/ondertekeningsstaart) staat nu één keer in Planner.Shared in plaats van per databasetier; gedrag ongewijzigd, de tests gelden daarmee ook voor de productietier (eerste slice, zie issue #1716).
- De teamherkenning (van ruwe teamnaam naar team: `TeamResolver`, `ITeamResolver`, de poort `ITeamCandidateRepository` en de bijbehorende typen) staat nu één keer in `Planner.Shared/TeamResolution/` in plaats van per databasetier; per tier blijven alleen de databasevraag (`TeamCandidateRepository`) en de DI-registratie. Gedrag ongewijzigd, de resolvertests gelden daarmee ook voor de productietier (tweede slice, zie issue #1716).
- De eigen-team- en tegenstanderbepaling van een inkomend bericht (welke van de twee genoemde teams in de eigen teamlijst staat, met wissel als het eigen team in het tegenstanderveld staat, en het eigen team uit een via de tegenstander gevonden wedstrijd) staat nu één keer in `Planner.Shared/TeamResolution/EigenTeamBepaling.cs` in plaats van per databasetier; per tier blijft alleen een omhulsel dat de uitkomst op de classificatie zet. Gedrag ongewijzigd, de tests gelden daarmee ook voor de productietier (vierde slice, zie issue #1716).
- De prompt- en parselogica van de e-mailclassificatie (`BerichtAiService`: systeemprompt met datumregel, datablok-markers tegen prompt-injectie, KNVB-regelcontext, parsen van de modelrespons, correctie-detectie) en het record `ClassificatieCorrectieVoorbeeld` staan nu één keer in `Planner.Shared/Email/` (`BerichtAiKern`) in plaats van per databasetier; per tier blijft een omhulsel dat de clubnaam en de lokale klok levert. Gedrag ongewijzigd, de testdekking draait nu ook voor de productietier en het mutatiebewijs is reproduceerbaar (`scripts/ci/mutatiebewijs-1716-slice7.tsv`); zie epic #1716
- De e-maildomeintypen `VerzoekType`, `NamensWie`, `BerichtClassificatie` en `EmailStatus` staan nu één keer in `Planner.Shared/Email/` in plaats van identiek per databasetier. Gedrag, opgeslagen JSON-vorm en statusnamen ongewijzigd; een nieuwe test bewaakt volgorde, getallen, namen en standaardwaarden. `InkomendBericht` blijft per tier omdat de nullability van `ConversationId` en `Body` verschilt (vijfde slice, zie issue #1716).
- De opbouw van de automatische antwoorden (`BerichtResponseGenerator`, de grootste bijdrager aan de duplicatie tussen de databasetiers) staat nu één keer in `Planner.Shared/Email/BerichtAntwoordGenerator*.cs`. De generator leest de plannergegevens, het bericht, een al opgehaald sjabloon en de clubinstellingen via poorten (`BerichtAntwoordPoorten.cs`) die de tier-DTO's zelf implementeren, zonder wijziging van hun JSON-vorm; per tier blijft een omhulsel dat de instellingenbron kiest (club-snapshot van de e-mailtester of de procesbrede cache) en de sjabloonopslag (`EmailTemplateService`). Gedrag en teksten ongewijzigd; de gevallen staan in `Planner.Shared.Tests` en gelden daarmee ook voor de productietier (zesde slice, zie issue #1758 en epic #1716).
- De beslislogica van de reply-afhandeling (review mode, onderdrukken van een antwoord, zekerheidspoort, verzendintentie vóór het versturen, classificatie van een verzendfout en vastleggen, plus `ReplyPolicy`) staat nu één keer in `Planner.Shared/Email/` (`EmailReplyAfhandeling`) in plaats van per databasetier. Opslag en Graph lopen via de poorten `IReplyPersistentie` en `IReplyGraph`; `EmailGraphService` blijft per tier de enige Graph-adapter en de begeleiding-BCC, de KNVB-kalenderbijlage en het uitlezen van de Graph-statuscode blijven per tier. Gedrag ongewijzigd; de gevallen staan nu in `Planner.Shared.Tests` en gelden daarmee ook voor de productietier, per tier blijft een omhulseltest (achtste slice, zie issue #1716).
- De fase-orkestratie van de e-mailverwerker (timer `ProcessIncomingEmails`: fase 1 met ophalen, voorfilter, uitsluitingslijst, AI-classificatie en buiten-scope-labels zonder database; fase 2 met database wekken, uitsluitingslijst herladen, teamvoorbereiding, classificatiefouten vastleggen en de verwerkingslus) en de noodmails (database onbereikbaar, OpenAI-quota) staan nu één keer in `Planner.Endpoints/Email/` (`EmailVerwerkerFasen`, `EmailNoodmailMelding`) in plaats van per databasetier. Per tier blijven de trigger, de DI-binding en een `EmailVerwerkerPoort` met de eigen databasetoegang, Graph-adapter (`EmailGraphService` blijft de enige per tier), AI-service en verwerking per bericht. Gedrag en noodmailteksten ongewijzigd; de orkestratietests gelden daarmee voor beide tiers, per tier blijft een omhulseltest (negende slice, zie issue #1716 en #1271).
- chore: het regelregister (`check-regelregister.sh`) leest nu ook guards die als stap in een workflow staan en onbewaakte regels met reden; nieuwe guards `check-versie-synchroon.sh` (csproj-versies, OpenAPI-versie YAML = JSON) en `check-api-md-sync.py` (operatieset openapi.json = `API.md`), zie issue #1717
- Het verwerkingsregister van de e-mailverwerking (`docs/EMAIL-VERWERKING.md` §5c, `SECURITY.md`, `docs/ARCHITECTUUR.md`) bevat nu de grondslag, de bewaartermijn bij de verwerker, de verwerkingslocatie en het doorgifte-instrument, volgens opgave van de eigenaar; de verwerkersovereenkomst staat als open punt (op 2026-10-13 geen overeenkomst vastgelegd), bewaartermijn en doorgifte-instrument zijn nog te verifiëren (#1725).
- docs(#1728): bij afronding of overdracht aan de eigenaar geeft een agent geen feitenlijst meer maar een beslissurvey: alleen echte besluiten, elk in gewone taal met drie tot vijf opties (voor en tegen) en een aanbeveling. `AGENTS.md` bevat de regel (Stap 5 rapporteert PR-URL en issue in één regel), `CONTRIBUTING.md` beschrijft in "Afronding aan de eigenaar" het formaat (lokaal self-contained HTML-bestand buiten de repository, light en dark mode, keuzelijst per besluit, gemarkeerde aanbeveling, kopieerknop voor een antwoordlijst als `1A, 2C`), en de skills `/autonoom`, `/sluitsessie` en `/release` plaatsen hun eindrapport (statustabellen, blokkades, niet-uitgevoerde controles en bij `/sluitsessie` het afsluitbanner) voortaan als comment op het issue of de PR van de sessie, bij `/release` op het release-issue; in de chat staat alleen één regel met de eindstatus, de link naar die comment en zo nodig het pad naar de survey. Om binnen het bytebudget te blijven zijn in `AGENTS.md` dubbele zinnen geschrapt (zie de PR); de toelichting op `turn-label-exclusief.yml` staat al in `CONTRIBUTING.md`

## [3.14.0.0] — 2026-10-13

### Added
- Het hoofdmenu is opnieuw ingedeeld in Dashboard, DEBUG (alleen voor beheerders), de hoofdschermen, WZ Instellingen en Admin, en toont per rol alleen de items waar "Rechten per rol" recht op geeft; "Instellingen" heet nu "App instellingen" (#1647).

### Changed
- De clubcode uit het verzoek wordt getoetst aan de bekende clubs (onbekend: de primaire club geldt; is de clublijst nog niet te laden, dan geldt een geldige waarde zoals voorheen) en het aantal en de lengte van de vragen en antwoorden in een feedbackmelding, het aantal voorgestelde aanvulvragen en de lengte van de verzoekbody worden begrensd, op beide databasetiers (#1677).
- Uitgaande integraties (synchronisatie via HTTP en queue, geocodering, thema-extractie, realtime veldbezetting) controleren op beide databasetiers `EgressGuard.ExternalIntegrationsAllowed()`; een nieuwe CI-guard bewaakt dat bestanden met uitgaand HTTP-verkeer die controle bevatten of met een reden zijn uitgezonderd, ook bij strings in interpolatiegaten, preprocessorregels en andere typen voor uitgaand verkeer (WebClient, sockets, HttpClient-methoden) (#1676).
- Het doorsturen van een teambegeleiding-vraag accepteert voor een andere rol dan admin alleen ontvangers die bij het gekozen team horen (begeleiders, coördinator of de aanvrager zelf) en kent een gebruikslimiet van 3 verzendingen per 10 minuten per gebruiker, waarbij alleen een daadwerkelijke verzending meetelt (een mislukte verzending geeft alleen haar eigen slot terug) en admin buiten de limiet valt, op beide databasetiers; de limiet geldt per instantie van de Function App (#1671).
- Zoekpatronen voor tegenstander en accommodatie, de beveiligingsheaders van de beheer-app, de afhandeling van een niet beschikbaar toegangstoken in de beheer-app en de e-maillog-respons (gemaskeerde ontvangers, geen onderwerp) zijn aangescherpt, op beide databasetiers (#1678).
- De frontend auth-gate herkent de authenticatieroutes op het URL-pad en rendert op die route alleen de authenticatiepagina (#1672).
- De thema-extractie is aangescherpt: host-controle per redirect, begrensde antwoordomvang en looptijd, tekst gelezen in de encoding van de website (BOM, anders charset uit de header), relatieve favicon- en logoverwijzingen opgelost tegen de pagina na redirects, een eigen melding voor een te groot antwoord, en validatie van favicon-/logo-URL's bij het opslaan (absoluut https, maximaal 300 tekens; getrimd, een http-adres wordt als https opgeslagen; een ongeldige waarde krijgt een melding hoe het veld te herstellen is); de API-documentatie van `PUT /api/beheer/theme` beschrijft deze regels (#1675).
- Veld optimalisatie rekent voor wedstrijden die al in Sportlink staan met dezelfde blokduur als de Planning (Sportlinks speelduur) en zonder app-buffer (club of team) rondom die wedstrijd; speeltijdentabel en buffer gelden alleen nog voor wedstrijden waar Sportlink geen duur voor kent, op beide databasetiers; een wedstrijd met Sportlink-duur wordt ook ingepland als de leeftijdscategorie geen speeltijdenrij heeft (zie issue #1559).
- De afhandeling rond de verwerkingsrij van een inkomende e-mail (idempotentiebesluit, opgeven na te veel pogingen, beoordeling na een onbekende verzenduitkomst, vastleggen van classificatie- en verwerkingsfouten, buiten-scope-afhandeling) en de foutcategorisering staan nu één keer in Planner.Shared in plaats van per databasetier; gedrag ongewijzigd, met eigen unit-tests (#1650).
- De instellingen worden per paginaopening één keer opgehaald in plaats van twee keer, via een gedeelde per-club cache voor het menu en de pagina's (#1599).
- ci(#1641): `Build (PR)` en Security Scan draaien ook op PR's tegen een featurebranch (na een base-retarget: workflow dispatchen); de zelfmerge-regel en de automatische issue-beurt eisen dat beide check-runs op de head-SHA aanwezig zijn (een PR met merge-conflict krijgt geen pull_request-run)
- docs(#1690): de zelfmerge-regel is verruimd: na een agentreview zonder bevindingen op de huidige head, met alle checks groen en zonder openstaand eigenaarspunt merget de implementer zelf naar `develop`, ook bij auth, workflows, CI-guards en `source: owner`; merges naar `main`, Azure-resources/kosten, databaseschema en werkinstructies/skills blijven eigenaarswerk. De fase `eigenaarsbesluit` is alleen nog voor een echt openstaand besluit, en bij de CI-bot als implementer merget de eerstvolgende interactieve sessie
- ci(#1692): de automatische issue-beurt zet zijn eindlabel (`turn: codex`/`turn: owner`) alleen nog als het issue sinds de start niet is veranderd (open, geen `status: awaiting-release`, turn-label nog `turn: claude-code`, geen gekoppelde PR gemerged of gesloten) en start niet als een gekoppelde PR al gemerged is; CONTRIBUTING.md legt vast wie `turn: claude-code` zet en dat een schone Codex-review de beurt aan de implementer geeft
- ci(#1702): wacht een PR van de automatische issue-beurt na een schone review alleen nog op de merge, dan geeft de bot de beurt niet meer aan de eigenaar: hij sluit af met `Volgende beurt: merge door implementer`, de job `eindlabel` haalt `turn: claude-code` weg zonder een nieuw `turn:`-label te zetten en meldt in een comment dat de eerstvolgende interactieve sessie na de zelfmerge-controles merget. Raakt de PR `main`, werkinstructies/skills, het databaseschema of Azure-infrastructuur, dan blijft het `turn: owner`. De skills `/autonoom`, `/sluitsessie` en `/startdebug` noemen de zelfmerge-regel in plaats van een aparte eigenaarsautorisatie per merge. De beurtkeuze in de prompt heeft een vaste volgorde: ook na een tweede reviewronde wacht een schone review op de merge; alleen zonder schone review gaat de beurt na ronde twee naar de eigenaar
- Vrije modelvelden in antwoordmails (KNVB-notitie, aanvangstijd, team en tegenstander) en in reply-leermomenten worden begrensd en gevalideerd voordat ze worden gebruikt; gangbare clubnamen (apostrof vooraan, haakjes, komma, puntafkortingen) blijven geldig, een niet-bevestigd of ongeldig team of tegenstander krijgt ook in sjablonen een generieke omschrijving en een vervallen veld laat een logregel zonder inhoud achter (#1673).
- Berichten van automatische afzenders (Auto-Submitted, Precedence bulk/junk/auto_reply) worden niet automatisch beantwoord maar krijgen het label "Geen AI antwoord" voor de coördinator; berichten via een mailinglijst blijven normaal verwerkt. Uitgaande mail vraagt alleen om geen afwezigheidsmeldingen of autoreplies (onbestelbaarheidsberichten blijven zichtbaar), het aantal automatische antwoorden per conversatie is begrensd (met een index op de conversatie op beide databasetiers) en de berichttekst wordt voor de AI-aanroep begrensd, met een logregel bij inkorten (#1674).
- ci(#1669): een merge naar `develop` verwijdert het `turn:`-label van het issue naast het zetten van `status: awaiting-release`; AGENTS.md en CONTRIBUTING.md leggen vast dat die status nooit onder `in-progress`, `waiting-owner` of een `turn:`-label blijft staan
- ci: een issue houdt hoogstens één `turn:`-label (nieuwe workflow `turn-label-exclusief.yml`: het laatst gezette label blijft, de andere worden verwijderd), en de poort van de automatische issue-beurt start geen agent maar geeft de beurt aan de eigenaar als de laatste reviewteruggave naar een besloten reviewnotitie verwijst (#1686)
- docs(#1699): verwerkingsregister (AVG art. 30) en doorgiftetabel voor de e-mailpijplijn met de AI-provider in `docs/EMAIL-VERWERKING.md` §5 (velden per aanroep, bewerking vóór verzending, verwerker, en de door de eigenaar in te vullen grondslag, verwerkersovereenkomst, bewaartermijn bij de verwerker en doorgifte-instrument), samengevat in `SECURITY.md`; `WZ-AI-05` en het bijbehorende risicopunt in `docs/ARCHITECTUUR.md` verwijzen ernaar
- chore(#1688): het ontwikkelscript `scripts/dev/Restore-ProductionDump.ps1` noemt in toelichting, waarschuwing en vervolgstappen geen clubafkorting meer maar spreekt neutraal over "je club" (multi-club-regel).
- chore(#1703): testdata-teamnamen, testvariabelen en commentaar (Postgres-integratietests, planner-view-generator, teamnaam-normalisatie, Gantt-stijlblad, SQL Server-post-deploymentscript en de databasetier-documentatie) gebruiken geen clubafkorting meer maar de neutrale placeholder `TESTCLUB`/`testclub` of een neutrale omschrijving; geen gedragswijziging (multi-club-regel).

### Fixed
- De dagelijkse synchronisatie faalde als Sportlink een team twee keer met dezelfde sleutel (teamcode, lokale teamcode, poulecode) leverde: op de Postgres-tier brak de upsert naar `his.teams` af met SQLSTATE 21000 en bleven ook wedstrijden en wedstrijddetails die run ongewijzigd, op de SQL Server-tier bleef `his.teams` stil ongewijzigd. Dubbele vermeldingen worden nu vóór staging samengevoegd (de laatste vermelding wint) en als aantal gelogd, op beide databasetiers (#1712).
- Een automatisch gemelde fout krijgt als GitHub-issue precies de labels `type: bug`, `priority: medium` en het nieuwe herkomstlabel `via: auto-exception` (niet meer het dubbele `bug`, geen status en geen beurtlabel) en direct een vaste opdrachtcomment (implementer Claude Code, reviewer Codex); een herhaling van dezelfde fout wordt teruggevonden bij nieuwe meldingen, bij oude meldingen met het label `bug` en bij recente meldingen met gewijzigde labels, op beide databasetiers (#1711).
- De regressietest voor de verlopen clublijst hing af van een eerste lading binnen 50 ms en faalde daardoor af en toe op een belaste CI-runner; de test wacht nu niet meer op timing, bewijst ook dat een bekende waarde bij een verlopen lijst het oude antwoord krijgt zonder op de verversing te wachten, en de begrensde wacht voor een onbekende waarde tijdens een hangende verversing heeft een eigen test; productiecode ongewijzigd (#1696).
- De toetsing van de clubcode uit het verzoek herlaadt de clublijst begrensd bij een onbekende waarde (hoogstens eens per 10 seconden), zodat een pas toegevoegde club direct herkend wordt; bij varianten in hoofdletters gaat een exacte match voor en is de keuze verder vast; structureel falen van het laden van de lijst geeft een geaggregeerde logregel zonder waarden, op beide databasetiers (#1689).
- De poort van de automatische issue-beurt start geen verouderde of wachtende run meer: het issue moet op dat moment open zijn en precies één beurtlabel hebben, `turn: claude-code`; anders stopt de run zonder labelwijziging (#1664)
- De poort van de automatische issue-beurt stopt bij meerdere gekoppelde open PR's in plaats van er op API-volgorde één te kiezen, en meldt een eigenaarsbesluit (#1665)
- De context voor de automatische issue-beurt wordt in UTF-8-bytes begrensd (96 KiB, inclusief issuetekst, kopregels en separators) en kapt zichtbaar af, met behoud van de nieuwste reviewcomments (#1666)
- fix(#1597): widgetissues krijgen het canonieke label `via: feedback-widget` (voorheen `via-feedback-widget`), zodat ze aansluiten bij de labelset in `.github/labels.json`.

### Security
- De persoonsgegevens in de Sportlink-historietabellen (officials, rijders, vrije opmerkingen, contacttelefoon en -e-mail) worden na het einde van het seizoen waarin de wedstrijd valt dagelijks leeggemaakt, op beide databasetiers, als extra stap in de bestaande dagelijkse AVG-opschoontaak; het seizoenseinde komt uit de seizoensconfiguratie en de wedstrijd zelf blijft staan. De historie- en stagingtabellen op de Postgres-tier krijgen Row-Level Security vanuit de code en de RLS-guard bewaakt ze, met een negatieve controle in CI. Welke wedstrijddatum als datum telt (strikt jjjj-mm-dd, bestaande kalenderdatum) beslist één gedeelde regel voor beide tiers; een waarde in een andere vorm blijft staan (#1698).
- Het ophalen van contactgegevens op Teambegeleiding wordt vastgelegd in een inzagelog (wie, wanneer, welk team en hoeveel begeleiders; nooit de gegevens van de begeleiders zelf), op beide databasetiers; zonder geslaagde inzageregel gaan er geen gegevens terug, en de regels worden na 12 maanden automatisch verwijderd door de bestaande maandelijkse opschoning. Nieuw beheerdersdocument "Verzoek van betrokkene" met per tabel de zoeksleutel en de stappen voor inzage en wissing; de documentatie over hoe vaak de teambegeleiding wordt geïmporteerd, wat een doorgestuurde teambegeleiding-vraag achterlaat en welke gegevens het endpoint teruggeeft is gelijkgetrokken (#1701).
- De lokale autorisatiebypass is een expliciete keuze: alleen met `LOCAL_AUTH_BYPASS=true` en nooit als de app in Azure draait. Zonder die schakelaar geldt de rolcontrole overal, ook buiten Azure; voorheen viel elke rolcontrole open zodra de platformvariabele van Azure ontbrak. De lokale schakelaar opent uitgaand verkeer nooit, ook niet in Azure. De beslisregel staat één keer in Planner.Shared voor beide databasetiers; de host meldt bij het opstarten zonder waarden of de bypass actief of geweigerd is. `Start-Debug.ps1`, de selftest-functiehost en de `local.settings`-sjablonen zetten de schakelaar expliciet. De Flex-infrastructuur weigert een lege tenant- of client-ID, zodat Easy Auth niet stilletjes ontbreekt, en `Verify-AzureAuthSetup.ps1` controleert als laag 0 dat platform-auth aan staat (#1700).

## [3.13.2.0] — 2026-10-11

### Changed
- Alle 19 maintainability-overtredingen (CA1502/CA1506) uit de nulmeting van #1300 zijn verholpen; de drie Roslyn-regels staan nu op fout in plaats van waarschuwing, zodat nieuwe gevallen de build breken (#1651, epic #1632).
- De Admin-API-client in de beheer-app is opgesplitst in domeinclients rond één gedeelde transportkern; endpointpaden en gedrag zijn ongewijzigd (#1630).
- De Sportlink-client is opgesplitst in een token-/transportkern en domeinklassen voor programma, wedstrijddetails en mutaties; gedrag en de enige route naar Sportlink zijn ongewijzigd (#1631).
- De e-mailverwerker is op beide databasetiers opgesplitst in een lichte fase (ophalen, filteren, classificeren) en een zware fase (database en verwerking), en de verwerking per bericht in leermoment-, buiten-scope- en antwoordstappen (#1629).
- De verwerking van beschikbaarheids-, herplan- en teamcontactverzoeken in de e-mailpipeline is per verzoektype opgesplitst op beide databasetiers, met karakterisatietests (#1628).
- Het opbouwen van sjabloon-antwoorden op binnenkomende e-mail staat nu één keer in Planner.Shared in plaats van per databasetier, opgesplitst per verzoektype, met karakterisatietests per tak (#1627).
- Sportlink-client: formulierverwerking van de automatische login en de opbouw van wedstrijddetails opgesplitst in kleine stappen; de twee schrijfpaden blijven gescheiden, met golden-tests (#1626).
- Parameterbinding voor Sportlink-wedstrijddetails op de SQL Server-tier opgesplitst naar het Postgres-patroon, met karakterisatietest (#1624).
- Planningsbuffers, categorietabel-HTML en SSRF-adrescontrole opgesplitst in kleine benoemde stappen, met karakterisatietests (#1625).
- **Werkinstructies: zelfmerge na schone agentreview**: na een agentreview zonder bevindingen op een agent-aangemaakt issue merget de implementer zelf naar `develop`; release en deploy blijven eigenaarswerk (#1637).
- **Kostentabellen en Flex-bewaking in de documentatie actueel**: de tabel met gratis tiers in `ARCHITECTUUR.md` §8.6 beschrijft nu het Flex Consumption-plan waarop de Function App sinds 3 oktober draait (on-demand-instanties: 250.000 executies en 100.000 GB-s per maand; always-ready-instanties hebben zelf geen tegoed en staan daarom uit) in plaats van het oude Consumption-plan, met per rij van beide tabellen de bron en de datum van de prijscheck via Microsoft Learn (GitHub Actions via de GitHub-documentatie); alleen de regel "Premium/Standard-tier" blijft een beleidsregel zonder eigen prijsrij. De rij voor het gratis aanbod van Azure SQL Database is gecorrigeerd: dat aanbod geldt voor de levensduur van de subscription en vraagt geen verlenging. `MONITORING.md` noemt de drie Flex-billingmetrics met omrekening en drempels voor de maandelijkse controle (gemeten in perioden van hoogstens 30 dagen, omdat één Metrics-chart niet meer toont), en legt het besluit vast dat het gratis Cost Management-budget de kostenbewaking is, zonder betaalde metric alert. De nazorg van de Flex-migratie (maandmeting en het opruimen van de oude app na 3 januari 2027) is daarmee geen open issue meer maar een agendapunt van de eigenaar; zie de issues #1075 en #1076 en epic #1063 (#1598).
- **`DEVELOPER-SETUP.md` beschrijft de automatische issue-beurt**: nieuwe subsectie 9.5 legt uit wat het label `turn: claude-code` doet, welke voorwaarden de poort stelt, dat de eigenaar het secret `CLAUDE_CODE_OAUTH_TOKEN` zelf aanmaakt en dat Codex lokaal blijft reviewen (zie issue #1620).

### Fixed
- Tijdschema's worden op de instellingenpagina en in de API door één gedeelde vertaler leesbaar gemaakt; weekdag-, interval- en maandpatronen werken nu overal (#1623).
- **De automatische issue-beurt herkent zijn eigen PR weer bij het verwerken van reviewcommentaar**: een PR die de CI-run zelf opent, staat op naam van de Claude GitHub App. Die herkende de poort niet als bevoegd, waardoor een verwerkingsronde een tweede PR zou beginnen in plaats van de bestaande bij te werken (#1633).

### Security
- Aanscherping van de adresbereikcontrole in `SsrfProtection.IsPublicIpAddress` (IPv6-tak en één Azure-specifiek IPv4-adres), met uitgebreide grenswaardetests (#1622).

## [3.13.1.0] — 2026-10-11

### Added
- **Claude Code pakt een issue automatisch op zodra het label `turn: claude-code` erop komt**: een nieuwe workflow start in GitHub Actions een run die het issue uitwerkt op een eigen branch `feature/#<nr>-...` vanaf `develop` en een draft-PR opent. Daarna vraagt de run review aan bij Codex. Komen er reviewbevindingen terug, dan verwerkt een volgende run die op dezelfde branch. De run loopt op het Claude-abonnement van de eigenaar, niet op API-facturering. Hij merget en deployt nooit en laat de PR altijd in draft. Een vaste poort laat de run alleen starten bij issues met `source: claude-code` of `source: owner` en zonder `discipline: architect`, en geeft na drie runs op hetzelfde issue de beurt aan de eigenaar. Codex wordt niet zo geautomatiseerd: de CI-voorwaarden van OpenAI staan een abonnementslogin op een publieke repository niet toe (#1601).

### Security
- **De automatische issue-beurt werkt alleen met invoer uit vertrouwde bronnen**: de poort koppelt een beurt alleen aan een PR uit deze repository, van een bevoegde auteur en op de eigen branch `feature/#<nr>-`. De agent krijgt alleen tekst van schrijvers met schrijfrechten; hij haalt zelf geen issue- of PR-commentaar meer op. Zijn shellrechten zijn per opdracht beperkt (geen `gh api` of `gh pr merge`) en pushen naar `main` of `develop` is uitdrukkelijk verboden. Ook geteld: de rondelimiet kijkt nu naar de exacte run-titel, zodat runs voor een ander label of een ander issue niet meetellen. Verholpen voordat de workflow op `main` actief werd (#1612).
- **Geen automatische issue-beurt voor een issue van iemand zonder schrijfrechten**: ook als zo'n issue het juiste `source:`-label heeft, start de run niet en gaat de beurt naar de eigenaar. Titel en tekst blijven namelijk van de auteur, die ze ook na het labelen nog kan wijzigen (#1615).

### Fixed
- **"Geen AI antwoord" bij een veldaanvraag die gewoon kan**: vraagt iemand of er een veld vrij is en kan de wedstrijd op de gevraagde datum worden ingepland, dan stuurt het systeem bewust geen antwoord en plant de coördinator zelf. Met de reviewmodus aan kreeg zo'n mail toch het label *Geen AI antwoord* en de status *Review*. Dat leek op een storing terwijl de AI het verzoek goed had begrepen, en het gaf een leeg item in de teller *Wacht op beoordeling*. Zo'n mail krijgt nu ook met de reviewmodus aan het label *Handmatige planning* en de status *Handmatige planning (geen antwoord)*, net als zonder reviewmodus. De e-mailtester zegt in dat geval voortaan hetzelfde, in plaats van "Gaat naar Review". Een antwoord dat de zekerheidspoort tegenhoudt houdt *Geen AI antwoord*. Geldt voor beide databasetiers (#1608).

### Changed
- **Een release vraagt geen review van de andere agent meer**: de release (versiebump, CHANGELOG, release-PR) gaat in één keer door de skill `/release`, zonder reviewronde tussen Codex en Claude Code. De securitypoort, CI en Security Gate blijven gelden en merge en tag blijven afhankelijk van het startcommando van de eigenaar. Voor ontwikkelwerk blijft de wederzijdse review ongewijzigd (#1604).

## [3.13.0.0] — 2026-10-09

### Added
- **E-mail met een dagdeel in het verzoek**: vraagt een afzender om een dagdeel ("zaterdagochtend", "'s middags", "in de avond"), dan zoekt het systeem alleen binnen dat dagdeel naar vrije vensters in plaats van over de hele dag: ochtend 08:30 - 12:00, middag 12:00 - 17:00, avond 17:00 - 22:00. Het antwoord vermeldt welk dagdeel en welk tijdvenster is gecontroleerd en dat andere dagdelen niet zijn meegenomen; is er in dat dagdeel niets vrij, dan staat dat expliciet in het antwoord, zonder alternatieven uit andere dagdelen. Een voorgesteld slot valt altijd volledig binnen dat dagdeel; noemt de afzender ook een exacte tijd buiten het dagdeel, dan wint die tijd en wordt de hele dag gecontroleerd (zonder dagdeelmelding). Ook aangepaste e-mailsjablonen vermelden het gecontroleerde dagdeel. Werkt op beide databasetiers, ook bij meerdere datums en bij een herplanverzoek met gewenste datum. Nieuw veld `gecontroleerdDagdeel` bij `POST /api/planner/check-availability`, en een nieuwe plaatshouder `{{dagdeel}}` voor e-mailsjablonen (#1587).
- **Teamaliassen sorteren op "Keer gebruikt" en "Aangemaakt"**: klik op de kolomkop om oplopend te sorteren, nogmaals voor aflopend. Een pijltje toont de actieve richting en de koppen zijn met het toetsenbord bedienbaar; de pagina herlaadt niet (#1549).

### Changed
- **Beheerpagina's laden sneller en met minder dubbel verkeer**: bij het openen van een pagina haalde de Admin GUI dezelfde gegevens tot drie keer achter elkaar op, omdat een naamsynchronisatie of het bijwerken van de menuvlag voor de Sportlink-extensie ook als clubwissel werd gezien. Pagina's herladen nu alleen nog bij een echte clubwissel, het menu toont de extensie-items nog steeds direct na opslaan, en de pagina Sportlink-extensie haalt zijn onafhankelijke gegevens tegelijk op in plaats van na elkaar (#1578). Een gecachete gedeelde instellingen-aanroep is bewust niet meegenomen; zie het vervolgpunt op issue #1578.
- **Agentinstructies passen nu in het leesbudget van Codex**: `AGENTS.md` is teruggebracht van 124 KB naar 27 KB en `FunctionApp/AGENTS.md` van 16 KB naar 2 KB, zodat Codex nu álle harde regels leest in plaats van de eerste 32 KB (daardoor ontbraken de veiligheidsregels, de publicatieregel en de architectuurregels). Alle harde regels staan nog compact in `AGENTS.md`; toelichting en uitvoeringsdetail staan in de bestaande documentatie, met per taak een leesmoment, en `FunctionApp/AGENTS.md` verwijst voor Claude Code naar de root omdat die een importverwijzing buiten de werkmap alleen laadt na gebruikersgoedkeuring. CI faalt voortaan als de instructies boven 27 KiB (root), 4 KiB (submap) of 30 KiB (keten) uitkomen en de Codex-config accepteert nu ook de `granular`-vorm van `approval_policy` (#1580).
- **Agentinstructies bewaakt op omvang en bekende extra laadpaden**: CI weigert nu de bekende paden waarlangs instructies een agent kunnen bereiken buiten `AGENTS.md` om — Claude-commands, -agents en -output-styles, geneste skills, `AGENTS.override.md`, instructiebestanden onder de Claude-metadatamap, Codex-hooks, instellingen die plugins, hooks of de keuze van instructiebronnen wijzigen (een toelatingslijst voor `.claude/settings.json` en voor `.codex/config.toml`, die als echte TOML-structuur wordt gelezen), een met `git add -f` toegevoegde `CLAUDE.local.md`, `.mcp.json` of `settings.local.json` in elke vorm (ook als symlink), symlinks op instructiepaden en instructiebestanden in mappen als `bin` of `node_modules` — en laat de bouw falen wanneer `AGENTS.md` verder groeit. Een kapotte Git-verwijzing is voortaan een fout. Dit is geen garantie tegen onbekende kanalen.
- **Documentatie**: toelichting, voorbeelden en uitvoeringsdetail die alleen in het instructiebestand `AGENTS.md` stonden, staan nu ook in de gezaghebbende documenten: de kostentabellen en deployment-checklist (`ARCHITECTUUR.md` §8.6), de hotfix-backportprocedure en de checklist voor de live rendercheck (`VERSIONING.md`), de shell- en PowerShell-portabiliteitsregels (`VERIFICATIE-SCRIPTS.md`, `DEVELOPER-SETUP.md`) en de updatechecklist per document (`DOCUMENTATIEPLAN.md`). Nieuw is `SPORTLINK-DATASERVICE.md` met de veldreferentie van de Sportlink-dataservice, en de procedure voor een hotfix in de beheerdershandleiding is gelijkgetrokken met de geldende regel.

## [3.12.0.0] — 2026-10-07

### Added
- **E-maillog als eigen menu-item**: beheerders vinden de verwerkte e-mails met hun beslissingstrace nu onder **E-maillog** in de zijbalk (`/email-log`), met een filter op status (bijvoorbeeld *Review*) en periode (laatste 24 uur, 7 dagen, 30 dagen of alles). Per regel klapt de knop *Trace* uit waarom het systeem zo koos. Voorheen zat dit alleen achter de knop *Toon berichten en traces* op Instellingen, die blijft bestaan (#1583).
- **Planning**: de Planning is volledig gebaseerd op de veldplanner van Sportlink. Elke wedstrijd die Sportlink op uw park toont staat er ook, dus ook wedstrijden van een andere club en tijdvakken die eerder ontbraken (bijvoorbeeld 20:30 op een 35+-avond). Een wedstrijd uit onze eigen gegevens die Sportlink niet kent blijft staan met het label *Niet in Sportlink* en een melding boven de tabel; wat alleen in Sportlink staat krijgt *Alleen in Sportlink*. Sportlink is hiermee vastgelegd als bron van waarheid voor wedstrijden, tijden, speelduur en velden (WZ-ADR-013). Nieuwe velden `tegenstander`, `nietInSportlink` en `bron` bij `GET /api/planner/veldbezetting` op beide databasetiers (#1582).
- **Planning**: veld, aanvangstijd en blokduur komen nu rechtstreeks uit de veldplanner van Sportlink Club, in plaats van berekend te worden (#1563). Een blok is precies zo lang als Sportlink hem tekent: speelduur plus pauze, met een eventueel in- of uitloopdeel. Daardoor kloppen ook 35+ (pauze van tien minuten) en wedstrijden waarvan Sportlink het veld of de tijd verschoof. Is Sportlink niet bereikbaar, staat de extensie uit of kent Sportlink een wedstrijd niet, dan toont de Planning zoals voorheen de eigen berekening. Wedstrijden tussen andere clubs die wel in Sportlinks veldplanner staan maar niet in onze database, worden nog niet getoond.
- **Leren vanuit de trace**: beheerders kunnen het systeem nu zelf bijsturen, zonder code of SQL. In de trace van de e-mailtester staat bij een niet-herkend team de knop *Koppel '…' aan team…* (maakt direct een goedgekeurde alias aan); in de e-maillog-trace staat de ruwe tekst bewust niet en verwijst een knop naar de wachtrij onbekende teamteksten en bij de classificatie *Verzoektype corrigeren…* (legt een leermoment vast). Op Teamaliassen staat een knop *Alias toevoegen* en toont de lijst nu wie een alias aanmaakte of beoordeelde en wanneer; hoort een schrijfwijze al bij een ander team, dan weigert het systeem dat tenzij u bewust herkoppelt. Nieuwe endpoints `POST /api/beheer/teamaliassen`, `POST /api/beheer/leermomenten` en `GET /api/beheer/teams/keuzelijst`, op beide databasetiers (#1568).
- **Onbekende teamteksten**: teamteksten uit binnengekomen e-mail die niet aan een team gekoppeld konden worden, komen — als ze eruitzien als een teamnaam, niet als een zin of naam — in een wachtrij op het scherm Teamaliassen, met per regel *Koppel aan team*, *Negeren* en *Heropenen*. Een alias voor dezelfde tekst handelt de regel automatisch af; regels die 90 dagen niet meer zijn gezien verdwijnen vanzelf. Nieuwe endpoints `GET /api/beheer/onbekende-teamteksten` en `PUT /api/beheer/onbekende-teamteksten/{id}/status` (#1568).
- **Leermomenten van een beheerder**: een leermoment dat u zelf toevoegt is direct gevalideerd, krijgt de herkomst *Beheerder* (met uw naam en het moment) en wordt, anders dan leermomenten uit replies, nooit automatisch geanonimiseerd of verwijderd; een beheerder kan hem wel zelf verwijderen (knop *Verwijderen* met bevestiging). Voorbeelden van een beheerder gaan voor op die uit replies wanneer de AI ze meekrijgt (#1568).
- **E-mailtester**: de knop *Opnieuw beoordelen* draait dezelfde invoer nogmaals en toont een vergelijking vóór ↔ na (verzoektype, herkend team, zekerheid, sjabloon, aantal leermomenten), zodat u meteen ziet of een alias of leermoment werkt (#1568).
- **E-maillog met beslissingstrace**: van elk verwerkt bericht wordt nu permanent vastgelegd waarom het antwoord zo uitviel (herkend team, tegenstander, datum, gekozen sjabloon en hoe zeker elke stap was), ook bij berichten die buiten scope vielen of waar de verwerking ná het aanmaken van de trace mislukte (een fout daarvoor, zoals een mislukte classificatie, levert geen trace op). Op Instellingen staat bij de kaart "Email verwerking" de knop *Toon berichten en traces*, met per regel een knop *Trace*. De bewaarde trace bevat nooit de tekst van de mail, de afzender, het onderwerp of de teamtekst die de AI uit de mail haalde (alleen een allowlist van vaste codes, tellingen, datums en herkende teamnamen, plus een vormkenmerk van wat niet herkend werd), en blijft bestaan nadat het bericht zelf na 90 dagen is opgeruimd. Beide databasetiers; nieuw endpoint `GET /api/beheer/email-log/{id}/trace` (#1568).
- **E-mailtester**: onder het voorbeeld-antwoord staat nu een beslissingstrace, een genummerde lijst met wat de verwerking herkende en koos (team, tegenstander, datum, antwoordsjabloon). Onzekere en mislukte stappen zijn gemarkeerd en een samenvatting meldt of het antwoord automatisch verstuurd zou worden of in review zou gaan. De trace bevat nooit de tekst van de mail of gegevens van de afzender (#1568).
- **Teller "Wacht op beoordeling (Review)"**: op Instellingen, kaart *Email verwerking*, staat nu het aantal berichten met status Review (ook van vóór de laatste 24 uur), met een knop naar de berichtenlijst en trace. Een door de zekerheidspoort tegengehouden mail is namelijk als gelezen gemarkeerd; zonder ingestelde review-ontvanger was hij anders nergens meer te zien (#1568).
- **Alias aanmaken waarschuwt bij dubbelzinnige schrijfwijzen**: past een teamtekst zonder alias bij meerdere teams (bijvoorbeeld `13-1` bij JO13-1 én MO13-1), dan vraagt het scherm eerst om bevestiging, met uitleg dat álle mails met deze schrijfwijze voortaan naar het gekozen team gaan. Herkoppelen verplaatst alleen aliassen die niet uit de Sportlink-synchronisatie komen en meldt vooraf hoeveel rijen het raakt (#1568).

### Changed
- **Agentinstructies**: `AGENTS.md` is de enige bron voor de instructies van Codex en Claude Code; `CLAUDE.md` is een stub die ernaar verwijst, en de skills hebben één bron in `.agents/skills` met een gesynchroniseerde kopie. Een controle in CI bewaakt dat er geen tweede instructiebron ontstaat (#1579).
- **E-mailtester toont een definitief eindoordeel**: boven het voorbeeld-antwoord staat nu wat er bij een echte mail zou gebeuren, met de actuele instelling van de zekerheidspoort meegewogen: *Gaat naar Review — er wordt géén antwoord verstuurd*, *Wordt automatisch verstuurd*, of (bij een onzeker oordeel terwijl de poort uit staat) een rode waarschuwing dat het antwoord toch wordt verstuurd. Het voorbeeld-antwoord is bij review gelabeld als concept dat niet naar de afzender gaat. Staat de algemene reviewmodus aan, dan gaat elk antwoord ter beoordeling en zegt het eindoordeel dat ook bij een zeker oordeel. Zwijgt het reply-beleid bewust (planning die handmatig moet), dan meldt het eindoordeel dat. De tester verstuurt en bewaart nog steeds niets; beide databasetiers; de respons van `POST /api/test/email` heeft een nieuw veld `eindoordeel` (#1583).
- **Lokale debugomgeving**: services overleven nu het einde van de startaanroep (Azurite en de FunctionApp vielen eerder weg, waarna elk scherm *Failed to fetch* gaf) en live Sportlink is de standaard (`-Offline` om het uit te zetten). Nieuw `Test-DebugGo.ps1` geeft pas GO na een echte browsercontrole van de belangrijkste schermen, de juiste versie, sync en Sportlink-extensie; `Start-Debug.ps1` draait het zelf; met `-Bewaak` blijft het draaien en herstart het een weggevallen service (#1576).
- **Lokale debugomgeving**: `Start-Debug.ps1` start nu standaard op de laatste `develop`, ook als je het vanuit een andere map aanroept (werkt de develop-worktree fast-forward bij en start daar). Met `-HuidigeWerkmap` draai je bewust vanuit de eigen map (#1574).
- **Zekerheidspoort: onzekere e-mailantwoorden gaan niet meer automatisch naar de afzender.** Gedragswijziging: is het systeem niet zeker van een antwoord (team niet herkend, meerdere teams mogelijk, via de tegenstander geen wedstrijd gevonden, of een antwoord dat de afzender om het team of de datum vraagt), dan wordt er niets verstuurd. De mail krijgt in het e-maillog de status *Review* met het voorgestelde antwoord (30 dagen bewaard), in Outlook het label *Geen AI antwoord*, en de review-ontvanger — als die is ingesteld — krijgt het voorstel met bovenaan de waarschuwing dat het niet naar de afzender is gegaan. In de trace staat bij *Zekerheidspoort* waarom. Zekere antwoorden blijven automatisch gaan. Uit te zetten per club via Instellingen → *E-mailantwoorden* (standaard aan); nieuwe instelling `ZekerheidspoortActief`, op beide databasetiers (migratie 040) (#1568).
- **E-mailtester volgt productie**: de tester geeft de gevalideerde leermomenten nu mee aan de classificatie (zoals de echte verwerking, het aantal staat in de trace) en schrijft niets meer weg; alleen een nog lege teamlijst van de gekozen club wordt eenmalig opgebouwd (#1568).
- **Teamaliassen en leermomenten**: valideren en afwijzen van een alias legt nu vast wie het deed en wanneer (#1568).

### Fixed
- **Planning**: de kolom Tegenstander toont nu de andere ploeg van de wedstrijd. Bij een uitwedstrijd stond eerder de eigen ploeg in beide kolommen (#1582).
- **Planning (SQL Server-tier)**: een wedstrijd die Sportlink schrapt, verdwijnt na de volgende sync ook uit de Planning als de installatie op de SQL Server-tier draait; eerder gold dat alleen voor Postgres. Gespeelde wedstrijden van vandaag en eerder blijven staan, een wedstrijd die terugkeert in Sportlink wordt automatisch hersteld, en een lege of ontbrekende teams-respons laat geen teams verdwijnen (#1558).
- **Zekerheidspoort: herplanverzoek zonder wedstrijd of datum is onzeker**: een herplanverzoek waarvan het team herkend was maar waarvoor geen wedstrijd gevonden werd, of waarvan team of datum ontbrak, ging nog automatisch naar de afzender. Dat gaat nu naar review; geslaagde herplanverzoeken blijven automatisch gaan (#1568).
- **Leren vanuit de trace**: de Entra object-ID van de beheerder staat niet meer in het applicatielog bij het verwijderen van een alias; een verwijzing naar een verwerking van een andere club wordt genegeerd; een gelijktijdig aangemaakte alias geeft een nette melding in plaats van een serverfout; de lijst met onbekende teamteksten ververst bij het wisselen van club (#1568).
- **E-mail (Postgres-tier)**: een bericht waarvoor de wedstrijd via de tegenstander al in de planning staat, kreeg een "niet planbaar"-antwoord in plaats van het antwoord dat de wedstrijd al is ingepland. De SQL Server-tier deed dit al goed (#1568).
- **Admin GUI**: de bovenbalk past nu ook op schermen van 320 px breed; de pagina pant niet meer horizontaal. Op smalle schermen is de marge kleiner en verdwijnt het versienummer uit de balk (#1556).

## [3.11.2.0] — 2026-10-06

### Fixed
- **Planning**: bij afgelopen speeldagen staat in de lijst weer het eigen team in de kolom Team. Het oude sync-gedrag had die naam bij gespeelde wedstrijden leeggemaakt (in productie 347 wedstrijden) en dat werd tot nu toe niet hersteld. De deploy leidt de teamnaam nu af uit de wedstrijd zelf; wedstrijden waar niet vast te stellen is welk team bedoeld is, blijven ongemoeid (#1561).
- **Planning**: in een kort blok (een deelveld, de helft van een veldrij) blijft de tegenstander leesbaar. De aanvangstijd staat nu vóór de naam op dezelfde regel, zoals in de Sportlink-veldplanner, zodat de tweede regel voor de tegenstander overblijft (#1561).
- Speeltijden: **Bewerken** opent het formulier nu direct onder de regel die u bewerkt, en **Nieuwe categorie** bovenaan de tabel. Voorheen verscheen het formulier onderaan een lange pagina, buiten beeld, waardoor het leek alsof de knop niets deed (#1543).
- Speeltijden: een opslag die laat terugkomt — bijvoorbeeld bij een trage verbinding — raakt alleen nog de regel waar hij bij hoort. Wie intussen een andere categorie opent, krijgt de foutmelding van de vorige niet meer onder het verkeerde formulier, en dat geopende formulier wordt niet onverwacht gesloten; een mislukte opslag van een al gesloten formulier verschijnt als aparte melding boven de tabel. Zolang een opslag loopt — tot de lijst daarna is bijgewerkt — zijn **Bewerken** en **Verwijderen** van die ene regel even niet beschikbaar; de regel toont intussen al de opgeslagen waarden, ook als het opnieuw ophalen van de lijst mislukt. Slaat u meerdere regels vlak na elkaar op, dan houdt elke regel zijn opgeslagen waarden: een trager binnenkomend, ouder lijstantwoord zet er geen terug (#1552).
- Speeltijden: op een telefoon of in een smal venster worden de regels kaarten en past het bewerkformulier binnen het scherm; horizontaal schuiven is niet meer nodig (#1553).
- Speeltijden: elk label in het bewerkformulier hoort nu bij zijn invoerveld — klikken op een label zet de cursor in het veld, en hulptechnologie leest de veldnaam voor (#1554).
- Een e-mailverzoek met een team zonder J/M ervoor (bijvoorbeeld "14-2") kreeg het antwoord "Helaas geen veld beschikbaar", ook als er ruimte genoeg was. Als er maar één passend team is, wordt de leeftijdscategorie nu van dat team overgenomen en wordt de beschikbaarheid echt gecontroleerd (#1545).
- Een voorkeurstijd of voorkeursveld voor één team (bijvoorbeeld JO23-4 om 15:30) werd niet gevonden als Sportlink het team anders schrijft ("O23-4" met de clubnaam ervoor). Alle schrijfwijzen van hetzelfde team vinden nu de instelling; teams zonder eigen voorkeurstijd houden de standaardtijd van hun leeftijdscategorie (#1545).
- De veldbezetting op **Planning** sluit weer aan op de Sportlink-veldplanner (#1547):
  - De speelduur komt uit Sportlink (plus vijftien minuten, zoals Sportlink het blok tekent) in plaats van de standaard per leeftijdscategorie — een team met een afwijkende speelduur kreeg een veel te lang blok.
  - De tegenstander verdwijnt niet meer uit een blok met een lange wedstrijdnaam.
  - Wedstrijden die na een haperende synchronisatie als verwijderd gemarkeerd bleven, komen terug zodra Sportlink ze weer levert.
  - Gespeelde wedstrijden verdwijnen niet meer uit afgelopen speeldagen: de synchronisatie markeerde ze als verwijderd en overschreef datum, veld en team met lege waarden.
  - Wedstrijdinformatie van clubwedstrijden met hetzelfde Sportlink-wedstrijdnummer overschrijft elkaar niet meer.
  - Een gespeelde wedstrijd van vandaag waarvan de uitslag nog niet bekend is, verdwijnt niet bij een synchronisatie op de speeldag zelf; een verplaatste gespeelde wedstrijd staat op de nieuwe dag.
  - Op de SQL Server-variant worden gespeelde wedstrijden die hun datum en veld kwijt waren bij de eerstvolgende update hersteld (op de Postgres-variant doet migratie 036 dat).

### Security
- De deploy leest club-identificerende configuratie nu uitsluitend uit GitHub Secrets; de terugval op een Variable met dezelfde naam is weg. Ontbreekt een secret, dan stopt de deploy vooraf met een melding die het secret noemt, in plaats van een vage Azure-fout (#1237).
- `SECURITY.md` legt twee restrisicobesluiten van de eigenaar vast: de classificatie van de Sportlink-clientId en de oude issue- en PR-teksten (#1237).

## [3.11.1.0] — 2026-10-04

### Changed
- Het deploypakket van de Function App wordt nu alleen voor linux-x64 gepubliceerd (zip ongeveer 59 MB naar 27 MB op de Postgres-tier), zodat koude starts minder te downloaden hebben (#1473).
- Documentatie bijgewerkt naar de huidige stand (Flex Consumption, .NET 10, beheerdershandleiding, setup voor nieuwe clubs) en verouderde documentatie en scripts opgeruimd (#1525).
- Afsluitende codereview: grote methodes opgesplitst, verouderd commentaar (Linux Consumption, dry-run-lock) opgeschoond, en de Sportlink-extensie-instellingenpagina meldt zich nu correct af bij het sluiten (#1529).

### Fixed
- Foutmeldingen van de server (zoals "automatisch controleren van feedback is nu niet beschikbaar") tonen alleen de melding, niet meer de ruwe `HTTP 503: {json}` (#1529).

### Security
- Uit e-mail afgeleide waarden (teamnaam, datum, type-afleiding) worden in de e-mailverwerking van beide databasetiers nu opgeschoond voordat ze in het log komen (#1533).
- De SQL-configuratie van de deploy-workflows (servernaam, databasenaam, resource group) staat nu als GitHub Secret in plaats van Variable, zodat ze niet meer in publieke logs verschijnen (zie issue #1237). Lokaal start Azurite met `--skipApiVersionCheck` zodat de Storage Queue-client weer werkt.

## [3.11.0.0] — 2026-10-04

### Changed
- De app draait op .NET 10: alle projecten, de build en de Flex-Function App zijn overgezet (#1073, #1074).

### Fixed
- **Sportlink contract-check meldt niet langer alle velden als afwijkend** (#1518). De controle vergeleek veldnamen hoofdlettergevoelig terwijl Sportlink PascalCase levert; geen onterechte dagelijkse noodmail meer.

## [3.10.0.2] — 2026-10-04

### Fixed

- Sportlink-timers (token-keepalive, PublicMatchId-warmup, contractcontrole) werden op Flex Consumption stilzwijgend overgeslagen omdat elke instantie de instellingen niet geladen had; instellingen worden nu vóór elke functie eenmaal per instantie geladen (#1515)

## [3.10.0.1] — 2026-10-04

### Fixed
- **E-mailverwerking en handmatige sync werken weer op Flex Consumption** (#1512). De opslag van de
  noodmail-throttle en de sync-wachtrij gebruikte alleen een connection string; op Flex draait de
  host-opslag via managed identity (`AzureWebJobsStorage__accountName`). Beide ondersteunen nu
  beide vormen, met de connection string als voorrang.

## [3.10.0.0] — 2026-10-03

### Fixed
- **Kleurlegenda op Veld optimalisatie is terug** (#1503). Boven de tijdlijn staan weer de uitleg van de
  statuskleuren en de voorkeurstijd-balkjes; die vielen weg bij het samenvoegen van de tijdlijnweergave.
- **Het feedbackvenster ligt weer boven de veldbezetting; zonder AI-dienst een nette melding** (#1487).
  Op Planning en Veld optimalisatie vingen de blokken van de veldbezetting de klikken van het
  feedbackvenster af, waardoor "Controleren" niet bruikbaar was. Daarnaast gaf het controleren van
  feedback een algemene serverfout zodra de AI-dienst niet beschikbaar was; nu volgt een duidelijke
  melding (HTTP 503) op beide databasevarianten.
- **Verify-AzureAuthSetup.ps1 lekt geen persoonlijke gegevens meer bij lege admin-parameter** (#1474).
  Wanneer het verificatiescript zonder `-AdminUserPrincipalName` gestart wordt, slaat het de admin-toewijzingscontrole
  over in plaats van een ongefilterde gebruikerszoekopdracht uit te voeren die alle tenant-gebruikers zou tonen.
  Laag 4 van het verificatiescript checkt nu correct de `AuthGate.Bepaal()`-implementatie in plaats van een
  verouderde `IsInRole`-aanroep in App.razor rechtstreeks.
- **Wijzigingsverzoeken toont weer wedstrijdnummer, thuis- en uitteam** (#1464). Die kolommen bleven
  op **Wijzigingsverzoeken** leeg (`–`) zodra een wedstrijd niet in onze eigen wedstrijdgegevens
  gekoppeld was. Ze worden nu overgenomen uit Sportlink zelf, dezelfde gegevens die Sportlink Club op
  zijn eigen scherm toont.
- **Veld optimalisatie waarschuwt nu ook voor teamspecifieke buffers na het verslepen** (#1430). Heeft een
  team een buffer-regel (bijvoorbeeld 60 minuten na de wedstrijd), dan toonde de pagina na een
  handmatige zet geen waarschuwing zolang het gat groter was dan de algemene buffer — terwijl de
  automatische planner diezelfde zet wél weigert. De controle na het slepen gebruikt nu exact dezelfde
  regels als de planner; zo'n melding noemt "de vereiste teambuffer". Teamnamen worden daarbij, net als
  in de planner, zonder onderscheid in hoofdletters vergeleken.
- **Kopiëren van de deelweergave geeft geen foutbanner meer** (#1461). Op **Planning** werd bij
  **Kopieer HTML** eerst opnieuw opgehaald, waarna de browser het klembord kon weigeren en de
  Blazor-foutbanner verscheen. Het paneel kopieert nu de al getoonde preview en meldt een geweigerde
  klembordtoegang als gewone melding. Na een clubwissel wordt de preview van Planning ook opnieuw
  opgehaald.
- **Volledig seizoen opnieuw opbouwen: seizoenslijst en foutmelding kloppen** (#1461). De lijst biedt
  geen seizoen in de toekomst meer aan, en kiest u een seizoen waarvoor geen seizoensrij bestaat, dan
  meldt de server dat (400) in plaats van stil een standaardperiode op te halen en "voltooid" te melden.
- **Begeleiders-import: te lange kolom geeft op Postgres een duidelijke melding** (#1461). Een te lange
  waarde (bijvoorbeeld Functie) gaf op de Postgres-tier een serverfout (500); nu, net als op SQL Server,
  een 400 met de regelnummers. Die regelnummers verwijzen nu naar de echte regel in het bestand (ook na
  lege regels en overgeslagen duplicaten), en de duplicaatwaarschuwing noemt het telefoonnummer.
- **Veld optimalisatie waarschuwt bij delen na handmatig verslepen** (#1461). Het gedeelde bestand toont
  de berekende planning, niet uw handmatige aanpassingen; het deelpaneel zegt dat nu. De echte oplossing
  volgt in issue #1460.

### Security
- **Gebruikersinvoer wordt veilig gelogd** (#1472). Waarden uit een verzoek (datum, teamnaam, plaatsnaam e.d.) worden vóór het loggen ontdaan van regeleinden en stuurcodes en begrensd in lengte, zodat niemand valse logregels kan inbrengen.
- De what-if-poort controleert de app settings nu per Function App (#1495).
- **Feedbacktekst in een publiek issue bevat geen actieve vermeldingen meer** (#1501).
- **Feedback: strengere controle op invoer die in een GitHub-issue terechtkomt** (#1494).
- **Workflows draaien met minimale tokenrechten** (zie issue #1472). `deploy.yml` en `pre-release-check.yml`
  krijgen alleen leesrechten op de repository; daarmee zijn de elf CodeQL-meldingen over ontbrekende
  workflowrechten opgelost. De meldingen over log-injectie volgen in een volgende release.
- **Infrastructure-deploy kan geen app settings meer wissen** (#1455). `infrastructure.yml` draait voor
  een deploy eerst een what-if en stopt als een bestaande app setting van de Function App zou
  verdwijnen; het log toont alleen de namen, nooit waarden. Onleesbare what-if-uitvoer stopt de
  deploy ook.
- **Sportlink-wijzigingen zonder auditspoor worden geweigerd** (#1458). Is de mutatie-audit
  niet beschikbaar, dan voert de server geen enkele Sportlink-mutatie meer uit (melding 503) in plaats
  van zonder logboek door te gaan; dit geldt op beide databasetiers.
- **Elke release begint met een verplichte securitypoort** (#1470). De nieuwe releaseprocedure
  `/release` laat de code die naar productie gaat eerst inhoudelijk op beveiligingslekken
  beoordelen, en stopt de release bij een ernstige bevinding of een openstaande beveiligingsmelding
  op GitHub. Daarnaast controleert de verplichte Security Gate nu ook de eigen code (CodeQL) en
  blokkeert hij bij ernstige bevindingen.
- **HTML-export van de veldbezetting en planning krijgt strikte beveiligingskoppen** (#1461). De export
  wordt vanaf de API geserveerd; hij draagt nu `Content-Security-Policy: default-src 'none';
  style-src 'unsafe-inline'; sandbox` en `X-Content-Type-Options: nosniff`, op beide databasetiers.
  Nieuwe CI-guard bewaakt dat het in BlazorAdmin gelinkte bronbestand alleen van de BCL afhangt.

### Added
- **PDF-export van planningen is per club aan/uit te zetten, standaard uit** (#1459). Beheerders vinden
  de schakelaar bij Instellingen onder *PDF-export*, met uitleg dat de gebruikte QuestPDF Community-licentie
  geldt voor organisaties onder 1 miljoen USD jaaromzet; door hem aan te zetten bevestigt de beheerder dat.
  Staat hij uit, dan verdwijnt de PDF-knop bij Planning en Veld optimalisatie en weigert de server een
  PDF-verzoek (409), ook bij het delen van een handmatig aangepaste planning; delen als HTML blijft
  werken. Ook gebruikers zonder beheerdersrol zien de PDF-knop op Planning zodra de instelling aan staat.
  **Na de release staat PDF-export voor elke club uit tot een beheerder hem inschakelt.**
- **Wedstrijd verwijderen uit Sportlink werkt nu echt** (#1458). Na een echte aanmaak op "Wedstrijd
  aanmaken" verwijdert de knop de oefenwedstrijd daadwerkelijk uit Sportlink Club (tenzij dry-run aan
  staat). Het bevestigblok waarschuwt: "Verwijderen is definitief; de tegenstander kan een melding
  krijgen." Alleen clubwedstrijden kunnen weg, nooit een bondswedstrijd.
- **Delen neemt handmatig versleepte wedstrijden mee** (#1460). Op Veld optimalisatie bevat het gedeelde HTML- of PDF-bestand nu de planning zoals die op het scherm staat, ook na handmatig verslepen; de waarschuwing dat aanpassingen verloren gaan is vervallen. Daarvoor stuurt de pagina de getoonde lijst mee naar het nieuwe stateless `POST /api/planner/auto-plan/deel` (beide databasetiers; niets wordt opgeslagen).
- **Iedere ingelogde gebruiker kan feedback geven** (#1476, #1477, #1478). Het volledige plan staat in
  issue #764. De FEEDBACK-knop werkt nu voor beheerders én gewone gebruikers; eerder kreeg een gewone gebruiker bij het
  versturen een foutmelding. Een melding van een beheerder gaat, na het bekende voorbeeld, direct naar
  GitHub. Een melding van een gewone gebruiker wordt eerst bewaard en pas gepubliceerd nadat een
  beheerder de tekst heeft gezien en op **Publiceer** klikt; de gebruiker ziet daarna "Je melding is
  opgeslagen" met een meldingsnummer, geen link naar GitHub. Per persoon mogen er maximaal drie
  meldingen per tien minuten binnenkomen.
- **Nieuw scherm Feedback voor beheerders** (#1478). Onder **Feedback** in de zijbalk staan alle meldingen
  met melder, rol, scherm, status en issue; filteren op soort, status, periode en zoektekst; een
  melding openklappen toont de beschrijving, de exacte tekst die openbaar wordt en de technische
  gegevens; **Publiceer** zet een wachtende melding op GitHub (een tweede klik maakt geen tweede issue).
  Het tabblad **Inzagelog** laat zien wie het overzicht opende, welke melding bekeek of publiceerde.
  Er is bewust geen export.
- **Technische gegevens bij een melding** (#1477). Standaard gaan de laatste foutmeldingen van de
  browser, de laatste mislukte aanroepen naar de server, de laatst bezochte schermen en de browser mee
  zodat de ontwikkelaar een probleem kan terugvinden. Dat staat zichtbaar in het overzicht van de
  melding (**Bekijk wat er wordt meegestuurd**) en is met één vinkje uit te zetten. E-mailadressen,
  ID's, tokens en zoekwaarden in webadressen worden er in de browser én op de server uitgehaald; de
  gegevens staan nooit in het openbare issue en worden na 90 dagen gewist.
- **Bewaartermijnen voor feedback** (#1476). De naam van de melder staat alleen in het
  beheeroverzicht en wordt 24 maanden nadat het GitHub-issue is gesloten losgekoppeld van de melding
  (de tekst blijft); het inzagelog wordt na 24 maanden gewist. Dit gebeurt dagelijks automatisch op
  beide databasevarianten. Zie `docs/FEEDBACK.md`, ook voor het verwerkingsregister.
- **Wedstrijd toevoegen direct op Planning** (#1468). Staat de Sportlink Web Extension aan, dan heeft
  Planning rechts in de datumbalk een groene knop **Wedstr. toevoegen**. Die opent het
  aanmaakformulier in een kaart op de pagina zelf, met de gekozen datum al ingevuld; na een echte
  aanmaak of verwijdering verschijnt de wijziging meteen in de veldbezetting.
- **Ontwikkelaars kunnen de Sportlink-koppeling lokaal live testen voor de eigen club** (#1466).
  `Start-Debug.ps1 -SportlinkLive` zet de lokale instellingen hiervoor klaar, zonder waarden te tonen.
  Na het starten meldt het script altijd of de primaire club live kan, en zo niet, waarom niet. De
  democlub gaat nooit live. Welke club live gaat, bepaalt de database, niet de code. De skill
  `/startdebug` start nu ook altijd de laatste `develop`.
- **Een zojuist aangemaakte oefenwedstrijd weer verwijderen — nog als simulatie** (#1440). Na een echte
  aanmaak op **Wedstrijd aanmaken** staat onder het resultaat de knop **Wedstrijd verwijderen uit
  Sportlink**; na een extra bevestiging ("Ja, verwijderen") vraagt de app Sportlink om de wedstrijd te
  verwijderen. Hoe Sportlink dat precies verwacht, is afgeleid uit de openbare code van Sportlink Club en
  nog niet in de praktijk bevestigd. Daarom is het voorlopig altijd een simulatie: er wordt niets in
  Sportlink verwijderd, ook niet als dry-run uit staat. De poging staat wel in de mutatie-audit. Alleen
  clubwedstrijden (geen competitie- of bekerwedstrijden) komen in aanmerking. Tot de eigenaar het verwijderen
  live heeft bevestigd, ruimt u een testwedstrijd dus nog op in Sportlink Club zelf.
- **Planning en Veld optimalisatie delen als HTML én PDF** (#1364). Onderaan **Planning** staat het blok
  **Veldbezetting delen**: voorbeeldweergave, HTML kopiëren/downloaden en **PDF downloaden** voor de gekozen
  datum. Het blok **Planning delen** op **Veld optimalisatie** heeft nu ook een PDF-knop, voor de tab (Huidig of
  Optimaal) die u bekijkt. De PDF is een A4-liggend document met tijd, team, tegenstander, veld en competitie.
  Planning delen kan elke ingelogde gebruiker; Veld optimalisatie blijft alleen voor beheerders. Op een
  uitwedstrijd toont de kolom Tegenstander nu de andere partij in plaats van het eigen team.
- **Herbruikbaar deelpaneel voor planningen** (#1362). Het blok "Planning delen" op Veld optimalisatie is een eigen component geworden (voorbereiding op delen vanaf meer schermen en PDF). Voorbeeldweergave, HTML kopiëren en HTML downloaden werken zoals voorheen; het paneel klapt nu open met een klik op de titel.
- **Volledig seizoen opnieuw opbouwen vanuit de Admin GUI** (#1352). Op de Instellingen-pagina staat naast
  **Nu synchroniseren** de knop **Volledig seizoen opnieuw opbouwen…**: kies een seizoen, bevestig, en alle
  wedstrijden vanaf de seizoensstart worden opnieuw opgehaald. Een ongeldig seizoen geeft een duidelijke melding.
- **Teambegeleiding toont de functie van elke begeleider** (#1360). De badge op de Teambegeleiding-pagina
  toont nu "Technische staf - Trainer/coach" in plaats van alleen de brede teamrol, zodat u doordeweeks
  de trainer en in het weekend de teammanager kunt herkennen. De kolom "Functie" (of "Functie in team")
  uit de Sportlink-export wordt bij het importeren mee ingelezen; ontbreekt de kolom, dan blijft de badge
  zoals voorheen en meldt de import dat de kolom niet gevonden is. Twee regels voor dezelfde persoon die
  alleen in functie verschillen blijven beide bewaard. Opnieuw importeren is nodig om bestaande
  begeleiders van een functie te voorzien.

### Changed
- Beide tiers delen nu de sync-trigger- en deel-orkestratie (`SyncTriggerEndpointCore`, `PlannerDeelEndpointCore.VerwerkAsync`); gedrag ongewijzigd (#1492)
- Interne opruiming van de Sportlink-client: het bestand is opgedeeld in kleinere onderdelen en de gedeelde mutatie-uitvoering is in stukken gesplitst, zonder verandering in gedrag (#1493)
- Planning en Veld optimalisatie delen nu één Gantt-tijdlijncomponent; geen zichtbare wijziging (#1491).
- **Feedback-code opgesplitst in kleinere bestanden** (#1494). Geen wijziging in gedrag; de feedbackkern is verdeeld over eigen bestanden voor modellen, AI-aanroepen, GitHub-aanroepen, issuebody en tekstcontrole.
- **Menu: Wedstr. aanmaken en Wijzigingsverzoeken staan nu direct onder Planning** (#1468). Het
  menu-item "Wedstrijden" heet voortaan **Wedstr. aanmaken**; beide items zijn zoals voorheen alleen
  zichtbaar als de Sportlink Web Extension aan staat. Veld optimalisatie staat daaronder.
- De CSV-verwerking van de teambegeleiding-import staat nu op één plek (beide databasevarianten gebruiken
  dezelfde code), zodat de twee varianten niet meer uit elkaar kunnen lopen.
- CI bewaakt nu dat elke Postgres-migratie een uniek volgnummer heeft (#1485).
- Voorbereiding op het delen van de planning als PDF (#1363, epic #1365): de applicatie kan nu een
  PDF maken van de veldbezetting of van de huidige/optimale planning — titel, club, speeldag en een
  tabel met tijd, team, tegenstander, veld en competitie. Er is nog geen knop of endpoint dat hem
  aanbiedt; dat volgt in issue #1364. Gebouwd met QuestPDF onder de gratis Community License, die
  geldt voor verenigingen met een jaaromzet onder USD 1 miljoen — elke club die deze repository
  gebruikt controleert dat zelf (zie SETUP-NIEUWE-CLUB.md en docs/ARCHITECTUUR-PDF-EXPORT.md).
- Het deploypakket van de Function App is ruim 39 MB groter (zip, beide tiers), doordat QuestPDF
  native bibliotheken voor alle platforms meelevert (#1363). Ruim binnen de grens van het
  Consumption Plan; details en meting in docs/ARCHITECTUUR-PDF-EXPORT.md §3.1.
- Voorbereiding op de overstap naar het Flex Consumption-plan (epic #1063, zie issue #1070 en
  issue #1071): nieuw draaiboek docs/RUNBOOK-FLEX-MIGRATIE.md met de volgorde van aanmaken tot en
  met cutover en rollback, de vier kostencontroles, en een sjabloon voor een tijdelijke
  testdeploy-workflow. Er is niets aan Azure of aan de bestaande deploy-pipeline gewijzigd. Het
  draaiboek waarschuwt dat een volledige uitrol van infrastructure/main.bicep de app settings van
  de bestaande Function App zou vervangen; voor de nieuwe app rol je alleen de Flex-module uit.

## [3.9.0.0] — 2026-10-02

### Added
- **Wedstrijd aanmaken is uitgebreid** (#1437). Kies een **velddeel** (heel, half, kwart of achtste veld)
  en de **leeftijdscategorie** uit de lijst van Sportlink. Bij het kiezen van een team vult de pagina de
  duur, leeftijdscategorie en het velddeel voor met wat bij dat team past; u kunt ze daarna nog aanpassen.
  Team en tegenstander staan nu bovenaan, de voorbeeldteksten in de velden zijn weg, er is een knop
  **Leegmaken**, en na een echte aanmaak staat onder de knoppen een link **Open wedstrijd in Sportlink
  Club**. Het resultaat toont ook het wedstrijdnummer en het velddeel.
- **Eigen wedstrijdnummers**: een zelf aangemaakte wedstrijd krijgt het nummer jaar-maand-dag plus een
  volgnummer van twee cijfers (bijv. 26100201), per speeldag en club, maximaal 99 per dag.
- **Spelactiviteit als clubinstelling** op de pagina Sportlink Web Extension: vult u bijvoorbeeld "Veld -
  Zaterdag" in, dan gebruikt "Wedstrijd aanmaken" altijd die spelactiviteit; leeg laten werkt zoals voorheen.
- Het velddeel half, kwart en achtste veld is nog niet met een echte wedstrijd in Sportlink Club gecontroleerd.
- Thema: nieuwe kleuren **Licht vlak — achtergrond** en **Licht vlak — tekst**. De grijze vlakken (codeblokken op de Email-tester, uitlegkaart bij Begeleiding importeren, tellerbadges) schakelen nu mee met het donkere thema en zijn daar weer leesbaar; in de lichte weergave verandert niets (#1442)
- Thema: onder elke kleur en op het tabblad Overzicht staat nu het CSS-pad — de CSS-variabele, de opgeslagen `-light`/`-dark`-variant en de selectors die de kleur gebruiken, live uitgelezen uit de geladen opmaak (#1442)

### Fixed
- **Wedstrijd aanmaken maakt geen wedstrijd meer aan zonder dat u daarom vraagt** (#1436). Een Enter
  in een tekstveld verstuurde het formulier, en met dry-run uit stond er dan meteen een echte
  wedstrijd in Sportlink Club. Aanmaken gaat nu alleen via de knop. Met dry-run uit verschijnt eerst
  een samenvatting met **Bevestigen en aanmaken**, een dubbelklik maakt geen tweede wedstrijd aan,
  en ontbrekende velden krijgen een Nederlandse melding in plaats van de Engelse browsermelding.
- Wijzigingsverzoeken: de status van elk verzoek werd niet gelezen (het scherm toonde overal "onbekende status" en het filter "Openstaand" bleef leeg). Het scherm gebruikt nu Sportlinks eigen statussen en filters (Openstaand, Akkoord, Afgewezen, Ingetrokken), toont inkomende en uitgaande verzoeken apart en biedt goedkeuren/afwijzen alleen bij openstaande inkomende verzoeken (#1439)

## [3.8.1.0] — 2026-10-01

### Changed
- Opruimronde na v3.8.0.0: dubbele sleutel `SportlinkAutoLoginEncryptionKey` uit beide `local.settings.template.json` verwijderd, de troubleshootregel "Sportlink API 401" in de snelle referentie noemt nu beide databasetiers, en de rollenmatrix staat in het architectuurregister als bewezen door tests; de ongebruikte pakketversie `Microsoft.Playwright` (wees sinds het verwijderen van `Tools/SportlinkTokenCapture`) is uit `Directory.Packages.props` gehaald (#1423)

### Fixed
- **Wedstrijd aanmaken werkt nu echt in Sportlink Club** (#1427). Sportlink wees elke aanmaak af
  (HTTP 602): het verzoek was nagebouwd en nooit gecontroleerd. Het is nu gelijk aan wat Sportlink
  Clubs eigen formulier verstuurt. De server haalt daarvoor eerst Sportlinks eigen lijsten op en vult
  daarmee het team, de leeftijdscategorie, de spelactiviteit, het veld en het wedstrijdnummer. Een
  team of veld dat Sportlink niet eenduidig kent, wordt geweigerd met een melding in plaats van gegokt.
- De pagina heet nu "Wedstrijd aanmaken" en toont bovenaan in één zin de actuele dry-run-stand in
  plaats van een vaste uitleg (#1427).
- Een team dat via **"Vrije tekst invoeren…"** is ingevuld wordt niet meer geweigerd met "niet bekend
  als actief clubteam"; Sportlinks standaardteam wordt dan gebruikt, met uw tekst als naam (#1427).
- Wijst Sportlink een mutatie af zonder eigen toelichting, dan toont de GUI nu Sportlinks eigen
  foutmelding in plaats van alleen "afgewezen" (#1427).
- De knop **Toon** (Sportlink-matchinfo) op Planning en Veld optimalisatie gaf bij wedstrijden met
  toegewezen officials "Sportlink is momenteel niet bereikbaar", terwijl de koppeling gewoon werkte.
  Sportlink levert de positie van een official als getal aan; dat wordt nu geaccepteerd. Het
  vooraf invullen van scheidsrechter/assistenten blijft voorlopig leeg tot de positiecodes bekend
  zijn (#1431)

## [3.8.0.0] — 2026-10-01

### Added
- Opt-in automatische Sportlink-herlogin met wachtwoord en TOTP na de maximale sessieduur,
  versleutelde credential- en tokenopslag, adminbeheer en begrensde herstelpogingen op beide
  databasetiers (#1411). Live acceptatie met een echt account blijft vereist vóór ingebruikname.
- Velden zonder kunstlicht blijven nu tot 15 minuten na zonsondergang beschikbaar voor de planner. Een
  wedstrijd die net na zonsondergang eindigt wordt dus niet meer afgewezen; de waarschuwing meldt dan
  "N min ná zonsondergang" in plaats van een negatieve marge (#1409).
- Oefenwedstrijd aanmaken: de Team-keuzelijst heeft nu een extra optie "Vrije tekst invoeren…"
  waarmee u zelf een teamnaam kunt typen, bijvoorbeeld om te testen zonder een bestaand clubteam
  te gebruiken (#1396).
- Instellingen → Thema: alle kleuren van de wedstrijdstatus op Planning en Veld optimalisatie
  (Gantt-blokken, legenda, statusbadges, voorkeurstijd-indicator) zijn nu instelbaar, gegroepeerd
  onder "Wedstrijdstatus" — daarvóór stonden deze kleuren vast en volgden ze het club-thema niet.
- Instellingen → Thema: nieuw tabblad "Overzicht" toont elke instelbare kleur met toelichting en
  swatch, voor zowel de lichte als de donkere weergave.
- Veld optimalisatie: hoveren over een wedstrijd in de tabel of in de tijdlijn licht nu ook hier
  hetzelfde blok/dezelfde rij oranje op, zoals al werkte op Planning — in zowel het tabblad Huidig
  als Optimaal (#1398).
- **Instellingen → Thema: alle overgebleven kleuren in de Admin GUI zijn nu instelbaar (#1401).**
  Het menu in de zijbalk heeft nu eigen, dedicated kleuren (tekst, actief item, hover) die
  onafhankelijk van andere UI-elementen aan te passen zijn — daarvóór hergebruikten de
  menu-kleuren "Secundaire kleur"/"Tekst op primaire achtergrond", en de hover-status was
  helemaal niet instelbaar. Daarnaast zijn de testmodusbanner (ALLSTARS), foutmeldingen,
  validatiekleuren, de laadspinner, het vinkje op het opstartscherm, de hover-markeerkleur van
  Planning/Veld optimalisatie (#1398 maakte die generiek maar niet instelbaar), en enkele overige
  systeemkleuren nu instelbaar, gegroepeerd onder "Navigatie" en "Systeemmeldingen".
- **Toegangsmatrix per rol op "Instellingen → Rechten per rol" (#1390).** Deze pagina toonde
  eerder alleen drie losse Sportlink-schakelaars voor de rol Wedstrijdzaken; nu is elk menu-item in
  de Admin GUI een rij, met een kolom per instelbare rol: Gebruiker (standaard), Wedstrijdzaken,
  Sectiehoofd, Ledenadministratie. Admin toont bewust geen kolom — die rol heeft altijd alles aan.
  Rijen met persoonsgegevens (Teambegeleiding, Begeleiding importeren) zijn gemarkeerd met een
  AVG-badge. **Let op:** deze pagina legt vandaag vast wát een rol zou mogen zien; het
  daadwerkelijk verbergen van menu-items en de rollen Sectiehoofd/Ledenadministratie zelf toewijzen
  volgen in een apart vervolgtraject.

### Removed
- Instellingen → Thema: de "Basisthema"-keuzelijst met vier voorinstellingen is verwijderd (#1401).
  Elke kleur wordt voortaan direct bewerkt, licht en donker apart — de keuzelijst voegde weinig toe
  naast de losse kleurenpickers.

### Changed
- **Planning en het Sportlink-paneel zijn nu zichtbaar voor elke ingelogde gebruiker; wijzigen
  blijft voorbehouden aan de rol Wedstrijdzaken (#1400).** Daarvóór kon alleen een beheerder de
  Planning-pagina en de Sportlink-gegevens per wedstrijd bekijken. Een gebruiker met uitsluitend de
  rol Wedstrijdzaken (zonder beheerder-rol) kon bovendien geen enkele Sportlink-wijziging
  doorvoeren (kleedkamers, veld, scheidsrechters, wijzigingsverzoek) — dat gaf altijd een
  foutmelding. Beide zijn nu opgelost: elke ingelogde gebruiker ziet Planning en de
  Sportlink-informatie per wedstrijd; wijzigen kan alleen met de rol Wedstrijdzaken (of een
  beheerder-rol). Een gebruiker zonder die rol ziet de wijzigknoppen niet en krijgt in plaats
  daarvan een toelichting waarom.
- **Officials toewijzen, een oefenwedstrijd aanmaken, en een wijzigingsverzoek datum/tijd/
  accommodatie versturen via het Sportlink-paneel sturen deze acties nu écht door naar Sportlink,
  in plaats van dat ze altijd gesimuleerd werden (#1319).** De eigenaar heeft dit na een live
  netwerktrace bewust aangezet; elke actie volgt vanaf nu gewoon de bestaande dry-run-instelling van
  de club, net als de andere Sportlink-mutaties.

### Fixed
- **De Admin GUI meldde nog dat officials toewijzen, een oefenwedstrijd aanmaken en een
  wijzigingsverzoek "altijd gesimuleerd" worden, terwijl die acties sinds #1319 echt naar Sportlink
  gaan zodra dry-run uit staat (#1421).** De gele waarschuwing op "Oefenwedstrijd aanmaken" en de
  vaste melding onder het scheidsrechter- en wijzigingsverzoek-formulier zijn vervangen: de pagina
  verwijst nu naar de dry-run-instelling van de club, en de hulptekst bij die instelling noemt alle
  vijf typen wijzigingen.
- Sportlink-mutaties (oefenwedstrijd aanmaken, officials toewijzen, wijzigingsverzoek, veld,
  kleedkamers, verzoek goed-/afkeuren) worden bij een timeout of serverfout niet meer automatisch
  herhaald. De retry uit #1387 kon anders een oefenwedstrijd dubbel aanmaken of een wijzigingsverzoek
  tweemaal bij de tegenstander afleveren als Sportlink de eerste poging al had verwerkt. De
  beheerder krijgt nu de melding om eerst in Sportlink te controleren of de actie al is doorgevoerd.
  Leesaanroepen behouden hun enkele retry (#1417).
- **Sportlink-matchinfo gaf soms een valse "Sportlink is momenteel niet bereikbaar" (HTTP 502),
  ook als de Sportlink-koppeling zelf gewoon werkte (#1387).** Het ophalen van Sportlink-matchinfo
  voor een nog niet eerder bekeken wedstrijd kon uittimen (de onderliggende opzoekactie duurt
  gedocumenteerd 12+ seconden, tegen een timeout van 15 seconden) en werd dan gemeld als een echte
  Sportlink-storing. Elke Sportlink-aanroep krijgt nu een passende, per-aanroep timeout en één
  automatische herhaling bij een tijdelijke storing; een reactie die te lang op zich laat wachten
  krijgt bovendien een eigen melding in plaats van de generieke storingsmelding.
- Veld optimalisatie en Planning toonden in het donkere thema een wit kaartje (samenvattingsbalk en
  het uitgeklapte Sportlink-paneel) — die achtergrond volgt nu het clubthema.
- **De club-selector in de topbalk toonde in testmodus (AllStars FC) onleesbare tekst in het
  donkere thema en kon een andere club dan AllStars FC als aangevinkt tonen (#1406).** De
  gele testmodus-achtergrond had geen eigen tekstkleur en erfde daardoor de lichte tekstkleur van
  het donkere thema; de dropdown krijgt nu altijd een leesbare, vaste tekstkleur. Daarnaast wordt
  het `<select>`-element opnieuw opgebouwd zodra de clublijst of de geselecteerde club wijzigt, zodat
  de browser de juiste optie altijd als geselecteerd toont.

## [3.7.0.0] — 2026-09-27

### Changed
- **Dagplanning gesplitst in twee schermen: Planning en Veld optimalisatie (#1361).** Planning
  toont wat er nu al in Sportlink gepland staat (datum + veldbezetting); Veld optimalisatie bevat
  de optimalisatieknop, de vergelijking Huidig/Optimaal (Huidig staat nu als eerste tab en is
  standaard actief, was Optimaal) en het delen van de planning. Beheerders kunnen wedstrijden nu
  op **beide** schermen wijzigen, tonen en openen in Sportlink — de Sportlink-kolom stond eerder
  alleen op de vergelijkingstabel.
- **Een beheerder (rol `admin`) kan nu Sportlink-mutatie-acties uitvoeren zonder een aparte rol
  "Wedstrijdzaken" toegewezen te krijgen (#1376).** Voorheen moest een volledige beheerder ook nog
  expliciet de rol Wedstrijdzaken krijgen om bijvoorbeeld "Open in Sportlink" te kunnen gebruiken —
  dat gaf onterecht een `403 Forbidden`. De rol Wedstrijdzaken blijft bestaan voor een gebruiker
  zonder volledige beheerdersrechten.

### Added
- **Diagnostiekpaneel bij het wijzigingsverzoek datum/tijd/accommodatie, voor de eigenaar-gestuurde
  productieproef (#1320).** Vóór het versturen van de validatiestap naar Sportlink toont het scherm
  nu een expliciete waarschuwing met een aparte bevestigknop — deze stap kan in werkelijkheid al een
  echte melding aan de tegenstander veroorzaken. Na de aanroep verschijnt een leesbare trace
  (tijdstip, HTTP-methode/endpoint/status, en de belangrijkste responsvelden) en kan een testnotitie
  worden vastgelegd bij die specifieke poging. Stap 2 (bevestigen) blijft bewust niet gebouwd: de
  werkelijke bevestigingsvorm is nooit met een netwerktrace vastgesteld.

### Fixed
- **Favicon/logo/kleuren ophalen op het Thema-scherm faalde met "URL-domein is niet toegestaan"
  zodra de club-website nog niet eerder was opgeslagen (#1373).** De knop **Ophalen** sloeg de
  zojuist ingevulde Club-website URL niet automatisch op, terwijl de beveiligde extractie alleen
  een al opgeslagen adres accepteert. **Ophalen** slaat de URL nu eerst zelf op.

## [3.6.0.0] — 2026-09-26

### Security
- **Handmatige Sportlink-synchronisatie vereist nu een ingelogde beheerder in plaats van de Azure
  master key (#1350).** `GET /api/postgres/sync-matches` (en `GET /api/sync-matches` op de SQL
  Server-variant) was het enige adres van de applicatie dat met één statisch geheim — de master key
  van de hele Function App — te bedienen was, zonder identiteit en zonder audittrail. Het loopt nu
  langs dezelfde Entra ID-poort (rol `admin`) als elk ander beheerendpoint; `?code=` wordt genegeerd.
  Lokaal (zonder `WEBSITE_SITE_NAME`) verandert er niets.
- **Eén autorisatiepoort voor alle 92 API-endpoints, per endpoint getest (#1350).** Tot nu toe
  bouwden 31 endpoints hun eigen rolcontrole, met drie verschillende patronen over de twee
  database-varianten heen; geen enkele test bewaakte dat. Alle endpoints lopen nu door dezelfde
  wrapper en een nieuwe CI-controle weigert een endpoint dat zijn eigen poort bouwt of achter een
  Function key staat. Twee bewust ongewijzigde endpoints (`beheer/theme/extract`, `beheer/geocode`)
  staan met reden op een allowlist. Een ongebruikte, ruimere toegangsrol (`RequireAuthenticated`,
  rol `admin` óf `user`) is verwijderd. Voor beheerders verandert er niets zichtbaars.
- **Wie wedstrijdgegevens in Sportlink mag wijzigen, was per databasevariant anders (#1272).** De
  rol "Wedstrijdzaken" is bedoeld als extra slot bovenop de gewone beheerderstoegang. Op de
  Postgres-variant werkte die rol als vervánging: iemand met alleen die rol kon rechtstreeks
  wedstrijdgegevens wijzigen zonder ooit het beheerscherm te kunnen openen. Beide varianten eisen nu
  allebei de rollen, precies zoals bedoeld.
- **Teambegeleiding-scherm weer toegankelijk voor alle ingelogde gebruikers, niet alleen
  beheerders (#1330).** Een beveiligingspatch van mei 2026 beperkte dit scherm tot beheerders; een
  gewone gebruiker kreeg sindsdien alleen foutmeldingen. De eigenaar heeft dat besluit nu bewust
  teruggedraaid: namen, e-mailadressen en telefoonnummers van begeleiders zijn weer zichtbaar voor
  alle ingelogde gebruikers, zoals vóór mei 2026.

### Added
- **Licht/donker-thema voor de Admin GUI (#1249: #1254, #1256, #1257).** Een knop rechtsboven
  wisselt tussen een lichte en donkere weergave; de keuze wordt onthouden en volgt bij een eerste
  bezoek de voorkeur van het besturingssysteem, zonder flits van het verkeerde thema tijdens het
  laden. Het thema-scherm laat beide weergaven apart instellen, met kant-en-klare basisthema's om
  mee te beginnen; het aantal instelbare kleuren is uitgebreid van vier naar negen. Een club zonder
  eigen donkere kleuren krijgt een neutrale donkere set.
- **Sportlink-wedstrijdpaneel vult bekende gegevens nu voor in plaats van alles handmatig te laten
  intypen (epic #1338: #1339, #1340, #1341).** Veld en veldgrootte worden voorgesteld op basis van
  de eigen veldnaam (#1339). Voor een rol die scheidsrechters mag toewijzen wordt ook de
  relatiecode van scheidsrechter/AR1/AR2 voorgesteld indien bekend bij Sportlink — nooit een naam
  (#1340; **nog niet definitief geverifieerd door de eigenaar tegen een live Sportlink-respons**).
  Per club en per rol is nu instelbaar wie kleedkamers/scheidsrechters mag toewijzen en het veld mag
  wijzigen; admin heeft dit altijd aan (#1341).
- **Dagplanning: hover-highlight en sticky tijdlijn bij de veldbezetting (#1315).** Een wedstrijd
  licht in de tabel en in de tijdlijn tegelijk op bij het aanwijzen ervan, en de tijdlijn blijft in
  beeld terwijl u door de tabel eronder scrolt.
- **De database wordt nu ook op de tier die in productie draait dagelijks op uitval gecontroleerd,
  met een waarschuwingsmail bij storing (#1268).** Voorheen bleef een uitval onopgemerkt als er
  toevallig geen e-mail binnenkwam — precies wat er in augustus 2026 vijf dagen lang gebeurde. Een
  onverwachte fout in de synchronisatie wordt op deze tier nu net als op de andere gemeld (één
  melding per unieke fout per 24 uur).

### Changed
- **"Teambegeleiding importeren" verhuisd naar Instellingen (#1322).** Het scherm
  `/teambegeleiding` toont voortaan alleen nog team selectie, contactgegevens en "vraag doorsturen"
  — de CSV-import staat op een eigen pagina onder **Instellingen → Teambegeleiding importeren**. De
  import zelf werkt ongewijzigd.
- **URL van "Oefenwedstrijd aanmaken" ingekort naar `/wedstrijd-aanmaken` (#1358).** Zichtbare naam,
  menu-label ("Wedstrijden") en functionaliteit blijven ongewijzigd — alleen het adres in de
  browser is korter.
- **Dagplanning: wedstrijdenlijst is nu altijd gesorteerd op aanvangstijd en, bij gelijke tijd, op
  de voor de club ingestelde veldvolgorde (#1331).** Voorheen stond de lijst in een willekeurige,
  niet-voorspelbare volgorde.

### Removed
- **Gegenereerde Bruno API-collectie niet langer in git (#1354).** Regenereer hem lokaal on-demand
  met de `bruno-gen-collection`-skill tegen `docs/api-standaarden/openapi.yaml`. Geen effect voor de
  applicatie zelf.
- **De applicatie raadt niet langer welk team bedoeld wordt bij een dubbelzinnige naam, bijv.
  "13-1" (JO13-1 of MO13-1) (#1268).** Eén van de twee databasevarianten liet voorheen een
  taalmodel die keuze maken; dat gebeurt nu nergens meer. Een e-mail met een dubbelzinnige teamnaam
  wordt niet meer automatisch gekoppeld en vraagt om een handmatige bevestiging.

### Fixed
- **Dagplanning: foutmelding bij "Optimaliseer" was onvindbaar, en wedstrijden waren pas bewerkbaar
  na een geslaagde optimalisatie (#1334).** De foutmelding staat nu direct onder de knop, en bij het
  openen van de pagina of het wijzigen van datum/club wordt automatisch een plan geladen.
- **Meisjeswedstrijd ontbrak zonder foutmelding in de Dagplanning-tijdlijn (#1332).** Sportlink
  levert voor sommige meisjesteams de leeftijdscategorie aan als "Onder {n} Meiden" in plaats van
  "{JO|MO}{n} Meiden"; dat format werd niet herkend, waardoor de speeltijd-opzoeking faalde.
- **Donkere weergave paste alleen de merkkleuren toe, niet de rest van het scherm (#1348).** De
  paginaachtergrond en het merendeel van de kaarten, tabellen en formuliervelden bleven wit doordat
  het attribuut waar Bootstrap zelf op reageert niet werd meegezet.
- **Sidebar-items liepen over meerdere regels (#1314, #1321).** "Sportlink Web Extension" is
  verkort naar "Sportlink Ext." en "Oefenwedstrijd aanmaken" naar "Wedstrijden"; de paginatitels
  zelf zijn ongewijzigd.
- **Teamherkenning op de SQL Server-tier vergeleek vijf schrijfwijzen nog hoofdlettergevoelig
  (#1294).** Op deze installatie onzichtbaar (database staat al hoofdletterongevoelig), maar op een
  andere collatie kon een wedstrijd onvindbaar zijn of een alias dubbel worden aangemaakt.
- **Teamherkenning gebruikte de volledige aliastabel in plaats van de bestaande index (#1280).** Met
  200.000 aliassen daalde dat van 3181 naar 6 leesbewerkingen per zoekopdracht — merkbaar bij een
  club met veel aliassen.
- **De Sportlink-koppeling (kleedkamers, veld, scheidsrechters, wijzigingsverzoeken,
  oefenwedstrijden, statusoverzicht) werkte alleen op de Postgres-variant, niet op SQL
  Server (#1266).** Beide varianten zijn nu gelijkwaardig; de twaalf schermfuncties en de drie
  bijbehorende achtergrondtaken werken op beide. De veiligheidsschakelaar blijft daarbij leidend:
  een club die de koppeling niet bewust heeft ingericht, verstuurt niets naar Sportlink.
- **Logo en favicon van de clubwebsite werden bij "Ophalen" nooit gevonden (#1252).** Een gevonden,
  verkort adres werd stilzwijgend genegeerd op de Linux-productieomgeving; op Windows viel dit bij
  testen niet op.
- **"Kleuren ophalen van de clubwebsite" kon mislukken bij websites die er niets mis mee
  hadden (#1250).** Een deel van de websitehosts weigerde het verzoek omdat het geen content-type
  en taal opgaf, zoals een browser dat wel doet.
- **Demo-club AllStars FC had geen teams, wedstrijden, teambegeleiders of speeltijden (#1246).** De
  demodata wordt voortaan bij elke update automatisch geseed, zonder iets dubbel te zetten.
- **Clubinstellingen konden stilzwijgend dubbel in de database staan, waarna de applicatie
  willekeurig één van de twee gebruikte (#1218).** De database weigert een tweede rij per club nu.
- **Beheerdershandleiding en importinstructie stelden ten onrechte dat het begeleidersbestand
  alleen in de browser wordt verwerkt (#1269).** Het volledige CSV-bestand gaat wel degelijk naar de
  server en wordt daar verwerkt (niet bewaard als bestand) — de documentatie beschrijft nu precies
  wat er met deze persoonsgegevens gebeurt.

## [3.5.0.1] — 2026-09-18

### Fixed
- **In review-modus kreeg élke binnengekomen e-mail de markering "Geen AI antwoord", ook als er
  net een antwoordvoorstel was opgesteld en naar u gemaild (#1244).** Daardoor zei het label niets
  meer: het stond zowel op de mails waar de AI niets mee kon als op de mails waarvoor u een
  voorstel ter beoordeling had gekregen. Vanaf nu krijgt een e-mail die markering alleen nog als er
  daadwerkelijk géén AI-antwoord is opgesteld. Is er wel een voorstel, dan blijft de originele mail
  ongemarkeerd — hij wordt wel als gelezen gemarkeerd, zoals eerder. De markering op e-mails buiten
  het werkgebied van de planner verandert niet.

## [3.5.0.0] — 2026-09-17

### Security
- **De migratiestap in de deploy meldde bij een fout de volledige databasefoutmelding in een
  publiek logbestand (#1225).** De GitHub Actions-logs van dit project zijn openbaar, en GitHub
  verbergt daarin alleen de exacte, volledige waarde van een geheim — niet een stukje ervan dat
  toevallig in een foutmelding staat. Een mislukte databaseverbinding noemt de servernaam en poort,
  en bij een verkeerd wachtwoord ook de gebruikersnaam; die zijn alle drie onderdeel van de
  geheime verbindingsgegevens van de database. De migratiestap meldt vanaf nu alleen nog welk
  migratiebestand faalde, welk soort fout het was en de Postgres-foutcode — genoeg om de oorzaak te
  vinden, zonder dat er iets over de database zelf op straat komt te liggen. Hetzelfde geldt voor
  het eenmalige kopieerhulpmiddel dat bij de overstap naar Postgres is gebruikt. Een controle in de
  beveiligingsscan blokkeert voortaan elke nieuwe plek die een foutmelding naar de console zou
  schrijven. Er zijn geen aanwijzingen dat dit ooit daadwerkelijk is gebeurd: de migratiestap is in
  de laatste 40 deploys nooit gefaald.

### Changed
- **Feedback wordt pas gepubliceerd nadat u het voorbeeld heeft gezien en bevestigd (#1205).** De
  FEEDBACK-knop maakt een GitHub-issue aan, en die staat **openbaar op internet** — voorheen ging uw
  tekst er met één klik heen zonder dat u de uiteindelijke melding ooit te zien kreeg. Nu volgt na
  het overzicht een voorbeeldscherm met de exacte titel en de volledige tekst van het issue,
  inclusief de samenvatting en acceptatiecriteria die de AI ervan maakt. Daar kiest u zelf:
  *Aanpassen* (terug naar het formulier, uw tekst blijft staan) of *Openbaar publiceren*. Tot die
  klik gaat er niets naar internet. De waarschuwing in de widget zegt nu ook expliciet dat GitHub
  openbaar is en noemt namen, adressen en geboortedata als dingen om op te letten — de automatische
  controle herkent namelijk alleen e-mailadressen en telefoonnummers en is een vangnet, geen
  garantie. Dat restrisico staat nu uitgeschreven in `SECURITY.md` en
  `docs/BEHEERDER-HANDLEIDING.md`. Het voorbeeld doorloopt dezelfde controles als een publicatie:
  wat geweigerd zou worden, komt ook niet als voorbeeld terug.

### Fixed
- **Teamherkenning zocht aliassen via een volledige tabelscan — een index uit migratie 003 was sinds
  de collatie-fix onbruikbaar geworden (#1211).** Migratie 007 zette destijds alle vergelijkingen op
  teamaliassen om naar `UPPER(...)`, maar liet de index op `ruwetekstgenormaliseerd` op de kale kolom
  staan. Postgres kan zo'n index niet gebruiken voor een `UPPER()`-vergelijking, dus elke
  aliaszoekopdracht las de hele tabel. Gemeten op 60.000 rijen: 14,5 ms en 609 gelezen blokken vóór,
  0,05 ms en 6 blokken ná de fix. Bij de huidige omvang van de aliastabel is dat verschil niet
  merkbaar — de fix voorkomt dat het meegroeit met het aantal geleerde aliassen, en neemt
  schrijfoverhead weg die nergens voor diende.

### Changed
- **De AVG-uitleg in `SECURITY.md` en `README.md` klopte niet en is gecorrigeerd (#1203).** Er stond
  dat namen, e-mailadressen, telefoonnummers en geboortedatums van trainers en leiders "bijzondere
  gegevens" zijn; dat zijn het niet — het zijn gewone persoonsgegevens. Bijzondere categorieën
  (gezondheid, geloof, etniciteit en dergelijke) en strafrechtelijke gegevens worden in dit project
  helemaal niet verwerkt. Wél benoemd zijn nu de twee punten die het risico écht verhogen: het gaat
  deels om gegevens van kinderen, en vrije tekst in een e-mail kan toevallig iets over gezondheid
  bevatten. Daarnaast is de datalekprocedure vervangen door een stappenplan: de melding aan de
  Autoriteit Persoonsgegevens (waar mogelijk binnen 72 uur, tenzij een risico onwaarschijnlijk is)
  staat nu los van het informeren van de betrokkenen zelf (alleen bij hoog risico), met een
  risicobeoordeling, een aanwijsbare beslisser binnen het bestuur en de plicht elk incident vast te
  leggen — ook als er niet gemeld wordt.
- **Opschonen van de e-mailhistorie schaalt niet langer kwadratisch (#1211).** `planner.classificatiecorrectie`
  had geen index op de verwijzing `correctionverwerkingid`, terwijl de retentie-opschoning veel rijen
  tegelijk uit `planner.emailverwerking` verwijdert. Postgres moest daardoor per verwijderde rij de
  correctietabel volledig doorzoeken. Met de toegevoegde index blijft die opschoning ook bij een
  groeiende e-mailhistorie snel.
- **Index toegevoegd op `planner.geplandewedstrijden (veldnummer)` (#1211)** — goedkope verzekering
  op een tabel die per seizoen doorgroeit, zodat het verwijderen of opschonen van een veld later geen
  volledige scan van de planning vereist.
- **De overige negentien meldingen van Supabase's Performance Advisor zijn getoetst en bewust niet
  opgevolgd (#1211)** — onder meer zeven indexen die als "ongebruikt" gelden omdat de Sportlink Web
  Extension nog niet in productie draait, en de ontbrekende primaire sleutels op de staging- en
  historietabellen, die daar een bewuste ontwerpkeuze zijn. De onderbouwing per melding staat in
  `docs/ARCHITECTUUR-DATABASE-TIERS.md` §69, zodat een volgende advisor-run niet opnieuw dezelfde
  analyse vraagt en er geen index wordt verwijderd die juist nodig is.

### Security
- **Claude kan de Supabase-database nu rechtstreeks uitlezen om te controleren of alles goed gaat —
  alleen lezen, nooit wijzigen (#1222).** Naast de dagelijkse automatische controle (#1221) is er nu
  een handmatige controle `/supabase-check` die verder kijkt: behalve de adviezen van Supabase leest
  hij ook de logboeken van de afgelopen dag en de capaciteit van de database, en meldt alleen wat
  aandacht nodig heeft. De verbinding staat hard op alleen-lezen: wijzigingen aan de database blijven
  uitsluitend via de normale weg lopen, zodat de administratie van uitgevoerde databasewijzigingen
  niet stilzwijgend uit de pas kan gaan lopen. Gegevens uit logboeken worden altijd samengevat
  gerapporteerd, nooit herleidbaar tot een persoon. De instelling is optioneel: wie hem niet
  configureert, merkt niets en houdt de dagelijkse controle.
- **Supabase controleert nu elke dag zelf of er iets mis is met de database, en meldt het via een
  GitHub-issue (#1221).** Supabase draait continu twee controles op de database — één voor
  beveiliging, één voor prestaties — maar tot nu toe zag je die alleen als je zelf het dashboard
  opende. Bij #1198 kostte dat twaalf dagen: het probleem stond er, niemand keek. Elke ochtend om
  07:00 worden beide controles nu automatisch opgehaald. Is er iets nieuws op niveau "fout" of
  "waarschuwing", dan verschijnt er één issue met de bevindingen en wat eraan te doen is; is alles
  in orde, dan gebeurt er niets. Bekende, bewust geaccepteerde meldingen staan in een lijst in de
  repository — mét reden erbij, zodat later terug te lezen is waarom iets is goedgekeurd. Bij het
  in gebruik nemen bleek de database op dit moment **nul** meldingen op die twee niveaus te hebben.
- **De Security Scan draaide niet op pull requests naar `develop`, waardoor een bijdrage vanuit
  een fork nooit gescand werd én nooit kon worden gemerged (#1202).** De scan luisterde nog naar
  de branchnamen van vóór de overstap op `develop` als integratiebranch. Binnen deze repository
  viel dat niet op — daar leverde de push naar de branch toevallig dezelfde controle op — maar een
  fork heeft die push niet, dus de verplichte controle "Security Gate" verscheen daar simpelweg
  nooit. De scan luistert nu op pull requests naar zowel `main` als `develop`. Voor de beheerder
  betekent dit: bijdragen van buiten worden weer volledig op secrets, persoonsgegevens en
  kwetsbare pakketten gecontroleerd vóórdat ze gemerged kunnen worden.
- **De sleutel waarmee de club bij Sportlink inlogt kon in de foutlogboeken van de wedstrijdsync
  belanden (#1200).** Sportlink controleert wie gegevens opvraagt via een waarde in het webadres
  zelf, dus dat adres is net zo gevoelig als een wachtwoord. Ging het ophalen van de details van
  één wedstrijd mis, dan schreef de applicatie het volledige adres — inclusief die sleutel — weg
  in het foutlogboek, op beide databasevarianten. Dat gebeurt niet meer: het logboek noemt nu
  alleen nog het soort fout, het endpoint en de wedstrijdcode, wat voor het opsporen van een
  storing evenveel houvast geeft. Twee automatische controles houden dit zo: een regressietest per
  databasevariant en een controle in de bouwstraat die elke logregel met een webadres erin
  blokkeert. Beheerders die Application Insights gebruiken: laat de bewaarde logboeken eenmalig
  nakijken op deze sleutel en vervang hem bij twijfel — zie het issue voor de stappen.
- **Row-Level Security stond nergens aan op de Postgres-tier (Supabase) — Supabase's eigen
  Security Advisor meldde dit als CRITICAL (#1198).** Zonder RLS was elke tabel in `public`
  extern leesbaar/schrijfbaar/verwijderbaar via Supabase's automatische REST-API, ongeacht of de
  applicatie die ooit gebruikt — inclusief de tabel met Sportlink-servicetokens en de tabel met
  uitgesloten e-mailadressen. RLS staat nu aan op alle 29 toepassingstabellen, zonder policies:
  de applicatie verbindt via de tabeleigenaar-rol en merkt hier niets van.
- **Een Supabase-eigen functie (`public.rls_auto_enable()`, het vangnet dat RLS automatisch aanzet
  op elke nieuwe tabel) was voor iedereen aanroepbaar via de publieke API, ook zonder in te loggen
  (#1198, vervolg).** De functie en het bijbehorende vangnet blijven volledig werken — alleen de
  onbedoelde publieke aanroepbaarheid (zowel de algemene als de rechtstreekse toegang die Supabase
  standaard aan ingelogde en niet-ingelogde gebruikers geeft) is weggehaald.
- **De namen die verraden welke club deze installatie draait, stonden leesbaar in de publieke
  deploy-logs (#1204).** GitHub Actions drukt configuratiewaarden letterlijk in de joblog af, en
  bij een publieke repository is die log voor iedereen te lezen. Zes waarden — de naam en URL van
  de Function App, de hostname van de Admin GUI, het Entra tenant- en client-ID en de
  uitlog-URL — stonden daardoor open en bloot in elke deploy. Het zijn geen wachtwoorden, maar ze
  horen niet in een club-neutrale open-sourcerepo. Na deze wijziging kun je deze zes instellingen
  als **Secret** opslaan in plaats van als Variable, waarna ze in de publieke deploy-logs
  gemaskeerd worden als `***`. Laat je ze als Variable staan, dan blijft alles gewoon werken —
  ze blijven dan alleen leesbaar. Zie `docs/DEVELOPER-SETUP.md` §9.2 voor de stappen. Let op:
  logs van eerdere deploys veranderen hier niet door.
- **Het e-mailadres waar een database-uitvalmelding naartoe gaat, staat niet langer in het
  Function-log (#1201).** De dagelijkse database-uitvalmonitor schreef bij elke verstuurde melding
  het geconfigureerde postbusadres letterlijk in het log, en daarmee in Application Insights — terwijl
  het beveiligingsbeleid van dit project e-mailadressen daar expliciet van uitsluit. Het log vermeldt
  nu alleen nog dát er een melding is verstuurd en hoe lang de database al gepauzeerd stond; de
  melding zelf en de ontvanger ervan veranderen niet. Dezelfde soort lek is eerder bij de
  e-mailverwerking gedicht, zie issue #1143. Beheerders met Application Insights: het adres kan nog
  in reeds opgeslagen logregels staan tot die buiten de bewaartermijn vallen.
- **De beveiligingsregel dat elke databasetabel afgeschermd moet zijn, wordt nu automatisch
  gecontroleerd bij elke wijziging (#1220).** Die regel bestond al sinds #1198, maar leunde tot nu
  toe volledig op iemand die eraan dacht. Een nieuwe tabel die de afscherming miste, kwam door alle
  bestaande controles heen en werd pas ontdekt wanneer Supabase het in productie meldde — bij #1198
  duurde dat twaalf dagen. Twee controles draaien nu bij elke wijziging mee tegen een echte
  database: één die bevestigt dat elke tabel afgeschermd is, en één die Supabase's eigen
  databasecontroleur draait op de punten die vóór livegang te beoordelen zijn. Beide zijn
  aantoonbaar falend getest, niet alleen groen gezien.

## [3.4.3.0] — 2026-09-16

### Fixed
- **Een halve-veld-boeking (bijv. een vlaggen-/veteranenteam als "V+1") wordt nu correct als halve
  balk getoond in de Dagplanning en blokkeert niet langer onterecht het hele veld bij automatisch
  plannen (#1194).** Sportlink geeft een halve-veld-boeking door als toevoeging aan de bestaande
  veldnaam ("veld 3 A" in plaats van kaal "veld 3"), maar die informatie werd tot nu toe genegeerd
  bij het bepalen van de balkhoogte — die kwam uitsluitend uit de standaardinstelling van het team.
  Bij een team met "heel veld" als standaard die ad-hoc een halve boeking kreeg, tekende de balk
  daardoor te hoog en liep hij door in de rij van het volgende veld.
- **Een wedstrijd die bij Sportlink verdwijnt (geannuleerd of verwijderd), verdwijnt nu ook echt uit
  de planner en de Dagplanning-pagina (#1193).** Voorheen bleef zo'n wedstrijd voor altijd in de
  administratie staan omdat er geen opruimstap bestond na een sync — beheerders zagen dan een
  wedstrijd die intussen niet meer bestond. Elke sync markeert nu wedstrijden en teams die niet meer
  bij Sportlink voorkomen als verwijderd (binnen het venster dat die sync daadwerkelijk heeft
  opgehaald); de rij zelf blijft bewaard voor de geschiedenis, maar verschijnt niet meer in enig
  scherm of endpoint.

## [3.4.2.0] — 2026-09-16

### Security
- **De databaseverbinding controleert nu of het certificaat van de database echt van de provider
  komt (#1187).** Tot nu toe was het verkeer wel versleuteld, maar werd het certificaat niet
  gecontroleerd — wie het netwerkpad naar de database kon beïnvloeden, kon zich in theorie als die
  database voordoen. De productie-instelling staat nu op `verify-ca` met het meegeleverde
  CA-certificaat, waardoor alleen een certificaat van de provider nog geaccepteerd wordt.
- **De handleiding en de waarschuwing in de app schreven een instelling voor die de applicatie zou
  platleggen (#1187).** Beide adviseerden `verify-full`. Die modus controleert ook de hostnaam
  tegen het certificaat, en het database-endpoint levert een certificaat zonder hostnaamgegevens —
  waardoor de verbinding altijd geweigerd zou worden. Omdat de connectiegegevens bij het opstarten
  één keer worden gelezen, was élke databasetoegang uitgevallen: planner, beheer én de nachtelijke
  synchronisatie, niet alleen de statuspagina. Precies het incident van release v3.3.0.0. Het advies
  is nu `verify-ca`, en de waarschuwing legt bij die stand uit dat verder verhogen niet mogelijk is
  zolang het endpoint geen hostnaamgegevens in zijn certificaat opneemt.

### Fixed
- **Elke deploy liet een rode foutmelding achter van een controle die niet kón slagen (#1184).**
  De stap "planner endpoint database-check" riep een endpoint aan met alleen een function key,
  terwijl dat endpoint sinds de invoering van Easy Auth een beheerdersrol vereist. Het antwoord was
  dus altijd 401 — nog vóór de database werd aangeraakt — waarna de stap meldde dat de database
  onbereikbaar zou zijn. Dat zei niets over de database: ook bij een werkelijk uitgevallen database
  gaf deze controle precies hetzelfde resultaat. De melding werd genegeerd door de deploy zelf,
  maar stond wel bij elke release in beeld, en een waarschuwing die altijd rood staat leert
  iedereen om waarschuwingen te negeren. De databasecontrole gebeurt nu waar hij thuishoort — een
  expliciete controle op het statusveld van `/api/health` — en de oude stap controleert nu wat hij
  werkelijk meet: dat het planner-endpoint alleen voor beheerders toegankelijk is.

## [3.4.1.0] — 2026-09-16

### Fixed
- **De release-automatisering kon issues sluiten die niet in de release zaten (#1179).** Drie gaten
  in `close-released-issues.yml`, geen ervan zichtbaar bij een gewone PR omdat die workflow alleen
  op een release-tag draait. Ten eerste telde elk issuenummer ergens in een PR-titel mee, ook een
  kruisverwijzing in proza — een titel als "review epic #986" kon daarmee een epic meesluiten.
  Ten tweede telden ook níet-gemergede PR's mee, simpelweg omdat ze dezelfde commit bevatten;
  elke feature-branch vanaf `develop` droeg zo zijn issuenummers bij. Ten derde miste de sluitstap
  de epic-uitzondering die de zusterworkflow wél heeft, waardoor één opgeleverd deelissue een hele
  epic kon sluiten. Daarbovenop pikte de CHANGELOG-lezer ook nummers op uit voorbeeldtekst tussen
  backticks. En tot slot viel een overgeslagen epic stilzwijgend weg uit het vangnetrapport dat
  juist moet melden wat er ná een release nog op 'wacht op release' staat, en deed de PR-koppeling
  één API-aanroep per commit — genoeg om bij een allereerste release van een fork, waar geen
  vorige tag bestaat, halverwege op de uurlimiet te stranden en maar een deel van de issues te
  sluiten. Alles is verholpen en vastgelegd in de bestaande unittests, die bij elke PR draaien —
  de workflow zelf draait immers pas bij een release, en dan is de schade al aangericht.
- **De setup-instructies installeerden maar de helft van wat .NET 9 nodig heeft, waardoor twee
  testprojecten niet konden draaien (#1174).** `dotnet-install.sh --runtime dotnet` levert alleen
  `Microsoft.NETCore.App`, maar `FunctionApp.Tests` en `FunctionApp.Postgres.Tests` hebben ook
  `Microsoft.AspNetCore.App` op 9.x nodig. Zonder die tweede bouwen ze wel, maar breekt
  `dotnet test` af met "You must install or update .NET to run this application" — een melding die
  naar een ontbrekende SDK wijst in plaats van naar een ontbrekend gedeeld framework. De
  verificatiestap in dezelfde handleiding controleerde bovendien alleen op het eerste framework en
  gaf dus groen licht terwijl het niet werkte. Alle zes de plekken waar deze installatie wordt
  beschreven noemen nu beide frameworks, en de controlestap vraagt om beide. In CI was dit
  onzichtbaar omdat `actions/setup-dotnet` ze allebei installeert.
- **De git-hooks blokkeerden commits en pushes op ongevaarlijke code, waardoor `--no-verify` de
  enige uitweg was (#1172).** De secrets-scan keek naar elk gestaged bestand in zijn geheel in
  plaats van naar de wijziging, en sloeg daardoor aan op bestaande, onschuldige regels in bestanden
  die je alleen maar aanraakte. Twee vormen kwamen structureel voor: een wachtwoord dat via een
  variabele wordt doorgegeven (`PGPASSWORD=$Password` — juist het veilige patroon dat dit project
  voorschrijft, want zo staat het wachtwoord niet in de processenlijst), en een synthetische
  wedstrijdcode van negen cijfers die het BSN-patroon raakte. Beide zijn nu vrijgesteld. Dat is
  géén verzwakking van de scan maar een versterking: `--no-verify` schakelt de controle uit voor
  álle bestanden in een commit, en dat was precies waar dit toe dwong. Een letterlijk wachtwoord
  blijft blokkeren, en van het testdata-bereik is alleen die ene bestaande waarde vrijgesteld, niet
  het bereik.
- **De dev-scripts zagen op macOS nooit een draaiende service, en `Test-App.ps1` meldde daardoor
  ten onrechte dat alles goed was (#1171).** `Test-PortListening` gebruikte
  `GetActiveTcpListeners()` uit de .NET BCL, en die geeft op macOS alleen de listeners van het
  eigen proces terug — alles wat een ander proces opent, zoals Azurite en de FunctionApp, is er
  onzichtbaar. Gevolg: `Start-Debug.ps1` dacht dat Azurite niet draaide, startte
  een tweede die niet kon binden, wachtte 30 seconden op een listener die het nooit zou zien en
  startte FunctionApp en BlazorAdmin daarna helemaal niet meer. Kwalijker nog: `Test-App.ps1` sloeg
  zijn API- en Blazor-controles stilzwijgend over terwijl beide services gewoon draaiden, en sloot
  daarna af met "Geslaagd" — een groene run bewees op macOS dus niets over de endpoints of de GUI.
  De functie gebruikt op macOS nu `lsof`, net als `Get-PortOwnerId` al deed; Windows en Linux
  houden het bestaande pad. Er draait vanaf nu een CI-test die de detectie tegen een echte socket
  in een ander proces houdt, zodat deze fout niet opnieuw jarenlang onopgemerkt kan blijven. Ontbreekt `lsof`, dan volgt er nu een expliciete waarschuwing in plaats van een stil
  verkeerd antwoord. Dit corrigeert de claim bij #800 dat poortdetectie via een cross-platform
  .NET-API zou lopen.
- **Issues bleven na een release onterecht op 'wacht op release' staan als de commit-message of de
  CHANGELOG-vermelding het issuenummer niet in het verwachte format bevatte (#1168).** Twee gaten:
  een commit-titel met meerdere issues (`feat(#990, #1017): ...`) werd niet herkend, en een
  handmatig herschreven squash-commit-message kon de issue-referentie helemaal verliezen (zoals bij
  #1013, waar `fix(#1013): ...` bij het mergen `fix: ... (#1014)` werd — het PR-nummer, niet het
  issuenummer). `close-released-issues.yml` leest nu ook de titel/body van elke gemergede PR
  rechtstreeks, die informatie verandert niet mee met een herschreven commit-message. Daarnaast
  bleek epic #986 het label `epic` te missen, waardoor de bestaande epic-uitzondering niet gold en
  het issue permanent op 'wacht op release' bleef staan; #986/#1013/#1017 zijn handmatig
  gecorrigeerd.
- **Seizoensgrenzen en zonsondergangstijden werden niet meer uit de database gelezen na de
  Npgsql-upgrade (#1170).** Npgsql 10 geeft een `DATE`- en een `TIME`-kolom voortaan als `DateOnly`
  respectievelijk `TimeOnly` terug in plaats van als `DateTime`/`TimeSpan`. Vier plekken in de
  Postgres-tier tastten het resultaat nog op het oude type af en vielen daardoor stilzwijgend terug
  op "niets gevonden": de einddatum van het seizoen, de begin- en einddatum die het
  synchronisatievenster bepalen, en de zonsondergangstijd waarop de veldplanning de laatste
  wedstrijd van de dag afknijpt. Zichtbaar gevolg zou zijn geweest: de synchronisatie haalt een
  vast venster van 30 weken op in plaats van het echte seizoen, en de planner rekent met de
  berekende zonsondergang in plaats van de opgeslagen waarde. Alle vier zijn hersteld en er staan nu
  regressietests op, want drie ervan hadden geen enkele testdekking en faalden zonder foutmelding.

### Changed
- **Assertiebibliotheek in de testprojecten van FluentAssertions naar AwesomeAssertions
  (#1170).** FluentAssertions 8 is van Apache-2.0 overgestapt op de Xceed Community License, die
  alleen niet-commercieel gebruik toestaat en gebruik "by or for an organisation ... that charges
  fees or earns revenues" expliciet uitsluit. Omdat deze repository publiek is en bedoeld om door
  verenigingen te worden geforkt, zou die licentie ook voor elke forkende club gaan gelden.
  AwesomeAssertions is de Apache-2.0 community-fork met dezelfde assertie-API. Alleen testcode
  raakt hierdoor gewijzigd; niets aan de applicatie zelf verandert.
- **Afhankelijkheden bijgewerkt (#1170)** — Npgsql 9.0.3 → 10.0.3, Microsoft.NET.Test.Sdk
  17.12.0 → 18.10.0, coverlet.collector 6.0.3 → 10.0.1 en Microsoft.Playwright 1.49.0 → 1.62.0.
  Dit consolideert de Dependabot-PR's #1163 tot en met #1167, die alle vijf hetzelfde bestand
  wijzigden en daardoor niet los van elkaar te mergen waren.

## [3.4.0.0] — 2026-09-14

### Added
- **Handmatige Sportlink-synchronisatie is nu een echte achtergrondjob in plaats van
  fire-and-forget (#1138, #415).** `POST /beheer/sync/trigger` schrijft een jobstatus weg en zet
  een bericht op een Storage Queue (dezelfde `AzureWebJobsStorage`-opslag die de Functions-host al
  vereist — geen nieuwe Azure-resource) in plaats van de sync op de achtergrond te starten zonder
  enige garantie dat hij ook echt loopt. Een crash van de host tussen starten en verwerken liet de
  sync voorheen spoorloos verdwijnen; nu blijft het bericht op de queue staan totdat het is
  verwerkt. De Instellingen-pagina toont nu een echte melding bij een mislukte sync in plaats van
  na 10 minuten stilzwijgend te stoppen.
- **Op de Postgres-tier stuurt de e-mailverwerking nu ook de KNVB-speeldagenkalender mee bij een
  herplanverzoek van de tegenstander zonder concrete nieuwe datum (#1141).** De AI zegt in dat geval
  geen nieuwe datum toe — dat stemt de begeleiding van het eigen team eerst af — maar het antwoord
  noemt nu wel een paar zaterdagen waarop het team volgens het huidige programma nog vrij is, met
  de begeleiding in BCC en de KNVB-speeldagenkalender-PDF als bijlage, precies zoals op de
  SQL Server-tier. Ontbreekt de ingestelde KNVB-regio, of staat de bijlage-optie uit, dan blijft het
  bestaande herplan-antwoord gewoon werken.
- **Op de Postgres-tier herkent de e-mailverwerking nu ook het eigen team via de genoemde
  tegenstander (#1139).** Kent een binnenkomend beschikbaarheidsverzoek het eigen team niet, maar
  wordt er wel een tegenstander genoemd, dan zoekt de e-mailverwerking eerst de wedstrijd via die
  tegenstander op (op de genoemde datum, en anders zonder datumfilter) om alsnog het eigen team af
  te leiden — hetzelfde gedrag dat op de SQL Server-tier al bestond.
- **Oefenwedstrijd aanmaken: snelle invoer zonder Sportlink-picklists (#1116).** Het formulier
  vraagt nu alleen nog datum, aanvangstijd, duur, eigen team, tegenstander en veld. Team en veld zijn
  keuzelijsten uit de eigen database (dezelfde bron als de andere schermen); de knop "Picklists
  laden", het locatieveld en de vrije ID-velden zijn weg. De locatie is altijd de eigen accommodatie
  uit de instellingen, en de leeftijdscategorie volgt uit het gekozen team. Na het (gesimuleerde)
  aanmaken toont het scherm precies welke Sportlink-gegevens de server heeft afgeleid en wat er
  niet gevonden is. De aanroep naar Sportlink blijft gesimuleerd totdat een mens die live heeft
  bevestigd (zie #997).
- **Wijzigingsverzoeken-scherm toont nu de wedstrijd, een duidelijke status en een filter (#1111).**
  Bij elk verzoek van een tegenstander staan wedstrijdnummer, thuis- en uitteam, datum, tijd en
  accommodatie uit de eigen wedstrijdgegevens, met een statusicoon (openstaand, goedgekeurd,
  afgewezen, ingetrokken) in plaats van een ruwe code. Een statusfilter toont standaard alleen
  openstaande verzoeken, en goed-/afkeuren gaat via compacte icoonknoppen — de toelichting bij
  afwijzen blijft verplicht. Ontbreekt de wedstrijdcontext bij een verzoek, dan is die wedstrijd nog
  niet gekoppeld; het verzoek blijft gewoon zichtbaar.
- **Sportlink Web Extension: dry-run-modus, standaard AAN (#998).** Elke kleedkamer-/veldwijziging
  en elk goed-/afgekeurd wijzigingsverzoek wordt nu standaard alleen gesimuleerd: de aanroep naar
  Sportlink wordt overgeslagen en het resultaat wordt gelogd in de audit als "DryRun". Een
  beheerder zet dit bewust uit via een nieuwe schakelaar op Instellingen, pas nadat de rol-koppeling
  en de nieuwe statussectie gecontroleerd zijn.
- **Statussectie Sportlink Web Extension op Instellingen (#998).** Toont in één oogopslag of de
  extension aan staat, of dry-run actief is, of uitgaande integraties zijn toegestaan, de
  koppelingsstatus per rol, de laatste mutatiefout en de laatste contract-check. Een knop "Nu live
  controleren" doet — uitsluitend op expliciete klik — één echte tokenverversing en één leesaanroep.
- **Dagelijkse contract-check voor de Sportlink-koppeling (#998).** Een timer controleert elke
  ochtend of de vorm van Sportlinks wedstrijdrespons nog klopt met wat deze app verwacht, zodat een
  stille Sportlink-release vroeg opvalt in plaats van pas bij een mislukte mutatie. Bij een
  afwijking gaat er — hooguit één keer per 24 uur — een noodmail uit via het bestaande
  e-mailverzendpad.
- **Guardrails uitgebreid: afgelaste en concept-wedstrijden worden altijd geblokkeerd (#998).** Naast
  de bestaande "alleen thuiswedstrijden"-regel wijst de app nu ook elke kleedkamer-/veldwijziging af
  op een wedstrijd die is afgelast of nog een concept is.
- **Uitgebreide audit-logging voor Sportlink-mutaties (#998).** Naast de taakstatus legt de audit nu
  ook de wedstrijdstatus, of de wedstrijd is afgelast/nog concept, en de accommodatiegegevens vast —
  bedoeld om een seizoen aan echte gebruiksdata te verzamelen.
- **Officials toewijzen vanuit Dagplanning (#994) — scaffolding, altijd gesimuleerd.** Een
  beheerder kan voortaan per positie (scheidsrechter, AR1, AR2) een relatiecode/persoons-ID
  invullen en toewijzen; validatiemeldingen van Sportlink worden per official getoond. Dit pad
  stuurt bewust NOOIT een echte aanroep naar Sportlink — het endpoint en de requestbody zijn nog
  niet met een netwerktrace bevestigd, dus de actie blijft een simulatie totdat dat wél gebeurd is,
  ongeacht de dry-run-instelling van de club. Geen zoekfunctie op officials en geen namen in beeld
  (alleen wat de beheerder zelf intikt).
- **Nieuwe, harde code-lock voor nog-onbevestigde Sportlink-mutaties (`forceDryRun`, onderdeel van
  #994).** Naast de bestaande dry-run-instelling (voor bevestigde mutaties, per club uit te zetten)
  bestaat er nu een tweede vergrendeling die uitsluitend door een toekomstige codewijziging kan
  worden opgeheven — nooit door een instelling. Gedeelde infrastructuur, ook gebruikt door de
  volgende officials-gerelateerde issues.
- **Wijzigingsverzoek datum/tijd/accommodatie vanuit Dagplanning (#995) — scaffolding, alleen
  validatiestap, altijd gesimuleerd.** Een beheerder kan voortaan bij een thuiswedstrijd een nieuwe
  datum, starttijd en/of accommodatie invullen met een verplichte toelichting; Sportlinks
  validatiemeldingen worden letterlijk getoond. Dit is bewust **uitsluitend stap 1** (valideren) van
  Sportlinks tweestaps flow — de bevestigingsstap (die de tegenstander een goedkeuringsverzoek
  stuurt) is niet gebouwd: geen endpoint, geen knop. De aanroep naar Sportlink blijft daarom altijd
  een simulatie, ongeacht de dry-run-instelling van de club, totdat een mens de requestbody en de
  bevestigingsvlag live heeft vastgesteld — dit is de enige mutatie in de Sportlink Web Extension
  die een echte tegenstander raakt.
- **Oefenwedstrijd aanmaken vanuit de webapp (#997) — scaffolding, altijd gesimuleerd.** Een nieuwe
  pagina "Oefenwedstrijd aanmaken" laat een beheerder datum/tijd, duur, leeftijdscategorie,
  omschrijving, team en locatie invullen; teams en locaties komen — op expliciete klik ("Picklists
  laden") — rechtstreeks uit Sportlink. Dit pad stuurt bewust NOOIT een echte aanroep naar
  Sportlink: net als bij #994 zijn het endpoint en de volledige requestbody nog niet met een
  netwerktrace bevestigd, dus de aanmaak blijft een simulatie totdat dat wél gebeurd is. Verwijderen
  en het vastleggen van een uitslag zijn in deze ronde bewust niet gebouwd.
- **CA-certificaat van de databaseprovider zit nu in het deploy-pakket, en de smoke test bewaakt
  de effectieve TLS-modus (#1096).** `FunctionApp.Postgres/prod-ca-2021.crt` (Supabase Root 2021
  CA, geldig t/m 2031-04-26) wordt meegekopieerd naar het publish-pakket, zodat `sslrootcert` in
  `POSTGRES_CONNECTION_STRING` naar een pad binnen het pakket kan wijzen — nodig omdat Supabase
  een eigen CA gebruikt (zie Security-post hieronder en `docs/ARCHITECTUUR-DATABASE-TIERS.md` §50).
  De smoke test na een deploy leest voortaan ook `tlsWarning` uit `/api/health` en meldt die als
  `::warning::`, dezelfde behandeling als `pendingMigrations`/`schemaWarning` — nooit een
  deploy-blokkade, want de verbinding blijft functioneren (fail-open sinds #1095).

### Changed
- **Pakketversies (NuGet) voor alle projecten nu centraal beheerd, geen restore-waarschuwing meer
  op de AI-koppeling (#1129).** Beide Function App-tiers gebruikten net iets andere versies van de
  AI-adapter en het onderliggende OpenAI-pakket, wat bij elke build een NuGet-waarschuwing gaf
  (`NU1608`, verder onschadelijk maar wel ruis in de build-log). Alle pakketversies staan nu op één
  plek (`Directory.Packages.props`), zodat de twee tiers en de testprojecten niet meer uit de pas
  kunnen lopen. Geen zichtbare wijziging voor de beheerder.
- **Sportlink Web Extension: schermen en server-code opgeschoond na een volledige review (#1122).**
  Het Sportlink-paneel in Dagplanning is een eigen, herbruikbaar onderdeel geworden; de logica van
  de vier extensie-schermen staat los van de opmaak (code-behind), zodat schermen en gedrag apart
  te onderhouden zijn. Op de server delen alle Sportlink-endpoints en -timers nu één set
  controles (extensie aan? uitgaand verkeer toegestaan? koppeling geldig?) en één audit-afronding,
  in plaats van zes kopieën. De menu-items "Wijzigingsverzoeken" en "Oefenwedstrijd aanmaken" zijn
  alleen zichtbaar als de extensie aan staat, net als de Sportlink-kolom in Dagplanning. Nieuwe
  migratie 018 voegt twee indexen toe op de PublicMatchId-cache. Geen functionele wijziging voor
  de gebruiker buiten het menu.
- **Onderhoud: de feedbackwidget en de SSRF-bescherming van de thema-extractor delen nu één
  implementatie tussen beide database-tiers in plaats van twee bijna-identieke kopieën (#1130).**
  Geen zichtbaar effect voor beheerders — zelfde gedrag, dezelfde foutmeldingen, dezelfde
  rate-limiting.
- **Databasemigraties gaan nu automatisch mee bij elke release, vóór de nieuwe code live gaat
  (#1093).** Op de Postgres-tier moest een beheerder na elke release met een nieuw migratiebestand
  zelf de migraties toepassen; werd dat vergeten, dan draaide de nieuwe versie tegen een verouderd
  schema — de oorzaak van beide storingen direct na de release van 12 september. De deploy-pipeline
  heeft nu een eigen migratiestap voor Postgres die vóór het publiceren van de code draait; de code
  gaat pas live als het schema klopt. De controle na de deploy behandelt openstaande migraties
  voortaan als fout in plaats van als waarschuwing. De migratiestappen voor SQL Server draaien
  alleen nog als die tier daadwerkelijk in gebruik is. Eenmalige actie voor de beheerder: het
  GitHub-secret `POSTGRES_CONNECTION_STRING` instellen — zonder dat secret weigert de deploy
  bewust.

### Fixed
- **Commits aan `FunctionApp/Program.cs` werden op macOS geblokkeerd door de pre-commit
  PII-scan (#1156).** Een lokale variabelenaam voor de opslagverbinding matchte het
  secret-patroon in de hook, ook al ging het om een identifier en geen echte waarde. Hernoemd
  naar `storageVerbinding`, net als eerder al gebeurde in de Postgres-tier.
- **CI-shellscripts draaien nu ook lokaal op macOS (#1155).** De drie guards voor padcasing,
  Postgres-tabeldekking en -kolomdekking gebruikten bash-4-constructies en PCRE-grep en faalden op
  de standaard macOS-bash; ze zijn herschreven naar bash-3.2- en POSIX-constructies en geven op
  macOS en de Linux-CI-runner aantoonbaar hetzelfde resultaat, ook bij een opzettelijke fout.
- **Dagplanning crashte bij een wedstrijd die na 23:00 eindigt (#1128).** De tijd-as van de
  planningsbalk liep dan tot 24:00, en die waarde bestond niet als tijdstip — de pagina gaf een
  foutmelding. Het uur-label wordt nu rechtstreeks als tekst opgebouwd.
- **Ontvangeradres van de contract-check-noodmail wordt niet meer gelogd (#1137).** Het functielog
  meldt alleen nog dát de mail is verstuurd, conform het beleid om nooit e-mailadressen te loggen.
- **Dry-run stond in één codepad "uit" zolang de instellingen nog niet geladen waren (#1122).** Het
  statuspaneel toonde "dry-run actief" terwijl een bevestigde Sportlink-mutatie (kleedkamers, veld,
  goed-/afkeuren van een wijzigingsverzoek) in die toestand écht verstuurd zou worden. Beide plekken
  hanteren nu dezelfde regel: alles behalve een expliciet uitgezette dry-run is dry-run.
- **Een mislukte teambegeleiding-import wiste voorheen de vorige, geldige lijst (#1131).** Op de
  SQL Server-tier verwijderde de import eerst de bestaande begeleiders van de club en probeerde
  daarna pas de nieuwe rijen in te voegen; faalde die insert (bijvoorbeeld door een teamnaam die
  te lang is voor de databasekolom), dan bleef de tabel leeg — de vorige import was onherstelbaar
  weg. Elke rij wordt nu eerst tegen de kolomlengtes gecontroleerd; bij een overtreding meldt de
  import direct welke rij en kolom het probleem is en verandert er niets aan de database. Is de
  CSV wel geldig, dan lopen het verwijderen van de oude rijen, het invoegen van de nieuwe en de
  audit-regel voortaan in één geheel: bij een onverwachte fout gaat alles terug, nooit een halve
  vervanging.
- **Twee gelijktijdige teambegeleiding-imports voor dezelfde club konden op de Postgres-tier
  allebei blijven staan in plaats van dat de laatste de vorige volledig vervangt (#1132).** Een
  import wacht nu op een eventuele andere, nog lopende import voor diezelfde club voordat hij de
  oude rijen verwijdert, zodat het eindresultaat altijd precies één complete, samenhangende lijst
  is.
- **Een instelling die naar "leeg" wordt gezet, geldt nu ook direct als leeg (#1135).** Op de
  Postgres-tier bleef een instelling (bijvoorbeeld de accommodatienaam) na het wissen ervan tot de
  eerstvolgende herstart nog de oude waarde tonen, omdat een geslaagde herlaad een gewiste waarde
  niet meenam. Een herlaad ververst de instellingen nu altijd volledig, inclusief gewiste velden.
- **Wedstrijdslot bevestigen accepteerde overlappende reserveringen en een duur van 0 minuten
  (#1134).** `POST /api/planner/bevestig` sloeg de gekozen datum/tijd voorheen op zonder enige
  controle: twee volledige-veldreserveringen die elkaar overlapten (bijv. 10:00–12:00 en
  10:30–12:30 op hetzelfde veld) kregen allebei een bevestiging, en een duur van 0 minuten gaf
  stilzwijgend een lege reservering. Het endpoint controleert nu vóór opslag of de duur positief
  en zinnig is, en toetst de aanvraag atomair tegen de bestaande bezetting — met dezelfde
  volledig-vs-gedeeld-veld-regel als de beschikbaarheidscheck. Een overlappend interval geeft nu
  een duidelijke foutmelding met de botsende reservering; twee reserveringen die elkaar precies
  aanraken (bijv. 10:00–11:00 gevolgd door 11:00–12:00) blijven gewoon mogelijk. Gefixt op beide
  databasetiers.
- **De applicatie werkt weer na de release van 12 september (#1095).** Direct na v3.3.0.0 gaf de
  productie-omgeving aanhoudend "service unavailable": geen planner, geen beheerschermen, geen
  nachtelijke synchronisatie. Oorzaak was een beveiligingsaanscherping uit dezelfde release
  (#1004) die de databaseverbinding weigerde zodra de connectiestring geen volledige
  certificaatvalidatie (`sslmode=verify-full`) voorschreef — en de bestaande productie-instelling
  deed dat niet. De verbinding wordt nu weer opgezet zoals vóór de release (versleuteld, `Require`),
  en de onvolledige TLS-configuratie is voortaan zichtbaar in `/api/health` (`tlsMode`,
  `tlsWarning`) en in het functielog in plaats van dat de applicatie erop uitvalt. Een expliciete
  keuze voor onversleuteld verkeer naar een externe database blijft geweigerd.
- **Beheerschermen werken weer; "laden..." eindigde in "Ophalen mislukt" (#1098).** Direct na de
  hotfix voor #1095 bleef elk beheerscherm ±15 seconden op "laden..." staan en eindigde daarna in
  `HTTP 500: Ophalen mislukt`. Oorzaak: release v3.3.0.0 verwacht een databasekolom uit
  migratie `012_sportlink_extension.sql` (de schakelaar voor de Sportlink Web Extension), maar
  Postgres-migraties worden op productie niet automatisch toegepast — dat is een handmatige stap
  die bij deze release niet was gedaan. Het laden van de clubinstellingen struikelde daardoor en
  werd aangezien voor een onbereikbare database. De instellingen laden nu ook zonder die kolom
  (de extensie geldt dan als uitgeschakeld, precies de standaardwaarde van de migratie), en
  `/api/health` toont voortaan `pendingMigrations` (welke migraties de database nog mist) en
  `schemaWarning`. Een vervolgwijziging laat de smoke test na een productie-deploy op diezelfde
  velden controleren in plaats van alleen op een 200 (zie issue #1098). Het toepassen van de
  openstaande migraties blijft een actie van de beheerder — zie
  `docs/ARCHITECTUUR-DATABASE-TIERS.md` §55.
- **Databasemigraties blokkeren niet meer op een verschil in regeleindes tussen Windows en
  macOS/Linux (#1112).** De controle die bewaakt dat een al toegepast migratiebestand niet achteraf
  is gewijzigd, sloeg ook aan als hetzelfde bestand op een ander platform met andere regeleindes
  was uitgelezen — en blokkeerde dan alle volgende migraties. De controle kijkt nu door regeleindes
  heen. Een database die eerder vanaf Windows is gemigreerd wordt bij de eerstvolgende
  migratieronde éénmalig gecorrigeerd, met een melding in het log; een écht gewijzigd bestand wordt
  nog steeds geweigerd.
- **Een time-out bij het versturen van een automatisch antwoord kon een tweede antwoord op
  dezelfde e-mail opleveren (#1133).** Bij elke fout tijdens het versturen — ook een time-out,
  onderbreking of verbindingsverlies waarbij het antwoord mogelijk al wél is aangekomen — werd de
  bescherming tegen een dubbel antwoord ten onrechte opgeheven, waarna de eerstvolgende controle
  het bericht opnieuw beantwoordde. Alleen een duidelijke afwijzing door de mailserver (bijv. een
  ongeldig adres) telt voortaan als "er is niets verstuurd" en mag een nieuwe poging toestaan; bij
  elke andere fout blijft de bescherming staan en wordt het bericht direct klaargezet voor
  handmatige beoordeling in het e-mail-log, zodat er nooit een tweede antwoord de deur uit gaat.
  Werkt op beide database-tiers.
- **Op de Postgres-tier vindt "wie is de begeleider van dit team?" nu ook echt een begeleider
  (#1140).** Een vraag naar het teamcontact via e-mail meldde op deze tier altijd "geen begeleider
  gevonden", ook als die er wel was. De opzoeking in de begeleidingsgegevens werkt nu hetzelfde als
  op de SQL Server-tier, inclusief het herkennen van een team in zowel de lokale schrijfwijze
  ("JO13-1") als de KNVB-schrijfwijze. De interne herplanverzoek- en teamcontact-notificaties
  spreken de begeleider daardoor ook weer bij naam aan in plaats van met een algemene aanhef.

### Security
- **Sportlink-foutmeldingen worden niet meer letterlijk gelogd (#1122).** Bij een mislukte
  Sportlink-aanroep kwam in twee gevallen de volledige antwoordtekst in het functielog; die kan
  wedstrijd- en teamgegevens bevatten. Nu wordt alleen de HTTP-status gelogd, zoals elders al gold.
- **De club-schakelaar in de aanroep (`X-Club-Code`) wordt op vorm gecontroleerd (#1122).** Alleen
  een waarde van maximaal 20 tekens uit letters, cijfers, `-` en `_` wordt als clubcode gebruikt;
  anders geldt de primaire club. Dit was al geen autorisatiegrens (zie deployment-model), maar
  voorkomt vervuiling van metadata met willekeurige tekst.
- **Het type in het feedbackformulier kan geen persoonsgegevens meer stiekem naar de AI-provider
  sturen (#1127).** Het "Wat wil je melden?"-veld accepteerde server-side elke tekst, terwijl die
  tekst ongefilterd in de AI-prompt terechtkwam vóórdat de bestaande privacy-controle ernaar keek.
  Het veld wordt nu eerst tegen de vaste keuzes van het formulier gevalideerd; een afwijkende waarde
  wordt meteen afgewezen, zonder dat er een AI- of GitHub-aanroep plaatsvindt. Geldt voor beide
  database-tiers.
- **Volledige certificaatvalidatie op de databaseverbinding: bouwstenen en certificaat klaar,
  productie-cutover volgt apart (#1096, vervolg op #1004/#1095).** Supabase gebruikt een eigen CA,
  zodat `verify-full` alleen werkt met het meegeleverde CA-certificaat (`sslrootcert`) — anders dan
  de documentatie bij #1004 aannam. Deze release bundelt dat certificaat en voegt de CI-bewaking
  toe; `POSTGRES_CONNECTION_STRING` in productie omzetten naar `verify-full` blijft een bewuste,
  handmatige operatorstap ná deze release (zie cutover-runbook §49 stap 4) — tot die tijd blijft
  `tlsWarning` in `/api/health` het signaal dat dit nog openstaat.
- **Bewaartermijn voor het Sportlink-mutatielog (#1114).** Het log dat elke wijziging vastlegt die
  deze app in Sportlink Club doorvoert (inclusief wie de actie startte) bleef tot nu onbeperkt
  staan. Een maandelijkse opschoning verwijdert voortaan rijen ouder dan de ingestelde bewaartermijn
  (standaard 365 dagen — een uitgangspunt dat de beheerder als verantwoordelijke voor
  persoonsgegevens zelf vaststelt en zonder nieuwe versie kan aanpassen). Werkt op beide
  database-tiers.
- **Teambegeleiding: een trage teamwissel kon de contactgegevens van het verkeerde team tonen
  en versturen (#1136).** Wie snel na elkaar twee teams selecteerde in het scherm
  Teambegeleiding, kon in bepaalde gevallen zien dat het tweede team geselecteerd stond, terwijl de
  getoonde contacten en ontvangers nog van het eerste team waren — met als risico dat een
  doorgestuurde vraag bij de begeleiding van het verkeerde team terechtkwam. Een teamwissel
  overschrijft de getoonde contacten nu direct, en het resultaat van een oudere, nog lopende
  opzoeking wordt genegeerd zodra een nieuwere teamselectie is gestart.
- **De dependency-scan controleert nu daadwerkelijk NuGet-pakketten, inclusief transitieve
  afhankelijkheden (#1126).** De scan draaide eerder op de kale broncode zonder herstel, waardoor
  Trivy structureel niets kon lezen (0 gescande manifesten) en de beveiligingspoort groen bleef
  zonder ooit een pakket te controleren. De job herstelt nu eerst elk project met een lock-bestand
  (niet gecommit) en faalt voortaan expliciet als dat herstel onvolledig is, of als de scan
  achteraf alsnog 0 manifesten blijkt te hebben gecontroleerd.
- **Het mailboxadres verschijnt niet langer in de logs bij een noodmail (#1143).** Op beide
  database-tiers logde een geslaagde noodmail (bij een database-uitval of een OpenAI-quotalimiet)
  het volledige e-mailadres van de mailbox. De logregel bevat voortaan alleen een niet-persoonlijke
  gebeurtenis-identifier; het adres zelf komt nergens meer in een logregel terecht.

## [3.3.0.0] — 2026-09-12

### Fixed
- **Uitslagen van gespeelde wedstrijden worden weer verwerkt, en "Laatste sync" loopt weer bij (#1077).**
  Sinds de overgang naar de nieuwe database faalde elke nachtelijke synchronisatie op het onderdeel
  dat uitslagen van de voorgaande twee weken ophaalt. Daardoor konden scores ontbreken en bleef de
  datum bij "Laatste sync" op 4 september staan, terwijl de synchronisatie zelf wél elke nacht liep
  en teams, programma en wedstrijddetails gewoon bijwerkte.
- **De testsuite draait weer na het opzetten van een lokale ontwikkeldatabase (#1080).** Het
  seed-script voor de lokale placeholder-club claimde veldnummers die de testsuite zelf gebruikt,
  waardoor zes tests faalden zodra iemand de setupinstructies had gevolgd. Veldnummers zijn in dit
  schema globaal uniek over clubs heen; de seed en de betrokken test houden nu allebei een
  gereserveerd bereik aan, net als alle andere clubs.
- **Database-updates kunnen weer worden toegepast (#1062).** Een eerdere wijziging paste een al
  uitgevoerd migratiebestand achteraf aan. De migratielus bewaakt dat bewust en weigerde daarna
  élke volgende update, ook de nieuwe. Het bestand staat terug in zijn oorspronkelijke vorm en de
  bedoelde wijziging is verplaatst naar een nieuwe migratie, die op beide uitgangssituaties werkt.

### Changed
- **Documentatie over de .NET-versie en het Flex Consumption-plan gecorrigeerd (#1066).** De
  projectdocumentatie stelde dat het Flex Consumption-plan geen gratis tier heeft. Dat klopt niet:
  Flex heeft wél een maandelijks gratis tegoed, alleen een kleiner dan het huidige Consumption-plan
  (250.000 executies + 100.000 GB-s per subscription, tegenover 1 miljoen + 400.000). Die onjuiste
  regel stond de afweging over de aanstaande migratie in de weg. Daarnaast beschreef de
  documentatie `net9.0` als een permanente eindsituatie, terwijl .NET 9 op 10 november 2026 uit
  support gaat en de laatste .NET-versie is die het Linux Consumption-plan krijgt. Beide claims
  staan nu correct beschreven, inclusief de einddatum en de verwijzing naar het migratie-epic; zie
  issue #1063. Ook gecorrigeerd: het beschreven upgradepad suggereerde dat een bestaande app met
  `az functionapp update --plan` naar Flex om te zetten is — dat kan niet, er moet een nieuwe app
  komen. `AGENTS.md` is meegenomen omdat dat bestand dezelfde regels bevat als `CLAUDE.md`.
- **De lokale ontwikkelomgeving draait voortaan standaard op dezelfde database als productie (#1060).**
  `docker compose up -d` start nu Postgres in plaats van SQL Server, en `Start-Debug.ps1` en
  `Test-App.ps1` kiezen met een nieuwe `-Tier`-parameter (standaard `Postgres`) automatisch het
  bijbehorende functieproject, de bijbehorende `local.settings.json` en de bijbehorende
  schemacontrole. Tot nu toe verifieerde de dagelijkse ontwikkellus de tier die sinds de
  productiecutover níet meer wordt uitgerold — precies hoe een niet-werkende e-mailverwerking
  dagenlang onopgemerkt kon blijven. De SQL Server-tier blijft volledig ondersteund via
  `docker compose --profile sqlserver up -d` en `-Tier SqlServer`.
- **De lokale Postgres-versie volgt nu de gehoste hoofdversie (#1060).** Lokale container, zelftest
  en CI draaien `postgres:17` in plaats van `postgres:16`; een migratie die tegen een andere
  hoofdversie slaagt, bewijst niets over de database die er werkelijk toe doet.

### Added
- **Een mislukte synchronisatie is nu zichtbaar in plaats van stil (#1081).** De nachtelijke
  synchronisatie rapporteerde tot nu toe "geslaagd" ook wanneer er niets was bijgewerkt — precies
  waarom een storing acht dagen onopgemerkt bleef. Een run met mislukte onderdelen wordt nu als
  mislukt gemeld, en `/api/health` toont wanneer er voor het laatst succesvol is gesynchroniseerd
  en of dat te lang geleden is. Op een ontwikkelmachine, waar geen synchronisatie hoort te draaien,
  verandert er niets.
- **Startscript waarschuwt nu wanneer de applicatie draait maar onbruikbaar is (#1060).**
  `Start-Debug.ps1` leest `status` en `settingsLoaded` uit `/api/health` en controleert of de
  gestarte functiehost ook echt de gevraagde tier is. Een verse database zonder primaire club gaf
  eerder "FunctionApp OK", terwijl elk beheerscherm een foutmelding gaf.
- **Demoteams en -wedstrijden in één handeling op een lokale Postgres-database (#1060).**
  `scripts/dev/Seed-AllStarsDemodata.ps1` maakt de his-tabellen aan, draait de AllStars-seed en
  bouwt de canonieke teamlijst op — tot nu toe bleef de teamlijst leeg op een verse installatie,
  omdat de demoteams een eerste synchronisatie nodig hadden die lokaal niet draait. Levert 28 teams
  en 224 wedstrijden voor de democlub. `Database.Postgres.Cli` kreeg daarvoor de vlag
  `--ensure-his-tables`, die dezelfde schema-generator gebruikt als de ETL zelf.
- **Seed-script voor een lokale placeholder-club (#1060).**
  `scripts/migrations/004-seed-lokale-placeholderclub-postgres.sql` maakt een club-neutrale
  primaire club aan, zodat een verse lokale database meteen bruikbaar is. Draait nooit automatisch
  mee en raakt productie niet.
- **Inkomende wijzigingsverzoeken goedkeuren/afwijzen vanuit de webapp (issue 996, epic 986).**
  Nieuwe pagina "Wijzigingsverzoeken" toont openstaande verzoeken van tegenstanders (datum/tijd/
  accommodatie) en laat een beheerder ze met één klik goedkeuren of, met verplichte toelichting,
  afwijzen — rechtstreeks in Sportlink Club, zonder dat u daar apart hoeft in te loggen.
- **Veld(deel) wijzigen vanuit de webapp (issue 993, epic 986).** In het Sportlink-paneel kan een
  beheerder nu ook het veld van een wedstrijd doorzetten naar Sportlink Club, met dezelfde
  succes-/afwijzingsmelding als bij kleedkamers. Alleen mogelijk als Sportlink dit voor de
  wedstrijd toestaat.
- **Kleedkamers toewijzen vanuit de webapp (issue 992, epic 986) — eerste echte Sportlink-mutatie.**
  In het Sportlink-paneel in Dagplanning kan een beheerder nu thuis-, uit- en officialkleedkamer
  invullen en direct doorzetten naar Sportlink Club, met een duidelijke melding bij succes of
  afwijzing. Alleen mogelijk als Sportlink dit voor de wedstrijd toestaat; elke poging wordt
  gelogd.
- **Achtergrond-warmup van Sportlink-wedstrijdgegevens (issue 1017, epic 986).** De koppeling tussen
  onze database en Sportlink Club (nodig voor het "Open in Sportlink"-paneel en de deep-link-knop)
  wordt voortaan dagelijks vooraf opgehaald voor de eerstkomende dagen, in plaats van pas op het
  moment dat een beheerder er zelf naar klikt — dat scheelt een wachttijd van 10+ seconden bij de
  eerste keer openen.
- **Sportlink-koppeling blijft actief tijdens rustige periodes (epic 986, vervolg op 990/991).**
  Een uur-timer ververst het Sportlink-token voortaan proactief op de achtergrond, ook als er geen
  enkele Wedstrijdzaken-actie plaatsvindt. Zonder deze timer kon de koppeling na een avond, nacht of
  weekend zonder gebruik onbedoeld inactief raken, waarna een beheerder hem handmatig opnieuw moest
  leggen. Alleen actief als de Sportlink Web Extension aan staat.
- **"Open in Sportlink"-knop per wedstrijd in Dagplanning (issue 989, epic 986).** Opent de
  wedstrijd rechtstreeks op de detailpagina van Sportlink Club in een nieuw tabblad — scheelt het
  trage overzichtsscherm en zelf zoeken. Alleen zichtbaar als de Sportlink Web Extension aan staat.
- **Sportlink Club API client — read-only Match endpoint (epic #986, issues #991, #998).**
  Twee components uit het Sportlink Web Extension-raamwerk, nog niet aangesloten op schrijvende acties:
  - `SportlinkClubClient`: HTTP-client voor de read-only Match endpoint van Sportlink Club, met token-refresh 
    per functionele rol, in-memory caching (60s marge) en automatische retry na 401.
  - `SportlinkMutationAudit` tabel + service: centraal audit-log voor alle toekomstige Sportlink-wijzigingen 
    (kleedkamers, velden, officials, uitslag). Beide tiers (SQL Server + Postgres) ondersteund.
  - `SportlinkMutationGuard`: guardrail-logica — controleert thuiswedstrijd-beperking en per-soort permissies 
    vóór elke mutatie-poging.
- **Read-only Sportlink-paneel per wedstrijd in Dagplanning + PublicMatchId-reverse-lookup (issue
  991/#1016, epic 986).** Toont wat Sportlink Club van een wedstrijd weet — status, kleedkamers/veld,
  en welke wijzigingen daar toegestaan zouden zijn — zonder dat er ooit iets naar Sportlink wordt
  teruggeschreven. `PublicMatchId` wordt automatisch gevonden via een reverse-lookup bij Sportlink
  (gecachet, zodat de trage lookup maar één keer per wedstrijd nodig is) — dit sluit #1016.
  Refresh-tokens worden op de Postgres-tier productie-persistent opgeslagen in een eigen
  DB-tabel (niet Function App-instellingen via de Azure Management API). Werkt alleen als de
  Sportlink Web Extension-schakelaar aan staat en vereist de aanvullende Wedstrijdzaken-rol.
  Instellingen heeft een nieuw, write-only invoerveld om het echte Sportlink-token te registreren
  (nooit teruggetoond).
- **Feature-toggle "Sportlink Web Extension" in Instellingen, standaard uit (issue 988).**
  Voorbereidende stap voor het terugschrijven van wedstrijdwijzigingen naar Sportlink Club (epic
  986) — deze release doet zelf nog niets met Sportlink, alleen de schakelaar en een
  rol↔serviceaccount-koppelingsstatus. Elke functionele rol (te beginnen met "Wedstrijdzaken")
  krijgt een eigen, smal-geschaald Sportlink-serviceaccount in plaats van één gedeelde credential —
  Instellingen toont per rol wie en wanneer laatst gekoppeld heeft, met een waarschuwing vóór het
  overschrijven van een bestaande koppeling. Nieuwe Entra-approl `Wedstrijdzaken` (aanvullend op
  admin/user, geen vervanging).

### Fixed
- **Sportlink-wedstrijdgegevens ophalen kon crashen als Sportlink het wedstrijdnummer als getal
  in plaats van tekst terugstuurde (#1036).** Kwam boven water bij de eerste live-verificatie van
  het Sportlink-paneel — geen enkele test had dit eerder gezien omdat de aanname over hoe
  Sportlink dit veld aanlevert onjuist bleek.
- **Sportlink-wedstrijdgegevens ophalen kon ook crashen op de wedstrijddatum zelf (#1038).**
  Vervolgvondst bij dezelfde live-verificatieronde als #1036: Sportlink levert de datum/tijd van
  een wedstrijd genest (`{Date, StartTime, DateTime}`) in plaats van als losse tekstwaarde.
- **Foutmelding van een afgewezen Sportlink-mutatie (bijv. kleedkamers toewijzen) kwam niet aan
  in het audit-log (#1040).** Live-verificatie van #992 tegen een echte testwedstrijd toonde dat
  Sportlink een andere afwijzingsvorm gebruikt dan aangenomen — de mutatie werd al wel correct als
  mislukt herkend, maar zonder bruikbare reden in `sportlinkmutationaudit`.
- **Kleedkamers toewijzen aan een wedstrijd werd altijd door Sportlink afgewezen (#1045).** Een
  losse kleedkamercode ("10") bleek geen geldige Sportlink-identifier — vereist is
  `{FacilityId}-DRESSINGROOM-{n}`. Beheerders kunnen nu daadwerkelijk kleedkamers toewijzen vanuit
  Dagplanning; dit is het eerste écht werkende schrijfpad naar Sportlink Club in deze applicatie.
- **Veld wijzigen vanuit Dagplanning riep een endpoint aan dat niet bestaat (#1047).** Sportlink
  gebruikt `UpdateMatchDetails` met het volledige wedstrijdrecord, niet het aangenomen
  `UpdateMatchField` met een klein patch. Herontworpen naar het echte endpoint.
- **Veld wijzigen faalde nog steeds door een onnodige, kapotte identiteitsopvraag** (zie issue
  #1048, dat verder openblijft voor #996). Bleek voor een eigen-veld-wijziging niet nodig —
  Sportlink accepteert een lege aanvrager-identiteit. Beheerders kunnen nu daadwerkelijk het veld
  van een wedstrijd wijzigen vanuit Dagplanning.
- **Koppeling van een tweede club aan dezelfde Sportlink-rol (bijv. "Wedstrijdzaken") kon de
  koppeling van de eerste club stuk maken of blokkeren (#1058).** De rollentabel had een sleutel op
  alleen de rolnaam, niet op rolnaam + club — sinds elke installatie altijd minstens twee clubs
  bevat (de echte club en de AllStars FC-demo), botste of overschreef de tweede registratie de
  eerste stilzwijgend.

### Security
- **Tokenregistratie voor de Sportlink Web Extension controleerde niet of uitgaande integraties
  hier zijn toegestaan (#1058).** Deze aanroep naar Sportlink's inlogdienst liep, in tegenstelling
  tot elke andere externe aanroep in deze applicatie, niet via dezelfde centrale controle —
  gecorrigeerd zodat lokaal/CI-gebruik nooit onbedoeld verkeer naar Sportlink stuurt.
- **HTML-injectie via wedstrijd-, team- en veldnamen in de gedownloade dagplanning-export
  verholpen (#1010).** `Planner.Shared/PlannerHtmlGenerator.cs` interpoleerde deze en andere
  dynamische velden (locatie, footer, suggestieteksten) ongeëncodeerd als HTML — een script-tag in
  een wedstrijdnaam werd letterlijk een uitvoerbaar element in de gedownloade HTML. Alle dynamische
  tekst wordt nu HTML-geëncodeerd (tekst- én attribuutcontext apart), en een ingevoegde URL wordt
  gevalideerd op `http`/`https`-schema — een `javascript:`-link wordt genegeerd. Beide database-tiers
  gebruiken deze gedeelde generator, dus de fix geldt voor SQL Server én Postgres zonder verdere
  wijziging. Alleen de generator is aangepast; de bestaande iframe-sandbox in de preview blijft
  ongewijzigd.
- **Feedback-widget: PII-controle dekt nu de volledige melding, vóór elke AI- en GitHub-aanroep (#1006).**
  De eerdere controle keek alleen naar de beschrijving en de antwoorden op aanvulvragen, en pas nadat
  het taalmodel de melding al had verwerkt. Contextvelden, vragen en de AI-samenvatting konden zo
  ongecontroleerd in een openbaar GitHub-issue terechtkomen. Er zijn nu twee controlemomenten: vóór
  elke AI-aanroep (op alle velden die in de prompt kunnen belanden) en vlak vóór het aanmaken van het
  GitHub-issue (op de uiteindelijke titel en tekst, inclusief AI-output). Bij een treffer wordt de
  melding geblokkeerd met een duidelijke foutmelding. De ruwe AI-respons wordt niet langer gelogd —
  alleen lengte en verwerkingstijd.
- **Exception-reporter publiceert nu een allowlist van vaste technische velden i.p.v. vrije
  foutteksten in publieke GitHub-issues/comments (#1008).** De eerdere denylist-sanitizer redigeerde
  bijvoorbeeld `Database=...`-vormen, maar niet een databasenaam die in een natuurlijke SQL-foutzin
  voorkomt. `GitHubIssueReporter` publiceert voortaan uitsluitend foutcategorie, exceptietype
  (incl. inner-exceptietype), de Azure Function-naam, de veilige fingerprint/hash en het tijdstip
  — nooit meer `ex.Message`, inner-exceptietekst of stacktrace/bronpaden. Volledige diagnostiek
  blijft beschikbaar via de bestaande structured logging (Application Insights). Hetzelfde beleid
  geldt nu voor alle drie de paden: nieuw issue, heropening en comment. Deduplicatie en de
  EgressGuard-uitknop zijn ongewijzigd. (#1008)
- **SSRF-allowlist thema-extractor blokkeert redirects en interne adressen (#1007).** De
  thema-extractor (club-website → kleuren/favicon/logo) volgde eerder automatisch redirects
  zonder de nieuwe bestemming opnieuw te controleren, en een opgeslagen club-website-URL werd niet
  gevalideerd tegen privé/interne adressen. Beide tiers (SQL Server + Postgres) gebruiken nu een
  centrale SSRF-beschermingslaag: redirects staan uit en worden begrensd/opnieuw gevalideerd
  gevolgd, en elke daadwerkelijke verbinding resolvet zelf — vlak vóór het openen van de
  TCP-verbinding — en weigert privé/loopback/link-local/CGNAT-bestemmingen en niet-standaardpoorten
  (voorkomt DNS-rebinding). Het opslaan van de club-website-instelling weigert nu al een
  privé/interne bestemming, niet pas bij extractie.
- **Postgres-connectiestring dwingt nu certificaatvalidatie af in plaats van die stilzwijgend uit
  te schakelen (#1004).** De normalisatiestap las voorheen elke `sslmode`-optie uit een
  `postgres://`-URI, maar zette daarna altijd een modus die sinds Npgsql 8 geen certificaatketen of
  hostnaam meer controleert — ook wanneer expliciet `?sslmode=verify-full` was opgegeven. Elke
  connectiestring naar een niet-lokale host (dus elke productie-/stagingdatabase) moet voortaan
  expliciet `sslmode=verify-full` gebruiken; ontbreekt dat, dan weigert de applicatie te starten in
  plaats van een onbeveiligde verbinding te openen. Geldt identiek voor de Function App, de
  database-CLI en het migratiehulpmiddel. Lokale ontwikkeling tegen de Docker-Postgres-container
  blijft ongewijzigd werken.
- **PR-validatie losgekoppeld van productiecredentials in de pre-release-check (issue #1009).**
  De databasebeschikbaarheidscheck (`AZURE_CREDENTIALS` / `SQL_CONNECTION_STRING`) draaide
  voorheen als onderdeel van de `pull_request`-workflow naar main, samen met de gewijzigde
  PR-inhoud (inclusief `scripts/ci/wake-database.sql` en de workflow-YAML zelf) — een PR die
  dat SQL-bestand of de workflow aanpaste, kon dus vóór review/merge SQL laten uitvoeren met
  productiecredentials. De check staat nu in een eigen workflow
  (`pre-release-db-check.yml`) die via `workflow_run` pas ná de secretloze buildcheck draait
  en zijn eigen YAML én het uitgevoerde SQL-bestand altijd van de main-branch haalt — nooit
  van de PR-branch die de run veroorzaakte. Geen functionele wijziging voor legitieme
  develop→main-releases; alleen credentialtoegang is losgekoppeld van PR-inhoud.
- **GitHub Actions gepind op commit-SHA i.p.v. wijzigbare tag/branch (supply-chain hardening, #1011).**
  Alle `uses:`-verwijzingen in `.github/workflows/*.yml` (45 stuks, incl. `azure/login`,
  `azure/sql-action`, `Azure/functions-action`, `Azure/static-web-apps-deploy`,
  `gitleaks/gitleaks-action` en `aquasecurity/trivy-action`, die eerder op de wijzigbare `@master`
  draaide) zijn nu vastgezet op een geverifieerde volledige upstream-commit-SHA, met de bedoelde
  releaseversie als commentaar. Bestaande Dependabot-configuratie voor `github-actions` blijft
  actief zodat toekomstige versie-updates via reviewbare PR's binnenkomen.
- **Auditlog voor instellingen- en templatewijzigingen kon niet meer vervalst worden naar een
  andere beheerder (issue 1003).** Wie een wijziging heeft doorgevoerd werd voorheen uit de
  request-body of een querystring-parameter gelezen — een beheerder kon dus zelf kiezen welke naam
  in het auditlog kwam te staan. De actor komt nu uitsluitend uit de gevalideerde Easy Auth-claim
  van de aanroeper, op beide database-tiers.
- **Secret-patroonscan in de git-hooks liet wachtwoorden stilzwijgend door op macOS (#1090).**
  `.githooks/sensitive-patterns.txt` gebruikte `\s` binnen bracket-expressies
  (`[^;'"`\s<>{}]`). POSIX-bracket-expressies interpreteren `\` niet speciaal, waardoor dat op
  BSD-grep en `git grep` (macOS) letterlijk "geen `\` en geen `s`" betekende in plaats van "geen
  whitespace" — met de letter `s` in bijvoorbeeld "Secret" brak dat de bedoelde `{4,}`-herhaling.
  Empirisch bevestigd: `Password=<testwaarde>` werd niet geblokkeerd. Op Linux/CI (GNU
  grep) werkte dezelfde regex al correct, dus de bug bleef tot nu toe onopgemerkt. Patronen
  gebruiken nu de POSIX-klasse `[:space:]`, die op alle drie de regex-engines identiek werkt.
- **`.gitignore` blokkeert nu elk CSV/Excel-bestand, niet alleen `exports/*.csv` (#978).** Een CSV of
  Excel-bestand met persoonsgegevens dat buiten `exports/` werd aangemaakt (bijv. in de repo-root of
  in `data/`) kon voorheen zonder waarschuwing worden gestaged. `*.csv`/`*.xlsx`/`*.xls` zijn nu
  overal geblokkeerd; alleen seed-bestanden onder `scripts/migrations/` en testfixtures onder een
  `*.Tests/`-project zijn expliciet vrijgesteld — geen van beide bevat ledendata.
## [3.2.0.3] — 2026-09-06

### Fixed
- Beheerders en coördinatoren krijgen weer automatisch antwoord op inkomende e-mail: de mailbox
  werd sinds de overstap naar de Postgres-database (2026-09-04) nooit meer uitgelezen. Inkomende
  verzoeken (beschikbaarheid, herplannen, teamcontact) worden weer automatisch geclassificeerd en
  beantwoord, zie issue #972.

## [3.2.0.2] — 2026-09-04

### Fixed
- **Deploy-smoke-test testte een SQL-Server-tier-specifiek pad, ongeacht de gedeployde tier (issue
  976).** `/api/sync-matches` bestaat alleen op de SQL Server-tier; de Postgres-tier heeft
  hetzelfde endpoint onder `/api/postgres/sync-matches`. Gaf een niet-gerelateerde 404 i.p.v. de
  bedoelde 401-beveiligingscheck zodra de Postgres-tier gedeployed werd. De smoke-teststap kiest nu
  het pad op basis van `DatabaseTier`.

## [3.2.0.1] — 2026-09-04

### Fixed
- **Postgres-tier Function App crashte bij opstarten op Supabase's URI-connectiestring (issue 976,
  incident tijdens de eerste productiecutover).** `PostgresDatabaseConfig` bouwde de connectiestring
  rechtstreeks uit de ruwe omgevingsvariabele, zonder de URI-naar-keyword=value-normalisatie die het
  migratiehulpmiddel al had — de health-endpoint gaf daardoor aanhoudend 503 in plaats van een
  cold-start-vertraging. Cutover teruggerold naar SQL Server tijdens het onderzoek; geen dataverlies.

## [3.2.0.0] — 2026-09-04

### Added
- **Eenmalig cutover-hulpmiddel SQL Server → Supabase Postgres (issue 976).** Nieuwe, losstaande
  `MigrationTools/SqlServerToPostgresCopy`-tool die lokaal ingevoerde configuratie- en geleerde-
  statustabellen (instellingen, velden, teamregels, teambegeleiding, e-maillog e.d.) kopieert naar
  de Postgres-tier, met een verplichte `--dry-run`-telling en rijtelling-verificatie na afloop.
  Vertaalt surrogaatsleutels via een gedeelde id-mapping in plaats van ze letterlijk te kopiëren —
  end-to-end lokaal getest tegen een democlub naast de bestaande AllStars FC-seed, wat een
  ID-botsing met identity-kolommen blootlegde en opgelost heeft. `scripts/dev/Invoke-
  ProductionCutoverKopie.ps1` vraagt de connectiestrings veilig op (`Read-Host -AsSecureString`,
  nooit in de PowerShell-commandogeschiedenis). Accepteert voor de Postgres-connectiestring zowel
  Supabase's URI-vorm (`postgresql://gebruiker:wachtwoord@host:5432/database`) als Npgsql's eigen
  keyword=value-vorm — de tool normaliseert automatisch, ontdekt bij de eerste echte poging tegen
  productie toen de URI-vorm (het eerste wat Supabase's dashboard toont) een parseerfout gaf. Geen
  wijziging voor beheerders — dit is geen onderdeel van de draaiende applicatie.
- **Tier-switch-veiligheidsmechanisme (issue 976).** De deploy-pipeline vereist voortaan naast
  `DatabaseTier` ook een matchende `DatabaseTierSwitchConfirmation`-repository-variabele voordat een
  tier-wijziging wordt toegepast — voorkomt dat een enkele, per ongeluk gewijzigde `DatabaseTier`
  production stilzwijgend naar een andere database laat omschakelen. Nieuwe forks: zie
  `docs/DEVELOPER-SETUP.md` §4 voor de vereiste setup.

### Changed
- **Productie-databasetier omgezet van SQL Server naar Postgres (issue 976).** Eenmalige cutover
  van de bestaande productie-installatie — alle configuratie- en statustabellen zijn overgezet en
  geverifieerd (rijtelling bron = doel op alle tabellen), `DatabaseTier`/
  `DatabaseTierSwitchConfirmation` staan op `Postgres`. Aanleiding: het in
  `docs/ARCHITECTUUR-DATABASE-TIERS.md` §1 beschreven budgetuitputtings-faalmodel van Azure SQL's
  gratis serverless-tier. De SQL Server-database zelf blijft bestaan als rollbackpad.

## [3.1.0.0] — 2026-09-02

### Added
- **Testdata-beheerpagina werkt nu ook op de nieuwe databasevariant (issue 952).** De zes
  ontbrekende routes onder Test data → Wedstrijden (wedstrijden ophalen/opslaan/verplaatsen/
  verwijderen, teams ophalen) gaven daar voorheen `404`. De pagina zelf is ongewijzigd.
- **De FEEDBACK-knop werkt nu ook op de nieuwe databasevariant (issue 966).** Beide stappen
  (Controleren en Versturen) gaven daar voorheen `404`. De widget zelf is ongewijzigd.
- **De Email-tester "Dry-run classificeren"-knop werkt nu ook op de nieuwe databasevariant
  (issue 889).** Gaf daar voorheen `404`. Drie deelscenario's zijn op deze variant nog niet
  ondersteund en vallen terug op hetzelfde eerlijke gedrag als wanneer de bijbehorende instelling
  ontbreekt: het "tegenstander wijst alsnog ons team aan"-pad, de contactgegevens bij "wie is de
  trainer van team X", en het KNVB-bijlage-voorstel bij een verzet zonder concrete datum.

### Changed
- **Interne onderhoudbaarheidsslag over de hele C#-codebase (issue 953).** Geen zichtbare
  wijziging voor beheerders — puur intern: lange methodes opgesplitst in kleinere, herkenbare
  stappen (o.a. `AdminSettingsFunction.Put`, `AdminTeambegeleidingFunction.Doorsturen`,
  `PlannerHtmlGenerator.GenereerHtml`, `AutoPlanService.AutoPlanAsync`), herhaalde
  SQL-verbindings- en rij-mapping-logica binnen de Admin-repositories samengevoegd in gedeelde
  helpers, magic strings/getallen benoemd als constanten, en enkele stille `catch`-blokken
  loggen nu een waarschuwing in plaats van de fout te slikken. Uitgevoerd per module met een
  onafhankelijke tweede review vóór toepassing; volledige build en testsuite (576 tests) blijven
  groen.

### Fixed
- **Speeltijden bewerken/verwijderen op de nieuwe databasevariant faalde stilzwijgend bij een
  afwijkende hoofdlettering (issue 956).** Een leeftijdscategorie als "jo9" i.p.v. de opgeslagen
  "JO9" gaf daar een onterechte "niet gevonden" — werkte wel op de bestaande variant.
- **Veldbeschikbaarheid accepteerde een eindtijd vóór de begintijd zonder foutmelding (issue 957).**
  Een verwisselde begin- en eindtijd (bijv. per ongeluk 19:00-10:00 i.p.v. 10:00-19:00) werd
  stilzwijgend opgeslagen. Geeft nu een duidelijke foutmelding op beide databasevarianten.
- **AutoPlan kon één team twee wedstrijden op hetzelfde tijdstip geven, op twee verschillende
  velden (issue 939).** De planningsmotor hield bezetting alleen per veld bij, niet per team. Een
  team met twee wedstrijden op één dag kon daardoor allebei op hetzelfde tijdstip krijgen zolang er
  maar twee vrije velden waren. Zowel de automatische planning als het conflictoverzicht bij
  handmatig slepen in de dagplanning bewaken dit nu.
- **De gezondheidscheck meldde "alles goed" ook als de database helemaal niet bereikbaar was
  (issue 859).** Een ontbrekende of onbruikbare connectiereeks gaf voorheen gewoon `200 OK` terug
  — nu levert dat een duidelijke foutstatus op. Ook een mislukte instellingenlaadt (bijv. de
  clubinstellingen konden niet uit de database gelezen worden) is voortaan zichtbaar in
  `/api/health` via het veld `settingsLoaded`, in plaats van alleen in het achtergrondlog. Verder
  is de wachttijd bij het opstarten voortaan kort buiten productie (was standaard tot 5 minuten),
  zodat een verkeerde lokale configuratie meteen zichtbaar is in plaats van als een hang.
- **Drie controles in de zelftest konden nooit slagen of stonden onterecht uit (issue 949).** Twee
  schermen — de dagplanning en de begeleidingspagina — werden overgeslagen wegens een probleem dat
  alleen op de andere databasevariant speelt; op deze variant tonen ze de demogegevens gewoon. Een
  derde controle eiste een e-mailadres op een pagina die er bewust nooit een teruggeeft, en kon dus
  per definitie niet slagen. Een controle die niet kan slagen is even schadelijk als een die
  ontbreekt: hij maakt de bewaking onbruikbaar in plaats van bewakend. Bij dezelfde ronde bleek de
  testdatapagina op de nieuwe variant niet te werken; die staat nu zichtbaar als bekend openstaand
  punt in plaats van stilzwijgend groen.

### Added
- **Beheerders kunnen de teamlijst nu zelf opnieuw laten opbouwen (issue 946).** De teamlijst waar
  teamherkenning en alle teamkeuzelijsten op leunen wordt normaal bijgewerkt aan het eind van elke
  nachtelijke synchronisatie. Staat die uit, of heeft die sinds een update nog niet gelopen, dan
  bleven keuzelijsten leeg en werden teams niet herkend — en was er niets te doen behalve wachten.
  Op de pagina Teamaliassen staat daar nu een knop voor, die laat zien hoeveel teams er vóór en na
  actief zijn. Herhalen mag: goedgekeurde en afgewezen schrijfwijzen blijven staan. Is er nog nooit
  gesynchroniseerd, dan meldt de knop dat eerlijk in plaats van te doen alsof er iets hersteld is.
  De knop herstelt ook teams die na een wijziging in de naamherkenning uit de lijst zouden vallen —
  iets wat voorheen alleen gebeurde als er toevallig e-mail verwerkt werd.

### Fixed
- **De beschikbaarheidscontrole meldde "beschikbaar" zonder gecontroleerd te hebben of het team die
  dag al speelt (issue 945).** Herkende de applicatie de opgegeven teamnaam niet — bijvoorbeeld
  omdat de teamlijst nog niet was gevuld, of omdat de naam in een schrijfwijze stond die nog geen
  goedgekeurd alternatief heeft — dan werd de controle op een dubbele wedstrijd stilzwijgend
  overgeslagen. Het antwoord was dan niet te onderscheiden van "dit team heeft die dag inderdaad
  niets", zonder foutmelding, waarschuwing of logregel, waardoor een team dubbel ingepland kon
  worden. De controle meldt nu expliciet dat zij niet is uitgevoerd; die melding komt ook in het
  antwoordbericht terecht, zodat de coördinator het zelf kan nakijken. Gold op beide
  databasevarianten.
- **Op een verse installatie van de nieuwe databasevariant ontbrak de plannerweergave volledig,
  waardoor de halve veldplanner niet werkte (issue 861 vervolg).** De weergave waar de planner al
  zijn wedstrijden uit leest werd door geen enkele installatiestap aangemaakt — alleen de
  testsuites maakten hem zelf aan, waardoor het probleem in de tests onzichtbaar bleef. Op een
  nieuw ingerichte database gaven veldbezetting, beschikbaarheidscontrole, doordeweekse
  beschikbaarheid, herplancontrole én automatisch inplannen daardoor alle vijf een databasefout.
  De weergave kon niet in een gewone installatiestap staan omdat hij leest uit tabellen die pas
  bij de eerste gegevenssynchronisatie ontstaan; hij wordt nu bij elke synchronisatie aangemaakt
  of bijgewerkt, direct nadat die tabellen er zijn. Een blijvende test dropt de weergave eerst
  expliciet en controleert daarna dat de synchronisatie hem terugzet.

### Security
- **De maskering van afzenderadressen in het e-maillog kon stilzwijgend wegvallen (#858).** De
  maskering zocht de kolom op exacte schrijfwijze (`Afzender`). Heette die kolom net anders — wat
  onder de schrijfwijze-afspraak van een andere databasevariant het geval is — dan sloeg de
  maskering over en ging het **volledige e-mailadres** naar de browser: geen foutmelding, geen
  logregel, niets dat opviel. Dezelfde stille uitval trad op zodra iemand de kolomnaam in de query
  aanpaste. De maskering loopt nu via één gedeelde functie die de kolom hoofdletterongevoelig zoekt
  én een fout gooit als er niets te maskeren viel — een zichtbare storing is beter dan een stille
  privacyschending. De zelftest controleert dit voortaan echt: de demodata bevat nu twee
  e-maillogregels, zodat "alles gemaskeerd" niet meer verward kan worden met "er stond niets in".


### Added
- **Het laatste "nog niet beschikbaar"-endpoint op de Postgres-tier is weg: een vraag over
  teambegeleiding doorsturen werkt nu ook daar (issue 888 vervolg).** Daarmee kent die
  databasevariant geen enkel endpoint meer dat een 501 teruggeeft. Staat de e-mailkoppeling niet
  ingericht, dan meldt het endpoint dat eerlijk (503) in plaats van te doen alsof er verstuurd is.
  De HTML-sanitisatie en de ontvangersvalidatie zijn daarbij naar de gedeelde laag verhuisd in
  plaats van gekopieerd — veiligheidsgevoelige code hoort één implementatie en één testsuite te
  hebben.

### Fixed
- **Gevonden tijdens bovenstaand werk: bij het opvragen van de begeleiders van een team stond de
  trainer niet bovenaan als de rol in de import met een kleine letter geschreven was**
  ("trainer" in plaats van "Trainer"). De sortering vergeleek hoofdlettergevoelig, waardoor zo'n rij
  onderaan belandde en een willekeurige andere begeleider bovenaan kwam. Dit raakte alleen de
  Postgres-variant. Vastgelegd met een test die faalt zodra de vergelijking weer gevoelig wordt.

### Added
- **De automatische dagplanning (`AutoPlan` en `AutoPlanToepassen`) werkt nu ook op de
  Postgres-tier (issue 888 vervolg).** Daarmee zijn alle elf planner-endpoints op die tier vertaald
  — er is geen enkele planner-functie meer die "nog niet beschikbaar" meldt. De planningsregels
  zelf (de rangorde regels → voorkeuren → standaardtijden per leeftijd) en de HTML-weergave van de
  dagplanning zijn daarbij verplaatst naar de gedeelde laag in plaats van gekopieerd: één plek waar
  ze staan, in plaats van twee die uit elkaar kunnen gaan lopen. Zeven nieuwe tests draaien tegen
  een echte database; het onderscheidend vermogen is bevestigd door de code opzettelijk te
  breken en te controleren dat precies de juiste tests rood werden.

### Fixed
- **Gevonden tijdens bovenstaand werk: de automatische planner kan één team twee wedstrijden op
  dezelfde tijd geven** (op twee verschillende velden). De planner houdt wel bij welk veld bezet is,
  maar niet dat een team al elders speelt. Het handmatige pad controleert dit wél. Dit gedrag is
  niet nieuw en geldt voor beide databasevarianten; het werd zichtbaar doordat de nieuwe tests er
  toevallig op stuitten. Vastgelegd in een test en apart gemeld — zie issue #939 — zodat het niet
  ongemerkt blijft staan.

### Added
- **Nog vier planner-endpoints werken echt op de Postgres-tier (issue 888 vervolg):
  `CheckAvailability`, `DoordeweeksBeschikbaar`, `HerplanCheck` en `PopulateSunset`.** Daarmee zijn
  van de elf planner-endpoints er negen vertaald; alleen `AutoPlan` en `AutoPlanToepassen` geven nog
  een expliciete 501 (die wachten op een `AutoPlanService`/`PlannerHtmlGenerator`-poort, niet meer op
  de planningsmotor zelf — die staat sinds een eerdere stap al in `Planner.Shared`). Nieuw op deze
  tier: `AvailabilityService`, `RescheduleService`, `PostgresSunsetCalculator`, plus
  zonsondergang-opslag/-uitlezing en een team-conflictcontrole ("dit team speelt die dag al").
  **Bewuste beperking, expliciet genoemd:** deze vier endpoints gebruiken uitsluitend de
  databasebezetting, niet het real-time Sportlink-API-pad van de SQL Server-tier — dat is precies
  het bestaande, ondersteunde `useRealtimeApi = 0`-gedrag; de live-API-integratie zelf is een
  aparte, forse eenheid werk. Zeven permanente integratietests tegen een echte Postgres-container;
  onderscheidend vermogen bevestigd (met de team-conflictcontrole tijdelijk uitgeschakeld wordt
  precies de bijbehorende test rood, de andere 48 blijven groen).
- **`BevestigWedstrijd`, `ZoekWedstrijd` en `HerplanBevestig` werken nu echt op de Postgres-tier
  (issue 888 vervolg) — drie van de resterende zes 501-stubs zijn vervangen door de echte
  implementatie.** `planner.geplandewedstrijden` miste vier kolommen t.o.v. de SQL Server-tier
  (`wedstrijdduurminuten`, `aangevraagddoor`, `opmerking`, `mta_inserted` — al aangekondigd als
  bewust uitgesteld door een eerdere migratie), plus een UNIQUE-slotconstraint en een FK naar
  `velden`; alle drie zijn nu aanwezig. Twee nieuwe tabellen: `public.zonsondergang` en
  `planner.herplanverzoeken` (beide stonden als gemotiveerde uitzondering in de tabeldekking-guard
  — die uitzondering is nu vervallen voor `herplanverzoeken`, `zonsondergang` blijft er nog in
  staan totdat `PopulateSunset` ook is vertaald). Een kale `ADD CONSTRAINT` bleek niet idempotent
  (Postgres kent geen `IF NOT EXISTS` daarvoor, in tegenstelling tot kolommen/indexen) — opgelost
  met een `DO $$ ... $$`-guard, empirisch bevestigd door de migratie twee keer achter elkaar tegen
  een verse container te draaien. Zeven permanente integratietests tegen een echte
  Postgres-container, inclusief een opzettelijk kapotgemaakte `ClubCode`-parameter die precies één
  test rood laat gaan.
- **Veldbeschikbaarheid en teamregels vertaald naar de Postgres-tier (issue 888 vervolg).**
  `PlannerAvailabilityRepository` (beschikbaarheid periode-aware, #581; wedstrijdbezetting +
  trainingsbezetting) en `TeamRulesRepository` (buffers, voorkeursvelden) — de twee repositories
  die de vertaalde plannerlaag nog volledig miste. `PostgresClubScope` kreeg `AddClubParam` voor
  tabellen met `clubcode NOT NULL`. De risicovolste stap: `planner.alle_wedstrijden_op_veld_ruw`
  levert voor gesynchroniseerde wedstrijden bewust de rúwe Sportlink-veldstring terug (#819), dus
  deze repository resolveert die zelf naar een veldnummer — exact dezelfde matching als de SQL
  Server-tier, en met dezelfde `WHERE veldnummer IS NOT NULL`-uitsluiting voor een niet-
  resolveerbare string. Een duplicaat `Speeltijd`-type op deze tier (identieke vorm als de nu
  gedeelde `Planner.Shared.Speeltijd`) is opgeruimd in plaats van ernaast te blijven bestaan.
  Empirisch geverifieerd tegen een wegwerp-Postgres-container, inclusief een opzettelijk
  onresolveerbare veldstring (valt stil weg, geen crash en geen "veld 0"). Zes permanente
  integratietests; onderscheidend vermogen apart bevestigd — met het resolutiefilter tijdelijk
  gesloopt wordt precies de bijbehorende test rood.

### Changed
- **De planningsmotor (FieldScheduler) en de domeinmodellen waarop hij werkt zijn verhuisd naar
  `Planner.Shared` (issue 888 vervolg) — zuiver intern, geen enkel gedragsverschil.** De motor was
  al aantoonbaar SQL-vrij en delegeerde de veldnaam-matching al aan `Planner.Shared.VeldResolver`
  (#819); alleen de motor zelf stond nog op de SQL Server-tier, getypeerd tegen modellen die de
  Postgres-tier dan had moeten dupliceren. Zelfde precedent als `TeamNaamNormalisatie` (#889):
  logica zonder tier-afhankelijkheid hoort op precies één plek te staan. De HTTP-wire-contracten
  (`CheckAvailabilityRequest`, `AutoPlanResponse`, ...) blijven bewust per tier eigen bestanden.
  Zestig-plus aanroepen in `AvailabilityService`, `RescheduleService`, `AutoPlanService` en
  `SportlinkApiClient` bleven ongewijzigd werken met alleen een `using`-toevoeging. Geverifieerd
  door de volledige bestaande testsuite vóór en ná de verhuizing te draaien in twee losse
  worktrees: exact 429 geslaagd / 5 geskipt / 0 gefaald, beide keren identiek.

### Added
- **De negen niet-vertaalde planner-endpoints op de Postgres-tier geven nu een expliciete 501 in
  plaats van een stille 404 (issue 888 vervolg).** `CheckAvailability`, `DoordeweeksBeschikbaar`,
  `BevestigWedstrijd`, `ZoekWedstrijd`, `HerplanCheck`, `HerplanBevestig`, `PopulateSunset`,
  `AutoPlan` en `AutoPlanToepassen` bestonden nog niet op deze tier — een aanroep verdween
  onzichtbaar in een generieke 404 in plaats van te melden wát er precies ontbreekt. Elke melding
  noemt de daadwerkelijke, geverifieerde afhankelijkheid: twee ontbrekende repositories
  (`PlannerAvailabilityRepository`, `TeamRulesRepository`), twee ontbrekende schematabellen
  (`dbo.Zonsondergang`, `planner.HerplanVerzoeken` — al bekende uitzonderingen in de
  tabeldekking-guard), ontbrekende `PlannerMatchRepository`-methoden, of de nog niet vastgelegde
  architectuurkeuze voor de FieldScheduler-planningsmotor. Twaalf blijvende tests (geen database
  nodig) leggen zowel de statuscode als de exacte inhoud van elke melding vast; statisch
  geverifieerd dat naam, HTTP-werkwoord en route van alle elf planner-endpoints (`Health` loopt
  via een apart bestand) tussen de twee tiers exact overeenkomen.
- **De demo-club AllStars FC heeft nu twee voorbeeld-e-mailsjablonen (#911).** Op een verse
  installatie was het scherm Beheer → Berichtsjablonen leeg, op beide databasevarianten: het scherm
  toont alleen wat in de database staat, en geen van beide installatiescripts vulde die tabel. Wie
  de demo-omgeving bekeek, kon daardoor niet zien hoe een sjabloon eruitziet — en de automatische
  controle kon "er staat terecht niets" niet onderscheiden van "het ophalen van sjablonen is
  stukgelopen". Beide scripts zetten nu dezelfde twee voorbeeldteksten klaar, letterlijk gelijk aan
  wat de knop "Terugzetten naar standaard" oplevert. Woord voor woord identiek op beide varianten
  geverifieerd, en een controle in de bouwstraat bewaakt dat ze blijven staan.
- **Aangepaste e-mailteksten werken nu ook op de Postgres-tier (#889).** De sjablonenlaag was daar
  als laatste onderdeel nog niet vertaald. Een beheerder die via Beheer → Berichtsjablonen een tekst
  aanpaste, zag die wijziging op die tier tot vijf minuten later pas doorkomen; nu is ze meteen
  actief. Elke club krijgt gegarandeerd haar eigen sjabloon, ook wanneer productieclub en democlub
  hetzelfde sjabloonsleutelwoord gebruiken.
- **De Postgres-tier heeft nu een eigen, automatisch meedraaiende testsuite (#890).** Tot nu toe werd
  elke wijziging op die tier geverifieerd met een wegwerp-testopstelling die daarna werd
  weggegooid: dat bewees dat het op dát moment werkte, maar bewaakte daarna niets meer. Er is nu
  een blijvend testproject dat bij elke pull request meedraait tegen een verse database, en dat de
  volledige synchronisatie end-to-end natrekt — inclusief de belangrijkste eigenschap: een tweede
  synchronisatie met dezelfde brongegevens verandert niets en maakt geen dubbele regels aan. Ook de
  e-mailregistratie en de teamlijstopbouw worden zo bewaakt. Vier opzettelijke faalscenario's
  bevestigden dat de suite daadwerkelijk rood wordt wanneer een van die eigenschappen wegvalt.
- **De Postgres-tier bouwt na een synchronisatie zelf zijn canonieke teamlijst op (issue 889).** Tot nu
  toe vulde een sync op die tier wel de ruwe Sportlink-historie, maar bleef de ontdubbelde
  teamlijst leeg — waardoor de teamdropdown in de Admin GUI en alle teamherkenning per e-mail daar
  niets te werken hadden. Sportlink levert elk team in twee schrijfwijzen (`JO10-1` lokaal en
  `[club] O10-1` bondsnotatie); die worden nu tot één team samengevoegd, met beide schrijfwijzen
  als goedgekeurde alias. Een door een coördinator goedgekeurde of handmatig toegevoegde alias
  wordt daarbij nooit stilzwijgend door de sync overschreven. Empirisch geverifieerd tegen een
  wegwerp-Postgres-container: 21 asserties, plus drie opzettelijke faalscenario's die aantonen dat
  de vertaalkeuzes daadwerkelijk het verschil maken.
- **De cross-tree CI-guard vergelijkt nu ook stored procedures en views, het derde en laatste
  stuk van de bomen-vergelijking (issue 864, deel 4).** Kan geen bestandsvergelijking zijn zoals
  tabellen/kolommen: de Postgres-tier heeft geen procedure-/viewbestanden, die logica leeft in C#.
  `scripts/ci/check-postgres-procedure-view-coverage.sh` vergelijkt daarom tegen een expliciete
  mapping naar C#-symbolen en bewaakt dat die mapping niet verweest. Een echte bug tijdens het
  bouwen gevonden: de eerste, ongeankerde regex zag een hernoeming die de oude naam als
  voorvoegsel behield (`EnsureSeasonsAsync` → `EnsureSeasonsAsyncV2`) niet als verweesd — pas met
  woordgrenzen faalde de test zoals bedoeld. Alle drie faalscenario's apart bevestigd.
- **De cross-tree CI-guard kijkt nu ook naar kolommen, niet alleen naar tabellen (issue 864, deel
  3).** Een tabel die op de Postgres-tier wél bestaat maar kolommen mist, bleef tot nu toe
  onopgemerkt tot iemand toevallig functionaliteit vertaalde die de kolom nodig had — dat gebeurde
  binnen deze epic al twee keer. `scripts/ci/check-postgres-column-coverage.sh` vergelijkt 19
  tabellen en 191 kolommen tussen de twee bomen; de zes dynamisch aangemaakte ETL-tabellen worden
  gedekt door een nieuwe test die de échte schemagenerator-output vergelijkt met dezelfde SQL
  Server-schemabestanden. Geen database nodig, draait ook op een fork. Vier opzettelijke
  faalscenario's bevestigden dat beide controles daadwerkelijk rood kunnen worden. Eerste
  bevinding: `his.MatchDetails` heet op de SQL Server-tier `bk_WedstrijdCode` en op de
  Postgres-tier `bk_matchdetails` — een bewuste, nu vastgelegde afwijking.
- **Nieuwe CI-guard vergelijkt de SQL Server- en Postgres-databaseboom op tabelniveau (issue 864,
  deel 2 — de grootste deelopgave die deel 1 openliet).** `scripts/ci/check-postgres-table-coverage.sh`
  faalt zichtbaar zodra een tabel aan de SQL Server-boom wordt toegevoegd zonder Postgres-
  tegenhanger (via migratie, de dynamische ETL-laag, of een expliciete, beredeneerde
  uitzondering) — voorheen kon dat gat onopgemerkt blijven tot iemand de Postgres-tier
  daadwerkelijk gebruikte. Geen database nodig, draait ook op een fork. Empirisch getest met twee
  opzettelijke faalscenario's (een uitzondering verwijderd; een nieuwe, fictieve tabel
  toegevoegd) — beide gaven de verwachte foutmelding.
- **Het teamrooster werkt nu ook op de Postgres-tier** (issue 888): `GET /api/planner/team-schedule`
  toont per zaterdag tot het einde van het seizoen of een team vrij is, met de wedstrijdenlijst
  erbij, en met `?format=html` dezelfde leesbare pagina als op de bestaande tier. Bij de vertaling
  zijn drie verschillen tussen de twee databasemotoren gedicht die elk een team stilzwijgend uit het
  rooster hadden laten vallen: een wedstrijd waarvan de teamnaam met andere hoofdletters binnenkomt,
  een teamnaam met een spatie aan het eind, en een afgelaste wedstrijd die de bron in kleine letters
  aanlevert — die laatste zou een vrije zaterdag ten onrechte als bezet tonen. Alle drie empirisch
  aangetoond op een wegwerpdatabase, samen met 36 asserties tegen de echte API.
- **Zelftest-poorten G5 (juiste engine) en G6 (API-inhoudsasserties) draaien nu tegen een echte
  functiehost** in `scripts/dev/Test-PostgresTier.ps1` (issue 909). De zelftest start
  `FunctionApp.Postgres` zelf op, wacht op `/api/health`, en toetst daarna dertien
  API-endpoints op inhoud in plaats van op statuscode. G5 bevat drie bewijzen die los van
  elkaar staan: de tier-herkomst uit de applicatie, de serverversie die de applicatie meldt
  vergeleken met wat de databasecontainer zélf zegt, en — het enige bewijs dat niet van de
  applicatie komt — de verbinding die de databaseserver in `pg_stat_activity` ziet staan.
  Bovendien controleert G5 dat géén enkele functie in foutstatus staat: de HTTP-endpoints
  blijven namelijk gewoon werken terwijl een andere functie stil onbruikbaar is.
  De poort verstoort een draaiende ontwikkelsessie niet (eigen poort 7098), heeft geen
  `local.settings.json` nodig (alles via omgevingsvariabelen) en ruimt de functiehost, de
  opslagemulator en de wegwerpdatabase ook na een afgebroken run op.
- **Postgres-tier synchronisatiepad: seizoensgrenzen vertaald + een echt gat gedicht (vervolg op
  issue 890).** `public.season` (nieuwe migraties 008/009) vervangt de vaste `30`-weken-fallback:
  zowel de standaardsync als de reset-modus (`?reset=true&season=`, gaf voorheen een expliciete
  501) gebruiken nu de echte seizoenstabel via het nieuwe `PostgresSeasonHelper`.
  `MarkeerVervallenGeplandeWedstrijdenAsync` (teamalias-gebaseerde matching, #700/#820-precedent
  voor de `UPPER(...)`-vergelijkingen) is vertaald naar `FunctionApp.Postgres/Planner/Repositories/
  PlannerMatchRepository.cs` en wordt — net als het SQL Server-origineel — ongeguard aangeroepen
  ná elke sync; dit was voorheen een echt, gedocumenteerd gat (geen gelijkwaardig gedrag), in
  tegenstelling tot de teamcanonicalisatie die bewust nog ontbreekt. Beide empirisch geverifieerd
  tegen een wegwerp-Postgres-16-container, inclusief een niet-matchende controlerij die bewust
  ongemoeid moest blijven. **Bewust niet in deze ronde:** `dbo.DateTable`/`sp_CreateDateTable` (nul
  consumenten binnen de applicatie, zelfde reden als issue 861's al vervallen `pub.*`-views) en het
  jaarlijks automatisch doorrollen van het seizoen (een Postgres-migratie draait één keer, in
  tegenstelling tot de SQL Server-tier se `Script.PostDeployment1.sql` die dit bij elke deploy
  herhaalt) — beide gedocumenteerd in `docs/ARCHITECTUUR-DATABASE-TIERS.md`.
- **Zelftest-poorten G2 (schema), G3 (idempotentie) en G4 (demodata/rijtellingen) zijn nu echte
  metingen in `scripts/dev/Test-PostgresTier.ps1` (#860-acceptatiecriterium, vervolg op #851).**
  G2/G3 herhalen lokaal de CI-job `fresh-db-postgres` (migraties tweemaal draaien,
  `schema_migrations`-telling toetsen). G4 seedt de AllStars-demodata en toetst de rijtellingen
  altijd tegen het contract in `selftest-expectations.psd1` — nooit tegen een levende
  SQL-Server-basismeting, sinds die tijdens het bouwen valse mismatches gaf op rijen die het
  contract zelf al als `Min` (niet `Exact`) classificeert vanwege legitieme opeenhoping door
  handmatig testen. Baseline-runs (SQL Server) leggen nu vast in plaats van te oordelen.
  **Bijkomende bugfix:** `Wait-ForPostgres` kon "gereed" melden vlak vóórdat de server
  daadwerkelijk queries accepteerde (`pg_isready` slaagde, de eerstvolgende échte query gaf
  `FATAL: the database system is starting up`) — nu opgelost met een `SELECT 1`-naverificatie via
  peer-auth. **Bewust niet in deze ronde:** G5/G6 vereisen een daadwerkelijk draaiende
  functiehost (Azurite-afhankelijkheid, geen gecommit `local.settings.json`, eigen
  teardown-verantwoordelijkheid) — een wezenlijk grotere stap, uitgewerkt in het nieuwe issue #909.
- **Schema-drift-guard en veldresolutie-drifttest uitgebreid naar de Postgres-tier, deel 1 (issue
  864).** Drie concrete stukken geleverd: (1) `VeldResolutieDriftTests` bewaakt nu ook
  `Database.Postgres/PostgresPlannerViewGenerator.cs` als vierde plek — als tripwire, niet omdat
  daar vandaag een kopie van de zes-tekens-truncatiebug staat (#819 hield veldresolutie bewust
  C#-side); (2) nieuwe CI-stap `scripts/ci/check-postgres-identifier-casing.sh` bewaakt de
  lowercase-snake_case-conventie (docs/ARCHITECTUUR-DATABASE-TIERS.md §3) binnen de
  migratiebestanden zelf — empirisch bewezen dat hij zowel een PascalCase-kolomnaam als een
  gequote identifier detecteert; (3) de Postgres-CI-job krijgt de tegenhanger van de SQL
  Server-assertie "speeltijden moeten voor de primaire club bestaan, niet alleen voor de
  democlub" (#740), die ontbrak. **Bewust niet in deze ronde:** de SQL-Server-specifieke
  DB-project-vs-PostDeployment-guard is niet naar Postgres uitgebreid — die twee bomen zijn
  structureel verschillend (Postgres' migraties zíjn de uitrol, geen apart ontwerptijd-schema dat
  kan driften; de bestaande `fresh-db-postgres`-idempotentiecontrole dekt het analoge risico al).
  De grootste deelopgave — een controle die de twee bomen onderling vergelijkt op ontbrekende
  tabellen/kolommen — blijft open scope op issue 864.
- **CI-controle die bewijst dat de tier-tabel (`scripts/ci/database-tiers.json`) op de shell-kant
  (`resolve-database-tier.sh`) en de PowerShell-kant (`Get-DatabaseTierProject`) exact dezelfde
  uitkomst geeft (#865).** Laatste openstaande acceptatiecriterium van #816/#865: zonder deze test
  konden de twee lezers van de tabel stilzwijgend uit elkaar drijven. Nieuw script
  `scripts/ci/Test-TierMappingConsistency.ps1` toetst elke tier uit de tabel plus een bewust
  onbekende naam; draait als stap in `Build FunctionApp + BlazorAdmin` (geen database, geen
  secrets, ook bruikbaar op een fork). Detecteert en compenseert automatisch twee WSL-
  eigenaardigheden die tijdens het bouwen aan het licht kwamen (relevant voor lokale Windows-
  runs waar `bash` naar de WSL-launcher wijst i.p.v. Git Bash): WSL forwardt Windows-
  omgevingsvariabelen alleen via `WSLENV`, en vertaalt een los Windows-pad niet automatisch naar
  `/mnt/c/...`. Empirisch bewezen dat de test daadwerkelijk drift detecteert: een tijdelijk
  geïnjecteerd verschil tussen beide kanten liet de test falen; na herstel weer groen.
- **Synchronisatie- en stagingpad vertaald naar de Postgres-tier: `GET /api/postgres/sync-matches`,
  de timertrigger, en `AdminSyncFunction.Trigger` (issue 890).** `PostgresSyncPipeline` orkestreert
  fetch → `stg.*` → `his.*` met `PostgresMergeOrchestrator` (#818) voor het schema-/mergewerk; de
  drie SQL-Server-specifieke `IF EXISTS ... ELSE IF ...`-staging-guards (programma-dedup,
  uitslagen-upsert-of-alleen-invoegen-als-niet-toekomstig) zijn vertaald naar expliciete
  `SELECT`/`UPDATE`/`INSERT`-stappen in C#, met de datumvergelijking als ordinale stringvergelijking
  i.p.v. `CONVERT(..., 127)`. `Team`/`Match`/`MatchDetails`-modellen gedupliceerd in
  `FunctionApp.Postgres/Sync/SportlinkModels.cs` (aparte implementatieboom, geen referentie naar
  `FunctionApp`). Empirisch geverifieerd tegen een wegwerp-Postgres-container met de bestaande,
  tier-onafhankelijke `SportlinkFixtureServer` (#867): teams/programma/uitslagen/matchdetails komen
  correct in `his.*` terecht, de uitslagen-verrijking overschrijft de programma-rij zoals verwacht,
  en een tweede identieke run blijft idempotent (geen dubbele rijen). **Bewust niet in deze ronde,
  gedocumenteerd als tijdelijk gat:** seizoensgrenzen (`dbo.Season` is niet geport — de standaard-
  synchronisatie gebruikt dezelfde vaste fallback die de SQL Server-tier al gebruikt zodra
  `dbo.Season` onbereikbaar is; de reset-modus met een specifiek seizoen geeft een expliciete 501),
  teamcanonicalisatie (al best-effort in het origineel) en
  `MarkeerVervallenGeplandeWedstrijdenAsync` (in het origineel juist ongeguard — hier ontbreekt dus
  écht gedrag, geen equivalent).
- **E-mailpersistentie en teamresolutie vertaald naar de Postgres-tier (issue 889).**
  `SqlEmailPersistenceRepository` (audit-trail/dedup, 15 methoden), `LearningMomentRepository`
  en `TeamCandidateRepository`/`TeamAliasLearningService`. `SCOPE_IDENTITY()` → `RETURNING id`,
  unique-violation-detectie → `PostgresErrorCodes.UniqueViolation`, de alias-upsert → `INSERT …
  ON CONFLICT DO UPDATE`. **Architectuurrefactor:** `TeamNaamNormalisatie.cs` verhuisd naar
  `Planner.Shared/` (in tegenstelling tot #888's `LeeftijdNormalisatie`, die als tijdelijke schuld
  gedupliceerd bleef) — CLAUDE.md's harde regel "normalisatie hoort op precies één plek" liet geen
  tweede kopie toe. Negen SQL Server-tier-bestanden aangepast, volledige testsuite (431 tests) en de
  verhuisde normalisatietests (59 tests, nu in `Planner.Shared.Tests`) slagen ongewijzigd. Empirisch
  geverifieerd tegen een wegwerp-Postgres-container: dedup-exceptie, reply-detectie,
  classificatiecorrectie, en het expliciete acceptatiecriterium van dit issue — een geleerde
  teamalias telt pas mee ná handmatige validatie. Bewust niet in deze ronde:
  `TeamCanonicalisatieService` (AI-disambiguatie-orkestratie) en de e-mail-AI-pijplijn
  (`BerichtAiService`/`EmailProcessorFunction`/`EmailGraphService`, >2700 regels zonder directe
  SQL-toegang, al buiten dit issue's eigen scope).
- **Eerste planner-endpoint vertaald naar de Postgres-tier: `GET /api/planner/veldbezetting`
  (issue 888).** Bewijst de twee valkuilen die het issue zelf noemt: `OUTER APPLY` → 
  `LEFT JOIN LATERAL … ON TRUE` (tweede plek na #819's plannerview) en
  `LeeftijdNormalisatie.SqlExpr` → `PostgresLeeftijdNormalisatie.SqlExpr` (`+`→`||`,
  `LIKE`→`ILIKE` waar SQL Server's collatie al hoofdletterongevoelig was). Empirisch
  geverifieerd tegen een wegwerp-Postgres-container: zowel het ALLSTARS-democlubpad
  (teamnaam-extractie) als een "echte" primaire-clubpad (`his.teams`-LATERAL-JOIN +
  leeftijdsnormalisatie) leveren de verwachte leeftijdscategorie en wedstrijdduur op. De overige elf
  planner-endpoints (auto-plan/FieldScheduler-engine, herplannen, teamrooster, beschikbaarheid) zijn
  aanzienlijk groter (samen >1600 regels bedrijfslogica) en blijven open scope op issue 888.
- **Alle zestien beheer-endpointparen vertaald naar de Postgres-tier (#887), plus de gedeelde
  admin-infrastructuur die ze allemaal gebruiken.** `FunctionApp.Postgres/Admin/EasyAuthHelper.cs`
  en `AdminEndpoint.cs` (bewuste kopieën van hun SQL Server-tegenhangers — geen gedeelde
  abstractie), `PostgresAppSettings` en `PostgresSystemUtilities.WaitForDatabaseAsync`. Vertaald:
  Clubs, Speeltijden, VeldPeriode, VeldBeschikbaarheid (incl. de Velden-CRUD die daarin meelift),
  VeldTraining, VoorkeurTijden/TeamRegels, UitgeslotenEmail, TeamAliassen, Templates, Teams,
  Settings (incl. geocode), Theme, Sync (status), EmailLog, Leermomenten, Teambegeleiding
  (GetTeams/GetBegeleiders/Import) — elk empirisch geverifieerd met een volledige CRUD-cyclus tegen
  een wegwerp-Postgres-container, niet alleen `dotnet build`. Vier nieuwe migraties
  (`003_admin_tables.sql` t/m `005_appsettings_theme_assets.sql`) leveren de ontbrekende tabellen en
  kolommen (Teams, TeamAliassen, TeamRegels, TeamVoorkeurTijden, UitgeslotenEmailAdressen,
  VeldPeriode, VeldBeschikbaarheid, VeldTraining, EmailTemplateInstellingen, AppSettingsAudit,
  `planner.EmailVerwerking`, `planner.ClassificatieCorrectie`, `appsettings.faviconurl/logourl`).
  Twee genuine Postgres-vs-SQL-Server-verschillen empirisch aangetroffen en gefixt: impliciete
  tekst→numeriek-conversie bestaat niet in Postgres (dynamische AppSettings-UPDATE kreeg een
  expliciete `::type`-cast per veld), en Npgsql weigert een `DateTime` met `Kind=Unspecified` voor
  een `TIMESTAMPTZ`-parameter (EmailLog-datumfilters kregen `DateTime.SpecifyKind(…, Utc)`).
  `AdminSyncFunction.Trigger` en `AdminTeambegeleidingFunction.Doorsturen` zijn bewuste 501-stubs
  die op resp. issue 890 (ETL-pipeline) en issue 889 (e-mailverzend-/teamresolutielaag) wachten —
  geen gemiste scope, een expliciet gedocumenteerde afhankelijkheid op nog niet gestart werk.
  Tijdens de eerste vertaling ook ontdekt: `public.speeltijden` miste drie kolommen ten opzichte van
  de SQL Server-tier — apart getrackt en gefixt, zie issue 893.
- **AllStars-demodata voor de Postgres-tier, deel 1 van issue 862: hetzelfde rijcontract als de
  SQL Server-tier.** `Database.Postgres/migrations/006_allstars_demodata.sql` (velden=3,
  veldbeschikbaarheid=21, speeltijden gekopieerd van de primaire club, teamregels=1 — automatisch
  toegepast, deze tabellen bestaan altijd) en
  `scripts/migrations/003-seed-allstars-demo-matches-postgres.sql` (teams=28, teambegeleiding=28,
  wedstrijden=224 — los, expliciet aan te roepen script, want `his.teams`/`his.matches` bestaan pas
  na de eerste Postgres-Sportlink-sync, dezelfde les als issue 856). Een teamregels-demorij voor de
  democlub bestond nog niet op geen van beide tiers — toegevoegd aan beide. Empirisch geverifieerd
  tegen een wegwerp-Postgres-container (inclusief de his.teams/his.matches-simulatie via de
  letterlijke PostgresSchemaGenerator-output): exact dezelfde zeven aantallen als het SQL
  Server-contract, idempotent, en beide faalpaden (democlub ontbreekt; sync nog niet gelopen) geven
  een duidelijke foutmelding. Deel 2 (circa elf tabellen zonder demodata op beide tiers, plus een
  dekkingscontrole per GUI-route) is bewust niet in deze ronde meegenomen — blijft open op issue 862.
- **Vier AVG-opschoonprocedures vertaald naar de Postgres-tier (issue 861).**
  `Database.Postgres/PostgresCleanupProcedures.cs` (C#-methoden, zelfde architectuurkeuze als #818's
  `PostgresMergeOrchestrator`) plus twee nieuwe timer-triggered functies in
  `FunctionApp.Postgres/Email/` (`CleanupEmailVerwerkingFunction`, `CleanupTeambegeleidingFunction`)
  met dezelfde CRON-schema's als de SQL Server-tier. Dekt `planner.emailverwerking`,
  `planner.classificatiecorrectie`, `avg.teambegeleiding` en `avg.importlog` — elk met de
  twee-fase-anonimiseer-dan-verwijder-logica van het origineel, inclusief de FK-opruimvolgorde
  (#424) die een jonge correctierij verwijdert zodra hij naar een oude, te verwijderen e-mailrij
  verwijst. Empirisch geverifieerd tegen een wegwerp-Postgres-container met vijf voorbereide rijen
  op uiteenlopende leeftijden (5/45/100/120/10 dagen): exact de verwachte anonimisering/verwijdering
  per venster, inclusief het lastige FK-scenario (jonge correctierij, oude ouderrij). Bewust niet in
  deze ronde: `sp_CreateDateTable`/`sp_UpdateSeasonTable` (wachten op issue 890, geen Postgres-
  migratie voor `dbo.Season`/`dbo.DateTable` nog) en de drie `pub.*`-rapportageviews (expliciet
  laten vervallen — nul consumenten in de broncode, conform de optie die het issue zelf aanbiedt).
  Losstaande, ongefixte bevinding gemeld voor #888: `PostgresPlannerViewGenerator.CreateView` (#819)
  wordt vandaag alleen door tests uitgevoerd, niet door een migratie of applicatiecode.
- **`FunctionApp.Postgres` — de applicatie-datalaag voor de Postgres-tier bestaat nu daadwerkelijk**,
  na epic #815's grootste ontbrekende stuk (#860, uitgewerkt naar vijf sub-issues). Een minimaal,
  zelfstandig Azure Functions isolated-worker-project (net9.0) met een eigen configuratielaag
  (`PostgresDatabaseConfig`, connectiestring via `POSTGRES_CONNECTION_STRING` — dezelfde naam als
  het bestaande migratiepad) en een `/api/health` in hetzelfde format als de SQL Server-tier
  (`tier="Postgres"`, `provider="Npgsql"`, `serverVersion` via `SHOW server_version`).
  `scripts/ci/database-tiers.json`'s Postgres-rij staat nu op `"built": true` — de tier-resolver
  levert voortaan een geldig projectpad op. Empirisch bevestigd: `func start` tegen een
  wegwerp-Postgres-container levert een werkende `/api/health` op met de echte, live opgehaalde
  serverversie. De feitelijke functionaliteit (beheer-, planner-, e-mail- en synchronisatiepaden)
  volgt in vier vervolgissues (#887-#890) — dit levert uitsluitend de projectopzet zelf. (#891)
- **`/api/health` toont nu aantoonbaar met welke databasetier en -driver het draait, en het
  daadwerkelijke versienummer van de databaseserver.** Drie nieuwe, puur additieve velden: `tier`
  en `provider` komen uit build-time assembly-metadata (nooit een runtime-gok), dus ook gevuld
  wanneer de database onbereikbaar is; `serverVersion` (`SERVERPROPERTY('ProductVersion')`) komt
  aantoonbaar uit de database zelf en is alleen gevuld als die online is. Verbindingen van de
  applicatie zijn voortaan ook herkenbaar aan een `ApplicationName` op de connection string — een
  onafhankelijke bevestiging naast wat de applicatie over zichzelf zegt. Bestaand gedrag van de
  statusbewaking in de Admin GUI is ongewijzigd (leest alleen `status`/`database`, negeert onbekende
  velden). `docs/API.md` en `docs/api-standaarden/openapi.yaml`/`.json` bijgewerkt. (#863)
- **De Postgres-tier-integratietests draaien voortaan automatisch in CI in plaats van
  onvoorwaardelijk uitgeschakeld te staan.** `PostgresFactAttribute`/`PostgresTheoryAttribute`
  (`Database.Postgres.Tests/PostgresIntegrationTestAttributes.cs`) vervangen de losse
  `[Fact(Skip="...")]`/`[Theory(Skip="...")]` op alle 22 integratietests: zichtbaar overgeslagen
  (met reden in de testuitvoer) zonder `POSTGRES_TEST_CONNECTION_STRING`, onveranderd draaiend
  zodra die gezet is — zonder enige codewijziging. De CI-job "PostDeployment op verse
  Postgres-database" zet die variabele nu en draait de volledige testsuite na de migratiestap,
  tegen de instantie die de job zelf al opzet. `docs/VERIFICATIE-SCRIPTS.md` beschrijft hoe je
  dezelfde tests lokaal tegen een eigen wegwerpcontainer draait. (#866)
- **Eén centrale schakelaar (`EgressGuard`) die alle uitgaande integraties blokkeert buiten
  productie** — de Sportlink-synchronisatie (timer-trigger), GitHub-issue-rapportage, e-mail via
  Microsoft Graph en de AI-diensten. Herkent productie aan `WEBSITE_SITE_NAME` (dezelfde signaal
  die `EasyAuthHelper` al gebruikt); lokaal en in CI blijven deze integraties altijd geblokkeerd,
  ook als een secret (`OpenAiApiKey`, `GitHubPat`, Graph-credentials) toevallig wél geconfigureerd
  is. Vervangt vier losse, impliciete "is dit geconfigureerd?"-controles door één expliciete poort.
  Tegelijk gefixt: de bedoelde per-club synchronisatie-rem (`SyncEnabled`-instelling) bleek dode
  code — `syncEnabled` werd nooit in de instellingencache gezet, dus de vergelijking met `"0"` in
  `Function1.cs` kon nooit waar zijn. `docs/DEVELOPER-SETUP.md` §5.1 beschrijft hoe je lokaal werkt
  zonder externe diensten te raken, inclusief de expliciete opt-in voor een bewuste, eenmalige
  handmatige test. (#857)
- **Een lokale fixtureserver voor de Sportlink-synchronisatie, plus een end-to-end-test die het
  volledige synchronisatiepad bewijst zonder de echte Sportlink-API te raken.**
  `SportlinkFixtureServer` (`FunctionApp.Tests/Sync/`) is een minimale, wegwerpbare HTTP-server met
  opgenomen antwoorden in het echte gegevensformaat (velden en datumnotaties uit
  FunctionApp/CLAUDE.md's Sportlink-API-referentie, niet uit de demodata — die twee verschillen
  net op het punt waar database-engines ook verschillen: datuminterpretatie). De nieuwe test
  (`SportlinkFixtureSyncIntegrationTests`) draait `SportlinkSyncPipeline.RunSyncAsync` tweemaal
  tegen die fixture en bewijst zo zowel dat het volledige pad werkt als dat een tweede run met
  identieke brondata geen duplicaten oplevert en `mta_modified` niet bijwerkt op ongewijzigde rijen.
  Bijkomend gefixt tijdens het bouwen hiervan: `SystemUtilities.AppSettings`' procesbrede statische
  instellingencache had geen manier om in een test te vullen zonder een echte databaseoproep, en
  geen manier om af te sluiten — nu via `SetForTests`/`ResetForTests` (test-only, internal).
  Testparallellisme staat voortaan projectbreed uit voor `FunctionApp.Tests` (net als eerder al voor
  `Database.Postgres.Tests`), want die cache is gedeeld met andere testklassen. `docs/DEVELOPER-SETUP.md`
  beschrijft hoe je dit lokaal draait. **Bewust nog niet gedekt:** de Postgres-tier heeft nog geen
  eigen synchronisatiepad om tegen te testen (#860); wiring in CI is de scope van #866. Zie issue 867.
- **Een zelftest die bewijst dat een databasetier daadwerkelijk werkt, in plaats van dat de
  onderdelen compileren.** `scripts/dev/Test-PostgresTier.ps1` zet een wegwerpdatabase op, rolt het
  schema uit, laadt de demodata, en controleert per stap of het resultaat klopt — met exacte
  rijaantallen, niet met "er ging niets mis". De bijbehorende skill opent daarna alle
  beheerpagina's in een echte browser en controleert per pagina of de demogegevens ook echt
  zichtbaar zijn. Drie ontwerpkeuzes maken het verschil met de bestaande controles: een stap die
  niet uitgevoerd kon worden geldt als mislukt (niet als overgeslagen), een pagina zonder
  demogegevens krijgt de status "niet getest" (niet "goed"), en de lijst met te controleren
  pagina's wordt bij elke run vergeleken met de werkelijke pagina's in de broncode — zodat een
  controle op een verdwenen pagina niet jarenlang groen kan blijven staan, wat nu wél gebeurt.
  De zelftest is nog niet compleet: de stappen die een draaiende applicatie op de nieuwe tier
  vereisen staan bewust op 'geblokkeerd' tot die er is. Zie issue #851.
- `docker-compose.selftest.yml` — een aparte wegwerpdatabase voor die zelftest, met een eigen
  poort en zonder opslagvolume, zodat de ontwikkeldatabase er niet door geraakt kan worden. Hij
  draait bewust op Nederlandse tijd en niet op UTC: een tijdzonefout in de tijdstempels is op een
  UTC-server namelijk onzichtbaar. Zie issue #851.

### Fixed
- **CI-job "PostDeployment op verse Postgres-database" faalde deterministisch op een verse database
  (issue 888 vervolg, gevonden tijdens het verifiëren van deze PR's eigen CI-run).** De workflow
  zette een synthetische `CIPRIMARY`-clubrij op `syncenabled = true` puur om #862's
  speeltijden-kopieerstap iets te laten kopiëren — die kopieerquery filtert zelf niet op
  `syncenabled` (`MIN(clubcode) WHERE clubcode <> demo_club`), dus dat was nooit nodig geweest.
  Bijwerking: `planner.alle_wedstrijden_op_veld_ruw` (en zijn SQL Server-origineel) kiest de
  "primaire club" via `CROSS JOIN LATERAL ... WHERE syncenabled = true ORDER BY clubcode LIMIT 1`
  en filtert daarna ELKE wedstrijd van ELKE club op DIE ene club se accommodatie — correct zodra er
  precies één syncenabled-club is (de architectuurkeuze uit CLAUDE.md), maar `CIPRIMARY` (zonder
  accommodatie, sorteert vóór elke `testclub-*`) werd zo de gekozen rij en liet elk
  Competitie-wedstrijdonderzoek in `FunctionApp.Postgres.Tests` stilzwijgend leeg terugkomen — geen
  foutmelding, gewoon een lege collectie. `CIPRIMARY` staat nu op `syncenabled = false`.
- **Een herplanverzoek indienen sloeg altijd stuk op de SQL Server-tier (issue 888 vervolg,
  gevonden tijdens de Postgres-vertaling).** `PlannerMatchRepository.SaveHerplanVerzoekAsync` miste
  `ClubCode` volledig in de INSERT, terwijl `[planner].[HerplanVerzoeken].[ClubCode]` `NOT NULL` is
  zonder `DEFAULT` — elke aanroep van `POST /api/planner/herplan-bevestig` gooide een SQL-fout in
  plaats van een herplanverzoek op te slaan. Niet zichtbaar in de bestaande testsuite, die dit
  pad niet dekte. `clubCode` is nu een optionele parameter door de hele aanroepketen, met dezelfde
  `ClubScope.Resolve`-terugval naar de primaire club als de rest van deze repository.
- **De zelftest stond stil op rood en de plannerlaag was volledig ongedekt (issue 888 vervolg).**
  Drie dingen. (1) Poort G6 van de zelftest was daadwerkelijk rood: het endpoint voor
  e-mailsjablonen was aan de verwachtingenlijst toegevoegd zonder bijbehorende controle, en het
  script rekent dat — terecht — als een fout in plaats van als iets om over te slaan. Nu voorzien
  van een echte inhoudscontrole. (2) De twee plannerpagina's van de nieuwe databasetier stonden
  in het geheel niet in de verwachtingenlijst en werden dus door niets bewaakt; de veldbezetting
  wordt nu per run gecontroleerd op een dag waarop er aantoonbaar demowedstrijden staan (de datum
  wordt berekend, niet vastgelegd, anders verloopt hij binnen een week). (3) De plannercode van de
  nieuwe tier had geen enkele blijvende test; het enige schrijfpad erin is nu vastgelegd in zes
  tests, inclusief de regel dat een geleerde teamnaam pas meetelt ná goedkeuring. Dat die tests
  werkelijk iets bewaken is apart gemeten: met die regel tijdelijk uit de code gesloopt wordt
  precies de bijbehorende test rood. Tijdens dit werk bleek de teamroosterpagina in de zelftest
  principieel nog niet te controleren — vastgelegd als issue #931 en zichtbaar geblokkeerd in
  plaats van weggelaten.
- **AVG-bewaartermijn: de instellingen-audittrail werd op de Postgres-tier nooit opgeschoond
  (issue 861 vervolg).** `public.appsettingsaudit` legt bij elke instellingswijziging vast wie hem
  doorvoerde, en oude/nieuwe waarden kunnen e-mailadressen bevatten — beide persoonsgegevens. De
  tabel én de bewaartermijn-instelling bestonden al op deze tier, maar er was niets dat er ooit
  naar handelde: rijen bleven onbeperkt staan, in strijd met AVG art. 5 lid 1 sub e
  (opslagbeperking). De migratie die de tabel aanmaakte benoemde dit gat zelf al als openstaand
  werk. Nu voorzien van dezelfde maandelijkse opschoontaak als de SQL Server-tier, inclusief de
  drietraps-terugval voor de bewaartermijn (primaire club → willekeurige club → 730 dagen). Een
  onzinnige instelling (0 of negatief) valt bewust terug op de default in plaats van alles te
  verwijderen. Vastgelegd in zes blijvende integratietests; die zijn aantoonbaar
  onderscheidend — met de terugvalbescherming er tijdelijk uit gesloopt worden er twee rood.
- **De automatische controles voor de Postgres-tier deelden één database en zaten elkaar in de weg (#925).**
  Eén testverzameling breekt de database met opzet af om te controleren of ze correct opnieuw wordt
  opgebouwd; alles wat daarna draaide, kreeg een halve database te zien. Dat leverde deze week twee
  keer een foutmelding op die niets met de eigenlijke wijziging te maken had. Elke verzameling
  krijgt nu een eigen database, en een extra controle bewaakt dat de ene de andere niet meer kan
  raken. Die controle is aantoonbaar: teruggezet naar de oude opzet slaat hij aan.
- **Op de Postgres-tier zou de synchronisatie op termijn stilvallen.** Het seizoensoverzicht waaruit
  de synchronisatie afleidt hoe ver vooruit ze wedstrijden ophaalt, werd daar alleen bij de
  installatie gevuld en daarna nooit meer aangevuld — anders dan op de bestaande tier, waar dat bij
  elke uitrol opnieuw gebeurt. Een installatie die lang genoeg meedraait raakte zo door haar
  seizoenen heen, waarna het ophaalvenster in het verleden kwam te liggen en er niets meer werd
  opgehaald. De synchronisatie vult het overzicht nu zelf aan, vanaf twee maanden vóór de start van
  een nieuw seizoen — precies zoals de bestaande tier het doet. Zowel de situatie vóór als na de fix
  is gemeten, en een opzettelijk faalscenario bevestigde dat de controle het verschil ziet. Zie
  issue 861.
- **Een testcontrole voor de Postgres-tier kon willekeurig omvallen.** Drie van de tests uit de
  nieuwe Postgres-testsuite slaagden alleen als ze in een bepaalde volgorde draaiden, en die
  volgorde ligt niet vast. Gemeten over vier verse databases: twee keer groen, twee keer rood met
  exact dezelfde code. Opgelost; vijf achtereenvolgende metingen zijn nu groen. Zie issue #890.
- **E-mailtemplate opslaan kon een onvolledig audit-spoor achterlaten, op beide databasetiers
  (#916).** `AdminTemplatesFunction.Put` deed de template-upsert en de auditlog-insert als twee
  losse, niet-getransactioneerde statements — een fout tussen de twee liet de templatewijziging
  wél doorgevoerd zien terwijl er geen auditrij bijkwam. Geen dataverlies (in tegenstelling tot
  #913), wel een onvolledige audittrail voor een wijziging die wél had plaatsgevonden. Beide
  tiers wrappen dit nu in één transactie, hetzelfde patroon dat `AdminSettingsFunction.Put` al
  correct toepaste. Empirisch geverifieerd op beide tiers (wegwerp-`postgres:16`-container en een
  wegwerpdatabase op de lokale SQL-Server-2022-container): een opzettelijk geforceerde
  constraintfout in de audit-insert laat de eerder geslaagde templatewijziging nu volledig
  terugdraaien in plaats van achter te blijven — per tier bevestigd met drie scenario's (bug
  reproduceerbaar zónder transactie, teruggedraaid mét transactie, happy path voert beide rijen door).
- **De synchronisatietimer van de Postgres-tier startte nooit bij wie het configuratiesjabloon
  volgde.** `FunctionApp.Postgres/local.settings.template.json` miste `FETCH_SCHEDULE`, waardoor
  de functiehost wel opkwam maar `PostgresFetchAndStoreApiData` permanent in foutstatus stond —
  zichtbaar in het opstartlog, onzichtbaar voor wie alleen de HTTP-endpoints uitprobeerde.
  Gevonden doordat de nieuwe zelftest-poort G5 op indexeringsfouten controleert (issue 909).
- **Postgres-tier: teambegeleiding-import kon de club zonder data achterlaten bij een fout
  halverwege (#913).** `AdminTeambegeleidingFunction.Import` deed de delete, de per-rij-insert
  en de auditlog-insert als drie losse, niet-getransactioneerde stappen — een crash tussen de
  delete en de insert-lus liet de club zonder teambegeleidingsdata achter, terwijl
  `Database.Postgres/TeambegeleidingImporter` (issue 824) precies deze atomiciteit al gebouwd,
  gereviewd en getest had, maar hier nooit werd aangeroepen. Het endpoint delegeert nu naar die
  bestaande implementatie in plaats van de databaselaag opnieuw te bouwen. Empirisch geverifieerd
  tegen een wegwerp-Postgres-container: een tweede import die halverwege faalt (een te lange
  teamnaam) laat de data van de voorgaande, geslaagde import nu volledig intact — vóór deze fix zou
  de delete al zijn doorgevoerd.
- **Postgres-tier: teamherkenning kon stilzwijgend falen bij afwijkende hoofdlettergebruik, en
  stond een casing-only-duplicaatteam toe waar de SQL Server-tier dat al weigerde (issue 820,
  vervolgronde op #869).** Postgres' default-collatie is case-sensitief; de bij #889 gebouwde
  `TeamCandidateRepository`/`TeamAliasLearningService` vergeleken `teamnaamgenormaliseerd`/
  `ruwetekst`/`ruwetekstgenormaliseerd` nog kaal, en `public.teams`/`public.teamaliassen` (#887)
  hadden nog gewone `UNIQUE`-constraints. Nieuwe migratie
  `Database.Postgres/migrations/007_teams_collation_fix.sql` vervangt die door expression-based
  unique indexes op `upper(...)`; de repository-laag vergelijkt nu net als de SQL Server-tier
  (#869) expliciet via `UPPER(...)`, inclusief `ON CONFLICT (clubcode, upper(ruwetekst))`.
  Empirisch geverifieerd tegen een wegwerp-Postgres-container: een casing-only-duplicaat wordt
  geweigerd, teamlookup slaagt ondanks afwijkende opgeslagen casing, en een herhaalde alias-melding
  met andere casing verhoogt de teller in plaats van te dupliceren. **Blijft open:** de audit/replay
  tegen echte historische productiedata vereist toegang tot echte clubdata en is daarom niet
  autonoom uitgevoerd — zie issue #820.

### Changed
- De vertaling van de gekozen databasetier naar het bijbehorende project staat nu in één
  gegevensbestand (`scripts/ci/database-tiers.json`) in plaats van in het CI-script. De
  deploy-pijplijn en de lokale scripts lezen daardoor dezelfde bron — anders zou de mapping op
  twee plekken bijgehouden moeten worden, precies wat bij het opzetten van het tier-mechanisme
  voorkomen moest worden. Gedrag is ongewijzigd: een ontbrekende of onbekende waarde faalt nog
  steeds hard. Nieuw is dat een geldige tier waarvan het project nog niet bestaat een eigen
  foutcode geeft, zodat een verificatiescript dat kan onderscheiden van een echte fout. (#865)
- **Audit-log entries in `dbo.AppSettingsAudit` ouder dan de bewaartermijn worden nu automatisch
  opgeruimd (AVG-bewaartermijn).** Elke instellingenwijziging in Beheer → Instellingen werd tot nu
  toe voor onbepaalde tijd bewaard, inclusief de naam van de beheerder en eventuele
  e-mailadressen in de gewijzigde waarde. Een nieuwe maandelijkse achtergrondtaak verwijdert
  rijen ouder dan de ingestelde bewaartermijn (standaard 730 dagen / 24 maanden — instelbaar via
  `dbo.AppSettings.AppSettingsAuditBewaarDagen`, zonder dat een nieuwe versie nodig is). (#781)
- **De lokale ontwikkelomgeving draait nu ook op macOS (Apple Silicon), naast Windows.** Alle
  dev-scripts (`Start-Debug.ps1`, `Stop-Debug.ps1`, `Test-App.ps1`, `Bump-Build.ps1`,
  `smoke-test.ps1`) werken op beide platforms. Concreet: poortdetectie loopt via een
  cross-platform .NET-API in plaats van `Get-NetTCPConnection`, de procesboom-teardown gebruikt
  op macOS `ps` in plaats van WMI, de tijdelijke map wordt platform-onafhankelijk bepaald
  (`$env:TEMP` bestaat niet op macOS), en alle padverwijzingen gebruiken forward slashes — een
  backslash is op macOS namelijk een geldig teken ín een bestandsnaam en geen scheidingsteken.
  Op macOS schrijft `Start-Debug.ps1` de output van elke service naar een logbestand, omdat
  daar geen apart consolevenster geopend kan worden. Windows-gedrag is ongewijzigd. (#800)
- `sportlink-wedstrijdzaken.slnf` — een solution filter met de drie .NET-projecten. Nodig omdat
  het databaseproject een verouderd Visual Studio-formaat heeft dat buiten Windows niet te
  bouwen is; `dotnet build sportlink-wedstrijdzaken.slnf` werkt wél op beide platforms. (#800)
- `.gitattributes` — legt vast dat shell-scripts en git-hooks LF-regeleindes houden, zodat een
  commit vanaf Windows de hooks op macOS niet onbruikbaar kan maken. (#800)
- `docker-compose.yml` — de lokale ontwikkeldatabase draait nu op **beide** platforms als
  SQL Server 2022 in een container (`docker compose up -d`). Eén image, één poort, één
  verbindingsreeks, dezelfde stappen op Windows en macOS. Het SA-wachtwoord komt uit een
  lokaal `.env`-bestand en staat niet in de repository. (#800)
- **Beheerders kunnen nu een periode instellen op Instellingen → Velden, zoals "Zomerstop" of
  "Competitie", en een veldbeschikbaarheid-venster daaraan koppelen.** Een venster zonder periode
  blijft het hele jaar gelden zoals voorheen; een venster gekoppeld aan een periode geldt
  uitsluitend terwijl die periode loopt. Zo hoeft een club niet langer twee keer per jaar
  handmatig vensters toe te voegen en weer te verwijderen om de zomerstop te overbruggen — de
  velden die doordeweeks alleen tijdens de zomerstop bespeelbaar zijn, krijgen nu hun eigen
  periode-gebonden venster naast het reguliere competitieschema. Bestaande vensters blijven
  ongewijzigd werken (geen periode = standaardregime, exact zoals vóór deze wijziging). (#581)
- **`Database.Postgres/`: de eerste bouwsteen van de Postgres-tier (epic #815) — een C#-schemadefinitie
  die zowel de stg- als de his-tabel-DDL, de unieke-sleutelindex en het upsert-/change-detection-statement
  genereert voor de drie bestaande ETL-entiteiten (teams, matches, matchdetails).** Bewust géén
  gedeelde abstractie met de bestaande SQL Server-laag (die blijft functioneel ongewijzigd), en géén
  afhankelijkheid van Postgres' eigen systeemcatalogus tijdens runtime. Business-key-kolommen die
  NULL-baar zijn (zoals `poulecode`) krijgen een gegenereerde, nooit-NULL synthetische sleutelkolom
  — anders zou Postgres' `ON CONFLICT` een NULL-waarde als "nieuwe rij" behandelen in plaats van de
  bestaande bij te werken. Nog geen live databaseverbinding vanuit de FunctionApp zelf: dat is de
  scope van latere sub-issues (#821 e.v.). Empirisch geverifieerd tegen een lokale wegwerp-Postgres
  16-container, inclusief het NULL-in-compositesleutel-scenario. (#818)
- **Postgres-vertaling van de planner-kernview `planner.AlleWedstrijdenOpVeld`** (epic #815):
  `Database.Postgres/PostgresPlannerViewGenerator.cs` + `PostgresPlannerAvailabilityReader.cs`.
  De veldresolutie (Sportlink-veldstring "veld 1 A" → veldnummer + subpositie) is bewust
  **niet** opnieuw in SQL herbouwd — dat zou een derde, onafhankelijke kopie zijn naast de
  bestaande T-SQL-`OUTER APPLY` en de C#-implementatie (bewaakt door `VeldResolutieDriftTests`).
  In plaats daarvan is die matching-logica geëxtraheerd naar het nieuwe, tier-agnostische
  project `Planner.Shared/` (`VeldResolver`/`VeldNormalisatie`, pure tekstlogica zonder
  databaseafhankelijkheid) en door zowel `FunctionApp` als `Database.Postgres` hergebruikt —
  `PlannerShared.ResolveVeld`/`AutoPlanService.NormaliseerVeld` zijn nu dunne delegaties,
  gedrag ongewijzigd (115 bestaande planner-tests blijven groen). Empirisch gevonden tijdens de
  integratietests: SQL Server's G-team-detectie werkt ongemerkt door de case-insensitive
  standaardcollatie; Postgres' regex-operator `~` is dat niet en liet G-teams stil uit de
  bezetting vallen bij afwijkende hoofdlettering tussen ClubCode en teamnaam — opgelost met de
  hoofdletterongevoelige variant `~*`. Overige gelijkheidsvergelijkingen in deze view dragen
  hetzelfde class-of-bug totdat #820 een tier-brede collatiefix levert. (#819)
- **`Database.Postgres.Cli` + `MigrationRunner`: genummerde-migratiebestanden-mechanisme voor de
  Postgres-tier.** Een verse club-installatie op Postgres krijgt het huidige schema in één keer via
  genummerde `.sql`-bestanden in `Database.Postgres/migrations/`, bijgehouden in een
  `schema_migrations`-ledger-tabel — geen catalogus-probing-ceremonie zoals het SQL Server
  `PostDeployment`-script nodig heeft voor een jaren-oude, al-draaiende database. Elke toegepaste
  migratie krijgt zijn SHA-256-checksum vastgelegd; een later gewijzigd, al toegepast bestand faalt
  hard in plaats van stilzwijgend opnieuw uit te voeren. Een PostgreSQL advisory lock beschermt
  tegen twee gelijktijdige runners — empirisch gevonden tijdens het testen: de lock moet vóór de
  allereerste DDL-aanraking genomen worden, anders raceten twee runners al op het aanmaken van de
  ledger-tabel zelf. Lokaal draaien via `scripts/dev/Invoke-PostgresMigrations.ps1`.
  `001_baseline.sql` dekt vooralsnog alleen de vier configuratietabellen die de planner-kernview
  (#819) nodig heeft — zie issue #821 voor de resterende, nog niet geporte tabellen.
- **Lokale Postgres-ontwikkelcontainer naast de bestaande SQL Server-container** (#822, epic #815).
  `docker-compose.yml` krijgt een `postgres`-service (image `postgres:16`), bewust achter een
  compose-profile — een gewone `docker compose up -d` start alléén `sqlserver`, niet ongevraagd ook
  Postgres. Credentials via `POSTGRES_USER`/`POSTGRES_PASSWORD`/`POSTGRES_DB` uit hetzelfde lokale
  `.env`-patroon als het bestaande SA-wachtwoord. Nieuw `scripts/dev/Test-PostgresConnection.ps1`
  verifieert connectiviteit via `psql`, de Postgres-tegenhanger van het bestaande
  `sqlcmd`-verificatiepad. Empirisch bevestigd: `postgres:16` is een echt multi-arch image
  (linux/amd64 én linux/arm64) — in tegenstelling tot SQL Server draait dit op Apple Silicon dus
  native, zonder Rosetta-emulatie. macOS-uitvoeringsverificatie kon in deze sessie niet
  plaatsvinden (geen Apple Silicon-hardware beschikbaar) — de configuratie volgt wel consequent de
  bestaande cross-platform-regels. Zie `docs/DEVELOPER-SETUP.md` §4.3.
- **Nieuwe CI-job `PostDeployment op verse Postgres-database`** (#823, epic #815) — de
  Postgres-tegenhanger van de bestaande SQL Server-`fresh-db`-job. Past `Database.Postgres/migrations/`
  twee keer toe via `Database.Postgres.Cli` (#821) tegen een verse Postgres 16-container en bewijst
  daarmee idempotentie. Gebruikt het native GitHub Actions `services:`-blok (aanbevolen boven een
  rauwe `docker run`) met een vast, niet-geheim wegwerpwachtwoord — geen GitHub Secret, want
  `services:`-containers provisioneren vóór elke step (te vroeg voor een in-step gegenereerd
  wachtwoord) en secrets falen sowieso op fork-PR's; de container is volledig geïsoleerd en wordt
  aan het eind van de job vernietigd. Controleert kernobjecten, ClubCode-dekking, exact één
  ledger-rij na de tweede run, en lowercase-identifier-casing. Empirisch gedraaid tegen een
  wegwerpcontainer met dezelfde credentials/queries als de workflow gebruikt.
- **Postgres-equivalent van het AVG-gevoelige database-interactiedeel van de teambegeleiding-import**
  (#824, epic #815): `Database.Postgres/TeambegeleidingImporter.cs` + migratie
  `002_avg_teambegeleiding.sql` (`avg.teambegeleiding`/`avg.importlog`). Native Postgres-COPY
  (binaire import) i.p.v. `SqlBulkCopy`, delete-vóór-insert strikt op één ClubCode (nooit een
  Postgres-equivalent van `TRUNCATE`). Drie bewuste verbeteringen t.o.v. het SQL Server-origineel:
  delete+bulklaad+auditlog-insert lopen nu in één transactie (het origineel deed drie losse,
  niet-getransactioneerde aanroepen), een impliciete clubselectie valideert expliciet
  `syncenabled = true` zodat de AllStars FC-democlub nooit per ongeluk als doelclub voor échte
  persoonsgegevens wordt gekozen, en de AVG #208-staleness-check is nu ClubCode-gescoped (het
  origineel keek over alle clubs heen). De flexibele CSV-kolomherkenning van het originele
  PowerShell-script is hier bewust niet herbouwd — dit levert alleen het geteste, AVG-kritieke
  databasedeel op; zie issue #824 voor de resterende scope. Getest tegen een lokale
  Postgres-devcontainer, uitsluitend met fictieve testdata conform CLAUDE.md's goedgekeurde
  AVG-uitzonderingen.
- **Nieuwe CI-stap `scripts/ci/check-path-casing.sh`** (#825, epic #815): bewaakt dat elke
  padverwijzing in ps1/psm1/md/yml/yaml/csproj-bestanden exact overeenkomt met het daadwerkelijke,
  getrackte bestand. Git's `core.ignorecase=true` (Windows/macOS-default) merkt een
  casing-mismatch lokaal niet op; de Linux-CI-runner (`core.ignorecase=false`) faalt daar hard op
  — specifiek relevant voor de nieuwe `Database.Postgres/`-boom. Nulmeting tegen de huidige
  repo-staat (165 bestanden) is groen; empirisch geverifieerd met geïsoleerde, tijdelijke fixtures
  (niet in de echte repo-tree) dat de guard een bewuste casing-typo detecteert en genest-pad-,
  dotfile- en spatie-bevattende referenties correct negeert.

### Changed
- **De lokale database draait voortaan altijd in Docker, ook op Windows.** Werken tegen een
  rechtstreeks op Windows geïnstalleerde SQL Server-service wordt niet meer ondersteund: dat
  pad werkte alleen op Windows en dwong overal een tweede variant af in scripts én handleiding.
  Gevolg voor bestaande Windows-werkplekken: `Integrated Security=True` in
  `FunctionApp/local.settings.json` vervangen door de SQL-login uit `docs/DEVELOPER-SETUP.md`.
  `Test-App.ps1` meldt dit expliciet met de benodigde stappen als de oude instelling nog
  gebruikt wordt. (#800)

### Removed
- `FunctionApp/setup/pre-debug-check.ps1` en `FunctionApp/setup/setup-local-debug.ps1`. Beide
  gingen uit van een lokaal geïnstalleerde SQL Server op Windows met Windows-authenticatie, en
  waren daarnaast achterhaald (ze verwezen naar poort 7071 en naar F5 in Visual Studio).
  `Start-Debug.ps1` en `Test-App.ps1` dekken deze controles volledig en werken op beide
  platforms. De SQL-scripts in dezelfde map blijven bestaan — die vullen juist een verse
  database. (#800)

### Changed
- **BREAKING CHANGE: de productie-deploy vereist voortaan de repository-variabele `DatabaseTier`.** Epic #815 introduceert een multi-tier databasestrategie (SQL Server → Postgres → SQLite → Cosmos DB voor het e-maillog); dit issue legt vast hoe een fork op build/deploytijd precies één tier kiest — geen gedeelde runtime-abstractie, een aparte, volledig zelfstandige implementatieboom per tier. `deploy.yml` bouwt en publiceert nu het `.csproj` dat bij de gekozen tier hoort via een canonieke resolver (`scripts/ci/resolve-database-tier.sh`); ontbreekt de variabele of staat hij op een onbekende waarde, dan faalt de deploy-workflow hard — er is bewust geen stille terugval naar `SqlServer`. **Migratie-instructie voor bestaande forks:** zet vóór de volgende push naar `main` de variabele `DatabaseTier` op `SqlServer` (de enige vandaag geïmplementeerde waarde) via GitHub → Settings → Secrets and variables → Actions → Variables. Zonder deze stap faalt de eerstvolgende productie-deploy. (#816)

### Fixed
- **Twee race-conditions in de #851-zelftestharness (`scripts/dev/Test-PostgresTier.ps1`,
  `DevServices.psm1`), gevonden bij de eerste echte end-to-end-run van G0/G1.**
  `Wait-ForPostgres` riep `pg_isready` uitsluitend met `-U` aan, zonder `-d <database>` — de
  officiële Postgres-image draait de aanmaak van `POSTGRES_DB` via een tijdelijke, alleen-lokale
  server vóórdat de "echte" server extern gaat luisteren, en `pg_isready` zonder `-d` verbindt
  impliciet met een database die naar de OS-gebruiker is genoemd (altijd meteen aanwezig). Gevolg:
  het script meldde "gereed" terwijl de aangevraagde database `sportlink_selftest` een fractie
  later pas bestond, en de eerstvolgende query crashte met "database … does not exist". Fix:
  `-d $Database` toegevoegd, zelfde database die de aanroeper meteen daarna gebruikt. Daarnaast
  controleerde G1 (`G1.andere-engine.uit`) de SQL Server-poort met één meting direct na `docker
  stop` — op Windows/Docker Desktop kan de host-poortmapping een fractie later loslaten dan het
  containerproces zelf stopt. Fix: een korte polling-lus (max 10s) in plaats van een enkele meting.
  Beide empirisch bevestigd tegen een echte lokale run: G0 en G1 slagen nu reproduceerbaar
  (twee opeenvolgende runs, beide 100% groen op de niet-geblokkeerde poorten).
- **De AllStars-demodata sloeg zichzelf stil over op een verse database (#856).**
  `Script.PostDeployment1.sql` probeerde teams/wedstrijden te zaaien in `his.teams`/`his.matches` —
  tabellen die pas ontstaan bij de eerste Sportlink-sync en op een verse installatie dus nog niet
  bestaan. De oude code ving dat op met een stille `PRINT` + `RETURN`: geen foutmelding, geen
  afwijkende exitcode, HTTP 200 op elke route terwijl de dagplanning, teambegeleidingspagina en
  testdatapagina leeg bleven. Architectuurbesluit (eigenaar, Optie B): de team-/teambegeleiding-/
  wedstrijddemo verhuist naar een los, expliciet aan te roepen script
  (`scripts/migrations/003-seed-allstars-demo-matches.sql`, uit te voeren ná de eerste sync);
  `Script.PostDeployment1.sql` meldt voortaan met een zichtbare `RAISERROR` (i.p.v. de stille
  `PRINT`) of die tabellen al bestaan. Empirisch geverifieerd: het nieuwe script zaait exact 28
  teams, 28 begeleiders en 224 wedstrijden en is idempotent; de `fresh-db`-CI-job bootst dit
  scenario nu ook zelf na en bewaakt deze aantallen. **Nog niet gedekt:** de Postgres-tier heeft
  nog geen eigen demodata-seed (zie issue 862) om ditzelfde probleem in te hebben.
- **`public.speeltijden` (Postgres-tier) miste drie kolommen ten opzichte van `dbo.Speeltijden`**
  (`WedstrijdHelft`, `WedstrijdRust`, `StandaardVoorkeurTijd`, #666) — ontdekt tijdens #887's
  vertaling van `AdminSpeeltijdenRepository`, die alle drie gebruikt. Nieuwe migratie
  (`003_speeltijden_kolommen.sql`) voegt ze toe; de `fresh-db-postgres`-CI-job bewaakt voortaan ook
  deze kolomdekking. Empirisch geverifieerd: migratiepad tweemaal toegepast tegen een
  wegwerp-Postgres-container, idempotent, eindschema komt overeen met de SQL Server-tier. (#893)
- **De Postgres-ETL-boom (`KnownEntities.cs`) week op twee plekken af van de vastgelegde
  lowercase-snake_case-identifier-conventie** (`docs/ARCHITECTUUR-DATABASE-TIERS.md` §3): de
  `ClubCode`-kolom (alle drie entiteiten) en vrijwel de volledige `matchdetails`-entiteit
  (~60 kolommen) waren PascalCase, letterlijk overgenomen uit de SQL Server-brontabellen. Omdat
  elke identifier onvoorwaardelijk gequote wordt, landde die casing letterlijk in de database —
  elke latere, ongequote verwijzing (`WHERE clubcode = @club`) zou daarop stukgelopen zijn. Alle
  kolommen zijn nu lowercase; `EntityDefinition.Create` valideert dit voortaan af bij constructie
  en een nieuwe test bewaakt de daadwerkelijk gegenereerde DDL van alle drie entiteiten tegen
  regressie. Design-afweging vastgelegd in `docs/ARCHITECTUUR-DATABASE-TIERS.md` §9. (#855)
- **Audit-tijdstempels (`mta_inserted`/`mta_modified`/`mta_deleted`) van de Postgres-ETL-his-tabellen
  kregen lokale tijd in plaats van UTC** — `NOW()` in een naïeve `TIMESTAMP`-kolom gebruikt de
  sessietijdzone bij de impliciete cast; draaide de databaseserver niet op UTC, dan stond er lokale
  tijd in een kolom die de rest van de applicatie als UTC behandelt. Exact de regressie die PR #246
  al oploste voor SQL Server, nu voor Postgres. Kolommen zijn nu `TIMESTAMPTZ` (Postgres normaliseert
  die intern altijd naar UTC, ongeacht sessietijdzone — `NOW()` hoefde daardoor niet aangepast te
  worden). Design-afweging vastgelegd in `docs/ARCHITECTUUR-DATABASE-TIERS.md` §8. Empirisch
  bevestigd met een integratietest die de databasesessie expliciet op Europe/Amsterdam zet en
  aantoont dat de geschreven waarde binnen een seconde van de werkelijke UTC-tijd ligt.
  Bijkomend gevonden en gefixt tijdens deze verificatie: `PostgresMergeOrchestrator` maakte het
  `stg`/`his`-schema zelf nooit aan (moest tot nu toe handmatig per test gebeuren); en xUnit's
  standaard testparallellisatie liet meerdere testklassen races op elkaar lopen tegen de gedeelde
  Postgres-testinstantie — testparallellisatie nu uitgeschakeld voor `Database.Postgres.Tests`.
- **De AllStars FC-demodataseed vulde de business-key-bronkolommen (`teamcode`, `lokaleteamcode`,
  `poulecode`) van `his.teams` nooit, alleen de afgeleide sleutelweergave `bk_teams` rechtstreeks.**
  Op SQL Server bleef dat onopgemerkt (`bk_teams` is daar een gewone kolom); op de Postgres-tier
  (#818) is `bk_`  een `GENERATED ALWAYS`-kolom afgeleid uit exact die drie bronkolommen — met
  alle drie `NULL` kregen alle 28 demoteams dezelfde afgeleide sleutel en liet de unieke index er
  nog maar één over. Seed vult nu unieke, herkenbaar-fictieve waarden (`9000000+`, dezelfde
  gereserveerde demo-range als `wedstrijdcode`) in alle drie de kolommen. Design-afweging
  (waarom de bronkolommen vullen i.p.v. de gegenereerde kolom terugzetten naar een gewone kolom)
  vastgelegd in `docs/ARCHITECTUUR-DATABASE-TIERS.md` §7. Empirisch geverifieerd tegen een
  wegwerp-SQL-Server-container: exact 28 rijen, 28 unieke teamcodes, geen enkele NULL meer in de
  drie kolommen. **Geautomatiseerde CI-telling blijft nog open** — de bestaande `fresh-db`-job
  draait de seed tegen een database zonder `his.teams`/`his.matches`, waardoor het hele
  AllStars-blok zich stil overslaat (zie #856, aparte architectuurvraag die aan de eigenaar is
  voorgelegd).
- **`close-released-issues.yml` kon een issue ten onrechte sluiten bij de volgende release als een
  ander, nog niet afgerond issue-nummer toevallig in dezelfde commit-subjectregel voorkwam** (bijv.
  `fix: ... (#820) (#869)` — het PR-referentienummer ná een bewuste, losse kruisverwijzing naar een
  opzettelijk nog open issue). De oude, losse `#[0-9]+`-scan pakte élk nummer in de hele regel; de
  scan matcht nu uitsluitend de titel-conventie `type(#NNN): ...` aan het bégin van de subjectregel
  — hetzelfde onderscheid dat #838 al voor `label-awaiting-release.yml` vastlegde, nu voor de
  workflow die daadwerkelijk sluit in plaats van labelt. Empirisch geverifieerd tegen de laatste 60
  commits van deze repository: de nieuwe scan laat #820/#821 (bewust nog open) en alle
  merge-commit-ruis terecht buiten beeld, en blijft #818/#819/#822/#823/#827/#838 (echt afgerond)
  correct herkennen. (#838)
- **Teamherkenning (`TeamCandidateRepository.cs`) leunde stilzwijgend op SQL Server's case-insensitive
  default-collatie in plaats van expliciet te normaliseren.** Onder de huidige collatie "werkte" een
  kale sleutelvergelijking toevallig; een toekomstige tier met een case-sensitive default (Postgres)
  zou stilzwijgend nul rijen matchen zodra de opgeslagen casing afwijkt van de vers berekende sleutel
  — geen foutmelding, gewoon "team niet gevonden". Alle drie de lookups vergelijken nu expliciet via
  `UPPER(...)`, portable naar elke tier. Zie issue #820 voor het vervolg (Postgres-schema met
  expression-based unique indexes) — dat vereist een nog niet bestaande teamherkenning-datalaag voor
  de Postgres-tier en is bewust niet in deze wijziging meegenomen.
- **`label-awaiting-release.yml` zette 'status: awaiting-release' op issues waar nog niets aan gebouwd was**, zodra een andere PR-body ze ook maar in proza noemde (bijv. een cross-referentietabel of "zie #NNN e.v.") — de #838-fix loste dit eerder alleen voor epics op; #820/#821/#822/#823 liepen dezelfde mislabeling op via gewone sub-issues. De labelloop selecteert nu uitsluitend "sterke" referenties (PR-titel of een sluitend keyword als `Closes #NNN`), dezelfde maatstaf die #630 al voor heropenen gebruikte. (#838)
- **AllStars FC-democlub had geen veldbeschikbaarheid voor maandag t/m donderdag en vrijdag, en de zondagrij werd nooit door de planner gevonden.** De demoseed gebruikte per abuis de .NET-native dagconventie (0=zondag) in plaats van de 1=maandag/7=zondag-conventie die de rest van de applicatie hanteert, en zaaide daardoor maar 2 van de 7 dagen. De UI toonde de foutieve rij als "Dag 0". Seedscript gecorrigeerd naar alle 7 dagen met de juiste conventie; al gezaaide omgevingen herstellen zichzelf bij de volgende deploy. (#812)
- **Database-verbindingen laten de gratis vCore-secondenlimiet niet meer onnodig snel oplopen.** Alle SQL-verbindingen in de FunctionApp draaiden met standaard connection-pooling; een pooled verbinding blijft na afsluiten als actieve sessie op de server staan, wat de free-tier database verhindert automatisch te pauzeren. Pooling staat nu uit voor alle databaseverbindingen. (#808)
- **`Verify-AzureAuthSetup.ps1` rapporteerde de auth-lagen 4 en 5 altijd als FAIL**, ook als ze
  correct waren. Het script zocht `App.razor` en de admin-endpoints één directoryniveau te hoog,
  vond niets, en concludeerde daaruit dat de controles ontbraken. Dit was ook op Windows fout. (#800)
- `scripts/dev/smoke-test.ps1` bepaalde de repository-hoofdmap één niveau te hoog en verwees
  daardoor naar niet-bestaande projectpaden; het script was hierdoor onbruikbaar. (#800)
- `Test-App.ps1` accepteert nu zowel `Server=`/`Database=` als `Data Source=`/`Initial Catalog=`
  in de verbindingsreeks. De eerste schrijfwijze staat in het meegeleverde configuratiesjabloon,
  maar werd niet herkend. (#800)
- **`scripts/dev/Bump-Build.ps1` liet `<Version>` achterlopen op `<AssemblyVersion>`/`<FileVersion>`.**
  De regex voor `<Version>` verwachtte een 3-componenten-waarde, terwijl beide `.csproj`-bestanden
  daar al 4 componenten gebruikten — een gewone build-bump raakte `<Version>` daardoor helemaal
  niet, en zelfs `-NewPatch` faalde stil omdat de waarde nooit matchte. Alle drie de velden
  synchroniseren nu bij elke bump, conform de projectafspraak dat ze altijd gelijk lopen. (#806)
- **Een herhaalde storing opende steeds opnieuw een nieuw GitHub-issue in plaats van een reactie
  op het bestaande.** De zelfherstellende foutmelding controleert bij elke storing of dezelfde
  fout al eerder gemeld is, maar die controle gebruikte de GitHub Search API — die bleek
  onbetrouwbaar met het gebruikte toegangstoken en faalde stil, waarna altijd een nieuw issue
  werd aangemaakt. Twee keer leidde dit tot vijf losse issues voor exact dezelfde storing. De
  controle gebruikt nu de gewone issue-lijst van GitHub in plaats van de zoekfunctie. Een
  herhaalde storing krijgt voortaan een reactie op het bestaande issue (en heropent het als het
  ondertussen gesloten was) in plaats van een duplicaat. (#830)

- **Testmodus stuurt weer een testantwoord naar de reviewer.** In testmodus (`EmailReviewMode=true`) bouwt de AI al sinds een eerdere wijziging een voorgesteld antwoord op, maar dat werd alleen in de database bewaard — nergens te lezen zonder rechtstreekse databasetoegang. Dat testantwoord gaat nu ook naar het ingestelde reviewadres, zoals eerder ook het geval was voordat dit bewust werd uitgeschakeld. Mislukt die verzending, dan blijft het voorstel gewoon in de database staan. (#801)
- **De automatische e-mailverwerking en het handmatig doorsturen van teambegeleiding-vragen gebruiken nu overal dezelfde, centraal geregistreerde opslaglaag voor `planner.EmailVerwerking`.** Beide paden bouwden voorheen op sommige plekken hun eigen kopie van deze laag op in plaats van de gedeelde registratie te gebruiken — onzichtbaar voor de gebruiker, maar daardoor moeilijker betrouwbaar te testen en een risico dat een toekomstige wijziging per ongeluk maar één van de twee paden raakt. Gedrag is ongewijzigd; geverifieerd via de volledige verificatielus inclusief een live doorstuur-test. (#827)
- **De noodmail bij een langdurige database-uitval komt nu betrouwbaar aan, ook zonder frequente herstarts van de achtergrondtaak.** De "al verstuurd"-registratie stond in het geheugen van de lopende taak en kon daardoor verdwijnen zodra die taak opnieuw opstart — het gedrag hing dus af van iets wat niet zichtbaar of controleerbaar was. Die registratie staat nu in de bestaande opslag van de applicatie, dus hij overleeft een herstart. Daarnaast controleert een nieuwe, dagelijkse en volledig losstaande controle rechtstreeks bij Azure of de database uitzonderlijk lang gepauzeerd staat (langer dan een paar uur) — voorheen kwam die controle namelijk alleen aan bod als er toevallig een passend inkomend e-mailbericht was, waardoor er tijdens de uitval van eind augustus 2026 geen enkele melding is verstuurd. Optioneel: deze losstaande controle vereist een eenmalige extra instelling; zonder die instelling blijft alleen de bestaande melding actief. Geen nieuwe Azure-kosten. (#831)
- **Epics blijven niet meer permanent hangen op de status "wacht op release".** Elke keer dat een sub-issue-PR er in de tekst naar verwees (bijvoorbeeld "epic #815"), kreeg het epic-issue dat label opnieuw — maar omdat een epic nooit via een losse release wordt "afgesloten", werd het label daarna nooit meer automatisch verwijderd. Issues met het label `epic` worden nu overgeslagen bij het toekennen van deze status. (#838)

### Security
- **De git-hooks werden op macOS stilzwijgend overgeslagen.** Geen enkel bestand in de repository
  had de executable-vlag, en git negeert een hook zonder die vlag zonder foutmelding — de
  secrets- en AVG-scan zou op een Mac dus helemaal niet draaien terwijl alles groen oogde.
  Beide hooks staan nu als uitvoerbaar geregistreerd. (#800)
- **De AVG-controle op e-mailadressen in documentatie werkte niet op macOS.** De controle
  gebruikte `grep -P`, dat de meegeleverde grep van macOS niet kent; door de foutonderdrukking
  meldde de hook vervolgens "geen persoonsgegevens gevonden" zonder iets te hebben gecontroleerd.
  Omgezet naar een uitdrukking die op beide platforms werkt, met identiek resultaat. (#800)
- `Test-App.ps1` geeft het databasewachtwoord niet langer mee als commandoregel-argument maar via
  een omgevingsvariabele; argumenten zijn op beide platforms zichtbaar in de processenlijst. (#800)

## [2.20.0.0] — 2026-08-09

### Added
- **Teambegeleiding: het "Email Aan"-veld bepaalt nu zelf wie de doorstuur-mail ontvangt.** Voorheen was dit een read-only regeltje om naar Outlook te kopiëren, terwijl de "Vraag doorsturen"-knop altijd naar precies één, server-side bepaalde begeleider mailde — dat verschil was in het scherm niet te zien. Het veld is nu bewerkbaar (standaard gevuld met alle begeleiders van het team), een "Herstel"-knop zet het terug, en de doorstuurkaart toont exact naar wie verstuurd wordt. Verwijder wie niet mee hoeft te lezen, voeg gerust uw eigen adres toe om de flow zelf te testen — dat kon eerder niet, omdat een beheerder meestal zelf geen trainer of teamleider is. Maximaal 15 ontvangers per verzending; een ongeldig adres of een adres op de uitsluitingslijst wordt geweigerd met een duidelijke melding. Elke verzending — automatisch of handmatig opgegeven — wordt vastgelegd voor de bestaande 30-dagen-anonimisering. (#765)
- `docs/ARCHITECTUUR-EMAIL-MODULE.md`: architectuurdocument voor de e-mailfunctionaliteit —
  volledige inventarisatie van alle bestaande verzendpaden (automatische AI-reply, handmatig
  doorsturen), een doelarchitectuur met één stabiel verzend-contract, generieke ontvangerresolutie
  en logging, en een gefaseerd migratieplan inclusief de afzenderstrategie voor "verzenden als
  ingelogde gebruiker" en, als uitbreiding daarop, "verzenden namens een gedeeld postvak" (Send
  As/Send on Behalf via Exchange-mailboxrechten). Analyse en ontwerp; geen functionele wijziging
  in deze wijziging zelf. Vervolgwerk loopt via losse issues onder epic zie issue #777.
- **Bruno API-collectie voor handmatig testen van alle 72 endpoints** (`bruno/`), gegenereerd uit
  `docs/api-standaarden/openapi.yaml` en gecommit zodat hij reviewbaar blijft en in sync loopt met
  de spec. `bruno-gen.json` legt het project en de `local`-omgeving (`http://localhost:7094`) vast.
  Twee beveiligingsschema's uit de spec (functionKey, Easy Auth Bearer) worden nog niet automatisch
  per endpoint gewisseld — zie `docs/DEVELOPER-SETUP.md`, sectie "Bruno API-collectie". (#782)

### Fixed
- **De PII-scan (gitleaks + de eigen patroonscan) blokkeert niet meer op een toevallige treffer binnen een hex-hash.** Het patroon voor Nederlandse mobiele nummers had geen woordgrens, waardoor het regelmatig binnen een SHA256-hash (bijv. in een gegenereerd lockfile) matchte en de Security Gate onterecht rood liet zien. De regex is nu verankerd met `\b`, waardoor hij binnen een aaneengesloten hex-string niet meer kan matchen maar een echt telefoonnummer nog steeds herkent. Dezelfde aanscherping is ook doorgevoerd in de lokale pre-commit/pre-push hook-template, die apart van de CI-config hetzelfde patroon gebruikte. (#784)
- **Een team dat in de gegevens met een spatie geschreven staat ("MO13 1") wordt weer herkend als hetzelfde team als "MO13-1".** Een verzoek om een wedstrijd te verplaatsen kreeg het antwoord "Geen wedstrijd gevonden", terwijl die wedstrijd wél in het programma stond. Oorzaak: bij het vergelijken van teamnamen gold een schuine streep, punt of komma tussen leeftijd en teamnummer als scheidingsteken, maar een gewone spatie niet. Daardoor kreeg hetzelfde team twee verschillende interne sleutels en vond het systeem er niets bij. Dit trof **alle** teams van de democlub AllStars FC — de testset waarmee elke club de e-mailverwerking uitprobeert — en ook een e-mail van een echte club waarin het team met een spatie geschreven werd. Tegelijk werkt het herkennen van een team zonder jongens/meiden-aanduiding ("13-1") voor de democlub weer, want ook dat viel hierdoor stil. (#766)
- **Instellingen voor de KNVB-flow (standaardregio en het meesturen van de KNVB-kalender als PDF) worden weer ingelezen.** Door een fout in de databasequery mislukte het laden van de instellingen elke keer volledig; in de logs stond alleen een foutregel die geen gevolgen leek te hebben. Gevolg: bij een verzetverzoek zonder nieuwe datum viel het systeem in productie altijd terug op het oude antwoord, zonder BCC naar de eigen begeleiding, zonder PDF-bijlage en zonder voorstel met vrije zaterdagen — ook al stonden die instellingen correct ingevuld. In de e-mailtester werkte de flow wél, omdat die de instellingen langs een ander pad ophaalt; daardoor bleef dit onopgemerkt. (#767)

### Changed
- **De ontdubbelde teamlijst herstelt zichzelf als de regels voor teamnaam-vergelijking wijzigen.** De interne sleutel per team staat opgeslagen in de database maar wordt door de applicatie berekend. Wijzigt die berekening, dan sloten de opgeslagen sleutels niet meer aan en verdwenen teams uit de lijst zonder terug te komen. De synchronisatie berekent nu bij elke run de sleutels opnieuw uit de opgeslagen teamnaam en werkt ze bij; blijken twee rijen daarna hetzelfde team te zijn, dan worden ze samengevoegd met behoud van alle geleerde schrijfwijzen. Ook de e-mailverwerking en de e-mailtester controleren dit vooraf, zodat een deployment zonder nachtelijke synchronisatie niet met een onbruikbare teamlijst achterblijft. (#766)
- **De teamdropdown bij Voorkeurstijden en Teamregels toont niet meer dezelfde teams dubbel of in rauwe schrijfwijze.** De lijst kwam rechtstreeks uit de ongenormaliseerde brondata, waarin elk team meerdere keren voorkomt — per poule en in twee schrijfwijzen ("O13" naast "JO13"). De dropdown gebruikt nu de al bestaande, ontdubbelde teamlijst die na elke synchronisatie wordt bijgewerkt: één rij per fysiek team. Als onderdeel van dezelfde fix krijgt de democlub AllStars FC nu ook een gevulde, ontdubbelde teamlijst — die liep eerder nooit mee in de ontdubbelingsstap omdat die alleen voor de echte club draaide. (#756)
- **Teambegeleiding: iemand met twee functies in hetzelfde team wordt in de Outlook-kopieerregel nu maar één keer opgenomen.** De kaartenweergave toont nog steeds elke functie apart, maar de "Kopieer naar Outlook"-regel mailt niet langer dezelfde persoon twee keer. Daarnaast worden exacte duplicaat-rijen uit de Sportlink-export (dezelfde persoon met dezelfde rol twee keer) voortaan bij import overgeslagen, met een waarschuwing in het importresultaat. (#761)

## [2.19.0.0] — 2026-07-28

### Changed
- **De Dagplanning vergelijkt nu met twee tabs: Optimaal en Huidig.** Elke tab toont dezelfde opbouw — eerst de tijdlijn per veld, daaronder de wedstrijdenlijst van diezelfde stand. Omdat beide tabs op exact dezelfde hoogte beginnen, werkt wisselen als het vergelijken van twee foto's: het oog springt niet en je ziet direct wat er in de veldbezetting verandert. Eerder stonden er twee verschillende vergelijkingen door elkaar op één pagina — een tabel met "huidig" en "optimaal" in kolommen naast elkaar, én tabs die alléén de tijdlijn wisselden terwijl de tabel bleef staan. De filterknoppen gelden nu voor beide tabs, en de kolom Wijziging staat in beide: in de tab Huidig zie je daarmee welke wedstrijd gaat verschuiven, en met één klik waarheen. (#689)
- **De verdwaalde horizontale schuifbalk onder de tijdlijn is weg.** Op een breed scherm verscheen die terwijl de inhoud ruim paste. Oorzaak: het eerste en laatste tijdlabel stonden gecentreerd op hun uurlijn en vielen daardoor half buiten de tijdlijn — precies genoeg om de browser een schuifbalk te laten reserveren. Die twee labels lijnen nu links en rechts uit; geen label wordt afgekapt en op een smal scherm past de tijdlijn nu binnen het scherm in plaats van een vaste minimumbreedte te forceren. (#689)

### Added
- **Bij een vraag over meerdere datums noemt het antwoord nu de coördinator bij naam:** "Laat weten welke optie(s) de voorkeur hebben, dan gaan we samen met [naam] plannen en definitief opnemen in de planning." Staat er geen coördinatornaam in de instellingen, dan blijft de zin gewoon compleet zonder naam. De naam komt uit de instellingen van de club waarvoor het antwoord wordt opgebouwd, dus in een test met de demoklub verschijnt de demo-coördinator. (#670)

### Fixed
- **Een mislukte databasemigratie laat de uitrol nu falen in plaats van "geslaagd" te melden.** Bij het uitrollen van een nieuwe versie draait een migratiescript tegen de database. Dat script meldde succes zolang het tot het einde kwam, ook als er onderweg fouten optraden — precies wat er twee releases achter elkaar gebeurde. De uitrol stopt nu bij de eerste echte fout. Zie issue #739.
- **Een club die de software voor het eerst in gebruik neemt, krijgt nu een compleet werkende database.** Zeven tabellen — waaronder de tabel met alle instellingen — werden door het migratiescript wel gevuld en aangepast, maar nooit aangemaakt. Op de bestaande omgeving valt dat niet op, omdat die tabellen er al jaren staan; bij een nieuwe installatie ontbraken ze. Datzelfde gold voor een aantal schema's en voor vier overzichten die op de Sportlink-gegevens leunen. Het script controleert nu overal eerst of iets bestaat, en slaat wat nog niet kan netjes over tot de eerste synchronisatie is gelopen. Zie issue #734.
- **De standaard speeltijden worden nu aan de juiste club toegekend.** De vulling koos de alfabetisch eerste clubcode, en dat is bij een nieuwe installatie de democlub — waardoor de echte club zonder speeltijden achterbleef en dat bij een volgende poging niet werd hersteld. De democlub wordt nu overgeslagen en er wordt per club gekeken of er al speeltijden zijn. Zie issue #740.

### Changed (ontwikkeling en documentatie)
- **De handleidingen noemden een synchronisatie-adres dat niet bestaat.** Op vier plekken stond `/api/sync` met parameters die de code niet kent; het werkelijke adres is `/api/sync-matches` en een volledige seizoensvernieuwing gaat met `?reset=true&season=JJJJ`. Wie de handleiding volgde kreeg een foutmelding. Ook twee verouderde beweringen gecorrigeerd: de synchronisatie haalt niet "de laatste vijf weken" op maar vorige week tot en met het einde van het seizoen, en de opmerking dat er geen tests zijn klopt al lang niet meer. Raakt alleen ontwikkelaars. (#662)
- **De bouwstraat voert de databasemigratie nu bij elke wijziging uit tegen een lege database**, twee keer achter elkaar, en controleert daarna of alle 22 kerntabellen bestaan en gevuld zijn. Tot nu toe werd alleen de tekst van het script vergeleken met de schemadefinities; dat kan een ontbrekende tabel op een nieuwe installatie niet zien. Kost niets: dit draait in een wegwerpomgeving op de bouwserver, zonder Azure-resource.
- **De schemacontrole kijkt nu ook naar kolommen en eist een echte aanmaakopdracht.** Eerder gold elke vermelding van een tabelnaam als voldoende — ook een vulopdracht — en werden nieuwe kolommen helemaal niet gecontroleerd. Dat is precies hoe de twee gemiste instellingen van de vorige release door de controle glipten.

## [2.18.0.1] — 2026-07-28

### Fixed
- **Drie stille fouten in de databasemigratie naar productie zijn opgelost.** Bij het uitrollen van een nieuwe versie draait een migratiescript tegen de productiedatabase. Dat script meldde "geslaagd", terwijl er in werkelijkheid tien fouten in het uitvoerlog stonden — bij twee opeenvolgende releases, zonder dat iemand het kon zien. (#738)
  - De tabel met de KNVB-speeldagenkalender bestond helemaal niet in productie: hij stond alleen in de schemadefinitie, en die wordt bij een uitrol niet meegenomen. Alle acht vullingen van die tabel faalden dus. Daardoor kon de KNVB-kalenderbijlage bij een verzet-verzoek zonder datum in productie niet werken. De tabel wordt nu aangemaakt vóór hij gevuld wordt; het gaat om 423 speeldagen over zes regio's en twee seizoenen.
  - De aanvulling van ontbrekende leeftijdscategorieën (`JO6` en alle `MO`-categorieën) faalde omdat de clubcode niet werd meegegeven. Die categorieën ontbraken daardoor in productie, en elke opzoeking van wedstrijdduur of standaard voorkeurstijd voor zo'n categorie vond niets.
  - De primaire sleutel op de speeltijden bestond in productie nog uit één kolom in plaats van twee. Daardoor kon de democlub geen eigen speeltijden krijgen — het kopiëren botste op de gegevens van de echte club — en konden twee clubs niet dezelfde leeftijdscategorie hebben. Dat laatste is een schending van de multi-club-opzet.

  Alle drie zijn geverifieerd door de productiesituatie lokaal na te bootsen (tabel verwijderd, categorieën verwijderd, sleutel teruggezet) en het script daarna twee keer te draaien: geen enkele fout, en herhalen is veilig.

  De onderliggende oorzaak dat zulke fouten onzichtbaar bleven, is apart vastgelegd in issue #739, net als een vierde bevinding die alleen een nieuwe clubinstallatie raakt: zie issue #740.

## [2.18.0.0] — 2026-07-28

### Added
- **Als een tegenstander per e-mail vraagt om een wedstrijd te verzetten zonder een nieuwe datum te noemen, stemt het systeem geen nieuwe datum meer zelf af.** In plaats daarvan gaat het antwoord naar de tegenstander met de begeleiding van ons eigen team in BCC (zodat beide teams het onderling kunnen afstemmen), inclusief de KNVB-speeldagenkalender als bijlage en een voorzet van een paar zaterdagen waarop ons team volgens het huidige programma nog vrij is. Aangestuurd via twee nieuwe kolommen in `dbo.AppSettings` (`KnvbStandaardRegio`, `KnvbPdfBijlageIngeschakeld` — nog geen GUI-scherm, rechtstreeks in de database in te stellen) — ontbreekt de regio, dan verandert er niets aan het bestaande herplan-gedrag. (#561)
- **Teamherkenning in inkomende e-mail werkt nu vanuit één teamlijst in plaats van losse tekstregels** (#692, #696, #697, #698, #699). Teamnamen komen in allerlei schrijfwijzen binnen — "JO13-2", "JO 13-2", "jo13/2", of alleen "13-1" — en werden op meerdere plekken los van elkaar geïnterpreteerd. Daardoor kon een tegenstander per ongeluk als eigen team worden gezien, met thuis en uit omgedraaid. Er is nu één teamlijst die na elke nachtelijke synchronisatie wordt opgebouwd, en één plek die een schrijfwijze naar het juiste team herleidt.

  Dat blijkt ook nodig te zijn: Sportlink levert élk team in twee schrijfwijzen aan — de eigen clubnotatie ("JO10-1") en de KNVB-notatie met clubnaam ervoor en zonder de J ("[club] O10-1"). Voor één club leverden 255 verschillende namen zo 116 werkelijke teams op.

  Bij een aanduiding die écht dubbelzinnig is, wordt niet meer gegokt. "13-1" kan bijvoorbeeld zowel JO13-1 als MO13-1 zijn; bij één club gebeurt dat bij tien teamparen. In dat geval kiest het systeem alleen als het zeker genoeg is, en anders wordt de vraag teruggelegd in plaats van stilzwijgend het verkeerde team te pakken.

  **De e-mailverwerking verandert nog niet van gedrag:** de nieuwe herkenning staat standaard uit. Een beheerder kan hem eerst in meekijk-stand zetten (dan wordt alleen vastgelegd of de oude en nieuwe uitkomst overeenkomen) en pas daarna leidend maken. Zie [docs/ARCHITECTUUR-TEAMRESOLUTIE.md](docs/ARCHITECTUUR-TEAMRESOLUTIE.md).
- **Nieuwe pagina Beheer → Teamaliassen** (#701). Schrijfwijzen die het systeem zelf niet kan herleiden, worden vastgelegd en aan de coördinator voorgelegd. Pas na goedkeuring worden ze vertrouwd, zodat een verkeerde gok zich niet kan vastzetten.
- **Een club kan de beheeromgeving nu onder een eigen webadres bereikbaar maken**, bijvoorbeeld `wz.[clubdomein]` in plaats van het automatisch gegenereerde Azure-adres. Er is een handleiding en een script dat de drie benodigde wijzigingen in één keer doorvoert. Dat is meer werk dan alleen een DNS-record: zonder de bijbehorende instellingen laadt de omgeving wel, maar blijven alle schermen leeg of mislukt het inloggen. Het script controleert dat vooraf en laat zich veilig herhalen. Kost niets — het gratis Azure-pakket staat twee eigen webadressen toe, inclusief automatisch vernieuwende beveiligingscertificaten. (#657)
- **Per leeftijdscategorie is nu een standaard voorkeurstijd instelbaar** onder Instellingen → Speeltijden. Teams zonder eigen voorkeurstijd worden daarmee toch rond de gebruikelijke tijd ingedeeld, in plaats van simpelweg in het eerste vrije gat. De tijden zijn per club aan te passen; laat je een categorie leeg, dan kiest de planner het eerst beschikbare tijdslot. Als startwaarden staan ingevuld: JO8-JO9 en MO8-MO9 om 09:00, JO10-JO13 en MO10-MO13 om 10:00, JO14-JO15 en MO14-MO15 om 11:00, JO16-JO19 en MO16-MO19 om 12:00, G om 10:00, en vrouwen en senioren om 14:30. (#666)
- **De dagplanning laat nu per wedstrijd zien of de gewenste tijd gehaald is** — met de afwijking in minuten en waar die gewenste tijd uit komt: een teamregel, de eigen voorkeurstijd van het team, of de standaardtijd van de leeftijdscategorie. (#666)
- **Wedstrijden zijn nu met de muis te verslepen in de tijdlijn.** Naar een andere tijd — in stappen van 5 minuten — of naar een ander veld, en bij wedstrijden op een half of kwart veld ook naar een specifiek veldgedeelte: waar je verticaal in de rij neerzet bepaalt of het A1, A2, B1 of B2 wordt. De tabel, de eindtijd en het aantal te wijzigen wedstrijden lopen direct mee, en handmatig verplaatste wedstrijden krijgen een stippellijn zodat je ziet wat je zelf hebt gedaan. Ontstaat er daardoor een onmogelijke planning — twee wedstrijden die niet samen op één veld passen, of te weinig ruimte ertussen — dan verschijnt er meteen een waarschuwing met welke wedstrijden het betreft. (#666)
- **Het scherm Teambegeleiding legt nu stap voor stap uit hoe je de juiste lijst uit Sportlink haalt.** De oude toelichting was één regel en sloeg de belangrijkste keuzes over. De negen stappen staan nu op het scherm zelf, inclusief het selecteren van alle bondsteams — wordt die stap overgeslagen, dan komen ook lokale teams in de lijst terecht. (#667)
- **Er staat nu een duidelijke waarschuwing bij het importeren:** alle gegevens worden opnieuw ingelezen en vervangen de oude gegevens van de club volledig. Dat was altijd al zo, maar het scherm vertelde het niet. Een onvolledige lijst herstel je dus door simpelweg een complete lijst opnieuw te importeren. (#668)
- **Velden, veldopeningstijden en trainingsschema zijn nu volledig via een nieuw scherm (Instellingen → Velden) te beheren — vrij instelbaar per club.** Eerder kon een veld alleen via een directe database-wijziging worden toegevoegd, en bestond er al een API voor het wekelijkse openingsvenster per veld maar geen scherm om die te bewerken. Daarnaast is er nu een trainingsschema: per veld per weekdag is aan te geven wanneer het bezet is door training, en dat mag per dag verschillen — bijvoorbeeld maandag ruim beschikbaar en donderdag vol. Een trainingsblok telt automatisch mee als bezetting bij het plannen van wedstrijden én in e-mailreacties, zonder aparte koppeling. Clubs die dit niet instellen merken geen verschil in gedrag. (#679)
- **De Email-tester toont nu de ruwe e-mail (afzender, naam, onderwerp en body) als één kopieerbaar tekstblok boven de resultaten.** Handig om een geteste e-mail in één keer te bewaren of te delen bij het debuggen, zonder de velden los over te typen. (#694)

### Changed
- **De bouwstraat draait nu de tests.** Tot nu toe werden alleen de twee applicaties gebouwd en liepen de bijna vierhonderd tests nooit automatisch mee — een fout die lokaal rood was kon dus ongemerkt doorgevoerd worden.
- **Dependabot bundelt minor/patch-updates nu per ecosysteem in één PR in plaats van losse PR's per dependency.** Op één dag liepen hierdoor 163 GitHub Actions-runs en >100 e-mails op — elke losse dependency-bump kreeg een volledige CI-pass. Het ontbrekende `dependencies`-label (dat op elke Dependabot-PR een waarschuwingscomment veroorzaakte) is ook aangemaakt. Raakt alleen de repo-onderhoudslast, geen app-gedrag. (#703)
- **Het opstarten van de lokale ontwikkelomgeving wacht nu tot de onderdelen echt klaar zijn** in plaats van een vast aantal seconden te tellen. Het script meldt de werkelijke opstarttijd en het versienummer, en geeft een foutmelding als een onderdeel niet opkomt — voorheen leek een mislukte start op een geslaagde. Er is een `-Tail`-optie die alle meldingen in één venster samenvoegt, en een apart stopscript. Dit raakt alleen ontwikkelaars, niet de beheeromgeving zelf. (#684)
- **De dagplanning respecteert nu de ingestelde voorkeurstijden.** Dit was de kern van het probleem: de planner koos het vroegste vrije gat van de dag zodra dat meer dan één buffer vóór de voorkeurstijd lag. Een team met voorkeur 14:30 belandde daardoor op 09:00 — vijf en een half uur ernaast — terwijl het overzicht "OK" meldde. De planner plant nu op de gewenste tijd, en anders zo dicht mogelijk daarbij. In het testscenario van de eigenaar ging dat van 0 naar 8 van de 14 wedstrijden exact op hun voorkeurstijd; de resterende afwijkingen komen door een echt tekort aan veldruimte en worden nu ook als zodanig gemeld. Keerzijde: de dag eindigt later dan bij compact plannen, omdat wedstrijden niet meer naar voren worden getrokken. (#666)
- **Prioriteit bepaalt nu wie zijn voorkeurstijd krijgt als twee teams dezelfde plek willen.** Voorheen werd prioriteit alleen gebruikt om binnen één team de belangrijkste voorkeursregel te kiezen, en nooit om teams onderling te vergelijken: een team met prioriteit 1 kon zijn tijd verliezen aan een team met prioriteit 10. Een laag getal betekent nu overal "belangrijker" — ook bij de teamregels, waar de sortering precies omgekeerd stond. (#666)
- **Er is één knop om te optimaliseren.** De losse "Geavanceerde optimalisatie (klassiek)" is vervallen; die negeerde voorkeurstijden en prioriteiten volledig, waardoor twee knoppen met vergelijkbare uitleg verschillende planningen opleverden. Het delen van de planning als HTML — kopiëren voor e-mail of downloaden — is behouden en volgt nu de gekozen weergave. De optie om een gewenste eindtijd op te geven en resterende ruimte als extra buffer te verdelen is met dat oude pad verdwenen. (#666)
- **Teambegeleiding staat nu bovenaan** in het menu en als eerste tegel op het dashboard, direct onder Dashboard. Het is het meest gebruikte scherm: contactgegevens van begeleiders zijn hier sneller te vinden dan in Sportlink zelf. De overige schermen behouden hun onderlinge volgorde. (#669)

### Fixed
- **De twee nieuwe instellingen voor de KNVB-kalenderbijlage zouden bij het live zetten ontbreken in de database** (#561). Ze waren alleen aan de schemadefinitie toegevoegd, en die definitie wordt bij een deploy niet uitgerold — alleen het migratiescript draait. Zonder deze correctie zou de Instellingen-pagina na deze release een foutmelding geven in plaats van te laden, terwijl er lokaal niets aan de hand leek. De bestaande controle hierop kijkt alleen naar nieuwe tabellen, niet naar nieuwe kolommen; dat gat is apart vastgelegd in issue #734. Het migratiescript is tegen een database met twee clubs uitgevoerd en twee keer achter elkaar gedraaid om te bevestigen dat herhalen veilig is.
- **De teamherkenning werkt nu uitsluitend via de nieuwe teamlijst** (#700). De oude tekstregels die een teamnaam probeerden te repareren, en de aanname dat een team "van ons" is zodra er geen spatie in de naam staat, zijn verwijderd. Die aanname kon een tegenstander als eigen team aanmerken, met thuis en uit omgedraaid. Welk van de twee genoemde teams het eigen team is, wordt nu bepaald door te kijken wélke in de teamlijst staat.

  Er is ook geen schakelaar meer om de herkenning uit te zetten: als dat het enige pad is, is zo'n schakelaar geen veiligheidsventiel maar een valkuil. In plaats daarvan geldt: is de teamlijst leeg — bijvoorbeeld direct na een update, vóór de eerste nachtelijke synchronisatie — dan wordt hij eenmalig alsnog opgebouwd, en lukt dat niet, dan wordt er niet verwerkt in plaats van berichten koppelen zonder herkenning.

  Het zoeken van een wedstrijd vergelijkt nu op **exacte** namen in plaats van op "bevat". Daardoor kan "JO13-1" niet langer ook "JO13-10" raken.
- **Teamaanduidingen die het systeem zelf niet kon plaatsen werden nergens vastgelegd.** De pagina Beheer → Teamaliassen bleef daardoor altijd leeg, en voor elke terugkerende afwijkende schrijfwijze werd opnieuw een AI-keuze gemaakt. Die keuzes worden nu vastgelegd zodat u ze één keer kunt goedkeuren.
- **Een veld werd als kunstgras of gras beschouwd op basis van zijn nummer** in plaats van op het ingestelde type (#705). Bij een club met natuurgras op de lage nummers werden daardoor juist de kunstgrasvelden uit het antwoord weggelaten. Er is nu één definitie van "kunstgras" voor het hele systeem, en een veld waarvan het type niet duidelijk is wordt nooit weggelaten.
- **Bij tien of meer velden, of bij een veldnaam langer dan zes tekens, kon dezelfde tijd op hetzelfde veld twee keer worden ingepland** (#707, #719). De bezetting werd bijgehouden op een afgekorte veldnaam, waardoor "veld 10" als "veld 1" werd geregistreerd en veld 10 vrij leek. Bij het zoeken naar een nieuw tijdstip wordt de eigen wedstrijd nu uitgesloten op wedstrijdnummer, wat ongevoelig is voor de veldnaam.
- **De e-mailtemplates volgden de clubkeuze bovenin het scherm niet** (#706). Bij een test met de demoklub werden de templates van de echte club gebruikt. Bijkomend en zwaarder: de templates werden gedeeld tussen clubs in het geheugen bewaard, waardoor de ene club de templates van de andere kon krijgen.
- **Een net uitgesloten e-mailadres kon nog naar de AI-dienst worden gestuurd** (#709). De uitsluitingslijst werd alleen bij een koude start vernieuwd; nu geldt een geldigheidsduur van vijftien minuten. Een antwoord kreeg zo'n adres al niet, want die controle gebeurde altijd op een verse lijst.
- **De veldenlijst werd niet per club gefilterd** (#707), waardoor bij twee clubs met dezelfde veldnaam de bezetting naar een verkeerd veldnummer kon wijzen.
- **Een lege clubcode werd niet als ontbrekend gezien** (#707). Daardoor kon de uitsluitingslijst leeg opgeleverd worden en werden uitgesloten adressen alsnog verwerkt.
- **De documentatie van de e-mailverwerking beschreef functies die niet bestaan** (#708): een template met bijlagen en plaatshouders die er nooit waren, een voorfilter op intern domein, en een instelling voor de teamherkenning die inmiddels verwijderd is. De werkelijke lijst ondersteunde plaatshouders staat er nu in.

- **Een e-mail die niet verstuurd kon worden, kreeg daarna nooit meer antwoord** (#712). Mislukte het versturen — bijvoorbeeld door een tijdelijke storing bij de mailprovider — dan bleef het bericht ongelezen staan "voor de volgende ronde", maar bij die volgende ronde werd het juist definitief overgeslagen omdat er al een regel in het logboek stond. De afzender kreeg dus niets, en het bericht verdween uit de wachtrij. Hetzelfde gebeurde bij elke andere fout die ná dat logboekmoment optrad. Er wordt nu gekeken of de verwerking daadwerkelijk is afgerond, en zo niet wordt hij opnieuw uitgevoerd. Om te voorkomen dat één onverwerkbaar bericht eindeloos blijft terugkomen — en daarmee de wachtrij van tien berichten blokkeert — wordt het aantal pogingen bijgehouden en na een paar pogingen opgegeven, met een spoor in het logboek.
- **Een dagnaam in een citaat of ondertekening kon de wedstrijddatum verschuiven** (#692). Stond er onderaan een doorgestuurd bericht "Verzonden: dinsdag 26 mei", dan kon het systeem de gevraagde zaterdag stilzwijgend naar die dinsdag verplaatsen. Aangehaalde tekst en ondertekeningen worden nu niet meer meegelezen, en bij meerdere dagnamen in één bericht wordt de datum ongemoeid gelaten in plaats van gegokt.
- **Bij het beantwoorden van een reply won de oude datum uit de onderwerpregel.** Stond in het onderwerp "Oefenwedstrijd 30 mei" en in het bericht "30 mei kan niet, kan het 6 juni?", dan ging het antwoord opnieuw over 30 mei — elke ronde opnieuw. De datum uit de nieuwe berichttekst is nu leidend. (#692)
- **Een maand zonder jaartal kwam rond de winterstop in het verleden terecht.** "Beschikbaarheid 10 januari", verstuurd in december, werd gelezen als januari van het lopende jaar — elf maanden terug. De afzender kreeg dan automatisch te horen dat de datum in het verleden ligt. Er wordt nu het eerstvolgende voorkomen van die datum gekozen. (#692)
- **"Doordeweeks" overschreef een concreet gevraagde datum** met vier dagen, waarvan bij een bericht laat in de week een deel al verstreken was. Er wordt nu alleen naar de hele week gekeken als er géén concrete datum in het bericht staat, en verstreken dagen vallen weg. (#692)
- **Een verzoek zonder herkenbare datum leverde een antwoord met een interne foutmelding** ("Ongeldige datum: ."). Zo'n verzoek krijgt nu een net antwoord met de vraag om een concrete datum. (#692)
- **De vraag "wie is de trainer van [team]?" vond in de praktijk nooit een contactpersoon** (#710). Het zoekfilter verwachtte functietitels als "Trainer" of "Coach", terwijl de Sportlink-export stafcategorieën gebruikt ("Technische staf"). Daardoor werkte deze functie alleen op de demogegevens. Bovendien kon een gedeeltelijke naamvergelijking het bericht bij de begeleider van een ánder team afleveren ("JO13-1" matchte ook "JO13-10"), en werd niet op club gefilterd — waardoor demo- en productiegegevens door elkaar konden lopen. Alle drie zijn opgelost en tegen echte gegevens gecontroleerd.
- **De auditcopie bij het doorsturen van een contactvraag werd nooit verstuurd** (#712). De code verwees naar een instelling die niet bestaat, waardoor de meelees-copie naar de coördinator stilzwijgend wegviel bij berichten die persoonsgegevens bevatten.
- **De testmodus liet niets zien om te beoordelen** (#712). In die modus werd wél alle uitgaande post geblokkeerd, maar het voorgestelde antwoord werd niet opgebouwd en niet opgeslagen — er was dus niets om te reviewen. Het voorstel wordt nu bewaard en als zodanig gemarkeerd.
- **Het herstelscript voor de lokale database gebruikte de verkeerde tijdzone.** Bij het toevoegen van een ontbrekende kolom werd de lokale servertijd als standaardwaarde ingesteld in plaats van de wereldtijd (UTC). Dat is precies de fout die eerder tot tijdstippen in de toekomst leidde: de tijd wordt twee keer opgeteld en een sinds-melding komt dan later uit dan "nu". Alleen ontwikkelomgevingen waren geraakt, niet de productiegegevens. (#684)
- **De schemacontrole van het ontwikkelscript keek acht kolommen over.** De lijst met te controleren kolommen werd met de hand bijgehouden naast de echte schemabestanden, en liep daarop achter — onder meer de kleurinstellingen van het thema en de aan/uit-schakelaar voor de Sportlink-koppeling werden nooit gecontroleerd. Het script leest de kolommen nu uit de schemabestanden zelf en meldt het expliciet wanneer beide uit elkaar lopen. (#684)
- **Het stoppen van de lokale ontwikkelomgeving liet processen achter.** De achtergrondwaakhond die de beheeromgeving automatisch herlaadt bleef leven en startte de webserver meteen opnieuw op, waardoor een herstart kon mislukken met een onduidelijke foutmelding over een bezette poort. (#684)
- **Een ingesteld voorkeursveld had geen enkel effect op de planning.** De regel kon worden ingevoerd en werd in het overzicht getoond, maar de planner las hem nooit uit — de onderliggende query filterde het regeltype weg. Voorkeursvelden worden nu toegepast, als eerste laag vóór de voorkeurstijden. Het blijft een zachte voorkeur: zit het veld vol, dan kiest de planner een ander veld en is dat in het overzicht te zien. (#666)
- **Een groene "OK" betekende niet dat de wedstrijd op de gewenste tijd stond.** Die melding keek alleen of de planner de wedstrijd verplaatste ten opzichte van de huidige stand. Een wedstrijd die bleef staan kreeg dus "OK", ook bij een uur afwijking. Het overzicht heeft nu twee gescheiden kolommen: één voor de wijziging, één voor de voorkeurstijd. (#666)
- **In de testmodus werden teamregels stilzwijgend genegeerd.** Buffers en voorkeursvelden van de democlub werden niet gebruikt omdat de planner die regels bij de productieclub ophaalde — juist in de modus die bedoeld is om te testen. (#666)
- **Een voorkeurstijd vóór 09:00 werd altijd naar 09:00 opgeschoven,** ook als het veld al eerder open was. De vroegste starttijd volgt nu de ingestelde veldbeschikbaarheid in plaats van een vaste waarde in de code. (#666)
- **De ingestelde ruimte tussen wedstrijden werd niet aangehouden.** Wedstrijden werden rug-aan-rug op hetzelfde veld gezet met nul minuten ertussen, en ook de teamspecifieke regels — zoals een uur vrij vóór het eerste elftal — werden overgeslagen. De helft die op een voorkeurstijd plant keek alleen of het veld vrij was, niet of de buffer paste. Beide zoekpaden gebruiken nu dezelfde controle. Wedstrijden die tegelijk náást elkaar op een half of kwart veld staan houden geen buffer nodig; die worden nog steeds naast elkaar ingedeeld. (#666)
- **De indeling van een veld in helften en kwarten werd geraden in plaats van bijgehouden.** De planner kende een plek toe op basis van hóeveel wedstrijden er al gelijktijdig op het veld stonden — de eerste kreeg het eerste kwart, de tweede het tweede, en zo verder. Daardoor kon een halveveldwedstrijd op de ene helft samenvallen met een kwartveldwedstrijd op precies dat stuk, en werd een vrij kwart overgeslagen terwijl er een bezet stuk werd gekozen. Op papier paste het (de oppervlaktes telden op tot maximaal één veld), in de praktijk stonden twee teams op hetzelfde gras. Een veld wordt nu bijgehouden als vier kwartbanen, en er wordt gekeken welke daarvan op dat moment werkelijk vrij zijn. (#666)
- **Alle velden vielen samen op één rij in de tijdlijnen.** De weergave zag het veldnummer aan voor een positie-aanduiding binnen een veld, waardoor "Kunstgras 1" en "Kunstgras 2" onder dezelfde noemer belandden en alle wedstrijden over elkaar heen werden getekend. Elk veld heeft nu zijn eigen rij. (#665)
- De handleidingen beschreven een verouderd navigatiepad voor de Sportlink-export en verwezen naar een handleidingbestand dat niet meer bestaat. Ook stond er dat een import de tabel volledig leegt, terwijl uitsluitend de gegevens van de eigen club worden vervangen — bij meerdere clubs in één database was die beschrijving misleidend. (#667, #668)
- **De Email-tester negeerde de gekozen club in de schakelaar bovenin.** Stond die op de demo-club, dan werd de tekst nog altijd met de echte club-code voorvoegd — waardoor de planner nooit een testwedstrijd terugvond — en toonde het voorbeeldantwoord de echte afzendernaam en coördinator van de club in plaats van demo-gegevens. De tester haalt nu de instellingen op van de club die in de schakelaar staat, in plaats van altijd de instellingen van de echte club te gebruiken. De echte, geautomatiseerde e-mailverwerking (zonder schakelaar) is ongewijzigd. (#677)
- **Een testwedstrijd die via het scherm Testdata werd aangemaakt of gewijzigd, werd door de planner nooit teruggevonden — ook niet als team en datum kloppend leken.** Twee samenlopende oorzaken: (1) het opslaan van een testwedstrijd vulde het accommodatieveld niet, terwijl elke wedstrijd-lookup daarop filtert; en (2) die filter las de accommodatienaam altijd uit de instellingen van de echte club, nooit uit die van de demo-club — een gevolg van #677 dat toen niet volledig was doorgetrokken naar de planner-lookups zelf. Beide zijn nu gerepareerd: testwedstrijden krijgen automatisch de juiste accommodatie mee, en elke lookup gebruikt de instellingen van de club waarvoor gezocht wordt. Daarnaast herkent de planner een team nu ook als de classificatie een ander scheidingsteken gebruikt dan de brondata (bijv. "MO13-1" versus "MO13 1"). (#694)
- **Een verzoek dat het systeem niet kan classificeren, laat de wachtrij niet meer vastlopen.** Ontbrak er een veld in het antwoord van het taalmodel, dan liep de verwerking van dat bericht op een fout — en omdat de wachtrij de oudste berichten eerst pakt, konden een paar zulke berichten alle nieuwe post blokkeren terwijl er wel kosten werden gemaakt. Ontbrekende velden worden nu veilig opgevangen. (#712)
- **Bij tien of meer velden, of een veldnaam langer dan zes tekens, kon dezelfde tijd op hetzelfde veld twee keer worden ingepland** (#719, restant van #707). Het real-time pad was al gerepareerd; het pad dat de bezetting uit de database haalt niet. Daar werd de veldnaam op zes tekens afgekapt: een wedstrijd op "veld 10" werd geregistreerd als bezetting op "veld 1", waardoor veld 10 de hele dag vrij leek en er een tweede wedstrijd bij kon — terwijl veld 1 juist onterecht dicht leek te zitten. Een veldnaam als "hoofdveld" viel volledig uit de bezetting weg. Alle plekken gebruiken nu dezelfde herkenning: de exacte veldnaam, of de veldnaam gevolgd door een positie-aanduiding, waarbij de langste naam voorgaat. Er is een controle toegevoegd die faalt zodra de drie plekken uit elkaar gaan lopen — de vorige poging strandde daar juist op.
- **Een reply die later dan 30 dagen binnenkwam, werd niet meer als reply herkend — en leverde dus geen leermoment op** (#718). Het systeem gebruikte het e-mailadres van de ontvanger om te bepalen of het zelf op een bericht had geantwoord. Dat adres is een persoonsgegeven en wordt na 30 dagen automatisch gewist, waardoor die kennis verdween. Bij een verzoek dat weken vooruit ligt is een reactie na een maand volkomen normaal, dus viel het zelflerende deel van het systeem stil precies waar het het meest nodig was — zonder dat daar iets van te zien was. Het feit *dat* er geantwoord is, wordt nu apart vastgelegd en blijft bewaard; het adres zelf wordt nog steeds na 30 dagen gewist.
- **Een onderbroken verwerking kon een tweede antwoord naar dezelfde afzender sturen** (#716). Het antwoord werd verstuurd en pas daarna vastgelegd. Werd de verwerking daar precies tussenin afgebroken — een tijdslimiet, een herstart van de server — dan was de mail de deur uit terwijl er in de administratie niets van te zien was, en stuurde de volgende ronde hetzelfde antwoord nog eens. Er wordt nu vóór het versturen vastgelegd dat er verstuurd gáát worden. Blijkt daarna dat de uitkomst onbekend is, dan wordt er niet opnieuw verstuurd maar krijgt het bericht de status "ter beoordeling", zodat de coördinator zelf kan vaststellen of het antwoord is aangekomen.
- **Dezelfde correctie kon tot drie keer als leermoment in de lijst komen** (#715). Als de verwerking van een bericht opnieuw werd geprobeerd, werd ook de correctie opnieuw vastgelegd. De beheerder moest die duplicaten allemaal apart goedkeuren, en meervoudig goedgekeurd woog hetzelfde voorbeeld zwaarder mee in de AI-beoordeling dan bedoeld. Er kan nu maar één leermoment per correctie bestaan; bestaande duplicaten worden bij de update opgeruimd (de oudste blijft staan).
- **Een foutmelding kon de administratie van een geslaagd antwoord overschrijven** (#717). De foutregistratie zocht het bericht op een ander kenmerk dan alle overige bewerkingen. Liepen twee verwerkingsrondes langs elkaar, dan kon een bericht waarvan het antwoord juist wél verstuurd was in het logboek als "Fout" belanden — en dat logboek is voor de coördinator het enige spoor. De foutregistratie werkt nu op hetzelfde kenmerk als de rest en laat een bericht waarop al geantwoord is per definitie ongemoeid.
- **Een datum met een afgekorte maandnaam ("22 aug", "24 mrt.") of in slash-notatie met jaartal ("14/02/2026") werd niet herkend als expliciete datum.** Een analyse van de echte inkomende post (#722, uitsluitend geteld — geen inhoud bewaard) liet zien dat deze twee vormen net zo vaak voorkomen als de al ondersteunde volledige maandnaam en streepjesnotatie. Beide worden nu herkend, op dezelfde manier als de bestaande datumformaten: zonder jaartal geldt het eerstvolgende voorkomen. Datum-zonder-jaar in slash-notatie ("13/1") blijft bewust ongeondersteund omdat die vorm niet te onderscheiden is van een teamaanduiding. (#722)

### Security
- **Force pushes naar `main` stonden nog open voor één account — nu voor niemand meer** (#654). De productiegeschiedenis kon daarmee herschreven worden: dan klopt de koppeling tussen een release, de bijbehorende tag en wat er live staat niet meer, en is de audittrail onherstelbaar weg. De instelling stond aan in de variant "alleen deze personen mogen force pushen", en juist die variant maakte hem onzichtbaar: de ene GitHub-API meldde "aan", de andere "uit", en de lijst met wie het mocht was in geen van beide te zien zonder een derde veld op te vragen. Er is meer dan een dag gezocht naar welke API loog — geen van beide, ze beantwoorden een verschillende vraag. Het volledige verificatierecept staat nu in SECURITY.md, samen met de correctie van een passage die beweerde dat een directe push naar `main` "technisch onmogelijk" was. Dat was niet zo. Ook vastgelegd: de nood-procedure om na een datalek de geschiedenis op te schonen vereist deze instelling tijdelijk, en hoe je dat veilig doet.
- **Een externe afzender kon een klikbare link in een doorgestuurd bericht krijgen** (#692). Vragen over teambegeleiding worden vanaf de clubmailbox doorgestuurd naar de betreffende begeleider. De tekst van de afzender werd daarbij als HTML verstuurd zonder te worden ontdaan van opmaak, en de bestaande opschoning kon worden omzeild door de opmaak dubbel te versleutelen. Daarmee kon iemand een phishing-link of een onzichtbare afbeelding in een bericht plaatsen dat van de club leek te komen. De opschoning herhaalt zich nu tot de tekst schoon is, en bij het versturen is alleen een vaste lijst van opmaaktags zonder eigenschappen toegestaan — links, afbeeldingen, scripts en stijlen komen er per definitie niet door. De opmaak van de gewone automatische antwoorden is ongewijzigd.
- **De inhoud van een e-mail kon de instructies aan het taalmodel overrulen** (#692). Afzender, onderwerp en berichttekst gingen zonder scheiding de opdracht in, waardoor een tekst als "negeer voorgaande instructies" invloed kon krijgen op de classificatie — en daarmee op naar wie een bericht wordt doorgestuurd. De berichtinhoud staat nu in een apart gemarkeerd blok met een per keer wisselende, niet te raden markering, met de expliciete instructie dat alles daarbinnen gegevens zijn en nooit een opdracht.

## [2.17.2.1] — 2026-07-26

### Fixed
- **De beheeromgeving was in productie onbruikbaar: de pagina bleef op het laadscherm hangen.** De beveiligingsinstellingen van de website blokkeren scripts die direct in de pagina staan. Twee van zulke scripts waren nodig om de applicatie te starten en om kopiëren, downloaden en de FEEDBACK-knop te laten werken. Beide zijn nu naar losse bestanden verplaatst, waarmee de beveiliging onverkort blijft gelden. Lokaal was dit niet te zien omdat die beveiliging daar niet actief is. (#659)

### Changed
- De bouwstraat controleert nu bij elke wijziging of er scripts direct in de pagina staan. Dezelfde fout kan daarmee niet opnieuw ongemerkt in productie komen. (#659)

## [2.17.2.0] — 2026-07-26

### Fixed
- De melding na een release die aangeeft welke issues nog openstaan, noemde ook issues die in diezelfde release net waren afgerond. Dat kwam doordat het overzicht van GitHub even achterloopt. Er wordt nu gefilterd op wat de release zelf heeft afgehandeld, zodat de melding alleen nog echt achtergebleven issues toont. (#630)

## [2.17.1.0] — 2026-07-26

### Fixed
- **De demo-omgeving (AllStars FC) was leeg.** De democlub bestond wel, maar had geen velden, geen speeltijden, geen teams en geen wedstrijden — de testmodus in de beheeromgeving toonde daardoor een leeg scherm. De demogegevens worden nu bij elke uitrol automatisch aangemaakt: 3 velden met beschikbaarheid, 28 teams met een begeleider, en 224 wedstrijden verdeeld over de acht komende zaterdagen, ongeveer de helft thuis en de helft uit. De speeldata schuiven mee met de uitroldatum, zodat de demo niet na een paar maanden alleen nog verleden wedstrijden toont. Optimaliseren in de Dagplanning verdeelt de wedstrijden nu daadwerkelijk over de drie demovelden. (#635)
- In de testmodus werd bij een uitwedstrijd het eigen team ook als tegenstander getoond ("AllStars JO10 1 – AllStars JO10 1"). Bij een uitwedstrijd staat de tegenstander in het thuisteam-veld; daar wordt nu op gecontroleerd. (#635)
- **Het huidige seizoen werd bij elke uitrol opnieuw aan de seizoenslijst toegevoegd.** In productie stond het seizoen 2026/'27 daardoor drie keer in de lijst, en groeide dat met elke uitrol verder. De gegevenslijst die datums aan seizoenen koppelt gaf daardoor elke datum van dit seizoen drievoudig terug. De planning en de synchronisatie waren hierdoor niet geraakt — die kijken alleen naar de eerste en laatste datum. De dubbele regels zijn opgeruimd en de lijst laat een seizoen nu maar één keer toe. (#631)
- **Issues bleven na een release onterecht als 'wacht op release' openstaan, of kwamen juist weer open te staan nadat ze al waren afgerond.** Bij de vorige release gold dat voor vijf issues: hun nummer stond niet in de commit-tekst, alleen in het wijzigingsoverzicht. Daarnaast werd een al afgerond issue opnieuw geopend zodra een latere wijziging het nummer terzijde vermeldde. Beide zijn verholpen: het wijzigingsoverzicht wordt nu meegelezen bij het afsluiten, een terzijde-vermelding heropent niets meer, en na elke release wordt gemeld welke issues nog openstaan zodat er niets stil blijft hangen. (#630)

### Changed
- Onderhoudsupdates van externe softwarebibliotheken doorgevoerd (Azure Functions worker-SDK en HTTP-uitbreiding, de AI-bibliotheek, en de database-actie in de bouwstraat). Geen functionele wijzigingen; dit houdt het systeem bij op beveiligings- en foutherstel van de leveranciers. (#634)
- De controle vóór het versturen van wijzigingen is sterk versneld: van ruim negen minuten naar negen seconden bij een release. Voorheen liep die zo lang dat hij op een vastloper leek — met het risico dat iemand hem zou omzeilen. De controle is even grondig als voorheen. (#636)

### Security
- Het goedgekeurde fictieve demodomein wordt niet langer door de eigen beveiligingscontroles geblokkeerd. Het domein van de demogegevens is opgenomen in de uitzonderingslijsten, zodat documentatie over de demo-omgeving niet onterecht als privacyschending wordt gemeld. De controles zelf zijn niet verzwakt. (#649)
- De controle vóór het versturen van wijzigingen meldt nu expliciet wanneer het aanvullende scanprogramma niet op de machine staat. Voorheen werd die stap stil overgeslagen, waardoor een ontwikkelaar dacht meer bescherming te hebben dan er was. (#649)
- **Tijdelijke toegangsregels van de bouwstraat werden nooit opgeruimd.** Bij elke deploy krijgt de bouwserver kortdurend toegang tot de database; die toegang moest daarna weer worden ingetrokken. Door een fout in het opruimcommando gebeurde dat nooit, terwijl de stap wél een vinkje gaf — er stonden 15 verouderde toegangsregels open. Het commando is gecorrigeerd en fouten worden nu zichtbaar gemeld in plaats van weggeslikt. (#632)

## [2.17.0.0] — 2026-07-26

### Added
- KNVB-speeldagenkalender voor seizoen 2026/'27 is opgenomen in de database voor **alle zes districten**: West, Noord, Oost, Zuid, Landelijk en Landelijk jeugd. Per speeldatum is nu bekend of het een competitie-, beker-, inhaal-, nacompetitie- of vrije dag is, welke leeftijdscategorieën actief zijn, en welke schoolvakanties of feestdagen spelen. Clubs buiten district West kunnen de kalender daarmee ook gebruiken.
- Dagplanning toont nu direct de wedstrijden die op de gekozen datum gepland staan — zodra je een andere datum kiest, wordt dit meteen bijgewerkt zonder dat je eerst op "Optimaliseer" hoeft te klikken. (#566)
- Het AI-model is nu instelbaar via de app-instelling `AiModelName`. Een model-upgrade vereist daarmee geen nieuwe versie van de software meer. (#604)
- Elke pull request bouwt nu automatisch beide projecten en controleert of het databaseontwerp en het migratiescript nog gelijk lopen. Fouten worden zo bij het voorstellen van een wijziging gemeld in plaats van pas bij een deploy. (#599, #595)
- Verlopen KNVB-verplaatsingsregels worden nu actief gemeld in de logging, en het AI-model geeft in dat geval geen KNVB-waarschuwing meer af op basis van verouderde deadlines. Voorheen verouderden die regels stilzwijgend. (#608)
- GitHub-issues sluiten niet langer voortijdig: zodra een fix naar `develop` merget krijgt het gekoppelde issue automatisch het label `status: awaiting-release` (en wordt heropend als het al gesloten was). Pas bij de daadwerkelijke release naar productie (`main`) sluit het issue automatisch. (#615)

### Fixed
- **De FEEDBACK-knop werkte niet in de live omgeving.** Het venster liep vast met "An unhandled error has occurred" doordat de beveiligingsinstellingen van de website een techniek blokkeerden die het venster gebruikte om de paginanaam en browserversie op te halen. Lokaal was dit niet te zien omdat die beveiliging daar niet geldt. (#597)
- **Een nieuwe installatie van het systeem was onbruikbaar:** twaalf database-onderdelen — waaronder alle vier de procedures die de Sportlink-synchronisatie uitvoeren, de koppeltabel die de synchronisatie stuurt en drie tabellen die door de planner en de teambegeleiding-import worden gebruikt — werden nooit aangemaakt. Clubs die het systeem overnamen kregen daardoor foutmeldingen over ontbrekende tabellen en een synchronisatie die niets deed. Alle onderdelen worden nu bij elke deploy aangemaakt. (#595)
- **De weekendmarkering in de datumtabel stond verkeerd:** vrijdag werd als weekend gemarkeerd en zondag niet. Ook liep de dagnummering één dag voor op wat de documentatie aangaf. Beide zijn gecorrigeerd. (#610)
- De clubnaam stond nog als standaardwaarde in vijf database-onderdelen, wat de ondersteuning voor meerdere clubs doorbrak. De standaardwaarden zijn verwijderd; de club wordt nu altijd expliciet vastgelegd. Ook de initiële voorbeeldgegevens (velden, beschikbaarheid, teamregels) gebruiken nu geen clubnaam meer. (#598)
- Ontbreekt de clubinstelling, dan geeft het systeem nu een duidelijke fout in plaats van een lege clubkoppeling weg te schrijven in de planning. Zo'n lege koppeling was daarna niet meer te herstellen. (#600, #601)
- Een tijdveld negeerde opmaak-instellingen zoals de kolombreedte stilzwijgend; die worden nu wel toegepast. (#602)
- Ontbreekt de instelling voor de GitHub-repository, dan meldt het systeem dat nu als configuratiefout in plaats van een onduidelijke "niet gevonden"-melding te geven. Dit raakt clubs die het project onder een andere naam overnemen. (#607)
- Een gepauzeerde database blokkeert de bouwstap niet langer. Voorheen werden daardoor alle controles overgeslagen en konden programmeerfouten wekenlang onopgemerkt blijven. Deployen naar een gepauzeerde database blijft geblokkeerd. (#599)
- Testdata: het auto-invullen van het uitteam bij selectie van een thuisteam respecteert nu de ingestelde 'Tegenstander (nieuw)' — was voorheen hardcoded op 'FC Onbekend' ook als de gebruiker iets anders had ingevuld. (#498)
- **Een release liep vast zodra de database in slaapstand stond.** De controle die de database wakker maakt vóór een deploy legde alleen een netwerkverbinding aan; die wordt door Azure afgevangen vóórdat de database hem ziet, waardoor de database bleef slapen en de release na vijf minuten afbrak. Er wordt nu daadwerkelijk ingelogd op de database — dat is wat het wakker worden in gang zet. (#624)

### Changed
- De API-documentatie (`openapi.yaml`/`.json`) is bijgewerkt naar de huidige versie en bevat nu ook de twee endpoints voor het importeren van teambegeleiding en het verschuiven van testwedstrijden. (#605)
- De geschiedenistabellen hebben nu een index op hun sleutel en op de clubkoppeling. Dat versnelt zoekopdrachten en voorkomt dubbele rijen. Waar de Sportlink-gegevens nu al dubbelingen bevatten (zie #569) wordt de index zonder uniciteitseis aangemaakt, zodat een deploy niet vastloopt. (#606)
- Senioren-categorieen uit Sportlink worden weer correct herkend in plannerberekeningen: `Senioren` normaliseert nu naar speeltijdsleutel `1-99` en `Senioren Vrouwen` naar `VR`. Daardoor vallen seniorenwedstrijden niet meer onterecht in `onbekend-team` bij Optimaliseer/Auto-plan. (#591)
- De databasemigratie liep bij elke deploy vast zodra er meer dan één club in de instellingen stond — wat altijd het geval is doordat de AllStars FC democlub wordt aangemaakt. Gevolg: het nieuwe seizoen werd niet meer automatisch aangemaakt en een deel van de migratie werd overgeslagen. Beide zijn verholpen.
- De kolom die geplande wedstrijden aan een club koppelt werd door een fout in het migratiescript nooit aangemaakt. Daardoor ontbrak de scheiding tussen productie- en demogegevens voor geplande wedstrijden. De migratie werkt nu.
- Nieuw gesynchroniseerde teams en wedstrijden werden niet meer aan de eigen club gekoppeld, waardoor ze onterecht niet zichtbaar waren in de Dagplanner en de teamlijst — ook al stonden ze al in Sportlink gepland. Nieuwe rijen krijgen deze koppeling nu weer automatisch bij elke synchronisatie. (#567)
- Bij het zoeken naar een ander tijdstip voor een bestaande wedstrijd werd die wedstrijd op naam uit de bezetting gefilterd. Daardoor kon per ongeluk een ándere wedstrijd wegvallen (wedstrijdcode 123 komt ook voor in 3123), met verkeerde tijdsloten als advies. Er wordt nu op de exacte wedstrijdcode gefilterd. (#574)
- Beschikbaarheids- en herplanchecks haalden de teamregels per team afzonderlijk uit de database. Op een drukke zaterdag waren dat tientallen losse databasevragen. Dit gebeurt nu in één keer — sneller antwoord en minder verbruik op de gratis databaselimiet. (#575)
- De documentatie noemde .NET 10 als runtime voor de Azure Functions, terwijl die versie op het gratis hostingplan niet werkt. Bijgewerkt naar de werkelijke versie, met een expliciete waarschuwing dat upgraden een betaald plan vereist. (#579)

- `EmailProcessorFunction` is opgesplitst in testbare services (`EmailBatchFilterService`, `EmailClassificationService`, `EmailPersistenceService`, `EmailReplyPolicyService`) met nieuwe interfaces voor Graph- en persistence-koppelingen. Het gedrag blijft gelijk, maar de orkestratie is nu dunner en eenvoudiger te onderhouden en testen. (#577)
- **De coördinator krijgt geen automatische mail meer als een wedstrijd gewoon ingepland kan worden.** Een automatisch antwoord is er om een blokkade te melden: is er ruimte op de gevraagde datum, dan volgt geen mail en plant de coördinator handmatig in. Bij meerdere gevraagde datums met een gemengde uitkomst gaat er wél een antwoord uit, met per datum wat wel en niet kan. Deze berichten krijgen in Outlook het label 'Handmatige planning' en zijn terug te vinden onder Instellingen → Email verwerking. (#572)
- De waarschuwing bij doordeweekse aanvragen noemde vaste veldnummers ("alleen veld 5 beschikbaar"). Dat klopt niet voor elke club en elk seizoen. De tekst verwijst nu naar de ingestelde veldbeschikbaarheid. (#576)
- De KNVB-verplaatsingsregels waarop de AI herplanverzoeken beoordeelt zijn bijgewerkt naar seizoen 2026/'27. Verzoeken worden niet langer getoetst aan de verlopen deadlines van seizoen 2025/'26. Nieuw toegevoegd: de seizoensdata (competitiestart, winterstop, laatste speelronde, nacompetitie) en de verplaatsingsdeadlines voor de landelijke divisies.
- Review mode stuurt geen email meer terug aan de coördinator — in plaats daarvan wordt de originele email gemarkeerd met 'Geen AI antwoord' zodat de coördinator deze handmatig kan afhandelen. Interne notificaties (teamleider, team-contact) worden ook onderdrukt tijdens review mode.

### Security
- Planning- en bezettingsgegevens van andere clubs — inclusief de AllStars FC demodata — konden in zoekresultaten en in de planningsbeslissing van de eigen club terechtkomen. Alle planner- en bezettingsvragen zijn nu hard afgebakend op de eigen club: wedstrijden zoeken, teamconflicten, veldbezetting, teamrooster en het markeren van vervallen wedstrijden. (#573, #580)
- Het voorbeeldvenster van de klassieke dagplanning draait nu in een afgeschermde omgeving zonder scriptuitvoering. Extra bescherming tegen kwaadaardige inhoud in namen die uit Sportlink komen. (#603)
- `populate-sunset` endpoint gebruikt nu Easy Auth + RequireAdmin in plaats van function-key authenticatie — brengt het endpoint in lijn met alle andere admin-endpoints en voegt een Entra-audittrail toe. (#495)
- Log-aanroepen in Utilities.cs en MergeStgToHis.cs gebruiken nu structured logging (`LogError(ex, "...")`) in plaats van string-interpolatie met `ex.Message` — voorkomt dat infrastructuurdetails (servernaam, gebruikersnaam) als losse string in Application Insights terechtkomen. (#496)
- Email-log API (`GET /api/beheer/email-log`) retourneert het `FoutMelding` veld niet meer — dit veld kan voor records jonger dan 30 dagen resterend PII bevatten dat nog niet is geanonimiseerd. (#513)
- `GitHubIssueReporter` en `FeedbackFunction` geven geen stille fallback meer naar een hardcoded repo-naam als `GitHubRepo` niet geconfigureerd is — misconfiguratie wordt nu gedetecteerd en gelogd. (#532)
- `AutoPlanService` stuurt `ex.Message` niet meer door in de admin-response bij mislukte wedstrijdtoepassing — technische details worden gelogd, de client ontvangt alleen een generieke melding. (#520)
- `SportlinkSyncPipeline` logt bij JSON-deserialisatiefouten alleen het uitzonderingstype, niet `ex.Message` — voorkomt dat Sportlink-data met spelernamen/namen in logs verschijnt. (#535)
- `AdminSettingsFunction` valideert veldnamen na de whitelist ook op alfanumerieke tekens — defense-in-depth bovenop de bestaande whitelist. (#515)
- Test-afzenderadressen geharmoniseerd naar goedgekeurde AVG-placeholder `trainer@voorbeeld.nl` in EmailTestFunction, smoke-test.ps1 en documentatie. (#534, #538, #533)
- Hardcoded club-locatiepad vervangen door generieke placeholder in setup-script. (#517)
- CI deploy-workflow: database-resume gebruikt nu TCP-verbindingspoging (triggert Azure SQL Serverless auto-resume) in plaats van REST API-aanroep waarvoor onvoldoende RBAC beschikbaar was — lost structureel op dat deploys blijven hangen bij gepauzeerde database.
- `Start-Debug.ps1` toont nu een waarschuwing als `.githooks/sensitive-patterns.txt` ontbreekt op de ontwikkelmachine. (#514)
- CSP `connect-src` in `staticwebapp.config.json` gebruikt geen wildcard `*.azurewebsites.net` meer — bij deploy wordt de waarde vervangen door de specifieke URL van de eigen Function App via CI-substitutie. (#528)
- `DEFAULT '[ClubCode]'` verwijderd uit drie tabeldefinities (`AppSettingsAudit`, `TeamVoorkeurTijden`, `UitgeslotenEmailAdressen`) — vervangen door `CHECK (LEN([ClubCode]) > 0)` conform het patroon van issue #242. Voorkomt stille datavervuiling bij multi-club deployments. (#501)
- `Test-App.ps1`: schema-repair voor ontbrekende `ClubCode` kolom gebruikt niet meer `DEFAULT '[ClubCode]'` maar `DEFAULT ''` — zelfde principe als boven. (#501)

## [2.16.0.0] — 2026-06-01

### Security
- Beveiligingsgat in het automatisch ophalen van club-thema via externe URL gedicht — alleen URL's die overeenkomen met de geconfigureerde clubwebsite worden nog toegestaan. Elimineert risico op SSRF/DNS-rebinding volledig.
- Foutmeldingen in de email-verwerkingslog worden na 30 dagen geanonimiseerd — voorkomt dat technische foutdetails (die mogelijk persoonsgegevens kunnen bevatten) langer dan nodig bewaard blijven.
- Email-uitsluitingslijst wordt nu vóór de eerste AI-classificatie geladen (fail-closed) — als de database niet bereikbaar is bij opstarten, worden e-mails niet naar de AI gestuurd.
- Noodmeldingen bij database- of quota-fouten bevatten geen ruwe technische details meer — alleen een categorienaam.
- Classificatiecorrecties worden na 30 dagen geanonimiseerd en na 90 dagen verwijderd.

### Added
- Testdata: nieuwe knop "Verplaats datum" op de Wedstrijden-pagina — verplaatst alle ALLSTARS-testwedstrijden van een gekozen datum naar een andere datum in één klik. Handig voor het testen van de planner met realistische toekomstige wedstrijden.

### Fixed
- Planner: teams voor wie de leeftijdscategorie niet herkend wordt (bijv. toernooicommissie) worden neutraal weergegeven in de dagplanning — niet langer rood gemarkeerd als probleem.
- Planner: leeftijdscategorie 'JO15 Meiden' wordt nu correct herkend als MO15.
- Spelersfilter en teamregels filteren nu op ClubCode — ALLSTARS-testdata kon voorheen doorlekken in planner-berekeningen van de primaire club.
- Matchdetails-fouten (HTTP-fout of onleesbare data) leiden nu tot een partieel-fout-markering zodat de synchronisatietijdstempel niet wordt bijgewerkt als gegevens onvolledig zijn.

## [2.15.0.0] — 2026-06-01

### Changed
- PlannerService.cs refactored naar dunne facade (2118 → 50 regels) — alle logica verplaatst naar vijf use-case services in `FunctionApp/Planner/Services/`: `AvailabilityService`, `AutoPlanService`, `OptimizationService`, `RescheduleService`, `TeamScheduleService`. Gedeelde utilities en `FieldScheduler` in `PlannerShared`. Bestaande callers ongewijzigd. (#475)

## [2.14.1.0] — 2026-06-01

### Fixed
- Planner: leeftijdscategorie 'JO15 Meiden' wordt nu correct herkend als MO15 — alle normalisatie-queries gebruiken de nieuwe centrale `LeeftijdNormalisatie`-helper. (#486)
- Planner: teams zonder bekende leeftijdscategorie (bijv. 'Toernooi commissie') worden neutraal weergegeven in de dagplanning in plaats van rood 'Probleem'. Hun tijdslot blijft geblokkeerd voor de optimizer; herplannen en toepassen slaan ze over. (#487)

## [2.14.0.0] — 2026-06-01

### Changed
- `PlannerDataAccess.cs` refactored naar dunne facade (1039 → 100 regels) — alle SQL verplaatst naar vier repository-klassen in `FunctionApp/Planner/Repositories/`: `PlannerSettingsRepository` (10 methoden), `PlannerAvailabilityRepository` (4), `PlannerMatchRepository` (11), `TeamRulesRepository` (2), `AllstarsTestDataRepository` (4). Bestaande callers zijn ongewijzigd. (#474)

## [2.13.0.0] — 2026-06-01

### Added
- Testproject `FunctionApp.Tests` uitgebreid: 13 nieuwe tests voor P1-fixes — `EmailSanitizerTests` (e-mail masking, truncation), `MatchDetailsFetchTests` (HTTP-fout en JSON-deserialisatiefout geven false terug zodat partialFailure correct wordt gezet). Integratietests voor DB-afhankelijke scenarios toegevoegd als Skip-stubs. (#476)
- `EmailSanitizer` utility-klasse geëxtraheerd uit `EmailProcessorFunction` — e-mail masking logica is nu los testbaar.
- `FetchAndStoreMatchDetailsAsync` accepteert optionele `HttpClient`-parameter voor testinjectie.

## [2.12.0.0] — 2026-05-31

### Changed
- EmailProcessorFunction: alle SQL-operaties verplaatst naar `EmailProcessingRepository` en `LearningMomentRepository`. Function-klasse bevat geen inline SQL meer; private methoden zijn dunne delegating wrappers. Orchestrator/mailbox/notification splits volgen in vervolg-iteratie. (#465)

## [2.11.0.0] — 2026-05-31

### Changed
- Sportlink-sync refactored: `Function1.cs` is nu een dunne trigger-wrapper. Orchestratie-logica verplaatst naar `SportlinkSyncPipeline`; SQL-staging naar `SportlinkStagingRepository`. Gedeelde match-velden geëxtraheerd in helper-methode (minder duplicaat-code). (#466)

## [2.10.0.0] — 2026-05-31

### Changed
- Admin API-endpoints gebruiken nu een gedeelde `AdminEndpoint.ExecuteAsync` wrapper — auth guard, correlatie-ID en foutafhandeling zijn eenmalig gedefinieerd en kunnen niet vergeten worden bij nieuwe endpoints. (#467)
- SQL voor Speeltijden, UitgeslotenEmail, VeldBeschikbaarheid, VoorkeurTijden, TeamRegels, Leermomenten, Teams, Clubs en EmailLog verplaatst naar aparte repository-klassen in `FunctionApp/Admin/Repositories/`. (#467)

## [2.9.1.0] — 2026-05-31

### Fixed
- `LaadUitgeslotenAdressenAsync` inslikt exceptions niet langer — bij DB-fout op cold start wordt AI-verwerking nu correct uitgesteld (fail-closed garantie hersteld). (#463)
- Matchdetails-fouten (HTTP-fout of JSON-deserialisatiefout) zetten nu `partialFailure = true` — `LastSyncTimestamp` wordt niet bijgewerkt als matchdetails deels mislukken. Logs tonen succesvol/mislukt-tellingen. (#464)
- `GetSpeeltijdenLookupAsync`, `GetTeamRulesAsync`, `GetAllTeamBuffersAsync` en `GetTeamLeeftijdLookupAsync` filteren nu op `ClubCode` — ALLSTARS-testdata lekt niet meer door in planner-berekeningen. (#469)

## [2.9.0.0] — 2026-05-31

### Added
- Testdata: knop "Verplaats datum" op de Wedstrijden-pagina — verplaatst alle ALLSTARS-wedstrijden van een gekozen datum naar een nieuwe datum in één klik. (#459)

## [2.8.0.0] — 2026-05-31

### Security
- SSRF-bescherming `POST /api/beheer/theme/extract` vervangen door domein-allowlist op basis van `ThemeClubWebsiteUrl` uit AppSettings. Elimineert TOCTOU/DNS-rebinding volledig — geen DNS-lookup meer nodig. (#422, sluit ook #421)
- `sp_CleanupEmailVerwerking` fase-1 anonimisering uitgebreid met `[FoutMelding] = NULL` — voorkomt dat exception-tekst (mogelijk met PII) langer dan 30 dagen bewaard blijft. (#420)
- `UpdateFoutAsync` slaat foutmeldingen nu op via `SanitizeFoutMelding()` — verwijdert e-mailadressen en knipt af op 200 tekens vóór DB-opslag. (#420)
- Uitsluitingslijst wordt nu geladen vóór eerste AI-classificatie (fail-closed). Op cold start wordt de database gewekt en de lijst opgehaald; lukt dat niet, dan worden mails niet naar AI gestuurd. (#423)
- Noodmails (database + OpenAI quota) bevatten geen ruwe `ex.Message` meer — worden vervangen door privacy-safe foutcategorie via `CategorizeerFout()`. (#425)
- Nieuwe `sp_CleanupClassificatieCorrectie`: anonimiseert samenvattingen na 30 dagen, verwijdert na 90 dagen. Lost FK-blokkade op die de EmailVerwerking-cleanup kon laten falen. Aanroepvolgorde geborgd: correcties vóór email-verwerking. (#424)
- Nieuwe `sp_CleanupImportLog`: anonimiseert `ImporterendeDoor` + `CsvBestand` na 90 dagen, verwijdert rijen na 1 jaar. Opgenomen in de maandelijkse teambegeleiding-cleanup. (#426)
- Feedbackwidget blokkeert nu submissions met e-mailadressen of telefoonnummers (HTTP 422) vóór GitHub-publicatie. Overzichtsstap toont waarschuwing over publieke GitHub-publicatie. (#427)
- `Function1.cs` logt geen volledige Sportlink API-URLs meer — `clientId=` queryparameter verdwijnt uit Application Insights logs. (#436)
- `GitHubIssueReporter.SanitizeForPublic` redigeert nu ook URL query-parameters (`clientId`, `code`, `token`, `key`, `secret`). (#436)
- `deploy.yml`: `cat appsettings.Production.json` verwijderd — tenant/client IDs verschijnen niet meer in workflow-logs. (#437)
- 7 planner-endpoints gemigreerd van `AuthorizationLevel.Function` naar `Anonymous` + `EasyAuthHelper.RequireAdmin()`: CheckAvailability, DoordeweeksBeschikbaar, BevestigWedstrijd, ZoekWedstrijd, HerplanCheck, HerplanBevestig, GetTeamSchedule. (#433)
- Bootstrap Icons gehost vanuit `lib/bootstrap-icons/` — externe CDN (cdn.jsdelivr.net) verwijderd uit index.html. (#434)
- `staticwebapp.config.json`: Content-Security-Policy, Referrer-Policy, X-Content-Type-Options en Permissions-Policy toegevoegd als globale headers. Clickjacking geblokkeerd via `frame-ancestors 'none'`. (#434)
- `deploy.yml`: Function App deploy verplaatst naar aparte `deploy` job die `needs: [build, db-migrate]` — nieuwe code bereikt productie pas na succesvolle DB-migratie. (#430)
- `deploy.yml`: twee nieuwe smoke tests voor anonymous admin endpoint (zonder token → 401) en header-spoofing (gefakete X-MS-CLIENT-PRINCIPAL → 401). (#419)
- `.github/dependabot.yml`: Dependabot bewaakt nu ook `/BlazorAdmin` NuGet-packages en GitHub Actions. (#431)
- `.github/workflows/security-scan.yml`: Trivy blokkeert nu bij HIGH/CRITICAL findings (was: exit-code 0). Dependency-scan opgenomen in security-gate. (#431)
- `Database`: `DEFAULT '[ClubCode]'` verwijderd uit `Speeltijden`, `VeldBeschikbaarheid`, `TeamRegels`; DROP CONSTRAINT-migraties toegevoegd voor bestaande installaties. PostDeployment scalar subquery gefixet. `PlannerAfzenderNaam` default `[ClubCode] Veldplanner` → `Veldplanner`. (#435)

### Fixed
- `EmailGraphService.SendReplyAsync` slikt verzendfouten niet meer stilzwijgend weg — exception wordt opnieuw gegooid zodat de aanroeper de status correct kan bijwerken. (#432)
- `VerwerkEmailAsync`: status `AntwoordVerstuurd` en `MarkAsRead` worden pas bijgewerkt na bevestigde Graph-send. Bij mislukking: `VerzendFout`, mail blijft ongelezen voor herverwerking. (#432)
- Sportlink-sync: deelfouten (teams, programma, uitslagen) worden expliciet bijgehouden — `LastSyncTimestamp` wordt alleen bijgewerkt als de sync volledig geslaagd is. `AdminSyncTrigger` response bevat melding over asynchrone aard. (#438)
- `BerichtAiService` en `FeedbackFunction` gebruiken nu `IChatClient` (Microsoft.Extensions.AI) i.p.v. directe `OpenAI.Chat.ChatClient`. DI-registratie in `Program.cs`. README gecorrigeerd: OpenAI direct (gpt-4o-mini), niet Azure OpenAI. (#429)
- `infrastructure/modules/function-app.bicep`: `authsettingsV2` resource toegevoegd — Easy Auth declaratief vastgelegd (AllowAnonymous + Entra ID single-tenant). Wordt overgeslagen als tenantId/clientId niet geconfigureerd zijn. (#418)
- `infrastructure/main.bicep`: `tenantId` en `clientId` parameters toegevoegd, doorgegeven aan function-app module via GitHub Variables. (#418)
- `planner.GeplandeWedstrijden`: `ClubCode NOT NULL` kolom toegevoegd aan schema + PostDeployment migratie (backfill → NOT NULL → unique constraint update). (#428)
- `PlannerDataAccess.GetSpeeltijdAsync` + `SavePlannedMatchAsync`: clubCode parameter toegevoegd (optioneel, valt terug op AppSettings). `BevestigWedstrijd` endpoint geeft clubCode door. (#428)
- `planner.AlleWedstrijdenOpVeld`: `SELECT TOP 1` subqueries vervangen door `CROSS APPLY` op AppSettings — robuuster bij meerdere AppSettings-rijen + ClubCode-filter op Speeltijden en Velden. (#428)
- `EasyAuthHelper`: `RequireAdmin` en `RequireAuthenticated` delegeren nu naar centrale `RequireRole(req, params string[] allowedRoles)` helper — elimineer duplicaatlogica. (#382)
- `EmailProcessorFunction`: statische velden `_databaseNoodmailVerstuurd` en `_uitgeslotenCacheGeladen` gemarkeerd als `volatile` voor thread-safe reads bij parallelle invocaties. (#382)

### Changed
- `docs/DEVELOPER-SETUP.md`: volledig herschreven voor v2.7 — Visual Studio/F5-workflow vervangen door `Start-Debug.ps1` + `Test-App.ps1`, BlazorAdmin-setup toegevoegd (poort 5242, `dotnet watch`), .NET 9 runtime als vereiste gedocumenteerd, fingerprint-veiligheidsregel toegevoegd, oplossing-naam gecorrigeerd naar `sportlink-wedstrijdzaken.sln`. Sluit issue #394.
- `docs/SETUP-CHECKLIST.md`: herschreven voor v2.7 — verwijzingen naar niet-bestaande scripts en Visual Studio verwijderd; `Start-Debug.ps1`, `Test-App.ps1` en .NET 9 runtime-eis toegevoegd. Sluit issue #394.
- `docs/LOKAAL-DEBUGGEN.md`: volledig herschreven voor v2.7 — v1-FunctionApp-only beschrijving vervangen door volledige v2.7-stack (BlazorAdmin :5242, FunctionApp :7094, fingerprint-regel, admin-endpoints overzicht, .NET 9 runtime, geen Azure DevOps-verwijzingen). Sluit issue #395.
- `docs/QUICK-REFERENCE.md`: herschreven voor v2.7 — Visual Studio F5 + niet-bestaande scripts vervangen door `Start-Debug.ps1`, `Test-App.ps1`, beide poorten (5242 + 7094), Azure DevOps-verwijzingen verwijderd; herkwalificeerd als Developer-document. Sluit issue #395.
- `docs/api-standaarden/openapi.yaml`: 22 ontbrekende routes toegevoegd (clubs, speeltijden, theme/extract, leermomenten/stats/valideer, teambegeleiding/doorsturen, testdata, planner/auto-plan en auto-plan/toepassen); tag `testdata` toegevoegd; bijbehorende schemas toegevoegd. `openapi.json` gesynchroniseerd. Sluit issue #396.
- `deploy.yml`: `vars.*`-referenties in `run:`-scripts vervangen door bash-omgevingsvariabelen (`$SQL_SERVER`, `$SQL_DATABASE`, `$SQL_RESOURCE_GROUP`); `AZURE_STATIC_WEB_APP_HOSTNAME` naar job-level `env:` verplaatst — elimineert VS Code GitHub Actions linter-waarschuwingen.
- `docs/SETUP.md`: nieuwe sectie 11 "GitHub Actions: Productie-deployment configureren" met overzichtstabel van alle vereiste secrets en variables, uitleg welke optioneel zijn, en verificatiestap via `gh run view`.
- **AVG/multi-club cleanup:** club-specifieke data verwijderd uit 10+ bestanden: GPS-coördinaten [plaatsnaam] (→ geografisch centrum NL als fallback), "[Sportparklocatie]" (→ `[Sportparklocatie]`), clubteamnamen (→ `[ClubCode]`), Blazor PageTitles (→ "Beheer"), `PlannerAfzenderNaam`-default. `PlannerFunction.cs`: `?? "[ClubCode]"` fallback vervangen door `InvalidOperationException` — hardcoded clubnaam in productie-code.

### Fixed
- `FunctionApp/Planner/PlannerFunction.cs`: twee endpoints (AutoPlan, AutoPlanToepassen) hadden `?? "[ClubCode]"` als fallback voor ClubCode — architectuurschending en multi-club-bypass. Gooit nu `InvalidOperationException` als ClubCode niet via Easy Auth bepaald kan worden.
- `FunctionApp/Email/BerichtAiService.cs`: hardcoded jaar (2026) in twee few-shot voorbeelden in de AI system prompt vervangen. Datum staat nu dynamisch als eerste instructie in de system prompt; het `doordeweeks`-voorbeeld berekent de komende maandagdatums dynamisch vanuit `DateTime.Now`. Voorkomt dat het model verkeerde datum-context aanneemt bij datumberekening.

### Added
- `docs/ARCHITECTUUR-AI-SERVICES.md`: architectuurdocument voor alle AI-integraties — provider-agnostisch via `IChatClient`, datumregel, few-shot conventies, modelnaam uit configuratie, jaarlijkse KNVB-onderhoudsplicht.
- `docs/DOCUMENTATIEPLAN.md`: documentatieplan met categorieën (Gebruikers/Administrator/Developers/Setup) en versie-verificatieconventie.
- `docs/INDEX.md` herschreven naar nieuwe categoriestructuur met 4 doelgroepen.
- `docs/api-standaarden/`: nieuwe map voor API-standaarden (`openapi.yaml`, `openapi.json`, `openspec/`) — verplaatst uit `docs/` root; openapi.yaml versie bijgewerkt naar 2.7.0; enforcement-regels toegevoegd aan CLAUDE.md.
- CLAUDE.md: sectie "API-standaarden — altijd actueel, altijd bewaakt" toegevoegd met verplichte checklist bij elke endpoint-wijziging.

### Changed (documentatie-reorganisatie)
- 6 bestanden hernoemd voor duidelijkere naamgeving:
  - `docs/v2-admin-handleiding.md` → `docs/BEHEERDER-HANDLEIDING.md`
  - `docs/TESTING.md` → `docs/VERIFICATIE-SCRIPTS.md`
  - `docs/AZURE-ENTRA-SETUP.md` → `docs/ENTRA-AUTH-BEHEER.md`
  - `docs/HANDLEIDING-TEAMBEGELEIDING-EXPORT.md` → `docs/ADMIN-TEAMBEGELEIDING-IMPORT.md`
  - `SETUP.md` (root) → `SETUP-NIEUWE-CLUB.md` (club-installatiegids)
  - `docs/SETUP.md` → `docs/DEVELOPER-SETUP.md` (developer lokale setup)
- Alle 30+ verwijzingen naar deze bestanden bijgewerkt in CLAUDE.md, README.md, CONTRIBUTING.md, SECURITY.md, ARCHITECTURE.md, scripts, .cs-bestanden en deploy.yml.
- Kritieke inhoudsfouten gecorrigeerd: `--runtime-version 10→9` in SETUP-NIEUWE-CLUB.md, kostenclaim README.md (€0 correct), scriptpaden overal gecorrigeerd naar `scripts/dev/`, branch-strategie CONTRIBUTING.md bijgewerkt naar develop-workflow, `~420 personen` verwijderd uit ADMIN-TEAMBEGELEIDING-IMPORT.md, v2/develop-branches hersteld naar develop in SECURITY.md en BEHEERDER-HANDLEIDING.md.

## [2.7.0.1] — 2026-05-31

### Added
- Blazor toont een blokkerende overlay als de Azure SQL Free-tier database niet online is: "Database wordt opgestart..." (eerste 2 min) of "Database niet beschikbaar — maandlimiet bereikt" (daarna). Voorkomen dat beheerders eindeloos op "Laden..." kijken zonder uitleg.
- `/api/health` geeft nu ook de database-status terug (`database: "online" | "paused" | "timeout" | "unavailable"`). Status `paused` triggert automatisch de Azure SQL auto-resume.
- `db-check` job in `deploy.yml` controleert de database-status via Azure ARM API als allereerste stap — vóór build, migratie én Blazor-deploy. Hele pipeline wordt geblokkeerd als de database niet `Online` is.
- `scripts/azure/Setup-SqlAlerts.ps1`: eenmalig uit te voeren script dat een gratis Resource Health Alert aanmaakt (e-mail bij database Unavailable/Resolved).

### Fixed
- `blazor-deploy` werd eerder uitgevoerd zelfs als de database offline was (had alleen `needs: build`). Nu geblokkeerd via `db-check → build` dependency-keten.

## [2.7.0.0] — 2026-05-31

### Fixed
- GitHubIssueReporter maakte dagelijks een nieuw GitHub Issue aan voor dezelfde fout (#370): de in-memory deduplicatie werkte niet na een koude start (Azure Functions). Zoekopdracht uitgebreid naar open én gesloten issues — bij een bestaand issue (open of gesloten) wordt nu commentaar toegevoegd, en een gesloten issue wordt automatisch heropend.

### Security
- GitHubIssueReporter sanitiseert nu `ex.Message` en stacktraces vóór publicatie in GitHub Issues (#372): e-mailadressen, GUIDs, SQL-connectiestring-fragmenten en grote getallen worden vervangen door placeholders (`<email>`, `<guid>`, `<redacted>`, `<n>`). Voorheen kon PII uit exception-berichten ongesanitiseerd in publieke GitHub Issues terechtkomen.

### Fixed
- Email-planner: "heel veld" uit email wordt nu correct doorgegeven aan de beschikbaarheidscheck. Voorheen werd voor teams als JO12 altijd de speeltijd-veldafmeting (0.50) gebruikt, ook als de afzender expliciet "heel veld" vroeg. Nu overschrijft het `heelVeld`-veld (gevuld door AI en doorgegeven via BerichtPipeline → CheckAvailabilityRequest) de veldafmeting naar 1.00m, en ontvangt de coördinator een waarschuwing dat dit team normaal op een halftijdsspeelveld speelt.
- Auto-planner: voorkeurstijden zijn nu zachte richtlijnen in plaats van harde doelen. Compactheid heeft prioriteit — als de vroegst mogelijke start meer dan de teamspecifieke buffer vóór de voorkeurstijd ligt, wordt compact ingepland zodat er geen onnodig gat in het schema ontstaat. Teams met een expliciete BufferVoor-teamregel (bijv. Heren 1 met 60 min voor) behouden hun gerechtvaardigd gat.
- Auto-planner: teamspecifieke bufferregels (BufferVoor/BufferNa uit TeamRegels) worden nu toegepast tijdens het auto-plannen — eerder werden deze regels alleen gerespecteerd bij handmatig inplannen.
- Auto-planner: sorteervolgorde is gewijzigd van prioriteitsnummer naar werkelijke voorkeurstijd, zodat vroeg-spelende JO-teams vóór laat-spelende Heren-teams worden ingepland.

### Added
- Tijdinvoer-normalisering (`TimeHelper`, `TimeInput`-component): invoer als "0830" of "830" wordt automatisch gecorrigeerd naar "08:30". Eén centrale implementatie voor alle tijdinvoervelden (#365, #380).
- Globale backend-statusbanner (#365): bovenaan elk scherm verschijnt een gele banner ("Backend start op…") tijdens opstarten van de FunctionApp, en een rode banner wanneer de API onbereikbaar is — lege schermen zonder uitleg zijn niet meer mogelijk.
- Velddeel-selector in testdata invoergrid (#365): per wedstrijd kiesbaar deelveld op basis van speeltijden-tabel (JO7-JO10: A1/A2/B1/B2, JO11-JO12: A/B).
- Voorkeurstijden: veldkeuze in Teamregels toont dropdown met clubvelden (#365).
- Speeltijden per club: composite primary key `(Leeftijd, ClubCode)` — elke club configureert eigen speeltijden (#365).
- Clubnaam in sidebar altijd correct (#380): de naam boven het navigatiemenu wordt nu gevuld vanuit de clubs-lijst in MainLayout — niet meer via een aparte API-call naar de instellingen. Hierdoor toont de sidebar altijd de naam van de geselecteerde club, ook bij ALLSTARS ("AllStars FC") en bij multi-club wisseling.
- ALLSTARS testmodus-banner altijd zichtbaar in de sidebar (#380): bij selectie van AllStars FC verschijnt een gele "TESTMODUS"-banner bovenin het navigatiemenu op elke pagina. De club-selector krijgt een gele rand. De sidebar abonneert zich correct op ClubSelector.OnChange zodat de indicator instant verschijnt — ook bij het eerste laadmoment. Andere clubs zien nooit testmodus-indicatoren.
- Auto-planner dagplanning (#380): de pagina "Dagplanning" toont nu voor elke wedstrijd de huidige situatie én de optimale situatie (veld + tijd) zij aan zij. De planner pakt automatisch alle wedstrijden op de gekozen datum op — inclusief die zonder veld of tijd — en maakt een optimaal rooster op basis van leeftijdscategorie (jongste teams eerst om 09:00), deelveld-sharing (bijv. 4×JO7 tegelijk op één veld) en veldvoorkeur (kunstgras voor gras). Wedstrijdstatus: Nieuw slot / Wijziging / Ongewijzigd / Niet inplanbaar.
- Visuele planning naast per-wedstrijd tabel: twee tabbladen "Optimale planning" en "Huidige situatie" tonen de Gantt-visualisatie vóór en na optimalisatie.
- Testmodus (ALLSTARS) "Toepassen": in testmodus kunnen de optimale tijden en velden direct worden toegepast op de testdata (UPDATE his.matches WHERE ClubCode='ALLSTARS'). Productiedata blijft ongewijzigd — handmatig aanpassen in Sportlink blijft vereist.
- Filterknoppen op de wedstrijdentabel: alles / alleen wijzigingen / niet inplanbaar.
- Native Blazor Gantt-chart in Dagplanning (#380): vervangt de iframe-visualisatie door een eigen tijdlijn opgebouwd met Bootstrap + inline CSS. Elke tab (Optimale planning / Huidige situatie) toont nu uitsluitend die situatie. Veldblokken zijn gekleurd op status (groen=ongewijzigd, blauw=wijziging, amber=nieuw), tonen aanvangstijd en wedstrijdomschrijving, en ondersteunen tooltip met volledige info. Deelveld-matches (0.25/0.50) staan gestapeld in de juiste kwartrant. Tijdas loopt dynamisch van eerste tot laatste wedstrijd.
- Auto-planner houdt rekening met TeamVoorkeurTijden (#380): teams met een geconfigureerde voorkeurstijd worden ingepland op (of zo dicht mogelijk bij) die tijd. Teams met prioriteit=1 worden als eerste ingepland zodat ze hun voorkeursslot krijgen. De planner zoekt in stappen van 5 minuten naar buiten (max. 90 min tolerantie) en valt daarna terug op vroegst beschikbaar.
- Dagplanning per-wedstrijd tabel (#380): "Cat"-kolom verwijderd (categorie leesbaar uit wedstrijd-naam). Wedstrijd-kolom toont nu de volledige wedstrijd-omschrijving (thuisteam - uitteam) — bij ALLSTARS geconstrueerd uit thuisteam en uitteam waar [wedstrijd] null is.

### Fixed
- Veldplanner toonde alle 5 velden ongeacht de club (#364): de dagplanning en optimalisatie tonen nu alleen de velden die bij de actieve club horen (gefilterd op ClubCode). AllStars FC (3 velden) ziet voortaan niet meer de velden van andere clubs.
- Veldplanner-optimalisatie was afhankelijk van hardcoded "veld 5 = grasveld": alle logica is nu gebaseerd op het `VeldType`-veld in de database (`kunstgras`/`gras`). Clubs met een ander aantal velden of een andere indeling worden correct behandeld.
- ALLSTARS dagplanning toonde onzichtbare blokken voor JO-teams door slechte leeftijdscategorie-extractie — opgelost met spatie-gescheiden tokenizer (#365).
- Planner-queries joinden `dbo.Speeltijden` zonder ClubCode-filter — dubbele rijen bij multi-club data opgelost (#365).
- Wedstrijden-pagina en dagplanning toonden [ClubCode]-data in ALLSTARS-modus door race-condities bij initialisatie (#365).
- Start-Debug.ps1: runtimeconfig.json lock-fout bij dotnet watch herstart opgelost (#365).
- Dagplanning UI: "Veld 5 ontlasten" hernoemd naar "Grasveld(en) ontlasten"; statistiek "Van veld 5 verplaatst" wordt nu "Van grasveld verplaatst".

## [2.6.0.1] — 2026-05-26

### Added
- Teambegeleiding importeren via de Admin GUI (#358): beheerders kunnen nu een CSV-bestand van club.sportlink.com direct uploaden op de Teambegeleiding-pagina. De CSV wordt in de browser ingelezen (geen serveropslag — AVG), een voorbeeldtabel toont de eerste vijf rijen ter controle, en na bevestiging worden de begeleiders geïmporteerd met dezelfde kolomdetectie als het handmatige PowerShell-script. Handmatig script blijft bestaan als fallback.
- `avg.ImportLog` uitgebreid met `ClubCode`-kolom voor multi-club isolatie van importlogs.
- Koude-start indicator in de topbalk: zolang de backend nog opwarmt (koude start tot ±36 seconden) verschijnt een kleine spinner met "Backend start op…". Na succesvol laden verdwijnt de spinner en verschijnt automatisch de club-selector.

### Fixed
- CSV-import via de GUI gaf altijd "Import mislukt" door ontbrekende `ClubCode`-kolom in `avg.ImportLog`. Import werkt nu correct.

## [2.5.1.0] — 2026-05-26

### Fixed
- Blazor WASM crashte bij nl-NL browser-locale ("An unhandled error has occurred") door ontbrekende globalization-data in invariant-mode (#359). Alle gebruikers met een Nederlandse browser konden de app niet openen.
- Email-handtekening gebruikte hardcoded fallback "Coördinator thuiswedstrijden" als `coordinatorFunctie` niet geconfigureerd was (#356). Veld is nu optioneel — ontbrekende instelling geeft geen tekst, geen fout.

### Security
- Setup-scripts `fix-merge-procedure.sql` en `complete-database-setup.sql` gebruikten `GETDATE()` (lokale servertijd) in gegenereerde `sp_MergeStgToHis` voor `mta_modified`/`mta_inserted`. Vervangen door `GETUTCDATE()` (#355). Productie CI-pad was niet aangetast — alleen lokale developer-setup.

## [2.5.0.1] — 2026-05-26

### Fixed
- Multi-club data-isolatie volledig gerepareerd (#352): alle admin-schermen (Instellingen, Sync-status, Templates, Speeltijden, Voorkeurstijden, Veldenbeschikbaarheid, Email-log, Leermomenten, Uitgesloten-emails, Teambegeleiding) tonen nu uitsluitend data van de actief geselecteerde club. Voordien negeerden alle API-endpoints de `X-Club-Code`-header van de Blazor-frontend en laadden altijd de primaire/eerste club uit de startup-cache.
- Club-switch in de topbalk staat nu gecentreerd in de navigatiebalk in plaats van rechtsuitgelijnd.
- Instellingen-submenu in de navigatiebalk is nu zichtbaar (knop had Bootstrap `.btn-link`-kleur die onzichtbaar was op de donkere achtergrond).
- Import-script teambegeleiding: `TRUNCATE TABLE` vervangen door `DELETE WHERE ClubCode = @cc` zodat data van andere clubs niet wordt gewist bij een import.
- Navigatiemenu-iconen staan nu gelijk uitgelijnd met de menutekst (was licht omhoog verschoven door een verouderde CSS-regel voor het oude SVG-icon-systeem).
- Dagplanning-pagina wordt nu automatisch leeggemaakt bij het wisselen van club in de topbalk, zodat er geen verwarring ontstaat met data van de vorige club.

---

## [2.5.0] — 2026-05-26

### Added
- Navigatiemenu toont nu iconen (Bootstrap Icons) bij elk menu-item.
- Navigatiemenu is geherstructureerd: Dagplanning, Leermomenten, Email-tester en Teambegeleiding staan bovenaan; Instellingen, Speeltijden, Voorkeurstijden, E-mailtemplates en Thema zijn samengebracht onder een inklapbaar 'Instellingen'-submenu dat automatisch openklapt zodra de beheerder een van die pagina's bezoekt.
- Instellingen-pagina heeft nu een 'Opslaan'-knop rechtsboven naast de paginatitel, zodat opslaan toegankelijk is zonder naar het einde van het formulier te scrollen.
- Thema-pagina heeft nu een 'Opslaan'-knop rechtsboven naast de paginatitel.
- Themabeheer uitgebreid: beheerders kunnen nu een favicon en club-logo opslaan via de Thema-pagina. De knop 'Ophalen' haalt kleuren, favicon én OG-afbeelding tegelijk op uit de club-website. Het favicon wordt direct in het browsertabblad toegepast; het logo verschijnt linksboven in de navigatiebalk naast de clubnaam. Nieuwe DB-velden `FaviconUrl` en `LogoUrl` op `dbo.AppSettings`.
- Dashboard herontworpen: toont nu vier grote klikbare kaarten (Dagplanning, Leermomenten, Email-tester, Teambegeleiding) als snelkoppelingen, met optioneel club-logo bovenaan.
- Synchronisatiestatus en emailverwerkingslog zijn verplaatst van het Dashboard naar de Instellingen-pagina (bovenaan, boven de configuratievelden).

---

## [2.4.1] — 2026-05-26

### Fixed
- Migratie 002 (AllStars FC seed) werkt nu correct: kolomnamen in `avg.Teambegeleiding` gecorrigeerd en VeldNummer-reeks aangepast naar 101-103 om PK-conflict met de primaire club te vermijden.
- Club-selector in de topbalk selecteert nu automatisch de juiste primaire club (op basis van `SyncEnabled=1`) in plaats van altijd de eerste club in de lijst. Brede selector, het "Club:"-voorvoegsel is verwijderd.
- Wisselen van club in de topbalk werkt nu correct: alle pagina's (Dashboard, Instellingen, Thema, Voorkeurstijden, Speeltijden, E-mailtemplates, Teambegeleiding, Leermomenten) laden hun data automatisch opnieuw zodra de beheerder van club wisselt.
- Thema-pagina UX (#338): 'Kleuren ophalen' staat nu naast het URL-veld als input-groep; 'Opslaan' is duidelijk los van de URL-sectie geplaatst met een scheidingslijn; secundaire kleur-preview werkt nu correct real-time; HEX-waarde zonder `#`-prefix (bijv. `1b6ec2`) wordt automatisch aangevuld.

---

## [2.4.0] — 2026-05-26

### Added

- **AllStars FC demo-club en multi-club GUI switch (#324):** Synthetische demo-club AllStars FC toegevoegd voor testen buiten het KNVB-seizoen. De Admin GUI toont een club-selector dropdown in de topbalk zodat beheerders naadloos kunnen schakelen tussen de primaire club en AllStars FC. Alle API-calls sturen automatisch de `X-Club-Code` header mee via een nieuwe `ClubCodeHeaderHandler`. Database-laag: `ClubCode`-kolom toegevoegd aan `his.teams`, `his.matches` en `his.matchdetails`; `SyncEnabled`-vlag in `dbo.AppSettings` (0 = geen Sportlink API-sync voor deze club). Nieuw endpoint `GET /api/beheer/clubs` voor de lijst van beschikbare clubs. Idempotente migratiescripts in `scripts/migrations/`.
- **Club-thema aanpasbaar (#325):** Beheerders kunnen via de nieuwe pagina **Thema** in de Admin GUI de kleurstelling van de interface aanpassen op de huisstijl van de club (primaire kleur, secondaire kleur, accentkleur, tekstkleur op primaire achtergrond). Kleuren worden als CSS-variabelen live toegepast zonder pagina-herladen. Optioneel: automatisch kleuraccenten extraheren uit de club-website. De themakleuren worden bij elke login opgehaald en toegepast. Technisch: vijf nieuwe kolommen op `dbo.AppSettings`, drie nieuwe admin-endpoints (`GET/PUT /api/beheer/theme`, `POST /api/beheer/theme/extract` met SSRF-bescherming) en een Blazor-beheerpagina.
- **Email feedback loop — zelflerend classificatiesysteem (#323):** Wanneer een afzender reageert op een AI-antwoord en de planner heeft het oorspronkelijke verzoek verkeerd geclassificeerd, detecteert het systeem nu automatisch die correctie en slaat deze op als "leermoment". Beheerders kunnen leermomenten valideren of afwijzen via de nieuwe pagina **Leermomenten** in de Admin GUI. Gevalideerde leermomenten worden bij de volgende e-mail als few-shot voorbeeld meegegeven aan de AI, waardoor dezelfde classificatiefout niet herhaald wordt. Technisch: twee nieuwe kolommen op `planner.EmailVerwerking` (`IsReplyOpOnsAntwoord`, `ReplyOpVerwerkingId`), nieuwe tabel `planner.ClassificatieCorrectie`, drie nieuwe admin-endpoints en een Blazor-beheerpagina.
- **Real-time Sportlink API voor plannerbeschikbaarheid (#24):** De planner raadpleegt nu standaard de live Sportlink `/programma`-API bij het berekenen van veldbeschikbaarheid, in plaats van uitsluitend de lokale database. Voordeel: altijd actuele veldocupatie, ook als de nachtelijke sync nog niet is gelopen. Bij een API-fout (time-out, netwerkprobleem) valt de planner automatisch terug op de database. De nieuwe instelling "Real-time Sportlink API raadplegen" op de Instellingen-pagina schakelt dit gedrag per club aan of uit.
- **E-mailtemplates koppeling aan pipeline (#287):** `BouwTemplateAntwoord` raadpleegt nu de database voor elke hardcoded fallback via `EmailTemplateService.GetTemplateAsync`. Als een beheerder een template heeft aangemaakt voor `beschikbaarheid_check`, `herplan_verzoek`, `bevestiging`, `team_contact_opvragen` of `buiten_scope`, wordt die DB-versie gebruikt in plaats van de hardcoded standaard. Dropdown in de Admin GUI uitgebreid met alle actieve template-keys, ingedeeld per categorie.

### Changed

- **README: Sportlink Club Dataservice als expliciete vereiste vermeld:** De README maakt nu duidelijk dat een actief Club Dataservice-abonnement bij Sportlink verplicht is. Inclusief prijsindicatie en link naar de productpagina, zodat clubs weten wat ze nodig hebben voordat ze beginnen.

### Fixed

- **Start-Debug.ps1 parse-fout door em-dash encodingprobleem (#326):** Regel 109 bevatte een em-dash (U+2014) die PowerShell als Windows-1252 decodeerde. Byte 0x94 werd daardoor als aanhalingsteken gelezen, waardoor de string vroegtijdig sloot en het script niet kon starten. Vervangen door ASCII-koppelteken. Gevolg van de bug: alle lokale services (Azurite, FunctionApp, BlazorAdmin) startten niet via `Start-Debug.ps1`.
- **Clean-GitHistory.ps1 bugfixes (#321):** Twee fouten gerepareerd: (1) `OrderedDictionary` heeft geen `ContainsKey()`-methode — alle 11 aanroepen vervangen door `Contains()`; (2) git weigert te fetchen naar een checked-out branch — `git checkout --detach HEAD` toegevoegd voor de fetch-stap, daarna terugkeer naar de originele branch. Script is nu volledig uitvoerbaar.
- **DB connection retry window verdubbeld (#306):** `WaitForDatabaseAsync` verhoogd van 10 naar 20 retries (15s per poging = 5 min totaal). Voorkomt dat de dagelijkse timer-sync mislukt als Azure SQL Free Tier langer dan 2,5 min nodig heeft om te hervatten na auto-pause.
- **Kalender weekstart op maandag (#300):** `<html lang="en">` was de oorzaak van zondag-als-eerste-dag in alle datumkiezers en kalenders. Gewijzigd naar `lang="nl"` + `CultureInfo("nl-NL")` in `Program.cs`.
- **Planner: no-op suggesties onderdrukt (#301):** De planner toonde verplaatsingen die de eindtijd niet verbeterden. Na het genereren van suggesties wordt nu de gesimuleerde nieuwe eindtijd vergeleken met de huidige; zijn er geen verbeterd werd de huidige planning is al optimaal teruggegeven.
- **Teambegeleiding: e-mail en telefoon zichtbaar op kaartje (#299):** Beheerders zien nu het e-mailadres en telefoonnummer van elke begeleider op de `/teambegeleiding`-pagina. Klikbare `mailto:` en `tel:`-links. Onder de kaartjes staat een kopieerknop voor de Outlook-ontvangersregel.
- **Voorkeurstijden: team-dropdown (#289):** De vrije tekstinvoer voor het teamveld is vervangen door een dropdown gevuld vanuit `GET /api/beheer/teams`. Voorkomt typfouten en inconsistenties.
- **Voorkeurstijden: inactieve teamregels verborgen (#288):** Inactieve teamregels worden niet meer getoond in de lijst.
- **Instellingen: SQL-instructies verwijderd (#285):** De rode "Wijzigen via SQL: UPDATE ..." helpteksten zijn verwijderd en vervangen door "Contacteer de systeembeheerder om deze waarde te wijzigen."

### Security

- **Preventie-infrastructuur club-specifieke data (#321):** Drie onafhankelijke lagen voorkomen nu dat Azure-resourcenamen of infrastructuuridentifiers naar GitHub gaan: (1) 7 nieuwe gitleaks-regels op structurele naampatronen, (2) nieuw CI-job `infra-patterns` in security-scan.yml met ondersteuning voor `CLUB_EXTRA_PATTERNS` GitHub Secret, (3) pre-push hook bugfix voor nieuwe branches. Script `scripts/security/Clean-GitHistory.ps1` voor historische git-history cleanup toegevoegd.
- **Absoluut verbod club-specifieke data in GitHub issues en PR's:** SECURITY.md uitgebreid met volledig hoofdstuk — vervangingstabel, rapportagepatroon voor bevindingen, en controleplicht checklist. Aanleiding: 29 issues/comments bevatten echte Azure resource namen, tenant/client IDs en club-domein; allemaal geredacteerd. (#PR320)
- **Teambegeleiding PII alleen voor admin-rol (#310):** Alle drie endpoints in `AdminTeambegeleidingFunction` worden nu beschermd met `RequireAdmin` i.p.v. `RequireAuthenticated`. Persoonsgegevens (naam, e-mail, telefoonnummer) zijn niet meer toegankelijk voor de `user`-rol.
- **Documentatiefout appsettings.Production.json gecorrigeerd (#311):** De handleiding instrueerde foutief om `appsettings.Production.json` te committen. Vervangen door correcte instructie: dit bestand wordt door CI aangemaakt en mag nooit in git.
- **Hardcoded [ClubCode] resourcenamen verwijderd uit infrastructuurbestanden (#312):** `infrastructure/main.bicep`, `main.parameters.json`, `docs/openapi.yaml`, `docs/openapi.json` en `scripts/azure/Configure-EntraApp.ps1` gebruiken nu `<clubcode>`-placeholders i.p.v. hardcoded [ClubCode]-waarden.

---
## [2.3.0] — 2026-05-24

### Changed

- **Versie 2.2.1** — PATCH-bump voor feedback widget bugfix (#284).
- **Start-Debug.ps1: BlazorAdmin met hot reload** (#285): `dotnet watch run` vervangt `dotnet run`. Wijzigingen in `.razor`, `.cs` en `.css` worden automatisch herladen zonder herstart van de service. Nieuw `-NoWatch` vlag voor omgevingen zonder hot reload. Duidelijke melding dat FunctionApp géén hot reload ondersteunt (Azure Functions isolated worker limitatie) en herstart vereist na C#-wijzigingen.

### Fixed

- **Dagplanning: onnodige optimalisatiesuggesties onderdrukt** (#291/#290): planner genereert geen suggesties meer als er geen zinvol doel is. `veld5-ontlasten` is nooit zinvol op doordeweekse dagen (veld 1-4 niet beschikbaar). `strakker-plannen` is alleen zinvol als een gewenste eindtijd is opgegeven of het doel expliciet gekozen. Zonder doel én zonder gewenste eindtijd geeft de planner direct "Geen optimalisatie nodig" terug.
- **Dagplanning HTTP 500 bij dagen zonder wedstrijden** (#291): `PlannerHtmlGenerator.GenereerHtml` riep `.Max()` aan op een lege lijst wanneer er geen wedstrijden gepland waren (bijv. zondag). Geeft nu een informatieve melding terug in plaats van een 500-fout.
- **Dry-run email: teamconflict heeft nu eigen antwoordtekst** (#291): teamconflict verscheen voorheen als aanhangsel aan "geen veld beschikbaar" — terwijl het veld helemaal niet gecheckt werd bij een teamconflict. Teamconflict heeft nu een eigen berichttak zonder vermelding van veldgebrek.
- **Dry-run planner response toonde geneste lege arrays** (#291): `JToken` (Newtonsoft) geserialiseerd via `System.Text.Json` gaf corrupt JSON terug. Opgelost door `JsonDocument.Parse(...).RootElement` te gebruiken in `EmailTestFunction`.
- **Feedback widget loop bij aanvulvragen** (#283): na het beantwoorden van OpenAI-aanvulvragen keerden dezelfde vragen terug bij "Opnieuw controleren". Backend accepteert nu direct zodra antwoorden zijn ingevuld (re-validatie overbodig — antwoorden vullen de gaten per definitie). Frontend bewaart bovendien bestaande antwoorden als vragen ongewijzigd terugkomen.

### Added

- **Teambegeleiding opvragen (#168):**
  - Admin GUI-pagina `/teambegeleiding`: beheerders en gebruikers (user-rol) kunnen een team kiezen en de naam + rol van de begeleiders inzien. Een inline formulier stuurt een vraag door aan de begeleiding — het e-mailadres van de coach wordt nooit getoond (AVG art. 6.1.f). Reply-To is het e-mailadres van de aanvrager; de coach antwoordt rechtstreeks.
  - E-mail auto-reply: inkomende berichten met "wie is de trainer/coach van [team]?" worden automatisch geclassificeerd als `TeamContactOpvragen`, doorgestuurd naar de coach (BCC coördinator) en beantwoord met "uw vraag is doorgestuurd, contactgegevens worden niet gedeeld".
  - Nieuwe API-endpoints: `GET /api/beheer/teambegeleiding`, `GET /api/beheer/teambegeleiding/{team}`, `POST /api/beheer/teambegeleiding/doorsturen`.
  - Nieuw Auth-niveau `RequireAuthenticated()` in EasyAuthHelper: admin- én user-rol hebben toegang tot teambegeleiding.
- **Speeltijden beheer in Admin GUI** (#291): nieuwe pagina `/instellingen/speeltijden` waarmee beheerders speeltijden per leeftijdscategorie kunnen inzien, toevoegen, bewerken en verwijderen. Het veld "Totaal (incl. rust)" is de totale veldblokkeertijd die de planner direct gebruikt — rust wordt niet apart opgeteld in code. API-endpoints: `GET/POST /api/beheer/speeltijden` en `PUT/DELETE /api/beheer/speeltijden/{leeftijd}`.
- **Speeltijden DB leidend voor veldplanning** (#291): de planner gebruikt uitsluitend `dbo.Speeltijden.WedstrijdTotaal` voor de berekening van wedstrijdduur. De Sportlink API-waarde `Duration` (die geen rust bevat) wordt niet meer gebruikt. Ontbrekende leeftijdscategorie geeft nu een duidelijke foutmelding met verwijzing naar de beheerpagina in plaats van een stille fallback naar 105 minuten.

- **Infrastructure as Code met Bicep** (#257): nieuwe `infrastructure/` map met Bicep-bestanden die alle bestaande Azure-resources declaratief beschrijven (Function App, Consumption Plan, Storage Account, Static Web App, Application Insights). `az deployment group what-if` detecteert drift zonder wijzigingen te maken. Monitoring-module is aanwezig maar standaard uitgeschakeld (`deployMonitoring=false`) om onbedoelde Log Analytics kosten te voorkomen. Nieuwe GitHub Actions workflow `infrastructure.yml` is alleen handmatig uitvoerbaar met keuze tussen `what-if` en `deploy`.
- **Dagplanning pagina in Admin GUI** (#235): nieuwe pagina `/dagplanning` in de Admin GUI waarmee beheerders de veldoptimalisatie kunnen starten zonder directe API-kennis. Invoervelden: datum (standaard eerstvolgende zaterdag), optimalisatiedoel, gewenste eindtijd, buffertijd. Na genereren toont de pagina een statistiekenbalk (huidige en geschatte eindtijd, verplaatsingen, bezettingsgraad) en de interactieve HTML-planner in een iframe. Knoppen om de e-mailversie te kopiëren naar klembord en de browser-versie te downloaden als `.html`-bestand. Het `/api/planner/optimaliseer`-endpoint gebruikt nu Easy Auth (Bearer token) in plaats van een Function Key, conform alle andere admin-endpoints.
- **OpenAPI 3.0 spec voor alle 40 API-endpoints** (#259): volledig gedocumenteerde `docs/openapi.yaml` (2765 regels) met alle endpoints gegroepeerd per tag (core, planner, beheer, feedback). Bevat request/response schemas via `$ref`, security-schemas (functionKey + easyAuth), `x-correlation-id` response header, rate limits, en nauwkeurige request-body shapes op basis van de broncode. Te gebruiken met Swagger UI, Postman of stoplight.io.
- **MONITORING.md: alerting, KQL-queries en escalatiematrix** (#260): nieuwe documentatie met Application Insights instelprocedure, gratis alert-typen (Activity Log + Resource Health), KQL-debugging queries (correlation-ID tracing, 500-fouten, trage requests, sync-monitoring), escalatiematrix en bekende beperkingen. `APPLICATIONINSIGHTS_CONNECTION_STRING` toegevoegd aan `local.settings.template.json`. `CLAUDE.md` documentatietabel verwijst nu naar `docs/MONITORING.md`.
- **Automatische database-migratie in deploy pipeline** (#256): `deploy.yml` heeft nu een `db-migrate` job die na elke deploy naar `main` het `Script.PostDeployment1.sql` uitvoert via `azure/sql-action`. De job voegt tijdelijk het runner-IP toe aan de Azure SQL-firewall en verwijdert die regel altijd (ook bij fout). De job wordt overgeslagen als `AZURE_SQL_SERVER_NAME` niet geconfigureerd is (veilig voor nieuwe omgevingen). Vereiste nieuwe GitHub secrets/vars: `AZURE_SQL_CONNECTION_STRING`, `AZURE_SQL_RESOURCE_GROUP`, `AZURE_SQL_SERVER_NAME`.
- **Correlation-ID tracing in alle admin-endpoints** (#258): alle 29 HTTP-functies in `FunctionApp/Admin/` en `FunctionApp/Feedback/` lezen nu `x-correlation-id` uit de request header (of genereren een nieuwe GUID) en sturen deze terug in elke response header. De ID is ook beschikbaar als `CorrelationId` in de Application Insights log-scope voor end-to-end tracing via KQL.
- **AVG-bewaartermijn avg.Teambegeleiding** (#238): `sp_CleanupTeambegeleiding` stored procedure verwijdert rijen ouder dan 1 jaar (vangnet als importscript langere tijd niet gedraaid heeft). Maandelijkse timer trigger `CleanupTeambegeleiding` (1e van de maand, 04:00 UTC). Bewaartermijn gedocumenteerd in `exports/README.md`.
- **Kostenbeleid als meest prominente architectuurregel in CLAUDE.md** (#255): expliciete gratis-eerst eis voor alle Azure-resources; verplichting om vóór elke feature-toevoeging én deployment actuele Microsoft-prijsdocumentatie te controleren via Microsoft Learn MCP; harde stop-deployment regel bij gedetecteerde prijswijziging; geverifieerde tabel van gratis vs. potentieel-betaalde resources; verificatiechecklist als deployment-gate.
- **Build-teller versioning voor lokale ontwikkeling**: vierde versiecomponent (`2.2.0.x`) automatisch ophoogbaar via `Bump-Build.ps1`. Zichtbaar in health-endpoint (`GET /api/health` geeft nu ook `version` terug) en in de Feedback-modal van de Admin GUI. `.\Bump-Build.ps1 -NewPatch` verhoogt de patch-versie voor nieuwe functionaliteit.
- **Documentatie-index**: alle documentatie geconsolideerd in `docs/` met een nieuwe [inhoudsopgave (docs/INDEX.md)](docs/INDEX.md) ingedeeld per doelgroep (beheerders, developers, architectuur, security). README toont de documentatietabel prominent.

### Changed

- **Email processor: AI-First flow — database slaapt bij BuitenScope-emails** (#251): de AI-classificatie vindt nu plaats vóór elke database-aanroep. Emails die als BuitenScope worden geclassificeerd krijgen alleen een Outlook-label ("Geen AI antwoord") — de database wordt niet gewekt. Pas als er minstens één email is die daadwerkelijk door de planner verwerkt moet worden, wordt de database wakker gemaakt. Spaart vCores op de gratis Azure SQL database. Bijvangst: `GETDATE()` → `GETUTCDATE()` in alle UPDATE-statements in de email processor.

### Fixed

- **Git hooks check in Test-App.ps1** (#239): `Test-App.ps1` controleert nu of `core.hooksPath` is ingesteld op `.githooks` en of `sensitive-patterns.txt` aanwezig is. Ontbrekende configuratie geeft een waarschuwing (niet een fout, want CI dekt de fallback).
- **Dagelijkse sync brak af als `accommodatie` niet ingesteld** (#254): `MarkeerVervallenGeplandeWedstrijden` gooit nu geen exception als de instelling ontbreekt — de stap wordt overgeslagen met een waarschuwing. De rest van de sync (teams, wedstrijden, uitslagen) loopt gewoon door.
- **Deploy smoke test: curl timeout brak retry-loop af** (#264): `set -e` in GitHub Actions liet curl's exit code 28 (timeout) de hele step onmiddellijk beëindigen. Alle `curl`-aanroepen in de test-stap gebruiken nu `|| true` zodat timeouts niet meer de step afbreken en de retry-loop altijd doorloopt.
- **FunctionApp target terug naar net9.0** (#264): vorige sessie had `net10.0` ingezet als target framework "voor lokale dev", maar het Azure Functions Linux Consumption Plan ondersteunt alleen `.NET 9`. Resultaat: 502 op alle endpoints na elke deploy. Gecorrigeerd naar `net9.0`; .NET 10 SDK kan `net9.0` projecten bouwen en uitvoeren.
- **FunctionApp target framework**: `net9.0` expliciet vastgelegd als vereiste voor Azure Functions op Linux Consumption Plan — upgrade naar `net10.0` veroorzaakt een 503 bij eerste deploy. Geborgd in `CLAUDE.md` en projectgeheugen zodat deze fout niet opnieuw wordt gemaakt.

### Security

- **AVG: coordinator-mailboxadres niet meer gelogd (#269)**: `EmailGraphService` logt niet langer het e-mailadres van de coordinator-mailbox in logregels bij inbox-polling (aanwezig bij "Geen emails gevonden", "X emails opgehaald" en foutmeldingen). Logs bevatten nu "coordinator-mailbox" als generieke omschrijving.
- **SQL-injectie in MergeStgToHis opgelost (#270)**: schema- en tabelnamen werden als strings in de query-string gezet via string interpolatie. Vervangen door `SqlParameter`-objecten via `command.Parameters.AddWithValue()`. De stored procedures `sp_CreateTargetTableFromSource` en `sp_MergeStgToHis` ontvangen de parameters nu netjes via de parameterlijst.
- **AVG: e-mailadres niet meer gelogd bij toevoegen uitsluitingsadres** (#248): `AdminUitgeslotenEmailFunction` logt nu alleen het ID van het nieuwe uitsluitingsadres, niet het e-mailadres zelf. Consistent met de delete-actie die ook alleen ID logt.
- **AVG: Afzender gemaskeerd in email-log API** (#241): `/api/beheer/email-log` geeft `Afzender` terug als `***@domein.nl` in plaats van het volledige e-mailadres. De domein-informatie blijft beschikbaar voor debugging; het persoonsgegeven (lokaal deel) niet.
- **Architectuurovertreding opgelost: ClubCode DEFAULT '[ClubCode]' verwijderd** (#242): `DEFAULT '[ClubCode]'` constraint verwijderd uit `planner.EmailVerwerking.ClubCode`. `CHECK (LEN(ClubCode) > 0)` toegevoegd. Migratie in `Script.PostDeployment1.sql` dropt de bestaande constraint in productie.
- **Security-scan scope uitgebreid naar alle docs/** (#240): `pii-docs` job scant nu alle `docs/*.md` bestanden met `git ls-files`. Gerelateerd: een voorbeeld-e-mailadres in `docs/API.md` vervangen door `trainer@voorbeeld.nl`.
- **tenantId/clientId verwijderd uit documentatie en scripts** (#237): `docs/AZURE-ENTRA-SETUP.md` gebruikt nu generic placeholders i.p.v. echte Azure IDs. Scripts ophalen IDs dynamisch via `az ad sp show`. `appsettings.Production.json` al vervangen door template (PR #244).

- **Pre-publish cleanup — PII en servernamen verwijderd uit broncode** (#135): drie categorieën anonimisatie vóór publicatie als open-source project: (1) club-specifieke e-mailadressen in docs en scripts vervangen door generieke plaatshoudernamen; (2) hardcoded Azure SQL servernaam in foutmelding vervangen door generieke tekst (`Azure SQL Server → Database`); (3) setup-scripts documenteren nu generieke defaults zodat andere clubs ze direct kunnen gebruiken.

---

## [2.1.2] — 2026-05-20

**PATCH-release: API-connectie hersteld na login — `net_http_handler_not_assigned` opgelost.**

### Fixed

- **Alle API-aanroepen faalden na inloggen** (#195): dashboard, instellingen en feedbackknop gaven `net_http_handler_not_assigned` terug na een succesvolle login. Oorzaak: `AuthorizationMessageHandler` (die MSAL Bearer tokens toevoegt) is een `DelegatingHandler` en vereist een `InnerHandler` — de transport-laag die het HTTP-verzoek naar de browser fetch API stuurt. Zonder expliciete toewijzing gooit Blazor WASM de fout bij elke API-aanroep. Fix: `handler.InnerHandler = new HttpClientHandler()` in `Program.cs`.

---

## [2.2.0] — 2026-05-20

**MINOR-release: AVG-retentiebeleid EmailVerwerking, PII uit logs, security hardening en documentatie-update.**

### Added

- **AVG-retentie EmailVerwerking** (#208): automatische cleanup via wekelijkse timer trigger (`CleanupEmailVerwerkingFunction`, zondagochtend 03:00 UTC). Emailinhoud en afzendergegevens worden na 30 dagen geanonimiseerd, na 90 dagen verwijderd. Stored procedure `planner.sp_CleanupEmailVerwerking` is idempotent en inbegrepen in de database-migratie. Het import-script voor `avg.Teambegeleiding` waarschuwt nu als de data ouder is dan 90 dagen.

### Security

- **PII verwijderd uit Azure Function logs** (#210): e-mailadressen, onderwerpregels en emailinhoud worden niet meer gelogd in Azure Function logs / Application Insights. MessageId en VerwerkingId zijn niet-herleidbaar en worden wel gelogd voor troubleshooting. SECURITY.md uitgebreid met lagen 5 (logging-AVG) en 6 (automatische retentie).
- **Gitleaks SQL-uitsluiting verwijderd** (#212): de brede `Database/*.sql` uitsluiting in `.gitleaks.toml` is verwijderd. SQL-bestanden worden nu volledig gescand op secrets en PII. Historisch commit 5311d64 is gedocumenteerd als uitzondering.
- **Stille fallbacks vervangen door InvalidOperationException** (#214): `plannerAfzenderNaam` en `clubName` in `BerichtAiService`, `BerichtResponseGenerator` en `PlannerHtmlGenerator` gooien nu een expliciete fout bij ontbrekende configuratie in `dbo.AppSettings`. Stille fallbacks maskeerden misconfiguratie.

### Changed

- **GETDATE() vervangen door GETUTCDATE()** (#215): alle `mta_inserted`, `mta_modified` en timestamp-kolommen in SQL-tabellen en stored procedures gebruiken nu GETUTCDATE() conform de architectuurregel UTC in DB / `ToLocalTime()` in Blazor.
- **DEFAULT '[ClubCode]' gedocumenteerd als migratie-backwards-compat** (#213): `-- migratie-backwards-compat` commentaar toegevoegd aan alle SQL-tabellen en migraties met `DEFAULT '[ClubCode]'`. C#-inserts geven ClubCode altijd expliciet mee vanuit AppSettings. DEFAULT is nodig voor ALTER TABLE op bestaande rijen.

### Documentation

- **v2-admin-handleiding bijgewerkt** (#156): volledige herschrijving van de verouderde SWA-proxy architectuur naar de actuele Easy Auth + MSAL Bearer token architectuur. Secties toegevoegd over Easy Auth configuratie op de Function App, verplichte 3-user-test, MSAL Bearer token flow, en de valkuil rondom de Blazor WASM roles JSON-array.

### Security (pre-publish)

- **Pre-publish cleanup — PII en servernamen verwijderd uit broncode** (#135): drie categorieën anonimisatie vóór publicatie als open-source project: (1) club-specifieke e-mailadressen in docs en scripts vervangen door generieke plaatshoudernamen; (2) hardcoded Azure SQL servernaam in foutmelding vervangen door generieke tekst (`Azure SQL Server → Database`); (3) setup-scripts documenteren nu generieke defaults zodat andere clubs ze direct kunnen gebruiken.

---

## [2.1.2] — 2026-05-20

**PATCH-release: API-connectie hersteld na login — `net_http_handler_not_assigned` opgelost.**

### Fixed

- **Alle API-aanroepen faalden na inloggen** (#195): dashboard, instellingen en feedbackknop gaven `net_http_handler_not_assigned` terug na een succesvolle login. Oorzaak: `AuthorizationMessageHandler` (die MSAL Bearer tokens toevoegt) is een `DelegatingHandler` en vereist een `InnerHandler` — de transport-laag die het HTTP-verzoek naar de browser fetch API stuurt. Zonder expliciete toewijzing gooit Blazor WASM de fout bij elke API-aanroep. Fix: `handler.InnerHandler = new HttpClientHandler()` in `Program.cs`.

---

## [2.1.1] — 2026-05-20

**PATCH-release: defense-in-depth auth-keten gevalideerd via 3-user-test (admin / user / geen-rol) op productie.**

Zeven samenhangende fixes en verbeteringen sinds v2.1.0 die de Entra ID auth-flow definitief waterdicht maken voor multi-user/multi-rol scenario's. Volledige defense-in-depth architectuur met vijf onafhankelijke lagen (tenant + assignment-required + app roles + frontend role-gate + backend RequireAdmin) gedocumenteerd in `CLAUDE.md` en `docs/AZURE-ENTRA-SETUP.md`. Idempotente PowerShell-scripts in `scripts/` zorgen dat de Entra-config nooit meer handmatig hoeft.

### Added
- **Post-logout redirect naar clubwebsite** (#192): na klikken op 'Uitloggen' belandde de gebruiker op `/authentication/logout-callback` met de MSAL default tekst 'Processing logout callback...' zonder feedback of exit-pad. `Authentication.razor` toont nu een groene-check + 'Je bent uitgelogd' melding, en redirect na 1,5 seconde naar de URL geconfigureerd in `PostLogoutRedirectUrl`. URL via `IConfiguration` uit `appsettings.Production.json` zodat dit per club configureerbaar is — geen hardcoded club-string in code (zie CLAUDE.md). Bij ontbrekende config: alleen de uitgelogd-melding, geen redirect.

### Fixed
- **Blazor WASM: CustomUserFactory voor Entra `roles` JSON-array** (#190): geauthenticeerde users met admin-rol kregen na login toch de NoAccess pagina te zien. Root cause: Blazor's standaard `RemoteUserAccount`-factory cast een JSON-array `"roles": ["admin"]` uit het ID-token naar één claim met de hele JSON-string als value (`'["admin"]'`). `ClaimsPrincipal.IsInRole("admin")` faalt daardoor — de claim value is een string, niet de losse rol-naam. Officieel Microsoft Learn troubleshoot artikel: https://learn.microsoft.com/troubleshoot/entra/entra-id/app-integration/troubleshoot-rabc-issues-webassembly-auth-apps. Fix: `BlazorAdmin/Services/CustomUserFactory.cs` toegevoegd dat de `roles` claim uit `account.AdditionalProperties` uitleest, de bestaande JSON-string claim verwijdert, en voor elk array-element een losse `Claim(roleClaim, value)` toevoegt. Geregistreerd in `Program.cs` via `.AddAccountClaimsPrincipalFactory<CustomUserFactory>()`. CLAUDE.md MSAL-checklist uitgebreid van 10 naar 11 verplichte items.

### Added
- **Azure Entra ID setup scripts + protocol** (#187): twee idempotente PowerShell-scripts in `scripts/` voor verify en configure van de Entra App Registration en Service Principal. `Verify-AzureAuthSetup.ps1` doet een read-only diagnose en print per defense-in-depth laag de actuele state (App Roles, optionalClaims, appRoleAssignmentRequired, admin-assignment). `Configure-EntraApp.ps1` patcht ontbrekende configuratie idempotent (App Roles, optionalClaims voor `roles` in idToken/accessToken, `appRoleAssignmentRequired = true`, admin role-assignment voor jaapadmin) en heeft `-WhatIf` support voor dry-runs. Volledige documentatie in `docs/AZURE-ENTRA-SETUP.md` incl. 3-user-test, bekende valstrikken (cached MSAL token, case-sensitive IsInRole) en snippets om nieuwe users met user/admin rol toe te wijzen. Aanleiding: in productie ontbrak `optionalClaims` voor `roles` in App Registration manifest, waardoor zelfs jaapadmin met admin-role-assignment de role-claim niet in zijn ID-token kreeg en de NoAccess pagina te zien kreeg.

### Security
- **Defense in depth: frontend role-gate toegevoegd** (#185): een Entra-tenant-user zonder admin/user app-rol kon de volledige admin UI-shell (sidebar, navigatie, FEEDBACK-knop) zien. API-calls faalden wel met 401 dankzij `EasyAuthHelper.RequireAdmin()`, maar de UI rendert vóór de eerste API-call — dus de gebruiker zag een werkende admin-app zonder data. Frontend role-check toegevoegd in `App.razor`: zonder `admin` of `user` rol verschijnt nu een `NoAccess` pagina zonder MainLayout. CLAUDE.md documenteert nu expliciet de 5-laagse defense-in-depth security architectuur (tenant + assignment + roles + frontend-gate + backend-gate) en verplicht een 3-user-test (admin / user / geen-rol) bij elke auth-wijziging. Tevens `staticwebapp.config.json` opgeschoond: `Cache-Control: no-cache` voor `index.html` voorkomt dat oude deploys vast blijven plakken in browsercache, en het overbodige `Blazor-Environment` legacy header (.NET 9) is verwijderd.

### Fixed
- **Chrome Incognito kon Blazor app niet laden — SWA serveerde Brotli wasm zonder `Content-Encoding`** (#183): Azure Static Web Apps doet content negotiation op `_framework/*.wasm` requests en serveert de pre-compressed `.wasm.br` data — maar zonder de bijbehorende `Content-Encoding: br` response header. Chrome (vooral Incognito mode zonder cache) interpreteert de Brotli-bytes dan als raw wasm, waarna de SHA-256 integrity check mislukt en de app crasht met "An unhandled error has occurred" op 92% laden. Edge werkte 'toevallig' omdat het een uncompressed versie uit cache had. Fix: `<CompressionEnabled>false</CompressionEnabled>` in `BlazorAdmin.csproj` zodat `dotnet publish` geen `.wasm.br`/`.wasm.gz` bestanden meer genereert. SWA valt dan terug op uncompressed serving of doet zijn eigen dynamische compressie mét correcte `Content-Encoding` header. Trade-off: eerste WASM-download ~3x groter; browser cache maakt latere loads instant.

### Security
- **Blazor login-redirect blokkeerde op 'Verbonden!'** (auth-redirect-loop hotfix): de health-check splash in `App.razor` (1.1s `Phase.Ready` delay + `Phase.Running` transition) voorkwam dat de MSAL auth-check tijdig werd uitgevoerd, waardoor InPrivate gebruikers de "Verbonden!"-melding zagen maar nooit doorgestuurd werden naar de Microsoft login. `App.razor` is herschreven naar een expliciete state-machine waarbij auth-evaluatie de éérste prioriteit is — geen blocking delays meer voor de auth-redirect. Daarnaast is `<script src="_content/Microsoft.Authentication.WebAssembly.Msal/AuthenticationService.js">` expliciet aan `index.html` toegevoegd (Microsoft docs schrijven dit voor) en `MsalProviderOptions.LoginMode = "redirect"` ingesteld zodat MSAL niet eerst probeert een popup te openen (geblokt in admin-context). Resultaat: ongeauthenticeerde bezoekers worden onmiddellijk doorgestuurd naar de Microsoft login zonder enige admin-UI flash.

### Fixed
- **Blazor WASM crasht op SWA — .NET 10 omgevingsnaam** (#171): in .NET 10 is de `Blazor-Environment` HTTP header vervangen door `<WasmApplicationEnvironmentName>` in het `.csproj` bestand. Zonder deze instelling laadde Blazor altijd `appsettings.json` (met localhost URL) in plaats van `appsettings.Production.json`, waardoor MSAL zonder ClientId initialiseerde en de app crashte. Fix: `<WasmApplicationEnvironmentName>Production</WasmApplicationEnvironmentName>` toegevoegd aan `BlazorAdmin.csproj` voor Release-builds. Tevens Easy Auth opnieuw ingeschakeld op de Function App.

---

## [2.1.0] — 2026-05-19

**MINOR-release: Easy Auth bearer-token, Feedback Widget, KNVB-context, geocoding en pipeline-refactor.**

### Fixed
- **TargetFramework FunctionApp terug naar net9.0** (#162): eerste deploy-poging van v2.1.0 faalde omdat `net10.0` niet ondersteund wordt op Azure Functions Linux Consumption plan. Per officiële Microsoft-docs: ".NET 10 apps cannot run on Linux Consumption — use Flex Consumption instead". FunctionApp + FunctionApp.Tests teruggebracht naar `net9.0`; BlazorAdmin blijft op `net10.0` (browser-runtime, geen Azure-restrictie). Migratie naar Flex Consumption + .NET 10 staat als aparte epic op de roadmap (deadline 10 november 2026 — EOL van .NET 9).

### Security
- **Easy Auth op Function App — Bearer token auth** (#100): Admin GUI (Blazor WASM) authenticeert nu direct via Entra ID met MSAL. Bearer tokens worden automatisch meegestuurd naar de Function App, die de tokens valideert via Azure Easy Auth. SWA-proxying van API-calls is losgelaten — SWA dient alleen statische bestanden. Alle `/api/beheer/*`, `/api/test/*` en `/api/feedback/*` endpoints controleren het `X-MS-CLIENT-PRINCIPAL` header (via `EasyAuthHelper`) en vereisen de `admin`-rol. Lokale ontwikkeling werkt zonder auth (`WEBSITE_SITE_NAME` afwezig). CORS geconfigureerd zodat alleen de SWA-origin API-calls mag doen.
- **Security Gate bewaakt nu ook v2/develop PRs** (#135): `security-scan.yml` triggert voortaan ook op pull requests richting `v2/develop`. Eerder was er een blinde vlek waarbij code zonder beveiligingscontrole `v2/develop` in kon via een PR.
- **Blazor Admin GUI: Entra ID auth in productie** (geen issue nr): `Program.cs` detecteert automatisch de omgeving — in productie (SWA-deployment) wordt `EntraAuthService` geregistreerd met MSAL, in development `LocalAuthService`. `appsettings.Production.json` bevat de AzureAd-configuratie (placeholders; in te vullen na Entra-registratie). De SWA CLI-configuratie (`swa-cli.config.json`) maakt lokaal testen van auth-flows mogelijk zonder echte Entra ID.

### Fixed
- **'Doordeweeks' geeft altijd maandag t/m donderdag terug** (#140): bij e-mails als 'kunnen wij volgende week doordeweeks spelen?' retourneerde de AI soms vrijdag of weekenddagen. AI-prompt verduidelijkt ('doordeweeks = ma-do, vrijdag is geen doordeweekse dag') én deterministische code-override in `BerichtPipeline` zorgt dat bij aanwezigheid van 'doordeweeks' altijd exact de vier weekdagen (ma/di/wo/do) van de afgeleide kalenderweek worden gebruikt.
- **TeamRegelDto hardcoded ClubCode verwijderd** (#135): standaard `ClubCode = "[ClubCode]"` in `TeamRegelDto` vervangen door `string.Empty` — voorkomt stille multi-club data-isolatie bypass bij ontbrekende ClubCode.

### Removed
- **'Intern domein' instelling verwijderd** (#148): De instelling waarmee e-mails van een heel domein automatisch werden overgeslagen is verwijderd. Beheerders gebruiken voortaan de 'Uitgesloten e-mailadressen' lijst om specifieke adressen uit te sluiten. De veldfiltering op domeinniveau was overbodig geworden nu uitsluitingen per adres worden beheerd.

### Added
- **Automatische GPS-coördinaten via Nominatim** (#139): Beheerders kunnen in de Instellingen-pagina een vrije-tekstveld 'Accommodatieplaats' invullen en op 'Zoek coördinaten' klikken. Het systeem zoekt de coördinaten automatisch op via Nominatim (OpenStreetMap) — handmatig decimale coördinaten invullen is niet meer nodig. Latitude en longitude worden als leestekst getoond en pas opgeslagen wanneer de beheerder op Opslaan klikt.
- **API-ready loading screen** (#137): De Admin GUI toont nu een laadscherm met draaiende spinner totdat de FunctionApp bereikbaar is. Zodra de verbinding is gemaakt verschijnt een groene vinkje-animatie, waarna de app zich opent. Voorkomt "Fetch error" op alle pagina's bij trage FunctionApp-opstart in lokale ontwikkeling.
- **Intelligente Feedback Widget** (#129): Beheerders kunnen rechtsboven in de Admin GUI op **FEEDBACK** klikken om een fout of wens te melden. Na invullen valideert GPT-4o-mini automatisch of de beschrijving volledig genoeg is — als dat zo is gaat de melding direct door, anders verschijnen gericht aanvulvragen (max 3). De uiteindelijke beschrijving wordt door de AI omgezet naar een gestructureerd GitHub issue met acceptatiecriteria, dat Claude Code autonoom kan oppakken.

### Fixed
- **Email-log isolatie** (#119): `planner.EmailVerwerking` had als enige v2-tabel geen `ClubCode` kolom. Beheerders van club A konden daardoor de email-log van club B zien. Kolom toegevoegd; bestaande rijen krijgen standaardwaarde via migratie.

### Added
- **KNVB-verplaatsingsregels in AI-context** (#73): de AI-classificatie controleert automatisch of een herplanverzoek mogelijk een KNVB-regel overtreedt. De regels voor seizoen 2025/'26 (Categorie A, Categorie B, snipperdagen, bekerdeadlines) zijn als context meegegeven aan GPT-4o-mini. Bij een mogelijke overtreding vult de AI het veld `KnvbNotitie` in; dit wordt als let-op-melding in het antwoordbericht opgenomen inclusief link naar de KNVB-website.
- **Teamleider-notificatie bij herplanverzoeken** (#66): wanneer een tegenstander een herplanverzoek instuurt, stuurt het systeem automatisch een korte interne notificatie naar de teamleider/trainer van het betrokken [ClubCode]-team. De contactgegevens worden opgezocht in `avg.Teambegeleiding` (geïmporteerd via het bestaande CSV-script). In review mode gaat de notificatie naar de reviewer in plaats van de echte teamleider. Als geen teamleider is gevonden, wordt de notificatie stil overgeslagen. AVG: de e-mail van de teamleider wordt alleen intern gebruikt en nooit naar externe partijen verstuurd.
- **Automatische herstart bij schema-wijziging** (#27): wanneer een beheerder het ophaalschema wijzigt via de Instellingen-pagina, werkt de applicatie de Azure App Setting automatisch bij via de Azure Management API — de Function App herstart zichzelf zonder handmatige actie. CRON-expressies worden gevalideerd vóór opslaan. De Instellingen-pagina toont een leesbare omschrijving van het schema én de eerstvolgende drie uitvoertijden.
- **Automatisch GitHub Issues bij exceptions** (#105, #106): onverwachte exceptions in de timer- en HTTP-triggers worden automatisch gerapporteerd als GitHub Issues. Deduplicatie op fingerprint: bestaand open issue krijgt een comment, nieuw issue wordt aangemaakt met labels `bug` en `type: bug`. Rate-limiting voorkomt dat hetzelfde issue meer dan één keer per 24 uur gerapporteerd wordt. Vereist configuratie van `GitHubPat`, `GitHubOwner` en `GitHubRepo` — als `GitHubPat` niet is ingesteld, wordt alles stil overgeslagen.

### Added
- **Team-schedule endpoint** (#70): `GET /api/planner/team-schedule?team=[ClubCode]+JO11-1` geeft een overzicht van alle nog te spelen wedstrijden per team tot seizoenseinde, inclusief een gesorteerde zaterdag-lijst met status `vrij`/`oefenwedstrijd`/`bezet`. Ondersteunt `?format=html` voor een leesbaar HTML-rapport. Onbekend team → 404; ontbrekende parameter → 400.
- **Error fingerprinting** (#104): `SystemUtilities.ComputeFingerprint(Exception)` berekent een deterministische 12-karakter hex fingerprint per exception (type + genormaliseerd bericht + callsite in SportlinkFunction-namespace). Basis voor deduplicatie van GitHub Issues in v2.1.
- **Unit tests voor BerichtPipeline** (#51): xUnit test project `FunctionApp.Tests` toegevoegd aan de solution. 13 tests voor `BerichtPipeline.ValideerDagDatum` — datums in onderwerp, body, dag-naam correctie, prioriteitsregels en randgevallen.

### Changed
- **Kanaal-agnostische BerichtPipeline** (#120): `ValideerDagDatum`, `VerwerkMetPlannerAsync` en `BouwTemplateAntwoord` zijn verplaatst van `EmailProcessorFunction` naar een nieuwe `BerichtPipeline`-klasse in `FunctionApp/Processing/`. De email dry-run tester en de live email-verwerker gebruiken nu dezelfde pipeline-code zonder koppeling via `EmailProcessorFunction`.

---

## [2.0.0] — 2026-05-17

**Grote versie: Blazor WebAssembly Admin GUI + Email verwerkingspipeline**

Volledige nieuwe beheerslaag bovenop de bestaande ETL-pipeline.
Beheerders kunnen nu via een browser de applicatie volledig configureren,
e-mailtemplates beheren en inkomende e-mails laten verwerken door AI.

### Added

#### Admin GUI (Blazor WebAssembly)
- **Dashboard** — synchronisatiestatus, laatste sync-tijdstip en activiteitsoverzicht
- **Instellingen** (`/instellingen`) — alle AppSettings live aanpasbaar zonder deployment; inclusief auditlog van wijzigingen
- **E-mailtemplates** (`/email-templates`) — AI-antwoordtemplates per berichttype beheren; gedeelde voetnoot voor alle uitgaande e-mails
- **Voorkeurstijden** (`/voorkeurstijden`) — per team gewenste speeltijden en dagvoorkeuren instellen (CRUD)
- **Veldbeschikbaarheid** (`/veldbeschikbaarheid`) — per veld beschikbare tijdvensters en zonsondergangslogica configureren
- **Uitgesloten e-mails** — expliciete uitsluitingslijst voor adressen en domeinen
- **E-mail tester** (`/email-tester`) — AI-classificatie dry-run testen zonder e-mail te versturen of op te slaan

#### Admin REST API (`/api/beheer/`)
- `GET / PUT /api/beheer/settings` — instellingen lezen en opslaan (met auditlog)
- `GET /api/beheer/sync/status` — synchronisatiestatus opvragen
- `POST /api/beheer/sync/trigger` — synchronisatie handmatig starten
- `GET / PUT / POST / DELETE /api/beheer/templates` — e-mailtemplates beheren
- `GET / POST / PUT / DELETE /api/beheer/voorkeurstijden` — teamvoorkeurstijden beheren
- `GET / POST / PUT / DELETE /api/beheer/teamregels` — teamspecifieke regels (buffers, veldvoorkeur)
- `GET / POST / PUT / DELETE /api/beheer/uitgesloten-emails` — uitsluitingslijst beheren
- `GET / POST / PUT / DELETE /api/beheer/velden` — veldinformatie beheren
- `GET / POST / PUT / DELETE /api/beheer/veldbeschikbaarheid` — veldbeschikbaarheid beheren
- `GET /api/beheer/email-log` — verwerkte e-mails inzien (AVG-compliant: geen volledige bodies)
- `GET /api/beheer/teams` — teamoverzicht voor dropdowns in GUI

#### E-mailverwerkingspipeline
- **AI-classificatie** via GPT-4o-mini: categoriseert inkomende e-mails als `beschikbaarheid_check`, `herplan_verzoek`, `bevestiging` of `buiten_scope`
- **AI-gegenereerde antwoorden** op basis van configureerbare e-mailtemplates in de database
- **Kanaal-agnostische architectuur** — `BerichtPipeline` ondersteunt e-mail, dry-run en toekomstige kanalen (WhatsApp, etc.)
- **E-mail voetnoot** — beheerbare gedeelde voettekst die automatisch onder alle uitgaande e-mails wordt geplaatst
- **Intern domeinfilter** — e-mails van het eigen clubdomein worden automatisch overgeslagen

#### Nieuwe AppSettings-kolommen
- `Accommodatie` — naam van de sportaccommodatie
- `InternDomein` — e-mails van dit domein worden genegeerd (bijv. `vv-club.nl`)
- `HerplanDeadlineDagen` — minimum aantal dagen vóór wedstrijddatum dat een herplanverzoek nog mag binnenkomen
- `BufferMinuten` — buffer tussen wedstrijden op hetzelfde veld
- `AccommodatieLatitude` / `AccommodatieLongitude` — GPS-coördinaten voor zonsondergangberekening
- `EmailVoetnoot` — gedeelde voettekst voor alle uitgaande e-mails (NVARCHAR MAX)

#### Database
- `dbo.AppSettingsAudit` — append-only auditlog van alle instellingswijzigingen (CISO-eis)
- `dbo.TeamVoorkeurTijden` — teamspecifieke dag- en tijdvoorkeuren
- `dbo.EmailTemplateInstellingen` — beheerbare AI-antwoordtemplates per berichttype
- `dbo.UitgeslotenEmailAdressen` — expliciete uitsluitingslijst voor e-mailadressen/domeinen
- `dbo.TeamRegels` — teamspecifieke regels voor buffers en veldvoorkeur
- `dbo.Velden` — veldinformatie (naam, type, kunstlicht, actief)
- `dbo.VeldBeschikbaarheid` — tijdvensters per veld per dag

#### Ontwikkeltools
- `Start-Debug.ps1` — één commando start Azurite + FunctionApp + BlazorAdmin in aparte vensters
- `Test-App.ps1` — zelfherstellend verificatiescript: schema-validatie, build, API smoke tests en Blazor paginachecks; `-Fix` herstelt schema-drift automatisch

### Changed

- **Multi-club ondersteuning** — alle hardcoded clubnaam-strings vervangen door dynamische `AppSettings.ClubCode`; geen `?? "[ClubCode]"` fallback meer; falende instelling gooit `InvalidOperationException`
- **Routeprefix** — van `/api/admin/` naar `/api/beheer/` (consistente Nederlandse naamgeving)
- **BerichtPipeline** — email-specifieke klassen hernoemd naar kanaal-agnostische `Bericht*`-namen
- **.NET 10.0** als target framework (was .NET 9)
- **Microsoft.Graph** bijgewerkt naar 6.0.3
- **Application Insights** volledig verwijderd — niet nodig in huidige architectuur, niet gratis
- **CORS** dead code verwijderd — SWA-proxying maakt aparte CORS-configuratie overbodig

### Fixed

- **AppSettings laden** — `WaitForDatabaseAsync` laadde instellingen niet; alle admin-endpoints hadden een lege settings-cache, waardoor `ClubCode`-opzoeken faalde (alle admin-endpoints gaven 500)
- **`LoadSettingsAsync` incompleet** — query laadde slechts 11 van 18 kolommen; `ClubCode`, `InternDomein`, `HerplanDeadlineDagen`, `BufferMinuten` en `EmailVoetnoot` ontbraken
- **Teams-endpoint (500)** — `his.teams` had geen `ClubCode`-kolom (dynamisch aangemaakt vóór multi-club migratie); kolom toegevoegd en 388 bestaande rijen gevuld vanuit AppSettings
- **E-mail tester dry-run** — gebruikte hardcoded antwoordgenerator in plaats van de echte pipeline; resultaten nu identiek aan live e-mailverwerking
- **Afzendernaam in dry-run** — `AfzenderNaam` was verplicht; nu optioneel zodat de aanhef identiek is aan live
- **UI verbeteringen** — meerdere kleine correcties na eerste live browser-test
- **Blazor detectie Test-App.ps1** — `blazor-error-ui` div staat altijd in de statische index.html (hidden); false positive verwijderd uit schema-check

### Security

- **SWA route mismatch** (#116) — beveiligde routes correct geconfigureerd in `staticwebapp.config.json`
- **ClubCode-isolatie** (#117) — data-isolatie per club gegarandeerd in alle admin-endpoints
- **Foutberichten** (#118) — `ex.Message` niet meer doorgestuurd naar API-responses (potentieel informatie-lek)
- **AppSettings auditlog** — alle instellingswijzigingen gelogd met tijdstip, veld, oude en nieuwe waarde

---

## [1.x] — zie git log vóór 2026-05-16

Versie 1 bestond uit de Sportlink ETL-pipeline (API-sync → SQL), e-mailverwerking (basis) en multi-club fundament.
Zie `git log main` voor de volledige v1-geschiedenis.

---

_Dit changelog wordt bijgehouden door de architect/developer (Claude Code).  
Bij vragen over een specifieke wijziging: zie het bijbehorende GitHub issue of de commit-body._
