# Architectuur — E-mail module

> **§2 t/m §7 zijn toekomstig ontwerp en niet geïmplementeerd.** Geverifieerd op 19-09-2026:
> `IEmailVerzendService`, `EmailVerzendService`, `EmailVerzendOpdracht`, `AfzenderStrategie`,
> `EmailOorsprong`, `OntvangerResolutieService`, `IUitsluitingslijstRepository`, `IEmailLogService`
> en `<EmailComposer>` bestaan geen van alle in de codebase, en er is geen `EmailLog`-tabel in
> `Database/` of `Database.Postgres/migrations/`. Dat is geen achterstand maar de status van dit
> document: het is een ontwerp-RFD.
>
> **§1 is iets anders: dat beschrijft de *huidige* situatie en veroudert dus wél.** Laatst
> geverifieerd tegen de werkkopie op **19-09-2026** (v3.5.3.1).
>
> Raadpleeg dit document vóórdat je: (a) een nieuw Blazor-scherm bouwt dat e-mail moet kunnen
> versturen, (b) `EmailGraphService`, `SqlEmailPersistenceRepository` of `EmailTemplateService`
> aanraakt, of (c) de "verzenden als mezelf"-eis (afzenderstrategie, §4.6) oppakt. **Update #827
> (2026-08-30):** de in §1.5 beschreven DI-bypasses en de derde indirectielaag
> (`EmailProcessingRepository`) zijn inmiddels opgelost — zie §1.5 voor de huidige stand.

