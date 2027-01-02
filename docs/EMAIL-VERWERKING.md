# Email-verwerking — gedrag en templates

Dit document beschrijft wanneer de emailprocessor een antwoord verstuurt, welke template wordt gebruikt, en wanneer een email handmatig door de coördinator moet worden afgehandeld.

> **De code is leidend.** Staat er iets in dit document dat je niet terugvindt in
> `FunctionApp.Postgres/Email/` of `FunctionApp.Postgres/Processing/BerichtPipeline.cs` — de tier
> die in productie draait (#1060) — of in hun tegenhangers onder `FunctionApp/Email/` en
> `FunctionApp/Processing/BerichtPipeline.cs`, dan is dit document fout — meld het als issue. Een
> eerdere versie beweerde dat élke claim hier geverifieerd was; die garantie bleek zelf onwaar en is
> daarom weggehaald: ze verkleinde juist de kans dat een lezer nog controleerde.

> **Sinds #972 geldt dit stroomschema ook voor de Postgres-tier** (`FunctionApp.Postgres/Email/
> EmailProcessorFunction.cs`) — de mailbox stond daar volledig stil sinds de productiecutover van
> 2026-09-04 (zie `docs/ARCHITECTUUR-DATABASE-TIERS.md` §52). De drie destijds resterende,
> gedocumenteerde `BerichtPipeline`-afwijkingen zijn nu alle drie vertaald: het "opponent kan ons
> team alsnog vinden"-pad (Template H hieronder) sinds #1139, `TeamContactOpvragen`/`coachGevonden`
> plus de interne notificaties hieronder — "Interne notificatie naar de teamleider (#66)" en
> "Template M — Auto-reply 'doorgestuurd'" (beide in §2) — sinds #1140, en de KNVB-PDF-
> bijlage/"verzet zonder datum"-flow (Verzet-zonder-datum hieronder) sinds #1141 (sinds #2032 op het teamrooster). De teamcontact-
> en verzet-zonder-datum-paden gebruiken beide `AllstarsTestDataRepository.GetTeamleiderContactAsync`,
> woordelijk gelijk aan het SQL Server-origineel, inclusief de naam van de begeleider in de aanhef.
> Zie `docs/ARCHITECTUUR-DATABASE-TIERS.md` §61/§62 en de klassekop van
> `FunctionApp.Postgres/Processing/BerichtPipeline.cs` en `EmailProcessorFunction.cs` voor de
> volledige onderbouwing.

### Tabelnamen per tier

Dit document gebruikt hieronder de SQL Server-notatie (`dbo.AppSettings`). **Op de productietier
heten dezelfde objecten anders**: Postgres-identifiers zijn lowercase en ongequote
(`docs/ARCHITECTUUR-DATABASE-TIERS.md` §3). Wie in productie op `dbo.AppSettings` zoekt, vindt
niets. De vertaling:

| SQL Server | Postgres (productie) |
|---|---|
| `dbo.AppSettings` | `public.appsettings` |
| `dbo.EmailTemplateInstellingen` | `public.emailtemplateinstellingen` |
| `dbo.UitgeslotenEmailAdressen` | `public.uitgeslotenemailadressen` |
| `dbo.Teams` / `dbo.TeamAliassen` | `public.teams` / `public.teamaliassen` |
| `dbo.Velden` | `public.velden` |
| `dbo.KnvbKalenderDag` | `public.knvbkalenderdag` |
| `dbo.Season` | `public.season` |
| `planner.EmailVerwerking` | `planner.emailverwerking` |
| `avg.Teambegeleiding` | `avg.teambegeleiding` |

Schema en tabelnaam komen bij de laatste twee overeen; alleen de casing verschilt. De
Postgres-definities staan in `Database.Postgres/migrations/`.

**Let op:** het `stg`-schema bestaat op de Postgres-tier **niet**. Daar zijn alleen `his.teams`,
`his.matches` en `his.matchdetails` beschikbaar als historische brondata.

---

## Verwerkingsstroom (overzicht)

Vóór beide fasen leest de timer alleen inboxmetadata. Ontbreekt Graph, is de inbox leeg of mislukt
die probe, dan raakt hij database noch throttle. Bij ongelezen mail opent hij eerst uitsluitend
een databaseverbinding en leest vervolgens verse clubinstellingen; zie de fail-safe standaard hieronder.

De verwerking heeft daarna twee fasen. Bij een niet-lege batch laadt fase 1 vóór de voorfilters eerst de
goedgekeurde few-shot-voorbeelden via de bestaande database-/instellingenroute. De
volledige verwerkingslus en idempotentie-check (§1d) blijven in fase 2. De instellingenpoort heeft
bij een niet-lege inbox de database dan al geraakt, ook wanneer voorfilters later alle berichten
uitsluiten. Een succesvol geladen lege voorbeeldset is geldig. Als de bron niet
beschikbaar is, stopt de poll vóór classificatie en de buiten-scope-mutaties; de bestaande
database-noodmail met uitval-throttle meldt de storing.

```
FASE 1 — Graph API, few-shot-context en AI
────────────────────────────────────────────────────────────────────────────────
De 10 OUDSTE ongelezen berichten van de laatste 29 dagen (Graph: top=10, filter en orderby receivedDateTime),
plus dezelfde leeftijdscontrole in code
        │  niets → STOP
        ▼
   AI-client beschikbaar?  nee → STOP
        ▼
   Goedgekeurde few-shots laden (maximaal 20; database wake/settings-route)
        │  laadfout → stoppen vóór AI/label/gelezen; bestaande database-noodmail
        ▼
┌─ Voorfilters per bericht (EmailBatchFilterKern), met de gecachede uitsluitingslijst ─────────┐
│  1. Van eigen mailbox (GraphMailbox)?  → mark as read                   (geen rij)            │
│  2. Afzender uitgesloten?              → mark as read → rij + korte trace (UitgeslotenAdres)  │
│  3. Automatische afzender (headers)?   → label "Geen AI antwoord" + mark as read              │
│     (Auto-Submitted ≠ no; Precedence bulk/junk/auto_reply; niet: list)                        │
│                                        → rij + korte trace (AutomatischeAfzender)             │
└──────────────────────────────────────────────────────────────────────────────────────────────┘
        │  niets over → STOP
        ▼
   Verouderde uitsluitingslijst verversen (fail-closed zolang hij nooit geladen is) en opnieuw filteren
        │  nu pas uitgesloten → rij + korte trace; blijft ongelezen, de volgende poll markeert het (stap 2)
        ▼
   AI-classificatie (BerichtAiService, met de geladen few-shots)
        │
        ├─ BuitenScope ──────→ label "Geen AI antwoord" + mark as read → rij + korte trace (BuitenScope) → STOP
        ├─ Classificatie mislukt → onthouden voor fase 2 (pogingenteller, §1d)
        └─ Overige types ─────→ door naar fase 2
        │
        ▼
   Niets voor fase 2 (geen overige types en geen classificatiefouten)? → STOP

FASE 2 — databaseverwerking
────────────────────────────────────────────────────────────────────────────────
   WaitForDatabaseAsync + AppSettings laden
        │  niet bereikbaar → eenmalig noodmail naar de mailbox → STOP
        ▼
   Uitsluitingslijst verversen · teamlijst voorbereiden · mislukte classificaties vastleggen
   (pogingenteller; het bericht blijft ongelezen)
        │
        ▼  per bericht
┌──────────────────────────────────────────────────────────────────────────────┐
│  a. Hercheck uitsluitingslijst (verse DB-lijst)                               │
│       uitgesloten → rij + korte trace → mark as read → STOP                   │
│  b. Idempotentie-besluit op de EINDSTATUS (§1d):                              │
│       definitief afgerond → mark as read → STOP                               │
│       te vaak mislukt     → status Fout + label + mark as read → STOP         │
│       verzenduitkomst onbekend → status Review + label + mark as read → STOP  │
│       niet-definitief     → rij exclusief claimen, poging +1                  │
│                             (claim verloren → STOP, niets wijzigen)           │
│     nieuw                 → INSERT planner.EmailVerwerking                    │
│                             (al geregistreerd door een ander → STOP)          │
│  c. Antwoordlimiet per gesprek bereikt → status GeenAntwoordNodig + korte     │
│     trace → label "Geen AI antwoord" + mark as read → STOP                    │
└──────────────────────────────────────────────────────────────────────────────┘
        │
        ▼
┌─ Reply-detectie (#323) ──────────────────────────────────────────────────────┐
│  Reply op een eerder door ons beantwoord bericht (zelfde ConversationId)?     │
│    → UpdateReplyStatus (IsReplyOpOnsAntwoord=1, ReplyOpVerwerkingId)          │
│    → DetecteerCorrectieAsync: is dit een correctie op de classificatie?       │
│       → ja: INSERT ClassificatieCorrectie (status: te beoordelen)             │
└──────────────────────────────────────────────────────────────────────────────┘
        │
        ▼
   status Geclassificeerd → VerwerkMetPlannerAsync → status Verwerkt
        │
        ├─ BeschikbaarheidCheck  ──→ PlannerService → template (zie §2)
        ├─ HerplanVerzoek        ──→ PlannerService → template (zie §2)
        ├─ TeamContactOpvragen   ──→ GetTeamleiderContactAsync (alleen: is er een coach?)
        └─ Bevestiging           ──→ vaste tekst, geen plannercheck
        │
        ▼
┌─ Review-mode? (clubinstelling EmailReviewModusActief=true) ────────────────────────────────────────┐
│  Er gaat NOOIT een mail uit. Het voorstel wordt opgebouwd en opgeslagen:      │
│  status Review, AntwoordEmail gevuld, VerstuurdNaar leeg → mark as read.      │
│  Label alleen als de zekerheidspoort het tegenhield ("Geen AI antwoord") of   │
│  het antwoord onderdrukt is ("Handmatige planning"). → STOP (§1a)             │
└──────────────────────────────────────────────────────────────────────────────┘
        │
        ▼
┌─ Reply-policy (#572) — ReplyPolicy.Bepaal ───────────────────────────────────┐
│  BeschikbaarheidCheck, planning mogelijk        → GEEN antwoord               │
│  BeschikbaarheidCheck, planning niet mogelijk   → antwoord met reden          │
│  Multidatum, gemengde uitkomst                  → antwoord per datum          │
│  Andere verzoektypes                            → altijd antwoord             │
└──────────────────────────────────────────────────────────────────────────────┘
        │
        ├─ Onderdrukken → status GeenAntwoordNodig → label "Handmatige planning" + mark as read → STOP
        │
        ▼
┌─ Zekerheidspoort (#1568 deel D) — ZekerheidsPoort.Bepaal ────────────────────┐
│  Antwoord opgebouwd, maar de beslissingstrace is Onzeker of Mislukt           │
│  (en de poort staat aan)  → status Review, voorstel bewaard, GEEN antwoord    │
│  naar de afzender; label "Geen AI antwoord" + mark as read (§1e)              │
└──────────────────────────────────────────────────────────────────────────────┘
        │
        ▼
   TeamContactOpvragen: één atomair geclaimde doorstuurpoging vóór de reply;
   alleen een duurzaam vastgelegde Graph-acceptatie laat de reply doorgaan.
   Zonder ontvanger of bij onbekende uitkomst: Review, geen automatische reply.
        │
        ▼
   Verzendintentie vastleggen → antwoord versturen naar de afzender (reply in dezelfde conversatie)
        │  aantoonbaar mislukt → status Fout, blijft ongelezen
        │  uitkomst onbekend  → status Review → label "Geen AI antwoord" + mark as read
        ▼
   Antwoord vastleggen (status AntwoordVerstuurd) → mark as read
        │
        ▼  alleen NA een daadwerkelijk verstuurd antwoord:
        ├─ HerplanVerzoek      → interne notificatie naar de teamleider (#66)
```

> **De teamleider-notificatie onderaan is voorwaardelijk.** Zij draait uitsluitend als het antwoord
> aan de afzender is verstuurd. Bij `TeamContactOpvragen` gebeurt het doorsturen vóór de reply en
> alleen na de review-, zekerheids- en afzenderpoorten. Een onbesliste Graph-uitkomst wordt niet
> opnieuw verstuurd; ook bij een mislukte opslag van een Graph-acceptatie volgt handmatige review.

### Zelflerend classificatiesysteem (#323)

Wanneer een afzender repliet op een AI-antwoord en het verzoek was verkeerd geclassificeerd:

1. **Detectie**: `DetecteerReplyOpOnsAntwoordAsync` koppelt de reply aan de oorspronkelijke verwerking via `ConversationId`.
2. **Correctie**: `DetecteerCorrectieAsync` vraagt de AI of de reply aangeeft dat de classificatie onjuist was.
3. **Opslaan**: Een nieuw `ClassificatieCorrectie`-record wordt aangemaakt (status: *te beoordelen*).
4. **Validatie**: De beheerder valideert of wijst af via `/leermomenten` in de Admin GUI.
5. **Leren**: Bij de volgende email worden gevalideerde leermomenten als few-shot voorbeelden in de system prompt meegegeven, waardoor de AI hetzelfde type fout niet herhaalt.

**Beheer via Admin GUI:** `/leermomenten` — toont pending/validated/rejected correcties met valideer/afwijzen knoppen.

Sinds #1568 deel C kan een beheerder ook zelf een leermoment toevoegen ("Leermoment toevoegen", of vanuit de
trace: *Verzoektype corrigeren…*) — zie [§3d](#3d-leren-vanuit-de-trace-1568-deel-c). Zo'n leermoment heeft
herkomst `Admin`, is direct gevalideerd en wordt nooit door de retentie geraakt.

### Teamherkenning (#692)

Welk team een bericht betreft, wordt niet meer per plek met eigen tekstregels bepaald. Er is één
vertaallaag die een schrijfwijze uit een e-mail herleidt tot een team uit `dbo.Teams`.

Sinds #700 is dat het **enige** pad: de oude regex-normalisatie en de stringheuristiek die "eigen
team" uit de vorm van de tekst raadde, zijn verwijderd. Er is ook géén schakelaar meer om de laag uit
te zetten — een instelling die de enige teamherkenning kan uitschakelen is geen veiligheidsventiel
maar een voetangel. (Een eerdere versie van dit document beschreef een app setting
`TeamResolverMode` met standen `off`/`shadow`/`on`; die bestaat niet meer.)

When both classified fields resolve to different own teams, #1816 requires authoritative source-owned fixture context before selecting one. Missing or conflicting evidence sends the message to manual Review before planning, contact/BCC lookup, template generation, send intent or sending. Source ownership is `his.matches.teamnaam`; participation as the opponent alone is not ownership evidence. Unresolved multiple candidates are never chosen automatically.

Welk van de twee genoemde teams het eigen team is, wordt bepaald door te kijken wélke in de teamlijst
staat — niet meer door te raden op spaties of clubprefix.

**Teampoort en speelduur vóór de beschikbaarheidscheck (#1861).** Een beschikbaarheidsvraag gaat alleen naar de
planner met een herkend eigen team (`Planner.Shared/Email/BeschikbaarheidVoorwaarden.cs`, beide tiers):

1. Geen herkend eigen team: geen plannercheck. Staat er op de gevraagde datum al een wedstrijd tegen de genoemde
   tegenstander, dan volgt sjabloon H; anders de wedervraag om het team (sjabloon I). Een wedstrijd tegen dezelfde
   tegenstander op een **andere** datum wordt niet meer gebruikt om het eigen team af te leiden (eigenaarsbesluit:
   bij meerdere eigen teams tegen die club werd stil de oudste gekozen). Alleen de eigen clubnaam in het teamveld
   telt niet als genoemd team.
2. Herkend team zonder bruikbare datum: sjabloon P.
3. Herkend team zonder speelduur in `speeltijden`: de check is niet uit te voeren. Het bericht gaat naar de
   afsluitende handmatige afhandeling van #1816 (Review, mailboxlabel voor handmatige planning, geen antwoord),
   met trace-stap `speelduur`. Zo komt de beheerinstructie van de planner nooit bij de afzender. Een losse
   categorie uit het model wordt eerst exact gezocht en daarna via `LeeftijdNormalisatie` (`O23` → `JO23`,
   `Senioren` → `1-99`). De speelduur volgt twee teamregels (#1863):
   - **O23**: een team met `O23`/`JO23` in de naam krijgt de `JO23`-speeltijd, ook als het model of Sportlink
     `Senioren` noemt. Ontbreekt `JO23` of is de duur 0, dan geldt de gewone opzoeking op de categorie. Dezelfde
     regel geldt in de automatische planning (duur, standaard voorkeurstijd, volgorde) en de veldbezetting.
   - **Seniorenteam**: een herkend team zonder leeftijd in de naam (eerste elftal `1`, vrouwen `VR1`, veteranen
     `35+1`) krijgt, als het model geen categorie noemde, de sleutel uit zijn Sportlink-categorie in de teamtabel:
     `Senioren` → `1-99`, `Senioren Vrouwen` → `VR`. Een andere of ontbrekende categorie blijft handmatige
     planning. Een jeugdteam blijft aangewezen op zijn naam; een ontbrekend geslacht-prefix wordt niet ingevuld.

Bij een aanduiding die écht dubbelzinnig is — "13-1" kan JO13-1 of MO13-1 zijn — wordt niet gegokt:
the system chooses no candidate and requires manual review.

Een teamtekst die niet herkend wordt (`Onopgelost` of `MeerdereKandidaten`) komt sinds #1568 deel C in de
wachtrij **Onbekende teamteksten** (scherm Teamaliassen) — mits de tekst eruitziet als een teamlabel; een zin
of naam uit de mail wordt niet bewaard. De beheerder koppelt hem daar met één klik aan
een team door een goedgekeurde alias aan te maken — zie [§3d](#3d-leren-vanuit-de-trace-1568-deel-c).

Is de teamlijst leeg (bijvoorbeeld direct na een deploy, vóór de eerste nachtelijke synchronisatie),
dan wordt hij eenmalig alsnog opgebouwd. Lukt dat niet, dan wordt er níet verwerkt — dat is beter dan
berichten koppelen zonder teamherkenning.

Volledige onderbouwing, uitrolstappen en de logregels om op te zoeken:
[ARCHITECTUUR-TEAMRESOLUTIE.md](ARCHITECTUUR-TEAMRESOLUTIE.md).

---

## 1. Wanneer wordt er GEEN AI-antwoord verstuurd?

### 1a. Label "Handmatige planning" — planning is mogelijk (#572)

**Functionele eis (eigenaar, 2026-07-25):** een automatisch antwoord is er om een blokkade te
melden. Kan de wedstrijd gewoon ingepland worden, dan volgt géén automatische mail — de
coördinator plant handmatig in en koppelt zelf terug.

| Situatie | Automatisch antwoord? |
|---|---|
| Één datum gevraagd, planning **mogelijk** | ❌ Nee — label `Handmatige planning`, status `GeenAntwoordNodig` |
| Één datum gevraagd, planning **niet mogelijk** | ✓ Ja — met duidelijke reden (bezet, teamconflict, geen venster) |
| Meerdere datums, **gemengde** uitkomst (≥1 wel, ≥1 niet) | ✓ Ja — per datum staat in het antwoord wat wel en niet kan |
| Meerdere datums, **alle** datums mogelijk | ❌ Nee — zelfde redenering als één datum |
| Meerdere datums, **geen enkele** datum mogelijk | ✓ Ja |
| Multidatum zonder resultaten | ✓ Ja — niet planbaar |
| Wedstrijd staat al in Sportlink | ✓ Ja — informatief, de aanvrager moet dit weten |
| Team/tegenstander onbekend | ✓ Ja — niet planbaar |
| Geen bruikbare datum uit het bericht te halen | ✓ Ja — vraag om een datum (zie Template P) |
| Plannerrespons niet leesbaar | ✓ Ja — fail-open: zwijgen zou onopgemerkt blijven |
| Herplanverzoek, teamcontact, bevestiging | ✓ Ja — altijd; deze types hebben geen "wel/niet planbaar"-uitkomst |

De beslissing zit in `ReplyPolicy.cs` (puur, zonder DB of Graph). Dit is géén gedeelde
`Planner.Shared`-klasse maar **per tier een eigen kopie**, elk met eigen tests:
`FunctionApp.Postgres/Email/ReplyPolicy.cs` (+ `FunctionApp.Postgres.Tests/Email/ReplyPolicyTests.cs`)
en `FunctionApp/Email/ReplyPolicy.cs` (+ `FunctionApp.Tests/Email/ReplyPolicyTests.cs`). Een
wijziging aan de reply-policy hoort dus op beide tiers te landen.

Onderdrukte antwoorden zijn zichtbaar in de Admin GUI onder **Instellingen → Email verwerking
(laatste 24u) → Handmatige planning**, en in de mailbox aan het Outlook-label.
Er wordt niets stil weggegooid: het bericht wordt normaal verwerkt en gelogd in
`planner.EmailVerwerking` met status `GeenAntwoordNodig`.

**Review-mode blijft leidend:** staat review-mode aan, dan gaat er nooit een mail uit —
die check komt vóór de reply-policy.

**Fail-safe standaard (#1977):** de timer leest eerst alleen het aantal ongelezen items van de
Graph-inbox. Bij nul of een metadatafout stopt hij zonder database of throttle. Bij ongelezen mail
gebruikt hij een verbindingscontrole met het bestaande wachtvenster van de tier. Uitgeputte
verbindingspogingen lopen via de bestaande database-noodmail, Graph-adapter en persistente sleutel
`database-noodmail`; het aantal in die mail heet "Ongelezen inboxitems (metadata)". Een geslaagde
verbinding wist die sleutel. Instellingen-/schemafouten geven geen verbindingsuitvalmelding.
Daarna leest hij één verse clubgebonden snapshot vóór het volledig ophalen van berichten, AI en
mailboxmutaties. Ook bij uitgeschakelde verwerking kost een inbox met ongelezen mail op iedere poll
een databaselezing; er is geen negatieve cache. Een ontbrekende of niet-geïnitialiseerde rij, niet
toegepaste migratie, ongeldige review-ontvanger of leesfout zet de verwerking uit en review aan.
Een beheerder wijzigt de instellingen per club via **Admin → App instellingen → E-mailantwoorden**.
De e-mailtester bouwt de reviewkop en het eindoordeel uit dezelfde snapshot van de geselecteerde club. Daarnaast gaat een automatisch antwoord alleen
naar één syntactisch geldig afzenderadres dat niet als systeemadres is herkend (`AfzenderControle`);
dit bewijst geen authenticiteit van de afzender. Afzenderidentiteit wordt niet meegestuurd naar de
AI-provider. Herkenbare e-mail- en telefoonpatronen in onderwerp en berichttekst worden gemaskeerd;
persoonsnamen, clubcontext en andere inhoud kunnen nog aanwezig zijn. Dit vervangt #1736 niet en #43
blijft geblokkeerd tot eigenaaracceptatie.

In review-mode wordt het voorgestelde antwoord wél opgebouwd en opgeslagen (#712). De rij in
`planner.EmailVerwerking` krijgt status `Review`, met het voorstel in `AntwoordEmail` en
`VerstuurdNaar` leeg. Voorheen werd het antwoord in deze modus helemaal niet gebouwd en bleef de
status op `Verwerkt` staan — dezelfde waarde als een mislukte verzending — waardoor er niets te
reviewen viel. Zou de reply-policy het antwoord onderdrukken, dan wordt er in review-mode ook geen
voorstel gebouwd: de rij krijgt dan, net als buiten review-mode, status `GeenAntwoordNodig` (#1608).

Het bericht wordt in review-mode altijd als gelezen gemarkeerd. Het label hangt af van of er een
voorstel is opgebouwd (#1244) en waarom niet (#1608):

| Situatie in review-mode | Status | Label op de originele e-mail |
|---|---|---|
| Voorstel opgebouwd en opgeslagen (eventueel gemaild naar de review-ontvanger van de club) | `Review` | **geen label** — er ís een AI-antwoord, het wacht enkel op beoordeling |
| Reply-policy onderdrukt het antwoord (planning mogelijk), dus geen voorstel | `GeenAntwoordNodig` | **"Handmatige planning"** — identiek aan buiten review-mode |
| Zekerheidspoort houdt een onzeker voorstel tegen (§1e) | `Review` | **"Geen AI antwoord"** |

De clubinstelling `EmailReviewModusActief` bepaalt dus alleen wat er gebeurt met een antwoord dat **wél** verstuurd zou
worden. Een bewust onderdrukt antwoord ziet er in beide modi hetzelfde uit.

Tot #1244 kreeg élk in review-mode verwerkt bericht het label "Geen AI antwoord", ook direct nadat
het voorstel naar de review-ontvanger was gemaild. Daarmee was het label betekenisloos: het stond
zowel op berichten zonder AI-antwoord als op berichten mét een voorstel ter beoordeling.

Tot #1608 kreeg een onderdrukt antwoord in review-mode nog status `Review` en het label "Geen AI
antwoord". Dat leek op een storing van de AI terwijl de classificatie en de planning klopten, en het
gaf een leeg item in de reviewwachtrij: er was niets te beoordelen. De e-mailtester toonde in
hetzelfde geval "Gaat naar Review", ook dat is gelijkgetrokken.

> **Let op:** het voorstel is nog niet in de Admin GUI zichtbaar. `AdminEmailLogRepository` geeft
> `AntwoordEmail` bewust nooit terug (AVG: de body kan persoonsgegevens bevatten), dus het voorstel
> is nu alleen in de database te bekijken. Een admin-only endpoint hiervoor is een aparte afweging.

### 1b. Label "Geen AI antwoord" in Outlook

Dit label wordt geplaatst wanneer de AI de email classificeert als **BuitenScope**. Er wordt dan geen reply verstuurd. De coördinator handelt de email zelf af.

De AI classificeert een email als BuitenScope als:
- Het verzoek gaat **niet** over veldbeschikbaarheid, het herplannen van een wedstrijd, of teambegeleiding
- Er worden **meerdere verschillende teams** genoemd zonder duidelijk verband
- De AI-classificatie levert geen herkend type op (technische fallback: onbekend type → `buiten_scope`)

Voorbeelden die als BuitenScope worden aangemerkt:
- Vragen over contributie, kleedkamers, sleutels, of andere niet-planningszaken
- Emails met discussie over meerdere teams in één bericht

Emails met **meerdere datums voor hetzelfde team** zijn géén BuitenScope — die worden verwerkt als `BeschikbaarheidCheck` met een multi-datum antwoord.

Bij een beschikbaarheidsvraag corrigeert de datumcontrole een modeldatum wanneer één dagnaam
past bij een ondersteunde directe vraag, zoals “Kunnen we op zaterdag?”, “Kan jullie zaterdag?”
of “Is zaterdag mogelijk?”, of bij een expliciet speel-/verplaatsverzoek. Alleen beschikbaarheid
meedelen (“Wij zijn zaterdag beschikbaar”) of een andere afspraak noemen verandert de datum niet.
Een expliciete datum in de eigen tekst die de modeldatum bevestigt, gaat vóór een losse dagnaam.
Dit is een beperkte tekstheuristiek, geen volledige taalinterpretatie: andere formuleringen
kunnen ongecorrigeerd blijven en dubbelzinnige zinnen vragen nog beoordeling. Bij een herplanverzoek blijft de huidige wedstrijddatum uit de
classificatie staan; een datum in het onderwerp krijgt niet automatisch die rol. Als een enkele
`datums`-waarde gelijk was aan `datum`, volgt die dezelfde correctie. Een meervoudige lijst blijft
intact.

De AI-adapters, gedeelde datumheuristiek en e-mailherplandeadline gebruiken de Nederlandse
bedrijfsdatum. Dit betekent niet dat de volledige plannerketen al dezelfde klok gebruikt:
`BerichtPipeline.Planner` bereikt op beide tiers de `AvailabilityService`, waar de grens voor
verstreken datums en de zoekperiode nog hostlokale `DateTime.Today` gebruiken. Die bredere
plannerklokcorrectie is expliciet uitgesteld onder issue #1803; issue #1817 is hiermee gedeeltelijk
opgelost. Het bestaande gelezen-markeren van eigen mailboxberichten blijft behouden; duurzame
voortgang met ongelezen eigen noodmeldingen is apart uitgesteld onder issue #1855.

**Twee wegen naar dit label, met verschillend gevolg voor de database:**

| Wanneer | Rij in `planner.EmailVerwerking`? |
|---|---|
| BuitenScope bij de eerste classificatie met few-shot-context (fase 1) | Nee — fase 2 wordt overgeslagen |

De few-shot-context wordt vóór de eerste classificatie toegepast. Er volgt geen tweede classificatie
met dezelfde voorbeelden; reply-correctiedetectie en het opslaan van nieuwe, nog te beoordelen
leermomenten blijven in fase 2.

### 1e. Zekerheidspoort — onzeker antwoord gaat ter review (#1568 deel D)

> **Gedragswijziging.** Vóór #1568 deel D ging elk opgebouwd antwoord automatisch naar de afzender,
> ook als het systeem het team niet herkende of de afzender in het antwoord om het team of de datum
> moest vragen. Nu houdt de zekerheidspoort zulke antwoorden tegen. Staat de poort uit
> (instelling hieronder), dan geldt het oude gedrag.

Na het opbouwen van het antwoord beoordeelt `ZekerheidsBeoordeling` (§3c) de trace tot dat punt. Is het
oordeel **Onzeker** of **Mislukt**, dan gebeurt het volgende, op beide tiers identiek:

* Er gaat **niets naar de afzender**. Er wordt geen verzendintentie gezet en er wordt niets als verstuurd
  geregistreerd; `isbeantwoord` blijft 0 en `VerstuurdNaar` blijft leeg.
* De rij krijgt status **`Review`** met het voorstel in `AntwoordEmail` (dezelfde 30-dagenretentie als
  bij review-mode). Het bericht krijgt het Outlook-label *Geen AI antwoord* en wordt als gelezen
  gemarkeerd, zodat de volgende poll het niet opnieuw oppakt (idempotentie, #715). **Bewust niet ongelezen
  laten:** `Review` is geen definitieve status voor de idempotentiecheck, dus een ongelezen Review-mail zou
  elke poll opnieuw worden verwerkt (tot drie pogingen, met nieuwe AI-aanroepen en de kans op een automatisch
  antwoord zodra de uitkomst wijzigt) en de tien-oudste-ongelezen-wachtrij bezetten. Zichtbaarheid loopt
  daarom via de teller **Wacht op beoordeling (Review)** op Instellingen (kaart *Email verwerking*, alle
  Review-berichten ongeacht leeftijd, met knop naar de berichtenlijst en trace) en de Outlook-categorie.
  **Zonder review-ontvanger voor de club** staat een tegengehouden mail dus alleen in die teller, in het
  e-maillog en onder de Outlook-categorie — er gaat geen mail naar een mens.
* Heeft de club een review-ontvanger, dan krijgt die het voorstel met bovenaan de vaste regel
  *"LET OP: dit antwoord is NIET naar de afzender verstuurd. De zekerheidspoort hield het tegen ..."*.
  De mail bevat geen trace-details of persoonsgegevens; de reden staat in de trace.
* De trace krijgt de stap **`zekerheidspoort`** met uitkomst *Tegengehouden* en de redenen, zodat de beheerder
  in het e-maillog ziet waarom er geen antwoord ging.
* De vervolgnotificaties (teamleider bij een herplanverzoek, doorsturen naar de coach) volgen alleen op een
  daadwerkelijk verstuurd antwoord en blijven dus uit.

**Onzeker** is het resultaat van een van deze situaties: een verzoektype dat een team nodig heeft (beschikbaarheid,
herplannen) zonder herkend team of zonder gevonden wedstrijd via de tegenstander, `MeerdereKandidaten`, een
opponent-pad zonder wedstrijd, de sjablonen `teamOnbekend` en `datumOnbekend`, of een andere mislukte stap.
Een **zeker** antwoord gaat ongewijzigd automatisch door (ook in review-mode, die onveranderd blijft).

**Terugkoppeling.** Koppelt de beheerder via de trace een alias aan het team (§3d), dan wordt dezelfde mail bij
een volgende verwerking *zeker* en gaat het antwoord weer automatisch.

**Schakelaar.** Instellingen → *E-mailantwoorden* → *Onzekere antwoorden eerst laten beoordelen
(zekerheidspoort)*; veld `ZekerheidspoortActief` in `dbo.AppSettings` / `public.appsettings.zekerheidspoortactief`
(migratie 040), per club. Standaard **aan**; een ontbrekende rij of kolom, of een leesfout, telt als aan
(fail-safe: liever een mens laten kijken dan een onzeker antwoord versturen). Staat de poort uit, dan wordt in de
trace alsnog vermeld dat het antwoord onzeker was (`poortActief = nee`).

### 1c. Stille skip — geen antwoord, geen verdere verwerking

Deze emails worden overgeslagen zonder antwoord (mark as read; een automatische afzender krijgt daarnaast een label):

| Reden | Conditie | Rij in de DB? |
|---|---|---|
| Ouder dan 29 dagen (#2107) | `receivedDateTime` ligt meer dan 29 dagen terug: de innamegrens `EmailBewaartermijn.InnameDagen`, één dag korter dan de bewaartermijn, zodat de rij van een eerder antwoord niet tijdens de verwerking kan verdwijnen. Het bericht wordt niet opgehaald en blijft in de mailbox zoals het is | Nee |
| Eigen mailbox | Afzender = de mailbox zelf (`GraphMailbox`) — voorkomt loops | Nee |
| Uitgesloten adres | Afzender staat in `dbo.UitgeslotenEmailAdressen` (`Actief = 1`) | Ja (#2107): `BuitenScope`, type `UitgeslotenAdres` |
| Automatische afzender (#1674) | Header `Auto-Submitted` met een andere waarde dan `no`, of `Precedence` = `bulk`/`junk`/`auto_reply` (`AutomatischeAfzenderHerkenning`). Het bericht krijgt het label "Geen AI antwoord" en een logregel met de headernaam, zodat de coördinator het terugvindt; mislukt het labelen, dan blijft het ongelezen voor de volgende poll. `Precedence: list` en een inkomende `X-Auto-Response-Suppress` tellen bewust niet: een lijstalias of ticketsysteem kan een gewoon verzoek doorsturen | Ja (#2107): `BuitenScope`, type `AutomatischeAfzender` |
| Buiten scope volgens de AI | Classificatie `BuitenScope` in fase 1 (krijgt het label "Geen AI antwoord", §1b) | Ja (#2107): `BuitenScope`, type `BuitenScope` |
| Al afgerond | Het MessageId staat in `planner.EmailVerwerking` **met een definitieve eindstatus** (idempotent) | Ja — die bestond al |

> Drie correcties op een eerdere versie van deze tabel:
> - Een filter "van intern domein → overslaan" bestaat niet in de code. `EmailBatchFilterService`
>   kent de eigen mailbox, de uitsluitingslijst (#708) en sinds #1674 de automatische afzenders.
> - "Al verwerkt" was te ruim: het bestaan van een rij is niet genoeg meer. Zie §1d — een rij met
>   een niet-definitieve status wordt juist opnieuw verwerkt (#712).
> - "Al afgerond" is géén voorfilter: die check zit in fase 2, ná de AI-classificatie. Zo'n bericht
>   kost dus nog wel een AI-call. De eerste twee filters draaien wél vóór de AI (#708).

**Registratie van afgevallen berichten (#2107).** Een bericht dat in fase 1 afvalt, wordt vastgelegd in
`planner.EmailVerwerking` met afzender, onderwerp en berichttekst, status `BuitenScope`, `Pogingen = 0` en een
korte trace met een vaste reden, zodat de beheerder in *E-maillog* ziet dat het is binnengekomen. Berichten van de
eigen mailbox worden niet vastgelegd. De registratie is idempotent op `MessageId`, overschrijft nooit een
beantwoorde, afgeronde of al getraceerde rij, legt rij en trace in één transactie vast (mislukt alleen de trace,
dan blijft de rij bestaan) en is best effort: mislukt ze, dan logt de verwerker alleen het id en het fouttype en gaat het
labelen en als gelezen markeren gewoon door. Uitgesloten en automatische berichten gaan niet naar de AI. Wordt
zo'n bericht later weer ongelezen gezet en komt het dan wel door de filters, dan wordt het alsnog verwerkt.

**Bekende beperking (#2107).** De inboxprobe vóór elke poll telt alle ongelezen berichten, ook die van ouder
dan 29 dagen. Blijft zo'n bericht ongelezen staan, dan wordt de database bij elke poll gewekt zonder dat er iets
te verwerken is; markeer het als gelezen of verplaats het.

Omgekeerd krijgt elke uitgaande mail van de pijplijn de header `X-Auto-Response-Suppress: OOF, AutoReply`
(`AutomatischeAfzenderHerkenning.UitgaandeHeaders`): de ontvanger stuurt dan geen afwezigheidsmelding of
autoreply terug. Bewust niet `All`: dat onderdrukt bij Exchange-ontvangers ook onbestelbaarheids- en
bezorgberichten, en een niet-bezorgd antwoord moet voor de coördinator zichtbaar blijven (#1674).

De uitsluitingslijst wordt twee keer gecontroleerd: eerst tegen de proces-cache (fase 1, vóór de
AI), daarna nog eens tegen de verse DB-lijst (fase 2). De cache heeft een geldigheidsduur van vijftien
minuten; is die verlopen — of is de cache nog nooit gevuld, zoals bij een cold start — dan wordt de
lijst eerst uit de database geladen vóórdat er geclassificeerd wordt. Een adres dat de beheerder net
heeft uitgesloten kan dus nog maximaal die vijftien minuten een AI-call kosten; een antwoord krijgt
het niet, want de hercheck vóór het opslaan gebruikt altijd een verse lijst. Lukt dat laden niet,
dan stopt de verwerking (fail-closed, #423) — liever geen verwerking dan een AI-antwoord naar een
adres dat juist uitgesloten was.

### 1d. Opnieuw proberen en opgeven (#712)

Een bericht wordt niet meer als afgehandeld beschouwd zodra er een rij bestaat, maar pas als de
verwerking een **definitieve** eindstatus heeft (`AntwoordVerstuurd`, `GeenAntwoordNodig`,
`BuitenScope`) of `IsBeantwoord` gezet is. Staat er een niet-definitieve status, dan wordt de
bestaande rij hergebruikt en de verwerking opnieuw uitgevoerd.

**Exclusieve claim (#2107).** Het hervatten van een bestaande rij is één voorwaardelijke `UPDATE`: pogingen en
status moeten nog zijn zoals gelezen, er is niet geantwoord en er staat geen verzendpoging open. Lezen twee
invocaties dezelfde stand, dan gaat er precies één door; de andere logt alleen het id en wijzigt geen status,
label of leesstatus.

> **`IsBeantwoord` en niet `VerstuurdNaar` (#718).** De grens is een boolean zonder persoonsgegeven;
> `VerstuurdNaar` blijft alleen als terugvalpad meedoen voor rijen van vóór die migratie.
>
> **Bereik sinds #2107.** De hele rij verdwijnt na 30 dagen. Replyherkenning, de antwoordlimiet per
> gesprek en het leren van replies kijken daarom hoogstens 30 dagen terug: een reply daarna wordt als
> nieuw bericht behandeld. Een oud bericht dat opnieuw ongelezen wordt gezet, wordt niet opgehaald en
> krijgt dus geen tweede antwoord.

`planner.EmailVerwerking.Pogingen` houdt bij hoe vaak dat is gebeurd. Na drie pogingen geeft de
verwerking op: status `Fout` met de melding dat er is opgegeven, best-effort het Outlook-label
*Geen AI antwoord*, bericht als gelezen gemarkeerd, en een foutregel in de log. De coördinator
pakt het bericht daarna handmatig op via het e-maillog. Dat is nodig omdat de poll de tien **oudste** ongelezen berichten pakt —
zonder die grens zouden tien blijvend falende berichten alle nieuwe post tegenhouden en bij elke
poll opnieuw AI-kosten maken.

Een mislukte AI-classificatie krijgt dezelfde teller: het bericht blijft ongelezen (het komt de
volgende poll terug), maar er wordt wel een rij aangemaakt of een poging bijgeteld. Zonder rij was
er geen teller en kwam zo'n bericht eeuwig terug, elke keer met een nieuwe AI-call.

Bij een afgebroken AI-classificatie door een quotalimiet wordt géén poging geteld: er is dan niets
geprobeerd wat aan het bericht zelf ligt.

#### Afgebroken tussen versturen en vastleggen (#716)

De volgorde was versturen → vastleggen → als gelezen markeren, dus de grens tegen een dubbel antwoord
werd geschreven nádat de mail al weg was. Bij een harde afbreking precies daartussen (functie-time-out
van tien minuten, host-recycle, scale-in) was het antwoord verstuurd terwijl er in de database niets
van te zien was — en stuurde de volgende poll een tweede antwoord.

Daarom wordt vlak vóór de verzendpoging `VerzendPogingOpUtc` gezet, en alleen weer gewist als het
versturen **aantoonbaar** mislukt is. Wat overblijft is een ondubbelzinnig signaal:

| `VerzendPogingOpUtc` | `IsBeantwoord` | Betekenis | Volgende poll |
|---|---|---|---|
| leeg | 0 | nog niet aan versturen toe | verwerkt opnieuw |
| leeg | 0, na verzendfout | versturen is aantoonbaar mislukt | probeert opnieuw (#712) |
| **gevuld** | **0** | **verstuurd of misschien verstuurd, uitkomst onbekend** | **verstuurt niet; status `Review`** |
| gevuld of leeg | 1 | antwoord is vastgelegd | slaat over |

De onbekende uitkomst weegt zwaarder dan de pogingenteller: het is geen mislukte poging die je nog
eens mag proberen. Het bericht wordt als gelezen gemarkeerd zodat het de wachtrij niet bezet houdt, en
de coördinator ziet het met status `Review` terug in het email-log. Kan de intentie zelf niet worden
vastgelegd, dan wordt er niet verstuurd — een poging uitstellen is lichter dan een dubbel antwoord.

**Welke fouten mogen de intentie wissen? (#1133)** Tot deze fix wiste `EmailReplyPolicyService` de
intentie bij **élke** exception van de Graph-verzendaanroep — ook een time-out, annulering of
verbindingsverlies, waarbij Graph het bericht mogelijk al had geaccepteerd vóórdat de fout ontstond.
De volgende poll zag dan geen onbesliste intentie meer, en verstuurde een tweede antwoord op hetzelfde
inkomende bericht. Sinds #1133 classificeert `Planner.Shared.EmailVerzendFoutClassificatie` (puur, op
beide tiers identiek getest) elke verzendfout in twee categorieën:

| Uitkomst | Voorbeeld | Gedrag |
|---|---|---|
| **Expliciete afwijzing** | Graph-`ODataError` met status 400/401/403/404/413/422/429 — het verzoek zelf is afgewezen, er kan niets verstuurd zijn | Intentie wordt gewist, status `Fout`, volgende poll probeert opnieuw (ongewijzigd t.o.v. #712) |
| **Onbekende uitkomst** | time-out, annulering, verbindingsverlies, 5xx, 408, of een ontbrekende statuscode | Intentie blijft staan, status direct op `Review` — niet pas bij de volgende poll |

Bij een onbekende uitkomst wordt het bericht dus **meteen** (in dezelfde invocatie) op `Review` gezet
en als gelezen gemarkeerd, in plaats van te wachten tot een volgende poll de onbesliste intentie
tegenkomt via de tabel hierboven — dat mechanisme blijft als extra vangnet bestaan voor het geval de
invocatie zelf hard wordt afgebroken vóórdat deze afhandeling draait.

#### Eén leermoment per correctie (#715)

Omdat een hervatte verwerking dezelfde rij hergebruikt, draaide de correctiedetectie bij elke poging
opnieuw en leverde hetzelfde (origineel, correctie)-paar tot drie identieke leermomenten op. Die moest
de beheerder allemaal apart valideren, en meervoudig goedgekeurd woog hetzelfde voorbeeld zwaarder in
de AI-prompt dan bedoeld. De unieke combinatie (origineel, correctie) is nu de harde grens — sinds #1568 deel C op de SQL Server-tier
een gefilterde unique index `UX_ClassificatieCorrectie_Paar` (een `UNIQUE`-constraint telt `NULL`'s als
gelijk en zou twee admin-leermomenten blokkeren); de repository doet er een `IF NOT EXISTS` voor zodat de
normale herhaling geen fout oplevert.

---

## 2. Welke template wordt verstuurd?

**DB-override gaat vóór op de hardcoded tekst.** Voor vijf classificaties zoekt
`EmailTemplateService.GetTemplateAsync` eerst een actieve rij in `dbo.EmailTemplateInstellingen`
(per `ClubCode`, gecacht met TTL 5 minuten). Is die er, dan wordt die gebruikt en gelden de
hardcoded teksten hieronder niet. Zie §3a voor de keys en de placeholders.

De hardcoded teksten hieronder zijn de teksten die de code opbouwt als er géén DB-override is.
Ze zijn letterlijk uit `BerichtResponseGenerator` overgenomen.

### Classificatie: BeschikbaarheidCheck

Iemand vraagt of een datum/tijd/veld beschikbaar is.

#### Template A — Beschikbaar

**Wanneer:** Er is een veld beschikbaar op de gevraagde datum en tijd (`Beschikbaar` én een
`Toewijzing`).

> **Sinds #572 wordt deze template in de e-mailflow niet meer automatisch verstuurd.**
> Is planning mogelijk, dan gaat er geen mail uit (zie §1a) en plant de coördinator handmatig in.
> De template blijft in gebruik voor multidatum-antwoorden met gemengde uitkomst (Template D),
> voor de e-mailtester in de Admin GUI (die de reply-policy niet toepast), en als DB-override via
> `dbo.EmailTemplateInstellingen`.

```
{aanhef} {voornaam},

Op {datum} is {veld} beschikbaar om {aanvangstijd}. De wedstrijd eindigt om {eindtijd}.

[" Er zijn op deze dag nog diverse andere mogelijkheden." — bij 4 of meer vensters]
[optioneel: "Let op: {waarschuwingen}", bijv. minder lichtminuten]

{handtekening — zie §4}
```

#### Template B — Gevraagde tijd bezet, vensters beschikbaar

**Wanneer:** Niet beschikbaar, er zijn wel beschikbare vensters, én de afzender gaf een
voorkeurstijd op.

```
{aanhef} {voornaam},

Op {datum} om {aanvangstijd} is helaas geen ruimte. Beschikbare mogelijkheden:
- {veld}: beschikbaar van {van} tot {tot} [({opmerking})]
- ...

Geef een voorkeurstijd door, dan plannen we het in.
```

#### Template C — Open vraag zonder voorkeurstijd

**Wanneer:** Er zijn beschikbare vensters en de afzender gaf géén voorkeurstijd op.

```
{aanhef} {voornaam},

Op {datum} zijn de volgende mogelijkheden:
- {veld}: beschikbaar van {van} tot {tot} [({opmerking})]
- ...

Geef een voorkeurstijd door, dan plannen we het in.
```

#### Template D — Niet beschikbaar, alternatieve starttijden

**Wanneer:** Niet beschikbaar, geen vensters, maar wel alternatieve starttijden.

```
{aanhef} {voornaam},

Op {datum} [om {aanvangstijd}] is helaas geen ruimte. Alternatieven:
- {veld} om {aanvangstijd} (eindigt {eindtijd})
- ...

[optioneel: "Let op: {waarschuwingen}"]
```

#### Dagdeel in het verzoek (#1587)

Vraagt de afzender om een dagdeel ("zaterdagochtend", "'s middags"), dan vult de AI het classificatieveld
`dagdeel` (`ochtend`, `middag`, `avond` of null; `BerichtAiKern.ParseClassificatieResponse` laat elke
andere waarde vervallen). Het veld wordt **nooit afgeleid uit een aanvangstijd** en mag samen met
`aanvangsTijd` voorkomen. `BerichtPipeline.BouwBeschikbaarheidRequest` geeft het door aan
`CheckAvailabilityRequest.Dagdeel` (ook bij meerdere datums en bij een herplanverzoek met gewenste datum);
bij een herplanverzoek zonder gewenste datum gaat het mee naar `HerplanCheckRequest.Dagdeel`.

De vensters komen uit `Planner.Shared.DagdeelVenster` — de ene bron voor de grenzen, voor beide tiers:
ochtend 08:30 - 12:00, middag 12:00 - 17:00, avond 17:00 - 22:00. Bij een leeg of onbekend dagdeel blijft
het standaardvenster van de hele dag gelden.

**Besluit eigenaar: het antwoord zegt welk dagdeel is gecontroleerd en noemt geen andere dagdelen.** De
planner zet daarvoor `CheckAvailabilityResponse.GecontroleerdDagdeel` zodra de vensters daadwerkelijk binnen
het dagdeel zijn berekend (dus niet bij een onbekende datum, een teamconflict of een dag waarop niet gespeeld
wordt). `BerichtResponseGenerator` sluit dan elk antwoord met vensters, tijden of alternatieven af met:

```
Let op: we hebben alleen de ochtend (08:30 - 12:00) gecontroleerd; andere dagdelen zijn niet meegenomen in dit antwoord.
```

Is er in dat dagdeel niets vrij, dan staat dat expliciet in het antwoord (`Op {datum} in de ochtend
(08:30 - 12:00) is helaas niets beschikbaar.`), gevolgd door dezelfde zin — zonder alternatieven uit een ander
dagdeel. Bij meerdere datums staat de afsluitende zin één keer onder alle datums. Een teamconflict blijft een
dagbrede reden en noemt geen dagdeel.

**Dagdeel én exacte aanvangstijd (aanname, door de eigenaar bij te sturen).** De exacte aanvangstijd wint:

- Ligt de tijd *binnen* het dagdeel (`DagdeelVenster.ToepasbaarDagdeel`; ondergrens inclusief, bovengrens
  exclusief, dus 12:00 hoort bij de middag en 17:00 bij de avond), dan wordt de tijd exact getoetst en blijven de
  alternatieven beperkt tot het dagdeel. De "alleen dit dagdeel gecontroleerd"-claim blijft staan.
- Ligt de tijd *buiten* het dagdeel, dan vervalt het dagdeel voor deze aanvraag: er wordt dagbreed gezocht en
  `gecontroleerdDagdeel` is `null`, zodat het antwoord nooit iets beweert dat niet klopt.

**Een slot dat als binnen het dagdeel gecontroleerd wordt gepresenteerd, valt volledig binnen dat dagdeel:** start
én einde (`FindAllSlots(..., eindBinnenDagdeel: true)` en `TryExactTime(..., uiterlijkEinde)`). Een exacte tijd
binnen het dagdeel waarvan de wedstrijd na het dagdeel eindigt (bijvoorbeeld 11:30 bij 75 minuten) wordt dus niet
als exacte match toegewezen; het antwoord biedt dan alternatieven binnen het dagdeel.

**Aangepast sjabloon (`beschikbaarheid_check`).** De pipeline geeft ook bij een sjabloon-override het werkelijk
gecontroleerde dagdeel (`CheckAvailabilityResponse.GecontroleerdDagdeel`) door. `{{dagdeel}}` komt uitsluitend
daaruit en nooit uit het gevraagde dagdeel in de classificatie. Bevat het sjabloon `{{dagdeel}}` niet en is er een
dagdeel gecontroleerd, dan voegt het systeem de standaardzin ("Let op: we hebben alleen ... gecontroleerd") zelf toe
onder de sjabloontekst, vóór de voetnoot. Bij een teamconflict of vroege return (geen dagdeelcontrole) is
`{{dagdeel}}` leeg en komt er geen claim.

**Herplanverzoek met gewenste datum, niets vrij:** binnen een dagdeel gezocht staat er "Op {datum} in de ochtend
(08:30 - 12:00) is helaas niets beschikbaar" (zonder de dagbrede plannerreden); een datumfout of teamconflict
behoudt zijn eigen reden en noemt geen dagdeel.

> **Herplanverzoek zonder gewenste datum:** het dagdeel gaat mee naar de herplan-berekening, maar de
> "eerdere/latere mogelijkheden" zijn daar niet strikt tot dat dagdeel beperkt (bij "vervroegen" geldt
> alleen een ondergrens), dus dat antwoord bevat bewust géén gecontroleerd-dagdeelzin.

#### Template E — Teamconflict

**Wanneer:** Het team heeft al een wedstrijd op de gevraagde datum (`TeamConflict`). De
veldbeschikbaarheid is dan niet eens gecheckt, dus "geen veld beschikbaar" zou hier onjuist zijn.

```
{aanhef} {voornaam},

{reden}

Hierdoor kan op {datum} geen oefenwedstrijd worden ingepland.
```

#### Template F — Geen beschikbaarheid (terugvaltekst)

**Wanneer:** Geen van de bovenstaande gevallen — geen toewijzing, geen vensters, geen
alternatieven, geen teamconflict.

```
{aanhef} {voornaam},

Op {datum} is helaas geen veld beschikbaar. [{reden}]
```

#### Template G — Multi-datum

**Wanneer:** De email vraagt naar meerdere datums voor hetzelfde team (bijv. "kan het 18 of 25 mei?").

Per datum wordt dezelfde logica als Template A–F toegepast, in een eigen sectie met de datum vet.

```
{aanhef} {voornaam},

**{datum 1}:** {veld} is beschikbaar om {tijd} (eindigt {eindtijd}).

**{datum 2}:** Om {tijd} is helaas geen ruimte. Beschikbare mogelijkheden:
- {veld}: beschikbaar van {van} tot {tot}

Laat weten welke optie(s) de voorkeur hebben, dan gaan we samen met {coordinatorNaam} plannen en definitief opnemen in de planning.
```

De afsluitzin noemt de coördinator bij naam (#670). Ontbreekt `coordinatorNaam` in `dbo.AppSettings`,
dan valt de zin terug op *"…dan gaan we samen plannen en definitief opnemen in de planning."* — een
volledige, clubneutrale zin, zonder fallbacknaam in de code. De naam komt uit de instellingen van de
club waarvoor het antwoord wordt opgebouwd, niet uit de globale cache; in een dry-run voor de
democlub staat er dus de democoördinator (#677).

#### Template H — Wedstrijd al ingepland

**Wanneer:** De pipeline vindt de gevraagde wedstrijd al in het programma
(`FindMatchByOpponentAsync` op de gevraagde datum).

```
{aanhef} {voornaam},

De wedstrijd {wedstrijd} staat al ingepland op {datum} om {tijd}[ op {veld}].
```

Kunnen de wedstrijdgegevens niet worden opgehaald:

```
Er is een fout opgetreden bij het ophalen van de wedstrijdgegevens.
De coördinator neemt zo snel mogelijk contact op.
```

#### Template I — Team onbekend

**Wanneer:** Een beschikbaarheidsvraag zonder herkend eigen team, en er staat op de gevraagde datum geen
wedstrijd tegen een genoemde tegenstander (#1861). Een wedstrijd op een andere datum telt niet.

```
{aanhef} {voornaam},

Uit je bericht kunnen we niet opmaken om welk team van ons het gaat.
Laat je ons weten om welk team het gaat?
Dan controleren we de beschikbaarheid voor je.
```

Een clubsjabloon (`team_onbekend`) kan `{{tegenstander}}` nog gebruiken; de ingebouwde tekst noemt de
tegenstander niet, zodat hij ook klopt zonder tegenstander en voor een eigen begeleider.

#### Template P — Geen bruikbare datum

**Wanneer:** Er is geen geldige datum uit onderwerp, body of AI-classificatie te halen. Zonder
datum heeft een plannercheck geen zin; die zou een interne foutstring ("Ongeldige datum: .") in het
antwoord aan de afzender laten belanden.

Deze tekst loopt via de template-route (interne key `datum_onbekend`) zodat hij dezelfde
review-prefix en handtekening krijgt als de andere antwoorden. De key staat **niet** in de
Admin GUI en is dus niet via `dbo.EmailTemplateInstellingen` te overschrijven.

```
{aanhef} {voornaam},

Bedankt voor je bericht. We konden er geen concrete datum uit opmaken.
Kun je aangeven welke datum of datums je in gedachten hebt?
Dan controleren we de beschikbaarheid van onze velden voor je.
```

#### Weergaveregels bij beschikbaarheidsantwoorden

Deze regels bepalen wat de afzender wél en niet in de lijst ziet:

| Regel | Gedrag |
|---|---|
| **"einde dag"** | Een eindtijd van 21:00 of later wordt als `einde dag` weergegeven in plaats van als kloktijd (sluittijd sportpark) |
| **"diverse andere mogelijkheden"** | Deze zin verschijnt alleen bij 4 of meer beschikbare vensters |
| **Maximaal 3 alternatieven** | Alternatieve starttijden worden afgekapt op de eerste 3 |
| **Grasveld weglaten** | Het veldtype komt uit `dbo.Velden.VeldType` — niet uit het veldnummer (#705). Zijn er genoeg kunstgras-opties, dan worden grasveld-opties weggelaten — behalve een grasvenster dat in een tijdsblok valt waar geen kunstgras beschikbaar is. Is het veldtype van een veld onbekend, dan wordt dat veld nooit weggefilterd |

---

### Classificatie: HerplanVerzoek

Iemand wil een bestaande wedstrijd verplaatsen.

De deadline komt uit `herplanDeadlineDagen` in `dbo.AppSettings` (terugval: 8 dagen).

#### Template J — Te laat ingediend

**Wanneer:** Het aantal dagen tot de wedstrijd is kleiner dan `herplanDeadlineDagen`. Dit is de
enige uitkomst voor een te laat verzoek — er wordt in dat geval niet meer naar alternatieven
gezocht.

```
{aanhef} {voornaam},

De wedstrijd {wedstrijd} staat gepland op {datum} om {tijd} op {veld}. Dat is over {N} dag(en).

Volgens onze richtlijn moet een herplanverzoek minimaal {deadlineDagen} dagen voor de wedstrijd
worden ingediend. Omdat de wedstrijd al binnen die termijn valt, kunnen we het verzoek niet meer
automatisch verwerken.

De e-mail zal door de coördinator beoordeeld moeten worden.
```

Als de wedstrijd niet gevonden kan worden:

```
{aanhef} {voornaam},

Je herplanverzoek is helaas te laat ingediend. Volgens onze richtlijn moet een herplanverzoek
minimaal {deadlineDagen} dagen voor de wedstrijd worden ingediend.
```

#### Wedstrijdbepaling, voorstellen uit het teamrooster en Verzet-zonder-datum (#561, #2032)

Het herplanpad bepaalt de wedstrijd en de voorgestelde data op beide databasetiers met het teamrooster
(`docs/ARCHITECTUUR-PLANNER.md`, sectie "Teamrooster: vooranalyse vóór de beschikbaarheidscheck"). De volgorde staat in `Planner.Endpoints/Teamrooster/HerplanRoosterVerwerking.cs`; de tiers
leveren alleen de poort (`PostgresTeamRoosterPoort` / `SqlServerTeamRoosterPoort`) en hun eigen planneraanroepen.

1. **Wedstrijdbepaling.** Kandidaten zijn alle wedstrijden van het team in het seizoen van de datum uit het bericht
   die een Sportlink-wedstrijdcode hebben: thuis én uit, gepland (vanaf vandaag) of afgelast (ook zonder nieuwe datum).
   Datum en, bij meerdere kandidaten, de genoemde tegenstander versmallen de keuze (`WedstrijdBepaling`).
   - **Precies één:** doorgaan met die wedstrijd.
   - **Meerdere** (bijvoorbeeld twee wedstrijden op één dag): template `herplan_wedstrijd_onduidelijk` vraagt welke wedstrijd
     bedoeld is en noemt per kandidaat datum, tijd, thuis of uit en de tegenstander. Dit antwoord gaat ter review (zekerheidspoort).
   - **Geen:** het bestaande "geen wedstrijd gevonden" (`gevonden=false`).
2. **Deadline.** De "te laat"-controle (Template J) geldt alleen voor een wedstrijd die nog gepland staat. Een afgelaste wedstrijd
   slaat haar over (situatie *inhalen*).
3. **Zonder gewenste datum** (zowel als de tegenstander als als ons eigen team vraagt): het rooster levert hoogstens drie
   voorstelbare data in de volgorde van de pagina Teamrooster (`HaalVoorstellenOpAsync`, hoogstens 12 veldchecks; bij
   rechtstreeks verzenden, dus zonder reviewmodus, nooit voor een team met "B (standaard)"). Het venster van 8 weken en het
   zaterdagenfilter van de oude voorzet bestaan niet meer; doordeweekse data worden nooit per e-mail voorgesteld.
   - **Conceptkalender in reviewmodus** (#2045): heeft het spoor een kalender met status `concept` en staat de reviewmodus aan
     (`EmailReviewModusActief`), dan worden hoogstens drie data voorgesteld op basis van die conceptkalender (ook de
     alternatieven bij een gewenste datum). De reviewmail begint met een regel `LET OP: De KNVB-kalender van dit spoor is nog niet
     gecontroleerd ... Loop de KNVB-regels zelf na`; die regel staat nooit in de tekst aan het team, en die tekst beweert geen
     gecontroleerd KNVB-oordeel. Rechtstreeks verzenden (geen reviewmodus) stelt bij `concept` niets voor; `alleen-startdatum`
     nooit. De pagina Teamrooster blijft bij `concept` *onbekend* tonen.
   - **Andere speeldag** (#2045): speelt het team volgens Sportlink (`/teams`, reguliere competitie) op een andere dag dan de
     clubinstelling Speeldag (bijvoorbeeld vrijdag of "Week"), dan volgt `herplan_geen_voorstellen` met de reden in
     `{{reden_zin}}`, ook bij een gewenste datum (dan zonder alternatieven): het rooster zou de verkeerde dag tonen. Een lege of
     onbekende speeldag telt niet als andere dag. Pagina en e-mail volgen dezelfde regel (`TeamSpeeldag`).
   - **De KNVB plant opnieuw in** (`herplan_knvb_plant_opnieuw`): geen data.
   - **Voorstellen gevonden** (`herplan_voorstellen`): per datum veld en starttijd (bij een uitwedstrijd "de thuisclub bevestigt
     veld en tijd"), het benodigde akkoord in gewone taal, "de oefenwedstrijd van het team moet dan wijken" waar dat geldt en de
     zin dat de tegenstander nog akkoord moet geven.
   - **Niets voorstelbaar** (`herplan_geen_voorstellen`): "we kunnen op dit moment nog geen datum automatisch voorstellen en komen
     erop terug"; nooit ongecontroleerde data. Dit is ook de uitkomst als de KNVB-kalender of de regels van het seizoen nog niet
     gecontroleerd zijn.
   - Alleen als het rooster of het seizoen ontbreekt valt het pad terug op de herplancheck van de bestaande planner (Template L).
4. **Met gewenste datum** (Template K): eerst beoordeelt het rooster die ene datum, met dezelfde regels als een rij van het
   raster (bezetting, dekking en publicatie, KNVB-oordeel, wie beslist).
   - Plant de KNVB de wedstrijd opnieuw in (afgelaste competitiewedstrijd in categorie A), dan volgt het antwoord "De KNVB plant
     deze wedstrijd opnieuw in", zonder datums en zonder veldsuggestie.
   - Alleen als de datum vrij is, de KNVB-regels hem toestaan, de clubs zelf beslissen en er (bij een thuiswedstrijd) een veld met
     starttijd is, noemt het antwoord die mogelijkheid positief.
   - In alle andere gevallen (bezet, programma nog niet gepubliceerd of niet volledig opgehaald, KNVB-oordeel onbekend of
     past niet) zegt het antwoord dat de datum nog niet bevestigd kan worden, zonder de veldbeschikbaarheid als voorstel te
     presenteren (vlag `roosterGewensteDatum`, met de reden). Daaronder staan hoogstens drie voorstelbare alternatieven.
   - Bij een uitwedstrijd wordt geen eigen veld gecontroleerd: het antwoord noemt het KNVB-oordeel en "de thuisclub bevestigt
     veld en tijd".
5. **Reviewmodus.** De mail aan de beoordelaar noemt het team en de wedstrijd en zegt dat de club het kan nakijken op de pagina
   "Teamrooster"; er staat geen link in, want er is geen instelling met het adres van de app.

**KNVB-bijlage en BCC (#561).** Zoals voorheen gaat de KNVB-speeldagenkalender-PDF als bijlage mee, met de begeleiding van ons
eigen team in BCC, alleen als het verzoek namens de tegenstander komt, geen gewenste datum noemt en de configuratie klopt:

| Instelling | Betekenis | Gedrag als leeg/uit |
|---|---|---|
| `KnvbStandaardRegio` | KNVB-regio van deze club (West/Noord/Oost/Zuid/Landelijk/LandelijkJeugd) | Geen waarde ingesteld → geen bijlage |
| `KnvbPdfBijlageIngeschakeld` | Bijlage aan/uit (standaard aan) | Uit → geen bijlage |

Ontbreekt het huidige seizoen in `dbo.ClubSeason`, dan gaat er ook geen bijlage mee. Er wordt nooit een regio of seizoen gegokt.
Het antwoord zelf is in al deze gevallen een rooster-antwoord (hierboven), geen aparte voorzet met vrije zaterdagen meer; de oude
template `verzet_zonder_datum` wordt door de verwerker niet meer gekozen maar blijft in de catalogus staan voor bestaande overrides.

#### Template K — Gewenste datum opgegeven

**Wanneer:** De afzender vraagt expliciet om een specifieke nieuwe datum (bijv. "kan het op 25 mei?")
en het verzoek is op tijd.

```
{aanhef} {voornaam},

De wedstrijd {wedstrijd} staat momenteel gepland op {datum} om {tijd} op {veld}.

Op {gewensteDatum} zijn de volgende mogelijkheden:
- {veld}: beschikbaar van {van} tot {tot}
- ...
```

Varianten op de laatste alinea, afhankelijk van de plannerrespons:

| Uitkomst | Tekst |
|---|---|
| Niet beschikbaar | `Helaas is er op {gewensteDatum} geen ruimte beschikbaar.` [+ `{reden}`] |
| Vensters beschikbaar | `Op {gewensteDatum} zijn de volgende mogelijkheden:` + lijst |
| Eén toewijzing | `Op {gewensteDatum} is {veld} beschikbaar om {tijd} (eindigt {eindtijd}).` |
| Beschikbaar zonder details | `Op {gewensteDatum} is er ruimte beschikbaar.` |
| Wedstrijd niet gevonden | `Er is geen wedstrijd gevonden voor {team} op {datum}.` |

#### Template L — Alternatieven op de huidige speeldag

**Wanneer:** Alleen nog als terugval (#2032): geen gewenste datum opgegeven en het teamrooster is niet beschikbaar (geen
seizoen); de processor zoekt dan eerdere en latere mogelijkheden op dezelfde speeldag. Normaal geeft een verzoek zonder gewenste
datum een van de rooster-antwoorden hierboven.

Alternatieven die minder dan 30 minuten van de huidige aanvangstijd afwijken vallen af — anders
krijgt de afzender "alternatieven" die praktisch hetzelfde tijdstip zijn. Per richting worden
maximaal 3 opties getoond.

Richtingdetectie op basis van trefwoorden in onderwerp + body:

| Trefwoorden in de tekst | Richting |
|---|---|
| `vervroeg`, `eerder`, `naar voren` (en geen van de andere groep) | vervroegen |
| `verlaat`, `verlat`, ` later`, `naar achter` (en geen van de andere groep) | verlaten |
| Geen trefwoorden, of trefwoorden uit **beide** groepen | beide richtingen |

```
{aanhef} {voornaam},

De wedstrijd {wedstrijd} staat gepland op {datum} om {tijd} op {veld}.

Eerdere mogelijkheden:
- {veld} om {tijd} (eindigt {eindtijd})
- ...

Latere mogelijkheden:
- {veld} om {tijd} (eindigt {eindtijd})
- ...

Laat weten welke optie de voorkeur heeft.
```

Drie terugvalvarianten:

| Situatie | Tekst |
|---|---|
| Wedstrijd niet gevonden | `Er is geen wedstrijd gevonden voor {team} op {datum}. Controleer de teamnaam en datum en probeer het opnieuw.` |
| Geen alternatieven uit de planner | `De wedstrijd {wedstrijd} op {datum} om {tijd} op {veld} kan helaas niet verplaatst worden. Er zijn geen alternatieven beschikbaar.` |
| Alle alternatieven binnen 30 minuten weggefilterd | `... Het is een volle wedstrijddag en er zijn helaas geen zinvolle alternatieven beschikbaar.` |

**KNVB-notitie.** Heeft de AI-classificatie een `knvbNotitie` opgeleverd, dan wordt aan elk
herplanantwoord toegevoegd:

```
Let op: {knvbNotitie} Zie ook: https://www.knvb.nl/assist-wedstrijdsecretarissen/veldvoetbal/regelen-dagelijkse-praktijk/verplaatsen-van-wedstrijden
```

#### Interne notificatie naar de teamleider (#66)

Naast het antwoord aan de afzender gaat er bij een herplanverzoek een **aparte interne mail** naar
de teamleider uit `avg.Teambegeleiding`, mits team en datum bekend zijn en het antwoord aan de
afzender daadwerkelijk verstuurd is. Is er geen teamleider gevonden, dan wordt dit stil
overgeslagen (alleen een logregel).

```
Onderwerp: Herplanverzoek ontvangen voor {team} op {datum}

Hoi {naam},

Er is een herplanverzoek ontvangen voor {team} op {datum}.

De coördinator heeft automatisch gereageerd op dit verzoek. Je hoeft zelf geen actie te
ondernemen, maar we willen je op de hoogte houden.

Als je vragen hebt over dit herplanverzoek, neem dan contact op met de veldplanner.

Met vriendelijke groet,
{plannerAfzenderNaam}
```

---

### Classificatie: TeamContactOpvragen

Iemand vraagt wie de trainer, coach, begeleider of teamleider van een team is.

#### Template M — Auto-reply "doorgestuurd"

**Wanneer:** Alleen na duurzaam bevestigde doorsturing. Contactgegevens worden nooit gedeeld met de vraagsteller.

> **Afzender van een e-mail versus ingelogde gebruiker.** "Nooit gedeeld" geldt voor wie de club mailt: de
> auto-reply noemt geen naam, adres of telefoonnummer van een begeleider. Ingelogde gebruikers van de
> beheertoepassing (rol `admin` of `user`) zien die gegevens wél op het scherm *Teambegeleiding*
> ([BEHEERDER-HANDLEIDING.md](BEHEERDER-HANDLEIDING.md) §10); elke opvraging daar komt in het inzagelog
> `avg.TeambegeleidingInzageLog` (#1701).

```
{aanhef} {voornaam},

Uw vraag over de begeleiding van {team} is doorgestuurd. De begeleider neemt rechtstreeks
contact met u op. Contactgegevens worden niet gedeeld conform AVG.
```

Is er geen teamnaam bekend, dan staat er "de begeleiding van het opgegeven team".

#### Doorsturen naar de coach (#168)

**Vóór** de auto-reply hierboven wordt de oorspronkelijke vraag maximaal eenmaal doorgestuurd.
Nieuwe verwerkingsrijen starten met `TeamContactDoorstuurStatus = NietGestart`; de claim wordt
atomair `Bezig`. Oude rijen met `NULL` hebben een onbekende uitkomst en zijn niet claimbaar.
Na Graph-acceptatie moet `Geaccepteerd` duurzaam zijn opgeslagen voordat de reply mag volgen.
Is er geen coach gevonden in `avg.Teambegeleiding`, dan wordt `NietVerstuurd` opgeslagen en gaat
de vraag ter review. Bij een onbesliste uitkomst of opslagfout blijft de uitkomst onbekend en
vindt geen automatische herhaling plaats. Het reviewvoorstel bevestigt daarom geen doorsturing.

| Veld | Waarde |
|---|---|
| **Aan** | De coach/teamleider uit `avg.Teambegeleiding` |
| **Reply-To** | De oorspronkelijke afzender als het één geschikt adres is; anders ontbreekt Reply-To en vraagt de berichttekst om handmatige controle van het contactkanaal |
| **BCC** | De **veldplanner** (`plannerEmailAdres` in `dbo.AppSettings`) als AVG-audit-kopie |
| **Onderwerp** | `[{team}] vraag van {afzenderNaam}` |

> **Ontbreekt `plannerEmailAdres`**, dan wordt de vraag alsnog doorgestuurd, maar **zonder**
> BCC-audit-kopie, met een waarschuwing in de log. De audit-kopie is een AVG-maatregel, geen
> nice-to-have: vul dit adres in bij Instellingen. Dit stond eerder op de sleutel `coordinatorEmail`
> — die bestaat niet in `dbo.AppSettings`, waardoor de kopie nooit uitging terwijl code én
> documentatie dat wel beloofden (#712).

> **Te onderscheiden van de handmatige doorstuur-actie op `/teambegeleiding` (#765).** Een beheerder
> kan via het bewerkbare "Email Aan"-veld zelf de ontvangers van een doorstuur-mail opgeven — dat is
> een losse, door de gebruiker geïnitieerde actie (`AdminTeambegeleidingFunction.Doorsturen`), niet
> deze AI-classificatiestap. Beide schrijven wel naar dezelfde tabel `planner.EmailVerwerking`: de
> automatische pipeline met `VerzoekType = TeamContactOpvragen`, de handmatige actie met
> `VerzoekType = TeambegeleidingDoorsturen` (een synthetische audit-rij, geen echt inkomend bericht —
> `MessageId` is gegenereerd, niet afkomstig van Graph). Filter op `VerzoekType` om de twee in de
> Email-log uit elkaar te houden.
>
> **Wat er van een handmatige doorstuur-actie bewaard blijft — twee sporen.**
> 1. **De audit-rij** in `planner.EmailVerwerking`: het e-mailadres van de aanvrager (`Afzender`), alle
>    ontvangers (`VerstuurdNaar`), het team in het vaste onderwerp `[team] Vraag doorgestuurd` en het tijdstip.
>    **Niet** de berichttekst en niet het onderwerp dat de aanvrager typte. Termijn: na 30 dagen verwijderd,
>    net als elke andere rij in deze tabel (#2107; SECURITY.md, Laag 6).
> 2. **De BCC-kopie** van het volledige bericht aan het *Planner e-mailadres* (`plannerEmailAdres`), net als
>    bij de automatische doorsturing hierboven. Die staat in de mailbox van de coördinator; de bewaartermijnen
>    van de applicatie gelden daar niet.

---

### Classificatie: Bevestiging

#### Template N — Bevestiging ontvangen

**Wanneer:** De afzender bevestigt een eerder voorstel ("ja", "akkoord", "dat is goed", etc.).
Er wordt geen plannercheck uitgevoerd.

```
{aanhef} {voornaam},

Bedankt voor je bevestiging. Het verzoek is geregistreerd en wordt door de coördinator verwerkt.
```

---

### Classificatie: BuitenScope

#### Template O — Handmatige afhandeling

**Wanneer:** Deze tekst wordt in de e-mailflow **niet** verstuurd: een BuitenScope-bericht krijgt
alleen het Outlook-label (§1b). De tekst is bereikbaar via de e-mailtester in de Admin GUI en via
een DB-override op de key `buiten_scope`.

```
{aanhef} {voornaam},

Bedankt voor je bericht. Dit verzoek vereist handmatige afhandeling en is ter beoordeling bij
de coördinator neergelegd.
```

---

### Fout tijdens verwerking — géén e-mail

Treedt er een onverwachte fout op tijdens classificatie of plannerverwerking, dan krijgt de
afzender **geen** bericht. De verwerking legt vast:

- status `Fout` in `planner.EmailVerwerking`, met een gesaniteerde foutmelding (e-mailadressen
  verwijderd, afgekapt op 1000 tekens)
- een foutregel in de log met alleen het `MessageId` — nooit onderwerp, adres of body (AVG #210)
- het bericht blijft **ongelezen** en komt de volgende poll terug (zie §1d, max 3 pogingen). Na
  de derde mislukte poging krijgt het de status `Fout`, wordt *Geen AI antwoord* best-effort als
  Outlook-label gezet en wordt het bericht als gelezen gemarkeerd; de coördinator volgt het op via
  het e-maillog.

> `BerichtResponseGenerator.BouwFoutAntwoord` bestaat wel, maar wordt door geen enkele
> productiecode aangeroepen. Een eerdere versie van dit document beschreef die tekst als
> "Template K — Technische fout" die naar de afzender ging; dat gebeurt niet (#708).

**Twee uitzonderingen die wél mail versturen — naar de eigen mailbox, niet naar de afzender:**

| Situatie | Mail |
|---|---|
| Database niet bereikbaar | Eenmalige noodmail "URGENT: Database niet bereikbaar — email-processor gepauzeerd". Herhaalt niet tot de database weer bereikbaar is |
| OpenAI-quota overschreden | Noodmail "URGENT: OpenAI quota overschreden"; maximaal één keer per 24 uur |

Beide noodmails bevatten een gecategoriseerde foutomschrijving, nooit de ruwe exception-tekst
(#425).

**Throttle-registratie is persistent, niet in-memory (#831).** Vóór #831 stond "is de noodmail al
verstuurd" in een `static`/`volatile` veld op `EmailProcessorFunction` — procesgeheugen dat bij een
cold start van de Consumption-plan-worker terugvalt naar de default. Tijdens de 5+ dagen durende
database-uitval van 25-30 augustus 2026 (#799/#808) is hierdoor geen enkele noodmail aangekomen.
De registratie staat nu in `INoodmailThrottleStore` (Azure Table Storage via de bestaande
`AzureWebJobsStorage`-opslagaccount — geen SQL, want de meest waarschijnlijke aanleiding om een
noodmail te versturen ís dat de SQL-database onbereikbaar is) en overleeft dus een herstart.

**De database-noodmail hangt bovendien niet meer uitsluitend af van inkomende e-mail.** De
bestaande check in fase 2 van `EmailProcessorFunction` wordt alleen bereikt als er e-mail is die
daar terechtkomt — komt er tijdens een uitval geen (of alleen buiten-scope) e-mail binnen, dan werd
de databaseverbinding nooit geprobeerd en de uitval dus ook nooit gedetecteerd. Dit bleek de
eigenlijke oorzaak van de stilte in augustus 2026. `DatabaseUitvalMonitorFunction`
(`FunctionApp/Monitoring/`) draait daarom onafhankelijk, standaard 1x per dag
(vaste cron in code, #1718), en leest de status rechtstreeks via de Azure Management API
(géén databaseverbinding, dus niet zelf slachtoffer van dezelfde storing). Optioneel: zonder de
vier env vars `AzureSubscriptionId`/`AzureResourceGroupName`/`AzureSqlServerName`/
`AzureSqlDatabaseName` slaat deze functie zichzelf over — zie
[docs/MONITORING.md](MONITORING.md#onafhankelijke-database-uitvalmonitor-831) voor de configuratie
en de vereiste (gratis) Reader-roltoewijzing.

> **Beide tiers hebben deze monitor sinds #1268.** De beslisregels staan gedeeld in
> `Planner.Shared/Monitoring/DatabaseUitvalCore.cs` — inclusief de throttle-sleutel
> `database-noodmail`, die dezelfde is als die van de noodmail hierboven: welk pad ook het eerst
> meldt, onderdrukt de ander voor diezelfde uitval.
>
> Wat per tier verschilt is uitsluitend de statusbron, en dat verschil is inherent. De SQL
> Server-tier bevraagt een `Microsoft.Sql/servers/...`-resource via ARM en krijgt daar ook een
> `pausedDate` bij. Voor een beheerde Postgres-omgeving bestaat die resource niet en levert de
> management-API geen uitvaltijdstip; `PostgresDatabaseStatusReader` gebruikt daarom de
> control-plane van die omgeving als hij geconfigureerd is, en anders een verbindingsprobe — met de
> eerste eigen waarneming als (expliciet als ondergrens gemelde) starttijd. Zie
> [docs/MONITORING.md](MONITORING.md) → "Uitvalmonitor op de Postgres-tier" voor wat elk pad wél en
> niet kan vaststellen.
>
> Wat er op de Postgres-tier daarnaast dagelijks draait, is `.github/workflows/supabase-advisors.yml`
> (#1221): een read-only ophaling van de Supabase Security- en Performance Advisor. Dat houdt het
> project tegelijk actief en voorkomt automatisch pauzeren na zeven dagen inactiviteit, maar het is
> geen uptime-monitor.

---

## 3. Overzichtstabel — alle templates

| # | Classificatie | Situatie | Opbouwmethode |
|---|---|---|---|
| A | BeschikbaarheidCheck | Veld beschikbaar op gevraagde tijd | `BouwBeschikbaarheidAntwoord` |
| B | BeschikbaarheidCheck | Gevraagde tijd bezet, vensters beschikbaar | `BouwBeschikbaarheidAntwoord` |
| C | BeschikbaarheidCheck | Open vraag zonder voorkeurstijd | `BouwBeschikbaarheidAntwoord` |
| D | BeschikbaarheidCheck | Niet beschikbaar, alternatieve starttijden | `BouwBeschikbaarheidAntwoord` |
| E | BeschikbaarheidCheck | Team heeft al een wedstrijd op die datum | `BouwBeschikbaarheidAntwoord` |
| F | BeschikbaarheidCheck | Geen beschikbaarheid (terugvaltekst) | `BouwBeschikbaarheidAntwoord` |
| G | BeschikbaarheidCheck | Meerdere datums gevraagd (zelfde team) | `BouwMultiDatumBeschikbaarheidAntwoord` |
| H | BeschikbaarheidCheck | Wedstrijd staat al ingepland | `BouwWedstrijdAlIngeplandAntwoord` |
| I | BeschikbaarheidCheck | Tegenstander niet in het programma te vinden | `BouwTeamOnbekendAntwoord` |
| P | BeschikbaarheidCheck | Geen bruikbare datum in het bericht | interne template `datum_onbekend` |
| J | HerplanVerzoek | Verzoek te laat ingediend | `BouwHerplanTeLaatAntwoord` |
| Q | HerplanVerzoek | Geen gewenste datum: voorstellen uit het teamrooster, KNVB plant opnieuw in, niets voorstelbaar of vraag welke wedstrijd (#2032) | `herplan_voorstellen`, `herplan_knvb_plant_opnieuw`, `herplan_geen_voorstellen`, `herplan_wedstrijd_onduidelijk` (catalogus) |
| K | HerplanVerzoek | Gewenste herplandatum opgegeven | `BouwHerplanGewensteDatumAntwoord` |
| L | HerplanVerzoek | Geen gewenste datum, alternatieven gezocht | `BouwHerplanAntwoord` |
| M | TeamContactOpvragen | "Wie is de trainer/coach van [team]?" | `BouwTeamContactAutoReply` |
| N | Bevestiging | Afzender bevestigt eerder voorstel | `BouwBevestigingAntwoord` |
| O | BuitenScope | Alleen via e-mailtester of DB-override | `BouwBuitenScopeAntwoord` |
| — | BuitenScope | E-mailflow: geen antwoord, label "Geen AI antwoord" | — |
| — | (alle) | Technische fout: geen e-mail, status `Fout` | — |

### 3a. Wat is via de Admin GUI aanpasbaar?

**Admin GUI → E-mailtemplates** (`/email-templates`). Een template die je daar aanmaakt en op
`Actief` zet, vervangt de volledige hardcoded tekst voor die classificatie. Templates zijn
per club opgeslagen (`ClubCode` in `dbo.EmailTemplateInstellingen`).

Sinds #1780 heeft **elk** antwoord een eigen template-key (zestien in totaal). De sleutels, de uitleg,
de extra placeholders en de standaardtekst die het formulier voorinvult staan op één plek:
`Planner.Shared/Email/AntwoordSjabloonCatalogus.cs`. Die catalogus wordt ook in de Admin GUI
gecompileerd (gelinkt bronbestand), dus de keuzelijst en deze verwerker kunnen niet uiteenlopen.

| Template-key | Vervangt | Extra placeholders |
|---|---|---|
| `beschikbaarheid_check` | Template A–F (het standaardgeval, als geen van de takken hieronder geldt) | — |
| `wedstrijd_al_ingepland` | Template H | `wedstrijd`, `wedstrijd_datum`, `wedstrijd_aanvangstijd`, `wedstrijd_veld` |
| `team_onbekend` | Template I | — (`{{tegenstander}}` is de tegenstander uit het plannerresponse) |
| `datum_onbekend` | Template P | — |
| `multi_datum` | Template G | `overzicht` |
| `herplan_verzoek` | Template L (het algemene vangnet) | `wedstrijd`, `wedstrijd_datum`, `wedstrijd_aanvangstijd`, `wedstrijd_veld` |
| `herplan_te_laat` | Template J | wedstrijdgegevens (zie hierboven), `deadline_dagen`, `dagen_tot_wedstrijd` |
| `verzet_zonder_datum` | Verzet zonder datum van de tegenstander (voorzet met vrije zaterdagen) | wedstrijdgegevens, `vrije_zaterdagen`, `bijlage_zin` |
| `herplan_gewenste_datum` | Template K | wedstrijdgegevens, `gewenste_datum`, `mogelijkheden` |
| `herplan_wedstrijd_onduidelijk` | Vraag welke wedstrijd bedoeld is (#2032) | `kandidaten` |
| `herplan_knvb_plant_opnieuw` | De KNVB plant de wedstrijd opnieuw in (#2032) | wedstrijdgegevens, `bijlage_zin` |
| `herplan_voorstellen` | Hoogstens drie voorgestelde data uit het teamrooster (#2032) | wedstrijdgegevens, `voorstellen`, `bijlage_zin` |
| `herplan_geen_voorstellen` | Nog geen datum automatisch voor te stellen (#2032) | wedstrijdgegevens, `bijlage_zin` |
| `bevestiging` | Template N | — |
| `team_contact_opvragen` | Template M | — |
| `buiten_scope` | Template O | — |

> **Volgorde:** de takken blijven in dezelfde volgorde gekozen als het ingebouwde antwoord (de eerste
> vlag in het plannerresponse die waar is, wint); pas daarna wordt voor de gekozen tak het
> databasesjabloon opgehaald. Een override op `beschikbaarheid_check` of `herplan_verzoek` raakt dus
> nog steeds alleen het standaardgeval; voor de bijzondere gevallen heeft elk een eigen sleutel.
>
> **Wedstrijd nodig.** Bij `wedstrijd_al_ingepland`, `herplan_te_laat`, `verzet_zonder_datum` en
> `herplan_gewenste_datum` (en de vier teamrooster-sjablonen `herplan_*`) geldt het sjabloon alleen als de wedstrijd bekend is. Anders blijft
> het ingebouwde antwoord staan dat uitlegt dat er geen wedstrijd is gevonden; de wedstrijdplaceholders
> zouden anders leeg in de mail staan.
>
> **Zekerheidspoort.** `team_onbekend`, `datum_onbekend` en `herplan_wedstrijd_onduidelijk` vragen de afzender om informatie en gaan
> standaard eerst ter review (§1e), ook met een eigen tekst: de poort beoordeelt de situatie, niet de tekst.
>
> **Gevolg van een eigen tekst.** Een sjabloon is vaste tekst met placeholders. `beschikbaarheid_check`
> en `herplan_verzoek` hebben geen placeholder voor de lijst met tijden of alternatieven; ook de KNVB-aanvulling bij een gewenste
> datum (oordeel en alternatieven, #2032) wordt aan elk antwoord op die mail toegevoegd en zit dus niet in het sjabloon; wie ze
> overschrijft, laat die lijst uit het antwoord weg.

**Ondersteunde placeholders — dit is de volledige lijst.** Alles wat de code invult zit in
`BerichtAntwoordGenerator.BouwAangepasteAntwoord` (de basisset hieronder) en in
`BerichtAntwoordGenerator.Sjabloon.cs` (de extra placeholders per sleutel uit de tabel hierboven); een
placeholder die daar niet in staat blijft letterlijk in de mail staan. De Admin GUI toont per sleutel
de basisset plus de eigen placeholders onder het body-veld.

| Placeholder | Inhoud |
|---|---|
| `{{aanhef}}` | Tijdsgebonden aanhef: Goedemorgen / Goedemiddag / Goedenavond |
| `{{voornaam}}` | Eerste woord van de afzendernaam (leeg als die ontbreekt) |
| `{{datum}}` | De datum uit de classificatie, als `dinsdag 26 mei 2026` |
| `{{team}}` | Genormaliseerde teamnaam uit de classificatie |
| `{{tegenstander}}` | Tegenstander uit de classificatie |
| `{{aanvangstijd}}` | Gevraagde aanvangstijd uit de classificatie |
| `{{dagdeel}}` | Het werkelijk gecontroleerde dagdeel met venster, bijvoorbeeld `de ochtend (08:30 - 12:00)`; leeg als er geen dagdeel is gecontroleerd (#1587) |
| `{{coordinator}}` | Naam van de coördinator uit de clubinstellingen; leeg als die niet is ingesteld (#1780) |

Substitutie is case-insensitief; een niet-gevulde waarde wordt een lege string. Ook het veld
**Onderwerp** ondersteunt deze placeholders. Blijft het onderwerp leeg, dan wordt het
`Re: {origineel onderwerp}`.

> **Deze lijst is uitputtend.** Een eerdere versie van dit document noemde een template
> `HerplanInOverleg` met BCC naar begeleiders en de placeholders `{{wedstrijd}}`, `{{tijd}}`,
> `{{veld}}`, `{{deadlineDagen}}`, `{{dagenTotWedstrijd}}`, `{{alternatieven}}` en
> `{{bccOpmerking}}`. Op dat moment bestond geen daarvan: niet de template-key, niet de BCC-logica en
> niet één van die zeven placeholders (#708). Sinds #1780 bestaan `{{wedstrijd}}`, `{{deadline_dagen}}`
> en `{{dagen_tot_wedstrijd}}` wél, maar alleen bij de sleutels uit de tabel hierboven en met die
> snake_case-namen; `HerplanInOverleg`, de BCC-logica en de overige namen bestaan nog steeds niet.
> Er is ook geen pad in de code dat bij een te laat herplanverzoek alsnog alternatieven zoekt — een
> te laat verzoek levert altijd Template J.
>
> Ook `Template L — Leeftijdscategorie of teamnaam onbekend` uit die versie bestaat niet: er is geen
> tekst die ontbrekende velden opsomt. Ontbreekt alleen de datum, dan volgt Template P; ontbreekt de
> leeftijdscategorie of teamnaam, dan gaat het verzoek gewoon naar de planner en komt de uitkomst
> daarvan in het antwoord terecht.

### 3b. Statussen in `planner.EmailVerwerking`

De `Status`-kolom bevat de naam van een `EmailStatus`-waarde. De enum staat sinds #1716 (slice 5)
één keer in `Planner.Shared/Email/EmailStatus.cs`, voor beide tiers; `BerichtDomeinTypenTests`
bewaakt namen en volgorde. De acht waarden:

| Status | Betekenis | Definitief? |
|---|---|---|
| `Ontvangen` | Rij aangemaakt, verwerking nog niet begonnen | Nee |
| `Geclassificeerd` | AI-classificatie vastgelegd | Nee |
| `Verwerkt` | Plannerlogica gedraaid, nog geen antwoordbesluit | Nee |
| `AntwoordVerstuurd` | Antwoord de deur uit; `IsBeantwoord` = 1 | **Ja** |
| `Review` | Voorstel opgeslagen in `AntwoordEmail`, niets verstuurd — review-mode, onbekende verzenduitkomst (#716, #1133) of door de zekerheidspoort tegengehouden (§1e, #1568) | Nee |
| `Fout` | Verwerking mislukt of opgegeven na 3 pogingen | Nee |
| `BuitenScope` | Buiten scope bevonden ná herclassificatie, of in fase 1 afgevallen en alleen geregistreerd (§1c, `Pogingen` = 0) | **Ja**; een alleen geregistreerde rij mag alsnog verwerkt worden |
| `GeenAntwoordNodig` | Bewust geen antwoord: planning is mogelijk (#572) | **Ja** |

"Definitief" bepaalt of een volgende poll het bericht overslaat (§1d). `IsBeantwoord` is daarbij óók
leidend: staat die op 1, dan wordt er nooit een tweede antwoord gestuurd, ongeacht de status.
Elke rij verdwijnt na 30 dagen (#2107); het ontvangstfilter uit §1c voorkomt dat een ouder bericht
daarna opnieuw wordt verwerkt.

---

### 3c. Beslissingstrace (#1568)

Een mail kan een antwoord krijgen dat "verkeerd" voelt (bijvoorbeeld het sjabloon `teamOnbekend`
bij een oefenwedstrijd tussen twee teams in een niet-herkende schrijfwijze) zonder dat zichtbaar is
*waarom*. De beslissingstrace legt de keuzes van de pipeline vast als geordende stappen.

**Deel A: in-memory model, instrumentatie, e-mailtester. Deel B: opslag (30 dagen), endpoint en
weergave per e-maillog-regel (zie "Opslag" hieronder).**

| Onderdeel | Plek |
|---|---|
| Model, builder, JSON, sanitize | `Planner.Shared/Email/Trace/` (`BeslissingsTrace`, `TraceBuilder`) |
| Zekerheidsoordeel (pure functie) | `ZekerheidsBeoordeling.Beoordeel` |
| Instrumentatie | `BerichtPipeline.VerwerkMetPlannerAsync` en `BouwTemplateAntwoord` op beide tiers: optionele parameter `TraceBuilder? trace = null` (zonder trace gedraagt alles zich als voorheen) |
| Weergave | e-mailtester: `trace` in de respons van `POST /api/test/email` en de lijst in `/email-tester` |
| Eindoordeel van de tester (#1583) | `Planner.Shared/Email/Trace/TesterEindoordeel.cs` (tekst en beslislogica, beide tiers) en `EmailTestEndpointCore.Antwoord` (`Planner.Endpoints`): zelfde volgorde als productie — eerst het reply-beleid, dan `ZekerheidsPoort.Bepaal` met de *actuele* clubinstelling `ZekerheidspoortActief` (per tier gelezen via `ZekerheidspoortInstelling`). Volgorde: reviewmodus (`EmailReviewModusActief`, gelezen uit de clubrij met `EmailVerwerkingsInstellingenLezer`), reply-beleid, poort. Respons-veld `eindoordeel`; de poortstap staat alleen in de trace als het reply-beleid een antwoord toestaat, zoals in productie. De tester blijft een dry-run |

**Stappen** (stabiele codes, in volgorde): `classificatie` (type, welke velden aanwezig ja/nee),
`team-herkenning`, `tegenstander-herkenning`, `team-wissel`, `opponent-pad` (#1139: tak en of een
wedstrijd is gevonden; sinds #1861 alleen `opponent-op-datum` of `niet-gevonden`), `opponent-team-herkenning`
(alleen nog in oudere traces), `datum`, `speelduur` (#1861: alleen als de speelduur onbekend is), `tak`
(plannerresponse-vlag),
`sjabloon` (database-override of ingebouwd, met sleutel) en `eindoordeel`. Elke stap heeft een
zekerheid (`Zeker`, `Onzeker`, `Mislukt`).

**Twee vormen van dezelfde trace (Codex R1-F1).** De *transiënte* trace (respons van de e-mailtester) loopt door
`TraceBuilder.Saneer` (control-chars weg, e-mailadressen en cijferreeksen van negen of meer cijfers gemaskeerd,
afgekapt op 80 tekens) en toont ook de ruwe teamschrijfwijze die de AI uit de mail haalde: de beheerder typte die
mail zelf en niets wordt opgeslagen. De *bewaarde* trace is `BeslissingsTrace.VoorOpslag()`
(`Planner.Shared/Email/Trace/TraceOpslagProjectie.cs`): een allowlist per stapcode met een strikte waardevorm.
Alles wat AI-vrije tekst kan bevatten valt af; een onbekende sleutel of stapcode wordt weggelaten.

Toegestane detailsleutels per stapcode in de bewaarde trace:

| Stapcode | Bewaarde details |
|---|---|
| `classificatie` | `type`, `teamVereist`, `teamGenoemd`, `tegenstanderGenoemd`, `aantalDatums`, `tijdGenoemd` |
| `leermomenten` | `aantal` |
| `team-herkenning`, `tegenstander-herkenning`, `opponent-team-herkenning` | `bron`, `confidence`, `aantalKandidaten`, `kandidaten` (clubteams), `canoniekeNaam`, `vorm`, `reden` (alleen `geen clubcode`) |
| `team-wissel` | `team` (canoniek), `tegenstanderVorm` |
| `begeleiding-afzender` | aantal teams (`0`, `1`, `meer`), `bron` (`MeerdereKandidaten`), of het genoemde team afwijkt (`ja`), `reden` (alleen de vaste redenen voor overslaan) |
| `opponent-pad` | `tak`, `wedstrijdGevonden` |
| `speelduur` | `categorieGenoemd` (ja/nee; nooit de categorietekst zelf) |
| `datum` | `aantalDatums`, `datums` (alleen `yyyy-MM-dd`) |
| `tak` | `plannerResponseVlag`, `reden` (alleen de vaste redenen: buiten scope, antwoordlimiet, bevestiging op ons antwoord, automatische afzender, uitgesloten adres) |
| `herplan-uitkomst` | `uitkomst`, `wedstrijdGevonden`, `datumAanwezig`, `sjabloon` |
| `sjabloon` | `sjabloon`, `bron` |
| `eindoordeel`, `zekerheidspoort` | `redenen` (opnieuw afgeleid uit de bewaarde stappen), `poortActief` |
| `verwerking-fout` | geen |

`vorm` en `tegenstanderVorm` zijn vormkenmerken zonder tekst (`6 tekens: letters+cijfers+streepje`). De
niet-herkende teamtekst zelf staat alleen in de wachtrij met begrensde retentie (§3d). Een test bewaakt dat elke
code in `TraceCodes` een allowlist-regel heeft.

**Zekerheidsoordeel.** `ZekerheidsBeoordeling` markeert een resultaat als onzeker bij: een verzoektype
dat een team nodig heeft (beschikbaarheid, herplannen) zonder herkend team (ook bij
`MeerdereKandidaten`) en zonder wedstrijd via de tegenstander op de gevraagde datum; een opponent-pad
zonder wedstrijd; een herkend team zonder bekende speelduur (stap `speelduur`, #1861); een herplanverzoek zonder gevonden wedstrijd voor team en datum of zonder team/datum (stap
`herplan-uitkomst`, uitkomst `geen-wedstrijd` of `onvoldoende-gegevens`; een vraag om welke wedstrijd het gaat (`wedstrijd-onduidelijk`, #2032); een geslaagde herplan blijft zeker);
sjabloon `teamOnbekend` of `datumOnbekend`; of een andere mislukte stap. Bij twijfel onzeker. Deel D gebruikt dit als zekerheidspoort (§1e); in de tester is het uitsluitend informatief (de tester verstuurt nooit).

**Opslag (deel B).** `EmailProcessorFunction` maakt per bericht een `TraceBuilder`, geeft hem mee aan
`VerwerkMetPlannerAsync`/`BouwTemplateAntwoord` en bewaart de trace daarna in `planner.EmailTrace`
(Postgres: `planner.emailtrace`, migratie `038_planner_emailtrace.sql`; SQL Server:
`Database/planner/Tables/EmailTrace.sql` + `Script.PostDeployment1.sql`). Ook een bericht dat
buiten scope valt krijgt een korte trace (classificatie + reden), en een verwerking die faalt ná het aanmaken
van de trace bewaart de trace tot en met de mislukte stap. Een fout vóór dat punt (bijvoorbeeld een mislukte
classificatie of een bericht dat nog niet is geregistreerd) levert dus géén trace op. Per verwerking één rij (`UNIQUE (VerwerkingId)`), dus een retry
vervangt de eerdere trace. Kolommen: `VerwerkingId`, `ClubCode`, `Aangemaakt` (UTC), `VerzoekType`,
`Zekerheid` (`Zeker`/`Onzeker`/`Mislukt`), `SjabloonSleutel`, `TraceJson` en `AppVersie` (voor
reproduceerbaarheid: welke code nam de beslissing).

* **30 dagen, en PII-arm (besluit eigenaar #2107).** `planner.EmailTrace` wordt net als
  `planner.EmailVerwerking` na 30 dagen verwijderd. Ook binnen die termijn bevat de bewaarde trace alleen
  allowlist-velden (`BeslissingsTrace.VoorOpslag()`), nooit body, afzender, onderwerp of de ruwe teamtekst uit
  de mail; die gegevens staan uitsluitend in de verwerkingsrij.
* **Geen foreign key naar `EmailVerwerking`.** Een FK zou de cleanup van de verwerking laten falen;
  `VerwerkingId` is een identity-waarde die nooit hergebruikt wordt. De cleanup verwijdert de trace zelf,
  vóór de verwerkingsrij.
* **Een mislukte opslag laat de verwerking nooit falen.** `EmailTraceOpslag.BewaarVeiligAsync`
  (`Planner.Shared`) vangt elke fout af en logt alleen het fouttype.
* **Endpoints** (admin, beide tiers): `GET /api/beheer/email-log` (lijst met afzender en onderwerp),
  `GET /api/beheer/email-log/{id}` (alle velden plus trace, #2107), `.../{id}/outlook-link` (de `webLink` op
  aanvraag uit Graph, niet opgeslagen) en `.../{id}/trace`. Zie docs/API.md.
* **Weergave:** menu-item *E-maillog* (`/email-log`, admin-only, #1583: filter op status en periode) en, als
  oudere ingang, Instellingen → kaart "Email verwerking" → knop *Toon berichten en traces*. Beide gebruiken
  `EmailLogLijst`; de knop *Details* toont `EmailLogDetail` (#2107): het bericht, het verloop in gewone taal
  (`EmailVerloop`), *Technisch* met `TraceWeergave` (ook in de e-mailtester) en *Kopieer voor Claude*
  (`EmailKopieTekst`). In de kopie staat alles uit de mail tussen BEGIN- en EIND-regels met een eenmalig
  kenmerk, gemarkeerd als data en niet als instructie.
* **Opnieuw beoordelen (#2112):** `EmailLogHerbeoordeling` draait het bericht als proefrun door de huidige code
  (`POST /api/test/email` met `verwerkingId`) en zet verzoektype, team, zekerheid, sjabloon en antwoord van toen en nu
  naast elkaar. De server leest het bericht zelf, met clubfilter. `NederlandseBedrijfsKlok.RekenVanaf` laat de datums
  vanaf de ontvangst tellen; de wedstrijden en velden zijn die van nu. Er wordt niets verstuurd of opgeslagen en de mailbox
  blijft ongemoeid; ook een lege teamlijst wordt hier niet opgebouwd. Uitgesloten (ook later uitgesloten) en automatische afzenders gaan niet naar de AI (`409`). Verschillen met
  een echte verwerking: geen opzoeking van de afzender in de begeleiding (§5e), geen replyherkenning of antwoordlimiet, en
  de aanhef gebruikt het deel van het adres vóór de @, omdat de naam van de afzender niet wordt bewaard.

**Opgelost verschil tussen de tiers (#1568 deel D):** `BouwTemplateAntwoord` op de Postgres-tier kende de
plannerresponse-tak `wedstrijdAlIngepland` niet, terwijl `VerwerkMetPlannerAsync` hem bij het opponent-pad
(#1139) wél teruggeeft. Het antwoord viel daardoor door naar het standaard-beschikbaarheidsantwoord met een lege
`CheckAvailabilityResponse` (een "niet planbaar"-antwoord in plaats van "de wedstrijd staat al ingepland"). De tak
staat er nu ook, identiek aan de SQL Server-tier, met een test.

---

### 3d. Leren vanuit de trace (#1568 deel C)

De trace maakt zichtbaar *waarom* een antwoord zo uitviel; deel C laat de beheerder het systeem daar zonder
code of SQL van laten leren. De lus:

1. **Trace bekijken** — in de e-mailtester (`/email-tester`) of per e-maillog-regel (menu *E-maillog*, of
   Instellingen → *Toon berichten en traces*).
2. **Corrigeren** — knoppen in de trace, alleen voor beheerders:
   * bij een niet-herkend team (`team-herkenning` of `tegenstander-herkenning` met `Onopgelost` of
     `MeerdereKandidaten`): in de **e-mailtester** *Koppel '…' aan team…* → keuze uit de teams → een goedgekeurde
     alias. In de **e-maillog-trace** staat de ruwe tekst bewust niet (zie §3c); daar verwijst de stap met *Open
     wachtrij onbekende teamteksten* naar het scherm Teamaliassen, waar *Koppel aan team* hetzelfde doet;
   * bij de classificatie: *Verzoektype corrigeren…* → juist type + korte samenvatting → een admin-leermoment.
3. **Opnieuw beoordelen** (in de tester; voor een ontvangen bericht in het e-maillog, zie §3c) — draait dezelfde invoer nogmaals en zet de uitkomst naast die
   van vóór de correctie: verzoektype, herkend team, zekerheid, antwoordsjabloon en het aantal meegegeven
   leermomenten. Dat roept de AI opnieuw aan (kost credits; rate limit 10 per minuut).

| Onderdeel | Gedrag |
|---|---|
| **Alias aanmaken** (`POST /api/beheer/teamaliassen`) | Bron `CoordinatorCorrectie`, direct `validated`. De sleutel komt uitsluitend uit `TeamNaamNormalisatie`. Bestaat de sleutel al voor een ander team → `409`; herkoppelen gebeurt alleen als de beheerder dat expliciet aangeeft. Audit: `AangemaaktDoor` (object-ID), `AangemaaktDoorNaam` (momentopname), `AangemaaktOp` (UTC), `HerkomstVerwerkingId`, `Reden`; valideren/afwijzen legt `BeoordeeldDoor(Naam)`/`BeoordeeldOp` vast. Alles uit het Easy Auth-principal, nooit uit de body, geen e-mailadres. |
| **Wachtrij onbekende teamteksten** (`planner.OnbekendeTeamTekst`) | De processor schrijft na elke verwerking elke onbekende teamtekst die de vormguard `ZietEruitAlsTeamlabel` passeert (kort, alleen letters/cijfers/spatie/`-`/`/`/`.`/`+`, hoogstens twee tokens met letters, minstens één cijfer; ook de genormaliseerde sleutel — zinnen en namen vallen af; gesaneerd, afgekapt op 80 tekens, geen mailbody) als upsert op (club, genormaliseerde tekst): aantal, eerst/laatst gezien, laatste verwerking (geen FK). Een retry telt niet dubbel. Een fout bij het schrijven laat de verwerking nooit falen. Een alias met dezelfde sleutel zet de open regel automatisch op `afgehandeld`; een afgehandelde regel die terugkomt gaat weer open, een genegeerde blijft genegeerd. Regels die 90 dagen niet meer zijn gezien worden door de e-mail-cleanup verwijderd. |
| **Admin-leermoment** (`POST /api/beheer/leermomenten`) | Herkomst `Admin`, direct gevalideerd, zonder reply-paar (`OrigineleVerwerkingId`/`CorrectionVerwerkingId` zijn `NULL`; `HerkomstVerwerkingId` is een los getal zonder FK, zodat de retentie-DELETE van de verwerking (#424) nooit blokkeert of meeneemt). De samenvatting (max 500) gaat door `TraceBuilder.Saneer` — dezelfde PII-arme sanering als de trace, geen tweede sanitizer. **Blijft bewaard**: de cleanup (`sp_CleanupClassificatieCorrectie`, `sp_CleanupEmailVerwerking` en `PostgresCleanupProcedures`) raakt alleen herkomst `Reply`, na 30 dagen. |
| **Few-shot** | Vóór fase-1-classificatie laadt `HaalVoorbeeldenOpAsync` alle gevalideerde, niet-afgewezen leermomenten (limiet 20); admin-voorbeelden staan eerst. De provider krijgt beide samenvattingen na `ProviderSamenvatting`-maskering. Een admin-leermoment staat in de prompt als `Samenvatting "…" → is een <type>.` (of "was geclassificeerd als X, maar was eigenlijk Y" als het oorspronkelijke type bekend is). |
| **Tester-pariteit** | De tester classificeert met dezelfde leermomenten als de processor (de trace meldt het aantal in de stap `leermomenten`) en schrijft niets. De enige uitzondering: is de teamlijst van de gekozen club nog helemaal leeg (bijvoorbeeld een democlub die nooit gesynchroniseerd is), dan bouwt de tester hem eenmalig op — anders resolvet niets. Een gevulde lijst blijft onaangeroerd; de nachtelijke sync en de processor houden hem actueel. |

**Beperking:** het verwijderen van een alias laat geen auditregel achter in de tabel (de rij is weg); wie het
deed staat alleen als pseudoniem (object-ID) in het applicatielog.

---

## 4. Handtekening en aanhef

**Aanhef** is tijdsgebonden, berekend uit UTC in de Nederlandse tijdzone:

| Lokale tijd | Aanhef |
|---|---|
| 00:00–11:59 | Goedemorgen |
| 12:00–17:59 | Goedemiddag |
| 18:00–23:59 | Goedenavond |

**Handtekening.** Er zijn twee mogelijkheden, en de eerste sluit de tweede volledig uit:

1. **Is `emailVoetnoot` gevuld in `dbo.AppSettings`, dan is die voetnoot de hele handtekening.**
   De afzendernaam en coördinatorregels hieronder worden dan niet toegevoegd.
2. Is `emailVoetnoot` leeg, dan bouwt de code de handtekening op uit losse instellingen:

```
Met vriendelijke groet,

{plannerAfzenderNaam}
Geautomatiseerd antwoord namens {coordinatorNaam}     ← alleen als gevuld
{coordinatorFunctie}                                   ← alleen als gevuld
```

`plannerAfzenderNaam` is **verplicht**: ontbreekt die instelling, dan gooit de code een
`InvalidOperationException` in plaats van een clubnaam te verzinnen. Dat is bewust — een stille
terugval zou multi-club ondersteuning breken.

**Review-mode prefix** (als de clubinstelling `EmailReviewModusActief=true`): boven het opgebouwde antwoord komt een blok
met het originele afzenderadres, het onderwerp en het classificatietype. Bij een antwoord dat via
een DB-template is opgebouwd staat daar ook de template-key bij; bij de hardcoded teksten niet.

```
=== REVIEW MODE ===
Originele afzender: {adres}
Onderwerp: {onderwerp}
Classificatie: {type}
Template: {key}          ← alleen bij template-gebaseerde antwoorden
==================
```

Dit blok wordt in review-mode opgeslagen in `AntwoordEmail` én verstuurd naar de clubinstelling
`EmailReviewOntvanger` (herstel van een regressie uit #543, zie #801) — de originele afzender
krijgt nog steeds nooit iets te zien. Is `EmailReviewOntvanger` niet geconfigureerd, dan wordt
alleen opgeslagen en gelogd dat er geen testmail is verstuurd.

---

## 5. Doorgifte aan de AI-provider en verwerkingsregister (AVG art. 30)

Deze paragraaf legt vast welke gegevens uit een bericht naar de externe AI-provider gaan, bij welke
aanroep, wat er vooraf mee gebeurt en onder welke voorwaarden (register `WZ-AI-05` in
[ARCHITECTUUR.md](ARCHITECTUUR.md) §10.5, principe in §8.5). Het beschrijft de code zoals die nu is;
wijzigt een prompt of de invoer van een aanroep, dan gaat deze paragraaf in dezelfde PR mee.

Velden die alleen de verwerkingsverantwoordelijke kan bevestigen, staan als *door de eigenaar in te
vullen*. Een club die deze installatie overneemt, vult ze in haar eigen register in. Feedbackmeldingen
gaan via een apart pad naar dezelfde provider; die registerrij staat in [FEEDBACK.md](FEEDBACK.md) §8.

### 5a. Provider en model

* **Provider: OpenAI, rechtstreeks via de OpenAI-API** (geen Azure OpenAI). Vastgelegd in `Program.cs`
  van beide tiers: een `OpenAI.Chat.ChatClient`, aangeboden als `IChatClient`. De code stelt geen eigen
  endpoint of regio in; het standaardendpoint van de SDK geldt.
* **Model: configuratie.** App setting `AiModelName`; zonder een ingevulde model-ID wordt `IChatClient`
  niet geregistreerd. De e-mailpoll stopt dan vóór de databasefase en logt een begrensde melding.
* **Reasoning (#1756):** optionele app setting `AiReasoningEffort` (`none`, `low`, `medium`, `high`,
  `extra-high`). Alleen nodig bij een model met reasoning: de app laat dan de temperatuur weg en stuurt deze
  inspanning mee. Leeg voor een model zonder reasoning.
* **Sleutel:** app setting `OpenAiApiKey`.
* **Alleen waar uitgaande integraties zijn toegestaan.** `IChatClient` wordt alleen geregistreerd als
  `OpenAiApiKey` gevuld is én `EgressGuard.ExternalIntegrationsAllowed()` dat toestaat (#857). Die
  functie staat uitgaande integraties altijd toe bij Azure-hosting en daarbuiten standaard niet; alleen de
  expliciete opt-in `AllowExternalIntegrations=true` (`DEVELOPER-SETUP.md` §5.3) staat ze daar toe. Zonder
  toestemming gaat er niets naar de provider; de verwerking stopt dan met een logregel.
* **Per aanroep:** temperatuur 0,1 en antwoordformaat JSON. Alle aanroepen staan in
  `BerichtAiKern` (`Planner.Shared/Email/`, gedeeld sinds #1759; `BerichtAiService` per tier is een omhulsel).

### 5b. Aanroepen

| # | Aanroep | Wanneer | Terug van de provider |
|---|---|---|---|
| 1 | Classificatie (`ClassificeerBerichtAsync`) | Fase 1, voor elk ongelezen bericht dat de voorfilters passeert; gevalideerde few-shots worden in dezelfde aanroep gebruikt | JSON: type, datum(s), aanvangstijd, dagdeel, gewenste datum, teamnaam, leeftijdscategorie, tegenstander, samenvatting, namens wie, KNVB-notitie, heel veld |
| 2 | Correctiedetectie (`DetecteerCorrectieAsync`) | Fase 2, alleen bij een reply op een eerder door ons beantwoord bericht (zelfde `ConversationId`) | JSON: is het een correctie, afgeleid type, samenvatting |
| 4 | E-mailtester en *Opnieuw beoordelen* in het e-maillog (`EmailTestFunction`, dry-run, rol `admin`) | Op verzoek van een beheerder | Als 1; de tester slaat niets op |

Het antwoord aan de afzender schrijft de AI niet: dat komt uit de sjablonen van §2, gevuld met
plannergegevens en gesaneerde modelvelden (`AiVeldSanering`).

### 5c. Doorgiftetabel

**Velden per aanroep** (nummers uit §5b):

| Gegeven | Aanroepen | Persoonsgegeven | Bewerking vóór verzending |
|---|---|---|---|
| E-mailadres van de afzender (het `From`-adres; niet de weergavenaam) | — | Ja | Niet opgenomen in de providerprompt |
| Onderwerp | 1, 2, 3, 4 | Kan (vrije tekst) | Herkenbare e-mail- en telefoonpatronen gemaskeerd; markernaam geneutraliseerd |
| Berichttekst | 1, 2, 3, 4 | Kan (vrije tekst: namen, contactgegevens, toevallig een gezondheidsgegeven, mogelijk over minderjarigen) | Mailboxberichten (1, 2, 3): HTML verwijderd (`EmailSanitizer.StripHtml`, in `EmailGraphService`). Alle aanroepen: begrensd op `BerichtBodyBegrenzing.MaxBodyTekens` tekens, herkenbare e-mail- en telefoonpatronen gemaskeerd en markernaam geneutraliseerd. Tester (4): de ingevoerde tekst gaat zonder HTML-verwijdering naar de classificatie |
| Clubnaam (instelling `clubName`) en datum van vandaag, in de system prompt | 1, 2, 4 | Nee | — |
| Leermomenten: verzoektypes en samenvattingen | 2, 4 | Kan (samenvatting) | Opslag blijft strikt gesaneerd met `AiVeldSanering.Samenvatting`. De twee invoersamenvattingen van `FewShotRegel` gebruiken `ProviderSamenvatting`: besturingstekens en witruimte worden eerst genormaliseerd; na e-mailmaskering worden volledige lange nummerkandidaten (ook ingebed in tekst) beoordeeld vóór de herkenbare contactpatronen, zodat een eerdere deelmaskering geen restcijfers achterlaat. Alleen volledige, geldige datum-/tijdreeksen blijven behouden: datum, losse tijd, tijdbereik (`H:mm-H:mm`, `H.mm-H.mm`, ook met een gedachtestreepje `–`, compact of met spaties rond het streepje) en dag-maand (`d-M`, `d/M`); elk ander deel maakt de hele kandidaat `[nummer]` (#1870). Aanhalingstekens worden genormaliseerd en elke samenvatting is begrensd op 500 tekens. Reeds gemaskeerde opgeslagen gegevens kunnen niet worden hersteld |
| Oorspronkelijk verzoektype en samenvatting van het beantwoorde bericht | 3 | Kan (samenvatting) | Samenvatting is bij opslag al door `AiVeldSanering.Samenvatting` gegaan |

Toelichting bij de bewerkingen:

* **Wat niet naar de provider gaat.** Berichten uit de eigen mailbox, van een adres op de
  uitsluitingslijst of van een automatische afzender worden vóór aanroep 1 uitgefilterd
  (`EmailBatchFilterService`; zie het stroomschema hierboven). De weergavenaam van de afzender, de
  internetheaders en bijlagen gaan niet mee.
* **Berichttekst.** De volledige tekst zoals de mailbox hem levert, dus ook een handtekening of
  geciteerde eerdere berichten als die in de mail staan, tot de begrenzing. De contactherkenning
  verwerkt maximaal de eerste 8.000 tekens. Bij afkappen vervalt een overlappend niet-witruimtetoken
  of mogelijk telefoonfragment, inclusief voorafgaande cijfergroepen met spaties; dit kan ook gewone
  tekst aan de grens laten vervallen. Zo hoeft de rest van een onbegrensd lang bericht niet door de
  contactregexes. Na maskering geldt opnieuw de lengtegrens, zonder halve maskeringen of
  surrogaatparen. Wordt er ingekort, dan blijft de markering achter de tekst staan, ook als maskering
  of het weglaten van het grensfragment de tekst verkort. De logregel bevat alleen lengtes.
* **Markers.** Afzender, onderwerp en tekst staan in een datablok met per aanroep willekeurige markers;
  de vaste markernaam wordt uit de tekst gehaald. Dat is een maatregel tegen prompt-injectie, geen
  privacymaatregel.
* **Overige persoonsgegevens kunnen in de invoer blijven.** Na het maskeren van contactpatronen gaan
  onderwerp en berichttekst, op de bewerkingen hierboven na, ongewijzigd mee. Uitvoer wordt apart
  gesaneerd voor opslag of weergave: `AiVeldSanering` (vrije modelvelden vóór gebruik in
  een antwoord), `ModelDatum.Grens` (alle datumvelden van de classificatie, strikt `jjjj-MM-dd`, eenmalig
  vóór trace en verwerking, #1730), en `TraceBuilder.Saneer` (samenvattingen, leermomenten, trace). Het e-maillog
  van de beheerinterface toont de beheerder afzender, ontvanger, onderwerp en tekst ongemaskeerd (#2107).

**Voorwaarden van de doorgifte** (gelden voor alle velden hierboven):

| Onderdeel | Inhoud |
|---|---|
| Verwerker | OpenAI (OpenAI-API, rechtstreeks) |
| Rol | Verwerker in de zin van art. 28 AVG: classificatie in opdracht van de club |
| Grondslag | Gerechtvaardigd belang (art. 6 lid 1 sub f AVG), bevestigd door de eigenaar op 2026-10-13; gelijk aan feedback (FEEDBACK.md §7) en het leren vanuit de trace (SECURITY.md, Laag 6) |
| Verwerkersovereenkomst | **Open.** Volgens opgave van de eigenaar op 2026-10-13 is er voor het account waaronder `OpenAiApiKey` valt geen verwerkersovereenkomst vastgelegd. Een vervolgactie (overeenkomst sluiten of de verwerking aanpassen) is nog niet besloten; tot die tijd is deze rij niet volledig |
| Bewaartermijn bij de verwerker | Volgens opgave van de eigenaar op 2026-10-13: geen bewaring van invoer en uitvoer (zero data retention). *Nog te verifiëren* tegen de accountinstellingen en de voorwaarden, en afhankelijk van de verwerkersovereenkomst die nog open staat. De code zet hier niets voor |
| Verwerkingslocatie | Buiten de EER (Verenigde Staten), volgens opgave van de eigenaar op 2026-10-13; de code gebruikt het standaardendpoint van de SDK zonder regio-instelling |
| Doorgifte-instrument | Standaardcontractbepalingen (SCC), volgens opgave van de eigenaar op 2026-10-13; *nog te verifiëren* zolang de verwerkersovereenkomst open staat; FEEDBACK.md §8 noemt hetzelfde instrument voor dezelfde provider |

### 5d. Registerrij (AVG art. 30)

| Veld | Inhoud |
|---|---|
| Verwerking | Classificatie van inkomende e-mail in de coördinatormailbox met een externe AI-provider, inclusief correctiedetectie op replies en de e-mailtester |
| Verwerkingsverantwoordelijke | De club die deze installatie beheert (eigen fork en eigen Azure-resources) |
| Doel | Vaststellen wat voor verzoek een bericht is en de planninggegevens (datum, tijd, team, tegenstander) eruit halen, zodat een antwoord kan worden opgebouwd of het bericht bij de coördinator terechtkomt |
| Grondslag | Gerechtvaardigd belang (art. 6 lid 1 sub f AVG), zie §5c |
| Betrokkenen | Afzenders van berichten aan de coördinatormailbox (onder meer wedstrijdsecretarissen van andere clubs, trainers, leden, ouders) en personen die in een bericht worden genoemd, mogelijk minderjarigen |
| Categorieën persoonsgegevens | E-mailadres van de afzender, onderwerp, berichttekst; afgeleid: classificatie en gesaneerde samenvatting |
| Bijzondere categorieën | Niet gevraagd en niet gestructureerd verwerkt. Vrije tekst kan er toevallig een bevatten (bijvoorbeeld een blessure in een afmelding); die gaat dan mee in de berichttekst |
| Ontvangers | OpenAI (verwerker, §5c) · Microsoft (mailbox via Graph, hosting van de Function App) · de databasedienst van de actieve tier (opslag van de verwerkingsrij) |
| Doorgifte buiten de EER | Ja, naar de Verenigde Staten; instrument: standaardcontractbepalingen, volgens opgave van de eigenaar en nog te verifiëren (§5c) |
| Bewaartermijnen | In de applicatie: `planner.EmailVerwerking` en `planner.EmailTrace` verwijderd na 30 dagen (SECURITY.md, Laag 6); leermomenten met herkomst `Reply` volgen die retentie, admin-leermomenten blijven tot de beheerder ze verwijdert (§3d); de bewaarde trace bevat geen ruwe mailtekst (§3c). Bij de provider: volgens opgave van de eigenaar geen bewaring (zero data retention), nog te verifiëren (§5c) |
| Beveiliging | Aanroepen alleen waar `EgressGuard` uitgaande integraties toestaat · sleutel als app setting · voorfilters en uitsluitingslijst vóór de aanroep · begrenzing van de tekst · datablok met willekeurige markers · geen berichtinhoud, onderwerp of adres in logs (SECURITY.md, Laag 5) · modeluitvoer gesaneerd vóór gebruik · antwoord uit sjablonen |

Bij een nieuwe club-installatie: neem deze rij en de voorwaarden uit §5c over in het eigen register en
vul de eigenaarsvelden (grondslag, overeenkomst, bewaartermijn, locatie, instrument) voor die club in.

### 5e. Eigen team afleiden uit de teambegeleiding van de afzender (#1862, AVG)

Noemt een bericht geen herkenbaar eigen team, dan zoekt de verwerker het e-mailadres van de afzender op in de teambegeleiding
(`AfzenderTeamBron`). Staat het adres bij precies één team, dan is dat het team van het antwoord.

| Onderdeel | Vastlegging |
|---|---|
| Doelverenigbaarheid (art. 6 lid 4 AVG) | De begeleiding is vastgelegd voor contact en organisatie rond teams (gerechtvaardigd belang, #168). Een begeleider herkennen die zelf over zijn eigen team mailt valt binnen dezelfde context en verwachting van de betrokkene. Er wordt niets aan derden getoond: het antwoord noemt alleen de teamnaam. |
| Minimalisatie | De query geeft alleen teamwaarden terug, nooit naam, telefoonnummer of rol. Het e-mailadres staat alleen als parameter in de query en nooit in trace, log, telemetrie of GitHub, ook niet gehasht. |
| Inzagelog (#1701) | Eigenaarsbesluit 2026-11-11 (4A): geen inzageregel in `avg.teambegeleidinginzagelog`; de automatische verwerking van echte mail toont geen persoonsgegevens aan een mens. De trace legt alleen het aantal gevonden teams vast (0, 1 of meer). |
| Beheerderstester (`test/email`) | Geen opzoeking (`OvergeslagenAfzenderTeamBron.Proefverwerking`, beide tiers): daar typt een mens een vrij adres in en ziet het antwoord, dus een opzoeking zou tonen welk team iemand begeleidt, buiten het inzagelog om. De trace toont de stap als overgeslagen, met de reden. |
| Meerdere teams | Eigenaarsbesluit (5A): niets kiezen; de wedervraag `team_onbekend` noemt de teams van de afzender niet. |
| Afwijkend genoemd team | Eigenaarsbesluit (6A): het genoemde team wint; een afwijking van het begeleidingsteam is alleen een tracenotitie zonder namen en zonder review-markering. |
| Vervalste afzender | De opzoeking gebeurt alleen als Reply-To ontbreekt of gelijk is aan From, zodat een vervalste afzender via een eigen antwoordadres nooit te weten komt bij welk team een adres hoort. |
| Opslag en bewaartermijn | Geen nieuwe opslag of bewaartermijn. De bestaande opruiming (`CleanupTeambegeleiding`) blijft leidend; is de lijst opgeschoond, dan valt de verwerking terug op de wedervraag om het team. |

---

*Feitelijkheid geverifieerd tegen beide tiers op 2026-09-19 (v3.5.3.1): tabelnamen per tier,
tier-gebonden klassen (`ReplyPolicy`, `EmailStatus`, `DatabaseUitvalMonitorFunction`) en de
getalsmatige claims (8 statussen, 3 pogingen, 10 oudste berichten, 5 overschrijfbare template-keys,
6 placeholders).*

## Eenmalige overname van bestaande privéwaarden (#1977)

De schemawijziging zet voor elke club verwerking uit en review aan. Er wordt niets automatisch
uit een procesinstelling naar alle clubs gekopieerd. De beheerder kan de huidige privéwaarden
één keer overnemen met `scripts/migrations/ImportEmailInstellingen/` na toepassing van de
migratie op de gekozen tier. De operator geeft **één expliciete clubcode** mee, voedt de
verbinding en de drie bestaande waarden via een besloten secretbron in de procesomgeving en
voert eerst een dry-run uit. De tool meldt alleen een besluit, nooit adres, verbinding of waarde. Is review aan maar de review-ontvanger leeg, dan is dit een veilige maar zichtbare toestand: voorstellen blijven alleen in het e-maillog en er gaat geen reviewmail uit.

```
dotnet run --project scripts/migrations/ImportEmailInstellingen -- --tier postgres --club-code <clubcode>
# Na besloten controle en afzonderlijke eigenaarsautorisatie voor de databasewijziging:
dotnet run --project scripts/migrations/ImportEmailInstellingen -- --tier postgres --club-code <clubcode> --apply
```

Voor SQL Server is de tier `sqlserver`. De tool leest
`EMAIL_SETTINGS_IMPORT_CONNECTION_STRING`, `EmailProcessorEnabled`, `EmailReviewMode` en
`EmailReviewRecipient` uitsluitend voor deze eenmalige import uit de **private procesomgeving**. De schakelaars accepteren uitsluitend
`true` en `false`, hoofdletterongevoelig; ontbrekende of andere waarden, inclusief extra
witruimte, breken de import af zonder wijziging. Hij vergrendelt de clubrij, slaat over
als de importmarker gezet is, een beheerder al wijzigde of de bestaande waarden afwijken van de
veilige standaard, en schrijft waarden, marker en geredigeerde audit in één transactie. Herhalen
is veilig; andere clubs blijven onaangeroerd. Voer deze tool niet uit tijdens een gewone migratie
of deploy. Bewaar de oude privéconfiguratie voor rollback tot de eigenaar de overname en het
runtimegedrag heeft geaccepteerd; de applicatie leest die waarden na deze wijziging niet meer.
De audit bevat alleen velden waarvan de ruwe oude en nieuwe waarde verschillen; schakelaars
worden daarin als `0`/`1` vastgelegd. Het reviewadres wordt vóór opslag van de audit geredigeerd
tot `[ingesteld]` of `[niet ingesteld]`.

### KNVB-kalenderbijlage bij verzetten zonder datum

De kalender bij een automatisch herplanantwoord volgt de regio van het team voor het wedstrijdseizoen.
Zonder teamkeuze geldt de clubregio. De classificatie bewaart regio en seizoen samen, ook als het antwoord later
wordt afgehandeld. Alleen een beschikbare PDF voor precies die combinatie wordt meegestuurd en genoemd.
