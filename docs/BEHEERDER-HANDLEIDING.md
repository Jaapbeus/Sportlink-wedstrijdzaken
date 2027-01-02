# Sportlink Wedstrijdzaken — gebruikers- en beheerdershandleiding

## Eerste rondje door de app

Je wilt weten waar de app je werk makkelijker maakt? Begin op een ingerichte installatie met
**Planning**. Kies een speeldag en bekijk de wedstrijden in de tabel en op de tijdlijn.

1. Open **Veld optimalisatie** en vergelijk een berekend voorstel met de bestaande planning.
2. Probeer **Delen** voor een HTML-overzicht van de veldbezetting. PDF verschijnt als de beheerder die optie heeft aangezet.
3. Open bij een wedstrijd het **Sportlink-paneel** om details en beschikbare acties te bekijken. Met dry-run aan worden wijzigingen gesimuleerd; met dry-run uit kunnen ze echt worden uitgevoerd.
4. Wil je eerst met fictieve wedstrijden oefenen? Kies **AllStars FC** in de clubkeuze en volg het [proefrondje](TESTMODUS-ALLSTARS.md#een-eerste-proefrondje).

Welke knoppen je ziet en mag gebruiken, hangt af van je rol en de inrichting. Laat de technische
installatie gerust aan de clubbeheerder over. De schermuitleg begint bij hoofdstuk 9a.

## Voor de technisch beheerder

Deze handleiding beschrijft ook het Admin-portaal (Blazor WebAssembly) en de bijbehorende admin-API.
**Deze installatie draait sinds 2026-09-04 op de Postgres-tier** (`FunctionApp.Postgres/Admin/`).
De SQL Server-tier (`FunctionApp/Admin/`) is daarmee niet minder: het zijn twee gelijkwaardige
tiers, en een fork kiest er één. De admin-API-routes zijn op beide tiers identiek; welke tier jouw installatie gebruikt bepaalt alleen welk project daadwerkelijk
gedeployed is. Het portaal is **live** op (vul jouw clubspecifieke URLs in):

- **Admin GUI:** zie Azure Portal → Static Web App → URL
- **Function App:** `https://func-<clubcode>-sportlink.azurewebsites.net`

De SWA dient uitsluitend statische Blazor-bestanden. De Blazor-app haalt zelf een Bearer token
op via MSAL (Entra ID) en stuurt dat mee naar de Function App. Easy Auth op de Function App
valideert het token server-side.

> **Voor wie is dit document?** **Hoofdstuk 1 t/m 9 zijn voor de technisch beheerder** die de
> installatie opzet: Azure, Entra ID, .NET-runtimes en lokaal ontwikkelen. **Gebruikt u de app
> dagelijks om wedstrijden te plannen en vragen door te sturen? Begin dan bij hoofdstuk 9a** —
> vanaf daar gaat het over de schermen zelf, en is geen technische kennis nodig.

---

## 1. Lokaal ontwikkelen

### Voorbereiding (eenmalig)

1. Start de lokale database (Docker — identiek op Windows en macOS). Kies één tier:
   ```powershell
   docker compose up -d                       # Postgres — de tier die in productie draait
   docker compose --profile sqlserver up -d   # SQL Server (alleen als u aan FunctionApp/ werkt)
   ```
   De service `postgres` in `docker-compose.yml` heeft géén profile en start dus bij een kale
   `docker compose up -d`; `sqlserver` zit juist wél achter het profile `sqlserver`. Een profile
   met de naam `postgres` bestaat niet.
2. Stel `FunctionApp/local.settings.json` (SQL Server) of
   `FunctionApp.Postgres/local.settings.json` (Postgres) correct in (zie de bijbehorende
   `local.settings.template.json`) — zie `docs/DEVELOPER-SETUP.md` §4-5 voor beide paden
3. Voer alle migraties uit op die database — **elke tier heeft een eigen migratiepad**:
   ```powershell
   # Postgres (standaard) — wachtwoord uitsluitend via de omgevingsvariabele:
   $env:POSTGRES_CONNECTION_STRING = "Host=localhost;Port=5432;Username=postgres;Password=…;Database=sportlink"
   .\scripts\dev\Invoke-PostgresMigrations.ps1

   # SQL Server:
   sqlcmd -S localhost,1433 -d SportlinkSqlDb -U sa -C -i Database/Script.PostDeployment1.sql
   ```
   `Invoke-PostgresMigrations.ps1` is een dunne wrapper om `Database.Postgres.Cli`; de
   migratiebestanden staan in `Database.Postgres/migrations/`.
   **`Database/Script.PostDeployment1.sql` raakt geen enkele Postgres-tabel** — wie dat script op
   de Postgres-tier draait houdt een lege database over. Het SQL Server-wachtwoord geeft u mee via
   de omgevingsvariabele `SQLCMDPASSWORD`, zodat het niet in de opdrachtregel en dus niet in de
   processenlijst terechtkomt.
4. Installeer Azurite (voor storage emulator): `npm install -g azurite`

### Services starten

Gebruik `scripts/dev/Start-Debug.ps1` — dit script start Azurite, FunctionApp en BlazorAdmin elk in een
eigen venster in de juiste volgorde:

```powershell
.\scripts\dev\Start-Debug.ps1
# Poorten: Azurite :10000, FunctionApp :7094, BlazorAdmin :5242
```

Wacht ~15 seconden. Zolang de FunctionApp nog opstart verschijnt bovenaan elk scherm een gele
**"Backend start op…"**-banner. Zodra de backend bereikbaar is verdwijnt de banner automatisch.
Bij een 5xx-fout of verbindingsprobleem verschijnt een rode foutbanner met details.

Controleer daarna met:

```powershell
.\scripts\dev\Test-App.ps1          # verificatie: schema + build + endpoints + Blazor-pagina's
.\scripts\dev\Test-App.ps1 -Fix     # herstelt schema-drift automatisch
```

`Start-Debug.ps1` start de lokale functiehost met `LOCAL_AUTH_BYPASS=true`, waardoor
`EasyAuthHelper` alle `/api/beheer/*` calls doorlaat — je bent lokaal automatisch admin zonder login.
Zonder die schakelaar geldt de rolcontrole ook lokaal, en in Azure wordt de schakelaar altijd
geweigerd (#1700).

---

## 2. Testmodus — ALLSTARS fictieve wedstrijden

De Admin GUI heeft een ingebouwde testmodus waarmee Planning en Veld optimalisatie volledig op fictieve data kunnen worden getest, zonder de echte Sportlink-wedstrijden te beïnvloeden.

**Activeren:** Kies **AllStars FC** in de club-keuzelijst midden in de bovenbalk. Die keuzelijst
verschijnt zodra er meer dan één club in de installatie staat; de democlub staat er standaard in.  
**Verlaten:** Kies in diezelfde keuzelijst uw eigen club weer.

In testmodus:
- Verschijnt boven in de zijbalk een oranje blok met **TESTMODUS** en daaronder
  **AllStars FC — geen productiedata**, en kleurt de club-keuzelijst in de bovenbalk oranje
- Laden Planning en Veld optimalisatie fictieve wedstrijden in plaats van de echte wedstrijden van uw club
- Verschijnt onderaan de zijbalk het kopje **TESTMODUS** met daaronder het menu-item **Testdata**,
  voor het invoeren van fictieve wedstrijden
- Zijn synchronisatie en e-mailverwerking op de Instellingen-pagina verborgen (niet van toepassing)

Volledige documentatie: [docs/TESTMODUS-ALLSTARS.md](TESTMODUS-ALLSTARS.md)

### Sneller wisselen tussen zaterdagen

Planning haalt na het laden tot vier volgende zaterdagen op. Een pas opgehaalde dag verschijnt direct
met **Actuele stand controleren…** terwijl de pagina opnieuw controleert.

Bij Sportlink-uitval verschijnt **Synchronisatie mislukt - planning mogelijk niet actueel** bovenaan.
De laatst geslaagde stand voor dezelfde club en datum blijft zichtbaar zolang de pagina openstaat.
Als deze dag nog niet kon worden opgehaald, toont Planning de waarschuwing zonder wedstrijdlijst.
Wedstrijdwijzigingen en delen pauzeren. Klik op **Opnieuw proberen** om te controleren of de koppeling weer
werkt. Zodra een actuele stand binnenkomt, zijn de acties weer beschikbaar.

### Planning en Veld optimalisatie — hover-highlight en sticky tijdlijn (#1315, generiek gemaakt bij #1398)

De kaart **"Veldbezetting op [datum]"** op de pagina **Planning** toont wat er voor die dag al
gepland staat: een tijdlijn per veld, met daaronder een tabel met dezelfde wedstrijden. Sinds #1361
staat op deze pagina ook een Sportlink-kolom, op dezelfde manier als op Veld optimalisatie
hieronder — zie hoofdstuk 19 voor de Sportlink Web Extension zelf.

**Alles wat Sportlink toont staat er ook (#1582).** De Planning is gebaseerd op de veldplanner van Sportlink Club: elke
wedstrijd die daar op uw park staat, ook van een andere club, staat ook in de tabel en de tijdlijn (met het label *Alleen in
Sportlink*). Een wedstrijd uit onze eigen gegevens die Sportlink niet kent blijft zichtbaar met het label *Niet in Sportlink*,
en boven de tabel staat dan een melding: controleer in Sportlink of de wedstrijd is verwijderd of verplaatst, en voer zo nodig een
synchronisatie uit. Een wedstrijd wordt aan Sportlink gekoppeld via het ID dat Sportlink zelf aan de wedstrijd geeft, nooit via de teamnaam: een andere schrijfwijze van een club geeft dus geen dubbele regel meer. De kolom
**Tegenstander** toont de andere ploeg van de wedstrijd, ook bij een uitwedstrijd.

**Sportlink is leidend (#1547, #1563).** De tijdlijn toont elke wedstrijd zoals de veldplanner in
Sportlink Club hem toont: hetzelfde veld, dezelfde aanvangstijd en een blok van dezelfde lengte. Veld,
tijd en blokduur worden sinds #1563 bij elk openen van de dag rechtstreeks bij Sportlink opgehaald
(één leesaanroep per accommodatie en dag, kort onthouden): speelduur plus pauze, met het in- en
uitloopdeel van Sportlink erbij. De pauze is dus niet altijd vijftien minuten — bij 35+ is hij tien.
Planning gebruikt de bestaande databaseweergave in demo en wanneer de koppeling uitstaat of nog moet worden ingesteld.
**Veld optimalisatie** gebruikt de ingestelde speeltijden en de gekozen buffer volgens zijn eigen regels.
Een lange wedstrijdnaam loopt over twee regels door, met de
aanvangstijd vóór de naam op dezelfde regel; de volledige naam staat ook in de tooltip. Ziet u toch een
verschil met Sportlink, start dan eerst een synchronisatie.

- **Hover-highlight:** beweeg de muis over een rij in de tabel, of over een blok in de
  tijdlijn — de bijbehorende wedstrijd licht in beide oranje op. Zo is snel terug te vinden
  waar een wedstrijd uit de lijst zich visueel op het veld bevindt, en andersom. Sinds #1398
  werkt dit op dezelfde manier op **Veld optimalisatie**, in zowel het tabblad **Huidig** als
  **Optimaal** — één gedeelde implementatie (`GanttHoverState`) in plaats van een aparte
  kopie per pagina.
- **Sticky tijdlijn:** alleen op de kaart "Veldbezetting" van **Planning** blijft de tijdlijn
  zichtbaar bovenin beeld terwijl u door de wedstrijdentabel eronder scrollt — handig bij een
  dag met veel wedstrijden. Op een smal scherm (mobiel, breedte < 641px) is dit uitgeschakeld,
  omdat daar ook de bovenbalk zelf niet sticky is. De tijdlijnen op **Veld optimalisatie** zijn
  niet sticky.

### Planning en Veld optimalisatie — delen als HTML of PDF (#1364)

Onderaan **Planning** staat het blok **Veldbezetting delen**, en onderaan **Veld optimalisatie**
(zodra er een planning is berekend) het blok **Planning delen**. Klik op de titel om het blok te openen.

- **Voorbeeld en HTML:** een voorbeeldweergave van de gekozen dag. **HTML kopiëren** zet de pagina op
  het klembord (voor in een e-mail), **HTML downloaden** bewaart haar als bestand.
- **PDF downloaden (alleen als PDF-export aan staat, #1459):** een A4-liggend document met per wedstrijd tijd, team, tegenstander, veld en
  competitie. Bestandsnamen zijn `veldbezetting-<datum>.pdf`, `huidige-planning-<datum>.pdf` of
  `optimale-planning-<datum>.pdf`. Een kolom Scheidsrechter verschijnt alleen als die gegevens bekend zijn.
- **Welke planning wordt gedeeld:** op Planning de datum bovenin de pagina. Op Veld optimalisatie de
  tab die u op dat moment bekijkt (**Huidig** of **Optimaal**), met de datum en buffer waarmee u de
  planning hebt berekend; de titel van het document zegt welke van de twee het is.
- **PDF-export aanzetten:** de PDF-knop verschijnt alleen als een beheerder bij **Instellingen → PDF-export**
  de schakelaar *PDF-export van planningen inschakelen* aanzet en opslaat. Die staat standaard **uit**. De PDF
  gebruikt de bibliotheek QuestPDF onder de gratis Community-licentie, die alleen geldt voor organisaties met
  een jaaromzet onder 1 miljoen USD; door de schakelaar aan te zetten bevestigt u dat dit voor uw vereniging
  geldt. HTML kopiëren en downloaden werken altijd. Staat de schakelaar aan, dan zien ook gebruikers zonder beheerdersrol de
  PDF-knop op Planning; staat hij uit, dan verdwijnt de knop en weigert de server een PDF-verzoek (409).
- **Handmatig versleepte wedstrijden gaan mee (#1460):** op Veld optimalisatie bevat het gedeelde
  HTML- of PDF-bestand de planning zoals die op het scherm staat, ook nadat u wedstrijden zelf hebt
  verplaatst. Er wordt niets opgeslagen; de pagina stuurt de getoonde lijst eenmalig mee.
- **Rechten:** Planning delen kan elke ingelogde gebruiker; Veld optimalisatie blijft alleen voor beheerders.

### Veld optimalisatie — twee tabs: Huidig en Optimaal

De pagina **Veld optimalisatie** (#1361, vóór die splitsing het onderste deel van de toenmalige
pagina Dagplanning) laadt bij openen automatisch een berekend plan, zichtbaar in de
samenvattingsbalk (wedstrijden, zonder veld, zonder tijd, te wijzigen, optimale eindtijd) en
daaronder twee tabs (#689). **Huidig** is de eerste tab en staat bij openen standaard actief — u
ziet dus eerst de bestaande Sportlink-stand voordat u eventueel naar Optimaal wisselt:

| Tab | Wat je ziet |
|---|---|
| **Huidig** | De stand zoals die nu in Sportlink staat. Niet te verslepen. |
| **Optimaal** | De planning zoals de planner die voorstelt. Wedstrijden zijn hier te **verslepen** naar een andere tijd of een ander veld. |

Wijzigt u de **Buffer** of klikt u opnieuw op **Optimaliseer**, dan wordt het plan herberekend en
springt de weergave terug naar de tab Huidig.

Na het verslepen van een wedstrijd in de tab Optimaal controleert de pagina meteen of de nieuwe stand
nog klopt, met dezelfde regels als de planner: twee wedstrijden op hetzelfde veldgedeelte tegelijk, te
weinig tijd tussen twee wedstrijden op één veld, en een team dat tegelijk (of te kort na elkaar) op
twee velden staat. Daarbij tellen ook de **Buffer vóór**/**Buffer na** uit de teamregels mee: is die
groter dan de algemene buffer, dan noemt de waarschuwing "de vereiste teambuffer van N min" (#1430).
Rond een wedstrijd waarvan de Sportlink-speelduur leidend is geldt geen appbuffer; twee zulke
wedstrijden mogen direct op elkaar aansluiten. Een echte overlap blijft verboden (#1814).

Elke tab heeft dezelfde opbouw: eerst de **tijdlijn per veld**, daaronder de **wedstrijdenlijst** van
diezelfde stand. Omdat beide tabs op exact dezelfde hoogte beginnen, werkt wisselen als het
vergelijken van twee foto's: je oog springt niet en je ziet direct wat er in de veldbezetting
verandert. Eerder stonden hier twee verschillende vergelijkingen door elkaar — een tabel met
"huidig" en "optimaal" in kolommen naast elkaar, én tabs die alléén de tijdlijn wisselden terwijl de
tabel bleef staan.

De **filterknoppen** (Alles / Wijzigingen / Probleem) gelden voor beide tabs. Filter je op
"Wijzigingen", dan zie je in beide standen dezelfde selectie — dat maakt de vergelijking pas echt
bruikbaar.

De **wedstrijdenlijst** staat altijd gesorteerd op aanvangstijd, vroeg naar laat (#1331). Staan er
meerdere wedstrijden op dezelfde tijd, dan bepaalt de veldvolgorde die voor uw club is ingesteld
(WZ Instellingen → Velden) de volgorde binnen die tijd — dit werkt hetzelfde ongeacht of uw velden
namen als "Veld 1"/"Veld 2" of "A"/"B"/"C" hebben. Een wedstrijd zonder (geldige) tijd of veld
staat altijd onderaan.

De kolom **Wijziging** staat in beide tabs. In de tab Huidig is die juist het nuttigst: daar zie je
welke wedstrijd gaat verschuiven, en met één klik op Optimaal zie je waarheen.

De kolom **Voorkeurstijd** toont in de tab Optimaal de gewenste tijd mét de afwijking; in de tab
Huidig alleen de gewenste tijd. Die afwijking is namelijk berekend op de optimale planning — hem bij
de huidige stand tonen zou een getal beweren dat daar niet op is berekend.

De bediening, samenvatting en tijdlijn staan boven de wedstrijdenlijst. De lijst heeft een eigen
scrollbalk; de kolomkop blijft zichtbaar terwijl u door wedstrijden bladert. Dubbelklik op een
wedstrijdblok om die wedstrijd in de lijst te markeren en ernaartoe te scrollen. Met touch tikt u eenmaal;
met het toetsenbord gebruikt u Enter of Spatie. Activeren via een schermlezer selecteert ook. De selectie blijft
staan wanneer u tussen Huidig en Optimaal wisselt. Valt de geselecteerde wedstrijd buiten het actieve
filter, dan blijft het filter actief en wordt alleen die wedstrijd tijdelijk toegevoegd met de badge
**Buiten filter**.

Sleep de balk tussen de tijdlijn en de lijst om de verdeling aan te passen. U kunt de balk ook met het
toetsenbord bedienen: activeer de bij Tab zichtbare knop **Ga naar paneelhoogte en wedstrijdenlijst** om de wedstrijdblokken over te slaan, of Tab naar de balk, gebruik de pijltjestoetsen om de hoogte te wijzigen, Home en
End voor de kleinste en grootste hoogte. Op smalle schermen kan het bovenste deel zelf scrollen zodat
de bediening en tijdlijn bereikbaar blijven. Zonder eigen aanpassing volgt de paneelhoogte de inhoud bij een tabwissel. Een vinkje markeert de selectie; de stippellijn van een handmatige verplaatsing blijft daarnaast zichtbaar.

### Veld optimalisatie — status-badges

Veld optimalisatie heeft **twee losse kolommen** die makkelijk verward worden (#666):

**Kolom "Wijziging"** — verplaatst de planner deze wedstrijd t.o.v. wat er nu in Sportlink staat?

| Badge | Betekenis |
|---|---|
| Ongewijzigd (grijs) | De planner laat deze wedstrijd staan |
| Nieuw (geel) | Nieuw timeslot toegewezen (had nog geen veld of tijd) |
| Wijzig (blauw) | Bestaand slot wordt verplaatst |
| Probleem (rood) | Geen slot mogelijk (velden vol) |
| Onbekend (grijs) | Team heeft geen speeltijdsconfiguratie (bijv. veldboeking door 'Toernooi commissie') — wordt ongewijzigd getoond, optimizer slaat het over |

**Kolom "Voorkeurstijd"** — staat de wedstrijd op de gewenste tijd?

| Badge | Betekenis |
|---|---|
| Tijd, groen | Exact op de voorkeurstijd |
| Tijd + afwijking, geel | Tot en met 15 minuten ernaast |
| Tijd + afwijking, rood | Meer dan 15 minuten ernaast |
| — | Geen voorkeurstijd voor dit team en geen standaardtijd voor de leeftijdscategorie |
| ander veld (grijs, achter de tijd) | Het team heeft een voorkeursveld, maar dat was bezet — de planner koos een ander veld |

Achter de tijd staat de herkomst: **regel** (teamregel voorkeursveld met tijd), **team** (eigen
voorkeurstijd) of **standaard** (standaardtijd van de leeftijdscategorie).

**Afwijkende tijd voor één team.** Leg in **Speeltijden** de standaardtijd per leeftijdscategorie vast
(bijvoorbeeld JO23 om 12:00) en voeg in **Voorkeurstijden** alleen de teams toe die daarvan afwijken
(bijvoorbeeld JO23-4 om 15:30). De planner zoekt eerst het specifieke team; is dat er niet, dan geldt de
standaardtijd van de categorie. Het maakt niet uit hoe het team geschreven is: `JO23-4`, `O23-4` en de
Sportlink-notatie met clubnaam ervoor zijn hetzelfde team.

> **Waarom twee kolommen?** Tot #666 was er één groene "OK"-badge die alleen keek of de planner iets
> verplaatste. Een wedstrijd die bleef staan toonde dus "OK", ook als die 60 minuten van de gewenste
> tijd af lag. Die twee vragen zijn nu gescheiden.

### Zelf schuiven in de tijdlijn

De berekende planning is met de muis aan te passen (#666). Sleep een wedstrijdblok in de tijdlijn:

- **naar links of rechts** voor een andere tijd — de tijd springt op stappen van 5 minuten;
- **naar een andere rij** voor een ander veld.

De tabel, de eindtijd en het aantal te wijzigen wedstrijden lopen direct mee. Wedstrijden die je zelf
hebt verplaatst krijgen een stippellijn, zodat je onderscheid ziet met wat de planner koos.

Ontstaat er een onmogelijke planning — twee wedstrijden die niet samen op één veld passen, of te weinig
ruimte ertussen — dan verschijnt boven de tijdlijn een waarschuwing die benoemt welke twee wedstrijden
het betreft. De wijziging wordt niet geblokkeerd; je ziet alleen dat het zo niet kan.

Alleen de tab **Optimaal** is te bewerken. De tab **Huidig** toont de stand uit Sportlink en
blijft ongewijzigd.

Teams met een grijze "Onbekend"-badge blokkeren wel hun tijdslot voor andere teams; ze worden niet als fout beschouwd.

---

## 3. Way of working

### Branches

- `main` — productie; alleen via PR, nooit direct pushen
- `develop` — integratiebranch; geen deploy, voor lokaal combineren en testen
- `feature/#<nr>-<slug>` — losse branches voor features en bugfixes (basis: `develop`)
- `hotfix/#<nr>-<slug>` — urgente productiefixes (basis: `main`)

### Feature-workflow

1. Branch aanmaken vanaf `develop`: `git checkout -b feature/#<nr>-<slug> develop`
2. Implementeren, bouwen, verifiëren (`.\scripts\dev\Test-App.ps1`)
3. Commit + push + PR naar `develop`
4. CI security gate groen → PR mergen

### Hotfix-workflow

1. Branch aanmaken vanaf `main`: `git checkout -b hotfix/#<nr>-<slug> main`
2. Fix + PR naar `main`
3. Na merge de fix terugbrengen in `develop` met een aparte `feature/#<nr>-backport-…`-branch vanuit
   `develop` die uitsluitend de code, tests en documentatie van de hotfix bevat — **niet** het
   versienummer en niet de CHANGELOG-sectie van de release (een PR `main` → `develop` zou die
   meenemen). Procedure en controle: `docs/VERSIONING.md`, sectie *Hotfix en backport naar develop*
4. CI op `main` controleert de deploy (`.github/workflows/deploy.yml`)

---

## 3a. Azure resources aanmaken (eenmalig — reeds gedaan)

De resources zijn aangemaakt en actief. Deze sectie is documentatie voor toekomstige herinrichting.

### Static Web App aanmaken

```bash
az staticwebapp create --name swa-<clubcode>-sportlink --resource-group rg-<clubcode>-sportlink --location westeurope --sku Free
```

### Deployment token ophalen en opslaan als GitHub Secret

```bash
az staticwebapp secrets list --name swa-<clubcode>-sportlink --resource-group rg-<clubcode>-sportlink --query "properties.apiKey" -o tsv
```

Sla de waarde op als GitHub Secret `AZURE_STATIC_WEB_APPS_API_TOKEN`. De `blazor-deploy` job
in `.github/workflows/deploy.yml` gebruikt dit token bij elke push naar `main`.

> **Geen SWA-Function koppeling:** de Function App is **niet** gelinkt aan de SWA.
> De SWA dient alleen statische Blazor-bestanden. API-calls gaan rechtstreeks van Blazor
> naar de Function App via Bearer tokens — geen SWA-proxying, geen `az staticwebapp backends link`.

---

## 4. Entra ID app-registratie

### App Registration aanmaken

1. Azure Portal → **Microsoft Entra ID** → **App registrations** → **New registration**
2. Naam: `Sportlink Admin GUI`
3. Supported account types: **Single tenant**
4. Redirect URI: **Single-page application (SPA)** → `https://<swa-host>/authentication/login-callback`
5. **Register**

### API scope aanmaken

1. **Expose an API** → **Add a scope**
2. Application ID URI: accepteer de default (`api://<client-id>`)
3. Scope name: `Admin.Access`
4. Wie kan toestemming geven: **Admins and users**
5. **Add scope**

> Deze scope wordt gebruikt door Blazor als `DefaultAccessTokenScopes` in `Program.cs`.

### App rollen aanmaken

1. **App roles** → **Create app role**
2. Display name: `Admin`, Value: `admin`, Allowed member types: **Users/Groups** → **Apply**
3. Herhaal voor `user` (ingelogde gebruiker: Planning en het Sportlink-paneel bekijken) en voor
   `Wedstrijdzaken` (mag daarnaast Sportlink-wijzigingen doorvoeren; zie §19 en §19a)

### Easy Auth configureren op de Function App

Easy Auth valideert het Bearer token server-side vóórdat het de functies bereikt.

1. Azure Portal → **Function App** (`func-<clubcode>-sportlink`) → **Authentication**
2. **Add identity provider** → **Microsoft**
3. App Registration: **Pick an existing app** → `Sportlink Admin GUI`
4. Unauthenticated requests: **HTTP 401 Unauthorized**
5. **Add**

Controleer na het instellen dat `WEBSITE_AUTH_ENABLED = True` in de Application Settings staat.

### Assignment required

1. Azure Portal → **Enterprise applications** → `Sportlink Admin GUI`
2. **Properties** → **Assignment required** → **Yes**

Zonder deze instelling kan elke tenant-gebruiker een token ophalen — ook zonder toegewezen rol.

---

## 5. Roltoewijzing

1. Azure Portal → **Enterprise applications** → `Sportlink Admin GUI`
2. **Users and groups** → **Add user/group**
3. Selecteer de gebruiker → **Select a role** → **Admin** → **Assign**

Alleen gebruikers met de `admin`-rol krijgen toegang tot de `/api/beheer/*` endpoints.
Gebruikers zonder rol zien de `NoAccess`-pagina in Blazor (frontend-gate, App.razor) én
krijgen 403 van de Function App (backend-gate, EasyAuthHelper).

### Verplichte 3-user-test bij elke auth-wijziging

| Gebruiker | Configuratie | Verwacht resultaat |
|---|---|---|
| Admin-user | Rol `admin` toegewezen | Volledige UI, alle API-calls slagen |
| Tweede user | Rol `user` toegewezen | UI laadt, read-API werkt |
| Derde user | Geen rol | `NoAccess`-pagina, geen sidebar/navigatie |
| Externe user | Andere tenant of guest | Kan niet inloggen (Entra weigert) |

---

## 6. Auth-architectuur in productie

### Hoe het werkt

```
Browser (Blazor WASM)
  │
  ├─ App.razor: GetAuthenticationStateAsync() als eerste actie
  │    Niet ingelogd? → NavigateToLogin → Microsoft login-pagina
  │    Ingelogd maar geen rol? → NoAccess-pagina
  │    Admin? → MainLayout + volledige UI
  │
  ├─ MSAL haalt Bearer token op bij Entra ID
  │    Token bevat 'roles' claim met 'admin'
  │    CustomUserFactory pakt JSON-array uit naar losse claims
  │
  └─ De domeinclients (via AdminApiTransport) sturen het Bearer token mee via AuthorizationMessageHandler
       │
       ▼
  Azure Function App (func-<clubcode>-sportlink)
    Easy Auth valideert het token (X-MS-CLIENT-PRINCIPAL header)
    EasyAuthHelper.RequireAdmin() checkt 'admin' rol op alle /api/beheer/* endpoints
```

### Configuratie (`BlazorAdmin/wwwroot/appsettings.Production.json`)

```json
{
  "FunctionBaseUrl": "https://func-<clubcode>-sportlink.azurewebsites.net",
  "AzureAd": {
    "Authority": "https://login.microsoftonline.com/<tenant-id>",
    "ClientId": "<client-id>",
    "ValidateAuthority": true
  },
  "PostLogoutRedirectUrl": "https://www.<clubdomein>.nl/"
}
```

Dit bestand wordt **automatisch aangemaakt door CI** (`deploy.yml`) vanuit
`appsettings.Production.template.json` + GitHub Variables. **Nooit handmatig committen —
het staat in `.gitignore` en mag niet in de repository.** Zie `docs/ARCHITECTUUR.md` §8.2.4 (tabel
"Secrets en configuratie").

### Verificatie na elke auth-wijziging

1. Open de site in een verse Incognito/InPrivate sessie (geen oude MSAL-token in localStorage)
2. Microsoft login-pagina verschijnt binnen 2-3 seconden — anders is MSAL niet correct geconfigureerd
3. Vóór inloggen: geen sidebar, geen navigatie, geen FEEDBACK-knop zichtbaar
4. Na inloggen met admin-rol: volledige UI laadt, alle API-calls slagen
5. F12 → Network: controleer dat MSAL redirect naar `login.microsoftonline.com` gaat

---

## 7. Lokaal testen met Azure SWA CLI (optioneel)

De SWA CLI emuleert de statische hosting lokaal en dwingt `staticwebapp.config.json` routeregels af.
Omdat de auth in v2 via MSAL in Blazor verloopt (niet via SWA-routeregels), is de SWA CLI
voornamelijk nuttig voor het testen van de navigatiefallback en cache-headers.

### Vereisten (eenmalig)

```powershell
npm install -g @azure/static-web-apps-cli
swa --version
```

### Opstarten

Start de backends met `scripts/dev/Start-Debug.ps1`, daarna in een vierde terminal:

```powershell
# In de repo root (waar swa-cli.config.json staat)
swa start sportlink-admin
# SWA emulator draait op http://localhost:4280
```

De SWA CLI proxied de Blazor dev server (`http://localhost:5242`). Er is geen `/api/*` proxy
meer naar de Function App — API-calls gaan rechtstreeks van Blazor naar poort 7094.

In de lokale Blazor dev-omgeving (`ASPNETCORE_ENVIRONMENT=Development`) is altijd
`AlwaysAuthenticatedStateProvider` actief — je bent automatisch admin zonder MSAL.
De SWA CLI voegt hieraan geen extra auth-laag toe.

Voor een volledige productie-emulatie (met échte MSAL-flow):

```powershell
dotnet publish BlazorAdmin/BlazorAdmin.csproj -c Release -o ./blazor-publish
swa start ./blazor-publish/wwwroot --api-devserver-url http://localhost:7094
```

---

## 8. Snel testen (endpoints direct)

```powershell
# Lokaal: alle endpoints zonder authenticatie (Easy Auth niet actief lokaal)
Invoke-RestMethod http://localhost:7094/api/health
Invoke-RestMethod http://localhost:7094/api/beheer/settings
Invoke-RestMethod http://localhost:7094/api/beheer/sync/status
Invoke-RestMethod http://localhost:7094/api/beheer/templates
Invoke-RestMethod http://localhost:7094/api/beheer/voorkeurstijden
Invoke-RestMethod http://localhost:7094/api/beheer/email-log
```

Of gebruik het geautomatiseerde verificatie-script:

```powershell
.\scripts\dev\Test-App.ps1              # schema + build + endpoints + Blazor-pagina's
.\scripts\dev\Test-App.ps1 -Fix         # herstelt schema-drift automatisch
.\scripts\dev\Test-App.ps1 -Verbose     # volledige output per check
```

Zie [docs/VERIFICATIE-SCRIPTS.md](../docs/VERIFICATIE-SCRIPTS.md) voor een volledig overzicht van
wat `scripts/dev/Test-App.ps1` controleert.

---

## 9. Architectuur — bekende valkuilen bij lokale oplevering

Bij de v2-implementatie werden vier fouten pas bij runtime ontdekt die `dotnet build` gewoon liet
passeren. Documentatie hiervan zodat deze fouten nooit meer onopgemerkt voorbij komen.

### Valkuil 1: .NET runtime mismatch

**Symptoom:** `func start` crasht direct met exit code `0x80008096`, log toont
`Value cannot be null. (Parameter 'provider')`.

**Oorzaak:** `<TargetFramework>netX.0</TargetFramework>` in het csproj verwijst naar een .NET-versie
die niet geïnstalleerd is op de devmachine. `dotnet build` compileert succesvol mits de SDK
aanwezig is; de runtime is een andere installatie.

**Oplossing:** Controleer welke runtimes beschikbaar zijn (`dotnet --list-runtimes`) en zorg dat
`TargetFramework` daarmee overeenkomt. Huidig: `net10.0` (de .NET 10 SDK brengt de runtime mee).

**Controle:** `func start` toont "Worker process started and initialized" — anders is er een
runtime mismatch.

---

### Valkuil 2: Gereserveerd route-prefix `admin/`

**Symptoom:** Alle functies met `Route = "admin/..."` staan bij `func start` in error:
`"The specified route conflicts with one or more built in routes"`.

**Oorzaak:** De Azure Functions host reserveert `/admin/*` voor interne endpoints (key-management,
host status). Dit is gedocumenteerd maar niet uitgestoten door de compiler.

**Oplossing:** Gebruik nooit `admin/` als route-prefix. In deze codebase: `beheer/`.
- Fout: `Route = "admin/settings"`
- Correct: `Route = "beheer/settings"`

**Controle:** Zoek na elke nieuwe Function op `"admin/` in route-attributen.

---

### Valkuil 3: Transitive dependency vulnerability

**Symptoom:** `dotnet build` slaagt, maar bevat `NU1903 warning`: hoge ernst kwetsbaarheid
in een transitive package.

**Oorzaak:** Een dependency sleept een kwetsbare subpackage mee. De vulnerability warning
blokkeert later de Security Gate in CI.

**Oplossing:** Controleer met `dotnet build 2>&1 | Select-String "NU19"` en upgrade de
betreffende package naar een versie zonder kwetsbare transitive dependencies.

**Controle:** 0 NU1903/NU1904 warnings in build output.

---

### Valkuil 4: CORS poort-mismatch

**Symptoom:** Blazor laadt, maar alle API-calls falen met CORS-error in de browser console.

**Oorzaak:** `BlazorAdmin/Properties/launchSettings.json` wijst naar poort 5242 (Blazor default),
maar de CORS-whitelist in `FunctionApp/Program.cs` bevat een andere poort.

**Oplossing:** De CORS origins in `Program.cs` moeten de werkelijke Blazor dev-poort bevatten:
`http://localhost:5242` en `https://localhost:7242`.

**Controle:** `BlazorAdmin/Properties/launchSettings.json` → `applicationUrl` → controleer of alle
vermelde poorten in de CORS-origins staan.

---

### Valkuil 5: Blazor WASM rolt roles JSON-array naar string

**Symptoom:** Gebruiker heeft de `admin`-rol in Entra ID maar `IsInRole("admin")` geeft `false`.
De gebruiker ziet de `NoAccess`-pagina ondanks correcte roltoewijzing.

**Oorzaak:** Blazor WASM cast een `"roles": ["admin"]` JSON-array uit het ID-token naar één claim
met de JSON-string als waarde (`'["admin"]'`), waardoor `IsInRole("admin")` faalt.

**Oplossing:** `CustomUserFactory` in `BlazorAdmin/Services/CustomUserFactory.cs` pakt de array
uit naar losse claims. Geregistreerd via `.AddAccountClaimsPrincipalFactory<CustomUserFactory>()`
in `Program.cs`.

**Controle:** Na inloggen met admin-rol: geen `NoAccess`-pagina, sidebar en navigatie zichtbaar.

---

### Verificatiescript

`scripts/dev/Test-App.ps1` automatiseert de meeste controles:

```powershell
# Start services (Azurite + FunctionApp + BlazorAdmin)
.\scripts\dev\Start-Debug.ps1

# Wacht ~15 seconden, dan volledige verificatie:
.\scripts\dev\Test-App.ps1

# Met schema-drift herstel:
.\scripts\dev\Test-App.ps1 -Fix
```

Het script doorloopt:
1. Database-verbinding en schema-validatie (tabelstructuur + kolommen)
2. `dotnet build FunctionApp` — bouwt met warnings-als-fouten check
3. API smoke tests: health, beheer/settings, beheer/sync/status, beheer/templates,
   beheer/voorkeurstijden, beheer/velden, beheer/email-log
4. Feedback widget (GitHub-integratie)
5. Blazor-pagina checks: alle gewijzigde routes

Exitcode 0 = alles groen. Exitcode 1 = minimaal één check gefaald.

**Wanneer uitvoeren:** Altijd vóór een commit of oplevering. `dotnet build` slaagt ≠ werkt.

---

## 9a. Het startscherm en de bovenbalk

> **Vanaf hier gaat het over de schermen zelf.** De hoofdstukken hierboven zijn voor de technisch
> beheerder die de installatie opzet; u heeft ze niet nodig om met de app te werken.

### Het dashboard

Na inloggen komt u op het **Dashboard**. Dat is een startpagina met snelkoppelingen naar de
schermen die u het vaakst nodig heeft:

| Tegel | Waarvoor |
|---|---|
| **Teambegeleiding** | Contactgegevens van teambegeleiders bekijken en een vraag doorsturen |
| **Planning** | Bekijken wat er nu al in Sportlink gepland staat voor een speeldag |
| **Veld optimalisatie** | Wedstrijden optimaliseren en de veldindeling voor een speeldag beheren (#1361, vóór die splitsing samen met Planning het scherm Dagplanning) |
| **Leermomenten** | Correcties op de AI-classificatie beoordelen (zie hoofdstuk 16a) |
| **Email-tester** | De e-mailverwerking uitproberen zonder iets te versturen (zie hoofdstuk 20) |

Klik op een tegel om er direct naartoe te gaan. Alles is ook bereikbaar via de zijbalk links.
Heeft u bij **Thema** een clublogo ingesteld, dan staat dat bovenaan het dashboard.

### De bovenbalk — waaronder het wisselen van club

Boven elk scherm staat een smalle balk met, van links naar rechts:

- **De club-keuzelijst** (midden). Deze verschijnt alleen als er meer dan één club in de
  installatie staat — in de praktijk uw eigen club plus de democlub **AllStars FC**. Kiest u hier
  een andere club, dan tonen álle schermen voortaan de gegevens van die club. Dit is tegelijk de
  schakelaar voor de testmodus: kiest u AllStars FC, dan werkt u in demodata (zie hoofdstuk 2 en
  hoofdstuk 13). Uw keuze wordt door de browser onthouden, ook na afsluiten — kiest u later uw
  eigen club weer, dan bent u terug in de echte gegevens.
- **Backend start op…** verschijnt op deze plek in plaats van de keuzelijst zolang de server nog
  aan het opstarten is. Dit duurt bij een koude start tot ongeveer een halve minuut en verdwijnt
  vanzelf.
- **Het versienummer** van de applicatie (rechts).
- **De zon/maan-knop** voor lichte of donkere weergave — zie hoofdstuk 21.
- **De FEEDBACK-knop** om een melding te doen — voor iedere ingelogde gebruiker, zie hoofdstuk 23.
- **About**, een link naar de broncode van het project.

### De zijbalk

De zijbalk links bevat in deze volgorde (indeling #1647): **Dashboard**; het uitklapbare menu
**DEBUG** (alleen voor beheerders) met *Email-tester (dry-run)*, *AI-leermomenten*, *Feedback* (zie
§23a) en *E-maillog* (zie §20); daarna **Teambegeleiding**, **Planning**, dan (alleen onder een
voorwaarde, zie hieronder) **Wedstrijd aanmaken** en **Wijzigingsverzoeken**, en **Veld
optimalisatie**. Daaronder staan twee uitklapbare menu's: **WZ Instellingen** met *Speeltijden*,
*Velden* en *Team voorkeurstijden*, en **Admin** met *App instellingen* (voorheen "Instellingen"),
*Sportlink Web Extension* (zie §19), *Teambegeleiding importeren*, *E-mailtemplates*, *Rechten per
rol* (zie §19a), *Teamaliassen* en *Club-thema*. Een menu klapt vanzelf open als u op een van zijn
schermen bent.

**Wie ziet wat.** Een beheerder ziet alles. Een andere gebruiker ziet alleen de items waar zijn rol
volgens **Rechten per rol** (§19a) recht op heeft; een menu zonder zichtbare items verdwijnt
helemaal. DEBUG en *Rechten per rol* zijn uitsluitend voor beheerders en niet instelbaar. Zolang
niets is ingesteld ziet een gewone gebruiker de items van het hoofdmenu (Dashboard, Teambegeleiding,
Planning, Wedstrijd aanmaken, Wijzigingsverzoeken, Veld optimalisatie) maar niet WZ Instellingen en
Admin. Het verbergen van een item is gebruiksgemak: de server beveiligt elk scherm en elke aanroep
zelf.

Twee menu-items verschijnen bovendien alleen onder een voorwaarde:

- **Wedstrijd aanmaken** (zie §18a) en **Wijzigingsverzoeken** staan er alleen als de Sportlink Web
  Extension is ingeschakeld (hoofdstuk 19) én de rol er recht op heeft. Ze staan bewust direct onder
  Planning, want daar werkt u ook mee (#1468).
- Onder het menu Admin komt nog het kopje **TESTMODUS** met daaronder **Testdata**; dat staat er
  alleen als AllStars FC in de club-keuzelijst is gekozen.

Onderaan de zijbalk staat wie er is ingelogd, met de knop **Uitloggen**.

---

## 10. Teambegeleiding-pagina (`/teambegeleiding`)

De pagina `/teambegeleiding` stelt beheerders én gebruikers met de **user-rol** in staat team-contactgegevens op te zoeken en vragen door te sturen aan de begeleiding.

### Functionaliteit

1. **Team selecteren** — keuzelijst met alle teams waarvan begeleiders bekend zijn
2. **Begeleiders inzien** — kaarten per begeleider met naam, teamrol, e-mailadres en telefoonnummer.
   U moet ingelogd zijn om deze pagina te kunnen openen, dus deze contactgegevens zijn alleen
   zichtbaar voor mensen die toegang hebben tot dit beheerscherm. Zichtbaarheid is daarmee geen
   aparte afweging per veld, maar een gevolg van wie er mag inloggen. De badge toont de **functie**
   uit de Sportlink-export, bijvoorbeeld "Technische staf - Trainer/coach" (#1360); zo ziet u
   doordeweeks de trainer en in het weekend de teammanager. Staat er alleen de brede teamrol, dan is de
   begeleidersgroep nog niet opnieuw geïmporteerd met de kolom *Functie* (zie 10a).
   **Inzagelog (#1701).** Elke keer dat de kaarten van een team worden opgehaald, legt de app vast wie dat
   deed (Entra object-ID en weergavenaam), wanneer, voor welk team en hoeveel kaarten — nooit de gegevens
   van de begeleiders zelf. Zo kan de club een begeleider vertellen wie zijn gegevens heeft ingezien. Lukt
   het vastleggen niet, dan geeft de server geen gegevens terug (de pagina toont dan geen kaarten). De regels worden na 12
   maanden automatisch verwijderd; opvragen per persoon staat in
   [ADMIN-VERZOEK-VAN-BETROKKENE.md](ADMIN-VERZOEK-VAN-BETROKKENE.md).
3. **"Email Aan"-veld** — bewerkbaar tekstveld, standaard gevuld met alle begeleiders van het team in
   `"Naam" <adres>; ...`-notatie. Dit veld bepaalt **daadwerkelijk** wie de mail bij "Vraag doorsturen"
   ontvangt (#765) — er is dus geen verschil meer tussen wat u ziet en wat er verstuurd wordt.
   - **Herstel** — zet het veld terug naar de volledige begeleiderslijst
   - **Kopieer** — kopieert de huidige (eventueel bewerkte) inhoud naar het klembord, voor gebruik in
     een los Outlook-bericht
   - Verwijder een begeleider uit het veld om diegene over te slaan, of voeg een eigen adres toe
   - Format per ontvanger: `"Naam" <trainer@voorbeeld.nl>` of een kaal adres, gescheiden door `;` of `,`
   - Maximaal 15 ontvangers per verzending; een ongeldig adres wordt geweigerd met een melding die
     precies aangeeft welk adres niet klopt
   - Een geel waarschuwingsbalkje verschijnt (niet-blokkerend) bij een adres dat niet in de
     begeleiderslijst van dit team voorkomt — controleer dit voordat u verstuurt
4. **Vraag doorsturen** — klik "Stel een vraag" → de kaart toont "Wordt verstuurd naar: …" met exact de
   inhoud van het "Email Aan"-veld → vul Onderwerp (optioneel) en Bericht in → "Versturen"
   - To: de ontvangers uit het "Email Aan"-veld (leeg → server-side fallback: hoogst-geprioriteerde
     begeleider, Trainer > Coach > Teamleider, met de coördinator als laatste terugval)
   - Reply-To: e-mailadres van de aanvrager (automatisch uit Entra ID)
   - BCC: de coördinator — het adres dat bij Instellingen is ingevuld onder *Planner e-mailadres*
   - Ontvangers antwoorden rechtstreeks naar de aanvrager
   - **Zelf testen**: vul uw eigen e-mailadres in bij "Email Aan" (in plaats van of naast de
     begeleiders) en verstuur een testvraag — u ontvangt de mail dan zelf en kunt controleren of
     "Beantwoorden" in Outlook naar u terugkomt. Klik daarna "Herstel" om het veld weer op de echte
     begeleiders te zetten
   - Elke verzending — automatisch opgezocht of zelf opgegeven — laat twee sporen na
     ([EMAIL-VERWERKING.md](EMAIL-VERWERKING.md), "Te onderscheiden van de handmatige doorstuur-actie"):
     een regel in het e-mailoverzicht van de app (hetzelfde overzicht als de automatische
     e-mailafhandeling) met het e-mailadres van de aanvrager, de ontvangers, het team en het tijdstip —
     **niet** de berichttekst — die na 30 dagen wordt verwijderd; en de
     BCC-kopie van het volledige bericht in de mailbox van het *Planner e-mailadres*, waar de
     bewaartermijnen van de app niet gelden. De teller "e-mailverwerking" op de Instellingen-pagina
     telt deze verzendingen op dit moment gewoon mee — er is (nog) geen aparte detailweergave per
     bericht

> **Menupositie:** Teambegeleiding staat bewust direct onder Dashboard in de zijbalk en als eerste tegel
> op het dashboard — het is het meest gebruikte scherm, omdat contactgegevens hier sneller te vinden
> zijn dan in Sportlink Club zelf (#669). De CSV-import staat sinds #1322 niet meer op dit scherm,
> zie 10a hieronder.

### API-endpoints

| Endpoint | Beschrijving |
|---|---|
| `GET /api/beheer/teambegeleiding` | Alle teams met begeleiding |
| `GET /api/beheer/teambegeleiding/{team}` | Begeleiders van team (naam, rol, e-mailadres, telefoonnummer); elke opvraging komt in het inzagelog (#1701) |
| `POST /api/beheer/teambegeleiding/doorsturen` | Doorsturen van vraag; `ontvangers` bepaalt de ontvangers (leeg → server-side coach-lookup) |

Auth: `AdminEndpoint.ExecuteAuthenticatedAsync` — toegankelijk voor elke ingelogde rol (admin +
user). Namen, e-mailadressen en telefoonnummers zijn persoonsgegevens; sinds #310 (mei 2026) was
dit voor alle vier Teambegeleiding-endpoints admin-only, maar de eigenaar heeft die beperking op
26-09-2026 bewust weer teruggedraaid voor deze drie endpoints (#1330) — dit was oorspronkelijk het
meest gebruikte scherm van de hele applicatie, ook voor gewone gebruikers. De vierde,
CSV-bulkimport-endpoint blijft wél admin-only, zie §10a hieronder.

---

## 10a. Teambegeleiding importeren (`/instellingen/teambegeleiding-import`)

Losgekoppeld van de team selectie/weergave-pagina bij #1322: CSV-import is een incidentele
beheerdersactie (vervangt de teambegeleiding van de club volledig), geen dagelijks scherm — daarom
staat deze pagina onder Instellingen in plaats van in het hoofdmenu. Bereikbaar via
**Admin → Teambegeleiding importeren** in het submenu (de pagina zelf heet "Teambegeleiding
importeren"), of via de kaart op de Instellingen-pagina zelf.

- CSV-export uit Sportlink inlezen; het scherm bevat de exportstappen en een voorbeeldweergave vóór
  bevestiging.
- **Kolom Functie (#1360):** de kolom *Functie* (of *Functie in team*) wordt mee ingelezen en getoond op
  Teambegeleiding. Ontbreekt de kolom, dan meldt de import dat; bestaande begeleiders krijgen hun functie
  pas na een nieuwe import. Een te lange waarde of onjuiste regel geeft een melding met het echte regelnummer
  in het bestand (HTTP 400, op beide databasevarianten, #1461).
- **Wat er met de gegevens gebeurt.** Uw browser leest het bestand in en toont een voorbeeld van
  de eerste vijf rijen, zodat u kunt controleren of u het juiste bestand heeft. Klikt u daarna op
  importeren, dan wordt **de volledige inhoud van de CSV naar de server gestuurd** (beveiligd,
  alleen voor uw ingelogde sessie) en daar meteen in de database verwerkt. De persoonsgegevens
  verlaten dus wél uw browser — dat is inherent aan een import. Het bestand zelf wordt nergens
  op de server bewaard en de inhoud komt niet in de logbestanden; wat blijft staan zijn de
  begeleidersgegevens in de database, plus één regel in het importlogboek met wie wanneer welk
  bestand heeft geïmporteerd en hoeveel rijen erin zaten.
- **Een import vervangt de bestaande teambegeleiding van de club volledig.** Het vervangen
  gebeurt in één keer: óf de volledige nieuwe lijst komt erin, óf er verandert niets. Een fout
  halverwege — bijvoorbeeld een te lange teamnaam — laat de vorige lijst dus ongemoeid, en twee
  mensen die tegelijk importeren kunnen geen half-samengevoegde lijst veroorzaken. Er wordt niets
  samengevoegd, dus een onvolledige export herstelt u door een complete export opnieuw te
  importeren.
- Volledige exportinstructie voor de beheerder: [ADMIN-TEAMBEGELEIDING-IMPORT.md](ADMIN-TEAMBEGELEIDING-IMPORT.md)

### API-endpoint

| Endpoint | Beschrijving |
|---|---|
| `POST /api/beheer/teambegeleiding/import` | CSV-import; vervangt alle rijen van de club |

Auth: `RequireAdmin()`.

---

## 11. Speeltijden-pagina (`/instellingen/speeltijden`)

De pagina `/instellingen/speeltijden` (alleen admin-rol) beheert de speeltijden per
leeftijdscategorie. De planner rekent uitsluitend met het getal in de kolom **Totaal (min)** op
deze pagina. Wat Sportlink zelf als wedstrijdduur doorgeeft, wordt genegeerd — u bepaalt het hier.

Het veld **Totaal (min)** — in het scherm met de toevoeging *incl. rust* — is de totale
veldblokkeertijd die de planner direct gebruikt. Rust wordt er dus **niet** nog eens apart bij
opgeteld: Totaal = speeltijd + rust + buffer. Voorbeeld senioren: 2×45 + 15 rust + 10 buffer = 115.

**Bewerken** opent het formulier direct onder de regel die u bewerkt (die regel is gemarkeerd);
**Nieuwe categorie** opent het formulier bovenaan de tabel. Met **Opslaan** wordt de regel
bijgewerkt, **Annuleer** sluit het formulier zonder wijziging. Op een telefoon of in een smal
venster worden de regels kaarten met de kolomnaam ervoor; het formulier past dan binnen het scherm.

Zolang een opslag loopt — tot de lijst daarna opnieuw is opgehaald — staat er **Opslaan…** bij
die regel en zijn **Bewerken** en **Verwijderen** van die regel even niet beschikbaar; de regel
toont intussen al de opgeslagen waarden. U kunt wel een andere categorie openen: het resultaat van
de eerste opslag raakt dat tweede formulier niet. Mislukt een opslag terwijl het formulier al dicht
is, dan verschijnt de fout als melding boven de tabel, met de naam van de categorie erbij. Lukt het
opslaan wel maar het opnieuw ophalen van de lijst niet, dan ziet u een waarschuwing en blijft de
regel de zojuist opgeslagen waarden tonen. Slaat u meerdere regels vlak na elkaar op, dan houdt elke
regel de waarden die u opsloeg, ook als de lijst na de eerste opslag later binnenkomt dan die na de
tweede. Met **Sluiten** haalt u zo'n melding weg.

### Categorieregels
- Categorie `1-99` = Senioren mannen; `VR` = Senioren vrouwen → beide 115 minuten
- MO-categorieën hebben dezelfde WedstrijdTotaal als de equivalente JO-categorie
- Ontbrekende categorie → foutmelding met verwijzing naar deze pagina

### API-endpoints

| Endpoint | Beschrijving |
|---|---|
| `GET /api/beheer/speeltijden` | Alle speeltijden voor de club |
| `POST /api/beheer/speeltijden` | Nieuwe speeltijd toevoegen |
| `PUT /api/beheer/speeltijden/{leeftijd}` | Speeltijd bijwerken |
| `DELETE /api/beheer/speeltijden/{leeftijd}` | Speeltijd verwijderen |

---

## 12. Real-time Sportlink API voor veldbeschikbaarheid (`/instellingen`)

### Wat doet deze instelling?

Op de `/instellingen`-pagina staat de schakelaar **"Real-time Sportlink API raadplegen"** (standaard: aan).

| Stand | Gedrag |
|---|---|
| **Aan** | De planner haalt bij elke beschikbaarheidscheck live wedstrijdgegevens op bij de Sportlink `/programma`-API. Dit geeft de meest actuele veldocupatie, ook als de nachtelijke sync nog niet is gelopen. |
| **Uit** | Alleen de lokale database wordt geraadpleegd. Sneller en werkt zonder internet- of API-verbinding, maar kan achterliggen als de dagelijkse sync recent nog niet is uitgevoerd. |

### Automatische fallback

Bij een API-fout (time-out, netwerk, service onbeschikbaar) schakelt de planner automatisch terug naar de database. Beheerders hoeven hier niets voor te doen — de fallback is transparant.

### Wanneer uitschakelen?

- Testomgeving zonder geldige Sportlink API-credentials
- Lokale ontwikkelomgeving zonder internet
- Problematische API-respons tijdelijk omzeilen tijdens een incident

---

## 12a. Seizoen start in (`/instellingen`, #1715)

Bij **App instellingen** staat de keuzelijst **Seizoen start in** met de twaalf maanden; standaard staat
**juli** geselecteerd. De waarde geldt per club: elke club heeft zijn eigen seizoenen. Het seizoenseinde
is de dag vóór de start van het volgende seizoen (start in juli: einde op 30 juni).

- **Wat het beïnvloedt:** het synchronisatievenster (tot het einde van het seizoen), de seizoenstabel, de
  KNVB-kalenderbijlage in e-mails en **wanneer persoonsgegevens in oude wedstrijden worden leeggemaakt**
  (de dagelijkse bewaartermijn gebruikt het seizoenseinde van de club van de wedstrijd).
- **Wijzigen:** kies een andere maand en sla op. Er verschijnt eerst een waarschuwing in het scherm. Bij het
  opslaan worden de seizoenen van uw club opnieuw opgebouwd; andere clubs blijven ongemoeid. De wijziging
  staat in de auditlog.
- **Let op:** verschuift het seizoenseinde naar eerder (bijvoorbeeld van september naar juli), dan worden
  persoonsgegevens in wedstrijden van tot dan lopende seizoen eerder leeggemaakt. Dat is niet terug te
  draaien; Sportlink blijft wel de bron van de wedstrijd zelf.
- **Technisch:** de seizoenen staan per club in `public.clubseason` / `dbo.ClubSeason`; er wordt nergens meer
  een waarde over alle clubs heen afgeleid (geen `MIN()`/`MAX()`). Maand, auditregel en seizoenen worden samen
  opgeslagen: mislukt het opbouwen van de seizoenen, dan blijft ook de oude maand staan. Zie
  `ARCHITECTUUR-DATABASE-TIERS.md` §84 (#1715).

## 13. Test data modus (ALLSTARS) — `/testdata/wedstrijden`

De **Testmodus** maakt het mogelijk fictieve wedstrijden aan te maken die worden gebruikt voor lokale tests van Planning en Veld optimalisatie, zonder productiewedstrijden te raken.

### Activeren

Kies **AllStars FC** in de club-keuzelijst midden in de bovenbalk. De testmodus is dan actief:
- Alle opvragingen bij de server gebruiken voortaan de democlub in plaats van uw eigen club
- Boven in de zijbalk verschijnt een oranje blok **TESTMODUS — AllStars FC — geen productiedata**
- Onderaan de zijbalk verschijnt het kopje **TESTMODUS** met daaronder het menu-item **Testdata**
- De club-keuzelijst zelf kleurt oranje

### Deactiveren

Kies in diezelfde keuzelijst uw eigen club weer.

### Testdata — wedstrijden invoeren

De pagina `/testdata/wedstrijden` toont een invoergrid voor het aanmaken van fictieve wedstrijden:

| Kolom | Beschrijving |
|---|---|
| Datum | Datum van de wedstrijd (↓ fill-down beschikbaar) |
| Team (thuis) | Selecteer een echt clubteam uit de dropdown |
| Tegenstander | Vrij tekstveld voor de naam van de tegenstander |
| Starttijd | Aanvangstijd (↓ fill-down beschikbaar) |
| Veld | Veldnaam selecteren uit de dropdown |
| Velddeel | Deelveld-keuzelijst — verschijnt alleen als het team op een deel van een veld speelt. Welke delen u kunt kiezen volgt uit **Veldafmeting** bij WZ Instellingen → Speeltijden voor de leeftijdscategorie van het team: een half veld geeft A/B, een derde veld A/B/C en een kwart veld A1/A2/B1/B2. Staat er een heel veld (1,00), dan blijft deze kolom leeg. |
| Soort | Competitie / Oefenwedstrijd / Toernooi / Vriendschappelijk |

**Globale invoerbalk** (boven de tabel): stel **Datum**, **Soort**, **Tegenstander**, **Starttijd**
en **Veld** in vóór het toevoegen van rijen — deze vijf waarden worden als startwaarde voor nieuwe
rijen gebruikt en besparen het meeste typewerk.

**Knoppen naast de invoerbalk:**
- **Alle teams** — voegt één rij per huidig clubteam toe en slaat alles op
- **Lege rij** (met plus-pictogram) — voegt één lege rij toe
- **↓** in een kolomkop — kopieert de eerste ingevulde waarde naar alle lege cellen in die kolom

**Verplaats datum** (een eigen blok onder de invoerbalk): vul bij **Van** de datum in waarop nu
testwedstrijden staan en bij **Naar** de datum waar ze naartoe moeten, en klik op **Verplaats**.
Alle testwedstrijden van die ene dag schuiven in één keer mee. Handig om een eerder opgezette
speeldag opnieuw te gebruiken zonder alles over te typen. De knop werkt pas als beide datums zijn
ingevuld en verschillend zijn. Naast de knop verschijnt hoeveel wedstrijden verplaatst zijn, of
waarom het niet lukte.

**Filter van / tot** (een blok daaronder): beperkt de lijst tot een datumbereik. Ditzelfde bereik
bepaalt wat de verwijderknop weggooit.
- **Wis filter** — maakt het datumbereik weer leeg
- **Verwijder gefilterd** — verwijdert de testwedstrijden in het ingestelde datumbereik. Deze knop
  werkt pas nadat u bij **Filter van / tot** een bereik heeft opgegeven; zonder bereik staat er
  *Verwijder (stel filter in)* en is de knop grijs. Wilt u alles weggooien, kies dan een bereik dat
  alle wedstrijden omvat. Na een bevestigingsvraag kunt u nog annuleren; bij een foutmelding blijven
  de rijen staan.

**Automatisch opslaan:** elke celwijziging wordt direct opgeslagen. Een ✅ of ⚠️ achter de rij geeft
de opslagstatus aan.

> **Voor de technisch beheerder**
>
> - Alle testdata gebruikt `ClubCode = 'ALLSTARS'` — echte wedstrijden blijven onaangetast
> - `bk_matches` wordt synthetisch gegenereerd als `ALLSTARS-{guid}` (28 tekens)
> - Testdata staat in `his.matches` — hetzelfde schema als productiewedstrijden, klaar voor gebruik
>   door Planning en Veld optimalisatie
> - De keuze voor de democlub wordt in de browser bewaard (`localStorage`) en overleeft het sluiten
>   van de browser
>
> Voor de gewone beheerder volstaat: testwedstrijden staan apart van de echte wedstrijden en kunnen
> die nooit beïnvloeden. Uw keuze voor de democlub onthoudt de browser, ook na afsluiten.
> Zie verder [docs/TESTMODUS-ALLSTARS.md](TESTMODUS-ALLSTARS.md).

### API-endpoints

| Endpoint | Beschrijving |
|---|---|
| `GET /api/beheer/testdata/wedstrijden` | Alle test-wedstrijden ophalen |
| `GET /api/beheer/testdata/teams` | Echte clubteams ophalen voor keuzelijst |
| `POST /api/beheer/testdata/wedstrijden` | Test-wedstrijd aanmaken of bijwerken (upsert) |
| `POST /api/beheer/testdata/wedstrijden/verplaats-datum` | Alle test-wedstrijden van één datum naar een andere datum verplaatsen |
| `DELETE /api/beheer/testdata/wedstrijden/{bk}` | Één test-wedstrijd verwijderen |
| `DELETE /api/beheer/testdata/wedstrijden` | Test-wedstrijden verwijderen; met de optionele parameters `van`/`tot` alleen binnen dat datumbereik (dat is wat de knop **Verwijder gefilterd** doet), zonder parameters allemaal |

---

## 14. Voorkeurstijden & Teamregels (`/voorkeurstijden`)

De pagina `/voorkeurstijden` beheert twee soorten plannerregels per team.

### Team voorkeurstijden

Geef per team de gewenste aanvangstijden op voor een bepaalde dag van de week. De planner gebruikt deze tijden als richtpunt bij het inplannen.

| Veld | Uitleg |
|---|---|
| **Team** | Teamnaam, dezelfde waarden als in het wedstrijdprogramma |
| **Dag** | Dag van de week (1 = maandag … 7 = zondag) |
| **Tijd** | Gewenste aanvangstijd in HH:mm (bijv. `14:30`). Typ ook `1430` — de applicatie normaliseert dit automatisch |
| **Prioriteit** | Getal 1–10. **1 = hoogste prioriteit** (sterkste voorkeur), 10 = laagste. Gebruik 1 voor de primaire speeltijd van het team en hogere nummers voor alternatieven. Als een team meerdere tijden heeft, gebruikt de planner de laagste prioriteitswaarde als eerste keus |
| **Actief** | Aangevinkt = de regel telt mee. Uitgevinkt = tijdelijk uitschakelen zonder verwijderen |

### Teamregels

Fijnere regels per team: buffers vóór/na wedstrijden en een vaste veldvoorkeur. Teamregels worden in aflopende prioriteitsvolgorde toegepast — de regel met het hoogste getal wint bij een conflict.

| Regeltype | Waarde | Uitleg |
|---|---|---|
| **Buffer vóór** | Aantal minuten (0–240) | Reserveert extra tijd vóór de wedstrijd op het veld (bijv. 60 min = opslagveld vrijhouden voor warming-up) |
| **Buffer na** | Aantal minuten (0–240) | Reserveert extra tijd ná de wedstrijd op het veld (bijv. 30 min = uitlooptijd) |
| **Voorkeursveld** | Veldnummer + optionele aanvangstijd | Wijst een voorkeursveld toe aan het team, optioneel alleen op een bepaald tijdstip |

#### Prioriteit bij Teamregels

| Prioriteit | Effect |
|---|---|
| 0 | Laagste prioriteit — wordt als laatste toegepast |
| 1–98 | Normale volgorde: hoger = eerder toegepast door de planner |
| 99 | Hoogste prioriteit — overschrijft alle andere regels voor dit team |

**Tip:** Gebruik hogere prioriteiten voor regels die absoluut gelden (bijv. "eerste elftal altijd op veld 1") en lagere voor richtlijnen.

Als een lijst niet geladen kan worden, toont de pagina een foutmelding in plaats van de melding dat er nog geen regels zijn. Verwijderen vraagt eerst om bevestiging; bij een mislukte verwijdering blijft de bestaande lijst staan.

### API-endpoints

| Endpoint | Beschrijving |
|---|---|
| `GET /api/beheer/voorkeurstijden` | Alle voorkeurstijden voor de club |
| `POST /api/beheer/voorkeurstijden` | Nieuwe voorkeurstijd aanmaken |
| `PUT /api/beheer/voorkeurstijden/{id}` | Voorkeurstijd bijwerken |
| `DELETE /api/beheer/voorkeurstijden/{id}` | Voorkeurstijd verwijderen (soft-delete) |
| `GET /api/beheer/teamregels` | Alle teamregels voor de club |
| `POST /api/beheer/teamregels` | Nieuwe teamregel aanmaken |
| `PUT /api/beheer/teamregels/{id}` | Teamregel bijwerken |
| `DELETE /api/beheer/teamregels/{id}` | Teamregel verwijderen (soft-delete) |

---

## 12a. Volledig seizoen opnieuw opbouwen (`/instellingen`) (#1352)

Naast **Nu synchroniseren** (vorige week t/m einde seizoen) staat op de Instellingen-pagina de knop
**Volledig seizoen opnieuw opbouwen…**. Daarmee haalt u alle wedstrijden vanaf de start van een
gekozen seizoen opnieuw op bij Sportlink — handig na een onvolledige of foutieve eerdere sync.

1. Klik op **Volledig seizoen opnieuw opbouwen…**
2. Kies het seizoen (standaard het huidige seizoen) in de bevestigingsmelding; seizoenen in de toekomst
   staan niet in de lijst, en een seizoen zonder seizoensrij wordt met een melding geweigerd (#1461)
3. Bevestig met **Ja, opnieuw opbouwen** (of kies **Annuleren**)

Dit duurt langer en belast de Sportlink-koppeling zwaarder dan een gewone sync; gebruik het dus
alleen wanneer nodig. De voortgang ziet u op dezelfde plek als bij een gewone sync.

## 15. Velden, veldbeschikbaarheid en trainingsschema (`/instellingen/velden`)

De pagina `/instellingen/velden` beheert alles rond de velden van de club: hoeveel er zijn, welk
type, wanneer het sportpark open is en wanneer een veld door training bezet is. Er is bewust geen
vaste aanname over aantal velden of kunstgras-versus-gras — elke club richt dit naar eigen situatie
in (#679).

### Velden

Kan een lijst met velden, beschikbaarheid of trainingen niet worden geladen, dan ziet u een foutmelding in plaats van een lege-lijstmelding. Verwijderen vraagt eerst om bevestiging.

| Veld | Uitleg |
|---|---|
| **Veldnummer** | Uniek nummer, deployment-breed (niet alleen binnen de club) — eenmaal gekozen bij aanmaken, niet meer wijzigbaar |
| **Naam** | Weergavenaam, bijv. "veld 1" |
| **Type** | Vrije tekst, bijv. `kunstgras` of `natuurgras` — geen vaste lijst. Bepaalt welke velden de planner ontlast bij de grasveld-ontlasten optimalisatie |
| **Kunstlicht** | Bepaalt of de zonsondergang-beperking geldt voor dit veld |
| **Actief** | Uitvinken deactiveert het veld zonder het te verwijderen (geen harde delete — andere tabellen verwijzen ernaar) |

**Velden zonder kunstlicht en de zonsondergang (#1409).** Een veld zonder kunstlicht blijft voor de
planner bruikbaar tot **15 minuten na zonsondergang**. Een wedstrijd die net na zonsondergang
eindigt wordt dus niet meer afgewezen. Eindigt een wedstrijd minder dan 20 minuten vóór
zonsondergang of erna, dan geeft de planner wel een waarschuwing, in de vorm "Geen kunstlicht op
[veld]. Wedstrijd eindigt om [tijd], zonsondergang [tijd] ([N] min marge)." Valt het einde ná
zonsondergang, dan staat er in plaats van een negatieve marge "[N] min ná zonsondergang, binnen de
toegestane uitloop van 15 min".

### Periodes

Een periode is een herbruikbaar regime met een vaste geldigheidsrange, bijvoorbeeld "Zomerstop"
(bijv. 1 juli t/m 15 augustus) of "Competitie". Een veldbeschikbaarheid-venster kan aan een periode
gekoppeld worden — het geldt dan uitsluitend terwijl die periode loopt, in plaats van het hele jaar.
Zo hoeft u niet langer twee keer per jaar handmatig vensters toe te voegen en weer te verwijderen
om de zomerstop te overbruggen (#581).

| Veld | Uitleg |
|---|---|
| **Naam** | Vrije tekst, bijv. "Zomerstop" |
| **Van / Tot** | Geldigheidsrange (kalenderdatums, beide inclusief) |
| **Actief** | Uitvinken schakelt de periode tijdelijk uit zonder hem te verwijderen |

Er mag nooit meer dan één actieve periode van dezelfde club tegelijk lopen — een overlappende
periode wordt bij het opslaan geweigerd. Verwijder eerst de gekoppelde veldbeschikbaarheid-vensters
(of koppel ze los) voordat u een periode verwijdert.

### Veldbeschikbaarheid

Het wekelijkse openingsvenster van het sportpark per veld per dag, optioneel gekoppeld aan een
periode. Een combinatie veld + dag + periode komt één keer voor; pas een bestaand venster aan in
plaats van een tweede toe te voegen.

| Veld | Uitleg |
|---|---|
| **Veld / Dag** | Alleen instelbaar bij aanmaken — verwijder en maak opnieuw aan om veld of dag te wijzigen |
| **Van / Tot** | Openingsvenster, bijv. 18:00–22:00 |
| **Beperkt tot zonsondergang** | Venster sluit eerder als de zon eerder ondergaat dan de ingestelde eindtijd (alleen relevant zonder kunstlicht) |
| **Periode** | "Standaard" (leeg) laat het venster het hele jaar gelden, behalve wanneer een andere periode actief is. Een gekozen periode laat het venster uitsluitend tijdens die periode gelden |

**Voorbeeld:** een kunstgrasveld is doordeweeks normaal gesproken gesloten (geen venster), maar is
tijdens de zomerstop juist wel beschikbaar omdat er geen trainingen zijn. Maak een periode
"Zomerstop" aan en voeg voor dat veld een venster toe dat aan die periode gekoppeld is — buiten de
zomerstop verandert er niets aan het reguliere schema.

### Trainingsschema

Terugkerende trainingsbezetting per veld per weekdag — telt automatisch mee als bezetting bij het
plannen van wedstrijden en in e-mailreacties, zonder aparte instelling elders. Dit is expliciet
**per dag** vrij in te richten: een club met weinig training op maandag en een volle donderdagavond
zet dat gewoon zo neer, in plaats van één vast wekelijks patroon te moeten forceren.

| Veld | Uitleg |
|---|---|
| **Veld / Dag** | Welk veld en welke weekdag het trainingsblok bezet |
| **Van / Tot** | Tijdvenster dat door training bezet is — mag korter zijn dan het hele openingsvenster |
| **Omschrijving** | Optioneel, bijv. "JO15-2 training" — zichtbaar in het overzicht, niet in e-mailreacties |
| **Actief** | Uitvinken schakelt het blok tijdelijk uit zonder het te verwijderen (bijv. tijdens een schoolvakantie) |

Een club die geen trainingsblokken toevoegt, merkt geen enkel verschil — de tabel is dan leeg en
telt nergens in mee.

### API-endpoints

| Endpoint | Beschrijving |
|---|---|
| `GET /api/beheer/velden` | Alle velden voor de club |
| `POST /api/beheer/velden` | Nieuw veld aanmaken |
| `PUT /api/beheer/velden/{veldNummer}` | Veld bijwerken |
| `GET /api/beheer/veldbeschikbaarheid` | Alle beschikbaarheidsvensters voor de club |
| `POST /api/beheer/veldbeschikbaarheid` | Nieuw venster aanmaken |
| `PUT /api/beheer/veldbeschikbaarheid/{id}` | Venster bijwerken |
| `DELETE /api/beheer/veldbeschikbaarheid/{id}` | Venster verwijderen |
| `GET /api/beheer/veldtraining` | Alle trainingsblokken voor de club |
| `POST /api/beheer/veldtraining` | Nieuw trainingsblok aanmaken |
| `PUT /api/beheer/veldtraining/{id}` | Trainingsblok bijwerken |
| `DELETE /api/beheer/veldtraining/{id}` | Trainingsblok verwijderen |
| `GET /api/beheer/veldperiodes` | Alle periodes voor de club |
| `POST /api/beheer/veldperiodes` | Nieuwe periode aanmaken |
| `PUT /api/beheer/veldperiodes/{id}` | Periode bijwerken |
| `DELETE /api/beheer/veldperiodes/{id}` | Periode verwijderen |

---

## 16. Teamaliassen (`/teamaliassen`)

Teamnamen komen niet altijd exact zo binnen als ze in Sportlink staan. Een e-mail van een
tegenstander noemt bijvoorbeeld `13-1` of `J013 1`, terwijl het team officieel `JO13-1` heet.
Zulke afwijkende schrijfwijzen worden automatisch vastgelegd als **alias** bij het team waar het
systeem denkt dat ze bij horen — met status **te beoordelen**.

Een alias wordt **nooit automatisch vertrouwd**. Pas nadat u hem op deze pagina goedkeurt, geldt
de schrijfwijze bij teamherkenning als volwaardige match. Zo kan een verkeerde gok van de AI zich
niet vastzetten en steeds opnieuw naar hetzelfde verkeerde team wijzen.

For a Sportlink-sync alias, **Blijvend afwijzen** preserves rejection after future synchronizations. Other alias origins use **Verwijderen** and are physically removed. Rejection disables that alias association; the canonical team name can still identify the team independently.

### Wat u op de pagina ziet

| Kolom | Uitleg |
|---|---|
| **Aangetroffen schrijfwijze** | De tekst exact zoals die in de e-mail of de Sportlink-data stond |
| **Hoort bij team** | De officiële teamnaam waaraan de alias is gekoppeld, met leeftijdscategorie |
| **Bron** | *Sportlink-sync* (uit de data), *AI-keuze* (door de AI toegewezen) of *Correctie coördinator* |
| **Status** | Te beoordelen, Goedgekeurd of Afgewezen |
| **Keer gebruikt** | Hoe vaak deze schrijfwijze al is aangetroffen — een hoog getal betekent dat goedkeuren of afwijzen echt effect heeft |
| **Aangemaakt** | Moment waarop de alias voor het eerst werd gezien (in uw eigen tijdzone) |
| **Door** | Wie de alias aanmaakte (de naam van de beheerder) en wanneer, met eventueel een korte reden. *systeem* betekent: automatisch aangemaakt door de sync of de AI |
| **Beoordeeld** | Wie de alias het laatst goedkeurde of afwees, en wanneer |

De kolommen **Keer gebruikt** en **Aangemaakt** zijn sorteerbaar (#1549): klik op de kolomkop om
oplopend te sorteren, klik nogmaals voor aflopend (en weer voor oplopend). Een pijltje (▲ oplopend,
▼ aflopend) toont welke kolom actief is; een klik op de andere kolom begint opnieuw oplopend.
Sorteren gebeurt direct op de getoonde lijst, zonder de pagina te herladen, en geldt voor de
aliassen van het gekozen filter. Aliassen zonder aanmaakmoment komen bij sorteren op *Aangemaakt* altijd
onderaan.

Bovenaan staan drie tellers (te beoordelen / goedgekeurd / afgewezen) en filterknoppen. De pagina
opent standaard op **Alleen te beoordelen**; met **Alles** ziet u ook de al beoordeelde aliassen.

### Wat u kunt doen

| Actie | Effect |
|---|---|
| **Goedkeuren** | De schrijfwijze wordt vanaf nu vertrouwd en wijst voortaan direct naar dit team |
| **Afwijzen** | De schrijfwijze wordt genegeerd; het systeem blijft per geval bepalen bij welk team hij hoort |
| **Verwijderen** | Verwijdert de alias volledig (met bevestigingsvraag). Duikt de schrijfwijze later weer op, dan verschijnt hij opnieuw als *te beoordelen* |

**Twijfelt u?** Wijs de alias af of laat hem staan. Alleen goedkeuren wat u zeker weet is
veiliger dan een fout vastleggen — een goedgekeurde alias stuurt namelijk toekomstige
e-mailverwerking naar dat team.

### Zelf een alias toevoegen (#1568)

Weet u welk team een schrijfwijze bedoelt, dan hoeft u niet te wachten tot het systeem hem tegenkomt:
klik op **Alias toevoegen**, vul de teamtekst in (bijvoorbeeld `j10-04`), kies het team en klik op
**Koppel**. De alias is **direct goedgekeurd** — u bent zelf de beoordelaar — en het systeem legt vast
wie hem aanmaakte en wanneer.

- Hoort die schrijfwijze al bij een **ander** team, dan weigert het systeem dat met een melding en toont
  het bij welk team hij nu hoort. Pas als u op **Herkoppel naar dit team** klikt, wordt hij verplaatst. Zo
  overschrijft u nooit per ongeluk een bestaande koppeling. De melding noemt hoeveel alias-rijen het
  herkoppelen raakt; aliassen die uit de Sportlink-synchronisatie komen blijven altijd ongemoeid.
- **Past de tekst bij meerdere teams?** Een tekst zonder geslacht-letter, zoals `13-1`, kan zowel JO13-1 als
  MO13-1 zijn. Het systeem weigert dan eerst met de waarschuwing **Let op, deze schrijfwijze is dubbelzinnig**
  en noemt de teams. Klikt u toch op *Ja, alle mails met deze schrijfwijze naar dit team*, dan gaan **álle**
  mails met precies deze schrijfwijze voortaan naar het gekozen team — ook die voor het andere team. Doe dit
  alleen als u zeker weet dat de schrijfwijze in uw club altijd hetzelfde team bedoelt.
- Hoort hij al bij **hetzelfde** team, dan verandert er niets (stond hij nog op *te beoordelen*, dan wordt hij
  goedgekeurd).

### Onbekende teamteksten

Boven de aliassen staat de kaart **Onbekende teamteksten**. Daar verzamelt het systeem teamteksten uit
binnengekomen e-mail die het niet aan een team kon koppelen (of waarbij meerdere teams in aanmerking kwamen):
de tekst, hoe vaak hij is gezien en wanneer voor het laatst. Per regel kunt u:

| Actie | Effect |
|---|---|
| **Koppel aan team** | Kies het team; er ontstaat direct een goedgekeurde alias en de regel gaat op *afgehandeld* |
| **Negeren** | Het is geen eigen team (bijvoorbeeld een tegenstander); de regel gaat op *genegeerd* en blijft daar staan |
| **Heropenen** | Zet een genegeerde regel terug op *open* |

Maakt u elders (bijvoorbeeld met **Alias toevoegen**) een alias voor dezelfde tekst, dan wordt de open regel
automatisch afgehandeld. Komt een afgehandelde tekst later toch weer onherkend binnen, dan gaat de regel
opnieuw open. Regels die 90 dagen niet meer zijn gezien verdwijnen vanzelf. De getoonde tekst is afgekapt en
ontdaan van e-mailadressen en nummers. Alleen teksten die eruitzien als een teamnaam (kort, met een cijfer, zoals
`j10-04` of `JO 13/2`) komen in de wachtrij; een hele zin of een naam uit de mail wordt niet bewaard.

Dit is ook de plek waar u een niet-herkend team uit de **e-maillog** koppelt: de bewaarde trace toont de
ruwe tekst uit de mail bewust niet, maar verwijst met de knop *Open wachtrij onbekende teamteksten* naar deze
kaart. In de **e-mailtester** staat de tekst wel in de trace (u typte die zelf) en koppelt u direct met *Koppel '…' aan team…*.

### Teamlijst opnieuw opbouwen

Bovenaan dezelfde pagina staat de knop **"Teamlijst opnieuw opbouwen"**.

Aliassen hangen aan de teamlijst, en die lijst wordt normaal bijgewerkt aan het eind van elke
nachtelijke synchronisatie. Staat de synchronisatie uit, of heeft die sinds een update nog niet
gelopen, dan kan de lijst leeg of verouderd zijn. U merkt dat aan:

- teamkeuzelijsten (bijvoorbeeld bij Voorkeurstijden) die leeg blijven;
- de melding dat er **niet** gecontroleerd kon worden of een team die dag al speelt;
- teams die niet herkend worden in binnenkomende e-mail.

De knop bouwt de lijst direct opnieuw op uit de al opgehaalde Sportlink-teams. U krijgt terug
hoeveel teams er nu actief zijn (en hoeveel het er daarvoor waren), zodat zichtbaar is of er
werkelijk iets veranderd is.

| Situatie | Wat u ziet |
|---|---|
| Lijst opnieuw opgebouwd | Aantal actieve teams vóór en na, plus het aantal goedgekeurde schrijfwijzen |
| Teams hersteld na een wijziging in de naamherkenning | Een extra regel met het aantal herstelde teams |
| Er is nog nooit gesynchroniseerd | Een waarschuwing dat er niets is om uit af te leiden — draai eerst een synchronisatie |

**Herhalen mag.** De knop is idempotent: twee keer indrukken verandert niets extra. Goedgekeurde
en afgewezen aliassen blijven staan; alleen de schrijfwijzen die uit de Sportlink-data zelf komen
worden bijgewerkt.

### API-endpoints

| Endpoint | Beschrijving |
|---|---|
| `GET /api/beheer/teamaliassen?status=pending` | Aliassen ophalen, optioneel gefilterd op status |
| `POST /api/beheer/teamaliassen` | Alias toevoegen (de knop *Alias toevoegen* en *Koppel aan team*) |
| `PUT /api/beheer/teamaliassen/{id}/valideer` | Alias goedkeuren (`validated`) of afwijzen (`rejected`) |
| `DELETE /api/beheer/teamaliassen/{id}` | Persistently reject Sync aliases; physically delete other origins |
| `GET /api/beheer/onbekende-teamteksten` | De wachtrij met onbekende teamteksten |
| `PUT /api/beheer/onbekende-teamteksten/{id}/status` | Een wachtrijregel afhandelen, negeren of heropenen |
| `GET /api/beheer/teams/keuzelijst` | De teams voor de keuzelijst bij het koppelen |
| `POST /api/beheer/teams/herstel` | Teamlijst opnieuw opbouwen (de knop hierboven) |

---

## 16a. AI-leermomenten (`/leermomenten`)

Het systeem leest binnenkomende e-mail en bepaalt zelf om wat voor soort verzoek het gaat. Heeft
het dat een keer verkeerd ingeschat en is die inschatting daarna gecorrigeerd, dan legt het systeem
dat vast als **leermoment**. Op deze pagina — in de zijbalk **Leermomenten**, met bovenaan de kop
*AI-leermomenten* — beoordeelt u die gevallen.

### Wat u ziet

Bovenaan staan drie tellers: **Te beoordelen**, **Gevalideerd (actief als voorbeeld)** en
**Afgewezen**. Staat er iets bij *Te beoordelen*, dan kleurt die teller oranje — dan wacht er werk
op u.

Daaronder staan vier filterknoppen — **Te beoordelen**, **Gevalideerd**, **Afgewezen** en **Alle** —
en een tabel met per leermoment: de **Datum**, het **Origineel type** (wat het systeem er eerst van
maakte), het **Afgeleid type** (wat het na de correctie had moeten zijn), de **Originele
samenvatting**, de **Correctie samenvatting** en de **Status**.

### Wat u kunt doen

| Actie | Effect |
|---|---|
| **Valideer** | Het systeem neemt dit geval voortaan mee als voorbeeld bij het beoordelen van nieuwe e-mail |
| **Afwijzen** | Het geval wordt niet als voorbeeld gebruikt |

De twee knoppen verschijnen alleen bij leermomenten die nog niet beoordeeld zijn.

### Zelf een leermoment toevoegen (#1568)

U hoeft niet te wachten op een reply van een afzender: ziet u in de e-mailtester of de trace dat het systeem
een bericht verkeerd heeft ingeschat, dan legt u zelf een leermoment vast. Klik op **Leermoment toevoegen**
(of in de trace op **Verzoektype corrigeren…**), kies het **juiste verzoektype** en schrijf een **korte
samenvatting** van het bericht.

- Schrijf de samenvatting zelf, **zonder namen, e-mailadressen of telefoonnummers**: het is een voorbeeld,
  geen kopie van de mail. Het systeem maskeert adressen en nummers nog eens extra en kapt af op 500 tekens.
- Zo'n leermoment is **direct gevalideerd** en wordt meegegeven aan de AI bij nieuwe e-mail. Voorbeelden van
  een beheerder gaan voor op die uit replies.
- In de kolom **Herkomst** staat *Beheerder* (met uw naam en het moment) of *Reply*.
- Leermomenten van een beheerder worden **nooit automatisch opgeruimd**; leermomenten uit replies wel
  (na 30 dagen verwijderd). Wilt u een leermoment van een beheerder kwijt,
  klik dan bij die regel op **Verwijderen** en bevestig: het is dan definitief weg en de AI gebruikt het niet
  meer. Een leermoment uit een reply heeft die knop niet (dat valt onder de gewone opruiming).

**Twijfelt u?** Net als bij Teamaliassen geldt: keur alleen goed wat u zeker weet. Een gevalideerd
leermoment stuurt namelijk hoe toekomstige e-mail wordt afgehandeld.

### API-endpoints

| Endpoint | Beschrijving |
|---|---|
| `GET /api/beheer/leermomenten` | Leermomenten ophalen, eventueel gefilterd op status |
| `GET /api/beheer/leermomenten/stats` | De tellers boven aan de pagina |
| `POST /api/beheer/leermomenten` | Een leermoment als beheerder toevoegen |
| `PUT /api/beheer/leermomenten/{id}/valideer` | Eén leermoment valideren of afwijzen |
| `DELETE /api/beheer/leermomenten/{id}` | Een leermoment van een beheerder verwijderen |

---

## 16b. Teamrooster, Teamkenmerken en clubspeeldag (#2032)

### Teamrooster (`/teamrooster`)

Elke ingelogde gebruiker ziet de pagina *Teamrooster* in het hoofdmenu (volgens *Rechten per rol*, §19a:
`menu.teamrooster`). Het is een **vooranalyse**: de beschikbaarheidscheck blijft daarna nodig.

1. Kies een team (zoek op naam) en eventueel een wedstrijd. Zonder wedstrijd ziet u alle speeldagen; met een
   wedstrijd toont de pagina welke dagen voorstelbaar zijn voor die verplaatsing of inhaalwedstrijd.
2. De kop toont categorie (A, B of *B (standaard)*), spoor, fase, situatie, wie beslist, de status van de
   KNVB-kalender en wanneer de gegevens voor het laatst zijn bijgewerkt, plus eventuele meldingen en de snipperdag.
3. Per speeldag staat de status: **bezet** (het team heeft die dag al een competitie- of bekerwedstrijd; een
   oefenwedstrijd telt als vrij), **vrij**, of **programma onbekend** (het programma is nog niet gepubliceerd of de
   gegevens zijn ouder dan 48 uur). Bij een gekozen wedstrijd komen daar het veld, het KNVB-oordeel en welk akkoord
   nodig is bij. De filters *Voorstelbaar voor deze wedstrijd* en *Alleen vrij* verkleinen de lijst.
4. Zolang de KNVB-kalender van het spoor de status *concept* heeft (zo is de overgenomen kalender 2026/2027
   geleverd), is elk KNVB-oordeel *onbekend* en is dus geen dag voorstelbaar; het veldoordeel en de bezetting
   werken wel.

Het vakje *Snipperdag gebruikt dit seizoen* in de kop mag alleen een beheerder of wedstrijdzaken wijzigen.

### Teamkenmerken (`/instellingen/teamkenmerken`)

Kies het seizoen bij **WZ Instellingen → Teamkenmerken**. Per bondsteam ziet u de laatste gepubliceerde reguliere indeling, met fase of reeks, klasse, categorie en KNVB-kalender. Open de historie om een vorige fase of een gecorrigeerde versie te bekijken. **Te controleren** toont onder meer ontbrekend bewijs, conflicterende categorieën en een verschil tussen uw keuze en Sportlink.

U kiest per seizoen of categorie en kalender met Sportlink meeveranderen. Eerder handmatig ingevulde waarden blijven gelden. Bij **Sportlink indien bekend, anders clubstandaard** gebruikt het team de kalender van de geselecteerde fase zodra de regio is bevestigd. Tot die tijd gebruikt het team de ingestelde clubkalender en ziet u **Te controleren**. Met **Volg Sportlink** blijft een onbewezen regio leeg. Met **Volg clubstandaard** geldt altijd de kalender uit de clubinstellingen. Sla de gewijzigde rij op. Het vakje **Snipperdag gebruikt** geldt afzonderlijk per team en seizoen.

Open **Dekking van de teamindelingen** voor de aantallen per veld. U ziet hoeveel waarden bekend zijn, welke overeenkomen met een handmatige keuze en waar een verschil of ontbrekende bron zit.

Als eerder al waarden zijn ingevoerd, open dan **Bestaande waarden uit Sportlink laten volgen**. Controleer de teamnamen en de overeenkomende waarden, selecteer de gewenste velden en bevestig de selectie. Een afwijkende of later vastgezette keuze blijft buiten deze overname. Bij een inmiddels gewijzigde fase vraagt het scherm u de selectie opnieuw te bekijken.

Het teamrooster gebruikt de indeling die bij de gekozen wedstrijd hoort. Als een veld nog geen bewijs heeft, kunt u de historie raadplegen of voor dat seizoen zelf een waarde vastleggen. De nachtelijke synchronisatie controleert een nieuwe fase ook wanneer er nog geen eerste duel is gespeeld. Het organiserende district kan later beschikbaar komen.

### KNVB-speeldagenkalender (`/knvb-kalender`)

Kies **KNVB-kalenders vergelijken** in **Teamkenmerken** of **Teamrooster**. Beheerders en
medewerkers Wedstrijdzaken kunnen de kalender bekijken. De link neemt het getoonde seizoen mee.

1. Kies **Seizoen**, laat **Team** op **Alle teams** staan en kies een **Competitieschema**.
   West en Oost staan naast elkaar, met één rij per speeldatum. Voor **Senioren B · schema 12**
   staat op **19 december 2026** in West **Vrij** en in Oost **Inhaal / beker**. De markering
   **Verschil** geeft aan dat er een verschil in dagtype of fase is voor hetzelfde schema.
2. Kies bij **Competitieschema** voor **Gebruikte teamschema’s** om de combinaties van regio en
   schema van de club te zien. Teams met dezelfde combinatie delen een kolom. Kies bij **Team**
   één team om zijn kalender te zien. De regio volgt de keuze in **Teamkenmerken**. Bij senioren volgt schema 12 of 14 uit de poule van de actuele indeling.
   Bij pupillen volstaat de leeftijdscategorie.
   Voor eerdere of komende seizoenen kunt u de regio’s vergelijken via **Competitieschema**.
3. Kies **PDF West** of **PDF Oost** in de kolomkop. De app opent de meegeleverde KNVB-kalender
   voor die regio en dat seizoen. Bij **PDF Oost** in 2025/2026 opent de gezamenlijke kalender
   van Noord en Oost. De kolomkop toont ook de controlestatus.
   **Geen dagtype bekend** betekent dat de invulling van die datum onbekend is. **Vrij** is een
   expliciete aanduiding in de bronkalender. De bezetting van het team en het veld controleert u
   in het teamrooster.

### Clubspeeldag en doordeweekse data (`/instellingen`, App instellingen)

- **Speeldag**: zaterdag (standaard) of zondag; het rooster toont die weekdag als speeldag.
- **Doordeweekse data tonen op het teamrooster**: standaard uit. Aan: doordeweekse data staan op het rooster, met
  altijd het akkoord van de tegenstander nodig, en nooit in een automatisch e-mailvoorstel.

### Een KNVB-kalenderspoor als gecontroleerd markeren

Dat is **geen knop in de app**, maar een databasewijziging via een **nieuwe migratie** (Postgres, plus de
SQL Server-tegenhanger): de eigenaar controleert de overgenomen kalender per spoor met een steekproef tegen de PDF
in `docs/knvb-speeldagenkalenders/2026-2027/` en laat daarna een migratie de status van seizoen + regio + spoor op
`gecontroleerd` zetten. Een bestaande migratie wordt nooit gewijzigd. Zie `docs/knvb-speeldagenkalenders/README.md`.

---

## 17. KNVB-verzetten zonder datum (`/instellingen`)

### Wat doet deze instelling?

Op de `/instellingen`-pagina staat de sectie **"KNVB-verzetten zonder datum"** met een schakelaar
en een regio-dropdown (#561).

Vraagt een tegenstander per e-mail om de wedstrijd te verzetten zonder zelf een concrete nieuwe
datum voor te stellen, dan zegt het systeem **geen nieuwe datum toe** — dat hoort eerst met de
begeleiding van het eigen team afgestemd te worden. In plaats daarvan verstuurt de pipeline
automatisch een antwoord naar de tegenstander met:

- de begeleiding van het eigen team in **BCC**, zodat beide teams het onderling kunnen afstemmen;
- de beschikbare KNVB-speeldagenkalender van het team voor het wedstrijdseizoen als **bijlage**;
- een paar concrete zaterdagen in de tekst waarop het eigen team volgens het huidige programma nog
  geen wedstrijd heeft, als voorzet voor het overleg.

| Instelling | Gedrag |
|---|---|
| **KNVB-kalender bij verzet-verzoek van tegenstander** (schakelaar, standaard **aan**) | Schakel de kalenderbijlage en de bijbehorende BCC aan de begeleiding in of uit. Het teamrooster bepaalt welke datums kunnen worden voorgesteld. |
| **KNVB-regio** (dropdown, standaard **niet ingesteld**) | Deze kalender geldt bij **Volg clubstandaard** en als terugval bij **Sportlink indien bekend, anders clubstandaard**. Bij **Volg Sportlink** heeft de wedstrijd een bevestigde regio nodig voor de kalenderbijlage. |

### Wanneer instellen?

Vul de KNVB-regio in zodra bekend is in welk KNVB-district de club uitkomt (West, Noord, Oost,
Zuid, Landelijk of LandelijkJeugd voor landelijke jeugdteams). Speelt een team in een ander district,
kies dan in **Teamkenmerken** voor dat seizoen de eigen KNVB-kalender.

---

## 17a. Uitgesloten e-mailadressen (`/instellingen`)

Onderaan de Instellingen-pagina staat de lijst **Uitgesloten e-mailadressen**, met daaronder de
toelichting *"Adressen op deze lijst worden altijd overgeslagen door de email-verwerker."*
Berichten van een adres dat hier staat, worden door de automatische e-mailverwerking overgeslagen:
er gaat geen antwoord uit en er wordt niets ingepland. Gebruik dit voor nieuwsbrieven,
no-reply-adressen, het wedstrijdsecretariaat van uw eigen club en andere afzenders waarop het
systeem nooit moet reageren.

De tabel heeft de kolommen **E-mailadres**, **Omschrijving** en **Actief**.

- **Toevoegen:** klik rechtsboven de lijst op **Adres toevoegen**. Er verschijnt een kaartje
  *Nieuw adres toevoegen* met de velden **E-mailadres** en **Omschrijving (optioneel)** — vul die
  omschrijving in, zodat een volgende beheerder ziet waarom het adres er staat. Bevestig met
  **Toevoegen**.
- **Verwijderen:** klik op het prullenbak-knopje achter de regel.

### API-endpoints

| Endpoint | Beschrijving |
|---|---|
| `GET /api/beheer/uitgesloten-emails` | De volledige lijst ophalen |
| `POST /api/beheer/uitgesloten-emails` | Een adres toevoegen |
| `DELETE /api/beheer/uitgesloten-emails/{id}` | Een adres verwijderen |

---

## 18. Wijzigingsverzoeken (`/wijzigingsverzoeken`)

Toont wijzigingsverzoeken voor de datum, tijd of accommodatie van een wedstrijd uit Sportlink Club,
ingedeeld naar het voorbeeld van Sportlinks eigen scherm: per filter twee secties, **Inkomend**
(tegenstanders vragen u) en **Uitgaand** (u vraagt hen).

**Statusfilter** bovenaan (knoppenrij, met aantallen): **Openstaand** (standaard), Akkoord,
Afgewezen, Ingetrokken, Alle (en alleen als er verzoeken met een onbekende status zijn: Onbekend).
Bij een openstaand verzoek staat erbij op wie gewacht wordt (de bond, thuisclub of uitclub). Alleen
openstaande **inkomende** verzoeken kunt u hier goedkeuren of afwijzen.

**Kolommen:** statusicoon (oranje uitroepteken = openstaand, groen vinkje = akkoord, rood kruis
= afgewezen, grijs = ingetrokken), Wedstrijdnr., Thuis, Uit, Datum, Tijd, Accommodatie, Gevraagd
(alleen wat afwijkt van de huidige planning), Reden. Wedstrijdnummer en teamnamen komen uit de
eigen wedstrijdgegevens van de app; staat er een streepje, dan is die wedstrijd nog niet aan het
Sportlink-kenmerk gekoppeld (dat gebeurt automatisch door de dagelijkse voorbereidingstaak, of zodra
u de wedstrijd op Planning of Veld optimalisatie opent).

Per openstaand verzoek staan twee compacte knoppen:
- **✓ (groen)** — keurt de wijziging rechtstreeks goed in Sportlink Club.
- **✗ (rood)** — opent een toelichtingsveld; de toelichting is verplicht en gaat naar de
  tegenstander. Pas na **Afwijzen** in dat veld wordt het verzoek daadwerkelijk afgewezen.

Staat dry-run aan (§19), dan wordt de actie gesimuleerd en gelogd; het scherm meldt dat expliciet.

Deze pagina en "Wedstrijd aanmaken" (menu-item: **Wedstr. aanmaken**, zie §18a) staan alleen in het menu als de Sportlink Web Extension
aan staat (§19); staat hij uit, dan verdwijnen beide menu-items en tonen Planning en Veld
optimalisatie geen Sportlink-kolom. Deze pagina is onderdeel van de Sportlink Web Extension (zie §19) en vereist dus dat die feature
is ingeschakeld en gekoppeld voor de rol die deze acties uitvoert.

---

## 18a. Wedstrijd aanmaken (`/wedstrijd-aanmaken`)

> **Ook op Planning (#1468):** als de Sportlink Web Extension aan staat, heeft **Planning** rechts in
> de datumbalk een groene knop **Wedstr. toevoegen**. Die opent hetzelfde formulier als dit scherm,
> in een kaart onder de datumbalk (sluiten met het kruisje), met de op Planning gekozen datum al
> ingevuld. Na een echte aanmaak (of een verwijdering) wordt de veldbezetting op Planning direct
> opnieuw geladen, zodat de wedstrijd meteen in de tijdlijn staat. Alles hieronder geldt ook voor dat
> formulier; alleen de inleidende tekst ontbreekt daar.

> **Echt aanmaken (#1319):** de aanroep volgt de dry-run-instelling van uw club (zie §19). Bovenaan
> de pagina staat sinds #1427 in één zin hoe die nu staat: **"Dryrun is aan. Geen data wordt naar
> Sportlink geschreven."** of **"Dryrun is uit. Wijzigingen worden direct in Sportlink
> weggeschreven."** (de tweede in een gele balk). Kan de stand niet worden opgehaald, dan ontbreekt
> de balk.

Bedoeld voor snelle invoer: één scherm, in deze volgorde: **team** (keuzelijst met de actieve
clubteams uit de eigen database) en **tegenstander** (vrije tekst); **datum**, **aanvangstijd** en
**duur** (standaard 90 minuten); **veld** (keuzelijst met de actieve velden) en **velddeel**
(heel, half, kwart of achtste veld); **leeftijdscategorie** (keuzelijst met de lijst van Sportlink)
en een optionele **omschrijving**.

Kiest u een team, dan vult de pagina **duur**, **leeftijdscategorie** en **velddeel** voor met wat
bij dat team past (de wedstrijdduur en veldafmeting uit Beheer → Speeltijden, de categorie van het
team in Sportlink). U kunt alles daarna nog aanpassen. Is er niets bekend, dan blijft de duur staan,
het velddeel is "Heel veld" en de leeftijdscategorie "— Sportlink-standaard —". Het velddeel
"half", "kwart" en "achtste" is nog niet met een echte wedstrijd in Sportlink Club gecontroleerd:
controleer het resultaat in Sportlink bij het eerste gebruik.

De knop **Leegmaken** naast **Wedstrijd aanmaken** zet alle velden terug naar de beginstand (vandaag,
19:00, 90 minuten, heel veld, de rest leeg) en wist ook de melding en het resultaat; hij is
uitgeschakeld tijdens de bevestigstap en terwijl er een aanvraag loopt. Na een echte (niet
gesimuleerde) aanmaak staat onder de knoppen de link **Open wedstrijd in Sportlink Club**, die de
wedstrijd in een nieuw tabblad opent.

> **Aanmaken gaat alleen via de knop, en vraagt eerst om bevestiging (#1436).** Enter in een veld
> verstuurt níets meer: dat maakte eerder ongemerkt een echte wedstrijd in Sportlink aan. Na een
> klik op **Wedstrijd aanmaken** controleert de pagina de invoer (met Nederlandse meldingen per
> ontbrekend veld). Staat dry-run uit, of is de stand onbekend, dan verschijnt een samenvatting
> (datum, tijd, team, tegenstander, veld en velddeel) met **Bevestigen en aanmaken** en **Annuleren**; de velden
> zijn dan vergrendeld. Pas na **Bevestigen** gaat de aanvraag naar Sportlink, en zolang die loopt
> kan er geen tweede worden verstuurd. Met dry-run aan wordt direct gesimuleerd, zonder bevestiging.

De team-keuzelijst heeft onderaan een extra optie **"Vrije tekst invoeren…"** (#1396): kiest u
die, dan verschijnt een tekstveld waarin u een willekeurige teamnaam kunt typen — handig om te
testen zonder een bestaand clubteam te gebruiken. Een vrije teamnaam hoeft geen actief clubteam te
zijn (#1427): Sportlink heeft altijd een team van uw eigen club nodig, dus dan gebruikt de server
Sportlinks **standaardteam** en staat uw vrije tekst als naam van het thuisteam. Zo werkt het in
Sportlink Club zelf ook. U ziet dat als waarschuwing.

Wat u níet hoeft in te vullen, haalt de server op uit de lijsten van Sportlink Club zelf (#1427):

| In Sportlink | Waar het vandaan komt |
|---|---|
| Team | Het gekozen team, opgezocht in Sportlinks teamlijst: exact op naam, of op de naam zonder clubnaam ("AllStars 35+4" ↔ "35+4"). Geen of meerdere treffers → de aanmaak wordt geweigerd met een melding; er wordt nooit gegokt |
| Thuisteam / Uitteam | De teamnaam en de tegenstander, als tekst |
| Leeftijdscategorie | De keuze in de keuzelijst; vooringevuld met die van het gekozen team (bijv. `JO10` → "Onder 10 (M)", senioren → "Senioren (M)"). Niet te bepalen en niets gekozen → Sportlinks standaard + waarschuwing |
| Spelactiviteit | De instelling **Spelactiviteit voor nieuwe oefenwedstrijden** op de pagina Sportlink Web Extension (§19), bijv. "Veld - Zaterdag": is die ingevuld en gevonden in Sportlinks lijst, dan geldt altijd die. Leeg → die van het team in Sportlink. Ingevuld maar niet gevonden → die van het team, met een waarschuwing. Niet te bepalen → Sportlinks standaard + waarschuwing |
| Locatie | Het veld **Accommodatie** op de Instellingen-pagina, opgezocht in Sportlinks locatielijst; anders de accommodatie die Sportlink als standaard heeft |
| Veld | Het gekozen veld, op naam opgezocht bij die accommodatie, met het gekozen velddeel. Niet gevonden → geweigerd; geen veld gekozen → Sportlinks standaardveld + waarschuwing |
| Wedstrijdnummer | Een eigen nummer: de speeldatum als jaar-maand-dag (bijv. 261002) gevolgd door een volgnummer van twee cijfers per dag — 26100201, 26100202, … Maximaal 99 per dag. Het nummer verschijnt in het resultaat. Ook een gesimuleerde aanmaak (dry-run) gebruikt een nummer |
| Omschrijving | Leeg gelaten → `Oefenwedstrijd [team] - [tegenstander]` |

Na het aanmaken toont een blauw (gesimuleerd/geslaagd) of rood (afgewezen) blok de melding plus de
afgeleide gegevens en eventuele waarschuwingen. Wijst Sportlink de aanmaak af zonder eigen
toelichting, dan staat sinds #1427 de foutmelding van Sportlink zelf achter "afgewezen"
(`Sportlink <code>: <melding>`). Deze pagina is onderdeel van de Sportlink Web
Extension (§19) en vereist dat die is ingeschakeld en gekoppeld voor de rol Wedstrijdzaken.

> **Verwijderen (#1440, live sinds #1458).** Na een échte (niet gesimuleerde) aanmaak
> staat onder het resultaat de knop **Wedstrijd verwijderen uit Sportlink**. Een klik toont eerst een
> rood bevestigblok met de omschrijving, het PublicMatchId en de waarschuwing "Verwijderen is
> definitief; de tegenstander kan een melding krijgen.", met **Ja, verwijderen** en **Annuleren**;
> pas na **Ja, verwijderen** gaat de aanvraag naar de server. Staat dry-run aan (§19), dan wordt er
> niets verwijderd en meldt het scherm een simulatie; anders wordt de wedstrijd echt uit Sportlink
> Club verwijderd. Elke poging staat in de mutatie-audit; is die niet beschikbaar, dan weigert de
> server (503) en gebeurt er niets. Zoals in Sportlink zelf mag alleen een clubwedstrijd
> (oefenwedstrijd) weg; een competitie- of bekerwedstrijd weigert de server.

---

## 19. Sportlink Web Extension (`/sportlink-extension-settings`) — schrijfrechten naar Sportlink Club

**Automatische login (#1411, opt-in):** onderaan het blok "Sportlink-serviceaccounts per rol" staat
de sectie **"Automatisch inloggen — rol Wedstrijdzaken"**. Zonder deze sectie vervalt de
Sportlink-sessie na de maximale sessieduur; met automatische login meldt het systeem zich zelf weer
aan. U kunt het volgende doen:

- Klik op **Inloggegevens instellen** (is er al iets ingesteld: **Inloggegevens vervangen**). Er
  verschijnt een formulier "Inloggegevens instellen" met **Gebruikersnaam**, **Wachtwoord** en
  **Authenticator-instelsleutel**. De instelsleutel is de blijvende geheime sleutel uit de
  authenticatorconfiguratie, niet de zescijferige code van dit moment. Onder **Geavanceerde
  TOTP-instellingen** staan **Algoritme**, **Cijferlengte** en **Periode (seconden)**; vul die in
  zoals de echte authenticatorconfiguratie is.
- Klik op **Automatisch inloggen instellen** om op te slaan (of op **Annuleren**). Opslaan meldt
  nog niet direct aan; de gegevens worden bij de volgende automatische vernieuwing gebruikt. De
  ingevulde geheimen worden niet teruggelezen en niet in de browser bewaard.
- De sectie toont de status: **Gegevens ingesteld** of **Niet ingesteld**, **Automatisch inloggen
  actief** of **Automatisch inloggen uit**, de **Laatste login**, en — als een poging mislukte —
  **Volgende poging na** of de melding dat automatische login geblokkeerd is ("Controleer de
  gegevens en sla opnieuw op").
- **Inloggegevens en refresh-token verwijderen** zet automatische login weer uit. Een al
  uitgegeven Sportlink-sessie kan nog geldig blijven tot hij verloopt.

Voor de eerste inrichting (beveiligde hostsleutel, foutstatus, intrekking) zie
[installatie, foutstatus en intrekking](SPORTLINK-AUTOLOGIN.md). Opslaan alleen bewijst nog geen
geslaagde login.

> Deze feature is **gedeeltelijk gebouwd** (epic #986) — zie
> [docs/SPORTLINK-WEB-EXTENSION.md](SPORTLINK-WEB-EXTENSION.md) voor de actuele stand per
> deelfunctie vóór u hierop vertrouwt.

U opent dit scherm via **Admin → Sportlink Web Extension** in de zijbalk, of via de knop
**Openen →** op de doorverwijskaart onderaan de Instellingen-pagina. De instellingen staan sinds
#1122 dus niet meer op Instellingen zelf.

Bovenaan het scherm staat het blok **Aan/uit** met de schakelaar
**"Sportlink Web Extension inschakelen"** (standaard **uit**). Daaronder staat de tabel
**"Sportlink-serviceaccounts per rol"**: elke functionele rol (bijv. "Wedstrijdzaken") gebruikt een
eigen, smal-geschaald Sportlink-serviceaccount — nooit uw persoonlijke Sportlink-login — zodat
Sportlinks eigen audit-log de rolnaam toont in plaats van een persoonsnaam.

| Kolom | Betekenis |
|---|---|
| Rol | De functionele rol waarvoor dit account wordt gebruikt |
| Gekoppeld | **Ja** of **Nee**: of er een geldige, actieve toegangssleutel voor deze rol is opgeslagen |
| Laatst gekoppeld door / Laatst gekoppeld op | Wie de koppeling voor het laatst (opnieuw) heeft geregistreerd, en wanneer |
| Sportlink-account | Naam van het gekoppelde Sportlink-serviceaccount |

De oude handmatige tokenregistratie (een refresh-token zelf uploaden) is verwijderd. De knop
**Koppeling (opnieuw) registreren** in de laatste kolom legt alleen de weergavenaam
("Sportlink-accountnaam") en de gegevens "Laatst gekoppeld door/op" vast; de echte Sportlink-login
configureert of herstelt u via de sectie "Automatisch inloggen — rol Wedstrijdzaken" hierboven. De
enige ondersteunde procedure, inclusief eerste productieconfiguratie en herstel, staat in
[Automatische Sportlink-login](SPORTLINK-AUTOLOGIN.md). De functie vereist gebruikersnaam,
wachtwoord en authenticator-instelsleutel; een actuele zescijferige MFA-code wordt niet opgeslagen.

**Dry-run: alles simuleren, niets naar Sportlink schrijven** — naast de aan/uit-schakelaar staat een
tweede schakelaar die **standaard AAN** staat. Zolang deze aan staat, doorloopt elke kleedkamer-/
veldwijziging, elke officials-toewijzing, elke oefenwedstrijd, elk wijzigingsverzoek datum/tijd/
accommodatie en elk goed-/afgekeurd wijzigingsverzoek de volledige controle (rol-koppeling,
guardrails, audit-logging), maar de daadwerkelijke aanroep naar Sportlink Club wordt overgeslagen —
u ziet in de Admin GUI een informatieve melding ("Dry-run: niets gewijzigd in Sportlink Club — de
aanroep is gesimuleerd en gelogd") in plaats van een succes- of foutmelding. Zet dit pas uit nadat u
de rol-koppeling en de statussectie hieronder heeft gecontroleerd.

Sinds #1319 sturen het toewijzen van officials, het aanmaken van een oefenwedstrijd en het
wijzigingsverzoek datum/tijd/accommodatie hun actie écht door naar Sportlink zodra dry-run uit
staat; ze volgen dus dezelfde dry-run-schakelaar als de andere Sportlink-acties.

Is Sportlink traag, dan kan een aanroep uittimen (#1387). Elke Sportlink-aanroep heeft een eigen
time-out. Leesaanroepen (matchinfo ophalen) krijgen bij een tijdelijke storing één automatische
herhaling; wijzigingen (oefenwedstrijd, officials, veld, kleedkamers, wijzigingsverzoek) worden
bewust **nooit** automatisch herhaald, omdat Sportlink de eerste poging al verwerkt kan hebben
(#1417) — controleer bij zo'n fout eerst in Sportlink of de actie al is doorgevoerd. Duurt het
antwoord te lang, dan krijgt u een aparte melding over een te trage reactie in plaats van de
algemene melding dat Sportlink niet bereikbaar is.

**Status Sportlink Web Extension** — een sectie onder de rollen-tabel die in één oogopslag toont of
de extension/dry-run aan staan, of uitgaande verbindingen zijn toegestaan, de koppelingsstatus en
laatste tokenverversing per rol, de laatste mutatiefout, en de uitkomst van de dagelijkse
contract-check (een geautomatiseerde controle die vroegtijdig waarschuwt als Sportlink zijn eigen
website heeft gewijzigd). Dit alles komt uit onze eigen gegevens — er gaat geen aanroep naar
Sportlink uit, tenzij u zelf op **"Nu live controleren"** klikt.

Eenmaal gekoppeld verschijnt op **Planning** en **Veld optimalisatie** per wedstrijd een Sportlink-paneel met de actuele
Sportlink-status en (afhankelijk van wat Sportlink voor die wedstrijd toestaat) invoervelden om
kleedkamers, veld en officials (scheidsrechter/AR1/AR2) rechtstreeks terug te schrijven, plus een
"Open in Sportlink"-knop die de wedstrijd in een nieuw tabblad op clubweb.sportlink.com opent.

> **Zichtbaarheid versus wijzigen.** Elke ingelogde gebruiker kan Planning en dit Sportlink-paneel
> bekijken. De invoervelden om iets daadwerkelijk te wijzigen (kleedkamers, veld, officials, en het
> wijzigingsverzoek hieronder) verschijnen alleen voor een beheerder of een gebruiker met de rol
> **Wedstrijdzaken** — een gebruiker zonder die rol ziet in plaats daarvan een toelichting dat
> wijzigen die rol vereist.

Bij een thuiswedstrijd staat onderaan het paneel ook **"Wijzigingsverzoek datum/tijd/accommodatie"**
(alleen zichtbaar voor een beheerder of de rol Wedstrijdzaken):
een nieuwe datum (**Nieuwe datum**), starttijd (**Nieuwe starttijd**) en/of accommodatie
(**FacilityId**) invullen met een verplichte **Toelichting (verplicht)**, en op
**"Wijzigingsverzoek valideren"** klikken. Er verschijnt dan eerst een waarschuwing dat dit een
echte aanroep naar Sportlink Club is — Sportlink kan hierbij al direct een wijzigingsverzoek naar de
tegenstander versturen — met de knoppen **"Ja, verstuur de validatie-PUT naar Sportlink"** en
**Annuleren**. Het is alleen de validatiestap (stap 1): Sportlinks meldingen (indien aanwezig)
verschijnen letterlijk onder het formulier, samen met een diagnostiekblok en een veld om een
testnotitie bij de poging op te slaan (**Notitie opslaan**). Er is bewust **geen** tweede
bevestigstap gebouwd. Staat dry-run aan, dan wordt de aanroep gesimuleerd.

---

## 19a. Rechten per rol (`/sportlink-rol-instellingen`) — toegangsmatrix (#1390)

U opent dit scherm via **Admin → Rechten per rol** in de zijbalk. Het scherm heet
**"Rechten per rol"** en toont een matrix: elk menu-item van de Admin GUI is een rij, en elke
instelbare rol is een kolom. Een rol kan zo per onderdeel aan of uit gezet worden.

**De kolommen:** **Gebruiker (standaard)**, **Wedstrijdzaken**, **Sectiehoofd** en
**Ledenadministratie**. De rol **Admin** heeft bewust geen kolom: die rol heeft altijd alles aan.

**De rijen** volgen het menu: **Hoofdmenu** (Dashboard, Teambegeleiding, Planning, Wedstrijd aanmaken,
Wijzigingsverzoeken, Veld optimalisatie), **Sportlink-acties** (Kleedkamers toewijzen,
Scheidsrechters toewijzen, Veld wijzigen), **WZ Instellingen** (Speeltijden, Velden, Team
voorkeurstijden) en **Admin** (App instellingen, Sportlink Web Extension, Teambegeleiding
importeren, E-mailtemplates, Teamaliassen, Club-thema). De groep **DEBUG** en *Rechten per rol*
staan er bewust niet in: die zijn alleen voor beheerders. Een rij met persoonsgegevens —
**Teambegeleiding** en **Teambegeleiding importeren** — heeft een gele **AVG**-badge: geef die alleen
aan rollen die deze gegevens echt nodig hebben.

**Bedienen:** zet de schakelaar in een cel aan of uit. Elke wijziging wordt direct opgeslagen; u
ziet de melding "Instelling opgeslagen." en klikt niet apart op Opslaan. De matrix geldt voor de
club die bovenin is gekozen.

**Menu verbergen is geen beveiliging (#1647).** Een uitgezette rij verbergt het menu-item voor die rol
bij het eerstvolgende laden van de pagina; een aangezette rij geeft een rol nooit meer toegang dan de
server toestaat — de meeste schermen blijven server-side alleen voor beheerders. Zonder opgeslagen
keuze staan alleen de items van het **Hoofdmenu** aan; **WZ Instellingen** en **Admin** zijn dan alleen
voor beheerders. De drie Sportlink-acties werken wél echt per rol: een uitgeschakelde actie is in het
Sportlink-paneel niet beschikbaar ("... staat uit voor jouw rol bij deze club") en wordt ook door de
server geweigerd. De rollen Sectiehoofd en Ledenadministratie worden nog niet aan gebruikers
toegewezen (zie `ENTRA-AUTH-BEHEER.md`).

---

## 20. E-mail tester (`/email-tester`)

### E-mailverwerking per club

1. Open **Admin → App instellingen** en kies bovenin de club. Voor automatische verwerking kiest u
   de primaire club van deze installatie. De e-mailtester volgt de geselecteerde club.
2. Ga naar **E-mailantwoorden**. Zet **Inkomende e-mail automatisch verwerken** aan om verwerking
   te starten of uit om deze te stoppen.
3. Laat **Antwoorden eerst laten beoordelen** aan om voorgestelde antwoorden in het e-maillog te
   bewaren voor beoordeling. Vul **Review-ontvanger (optioneel)** in als de beoordelaar de
   voorstellen ook per e-mail moet ontvangen.
4. Klik op **Opslaan**. Als u de reviewmodus uitzet, vraagt de app om de wijziging te bevestigen
   met **Ja, reviewmodus uitschakelen**.

Bij een nog niet geïnitialiseerde clubrij blijft verwerking uit en review aan. De rij wordt
geïnitialiseerd zodra u een wijziging onder **E-mailantwoorden** opslaat of de
[eenmalige import](EMAIL-VERWERKING.md#eenmalige-overname-van-bestaande-privéwaarden-1977) voor
die club slaagt. De automatische verwerking gebruikt de mailbox die voor de installatie is ingericht.

### Classificatie proberen

Voert de AI-classificatie van een binnenkomend bericht uit als **dry-run** — er wordt niets
verzonden en niets in de e-maillog vastgelegd. Handig om te controleren hoe de AI een nieuw of
grensgeval van een bericht zou classificeren vóórdat het echt binnenkomt, of om een
classificatie-instelling te verifiëren na een wijziging in de e-mailtemplates.

De e-mailtester gebruikt de instellingen van de geselecteerde club. De automatische verwerking
gebruikt de primaire club en mailbox die voor deze omgeving zijn ingesteld.

Onder het voorbeeld-antwoord toont de tester de **beslissingstrace** (#1568): een genummerde lijst
met de stappen die de verwerking zette — wat de AI herkende, welk team is gevonden (en met welke
zekerheid), of de tegenstander is opgezocht, welke datum(s) zijn gebruikt en welk antwoordsjabloon is
gekozen. Stappen die onzeker of mislukt zijn, hebben een gele of rode markering. Daarboven staat de
zekerheid van de beslissingen, met de redenen als iets onzeker is. Boven het voorbeeld-antwoord staat het
**Eindoordeel** (#1583): een definitieve uitkomst waarin de *actuele* instelling van de zekerheidspoort
is meegewogen (zie hieronder). De tester verstuurt zelf nooit iets en slaat niets op; het eindoordeel zegt
wat er bij een échte mail met deze inhoud zou gebeuren:

| Eindoordeel | Betekenis |
|---|---|
| **Wordt automatisch verstuurd** | Alle beslissingen zijn zeker; het voorbeeld-antwoord is wat de afzender zou krijgen |
| **Gaat naar Review — er wordt géén antwoord verstuurd** | Het oordeel is onzeker en de zekerheidspoort staat aan; het voorbeeld-antwoord is een *concept dat alleen bij review zichtbaar is* |
| **Wordt automatisch verstuurd — maar het oordeel is onzeker** (rood) | Het oordeel is onzeker, maar de zekerheidspoort staat uit (Instellingen): het antwoord gaat dan toch naar de afzender |
| **Gaat naar Review** (door de reviewmodus) | **Antwoorden eerst laten beoordelen** staat aan voor de gekozen club. Ook een zeker antwoord wordt ter beoordeling bewaard en gaat niet naar de afzender |
| **Handmatige planning — er wordt geen automatisch antwoord verstuurd** | Het reply-beleid zwijgt bewust: de wedstrijd kan op de gevraagde datum worden ingepland en u plant en antwoordt zelf. De mail krijgt het label *Handmatige planning*, ook met de reviewmodus aan; de poort speelt geen rol (#1608) |

De trace
toont in de tester de teamschrijfwijze die de AI vond (u typte die mail zelf). De bewaarde trace
(e-maillog) bevat nooit de tekst van het bericht, de afzender, telefoonnummers of de ruwe teamtekst uit de mail —
alleen vaste codes, tellingen, datums, herkende teamnamen en een vormkenmerk van wat niet herkend werd.

**Een echt verwerkt bericht bekijken.** Het menu-item **E-maillog** (`/email-log`, alleen voor
beheerders) toont de berichten van de gekozen club; kies een status en een periode, of zoek binnen de lijst op
afzender, onderwerp of type. Dezelfde lijst staat ook op de Instellingen-pagina, kaart *Email verwerking*,
achter de knop **Toon berichten en traces** (berichten van de laatste 24 uur). De lijst toont ontvangstmoment,
afzender, onderwerp, type en status. Ook berichten die niet verwerkt zijn (buiten scope, automatische afzender,
uitgesloten adres) staan erin.

Met **Details** ziet u:

| Onderdeel | Inhoud |
|---|---|
| **Bericht** | Afzender, onderwerp, ontvangstmoment en de volledige tekst. **Open in Outlook** opent het bericht in de mailbox; dat lukt niet meer als het verplaatst of verwijderd is |
| **Verloop** | In gewone taal: ontvangen, begrepen als, team, planner, antwoord en eindresultaat. Geel is iets om na te kijken, rood is mislukt |
| **Technisch** (uitklappen) | AI-resultaat, plannerresultaat, antwoord, pogingen, foutmelding, versie en de beslissingstrace met de knoppen om het systeem iets te leren |
| **Opnieuw beoordelen** | Draait het bericht als proefrun door de huidige versie en zet de uitkomst en het antwoord van toen en nu naast elkaar. Er wordt niets verstuurd of bewaard. Datums tellen vanaf de ontvangst, de planning is die van nu. Kan niet bij uitgesloten of automatische afzenders |
| **Kopieer voor Claude** | Typ eventueel een opmerking (die wordt niet bewaard) en kopieer alles als tekst om aan een AI-assistent te plakken |

> **Let op:** de kopie bevat persoonsgegevens, ongemaskeerd. Plak haar niet in GitHub, een chatgroep of een
> andere openbare plek. Controleer vóór gebruik in een externe AI-dienst of uw club daarvoor een grondslag en
> een verwerkersovereenkomst heeft.

**Alles wordt na 30 dagen verwijderd**: bericht, trace en leermomenten uit replies. Een antwoord van een
afzender dat later dan 30 dagen binnenkomt, wordt als nieuw bericht behandeld. Ongelezen mail van ouder dan 29
dagen wordt niet verwerkt.

Na drie mislukte verwerkingspogingen krijgt een bericht de status **Fout** en het Outlook-label
*Geen AI antwoord* (labelen wordt geprobeerd, maar een tijdelijke Graph-fout kan dat verhinderen).
Er is geen antwoord naar de afzender gestuurd. Zoek de foutmelding op in het e-maillog en handel het
bericht handmatig af.

### Onzekere antwoorden en de zekerheidspoort (#1568)

Is het systeem niet zeker van een antwoord — het eigen team is niet herkend, meerdere teams komen in aanmerking,
er is via de tegenstander geen wedstrijd gevonden, of het antwoord zou de afzender om het team of de datum
vragen — dan gaat er **geen automatisch antwoord naar de afzender**. De mail krijgt in het e-maillog de status
**Review**, in Outlook het label *Geen AI antwoord* en staat als gelezen; het voorgestelde antwoord wordt 30 dagen
bewaard. Is voor de club een **Review-ontvanger (optioneel)** ingevuld, dan krijgt die het voorstel met bovenaan de
waarschuwing dat het niet naar de afzender is gegaan. Open bij het bericht **Details** → **Technisch**: de stap *Zekerheidspoort*
toont waarom het is tegengehouden. Handel de mail zelf af, of koppel een alias (zie hieronder) zodat dezelfde mail
voortaan wel automatisch wordt beantwoord.

**Zonder review-ontvanger is de mail alleen hier terug te vinden.** Een tegengehouden mail staat als gelezen in de
inbox. Bij een leeg reviewadres ziet u hem in het e-maillog, in de teller **Wacht op beoordeling
(Review)** op Instellingen (kaart *Email verwerking*; telt alle Review-berichten, ook van vóór de laatste 24 uur,
met een knop naar de berichten en hun trace) en aan het Outlook-label *Geen AI antwoord*. Loop die teller dus
regelmatig na, of stel een review-ontvanger in.

**"Handmatige planning" is iets anders dan "Geen AI antwoord" (#1608).** Vraagt een afzender of er een veld vrij
is en kán de wedstrijd op de gevraagde datum worden ingepland, dan stuurt het systeem bewust geen antwoord: u plant
de wedstrijd zelf in en reageert zelf. Zo'n mail krijgt in Outlook het label *Handmatige planning* en in het
e-maillog de status *Handmatige planning (geen antwoord)*. De AI heeft het verzoek dan wél goed begrepen; in de
e-mailtester ziet u bij die mail welk veld en welke tijd beschikbaar zijn. Dit geldt ook als de reviewmodus aan
staat: zo'n mail komt niet in de teller *Wacht op beoordeling*, want er is niets te beoordelen.

**Schakelaar:** Instellingen → *E-mailantwoorden* → *Onzekere antwoorden eerst laten beoordelen
(zekerheidspoort)*. Staat standaard **aan**. Zet u hem uit, dan gaan ook onzekere antwoorden weer automatisch
naar de afzender (het oude gedrag).

### Leren vanuit de trace (#1568)

Als beheerder ziet u in de trace — in de tester én bij een echt verwerkt bericht — knoppen bij de stappen
waar u iets kunt rechtzetten:

| Knop | Wanneer | Wat het doet |
|---|---|---|
| **Koppel '…' aan team…** | Bij een stap *Team herkend* of *Tegenstander herkend als eigen team?* die het team niet herkende (of meerdere teams vond) | U kiest het team; er ontstaat een goedgekeurde alias (zie hoofdstuk 16) |
| **Verzoektype corrigeren…** | Bij de stap *AI-classificatie* | U kiest het juiste type en redigeert de samenvatting (in de tester al ingevuld met een gesaneerde voorzet); er ontstaat een leermoment (zie hoofdstuk 16a) |

**Opnieuw beoordelen.** Na zo'n correctie klikt u in de tester op **Opnieuw beoordelen**. Dat draait
dezelfde invoer nogmaals — de AI wordt dus opnieuw aangeroepen, en de limiet van 10 per minuut geldt
— en toont een tabel **Vergelijking vóór ↔ na** met verzoektype, herkend team, zekerheid, antwoordsjabloon
en het aantal meegegeven leermomenten; wat veranderde is geel gemarkeerd. Zo ziet u meteen of uw
correctie werkt, zonder dat er iets verstuurd of opgeslagen wordt. De tester gebruikt daarbij dezelfde
leermomenten als de echte verwerking; de trace noemt in de stap *Geleerde voorbeelden* hoeveel het er waren.

---

## 20a. E-mailtemplates (`/email-templates`)

Hier past u de standaardteksten aan die het systeem automatisch verstuurt — bijvoorbeeld het
antwoord op een verzoek om een wedstrijd te verzetten. U opent het scherm via
**Admin → E-mailtemplates** in de zijbalk.

### Gedeelde e-mail voetnoot

Bovenaan staat het vak **Gedeelde e-mail voetnoot**. Wat u daar intypt komt automatisch onder
*elke* uitgaande e-mail te staan — typisch een afsluiting met de naam van de coördinator. Klik op
**Opslaan** om de voetnoot vast te leggen.

### De templatelijst

Daaronder staat een tabel met per template de kolommen **Template** (de sleutel die de code
gebruikt), **Naam** (het onderwerp), **Categorie** en **Status**. De status is **Standaard** —
de tekst die standaard in de applicatie zit — of **Aangepast**: dan heeft iemand hier een eigen
tekst vastgelegd.

| Knop | Effect |
|---|---|
| **Aanpassen** | Opent het bewerkformulier voor die template |
| **Verwijder aanpassing** | Gooit uw eigen tekst weg en zet de standaardtekst van de applicatie terug. Verschijnt alleen bij een template met status *Aangepast*, en raakt de andere templates niet |
| **+ Nieuwe template** | Legt een eigen tekst vast voor een template die nu nog op de standaard staat; u kiest eerst uit de lijst om welk type bericht het gaat |

### Welke teksten kunt u aanpassen?

Alle twaalf automatische antwoorden zijn aan te passen. Kies bij **+ Nieuwe template** het antwoord
waarvan u de tekst wilt vervangen; onder de keuze staat wanneer het systeem dat antwoord stuurt.

| Template | Wanneer het systeem dit antwoord stuurt |
|---|---|
| `beschikbaarheid_check` | Een beschikbaarheidsvraag waar we op antwoorden omdat het niet past (en geen van de bijzondere gevallen hieronder geldt) |
| `wedstrijd_al_ingepland` | De wedstrijd staat al in het programma |
| `team_onbekend` | We herkennen het team of de wedstrijd niet en vragen om welk team het gaat |
| `datum_onbekend` | In de mail staat geen bruikbare datum |
| `multi_datum` | De afzender vroeg om meer dan één datum en minstens één datum past niet |
| `herplan_verzoek` | Een herplanverzoek dat geen van de bijzondere gevallen hieronder is |
| `herplan_te_laat` | Het herplanverzoek komt te laat voor automatische verwerking |
| `verzet_zonder_datum` | De tegenstander wil verzetten zonder nieuwe datum; wij geven vrije zaterdagen als voorzet |
| `herplan_gewenste_datum` | Het herplanverzoek noemt een gewenste nieuwe datum |
| `team_contact_opvragen` | Iemand vraagt naar de contactpersoon van een team |
| `bevestiging` | Iemand bevestigt iets |
| `buiten_scope` | Vangnet voor een verzoek dat het systeem niet herkent; komt zelden voor |

Goed om te weten:
- Zolang u geen eigen tekst hebt vastgelegd, of de template op niet-actief staat, gebruikt het systeem de standaardtekst.
- Bij `beschikbaarheid_check`, `herplan_verzoek` en `multi_datum` bevat de standaardtekst een lijst met beschikbare tijden of alternatieven. In een eigen tekst staat die lijst er alleen als de template er een plaatshouder voor heeft (`{{overzicht}}` bij `multi_datum`); bij de andere twee valt de lijst weg.
- `wedstrijd_al_ingepland`, `herplan_te_laat`, `verzet_zonder_datum` en `herplan_gewenste_datum` gelden alleen als het systeem de wedstrijd vond. Anders blijft de standaardtekst staan die uitlegt dat er geen wedstrijd is gevonden.
- `team_onbekend` en `datum_onbekend` gaan standaard eerst ter controle naar een medewerker, ook met uw eigen tekst.

### Het bewerkformulier

Het formulier heeft de velden **Template key** (bij een bestaande template vast), **Onderwerp**,
**Body template** en het vinkje **Actief**. Bewaren doet u met **Opslaan**, weggooien met
**Annuleren**. Kiest u een nieuwe template, dan vult het formulier de standaardtekst alvast in, zodat u
die kunt aanpassen in plaats van van nul te beginnen. Laat u het onderwerp leeg, dan wordt het
*Re:* gevolgd door het onderwerp van de mail waarop u antwoordt.

In de tekst staan **plaatshouders** tussen dubbele accolades. Die vult het systeem bij verzending
in met de echte waarde. Voor elke template staat onder het tekstvak welke plaatshouders er zijn. Altijd beschikbaar zijn: `{{voornaam}}`, `{{aanhef}}`, `{{datum}}`, `{{team}}`,
`{{tegenstander}}`, `{{aanvangstijd}}`, `{{coordinator}}` (de naam van de coördinator uit de instellingen; leeg als die niet is ingesteld) en `{{dagdeel}}` (het gecontroleerde dagdeel met tijdvenster, bijvoorbeeld
"de ochtend (08:30 - 12:00)"; leeg als er geen dagdeel is gecontroleerd; staat de plaatshouder er niet in, dan voegt het systeem
zelf een zin toe die het gecontroleerde dagdeel noemt). Laat de accolades en de naam ertussen precies staan zoals
ze zijn — typt u er iets anders, dan komt er letterlijk `{{team}}` in de mail te staan. De voetnoot
uit het vak bovenaan wordt automatisch onder de body geplakt; die hoeft u hier dus niet te
herhalen.

### API-endpoints

| Endpoint | Beschrijving |
|---|---|
| `GET /api/beheer/templates` | Alle templates ophalen |
| `PUT /api/beheer/templates/{key}` | Eén template opslaan of bijwerken |
| `POST /api/beheer/templates/{key}/reset` | De eigen tekst weggooien en terug naar de standaardtekst |

---

## 21. Lichte of donkere weergave

Rechtsboven in de balk staat een knopje met een maantje (of een zonnetje, als u al donker kijkt).
Daarmee schakelt u de hele Admin GUI om tussen een lichte en een donkere weergave.

- **Uw keuze wordt onthouden** in de browser waarmee u werkt. Gebruikt u thuis een andere computer
  of een ander profiel, dan stelt u het daar apart in.
- **Heeft u nog niets gekozen**, dan volgt de site de voorkeur van uw besturingssysteem of browser.
  Staat uw laptop 's avonds automatisch op donker, dan is de Admin GUI dat ook.
- **Het omschakelen is direct.** Er wordt niets opnieuw opgehaald bij de server en u hoeft de pagina
  niet te herladen.

Wat níet meekleurt, en met opzet: de statuskleuren. Groen blijft "klaar", rood blijft "fout", en de
oranje markering die aangeeft dat u in de demo-/testclub werkt blijft oranje. Die kleuren dragen
betekenis — als ze per weergave zouden verschillen, zou u een waarschuwing kunnen missen.

Welke kleuren de club in beide weergaven gebruikt, stelt u in bij **Thema** — zie hoofdstuk 22.
Heeft uw club nog geen eigen donkere kleuren ingesteld, dan gebruikt de site een neutrale donkere
set: de site werkt dus meteen, ook zonder dat u iets instelt.

---

## 22. Kleuren van de club instellen (`/instellingen/thema`)

Op dit scherm stelt u de kleuren in die de Admin GUI gebruikt. Sinds de lichte/donkere weergave
(hoofdstuk 21) stelt u **twee** sets in: één voor licht en één voor donker.

Het tabblad **Kleuren instellen** groepeert de kleuren in vier blokken: **Merk & interface**
(primaire/secundaire kleur, accentkleur, achtergronden), **Wedstrijdstatus (Planning & Veld
optimalisatie)** — de kleuren van de Gantt-blokken, de legenda en de statusbadges op die twee
schermen, **Navigatie** — het menu in de zijbalk (tekst, actief item, hover, bovenbalk) heeft
sinds #1401 eigen, dedicated kleuren, onafhankelijk van de merkkleuren — en **Systeemmeldingen**
(de testmodusbanner, foutmeldingen, validatiekleuren, laadscherm). Het tabblad **Overzicht**
ernaast toont dezelfde kleuren nog eens als leestabel: per kleur de naam, waar hij precies
gebruikt wordt, en de huidige waarde in zowel de lichte als de donkere weergave — handig als u
wilt nakijken wat u al heeft ingesteld zonder eerst elke picker open te klikken.

Onder **Merk & interface** staan sinds #1442 ook **Licht vlak — achtergrond** en **Licht vlak —
tekst**: de grijze vlakken van onder meer de codeblokken op de Email-tester, de uitlegkaart bij
*Begeleiding importeren* en de tellerbadges. Die volgden eerder het donkere thema niet en waren
daar onleesbaar.

**CSS-pad per kleur.** Onder elke kleur — en in een eigen kolom op het tabblad Overzicht — staat
de CSS-variabele (bijv. `--theme-card-bg`). Klik erop voor de `-light`/`-dark`-variant die wordt
opgeslagen en de lijst CSS-selectors die de kleur gebruiken. Die lijst wordt live uit de geladen
opmaak van de app gelezen, dus hij klopt altijd met wat de browser echt doet. Staat er "Geen
CSS-regel gevonden", dan zet de app die kleur rechtstreeks vanuit de code (zoals de Gantt-blokken
van Planning). Een element dat in geen enkele lijst voorkomt, zit (nog) niet in het thema.

### Zo werkt het

1. **Kies welke weergave u bewerkt** met de knoppen *Licht bewerken* / *Donker bewerken*. De hele
   interface schakelt meteen mee, zodat u ziet wat u instelt in plaats van het te moeten voorstellen.
2. **Stel de losse kleuren bij** met de kleurenkiezer of door de code in te typen. Elke kleur werkt
   onafhankelijk van de andere — de menu-tekstkleur past u dus aan zonder dat dit ook knoppen of
   badges elders verandert.
3. **Opslaan.** Tot u opslaat is alles wat u ziet een voorbeeld: sluit u het scherm zonder opslaan,
   dan blijft alles zoals het was.

### Kleuren van de eigen website ophalen

Vult u bij **Club-website URL** het adres van de clubsite in en klikt u op **Ophalen**, dan zoekt
het systeem de kleuren, het icoontje en het logo van die pagina. Klik daarna op een gevonden kleur
om die als primaire kleur van de weergave die u nu bewerkt over te nemen.

Twee dingen om te weten:

- **Er worden alleen kleuren gevonden die letterlijk in de pagina staan.** Veel moderne
  clubwebsites zetten hun huisstijl in een apart opmaakbestand; dan levert Ophalen weinig of niets
  op. Dat is geen storing — typ de kleurcodes in dat geval gewoon in. Uw clubbeheerder of
  websitebouwer kent ze.
- **Alleen een opgeslagen adres mag worden benaderd.** Dat is een bewuste beveiligingsmaatregel:
  hij voorkomt dat het scherm gebruikt kan worden om willekeurige adressen op te vragen. **Ophalen**
  slaat de zojuist ingevulde Club-website URL daarom eerst automatisch op, vóórdat het de kleuren,
  het icoontje en het logo ervan gaat zoeken — u hoeft dit dus niet apart met **Opslaan** te doen.

### Icoontje en logo

Onder de website-URL staan nog twee velden: **Favicon URL** (het kleine icoontje in het
browsertabblad) en **Club-logo URL** (het logo links boven in de zijbalk en boven aan het
dashboard). Vindt **Ophalen** ze op de clubsite, dan verschijnt er een voorbeeldje met de knop
**Gebruiken** om die waarde over te nemen; anders plakt u er zelf het webadres van een afbeelding
in. Leeg laten mag: dan toont de app geen logo en het standaard-icoontje.

### Wat u níet kunt instellen, en waarom

Een klein aantal kleuren ligt vast: groen voor "klaar", rood voor een technische fout, en oranje
voor de markering dat u in de demo-/testclub werkt. Ook rode/oranje actieknoppen (bijv.
"Verwijderen") en waarschuwingsmeldingen blijven de vaste kleur van dat soort knoppen. Die kleuren
dragen een universele betekenis, los van de huisstijl van uw club — als ze per club of per weergave
zouden verschillen, zou u een waarschuwing kunnen missen of een verwijderknop niet herkennen.

De kleuren van de wedstrijdstatus op Planning en Veld optimalisatie (Gantt-blokken, legenda en
badges voor "Ongewijzigd"/"Wijziging"/"Nieuw slot"/"Niet inplanbaar", en de voorkeurstijd-indicator)
vielen tot deze uitbreiding ook onder deze vaste kleuren — dat was geen bewuste keuze maar een
technische beperking, en is nu opgeheven: die kleuren staan in de groep "Wedstrijdstatus" hierboven.

### Standaard herstellen

De knop **Standaard herstellen** zet beide weergaven terug op de standaardkleuren van de
applicatie. Ook dat is pas definitief nadat u opslaat.

---

## 23. Feedback geven (FEEDBACK-knop)

De FEEDBACK-knop rechtsboven is er voor **iedere ingelogde gebruiker** (rol beheerder én gebruiker).
Een melding komt uiteindelijk als **GitHub-issue** op de takenlijst van de ontwikkelaar. Die issue
staat in een publieke repository: hij is **openbaar op internet** en voor iedereen leesbaar, ook
zonder account. Dat is bewust, maar het betekent dat alles wat u typt openbaar kan worden.

**Wat er met uw naam gebeurt.** Uw naam (en uw interne gebruikers-ID) wordt bewaard in het
feedbackoverzicht, zodat de beheerder bij u kan navragen. Ze staan **nooit** in het openbare issue.
Zolang het issue open is en daarna nog 24 maanden blijft dat zo; daarna wordt de koppeling tussen u en
de melding losgelaten (de tekst blijft). Zie `docs/FEEDBACK.md` voor de volledige afspraken.

### Wat er daarna gebeurt — verschilt per rol

| | Beheerder | Gewone gebruiker |
|---|---|---|
| Stappen | Formulier → Overzicht → **Voorbeeld** → Openbaar publiceren | Formulier → Overzicht → **Versturen** |
| Publicatie | Direct, nadat u in het voorbeeld zelf bevestigt | **Niet direct.** Een beheerder leest de melding eerst en publiceert hem in het feedbackoverzicht (hoofdstuk 23a) |
| Na afloop | Bevestiging met link naar het issue | *"Je melding is opgeslagen"* met een meldingsnummer — geen link naar GitHub |

### De stappen voor een beheerder

| Stap | Wat u doet | Wat het systeem doet |
|---|---|---|
| 1. **Formulier** | Kies *Er gaat iets mis* / *Ik mis iets* / *Ik snap iets niet* en beschrijf de melding in eigen woorden | Beoordeelt of de beschrijving compleet is en stelt zo nodig maximaal drie aanvulvragen |
| 2. **Overzicht** | Controleer soort, pagina en uw tekst; bepaal of de technische gegevens meegaan | — |
| 3. **Voorbeeld** | **Lees de volledige tekst die gepubliceerd wordt** en kies: *Aanpassen* of *Openbaar publiceren* | Stelt de exacte titel en body samen — inclusief de AI-samenvatting en acceptatiecriteria — en toont die, zónder iets te publiceren |
| 4. **Bevestiging** | — | Pas nu wordt het issue aangemaakt; u krijgt het issuenummer met een link |

Stap 3 is de publicatiegrens: tot u daar op **Openbaar publiceren** klikt, is er niets naar
internet gegaan. Klikt u op **Aanpassen**, dan keert u terug naar het formulier met uw tekst intact.

### Technische gegevens meesturen (stap 2)

Standaard staat **Technische gegevens meesturen** aan: de laatste foutmeldingen van de browser, de
laatste mislukte aanroepen naar de server, de laatst bezochte schermen en uw browser. Dat helpt de
ontwikkelaar om "de knop doet niets" terug te vinden. Via **Bekijk wat er wordt meegestuurd** ziet u
letterlijk de regels die verstuurd worden. Wilt u dit niet, haal dan het vinkje weg: er gaat dan
niets mee.

- E-mailadressen, ID's, tokens en alles achter een vraagteken in een webadres zijn er al uit gehaald.
  Namen van andere personen in een foutmelding herkent het systeem niet altijd — het kader is bedoeld
  voor technische tekst.
- Er worden geen schermafbeeldingen en geen ingevulde formulierinhoud meegestuurd.
- De technische gegevens staan **nooit** in het openbare issue, zijn alleen zichtbaar voor beheerders
  en worden na 90 dagen gewist.

### Wat u zelf moet controleren in het voorbeeld

Het systeem blokkeert automatisch e-mailadressen en Nederlandse telefoonnummers — zowel in uw eigen
tekst als in de tekst die de AI ervan maakt. Ziet u die melding, dan haalt u het betreffende gegeven
weg en probeert u het opnieuw.

Die controle is een **vangnet, geen anonimisering**. Niet herkend worden onder meer:

- namen van personen (leden, trainers, leiders, ouders)
- adressen, woonplaatsen en postcodes
- geboortedata en leeftijden van individuele personen
- lidnummers, relatiecodes en andere identificerende nummers
- wachtwoorden, tokens, API-sleutels en connectiestrings
- buitenlandse telefoonnummers

Lees het voorbeeld daarom woord voor woord. Twijfelt u? Klik op **Aanpassen** en herschrijf de
melding zonder het gegeven — of beschrijf de situatie in algemene termen ("een speler van JO13-1"
in plaats van een naam). Voor meldingen van gewone gebruikers is dit precies waarom een beheerder ze
eerst leest (hoofdstuk 23a).

> **Eenmaal gepubliceerd is niet terug te draaien.** GitHub bewaart bewerkingsgeschiedenis, en
> zoekmachines en archiefdiensten nemen nieuwe issues binnen minuten op. Een issue later aanpassen
> of verwijderen haalt de gegevens daar niet meer weg.

### Grenzen

- Maximaal 3 meldingen per 10 minuten per persoon (en 30 per uur voor de hele club). Daarboven volgt
  *"Je hebt net al een paar meldingen gestuurd. Probeer het over 10 minuten nog eens."* Het voorbeeld
  opvragen publiceert niets, maar is wel begrensd (30 controles per 10 minuten).
- Werkt alleen als de GitHub-koppeling is geconfigureerd. Is dat niet zo, dan wordt de melding van een
  beheerder toch bewaard in het overzicht (met een waarschuwing) en kan hij later gepubliceerd worden.

---

## 23a. Feedbackoverzicht (`/feedback`) — alleen beheerders

Onder **Feedback** in de zijbalk (alleen zichtbaar voor beheerders) staan alle meldingen. Daar leest
u mee, publiceert u de meldingen van gewone gebruikers en ziet u wie wat heeft ingezien.

### Tabblad Meldingen

- **Filteren** op soort, status, periode (*Van* / *Tot en met*) en zoektekst (onderwerp en
  beschrijving). **Wissen** zet alle filters terug.
- Elke regel toont datum, soort, onderwerp (met meldingsnummer), **melder**, rol, scherm, het
  GitHub-issue en de status: *Wacht op publicatie*, *Gepubliceerd*, *Publiceren mislukt* of
  *Uitkomst onbekend*. Bij een melding waarvan de bewaartermijn verlopen is staat
  *— (geanonimiseerd)* in plaats van de naam.
- **▸** klapt de melding open: de beschrijving in eigen woorden, aanvullende antwoorden en — voor een
  melding die nog niet gepubliceerd is — **de exacte tekst die openbaar gaat worden**. Onder
  *Technische gegevens* staan de meegestuurde foutmeldingen, mislukte aanroepen en schermen.
- **Publiceer** (bij *Wacht op publicatie*, *Publiceren mislukt* of *Uitkomst onbekend*) maakt het GitHub-issue aan
  met precies de getoonde tekst. Lees die eerst: dit is de enige keer dat een gewone gebruiker iets
  openbaar maakt, en de beheerder is daar de poortwachter. Een tweede klik maakt geen tweede issue.
  Mislukt publiceren, dan blijft de melding staan en kunt u het later opnieuw proberen. Bij *Uitkomst
  onbekend* (GitHub antwoordde niet) hoeft u niets in GitHub na te zoeken: wacht enkele minuten en klik
  op **Publiceer**. De app controleert dan eerst of het issue al bestaat en koppelt dat, of plaatst het
  alsnog. Krijgt u *wordt al gepubliceerd*, dan loopt de eerste poging mogelijk nog: probeer het later.

### Tabblad Inzagelog

Elke keer dat iemand het overzicht opent, een melding bekijkt of publiceert, wordt dat vastgelegd:
**wie, wanneer, wat** (en welke filtervelden — nooit de zoektekst). Het log bevat nooit de inhoud van
een melding en wordt na 24 maanden gewist. U ziet hier dus ook uw eigen inzagen; dat is bedoeld, omdat
u hier namen van collega's kunt lezen.

### Wat het overzicht bewust niet kan

- **Geen export** naar CSV of Excel: dat zou een kopie buiten de bewaartermijn en het inzagelog om
  maken.
- Er is geen knop om een melding te verwijderen. Een verzoek tot wissing (AVG) volgt de werkwijze in
  `docs/FEEDBACK.md` §9.

## Synchronisatie volgen op Instellingen (#1912)

Klik op **Nu synchroniseren** om een job aan te maken. De pagina laat zien of de job wacht, bezig is of klaar is en ververst de voortgang automatisch zolang er werk loopt. Een tweede klik volgt dezelfde lopende job. De health-status blijft apart staan: die zegt niet dat de huidige sync al klaar is.

Het sync-logboek toont recente jobs en de fasen teams, programma, uitslagen, matchdetails, reconciliatie, planner-view en canonicalisatie. De tijden worden lokaal getoond. Aantallen en voortgang worden zichtbaar zodra de fase ze heeft gemeten; een onbekend aantal wordt niet als nul gepresenteerd. Toegevoegd en bijgewerkt bij Programma omvatten de wedstrijden uit programma én uitslagen samen. Een afgekapt programma of overgeslagen reconciliatie krijgt een zichtbare reden. De uitkomst van de laatste afgeronde job blijft apart beschikbaar.

De fasegegevens verdwijnen na 30 dagen. Ze bevatten geen namen, URL's, tokens of vrije foutteksten. Bij tijdelijke onbereikbaarheid van het logboek blijft de gewone jobstatus zichtbaar.