> **Twee tiers, en dit ontwerp moet op allebei landen.** Er zijn twee volledige, parallelle
> e-mailbomen: `FunctionApp.Postgres/Email/` (de tier die in productie draait, #1060) en
> `FunctionApp/Email/` (SQL Server). Sinds #1266 staat vast dat de tiers **gelijkwaardig** zijn —
> de eerdere "rollback"-framing was nooit een besluit. De bestandstabel in §1.1 en de
> padverwijzingen verderop gebruiken voor de leesbaarheid de `FunctionApp/`-notatie; waar een
> bestand maar op één tier bestaat of per tier verschilt, staat dat expliciet vermeld.
>
> **Gevolg voor §3 en §4:** elke nieuwe map, klasse, tabel en migratie uit het ontwerp hoort op
> **beide** `built: true`-tiers te landen — een migratie dus zowel in `Database.Postgres/migrations/`
> als in `Database/Script.PostDeployment1.sql`. Wie §4 letterlijk volgt en alleen `FunctionApp/`
> aanraakt, bouwt de e-mailmodule uitsluitend op de tier die niet gedeployd wordt.

> **De code is leidend.** Staat er iets in dit document dat je niet terugvindt op de genoemde
> bestand:regel-verwijzing, dan is dit document fout — meld het als issue onder het epic (§7).
> Elke bewering hieronder is geverifieerd door de aangehaalde broncode te lezen; waar dat niet kon
> (met name de OBO-tokenmechaniek in §4.6), staat dat expliciet als open vraag en niet als feit.

## Clubgebonden verwerkingsinstellingen (#1977)

De timer vraagt eerst uitsluitend het aantal ongelezen items in de Graph-inbox op. Een lege inbox
of mislukte metadata-lezing raakt de database en de noodmail-throttle niet. Bij ongelezen mail
opent hij eerst uitsluitend een verbinding, met het bestaande wachtvenster van de eigen tier.
Alleen uitgeputte verbindingspogingen geven een getypeerde, gesaneerde uitvalmelding. Die gebruikt
`EmailNoodmailMelding`, dezelfde persistente throttle-sleutel en dezelfde Graph-adapter als de
verwerkingsfasen; het aantal heet expliciet "Ongelezen inboxitems (metadata)" en is geen telling
van volledig opgehaalde berichten. Verbindingsherstel wist de bestaande throttle-sleutel.
Daarna laadt hij instellingen en gebruikt per poll één verse snapshot uit de AppSettings-rij
van de primaire club op beide tiers, vóór volledig berichten ophalen, AI of mailboxmutaties.
Ook als verwerking uit staat wordt bij ongelezen mail de database gelezen. Bij een lege inbox
opent dit pad geen databaseverbinding. Verwerking staat uit en review aan als de rij ontbreekt,
onleesbaar of niet geïnitialiseerd is. De e-mailtester leest dezelfde instelling voor de gekozen
club. Zonder negatieve cache wekt blijvend ongelezen mail ook bij uitgeschakelde verwerking
op elke poll de database. Instellingen- of schemafouten stoppen veilig vóór berichtinhoud, AI en mailboxmutaties
en gelden niet als verbindingsuitval. De algemene `WaitForDatabaseAsync` blijft ongewijzigd.
De review-ontvanger is één kaal adres; audit bewaart alleen ingesteld/niet ingesteld. Ook een
adreswijziging van ingesteld naar ingesteld krijgt een auditrij, zonder de adreswaarden of een
nieuwe onderscheidende marker. De twee e-mailschakelaars gebruiken oud/nieuw consequent `0`/`1`.
Beheerderwijzigingen en de eenmalige, expliciet per club aangeroepen privé-import zetten een
verschillende marker. De import overschrijft nooit een beheerderwijziging. De bestaande
`EmailGraphService` blijft de enige Graph-adapter; er is geen nieuw verzendpad.

## Waarom dit document bestaat

E-mailfunctionaliteit is in dit project organisch gegroeid vanuit één feature (automatische
AI-verwerking van inkomende post) en is daarna hergebruikt voor een tweede, functioneel heel ander
doel (een beheerder die handmatig een vraag doorstuurt, #765). Dat hergebruik werkte, maar kostte
elke keer een nieuwe, ad-hoc doorverbinding met de bestaande bouwstenen in plaats van een stabiel
contract. De eigenaar wil vanuit meerdere (ook nog te bouwen) Blazor-schermen kunnen e-mailen, plus
een generiek e-mailscherm, terwijl de automatische verwerking ongewijzigd blijft — en een nieuwe
eis: de ingelogde medewerker kiest zelf zijn eigen afzenderadres. Dit document inventariseert wat er
nu is, legt concreet bloot wat een derde/vierde verzendpad zou breken, en ontwerpt één centrale,
modulaire e-mail-laag zodat een toekomstig scherm sanitizing, logging, ontvangerresolutie en
Graph-verzending kan "inpluggen" zonder ze opnieuw te bouwen.

---

## 1. Huidige situatie — volledige inventarisatie

### 1.1 Bestanden en verantwoordelijkheden

> **Lees deze tabel per tier.** Vrijwel elke rij hieronder bestaat **twee keer**: één keer onder
> `FunctionApp/` (SQL Server) en één keer onder `FunctionApp.Postgres/` (productie). De
> `FunctionApp/Email/EmailGraphService.cs` hieronder is dus niet dé enige plek die Graph `SendMail`
> aanroept — er is één zo'n plek **per tier**. Afwijkingen per tier staan in de kolom rechts.
>
> De vier bekende structuurverschillen tussen de twee e-mailbomen:
>
> | Verschil | SQL Server | Postgres (productie) |
> |---|---|---|
> | `IEmailGraphService` | eigen bestand `Email/IEmailGraphService.cs` | in `Email/EmailGraphService.cs` (regel 23) |
> | Concrete `InkomendBericht`-variant; de zes gelijke velden komen uit `Planner.Shared/Email/InkomendBerichtBasis.cs` | `Email/BerichtModels.cs`: niet sealed, `ConversationId`/`Body` niet-nullable met standaard `""` | `Email/EmailModels.cs`: sealed, beide velden nullable met standaard `null` |
> | Persistentielaag | `IEmailPersistenceRepository` + `SqlEmailPersistenceRepository` + `EmailPersistenceService` (DI-wrapper) | alleen `SqlEmailPersistenceRepository` — een `internal static class`, geen interface, geen wrapper |
> | Teamlijst-vangnet / uitvalmonitor | `TeamlijstGereedheid`, `Monitoring/DatabaseUitvalMonitorFunction` | bestaan niet (Postgres-tier roept in plaats daarvan onvoorwaardelijk `TeamCanonicalisatieService.RefreshAsync` aan, zie `docs/ARCHITECTUUR-TEAMRESOLUTIE.md`) |

| Bestand | Verantwoordelijkheid |
|---|---|
| `FunctionApp/Email/EmailGraphService.cs` | Enige plek **per tier** die Microsoft Graph `SendMail` aanroept. Wrapt Graph SDK: ongelezen mail ophalen, categoriseren, `SendReplyAsync` (automatische AI-reply), `StuurTeamContactDoorAsync` (doorsturen naar begeleiding). Leest de vaste mailbox uit de env var `GraphMailbox`. Tegenhanger: `FunctionApp.Postgres/Email/EmailGraphService.cs` |
| `FunctionApp/Email/IEmailGraphService.cs` | Het huidige contract — 6 methoden, waarvan 2 daadwerkelijk versturen. Op de Postgres-tier staat dezelfde interface in `EmailGraphService.cs` zelf |
| `FunctionApp/Email/EmailBijlage.cs` | Immutable `record` voor één bijlage (bestandsnaam, bytes, content-type) |
| `FunctionApp/Email/EmailProcessorFunction.cs` + `EmailVerwerkerPoort.cs` | Timer `ProcessIncomingEmails`. Sinds #1716 slice 9 doet `Run` per tier alleen de trigger en de DI-binding (`IEmailGraphService`, `INoodmailThrottleStore`, op SQL Server ook `ITeamResolver`/`IEmailPersistenceService`) en geeft een `EmailVerwerkerPoort` door aan de **tier-onafhankelijke fase-orkestratie** `Planner.Endpoints/Email/EmailVerwerkerFasen.cs` (fase 1: Graph, beperkte DB-reads voor uitsluitingen en goedgekeurde few-shots, dan AI; fase 2: uitsluitingslijst herladen, teamvoorbereiding en verwerkingslus). De poort (`IEmailVerwerkerPoort<TBericht>`, generiek over het per tier eigen `InkomendBericht` via `IInkomendBericht`) sluit per tier databasetoegang, de eigen `EmailGraphService`, de AI-service, het voorfilter en de verwerking per bericht aan. Sinds #1929 staat de verwerking per bericht (`VerwerkEmailAsync`, met reply-correctiedetectie, `VerwerkBuitenScopeAsync` en `VoerReplyFlowMetTraceAsync`) eenmalig in `Planner.Endpoints/Email/EmailBerichtVerwerking.cs`; `IEmailBerichtPoort<TBericht>` koppelt de tiergebonden data- en Graph-adapters aan, en `.Verwerking.cs` bewaart de bestaande interne aanroepers als dunne omhulsels. De foutregistratie blijft in `.Fouten.cs`; de noodmails staan eenmalig in `Planner.Endpoints/Email/EmailNoodmailMelding.cs` (per tier alleen de adviesregels in `EmailNoodmailTeksten`) |
| `FunctionApp/Email/EmailPersistenceService.cs` | Dunne, DI-testbare wrapper rond `IEmailPersistenceRepository` (zie §1.5 voor de laagstructuur). **Alleen SQL Server-tier** |
| `FunctionApp/Email/IEmailPersistenceRepository.cs` | Interface + enige productie-implementatie `SqlEmailPersistenceRepository` — bevat sinds #827 rechtstreeks de ADO.NET-toegang tot `planner.EmailVerwerking` (voorheen een aparte `EmailProcessingRepository`, nu geabsorbeerd); forwardt alleen classificatiecorrectie/leermomenten nog naar `LearningMomentRepository`. **Alleen SQL Server-tier**: Postgres heeft `Email/SqlEmailPersistenceRepository.cs` als `internal static class`, zonder interface en zonder wrapper |
| `FunctionApp*/Email/EmailBatchFilterService.cs` + `Planner.Shared/Email/EmailBatchFilterKern.cs` | #1716 slice 11: gedeelde filtervolgorde voor eigen mailbox, gecachede uitsluitingslijst, automatische afzenders, tweede uitsluitingsfilter en buiten-scope-labeling. De tieromhulsels leveren InternetHeaders via een selector en houden hun Graph-adapter; DTO's en `IInkomendBericht` blijven ongewijzigd. |
| `Planner.Endpoints/Email/EmailClassificationBatchProcessor.cs` + tier-omhulsels `FunctionApp*/Email/EmailClassificationService.cs` | #1716 slice 10: gedeelde batchlus (few-shots, datumvalidatie, doorgaan na gewone fout, stoppen bij quota); de tier-adapter levert de eigen berichtvelden en validator. Postgres behoudt `Body ?? ""`; SQL Server gebruikt de niet-nullable `Body`. |
| `Planner.Shared/Email/EmailReplyAfhandeling.cs` (omhulsel per tier: `FunctionApp*/Email/EmailReplyPolicyService.cs`, #1760) | Beslist óf en bouwt het antwoord, markeert verzendintentie vóór het versturen (#716), roept `EmailGraphService.SendReplyAsync` aan. Bij een verzendfout classificeert `Planner.Shared.EmailVerzendFoutClassificatie` (#1133) of dit een bewezen afwijzing is (intentie wissen, opnieuw proberen) of een onbekende uitkomst (intentie laten staan, direct naar `Review`) |
| `FunctionApp/Email/EmailTemplateService.cs` | DB-templates (`dbo.EmailTemplateInstellingen`) met 5-minuten TTL-cache per `(clubCode, key)`, valt terug op hardcoded defaults, `ApplyPlaceholders` voor `{{key}}`-substitutie; `EmailTemplate` is sinds #1716 slice 13 het gedeelde resultaatrecord |
| `FunctionApp/Email/BerichtAiService.cs` | AI-classificatie; gebruikt al `IChatClient` (regel 11-14) — goed precedent voor provider-abstractie |
| `FunctionApp/Email/BerichtModels.cs` + `FunctionApp.Postgres/Email/EmailModels.cs` | Concrete `InkomendBericht`-varianten met hun bestaande naamruimten, sealedness en twee bewust verschillende velden: `ConversationId`/`Body` nullable met standaard `null` op Postgres, niet-nullable met standaard `""` op SQL Server. Sinds #1716 slice 14 (zie issue #1937) erven zij de zes identieke velden uit `Planner.Shared/Email/InkomendBerichtBasis.cs`; beide serializers houden de oorspronkelijke propertyvolgorde. |
| `Planner.Shared/Email/ClassificatieCorrectieVoorbeeld.cs` | Gedeeld, onveranderd few-shot-voorbeeld voor classificatiecorrecties; dit record is geen tierlokaal model. |
| `Planner.Shared/Email/BerichtClassificatie.cs` + `EmailStatus.cs` | #1716 slice 5: `VerzoekType`, `NamensWie`, `BerichtClassificatie` en `EmailStatus` staan één keer hier in plaats van identiek per tier. **Tier-onafhankelijk**, zonder gedragswijziging. Contract: de classificatie gaat via Newtonsoft (enums als getal) naar `planner.EmailVerwerking`, de status als naam; volgorde, getallen, namen, standaardwaarden en JSON-vorm bewaakt `Planner.Shared.Tests/Email/BerichtDomeinTypenTests.cs`. Mutatiebewijs: `MUTATIELIJST=scripts/ci/mutatiebewijs-1716-slice5.tsv scripts/ci/mutatiebewijs-1716.sh` (13 mutanten) |
| `Planner.Shared/Email/BerichtAntwoordGenerator.cs` (+ `.Herplan.cs`, `.Overig.cs`) + `BerichtAntwoordPoorten.cs` | #1758 (slice 6 van #1716): bouwt onderwerp+body per classificatietype, met/zonder DB-template-override. **Tier-onafhankelijk**: plannergegevens, bericht, sjabloon en clubinstellingen komen via de poorten `IAntwoordBeschikbaarheid`, `IAntwoordWedstrijd`, `IAntwoordHerplanOpties`, `IAntwoordVenster`, `IAntwoordAfzender`, `IAntwoordSjabloon` en `IAntwoordInstellingen`, die de tier-DTO's zelf implementeren (JSON-vorm ongewijzigd). De sjabloonopslag (`EmailTemplateService`, database) blijft per tier; de generator krijgt alleen de inhoud van een al opgehaald sjabloon. Gevallen in `Planner.Shared.Tests/Email/BerichtAntwoordGenerator*Tests.cs`; mutatiebewijs: `MUTATIELIJST=scripts/ci/mutatiebewijs-1716-slice6.tsv scripts/ci/mutatiebewijs-1716.sh` |
| `FunctionApp/Email/BerichtResponseGenerator.cs` | Tier-omhulsel van `BerichtAntwoordGenerator` (#1758): zelfde publieke API, kiest de instellingenbron (club-snapshot van de e-mailtester of `SystemUtilities.AppSettings`, #677) en de foutmelding van deze tier; getest in `BerichtResponseGeneratorOmhulselTests` (per tier) |
| `FunctionApp/Processing/BerichtPipeline.cs` | Kanaal-agnostische orchestratie tussen classificatie, `PlannerService` en templating |
| `Planner.Shared/Email/TemplateAntwoordBouwer.cs` + `ITemplateAntwoordBron.cs` | #1627: de takkeuze van `BerichtPipeline.BouwTemplateAntwoord` (welk antwoord bij welke vlag in het plannerresponse, in een geordende lijst per verzoektype; sjabloon-override of standaard) staat één keer hier. **Tier-onafhankelijk**; elke tier levert alleen de adapter `TemplateAntwoordBron` (vertaling naar `BerichtResponseGenerator` en de eigen DTO's) en de sjabloonopslag. Karakterisatietests per tak staan in beide tier-testprojecten (`BouwTemplateAntwoordKarakterisatieTests`) |
| `Planner.Shared/Email/BerichtDatumHeuristiek.cs` | #1716 (eerste slice van de e-mailkern naar `Planner.Shared`): de datumherkenning in de berichttekst — expliciete datum in onderwerp of eigen tekst, dagnaamcorrectie van de modeldatum, de "doordeweeks"-uitbreiding en het afknippen van de citaat-/ondertekeningsstaart. **Tier-onafhankelijk**; `BerichtPipeline.ValideerDagDatum` is per tier een omhulsel dat de uitkomst op de eigen `BerichtClassificatie` zet. De gevallen staan in `Planner.Shared.Tests/Email/BerichtDatumHeuristiekTests.cs`, het omhulsel is per tier getest (`FunctionApp.Tests/Processing/BerichtPipelineTests.cs`, `FunctionApp.Postgres.Tests/Processing/BerichtPipelineDatumTests.cs`). Mutatiebewijs reproduceerbaar: `scripts/ci/mutatiebewijs-1716.sh` (standaard de mutanten in `mutatiebewijs-1716.tsv`; een latere slice kiest zijn eigen lijst met `MUTATIELIJST`, voor slice 2 zie `ARCHITECTUUR-TEAMRESOLUTIE.md`; commit eerst, het script herstelt het gemuteerde bestand met `git checkout --`; eindcode 0 = alle 8 mutanten gedood; KILLED alleen bij een dotnet-samenvatting met Total > 0 en Failed > 0, een testhostcrash/afbreking/0 tests/buildfout is ERROR met eindcode 1, bewezen door `--zelftest`) |
| `FunctionApp/Email/CleanupEmailVerwerkingFunction.cs` | Wekelijkse AVG-cleanup-timer (roept twee stored procedures aan) |
| `Planner.Shared/Email/ClubAppSettingsSnapshot.cs` | #1716 slice 13: gedeelde, nullable clubinstellingen voor het dry-run-pad van de Email-tester (#677); voorkomt fallback op instellingen van een andere club |
| `Planner.Shared/Email/EmailTemplate.cs` | #1716 slice 13: gedeeld publieke sjabloonrecord (`Key`, `Onderwerp`, `Body`) dat `IAntwoordSjabloon` implementeert; beide tiers behouden hun eigen database-loader |
| `Planner.Shared/Email/EmailVerwerkingStand.cs` | #1716 slice 13: gedeelde publieke query-uitkomst voor de idempotentiecontrole. De publieke zichtbaarheid volgt het bestaande Postgres-record; het SQL Server-record was `internal`, maar de opslaginterfaces en callers zijn ook `internal`, dus dit vergrootte geen publiek tiercontract |
| `Planner.Shared/EmailSanitizer.cs` | HTML-sanitizing: `StripHtml` (inkomend), `SanitizeHtmlAllowlist`/`BouwVeiligeHtmlBody` (uitgaand), `SanitizeFoutMelding` (logging). **Tier-onafhankelijk** — beide bomen gebruiken deze klasse. *(De map `FunctionApp/Utilities/` bestaat niet meer.)* |
| `Planner.Shared/OntvangerParser.cs` | Gecommit (#765). Enige plek die een vrije-tekst-ontvangersregel omzet naar een gevalideerde, gededupliceerde lijst e-mailadressen (max 15). **Tier-onafhankelijk** |
| `Planner.Shared/EmailVerzendUitkomstClassificatie.cs` | Bevat de klasse `EmailVerzendFoutClassificatie` (let op: bestandsnaam ≠ klassenaam): classificeert een `SendReplyAsync`-exception als bewezen afwijzing of onbekende uitkomst (#1133). **Tier-onafhankelijk** |
| `FunctionApp/Admin/AdminTeambegeleidingFunction.cs` | De handmatige "doorsturen"-actie — enige bestaande "gebruiker klikt knop, mail gaat uit"-flow buiten de AI-pipeline |
| `FunctionApp/Admin/EmailTestFunction.cs` | Dry-run classifier/preview — **verstuurt niets** (zie §1.2, correctie op de aanname dat dit een verzendpad is) |
| `FunctionApp/Admin/AdminTemplatesFunction.cs` | CRUD op `dbo.EmailTemplateInstellingen` (`GET/PUT/POST .../reset`) |
| `FunctionApp/Admin/AdminEmailLogFunction.cs` + `Repositories/AdminEmailLogRepository.cs` | Leest `planner.EmailVerwerking`-metadata (nooit body/antwoord), maskeert afzender tot domein |
| `FunctionApp/Admin/AdminUitgeslotenEmailFunction.cs` + `Repositories/AdminUitgeslotenEmailRepository.cs` | CRUD op `dbo.UitgeslotenEmailAdressen` |
| `FunctionApp/Admin/EasyAuthHelper.cs` | Claims-extractie server-side: rol, naam, e-mail, club-code, correlation-id |
| `FunctionApp/Admin/AdminEndpoint.cs` | Herbruikbare wrapper (auth + correlation-scope + DB-wait + 500-fallback) — gebruikt door 2 van de 5 e-mail-gerelateerde admin-endpoints (zie §1.7) |
| `FunctionApp/Program.cs` | DI-registratie van `GraphServiceClient` (app-only credential, regel 13-22) en `IChatClient` |
| `BlazorAdmin/Pages/Teambegeleiding.razor` (+ `.razor.cs`, code-behind sinds #1322) | GUI voor de doorstuur-actie; bevat inline ontvangersveld + live-validatie (`.razor` regel 72-110, `OnbekendeAdressen()` in `.razor.cs` regel 133-142) |
| `BlazorAdmin/Pages/EmailTester.razor` | GUI voor de dry-run-tester |
| `BlazorAdmin/Pages/EmailTemplates.razor` | GUI voor template-CRUD + de gedeelde "e-mail voetnoot"-instelling (regel 20-36) |
| `FunctionApp.Tests/Email/TestDoubles/FakeEmailGraphService.cs` | Laat het huidige `IEmailGraphService`-contract zien vanuit testperspectief |

### 1.2 De drie manieren waarop een e-mail vandaag de deur uitgaat (of niet)

> **Correctie op de vooraf aangenomen kaders:** `EmailTestFunction`/`EmailTester.razor` is **geen**
> verzendpad. `EmailTestFunction.DryRun` (`FunctionApp/Admin/EmailTestFunction.cs:34-135`) roept
> nergens `IEmailGraphService` aan — het classificeert, bouwt een planner-response en een
> voorbeeldantwoord, en retourneert dat. De UI zegt het ook expliciet: *"deze test verstuurt niets
> en slaat niets op"* (`BlazorAdmin/Pages/EmailTester.razor:9-13`).

**Twee verzendpaden naar externe ontvangers** — de automatische AI-reply en de handmatige
doorstuur-actie, hieronder in de tabel. **Daarnaast bestaan er noodmailpaden naar de eigen
mailbox**, die niet in die tabel staan maar wél `IEmailGraphService.SendReplyAsync` rechtstreeks
aanroepen:

| Noodmailpad | Tier | Aanleiding |
|---|---|---|
| `Planner.Endpoints/Email/EmailNoodmailMelding.cs` (via `EmailVerwerkerFasen`, sinds #1716 slice 9; daarvoor per tier in `EmailProcessorFunction`) | beide | Database onbereikbaar; OpenAI-quota overschreden |
| `Sportlink/SportlinkContractCheckTimerFunction.cs` | beide (Postgres #1122, SQL Server #1266) | Sportlink contract-check: afwijking gedetecteerd |
| `Monitoring/DatabaseUitvalMonitorFunction.cs` | **alleen SQL Server** | Database staat langdurig gepauzeerd (#831) |

> **Relevant voor §2.2 en §4.** Het argument daar ("wat gaat er mis bij een vierde verzendpad")
> telt de verzendpaden. Die telling is sinds het schrijven van dit document opgeschoven: de
> Sportlink-contract-check is precies zo'n extra pad, en staat inmiddels op beide tiers. Een
> toekomstig `IEmailVerzendService` moet deze noodmailpaden dus óf kunnen bedienen, óf ze expliciet
> uitsluiten — met een reden. Stilzwijgend vergeten is de failure mode die dit document beschrijft.

| Aspect | Automatische AI-reply | Handmatige "doorsturen" (Teambegeleiding) |
|---|---|---|
| Trigger | Timer (`EMAIL_POLL_SCHEDULE`, sjabloonwaarde `0 */10 * * * *` = elke 10 minuten), `EmailProcessorFunction.Run` | HTTP POST, `AdminTeambegeleidingFunction.Doorsturen` |
| Graph-aanroep | `EmailGraphService.SendReplyAsync` (regel 193-256) of `.StuurTeamContactDoorAsync` (regel 271-311) voor `TeamContactOpvragen` | `EmailGraphService.StuurTeamContactDoorAsync` (regel 271-311) |
| `EmailGraphService`-constructie | Sinds #827 via DI: `context.InstanceServices.GetService<IEmailGraphService>()` (Program.cs registreert de factory zodra Graph geconfigureerd is) | **Verschilt per tier.** Postgres (productie), sinds #857/#1122: via DI, `context.InstanceServices.GetService<IEmailGraphService>()` in `FunctionApp.Postgres/Admin/AdminTeambegeleidingFunction.cs` (±regel 175), met een 503 als de service niet geregistreerd is — EgressGuard zorgt dat hij buiten productie onvoorwaardelijk ontbreekt, dus geen gefakete "verstuurd"-melding. SQL Server: nog steeds `new EmailGraphService(graphClient, loggerFactory.CreateLogger<...>())` in `FunctionApp/Admin/AdminTeambegeleidingFunction.cs` (±regel 163) |
| Afzender-mailbox | Vaste `GraphMailbox` (systeem, app-only) | Zelfde vaste `GraphMailbox` |
| Sjabloon | `EmailTemplateService` + `BerichtResponseGenerator`, incl. gedeelde `EmailVoetnoot` | Handgebouwde HTML-string met losse `WebUtility.HtmlEncode(...)`-aanroepen per veld (`FunctionApp/Admin/AdminTeambegeleidingFunction.cs:166-170`) — **geen** `EmailTemplateService`, **geen** gedeelde voetnoot |
| Ontvangerresolutie | Server-side lookup via `PlannerDataAccess.GetTeamleiderContactAsync` (automatische classificatie) | `OntvangerParser.Parse` op het vrije "Email Aan"-veld, met server-side TOP-1-fallback als het veld leeg is (regel 145-203) |
| Opt-out-check | `IEmailPersistenceService.LaadUitgeslotenAdressenAsync` (via DI-testbare laag) | Sinds #827: `context.InstanceServices.GetRequiredService<IEmailPersistenceRepository>().GetExcludedEmailAddressesAsync(clubCode)` — geïnjecteerd, geen `new` meer |
| Logging | `planner.EmailVerwerking`, rijke statusmachine (`Pogingen`, `VerzendPogingOpUtc`, `IsBeantwoord`, idempotentie) | `planner.EmailVerwerking`, **synthetische** rij met gegenereerd `MessageId` (§1.6) |
| Auth-boilerplate | N.v.t. (timer-trigger, geen `HttpRequest`) | Sinds #1350 via `AdminEndpoint.ExecuteAsync`; tot dan inline `RequireAdmin` + correlation-scope (zie §1.7) |

### 1.3 Sender identity vandaag: één vaste systeem-mailbox

`FunctionApp/Program.cs` (regels 20-31) registreert `GraphServiceClient` als singleton met een
`ClientSecretCredential` (app-only, client-credentials flow):

```csharp
var tenantId = Environment.GetEnvironmentVariable("GraphTenantId");
var clientId = Environment.GetEnvironmentVariable("GraphClientId");
var graphAppCredential = Environment.GetEnvironmentVariable("GraphClientSecret");
if (...) builder.Services.AddSingleton(new GraphServiceClient(credential));
```

`EmailGraphService` leest daarnaast de doelmailbox uit een aparte env var (`FunctionApp/Email/EmailGraphService.cs:24-25`):

```csharp
_mailbox = Environment.GetEnvironmentVariable("GraphMailbox")
    ?? throw new InvalidOperationException("GraphMailbox environment variable is niet geconfigureerd");
```

Beide zijn Function App **application settings** (niet `dbo.AppSettings`) — zie
`FunctionApp/local.settings.template.json:12-15` (`GraphTenantId`, `GraphClientId`,
`GraphClientSecret`, `GraphMailbox`). Dit is de "systeem-afzender" uit de kernvraag: één vaste
mailbox, één app-only credential, gebruikt door **beide** bestaande verzendpaden.

**Sinds #827 (2026-08-30)** is `IEmailGraphService` wél in DI geregistreerd (`Program.cs`, alleen
als Graph geconfigureerd is) en gebruikt `EmailProcessorFunction.Run` de geïnjecteerde instantie.

`AdminTeambegeleidingFunction.Doorsturen` is inmiddels **per tier verschillend**, en dat is de enige
plek waar dit document nog een openstaand gebrek beschrijft dat op de productietier al opgelost is:

- **Postgres (productie)** — sinds #857/#1122 via DI, met de EgressGuard-redenering erbij: buiten
  productie is `IEmailGraphService` onvoorwaardelijk ongeregistreerd, ook mét geconfigureerde
  Graph-secrets, en het endpoint geeft dan een 503 in plaats van een gefakete "verstuurd"-melding.
- **SQL Server** — nog steeds `new EmailGraphService(graphClient, loggerFactory.CreateLogger<…>())`.
  Dat call-site viel buiten de scope van #827 en blijft losse, kopieerbare boilerplate. Met #1266
  (tier-pariteit) is dit een concreet verschil dat nog gelijkgetrokken moet worden.

### 1.4 Wat de server al weet over de ingelogde gebruiker

`FunctionApp/Admin/EasyAuthHelper.cs` haalt vandaag al drie dingen uit de `X-MS-CLIENT-PRINCIPAL`-claims
die Easy Auth injecteert:

- `GetCallerName` (regel 87) — claim `name`
- `GetCallerEmail` (regel 94) — claim `preferred_username`, `upn` of `email`, met de expliciete
  toelichting *"Uitsluitend voor server-side gebruik ... Nooit in response terugsturen"*
- `GetClubCodeFromRequest` (regel 137) — `X-Club-Code`-header met terugval op `dbo.AppSettings`

`GetCallerEmail` wordt vandaag gebruikt als **Reply-To** (niet als afzender) in zowel de handmatige
doorstuur-actie (`AdminTeambegeleidingFunction.cs:142`) als de automatische
`TeamContactOpvragen`-flow. Er bestaat dus al server-side identiteit van de ingelogde gebruiker —
alleen nog niet gebruikt om ook als afzender te versturen.

`BlazorAdmin/Program.cs:27-45` toont de huidige MSAL-configuratie in productie:

```csharp
var apiScope = $"api://{clientId}/Admin.Access";
builder.Services.AddMsalAuthentication(options => {
    ...
    options.ProviderOptions.DefaultAccessTokenScopes.Add(apiScope);   // regel 33
    options.ProviderOptions.LoginMode = "redirect";
    options.UserOptions.RoleClaim = "roles";
})
.AddAccountClaimsPrincipalFactory<CustomUserFactory>();
```

Er wordt **uitsluitend** de eigen API-scope aangevraagd — geen Microsoft Graph-scope. Dit bevestigt
dat "verzenden als mezelf" vandaag geen enkele bouwsteen heeft, noch client-side (geen Graph-scope
in MSAL) noch server-side (geen OBO-code, geen tweede Graph-credential).

### 1.5 Layering — opgelost sinds #827 (2026-08-30)

> **Deze hele sectie gaat over de SQL Server-tier.** De Postgres-tier heeft die laagstructuur nooit
> gehad: daar is `SqlEmailPersistenceRepository` een `internal static class` zonder interface en
> zonder `EmailPersistenceService`-wrapper. De hieronder beschreven historie en oplossing gelden
> dus niet één-op-één voor de tier die in productie draait.
>
> De alinea "Vóór #827" hieronder is een **historisch verslag** van code die niet meer bestaat; lees
> hem als achtergrond, niet als huidige toestand.

**Vóór #827** gebruikte `EmailProcessorFunction` `IEmailPersistenceService` (interface, voor
testbaarheid), waarvan de enige implementatie `EmailPersistenceService` zelf weer een
`IEmailPersistenceRepository` injecteerde. De enige productie-implementatie daarvan,
`SqlEmailPersistenceRepository`, deed niets anders dan elke methode doorzetten naar een aparte
`internal static class EmailProcessingRepository` (het echte ADO.NET) — drie lagen indirectie
voor testbaarheid van precies één call-site, waarvan de binnenste twee laagjes puur pass-through
waren. Belangrijker: `AdminTeambegeleidingFunction` omzeilde deze hele laag — rechtstreeks
`new SqlEmailPersistenceRepository()` voor de opt-out-check, rechtstreeks de `static`
`EmailProcessingRepository.InsertTeambegeleidingDoorsturenAuditAsync` voor de audit-insert — buiten
elke DI-registratie om.

**Na #827:**
- `EmailProcessingRepository` bestaat niet meer als apart bestand — de ADO.NET-toegang zit nu
  rechtstreeks in `SqlEmailPersistenceRepository`
  (`FunctionApp/Email/IEmailPersistenceRepository.cs`, klasse vanaf regel 68; interface vanaf regel 26).
  Twee lagen (Service → Repository) is normale, niet-anomale layering, geen aparte sectie meer waard.
- `IEmailPersistenceRepository` en `IEmailPersistenceService` zijn beide geregistreerd in
  `Program.cs` (Singleton, via factory-registratie omdat beide implementatietypen bewust `internal`
  blijven — zie de code-comment daar voor de reden).
- `EmailProcessorFunction.Run` en `AdminTeambegeleidingFunction.Doorsturen` gebruiken beide dezelfde
  geïnjecteerde `IEmailPersistenceRepository`/`IEmailPersistenceService` — geen `new
  SqlEmailPersistenceRepository()` meer op een **call-site**. De enige overgebleven constructie is
  de DI-factory-registratie zelf (`FunctionApp/Program.cs`, ±regel 109) en de spiegel daarvan in
  `FunctionApp.Tests/Email/EmailPersistenceDiRegistrationTests.cs` — precies zoals de bullet
  hierboven beschrijft. Een kale `grep` op `new SqlEmailPersistenceRepository` geeft dus twee
  treffers, en dat is correct.
- De audit-insert (`InsertTeambegeleidingDoorsturenAuditAsync`) is nu onderdeel van
  `IEmailPersistenceRepository` zelf, niet meer van een losstaande static class.

Er is dus nu **één** toegangspatroon tot `planner.EmailVerwerking` vanuit beide call-sites, altijd
via de geïnjecteerde interface.

### 1.6 De synthetische MessageId-smell (al gedocumenteerd, nu concreet aangetoond)

`docs/EMAIL-VERWERKING.md`, sectie *Doorsturen naar de coach (#168)*, benoemt dit al expliciet:

> *"Beide schrijven wel naar dezelfde tabel `planner.EmailVerwerking`: de automatische pipeline met
> `VerzoekType = TeamContactOpvragen`, de handmatige actie met `VerzoekType =
> TeambegeleidingDoorsturen` (een synthetische audit-rij, geen echt inkomend bericht — `MessageId`
> is gegenereerd, niet afkomstig van Graph)."*

De code erachter, `SqlEmailPersistenceRepository.InsertTeambegeleidingDoorsturenAuditAsync`
(`FunctionApp/Email/IEmailPersistenceRepository.cs:156`, sinds #827 onderdeel van
`IEmailPersistenceRepository` i.p.v. een losstaande static class):

```csharp
public async Task InsertTeambegeleidingDoorsturenAuditAsync(
    string teamNaam, string aanvragerEmail, string ontvangersRegel, string clubCode)
{
    ...
    cmd.Parameters.AddWithValue("@MessageId", $"teambegeleiding-doorsturen-{Guid.NewGuid()}");
    ...
    VALUES (@MessageId, @Afzender, @Onderwerp, SYSUTCDATETIME(), 'TeambegeleidingDoorsturen',
            'AntwoordVerstuurd', 1, @VerstuurdNaar, @ClubCode, 1)
}
```

De reden staat in het commentaar erboven (regel 97-101): dit hergebruikt bewust de bestaande
30-dagen-anonimisering van `sp_CleanupEmailVerwerking` en de bestaande Email-log-pagina, "geen aparte
bewaartermijn nodig". Dat is een begrijpelijke kortetermijnkeuze, maar de tabel is ontworpen voor een
**inkomend-bericht-statusmachine** (`Pogingen`, `VerzendPogingOpUtc`, `IsBeantwoord`,
`ConversationId`, `ReplyOpVerwerkingId` — zie `Database/planner/Tables/EmailVerwerking.sql:1-38`), en
geen van die kolommen heeft een zinnige betekenis voor een eenmalige, door een beheerder
geïnitieerde verzendactie. `AdminTeambegeleidingFunction.Doorsturen` vult ze met neptransparant-
waarden (`'AntwoordVerstuurd'`, `IsBeantwoord=1`, `Pogingen=1`) puur om aan de constraints van de
tabel te voldoen. Dit is precies het "smell"-voorbeeld dat de eigenaar wil laten oplossen: een tabel
die één functie goed doet (AI-idempotentie) wordt oneigenlijk gebruikt als generieke audit-log omdat
er geen andere generieke audit-log bestaat.

### 1.7 Twee verschillende auth-boilerplate-patronen op e-mail-gerelateerde admin-endpoints

> **Opgelost in #1350.** Alle hier genoemde endpoints (en de resterende 23 andere) lopen sinds
> #1350 via `AdminEndpoint.ExecuteAsync`; alleen `theme/extract` en `geocode` roepen de poort nog
> direct aan, met een gemotiveerde allowlist-regel. Een CI-guard
> (`scripts/ci/check-endpoint-autorisatie.sh`) houdt dat zo. De analyse hieronder beschrijft de
> toestand vóór die wijziging.

`AdminEndpoint.ExecuteAsync` (`FunctionApp/Admin/AdminEndpoint.cs:19-42`) bundelt
`RequireAdmin`-guard, correlation-scope, `WaitForDatabaseAsync` en een uniforme 500-fallback. Het
wordt gebruikt door `AdminEmailLogFunction.Get` en alle drie de methoden van
`AdminUitgeslotenEmailFunction`. Het wordt **niet** gebruikt door `AdminTeambegeleidingFunction`
(4 functies — `Teams`, `Get`, `Doorsturen`, `Import`; die laatste kwam er later bij),
`EmailTestFunction.DryRun` of `AdminTemplatesFunction` (3 functies) — die acht schrijven dezelfde
vier regels (`ExtractOrCreateCorrelationId` → `RequireAdmin` → `BeginScope` → eigen try/catch)
telkens opnieuw inline. Geen functioneel probleem vandaag, wel een duidelijk voorbeeld van hoe
makkelijk boilerplate zich vermenigvuldigt zonder een verplicht patroon. **Dit patroon is identiek
op beide tiers.**

### 1.8 Templates, opt-out en logging — datamodel

| Tabel | Schema-bestand | Rol |
|---|---|---|
| `planner.EmailVerwerking` | `Database/planner/Tables/EmailVerwerking.sql` | Inkomend-bericht-statusmachine: `MessageId` (`UNIQUE`), `Status`, `Pogingen`, `VerzendPogingOpUtc` (#716), `IsBeantwoord` (#718 — overleeft anonimisering, in tegenstelling tot `VerstuurdNaar`), `VerzoekType`, `ClubCode` |
| `dbo.EmailTemplateInstellingen` | `Database/dbo/Tables/EmailTemplateInstellingen.sql` | Per-club DB-override van hardcoded default-templates, uniek op `(TemplateKey, ClubCode)` |
| `dbo.UitgeslotenEmailAdressen` | `Database/dbo/Tables/UitgeslotenEmailAdressen.sql` | Opt-out-lijst, uniek op `(EmailAdres, ClubCode)` |
| `avg.Teambegeleiding` | `Database/avg/Tables/Teambegeleiding.sql` | Bron van teambegeleider-emailadressen: `Team`, `Teamrol`, `Naam`, `Emailadres`, `Telefoonnummer`, `ClubCode`. Gevuld via CSV-import (`AdminTeambegeleidingFunction.Import`), **geen FK** naar andere tabellen — puur een opgeslagen contactenlijst per club |

> **Deze schemakolom is de SQL Server-tier.** Op de Postgres-tier heten dezelfde objecten
> `planner.emailverwerking`, `public.emailtemplateinstellingen`, `public.uitgeslotenemailadressen`
> en `avg.teambegeleiding` (lowercase, `docs/ARCHITECTUUR-DATABASE-TIERS.md` §3), en staan ze in
> `Database.Postgres/migrations/` in plaats van in losse `.sql`-bestanden per tabel. Een nieuwe
> tabel uit §3/§4 heeft dus **twee** schemawijzigingen nodig — en op Postgres bovendien een
> `ALTER TABLE … ENABLE ROW LEVEL SECURITY;` in dezelfde migratie (#1198, door CI afgedwongen).

`sp_CleanupEmailVerwerking` (`Database/planner/System Stored Procedures/sp_CleanupEmailVerwerking.sql:1-72`)
is het bestaande, te repliceren AVG-patroon: rijen tussen 30-90 dagen oud worden geanonimiseerd
(`Afzender`, `Onderwerp`, `VerstuurdNaar`, `EmailBody`, `AntwoordEmail`, `PlannerResponse`,
`GeextraheerdeData`, `FoutMelding` → `NULL`/placeholder), rijen ouder dan 90 dagen worden verwijderd.
`IsBeantwoord` en `VerzendPogingOpUtc` worden bewust **nooit** aangeraakt (regel 17-22) — dat zijn
geen persoonsgegevens en dragen twee harde functionele grenzen (replydetectie,
dubbel-verzend-preventie).

### 1.9 Bestaande testdekking (`FunctionApp.Tests/Email/`)

`BerichtResponseGeneratorClubSettingsTests.cs`, `BerichtResponseGeneratorOmhulselTests.cs` (de veldtypetests staan sinds #1758 als
`BerichtAntwoordGeneratorVeldTypeTests.cs` in `Planner.Shared.Tests/Email/`),
`EmailBatchFilterServiceTests.cs`, `EmailClassificationServiceTests.cs`, `EmailHardeningTests.cs`,
`EmailIdempotentieTests.cs`, `EmailPersistenceDiRegistrationTests.cs`,
`EmailPersistenceServiceTests.cs`, `EmailProcessorFasenTests.cs` (omhulsel van de tierpoort),
`EmailProcessorFunctionTests.cs`, `EmailReplyPolicyServiceTests.cs`, `EmailSanitizerTests.cs`,
`EmailTemplateServiceTests.cs`, `MultiDatumAfsluitzinTests.cs`, `ReplyPolicyTests.cs`,
`TestDoubles/{FakeEmailGraphService,FakeEmailPersistenceRepository,FakeNoodmailThrottleStore,RecordingEmailPersistenceService,RecordingLogger}.cs`.

Plus `FunctionApp.Tests/Utilities/OntvangerParserTests.cs` (gecommit): 12 testmethoden — 10 `[Fact]`
en 2 `[Theory]` met samen 7 `InlineData`-gevallen — die het volledige gedrag van
`OntvangerParser.Parse` vastleggen (naam+adres, kaal adres, `;`/`,`-scheiding, deduplicatie, max 15,
foutmeldingen per ongeldig fragment).

> **De Postgres-tier heeft een eigen, parallelle testboom** onder `FunctionApp.Postgres.Tests/Email/`
> met o.a. `ReplyPolicyTests.cs`, `EmailBatchFilterServiceTests.cs`,
> `EmailClassificationServiceTests.cs`, `EmailHardeningTests.cs`,
> `EmailProcessorFunctionIntegrationTests.cs`, `EmailProcessorFasenTests.cs`,
> `EmailReplyPolicyServiceIntegrationTests.cs` en een eigen `TestDoubles/`. Een wijziging aan
> gedeeld e-mailgedrag hoort in beide testbomen te landen.

De typevorm van `ClubAppSettingsSnapshot`, `EmailTemplate` en `EmailVerwerkingStand` wordt eenmalig
vastgelegd in `Planner.Shared.Tests/Email/EmailRecordContractTests.cs`; dat test de gedeelde records
zonder de tier-eigen persistence- of generator-tests samen te voegen.

### 1.10 Terzijde: documentatie-gap uit dit onderzoek — inmiddels gedicht

> **Opgelost.** Deze sectie meldde dat `docs/API.md` de endpoints `/beheer/email-log`,
> `/beheer/uitgesloten-emails` en `/beheer/templates` niet documenteerde. Dat klopt niet meer:
> alle drie staan er inmiddels in (`docs/API.md`, de admin-endpointtabel). Ook het aantal in het
> root-`AGENTS.md` is bijgesteld — de spec dekt daar nu 74 routes, niet 51.
>
> Wat blijft staan is de onderliggende regel, en die is normatief: een nieuw
> `/api/beheer/email/send`-endpoint uit §6.7 hoort in dezelfde commit in `docs/API.md` én in
> `docs/api-standaarden/openapi.yaml`/`.json` te landen.

### 1.11 Gedeelde afhandeling rond de verwerkingsrij (#1650)

De afhandeling rond de verwerkingsrij van één inkomend bericht staat sinds #1650 één keer in
`Planner.Shared/Email/` in plaats van woordelijk per tier in `EmailProcessorFunction.Fouten.cs`,
`.Verwerking.cs` en `.Noodmail.cs`:

| Gedeeld bestand | Inhoud |
|---|---|
| `VerwerkingsBesluit.cs` | het besluit-enum, de regelvolgorde van het idempotentiebesluit (#712/#716) en `MaxPogingen`; plus het typevrije record `EmailVerwerkingStandInfo` |
| `EmailVerwerkingsAfhandeling.cs` | verwerkingsId bepalen, classificatiefout vastleggen, verwerkingsfout vastleggen, buiten-scope-afhandeling, opgeven na te veel pogingen en een onbekende verzenduitkomst ter beoordeling neerleggen; achter de poorten `IEmailVerwerkingOpslag` en `IEmailMailboxActies` |
| `EmailFoutCategorie.cs` | herkenning van een OpenAI-quotafout en de privacy-veilige foutomschrijving (#425) |

Per tier blijft een dunne adapter in `Email/EmailVerwerkingAdapters.cs`. Die vertaalt naar de eigen
persistentie (`IEmailPersistenceService` op SQL Server, `SqlEmailPersistenceRepository` met
verbinding en clubcode op Postgres), naar de eigen statusenum en exceptionklasse
(`DubbeleMessageIdException`), en naar Graph. `EmailIdempotentie.IsDefinitief` blijft per tier
omdat deze beslissing per tier in `EmailProcessorFunction` blijft; de query-uitkomst `EmailVerwerkingStand` is sinds #1716 slice 13 gedeeld (net als de `EmailStatus`-enum sinds slice 5). De interne methodes van `EmailProcessorFunction`
behouden hun signatuur, dus de bestaande tests per tier dekken het gedrag ongewijzigd.

**Fase-orkestratie (#1716 slice 9, samen met #1271).** De fasen van `EmailProcessorFunction` staan sinds
slice 9 eenmalig in `Planner.Endpoints/Email/EmailVerwerkerFasen.cs`, de noodmails in `EmailNoodmailMelding.cs`.
De oude blokkade (per tier eigen domeintypen) is opgelost zonder typesamenvoeging: de orkestratie is generiek over
het bericht (`IInkomendBericht` in `Planner.Shared/Email/BerichtAntwoordPoorten.cs`, door beide `InkomendBericht`-
klassen geïmplementeerd) en krijgt alles wat database, Graph, AI of instellingen raakt via de poort
`IEmailVerwerkerPoort<TBericht>`; de tier-`INoodmailThrottleStore` erft `INoodmailThrottlePoort` (DI ongewijzigd).
Geen gedeelde providerabstractie: er zit nergens een SQL-verbinding achter één interface, elke tier houdt zijn eigen
databasecode, en `EmailGraphService` blijft de enige Graph-adapter per tier. Tierverschillen die bewust behouden
zijn: een ontbrekende `IChatClient` gooit op SQL Server en stopt de poll stil op Postgres (#857); fase 2 controleert
op SQL Server de teamlijst (`TeamlijstGereedheid`) en ververst op Postgres de canonieke teamlijst. Tests:
`Planner.Endpoints.Tests/Email/` (orkestratie en noodmails), per tier `EmailProcessorFasenTests` (omhulsel);
mutatiebewijs `MUTATIELIJST=scripts/ci/mutatiebewijs-1716-slice9.tsv scripts/ci/mutatiebewijs-1716.sh`. Sinds slice 12
(zie issue #1929) staat de volledige berichtorkestratie eenmalig in `Planner.Endpoints/Email/EmailBerichtVerwerking.cs`.
De getypeerde `IEmailBerichtPoort<TBericht>` bindt de bestaande tieropslag, planner, templates en AI; buiten-scope
blijft via `EmailVerwerkingKoppeling` bij `EmailVerwerkingsAfhandeling`. Trace-finally, correctiefoutgrenzen,
uitgestelde reply-instellingen en notificaties na een verstuurd antwoord blijven gelijk. De bestaande interne
processorhelpers blijven beschikbaar. Gedeelde gevallen en foutgrenzen staan in `EmailBerichtVerwerking*Tests`;
mutatiebewijs: `MUTATIELIJST=scripts/ci/mutatiebewijs-1716-slice12.tsv scripts/ci/mutatiebewijs-1716.sh`.
Sinds slice 11 staan de filterbesluiten eenmalig in
`Planner.Shared/Email/EmailBatchFilterKern.cs`; de tieromhulsels leveren de eigen headers en Graph-adapter.
Sinds slice 10 staat `EmailClassificationService` als dunne tier-adapter rond `Planner.Endpoints/Email/EmailClassificationBatchProcessor.cs`;
de gedeelde batchgevallen staan in `Planner.Endpoints.Tests/Email/EmailClassificationBatchProcessorTests.cs`,
de bestaande adaptergevallen blijven per tier getest. Mutatiebewijs: `MUTATIELIJST=scripts/ci/mutatiebewijs-1716-slice10.tsv scripts/ci/mutatiebewijs-1716.sh`.
De filterkern en beide tieromhulsels hebben aparte unit-/karakterisatietests; mutatiebewijs:
`MUTATIELIJST=scripts/ci/mutatiebewijs-1716-slice11.tsv scripts/ci/mutatiebewijs-1716.sh`.
Sinds slice 14 staan `MessageId`, `Afzender`, `AfzenderNaam`, `Onderwerp`, `OntvangstDatum` en `InternetHeaders`
eenmalig in `InkomendBerichtBasis`. De tierklassen bewaren alleen `ConversationId` en `Body` en hun eigen
nullability/defaults; SQL Server blijft niet sealed, Postgres sealed. Expliciete propertyvolgorde voor beide
serializers voorkomt dat overerving de JSON-volgorde verandert. De oorspronkelijke en nieuwe concrete modellen
slagen voor dezelfde goldens (standaard, gevuld, ontbrekende velden en expliciete nullwaarden), inclusief
naamruimte, interfaces, setters en read/write-nullability. Tests: `InkomendBerichtContractTests` op beide tiers;
mutatiebewijs: `MUTATIELIJST=scripts/ci/mutatiebewijs-1716-slice14.tsv scripts/ci/mutatiebewijs-1716.sh`.
Deze extractie verwijdert zes dubbele velddeclaraties, maar verlaagt de gemeten tierduplicatie niet:
`BerichtModels.cs` en `EmailModels.cs` hebben verschillende bestandsnamen en waren geen gemeten paar.
Na de voorafgaande verlaging bij #1934 bedraagt de geïntegreerde meting 3736 tierregels en 536 interne regels.
De plafonds en de mapping blijven voor deze extractie gelijk.

---

## 2. Probleemanalyse

### 2.1 Wat kost het vandaag om e-mail aan een nieuw scherm toe te voegen?

Om een derde scherm (bijv. "stuur bericht naar alle ouders van een team") e-mail te laten versturen,
moet een developer vandaag zelf:

1. Een nieuwe `HttpTrigger`-functie schrijven met de auth-boilerplate met de hand kopiëren (§1.7 —
   twee patronen om uit te kiezen, geen duidelijke standaard).
2. `GraphServiceClient` uit `context.InstanceServices` halen en zelf `new EmailGraphService(...)`
   construeren (§1.3).
3. Zelf beslissen hoe de ontvangerslijst gevalideerd wordt: `OntvangerParser` hergebruiken (goed) of
   een eigen validatie schrijven (waarschijnlijk, want er is geen hogere-orde-service die parse +
   opt-out-check combineert).
4. Zelf de opt-out-lijst raadplegen via de geïnjecteerde `IEmailPersistenceRepository` (sinds #827
   consistent, zie §1.5) — die is intern nog steeds gericht op de AI-pipeline-datamodel-vorm, niet
   een vrij herbruikbare, generieke opt-out-service voor een willekeurig nieuw verzendpad.
5. Zelf de HTML-body bouwen: `EmailTemplateService` (ontworpen rond de vaste classificatie-keys van
   de AI-pipeline, niet vrij herbruikbaar) of, zoals vandaag, handmatige string-interpolatie met
   losse `HtmlEncode`-aanroepen (§1.2) — zonder de gedeelde `EmailVoetnoot`.
6. Zelf beslissen waar de verzending gelogd wordt: nóg een synthetische rij in
   `planner.EmailVerwerking` (de smell herhalen, §1.6) of een eigen nieuwe tabel (de audit
   versnipperen over meerdere plekken, waardoor de bestaande Email-log-pagina niet meer het volledige
   beeld toont).
7. Zelf een Blazor-formulier bouwen — er bestaat geen herbruikbaar `<EmailComposer>`-component,
   alleen de inline implementatie in `Teambegeleiding.razor`.

Dat zijn zeven zelfstandige beslissingen, waarvan er vandaag voor minstens vier al **twee**
verschillende precedenten in de bestaande code staan (auth-boilerplate, opt-out-toegang,
body-opbouw, logging-doel). Een derde precedent zou de inconsistentie niet oplossen maar
vermeerderen.

### 2.2 Wat gaat er concreet mis bij een vierde verzendpad?

- **Auth-boilerplate**: een derde patroon naast de twee uit §1.7 is waarschijnlijker dan dat iemand
  de bestaande twee eerst opruimt.
- **Opt-out-check kan stilzwijgend ontbreken.** Er is geen enkele plek die een nieuwe schrijver
  dwingt de uitsluitingslijst te raadplegen — `AdminTeambegeleidingFunction` deed het toevallig wél
  (rechtstreeks, §1.5), maar niets in de architectuur verplicht dat voor een vijfde call-site. Een
  vergeten opt-out-check is een AVG-incident, geen stijlfout.
- **Logging vertakt zich verder.** Zonder een generieke tabel is de keuze: nóg een synthetische
  `planner.EmailVerwerking`-rij (de statusmachine-kolommen worden voor steeds meer betekenissen
  misbruikt) óf een geheel nieuwe, ad-hoc tabel per scherm (de Email-log-pagina in de Admin GUI
  toont dan nog maar een deel van "alle e-mailactiviteit").
- **Body-opbouw divergeert verder.** De handmatige doorstuur-actie mist vandaag al de gedeelde
  `EmailVoetnoot` die de automatische pipeline wél toepast (`EmailTemplates.razor:20-23` beschrijft
  'm als *"wordt automatisch onder elke uitgaande e-mail geplaatst"* — dat klopt dus vandaag al niet
  voor het tweede verzendpad). Een derde/vierde pad zou waarschijnlijk een derde stijl van
  HTML-opbouw introduceren.
- **Geen enkel bestaand contract ondersteunt een afzenderkeuze.** `IEmailGraphService.SendReplyAsync`
  en `.StuurTeamContactDoorAsync` versturen altijd via de vaste `GraphMailbox` (§1.3). Om "verzenden
  als mezelf" toe te voegen aan een van de twee bestaande paden zou je het contract van
  `IEmailGraphService` moeten wijzigen — met impact op de andere, ongerelateerde aanroeper. Een
  nieuw scherm zou dus per definitie een derde, incompatibel send-pad nodig hebben tenzij er een
  afzender-parameter in het stabiele contract komt (§3.2).

---

## 3. Doelarchitectuur — de e-mail module

### 3.0 Uitgangspunt: verbouwen, niet herbouwen

`EmailSanitizer`, `OntvangerParser` en `EmailTemplateService` zijn al puur, los en getest — die
worden hergebruikt, niet herschreven. `planner.EmailVerwerking` en de volledige AI-statusmachine
(`EmailProcessorFunction`, `IEmailPersistenceRepository`/`SqlEmailPersistenceRepository`,
`EmailPersistenceService`, `EmailReplyPolicyService`, `EmailIdempotentie`, `EmailBatchFilterService`,
`EmailClassificationService`) blijven **ongewijzigd** — ze zijn functioneel compleet voor hun eigen
scope (inkomende post) en hebben geen enkele architecturale reden om te migreren. Alleen de
synthetische-audit-insert (§1.6) verdwijnt eruit.

De namespace `SportlinkFunction.Email` wordt vandaag gebruikt door 16 testbestanden en tientallen
call-sites. Een verhuizing naar een nieuwe top-level map `FunctionApp/EmailModule/` zou een grote,
risicovolle diff zijn voor geen functioneel voordeel. In plaats daarvan: nieuwe submappen ónder het
bestaande `FunctionApp/Email/`.

### 3.1 Nieuwe mapstructuur

```
FunctionApp/Email/
├── Verzending/                        (NIEUW)
│   ├── IEmailVerzendService.cs        — het stabiele verzend-contract
│   ├── EmailVerzendService.cs         — implementatie; wrapt IEmailGraphService
│   ├── EmailVerzendOpdracht.cs        — record: ontvangers, onderwerp, body, afzender, bcc, bijlage
│   ├── AfzenderStrategie.cs           — Systeem | IngelogdeGebruiker(...) | GedeeldPostvak(...)
│   └── EmailOorsprong.cs              — enum: AutomatischeAiReply, TeambegeleidingDoorsturen, GenericComposer, ...
├── Ontvangers/                        (NIEUW, bouwt voort op de bestaande OntvangerParser)
│   ├── OntvangerResolutieService.cs   — parse + opt-out-check in één aanroep
│   └── IUitsluitingslijstRepository.cs — verplaatste GetExcludedEmailAddressesAsync-query
├── Logging/                           (NIEUW)
│   ├── IEmailLogService.cs
│   └── EmailLogService.cs             — schrijft naar dbo.EmailLog (§3.4)
├── EmailTemplateService.cs            (ONGEWIJZIGD, blijft hier)
├── EmailGraphService.cs / IEmailGraphService.cs   (ONGEWIJZIGD — interne Graph-adapter, niet meer
│                                        rechtstreeks door nieuwe call-sites aangeroepen)
├── EmailBijlage.cs                    (ONGEWIJZIGD)
└── ... (AI-pipeline-bestanden ONGEWIJZIGD: EmailProcessorFunction, IEmailPersistenceRepository.cs,
        EmailPersistenceService, BerichtAiService, BerichtResponseGenerator,
        EmailReplyPolicyService, EmailBatchFilterService, EmailClassificationService,
        CleanupEmailVerwerkingFunction)

FunctionApp/Utilities/
├── OntvangerParser.cs                 (ONGEWIJZIGD — puur, blijft hier, wordt aangeroepen door
│                                        Ontvangers/OntvangerResolutieService.cs)
└── EmailSanitizer.cs                  (ONGEWIJZIGD)
```

### 3.2 Eén stabiel verzend-contract

```csharp
namespace SportlinkFunction.Email.Verzending;

public interface IEmailVerzendService
{
    Task<EmailVerzendResultaat> VerstuurAsync(EmailVerzendOpdracht opdracht, ILogger log);
}

public sealed record EmailVerzendOpdracht(
    IReadOnlyList<string> Ontvangers,
    string Onderwerp,
    string Body,                    // platte tekst of eigen-opmaak-HTML — zelfde detectie als
                                     // EmailSanitizer.BouwVeiligeHtmlBody (Planner.Shared/EmailSanitizer.cs:123)
    AfzenderStrategie Afzender,
    EmailOorsprong Oorsprong,
    string ClubCode,
    string? BronScherm = null,      // bijv. "Teambegeleiding", "EmailComposer" — voor dbo.EmailLog
    string? ReplyTo = null,
    IReadOnlyList<string>? Bcc = null,
    EmailBijlage? Bijlage = null,
    string? ConversationId = null);

public abstract record AfzenderStrategie
{
    private AfzenderStrategie() { }
    public sealed record Systeem : AfzenderStrategie;
    public sealed record IngelogdeGebruiker(string GebruikerEmail) : AfzenderStrategie;
    public sealed record GedeeldPostvak(string GebruikerEmail, string PostvakAdres) : AfzenderStrategie;
}

public enum EmailOorsprong
{
    AutomatischeAiReply,
    TeambegeleidingDoorsturen,
    GenericComposer
    // toekomstige schermen voegen hier een waarde toe — nooit een nieuwe tabel of regex
}

public sealed record EmailVerzendResultaat(bool Verstuurd, string? FoutMelding);
```

`IEmailGraphService` blijft bestaan als interne Graph-SDK-adapter met zijn huidige twee
verzendmethoden, **uitsluitend** voor de AI-pipeline (die al zijn eigen `VerzendPoging`-markers om de
Graph-call heen heeft gebouwd, specifiek voor de idempotentie van herhaalde polls — dat hoort niet
in de nieuwe generieke laag thuis en verandert niet, zie §4 Fase 1). `EmailVerzendService` is een
nieuwe, dunnere adapter ernaast voor **alle nieuwe call-sites**, en:

1. roept `OntvangerResolutieService` aan (parse + opt-out, §3.3);
2. roept `EmailSanitizer.BouwVeiligeHtmlBody` aan op de body;
3. kiest op basis van `AfzenderStrategie` tussen de bestaande app-only `GraphServiceClient`
   (`Systeem`) en — ná §3.6 — een per-gebruiker Graph-aanroep (`IngelogdeGebruiker` of
   `GedeeldPostvak`, zie §3.6 "Optie A2");
4. roept `IEmailLogService` aan, vóór én na de verzending (zelfde vroeg-vastleggen-patroon als
   `MarkeerVerzendPogingAsync`/`WisVerzendPogingAsync` in de AI-pipeline, maar generiek).

### 3.3 Ontvanger-resolutielaag

```csharp
public sealed class OntvangerResolutieService(IUitsluitingslijstRepository uitsluitingslijst)
{
    public async Task<OntvangerResolutieResultaat> ResolveAsync(string ruweRegel, string clubCode)
    {
        var parseResultaat = OntvangerParser.Parse(ruweRegel);
        if (!parseResultaat.IsValid)
            return OntvangerResolutieResultaat.Ongeldig(parseResultaat.FoutMelding!);

        var uitgesloten = await uitsluitingslijst.GetExcludedEmailAddressesAsync(clubCode);
        var geweigerd = parseResultaat.Emailadressen.Where(uitgesloten.Contains).ToList();
        return geweigerd.Count > 0
            ? OntvangerResolutieResultaat.Ongeldig($"Op de uitsluitingslijst: {string.Join(", ", geweigerd)}")
            : OntvangerResolutieResultaat.Geldig(parseResultaat.Emailadressen);
    }
}
```

`IUitsluitingslijstRepository` verplaatst de bestaande `GetExcludedEmailAddressesAsync(clubCode)`-query
(vandaag in `SqlEmailPersistenceRepository`, `FunctionApp/Email/IEmailPersistenceRepository.cs`) naar een
eigen, kleine interface zodat zowel de AI-pipeline als elk nieuw scherm hem via DI krijgen. Sinds
#827 injecteert `AdminTeambegeleidingFunction` hiervoor al `IEmailPersistenceRepository` (niet meer
`new SqlEmailPersistenceRepository()`) — deze toekomstige stap zou de opt-out-query verder
loskoppelen van de rest van het (grotere, AI-pipeline-gerichte) repository-oppervlak. Dit is de
bouwsteen die §2.2's "opt-out-check kan stilzwijgend ontbreken"-risico wegneemt: één plek die parse
+ uitsluiting combineert, niet twee losse stappen die een nieuwe call-site apart moet onthouden.

### 3.4 Eén generiek logging-schema — nieuwe tabel, niet `planner.EmailVerwerking`

`planner.EmailVerwerking` blijft **ongewijzigd** en uitsluitend voor de AI-verwerkingsstatusmachine.
De kolommen (`Pogingen`, `VerzendPogingOpUtc`, `IsBeantwoord`, `ReplyOpVerwerkingId`) hebben geen
zinnige waarde voor een simpele uitgaande-mail-log, en de synthetische-MessageId-truc (§1.6) bestaat
precies omdat iemand die tabel toch hergebruikte voor iets dat er functioneel niet in past. In plaats
daarvan een nieuwe tabel (schema hieronder is functioneel leidend; schema-keuze `dbo` vs. `planner`
is een implementatiedetail):

```sql
CREATE TABLE [dbo].[EmailLog] (
    [Id]              INT IDENTITY(1,1) NOT NULL,
    [Richting]        NVARCHAR(20)   NOT NULL,   -- 'Uitgaand' (inkomend blijft planner.EmailVerwerking)
    [Oorsprong]       NVARCHAR(50)   NOT NULL,   -- EmailOorsprong-enum als string
    [BronScherm]      NVARCHAR(100)  NULL,       -- 'Teambegeleiding', 'EmailComposer', ...
    [AfzenderType]    NVARCHAR(20)   NOT NULL,   -- 'Systeem' | 'IngelogdeGebruiker' | 'GedeeldPostvak'
    [AfzenderAdres]   NVARCHAR(200)  NULL,       -- IngelogdeGebruiker: diens eigen adres. GedeeldPostvak:
                                                  -- het postvak-adres waar de mail als/namens is verstuurd.
                                                  -- persoonsgegeven
    [UitvoerendeGebruiker] NVARCHAR(200) NULL,   -- ALTIJD gevuld bij GedeeldPostvak, ook bij Send As waar
                                                  -- Graph zelf sender/from niet uit elkaar houdt (§3.6
                                                  -- Optie A2) — dit veld is dan de enige plek waar de
                                                  -- werkelijke afzender nog vastligt; persoonsgegeven
    [Onderwerp]       NVARCHAR(500)  NOT NULL,
    [Ontvangers]      NVARCHAR(1000) NULL,       -- persoonsgegeven, zelfde 30-dagenregel als VerstuurdNaar
    [Status]          NVARCHAR(20)   NOT NULL,   -- 'Verstuurd' | 'Mislukt'
    [FoutMelding]     NVARCHAR(1000) NULL,
    [ClubCode]        NVARCHAR(20)   NOT NULL CONSTRAINT [CK_EmailLog_ClubCode] CHECK (LEN([ClubCode]) > 0),
    [mta_inserted]    DATETIME2      NOT NULL CONSTRAINT [DF_EmailLog_Ins] DEFAULT GETUTCDATE(),
    CONSTRAINT [PK_EmailLog] PRIMARY KEY CLUSTERED ([Id] ASC)
);
```

Plus een nieuwe `sp_CleanupEmailLog` die exact hetzelfde 30-dagen-anonimiseren/90-dagen-verwijderen-
patroon toepast als `sp_CleanupEmailVerwerking` (`Database/planner/System Stored
Procedures/sp_CleanupEmailVerwerking.sql:1-72`): geanonimiseerd worden `AfzenderAdres`,
`UitvoerendeGebruiker` en `Ontvangers`; **nooit aangeraakt**: `Status` en `Oorsprong` (geen persoonsgegevens, wel nodig om te
blijven rapporteren "hoeveel e-mails zijn er verstuurd"). Aanroepen vanuit dezelfde wekelijkse timer
als `CleanupEmailVerwerkingFunction` (of een eigen timer met identiek schema).

`AdminEmailLogFunction`/`AdminEmailLogRepository` wordt **uitgebreid**, niet vervangen: een `UNION`
over `planner.EmailVerwerking` (inkomend, AI) en `dbo.EmailLog` (uitgaand, handmatig + generiek) zodat
de bestaande Email-log-pagina in de Admin GUI één plek blijft voor "alle e-mailactiviteit", nu met een
expliciete `Richting`-kolom in plaats van impliciet afgeleid uit `VerzoekType ==
'TeambegeleidingDoorsturen'`.

### 3.5 Herbruikbaar admin-endpoint + Blazor-component

- **Backend:** nieuw `FunctionApp/Admin/AdminEmailFunction.cs` — `POST /api/beheer/email/send`,
  gebruikt `AdminEndpoint.ExecuteAsync` (het bestaande wrapper-patroon uit `AdminEndpoint.cs`, zie
  §1.7 — deze migratie is een goed moment om de twee patronen gelijk te trekken). Body-DTO:
  `{ ontvangers, onderwerp, bericht, bronScherm, afzender: "systeem" | "zelf" }`. Valideert via
  `OntvangerResolutieService`, roept `IEmailVerzendService.VerstuurAsync` aan.
- **Frontend:** nieuw herbruikbaar component `BlazorAdmin/Shared/EmailComposer.razor`, analoog aan
  het bestaande `TimeInput.razor`-patroon (AGENTS.md, "Architectuurinvarianten" (codekwaliteit regel 4): altijd via
  TimeHelper + TimeInput). Eén component bundelt: het ontvangersveld + live-validatie (het patroon
  dat nu inline in `Teambegeleiding.razor:72-110`/`OnbekendeAdressen()` (in `Teambegeleiding.razor.cs`,
  regel 133-142) staat) +
  onderwerp/body + verstuur-knop + (na §3.6) een "Van"-dropdown.

Voorbeeld van een toekomstige "stekker"-aanroep vanuit een nieuw scherm:

```razor
@* Nieuw scherm, bijv. BlazorAdmin/Pages/OuderCommunicatie.razor *@
<EmailComposer BronScherm="OuderCommunicatie"
               StandaardOntvangers="@ouderEmailadressen"
               OnVerstuurd="@(() => succesBoodschap = "Verstuurd.")" />
```

Geen nieuwe sanitizing, geen nieuwe ontvangerparser, geen nieuwe logging-tabel, geen nieuwe
auth-boilerplate — het scherm levert alleen de ontvangerslijst en een `BronScherm`-label aan.

### 3.6 Afzenderstrategie — de kernbeslissing

#### Optie A — Server-side On-Behalf-Of (OBO)

1. De bestaande Entra App Registration van de Function App (die vandaag `api://{clientId}/Admin.Access`
   blootstelt, `BlazorAdmin/Program.cs:28`) krijgt een API-permission **Mail.Send (Delegated)**
   richting Microsoft Graph. Volgens de Microsoft Graph permissions reference is hiervoor geen
   tenant-admin-consent verplicht om de permission te *declareren*
   (`AdminConsentRequired: No` voor het delegated `Mail.Send`-scope), maar behandel dit in de praktijk
   altijd als consent-plichtig voor een productie-app.
2. Diezelfde App Registration heeft een **client secret of certificate** nodig (een
   `ConfidentialClientApplication`) om `AcquireTokenOnBehalfOf` te kunnen aanroepen.
3. Backend gebruikt `Microsoft.Identity.Client`
   (`IConfidentialClientApplication.AcquireTokenOnBehalfOf(scopes, new
   UserAssertion(binnenkomendBearerToken))`) om het binnenkomende token in te wisselen voor een
   Graph-token met scope `Mail.Send`.
4. Met dat Graph-token: `graphClient.Me.SendMail.PostAsync(...)` — verstuurt als de ingelogde
   gebruiker, verschijnt in diens eigen Verzonden Items (bevestigd via Microsoft Graph-documentatie
   over `sendMail`-gedrag).

> **Open technisch risico — geverifieerd via Microsoft Learn, nog niet via een spike in dit project:**
> OBO vereist dat het binnenkomende bearer-token (audience `api://{clientId}/Admin.Access`, vandaag
> gevalideerd door Easy Auth) ongewijzigd als `UserAssertion` bij de functiecode aankomt. Easy Auth
> injecteert bevestigd `X-MS-CLIENT-PRINCIPAL` voor elke request met een geldig token
> (`EasyAuthHelper.cs`), maar Microsoft's documentatie over het doorgeven van het ruwe access-token
> (`X-MS-TOKEN-AAD-ACCESS-TOKEN`, zie *"Manage OAuth tokens in Azure App Service"*) beschrijft een
> ANDER scenario: Easy Auth voert daar zelf de login-redirect uit en beheert een eigen token store.
> Dit project gebruikt die flow niet — de SPA doet zelf MSAL en stuurt een kant-en-klaar bearer-token
> mee; Easy Auth valideert alleen ("AllowAnonymous"-modus, zie root-`AGENTS.md`). Of de originele,
> ruwe `Authorization`-header in die configuratie ongewijzigd bij de Function-code aankomt (nodig als
> OBO-assertion) is in dit project **niet geverifieerd**. **Vereiste spike vóór implementatie:** log
> in een testfunctie de ruwe `Authorization`-header van een binnenkomend admin-request en controleer
> of dat token bruikbaar is als OBO-assertion (`aud`-claim, scope). Dit is exact het soort
> Azure-auth-mechaniek waarvoor het root-`AGENTS.md` verplicht stelt Microsoft Learn te raadplegen
> vóór implementatie — dat is hierboven gedaan, met als uitkomst "een expliciete verificatiestap
> nodig", geen kant-en-klaar antwoord.

**Kostenimplicatie:** geen. Mail.Send (delegated) valt, net als de huidige app-only permission,
binnen de bestaande M365-licentie — er komt geen nieuwe Azure-resource bij. Wel: een nieuwe Entra
API-permission-configuratie, die volgens de AGENTS.md-regel "Entra nooit via de Portal" (verify/configure via
scripts) via `scripts/azure/Configure-EntraApp.ps1` moet lopen, niet via handmatige
Portal-clicks. Een nieuwe delegated Graph-permission + een OBO-token-exchange is een nieuwe
aanvalsoppervlakte (tokenlekken, scope-creep) en vereist een expliciete CISO security-review vóór
productie, conform de Security Gate.

#### Optie A2 — OBO namens een gedeeld postvak (Send As / Send on Behalf)

Variant op Optie A, geen alternatief ervoor: dezelfde OBO-tokenwissel (§3.6 Optie A, stap 2-3) blijft
nodig, maar het Graph-token wordt gebruikt om te versturen **namens een gedeeld postvak** waar de
ingelogde gebruiker rechten op heeft, in plaats van namens zichzelf. Relevant als meerdere
beheerders willen mailen vanuit één herkenbaar clubadres (bijv. `wedstrijdzaken@[club-domein]`) zonder
terug te vallen op de vaste systeem-mailbox (die geen persoonlijke identiteit van de afzender kent).

Gegrond via Microsoft Learn (Graph permissions reference + *"Send Outlook messages from another
user"*, `learn.microsoft.com/graph/outlook-send-mail-from-other-user`):

1. **Aparte Graph-permissie:** niet `Mail.Send` maar delegated **`Mail.Send.Shared`**
   (`AdminConsentRequired: No` volgens de referentie; ook hier in de praktijk behandelen als
   consent-plichtig). Moet, net als `Mail.Send` bij Optie A, via `scripts/azure/Configure-EntraApp.ps1`
   worden toegevoegd — nooit handmatig in de Portal.
2. **Exchange-rechten zijn een harde voorwaarde die deze applicatie niet kan afdwingen of verlenen.**
   De ingelogde gebruiker moet in Exchange Online zelf **Send As** of **Send on Behalf** hebben op dat
   specifieke gedeelde postvak — gezet door de tenant-/M365-beheerder (EAC-mailboxdelegatie of
   `Set-Mailbox -GrantSendOnBehalfTo`), volledig buiten onze Entra-configuratiescripts om. Ontbreekt
   dat recht, dan geeft Graph `ErrorSendAsDenied` terug — de backend moet dit vertalen naar een nette
   foutmelding, geen crash (uitbreiding van open vraag §5.4).
3. **Send As vs. Send on Behalf — verschil met echte AVG/audit-impact, niet alleen cosmetisch:**
   - *Send As*: de ontvanger ziet geen enkele aanwijzing wie er werkelijk verstuurde — Microsoft Graph
     zelf houdt `sender` en `from` niet uit elkaar (ze zijn identiek). De werkelijke afzender bestaat
     dan **uitsluitend** nog in onze eigen `dbo.EmailLog.UitvoerendeGebruiker` (§3.4) — geen enkel
     Microsoft-systeem bewaart die koppeling nog.
   - *Send on Behalf*: de ontvanger ziet expliciet "Gebruiker namens Gedeeld Postvak", en Graph
     bewaart `sender` (werkelijke afzender) en `from` (postvak) als aparte properties op het bericht
     zelf — de accountability bestaat dan ook buiten onze eigen database.
   - **Advies:** Send on Behalf als default, tenzij de club bewust kiest voor "mail die er puur als de
     club uitziet" — en zelfs dan blijft `UitvoerendeGebruiker` server-side altijd verplicht loggen,
     nooit optioneel, want dat is bij Send As de enige plek waar de koppeling nog bestaat.
4. **Sent Items-gedrag is niet eenduidig gedocumenteerd — niet aannemen, spiken.** Microsoft-bronnen
   spreken elkaar tegen: sommige docs stellen dat de mail bij Full Access + Send As/Send on Behalf
   automatisch in de Sent Items van het gedeelde postvak zelf terechtkomt (waarmee het hele team
   overzicht behoudt, zónder de BCC-workaround uit open vraag §5.5); andere bronnen (o.a. concrete
   meldingen op Microsoft Q&A) laten zien dat dit in de praktijk soms alsnog naar de persoonlijke Sent
   Items van de afzender gaat tenzij de tenant-beheerder expliciet "Copy items sent as this mailbox"
   heeft aangezet in Exchange. Vereiste spike vóór Fase 3 (samen met de OBO-tokenforwarding-spike uit
   Optie A): daadwerkelijk een testmail versturen namens een gedeeld postvak en verifiëren waar hij
   terechtkomt, vóórdat hierop geleund wordt om §5.5's overzicht-zorg op te lossen.

**Kostenimplicatie:** geen — `Mail.Send.Shared` valt binnen dezelfde M365-licentie, geen nieuwe
Azure-resource. Zelfde Security Gate-review als Optie A vóór productie.

#### Optie B — Client-side Graph-scope

Blazor MSAL vraagt een extra scope aan (`https://graph.microsoft.com/Mail.Send`) naast de bestaande
`api://{clientId}/Admin.Access` (`BlazorAdmin/Program.cs:33`). Ofwel roept Blazor zelf rechtstreeks
`graph.microsoft.com/v1.0/me/sendMail` aan met dat token, ofwel geeft het dat Graph-token door aan de
Function App die het doorzet.

**Beoordeling tegen "server is de waarheid" (root-`AGENTS.md`, Layer 5 leidend):** dit is een
architecturale uitzondering, geen gelijkwaardig alternatief. AGENTS.md's vijf-lagen-model stelt
expliciet dat de Blazor WASM-client door een aanvaller gemodificeerd kan worden en dat
databescherming daarom nooit op de client mag leunen. Optie B laat Blazor zélf rechtstreeks tegen
Microsoft Graph praten (of een Graph-token doorgeven) buiten `EasyAuthHelper.RequireAdmin()` om.
Concreet risico: een gemanipuleerde WASM-build kan met een geldig Graph-token e-mail versturen als de
ingelogde gebruiker zonder dat de Function App ooit een rol- of AVG-check (opt-out-lijst, logging)
heeft uitgevoerd — de admin-rolcheck beschermt vandaag `/api/beheer/*`, maar niet een rechtstreekse
Blazor→Graph-aanroep. Zelfs "token doorgeven aan de Function App" verandert dit niet wezenlijk: het
token is al buiten de controle van de server verkregen op basis van een client-side scope-aanvraag.

**Advies:** Optie A (server-side OBO) past bij de bestaande architectuur en wordt aanbevolen, met Optie
A2 als rechtstreekse uitbreiding daarvan zodra "verzenden namens een gedeeld postvak" nodig blijkt —
geen apart traject, dezelfde tokenwissel-infrastructuur. Optie B
wordt afgeraden tenzij een toekomstige sessie een concrete, technische reden vindt waarom OBO niet
haalbaar is (bijvoorbeeld als de spike hierboven uitwijst dat het ruwe token niet doorkomt). Mocht dat
gebeuren, is het tussenalternatief niet Optie B maar een hybride: Blazor vraagt het Graph-scope aan
en stuurt dat token als **aparte** header (niet als vervanging van de bestaande API-Bearer-token) naar
de Function App, die het uitsluitend server-side gebruikt als OBO-assertion (`AcquireTokenOnBehalfOf`
met het client-side-verkregen token als assertion). Dat blijft binnen "server is de waarheid" omdat de
Function App nog steeds zelf de Graph-call, de rolcheck en de opt-out-/logging-stappen uitvoert
vóórdat hij het token gebruikt — Blazor levert alleen het token aan, beslist niets.

### 3.7 Wat blijft bewust ongewijzigd (samenvatting)

- `planner.EmailVerwerking` + de volledige AI-statusmachine.
- `EmailSanitizer`, `OntvangerParser`, `EmailTemplateService` — hergebruikt, niet herschreven.
- `IEmailGraphService`/`EmailGraphService` als interne Graph-adapter voor de AI-pipeline.
- De systeem-mailbox (`GraphMailbox`, app-only) als afzender voor alle bestaande automatische flows.

---

## 4. Gefaseerd migratieplan (strangler pattern)

### Fase 0 — Fundament (geen bestaande call-site migreert)

- Nieuwe mappen/bestanden: `Verzending/`, `Ontvangers/`, `Logging/` + interfaces en implementaties.
- Nieuwe tabel `dbo.EmailLog` + `sp_CleanupEmailLog`, toegevoegd via `Database/Script.PostDeployment1.sql`
  conform de bestaande DB-migratieregels (idempotent, `IF NOT EXISTS`-guards zoals elders in dat
  script, en — conform eerdere lessen uit dit project — twee keer lokaal uitvoeren om idempotentie te
  bewijzen vóór de PR).
- Nieuwe unit tests voor `EmailVerzendService`/`OntvangerResolutieService` (nieuw gedrag, niets
  bestaands om te breken).
- **Risico:** laag — niets bestaands wordt aangeraakt.
- **Verificatie:** `dotnet test FunctionApp.Tests/FunctionApp.Tests.csproj` groen; geen regressie
  mogelijk omdat geen bestaande call-site wijzigt.

### Fase 1 — Migreer de handmatige doorstuur-actie (opvolger van #765)

- `AdminTeambegeleidingFunction.Doorsturen` gebruikt `IEmailVerzendService` in plaats van
  rechtstreeks `new EmailGraphService(...)` (sinds #827 al via DI voor de repository-kant, maar de
  Graph-constructie op `FunctionApp/Admin/AdminTeambegeleidingFunction.cs:163` staat nog steeds los op de SQL Server-tier; de Postgres-tier gebruikt daar DI) +
  `IEmailPersistenceRepository.InsertTeambegeleidingDoorsturenAuditAsync`.
- De `OntvangerParser`-aanroep verplaatst naar `OntvangerResolutieService`; het parse-gedrag zelf
  verandert niet, dus `FunctionApp.Tests/Utilities/OntvangerParserTests.cs` (13 tests, §1.9) blijft
  ongewijzigd groen.
- Nieuwe rij komt in `dbo.EmailLog` in plaats van de synthetische `MessageId`-rij in
  `planner.EmailVerwerking`.
- `AdminEmailLogFunction`/`AdminEmailLogRepository` breidt uit met de `UNION` (§3.4) zodat de Admin
  GUI-pagina niets mist.
- **Risico:** middel — dit is de enige bestaande call-site met productieverkeer (recent gemerged,
  #765).
- **Verificatie:** bestaande/nieuwe tests voor deze flow + handmatige smoke test via
  `Teambegeleiding.razor` in de lokale verificatielus ([Verificatielus vóór overdracht](VERIFICATIE-SCRIPTS.md#verificatielus-vóór-overdracht)) + controleer dat de
  Email-log-pagina de nieuwe rij toont met `Richting=Uitgaand`, `Oorsprong=TeambegeleidingDoorsturen`.

### Fase 2 — Generiek endpoint + Blazor-component (nog geen nieuw scherm)

- `AdminEmailFunction.cs` (`POST /api/beheer/email/send`) + `EmailComposer.razor`, maar eerst alleen
  gebruikt door `Teambegeleiding.razor` zelf — die migreert van zijn eigen inline
  ontvangersveld/verstuur-logica naar het component. Dat bewijst dat het component werkt vóórdat een
  nieuw scherm het gebruikt.
- **Risico:** middel — `Teambegeleiding.razor`'s bestaande UI-gedrag (Herstel-knop, Kopieer-knop,
  `OnbekendeAdressen`-waarschuwing) moet exact behouden blijven in het component.
- **Verificatie:** browser-rendercheck uit de [verificatielus vóór overdracht](VERIFICATIE-SCRIPTS.md#verificatielus-vóór-overdracht) op `/teambegeleiding`, alle
  bestaande knoppen/gedrag handmatig doorlopen vóór en na de migratie vergelijken.

### Fase 3 — Afzenderstrategie (OBO), pas ná de spike uit §3.6

- Alleen starten als de tokenforwarding-vraag (§3.6) beantwoord is.
- Entra-configuratie via `scripts/azure/Configure-EntraApp.ps1` (nieuwe permission + secret), CISO
  security-review en de volledige [gebruikersrollentest](ENTRA-AUTH-BEHEER.md#verificatie--gebruikersrollentest-verplicht-na-elke-auth-wijziging), uitgebreid met het OBO-scenario: "ingelogde gebruiker kiest 'verzenden als mezelf', Mail.Send-consent nog niet gegeven" →
  moet een nette foutmelding geven, geen crash.
- `EmailComposer.razor` krijgt de "Van"-dropdown, alleen zichtbaar/bruikbaar als de backend meldt dat
  OBO geconfigureerd is (feature-detection via een nieuwe instelling, geen hardcoded aanname).
- **Risico:** hoog — nieuwe auth-mechaniek, nieuwe Entra-permissions, potentiële escalatie conform
  root-AGENTS.md ("AVG/CISO-blokkade die codekeuze vereist").
- **Verificatie:** volledige gebruikersrollentest inclusief het OBO-scenario, groene Security Gate en browser-rendercheck.

### Fase 4 — Opruimen

- Verwijder `InsertTeambegeleidingDoorsturenAuditAsync` (dode code na Fase 1).
- `VerzoekType.TeambegeleidingDoorsturen` blijft als enum-waarde bestaan voor historische rijen tot
  de 90-dagenregel ze opruimt (`sp_CleanupEmailVerwerking`) — geen actieve migratie nodig, wel een
  aantekening in de code dat er geen nieuwe rijen meer bijkomen.
- Update `docs/EMAIL-VERWERKING.md` §"Doorsturen naar de coach" om te verwijzen naar dit document
  in plaats van de nu-historische synthetische-rij-uitleg te herhalen.
- Update `CHANGELOG.md`, `docs/API.md` (de nieuwe `email/send`-route; `email-log`,
  `uitgesloten-emails` en `templates` staan er inmiddels al in — zie §1.10),
  `docs/api-standaarden/openapi.yaml` (+ hersynchroniseer `openapi.json`).

---

## 5. Open vragen / CISO+DPO-aandachtspunten

1. **OBO-tokenforwarding (§3.6)** — vereist een spike vóór Fase 3 start.
2. **Consent-beleid van de tenant** voor `Mail.Send` (delegated) — geen technische blocker, wel een
   organisatorische stap die de tenantbeheerder moet zetten.
3. **`dbo.EmailLog.AfzenderAdres` is een nieuw persoonsgegeven-veld** dat vandaag nergens bestaat (de
   systeem-mailbox-flow heeft dit niet nodig). Moet vanaf dag één in de 30-dagen-anonimisering
   (`sp_CleanupEmailLog`) zitten, niet achteraf toegevoegd — een kolom die later "vergeten" wordt in
   de cleanup-SP is precies het soort AVG-gat dat maanden onopgemerkt kan blijven (zie de bestaande
   les over gemaskeerde SQL-fouten bij deploys in het projectgeheugen).
4. **Wat als een gebruiker "verzenden als mezelf" kiest maar geen bruikbare mailbox heeft** (bijv. een
   gedeeld/functioneel account zonder eigen postvak)? Het deployment-model van dit project
   (`docs/ARCHITECTUUR.md` §2.1, deploymentmodel) gaat uit van een klein aantal individuele Entra-gebruikers
   per club, dus dit scenario is waarschijnlijk zeldzaam — maar de UI moet een duidelijke
   foutmelding geven in plaats van een crash of stille mislukking. **Zelfde eis geldt voor Optie A2
   (§3.6):** kiest een gebruiker een gedeeld postvak waar hij geen Send As/Send on Behalf-recht op
   heeft, dan geeft Graph `ErrorSendAsDenied` terug — ook dat moet een nette foutmelding worden, niet
   een crash of stille mislukking.
5. **Sent Items-gedrag verandert.** Bij Mail.Send (delegated, Optie A) staat de verstuurde mail in de
   Sent Items van de gebruiker zelf, niet meer (alleen) in de gedeelde systeem-mailbox. De
   veldplanner/coördinator ziet de mail dus niet meer automatisch terug tenzij een BCC daar expliciet
   naartoe blijft gaan — het bestaande `plannerEmailAdres`-BCC-patroon (zie
   `docs/EMAIL-VERWERKING.md`, sectie "Doorsturen naar de coach") moet voor de
   `IngelogdeGebruiker`-afzenderstrategie behouden blijven, anders verliest de club overzicht over
   uitgaande communicatie. **Voor Optie A2 (gedeeld postvak) is dit gedrag niet eenduidig
   gedocumenteerd** — Microsoft-bronnen spreken elkaar tegen over of de mail automatisch in de Sent
   Items van het gedeelde postvak zelf belandt. Niet aannemen dat dit het BCC-probleem vanzelf
   oplost: eerst spiken (zie §3.6 Optie A2, punt 4), pas daarna het BCC-patroon eventueel laten
   vervallen voor deze afzenderstrategie.
6. **Bij Send As (Optie A2) bewaart Microsoft Graph zelf geen koppeling meer tussen het gedeelde
   postvak en de werkelijke afzender** (`sender`/`from` zijn identiek — zie §3.6 Optie A2, punt 3).
   `dbo.EmailLog.UitvoerendeGebruiker` wordt in die modus de **enige** plek waar die koppeling nog
   bestaat, dus dit veld mag bij Send As nooit `NULL` zijn — een ontbrekende waarde hier is een
   onherstelbaar audit-gat, niet later te reconstrueren uit Microsoft-zijde.
7. **`dbo.EmailLog` is nieuw** en moet, net als elke andere tabel, bij codereview op de
   multi-club-invarianten uit root-`AGENTS.md` gecontroleerd worden (ClubCode-discriminator, geen
   club-specifieke fallback-strings).
8. **Het nieuwe `email/send`-endpoint hoort in dezelfde commit in `docs/API.md` én
   `docs/api-standaarden/openapi.yaml`/`.json`.** De gap die §1.10 oorspronkelijk meldde is
   inmiddels gedicht; de regel blijft omdat een nieuw endpoint hem anders opnieuw opent.
9. **Elke nieuwe klasse, tabel en migratie landt op beide `built: true`-tiers** (#1266) — zie de
   tier-waarschuwing bovenaan dit document. Een Postgres-migratie krijgt bovendien in dezelfde
   migratie `ALTER TABLE … ENABLE ROW LEVEL SECURITY;` (#1198).

---

## 6. Vervolgstappen

Implementatie loopt via losse child-issues per fase (§4), aan te maken onder epic-issue **#777**
zodra de eigenaar opdracht geeft om te starten. Dit document zelf implementeert niets — het is de
vastgelegde basis waarop die child-issues geschreven worden, zodat een toekomstige sessie de analyse
in §1-2 niet hoeft te herhalen.
