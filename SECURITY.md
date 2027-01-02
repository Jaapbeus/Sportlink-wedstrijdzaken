# Security protocol

Dit document beschrijft hoe dit project omgaat met security en de AVG/GDPR. Het is bedoeld voor bijdragers, beheerders en externe partijen die willen weten welke maatregelen er zijn getroffen.

**Kernboodschap:** deze applicatie verwerkt persoonsgegevens van clubleden. We nemen dat serieus. Er zijn meerdere onafhankelijke beveiligingslagen die voorkomen dat gevoelige data in git of online belandt — zowel automatisch (hooks, GitHub Actions, branch protection) als procedureel (protocol voor elke bijdrager).

---

## Een kwetsbaarheid melden

Heb je een beveiligingsprobleem gevonden? Maak geen publiek GitHub Issue aan, maar neem direct contact op via een [privébericht op GitHub](../../security/advisories/new). We streven naar een reactie binnen 48 uur en coördineren disclosure in overleg.

---

## Kernregel: bij twijfel gaat er niets naar git — én niet naar GitHub

**Een gefaalde of onduidelijke security check betekent: STOP.**  
Geen commit, geen push, geen merge, geen issue aanmaken — totdat de oorzaak volledig is onderzocht en opgelost.

Dit is geen aanbeveling. Dit is een harde eis zonder uitzonderingen.

---

## GitHub issues, PR's en comments: even publiek als de code

> **Kritieke regel — meerdere keren geschonden (issues #209, #237, #312 e.a.).**

Een publieke repository maakt **alles** permanent zichtbaar: code, bestanden, issues, issue-comments, PR-titels, PR-bodies, review-comments. Git-history en GitHub-caches zijn niet zomaar te wissen. Externe crawlers (Google, archive.org, security.txt-scanners) indexeren publieke repo's binnen minuten.

### Absoluut verboden in issues, PR's, en comments

| Type | Vervang door |
|---|---|
| Azure resource naam (Function App, SWA, Storage, App Insights) | `func-[clubcode]-sportlink`, `swa-[clubcode]-sportlink`, etc. |
| Azure SWA-URL (uniek subdomain van azurestaticapps.net) | `[swa-url].azurestaticapps.net` |
| Azure Tenant ID (GUID van de Entra ID tenant) | `[TENANT_ID]` |
| Azure Client ID (GUID van de App Registration) | `[CLIENT_ID]` |
| SQL server- of databasenaam | `[sql-servernaam]`, `[database-naam]` |
| Club-domein of e-maildomein | `[club-domein]` |
| Clubnaam of clubcode in technische context | `[clubcode]` |
| E-mailadres van een lid of medewerker | `gebruiker@[club-domein]` |
| Abonnement-ID of resource-group naam | `[resource-group]` |
| Beheerders-loginname | `[beheerder]` |

> **Nooit echte waarden als "voorbeeld" gebruiken** — ook niet om aan te tonen wat fout is. Gebruik
> abstracte beschrijvingen (`een GUID van 8-4-4-4-12 tekens`) in plaats van de echte waarde.

### Hoe een security bevinding rapporteren

Beschrijf het **type** probleem en het **bestand + regelnummer** — nooit de echte waarde:

```
FOUT (lekt resource naam, ook als 'voorbeeld'):
  "parameter functionAppName heeft default 'func-[clubnaam]-sportlink'"

GOED (beschrijft het probleem zonder enige waarde):
  "infrastructure/main.bicep regel 24: parameter functionAppName heeft een hardcoded
  clubnaam als default-waarde. Dit schendt het multi-club principe."
```

Twee varianten van dezelfde fout, omdat ze minder opvallen dan een resourcenaam:

```
FOUT (de tekst noemt de waarde niet, maar wél waar die te vinden is):
  "tenantId: [TENANT_ID] staat in scripts/Configure-EntraApp.ps1"

GOED:
  "scripts/Configure-EntraApp.ps1 regel 35: TenantId is hardcoded als parameter-default"

FOUT (de tekst noemt het type waarde en maakt zo de zoekterm duidelijk):
  "SWA URL: [swa-url].azurestaticapps.net staat hardcoded in script"

GOED:
  "scripts/deploy.ps1 regel 290: SWA-URL is hardcoded in plaats van via een omgevingsvariabele"
```

### Controleplicht vóór elk gh-commando dat naar GitHub schrijft

Vóór `gh issue create`, `gh issue comment`, `gh pr create`, `gh pr comment`:

```
□ Bevat de tekst een echte resource naam? → vervang door [clubcode] placeholder
□ Bevat de tekst een URL met club-specifieke subdomeinen? → vervang
□ Bevat de tekst een UUID/GUID die een Azure-resource identificeert? → vervang
□ Bevat de tekst een e-mailadres van een lid of medewerker? → vervang
□ Bevat de tekst een database- of servernaam? → vervang
□ Alle checks groen? → pas dan publiceren
```

**Eén twijfel = niet publiceren. Gebruik placeholders en sla de echte waarde op in memory (nooit publiek).**

#### Tweede controle: exploiteerbaarheid — óók als er géén waarde in de tekst staat

De checklist hierboven is **waarde-georiënteerd**: elke vraag luidt "staat er een echte X in de
tekst?". Een tekst kan die zes vragen met zes keer nee beantwoorden en tóch een vindaanwijzing zijn.

Dat is geen theorie. Bij de ronde van september is precies dat gebeurd. Een verzamelissue beschreef
van een bevinding die nog **niet** verholpen was: in welke soort omgeving het spoor te vinden zou
zijn, hoe groot het was, en over welke periode het liep. Geen enkele echte waarde — dus zes keer
"nee" op de checklist hierboven — en toch genoeg om gericht te gaan zoeken voor wie ooit toegang
tot die omgeving krijgt. Het oorspronkelijke reviewissue hield het bewust bij het codepad; de
uitkomst van het besloten onderzoek daarna belandde alsnog publiek.

> **Dit voorbeeld is bewust abstract gehouden zolang de bijbehorende remediatie nog loopt.** Het
> concreet maken zou hier dezelfde fout herhalen, in een bestand dat na merge permanent in de
> git-historie staat — en git-historie is niet met een muisklik te redigeren zoals een
> issue-revisie. Zodra het risico weg is mag het alsnog concreet, precies volgens de vuistregel
> hieronder.

Loop daarom vóór publicatie ook deze drie langs:

```
□ Gaat de tekst over een kwetsbaarheid die nog NIET verholpen is?
  → dan alleen de klasse en het codepad benoemen; status, omvang en tijdvenster horen
    in de besloten notitie
□ Vertelt de tekst iemand WAAR hij moet zoeken — een logstore, een omgeving, een tijdvak,
  een bestandslocatie, een zoekfilter?
  → weglaten, ook als de vindplaats zelf afgeschermd is
□ Is een genoemde credential al geroteerd/ingetrokken?
  → zo nee: publiceer geen enkel detail dat het zoeken vergemakkelijkt, ook geen aantallen
```

**Vuistregel:** een publieke issue beschrijft *wat er in de code mis was en waar het gerepareerd
is*. De bevestigde impact van een nog openstaande bevinding — is het echt gelekt, hoe vaak, waar,
wanneer — is besloten tot het moment dat het risico weg is. Daarna mag het alsnog publiek, want dan
is het historie in plaats van een aanwijzing.

**Verzamelissues zijn hier de risicoplek.** Een issue dat acties bundelt zodat ze opvraagbaar zijn
zonder chatsessie is nuttig — maar het trekt bevindingen uit besloten onderzoek naar een publieke
plek. Zo'n issue mag **verwijzen** naar de besloten notitie; het mag de inhoud ervan niet
herhalen.

**Deze controle geldt óók voor bestanden in een commit, niet alleen voor issue- en PR-tekst.** Het
kopje hierboven zegt "vóór elk gh-commando", en juist daardoor is deze sectie bij het schrijven
ervan zelf de mist in gegaan: de exploiteerbare details werden uit een issue gehaald en vervolgens
ter illustratie in dit bestand gezet. In een bestand is de fout duurder — een issue-revisie
verwijdert de eigenaar in de browser, maar git-historie vereist een history-rewrite met tijdelijk
force-push (zie "Uitzondering: history-rewrite na een leak"). Loop de drie vragen hierboven dus ook
langs vóór een commit die over een openstaande bevinding gaat, inclusief documentatie en
commit-berichten.

- **Actions-logs en build-artefacten van een publieke repository zijn óók publiek.** GitHub drukt
  step-`env:`-waarden en ingevulde `${{ }}`-expressies letterlijk in de joblog af, en maskeert
  alleen secrets. Club-identificerende configuratie (Function App-naam en -URL, SWA-hostname,
  Entra tenant-/client-ID, post-logout-URL) hoort daarom in **GitHub Secrets**, niet in Variables —
  zie `docs/DEVELOPER-SETUP.md` §9.2 (#1204).

### De feedbackwidget publiceert óók naar diezelfde publieke repository (#1205)

De FEEDBACK-knop in de Admin GUI maakt een GitHub-issue aan in deze repository. Alles hierboven
geldt daar onverkort voor — met één verschil: de tekst wordt niet door een ontwikkelaar getypt maar
door een clubbeheerder, in vrije tekst, vaak zonder besef dat GitHub openbaar op internet staat.

**De regexdetectie in `Planner.Shared/Feedback/FeedbackCore.cs` (`BevatPii`) is een vangnet, geen
anonimisering.** Ze draait twee keer — op de verzamelde invoer vóór elke AI-aanroep, en op de
uiteindelijke titel + body vlak vóór de GitHub-write — maar herkent uitsluitend **e-mailadressen en
Nederlandse telefoonnummers**. Expliciet restrisico, dat door geen enkele laag in de code wordt
afgedekt:

| Niet herkend | Waarom het erdoor glipt |
|---|---|
| Namen van personen | Niet van gewone woorden te onderscheiden met een patroon |
| Adressen, woonplaatsen, postcodes | Idem; een postcodepatroon zou vooral vals alarm geven |
| Geboortedata en leeftijden | Een datum is op zichzelf niet identificerend |
| Lidnummers, relatiecodes, andere ID's | Vormvrij en clubafhankelijk |
| Wachtwoorden, tokens, API-sleutels, connectiestrings | Geen vaste vorm; de gitleaks-regels gelden voor bestanden in git, niet voor deze invoer |
| Buitenlandse telefoonnummers | De regex dekt alleen het Nederlandse formaat |

Daarom is de publicatiegrens sinds #1205 **een bewuste handeling van de beheerder**, niet een
automatische controle: `POST /api/feedback/preview` stelt de exacte titel + body samen en geeft die
terug zonder iets aan te maken, de widget toont die letterlijk met de waarschuwing dat GitHub
openbaar op internet staat, en pas een expliciete bevestiging leidt tot `POST /api/feedback/submit`.
De bevestiging stuurt de getoonde AI-velden terug zodat er exact gepubliceerd wordt wat er op het
scherm stond — een tweede AI-aanroep zou andere tekst opleveren en het voorbeeld tot een gok maken.
Dat is veilig omdat uitsluitend een beheerder zelf publiceert (sinds #764 mogen ook gewone
gebruikers feedback indienen, maar hun melding wacht op de klik van een beheerder — zie hieronder) en
dezelfde beheerder via het veld `Beschrijving` sowieso al willekeurige tekst in de body krijgt. De client wordt op dat punt
desondanks niet vertrouwd: de teruggestuurde velden gaan door **dezelfde sanitizer en dezelfde
lengte- en aantalgrenzen** als alle andere tekst in de body (samenvatting afgekapt, maximaal vijf
acceptatiecriteria), en beide PII-gates draaien onverkort op de uiteindelijke, samengestelde body.

**Regel bij wijzigingen aan dit pad:** maak nooit een route die publiceert zonder dat de beheerder
de uiteindelijke tekst heeft gezien, en presenteer de PII-gate in geen enkel scherm of document als
een garantie dat er geen persoonsgegevens meer in staan.

### Feedback voor alle gebruikers: identiteit, technische context en bewaartermijnen (#764)

Sinds #764 mag iedere ingelogde gebruiker (rol `admin` én `user`) feedback geven. Volledige uitwerking,
datamodel en verwerkingsregister: **[docs/FEEDBACK.md](docs/FEEDBACK.md)**. De beveiligingsrelevante
kern:

* **Publicatie blijft een bewuste handeling van een beheerder.** Een beheerder publiceert direct (na
  het voorbeeld uit #1205); een gewone gebruiker kan niet zelf publiceren: zijn melding wordt bewaard
  (`status: wacht-op-publicatie`) en pas gepubliceerd nadat een beheerder de exacte tekst heeft gezien en
  op *Publiceer* klikt. De PII-gate draait bij het indienen (vóór AI en op de uiteindelijke tekst) én
  opnieuw vlak vóór de GitHub-write. De GitHub-link krijgt een gewone gebruiker niet te zien.
* **Identiteit van de melder staat in het `avg`-schema, nooit in het publieke issue:** Entra
  object-ID (pseudoniem, art. 4 lid 5) en de weergavenaam als momentopname, uitsluitend uit het Easy
  Auth-principal (nooit uit de requestbody). Geen e-mailadres. Grondslag art. 6 lid 1 sub f.
* **Bewaartermijn (eigenaarsbesluit 2026-10-03):** identiteit zolang het issue open is plus 24 maanden
  na sluiting, daarna op `NULL` (dagelijkse timer op beide tiers, eerst GitHub-status synchroniseren via
  `EgressGuard`, nooit wissen op een gok); meldingstekst onbeperkt (staat al openbaar); technische
  context 90 dagen; inzagelog 24 maanden.
* **Technische context** (console-fouten, mislukte aanroepen, navigatiespoor, browser) is standaard aan,
  vóór verzending zichtbaar en uit te zetten, wordt client- én server-side geredigeerd
  (`Planner.Shared/Feedback/FeedbackRedactie.cs`: e-mail, GUID/token, querystrings, ID's in paden,
  waarden achter `naam`/`password`-achtige sleutels, de naam van de melder) en komt nooit in het
  publieke issue. **Restrisico:** de naam van een ánder in vrije tekst wordt niet herkend.
* **Inzagelog.** Het beheeroverzicht toont namen van collega's; elke inzage (wie, wat, wanneer,
  filtervelden — nooit zoektekst of inhoud) komt in `avg.FeedbackInzageLog`. Geen export (CSV/Excel).
* **Limieten:** 3 meldingen per 10 minuten per gebruiker (database, dus gedeeld over instances),
  30 per uur per club, en 30 AI-aanroepen per 10 minuten per gebruiker voor validate/preview.
* **RLS** staat aan op de drie nieuwe tabellen (migratie 034); `check-rls-enabled.sh` bewaakt dat.

**Verwerkingsregister (AVG art. 30), samengevat** — de volledige rij staat in `docs/FEEDBACK.md` §8:

| Veld | Inhoud |
|---|---|
| Verwerking | Feedbackmeldingen van gebruikers van de beheertoepassing (incl. technische context, inzagelog) |
| Grondslag | Art. 6 lid 1 sub f — gerechtvaardigd belang |
| Betrokkenen / gegevens | Gebruikers met een account · Entra object-ID, weergavenaam (momentopname), meldingstekst, geredigeerde technische context |
| Ontvangers | GitHub (alleen gepubliceerde tekst zonder identiteit), Microsoft Azure, OpenAI (tekst, geen identiteit) — verwerkers; doorgifte buiten de EER op basis van SCC's |
| Bewaartermijnen | Identiteit: open + 24 mnd na sluiting · tekst: onbeperkt · technische context: 90 dagen · inzagelog: 24 mnd |
| DPIA | Niet verplicht; pre-DPIA-notitie in `docs/FEEDBACK.md` §7 |

---

## Achtergrond: wat er in dit project op het spel staat

Deze repository koppelt aan Sportlink Club en verwerkt persoonsgegevens van leden van voetbalverenigingen: namen, e-mailadressen, telefoonnummers en geboortedatums van trainers, leiders en overige stafleden. Dit zijn **gewone persoonsgegevens** in de zin van de AVG (artikel 4 lid 1) — geen bijzondere categorie. Dat maakt ze niet vrijblijvend: ze zijn direct herleidbaar tot een persoon, en twee aspecten verhogen het risico:

- **Gegevens van minderjarigen.** Bij jeugdteams gaat het om kinderen. Overweging 38 van de AVG bepaalt dat kinderen specifieke bescherming verdienen. Dat maakt hun gegevens géén bijzondere categorie, maar het weegt wel zwaarder mee in elke risicobeoordeling — ook bij een datalek.
- **Vrije tekst in e-mails en feedback.** Een afmelding kan een blessure of ziekte noemen; dat is dan wél een gezondheidsgegeven. Dit is niet vooraf te filteren. Daarom de harde regel: **inhoud van berichten nooit loggen, nooit in een issue plakken, nooit publiceren.**

**Bijzondere categorieën (AVG artikel 9)** zijn gegevens over ras of etnische afkomst, politieke opvattingen, religieuze of levensbeschouwelijke overtuigingen, vakbondslidmaatschap, genetische en biometrische gegevens, gezondheid, en seksueel gedrag of seksuele gerichtheid — deze worden **door het ontwerp heen niet verwerkt**; er is geen veld, tabel of scherm voor.
**Strafrechtelijke gegevens (AVG artikel 10)** zijn gegevens over strafbare feiten, veroordelingen en daarmee samenhangende veiligheidsmaatregelen — ook die worden **niet verwerkt**.

Een datalek in deze repository kan betekenen:
- Persoonsgegevens van tientallen tot honderden clubleden komen openbaar op internet
- Reputatieschade voor de vereniging en de betrokken personen
- Een meldings- en documentatieplicht voor de vereniging (zie hieronder)
- In het uiterste geval een boete: AVG artikel 83 lid 5 kent boetes tot € 20 miljoen of 4% van de wereldwijde jaaromzet, waarbij het hoogste bedrag geldt. Voor een vereniging weegt de Autoriteit Persoonsgegevens proportionaliteit mee — omvang, ernst en de getroffen maatregelen tellen.

Elke beveiligingsmaatregel in dit document is er om dit te voorkomen.

### Datalek: risicogestuurde triage

Een datalek is niet automatisch een melding. Wat er moet gebeuren hangt af van het risico voor de betrokkenen. Werk deze stappen in volgorde af:

1. **Feiten vastleggen.** Wat is er gebeurd, wanneer is het ontdekt, welke gegevens zijn geraakt, hoeveel betrokkenen, wat is de oorzaak, en welke containment is al uitgevoerd (secret ingetrokken, repository privé gezet, toegang geblokkeerd).
2. **Risico voor betrokkenen beoordelen.** Aard en gevoeligheid van de gegevens, omvang, herleidbaarheid tot personen, kwetsbare groepen (minderjarigen), en de mogelijke gevolgen — van ongewenste benadering tot identiteitsfraude.
3. **Verantwoordelijke aanwijzen.** De vereniging is verwerkingsverantwoordelijke. Het bestuur of de AVG-contactpersoon neemt het besluit over melden, en dat besluit wordt vastgelegd — ook als de uitkomst "niet melden" is.
4. **Melding aan de Autoriteit Persoonsgegevens (artikel 33).** Zonder onredelijke vertraging en waar mogelijk binnen 72 uur na kennisname, tenzij het niet waarschijnlijk is dat de inbreuk een risico voor de betrokkenen inhoudt. Wordt er later dan 72 uur gemeld, leg dan de reden van de vertraging vast.
5. **Betrokkenen informeren (artikel 34).** Zonder onredelijke vertraging wanneer de inbreuk waarschijnlijk een **hoog** risico voor hen inhoudt. Artikel 34 lid 3 kent drie uitzonderingen: de gegevens zijn onbegrijpelijk gemaakt voor onbevoegden (bijvoorbeeld versleuteld), het hoge risico is inmiddels weggenomen door maatregelen achteraf, of individueel informeren vergt een onevenredige inspanning — dan volgt een openbare mededeling.
6. **Verwerkersrol.** Wie de installatie namens de club beheert — een externe ontwikkelaar of een hostende partij — is verwerker en meldt niet zelf aan de Autoriteit Persoonsgegevens, maar informeert de vereniging zonder onredelijke vertraging (artikel 33 lid 2). Leg dit vast in de verwerkersovereenkomst.
7. **Register bijhouden.** Documenteer elke inbreuk — ook een niet-gemelde — met de feiten, de gevolgen en de getroffen maatregelen (artikel 33 lid 5). Dat register is wat de toezichthouder opvraagt als hij controleert of de afweging klopte.

Bronnen: [AVG (Verordening (EU) 2016/679)](https://eur-lex.europa.eu/eli/reg/2016/679) en de [EDPB Guidelines 9/2022 over datalekmelding](https://www.edpb.europa.eu/documents/guideline/guidelines-92022-on-personal-data-breach-notification-under-gdpr_en).

---

## Beveiligingslagen: meerdere controles, elk onafhankelijk

De beveiliging werkt in lagen. Elke laag is een onafhankelijke blokkade. Als één laag faalt, vangen de andere op — maar alle lagen moeten werken.

### Laag 1 — Lokale git hooks (op de ontwikkelmachine)

Bij elke `git commit` en `git push` draaien automatisch:
- **PII-scan**: zoekt naar telefoonnummers, e-mailadressen en ledencodes in de staged bestanden
- **Gitleaks** (indien geïnstalleerd): diepere scan op wachtwoorden en tokens — uitsluitend over de
  commits die de push toevoegt (`--log-opts`), niet over de volledige geschiedenis. Zo blijft dit
  gelijk aan wat `gitleaks-action` in de CI-job hieronder al doet, en blokkeert een reeds bekende,
  historische bevinding (zie #1204) niet elke volgende, op zichzelf schone push (#1314)

Instellen (eenmalig per machine):
```bash
git config core.hooksPath .githooks
cp .githooks/sensitive-patterns.template.txt .githooks/sensitive-patterns.txt
```

Controleer daarna dat de hooks daadwerkelijk draaien:
```bash
ls -l .githooks/pre-commit .githooks/pre-push   # beide moeten uitvoerbaar zijn (x-bit)
git commit --allow-empty -m "hooktest"          # verwacht: de scanmelding van de pre-commit-hook
```
Ontbreekt de x-bit, dan slaat Git de hook **stilzwijgend** over en draait er geen enkele scan —
een laag die faalt zonder signaal. Herstellen:
`git update-index --chmod=+x .githooks/pre-commit .githooks/pre-push`.

Gitleaks installeren (optioneel maar sterk aanbevolen):
- Windows: `winget install gitleaks`
- macOS: `brew install gitleaks`

### Laag 2 — GitHub Actions (in de cloud, bij elke push)

Bij elke push naar elke branch en bij elke pull request:

| Check | Wat wordt gecontroleerd | Blokkeert merge? |
|---|---|---|
| **Secret Detection (gitleaks)** | Wachtwoorden, tokens, API-sleutels in code én volledige git-geschiedenis | ✅ Ja |
| **PII File Detection** | CSV- en Excel-bestanden met mogelijke persoonsgegevens | ✅ Ja |
| **PII Pattern Scan** | Nederlandse telefoonnummers, persoonlijke e-mailadressen, ledencodes | ✅ Ja |
| **PII in Documentatie (CHANGELOG/docs)** | E-mailadressen in `CHANGELOG.md`, `docs/` en recente commit-berichten | ✅ Ja |
| **Club-infrastructuur patrooncheck** | Algemene Azure-resourcenamen en hostnames in getrackte bestanden op alle pushes en PR's; private clubpatronen na een push naar `main` in deze repository | ✅ Algemene controle; private controle pas na de merge |
| **Dependency Vulnerability Scan** | Bekende kwetsbaarheden in NuGet-pakketten (HIGH/CRITICAL), inclusief transitieve dependencies | ✅ Ja |
| **CodeQL (eigen code)** | Statische analyse van de eigen C#, JavaScript en GitHub-workflows (injectie, SSRF, workflow-injectie e.d.); faalt op security-severity ≥ 7.0 (high/critical), lagere bevindingen alleen in *Security → Code scanning* (#1470) | ✅ Ja |
| **Security Gate** | Faalt als één van de bovenstaande verplichte checks faalt | ✅ Ja |

De **Security Gate** is de finale poortwachter: hij hangt via `needs:` af van precies de zeven jobs
hierboven. Een rode gate op een PR of `develop` blokkeert de merge naar `main`; een rode gate
op `main` meldt een fout nadat de merge of push al heeft plaatsgevonden.

De algemene structurele infrastructuurcontrole draait op alle bestaande Security Scan-events.
De private controle met newline-gescheiden reguliere expressies draait uitsluitend op een niet-fork
push naar `main`. Daarvoor leest de workflow de GitHub Actions-secret `CLUB_EXTRA_PATTERNS`.
Ontbreekt deze configuratie of bevat zij een ongeldig patroon, dan faalt de productiecontrole
gesloten. Deze controle beschermt een PR niet vóór de merge. De afzonderlijke deployworkflow
voert dezelfde private scan uit in `deploy-ref-guard`, vóór build, migratie en deployment, ook bij
een handmatige dispatch op `main` in deze repository. Op alle andere Security Scan-events meldt
de workflow dat de private productiecontrole niet van toepassing is; de algemene securityscans
blijven actief.

**Securitypoort vóór elke release (#1470).** CI scant elke push en PR, maar kijkt niet inhoudelijk
naar wát er sinds de vorige release is veranderd. Daarom begint elke release met de skill
`/release`, en die begint met een harde poort: `/security-review` op de volledige releasediff
(`origin/main...origin/develop`), plus nul open Dependabot-, code-scanning- (high/critical) en
secret-scanning-alerts. Eén HIGH-bevinding stopt de release vóór de versiebump. De review draait
lokaal in Claude Code, dus zonder API-kosten. Zie `AGENTS.md`, "Versiebeheer en release".

**Op welke events de Security Scan draait (#1202):** `push` naar élke branch, én `pull_request`
zonder doelbranchfilter, dus ook voor gestapelde PR's naar een featurebranch.
`main` en `develop` hebben branch protection die de check
`Security Gate — blokkeert merge bij fout` verplicht stelt. **De `pull_request`-trigger is niet optioneel
naast de `push`-trigger:** een PR uit een fork levert géén push-event in deze repository op, dus
zonder die trigger zou de verplichte check daar nooit verschijnen (de PR kan dan niet mergen) en
zou de merge-context nooit upstream gescand worden. Wijzigt de branch-strategie of een doelbranch,
werk dan de trigger en deze alinea in dezelfde PR bij.

**Dependency Vulnerability Scan — dekking (#1126):** een kale `.csproj` is voor Trivy geen
ondersteund NuGet-manifest. De job genereert daarom zelf per project een `packages.lock.json`
(`dotnet restore -p:RestorePackagesWithLockFile=true`, inclusief transitieve pakketten) vóórdat
Trivy scant — dit bestand wordt **nooit gecommit** (zie `.gitignore`; Dependabot onderhoudt hier
geen lock-bestanden en een gecommit exemplaar zou stilzwijgend uit de pas lopen met de echte
restore). Twee harde guards bewaken dat de scan nooit meer stilzwijgend leeg draait: vóór Trivy
(alle verwachte lock-bestanden aanwezig en gevuld met `dependencies`) en ná Trivy (de JSON-output
bevat minstens één daadwerkelijk gescand `nuget`-manifest). Zonder deze guards vond de job eerder
`Number of language-specific files num=0` en was de gate groen zonder ooit een pakket te scannen.

**Native code in een NuGet-pakket valt buiten deze scan (#1363).** QuestPDF (PDF-export) levert
per platform eigen native bibliotheken mee, met daarin onder meer Skia, qpdf, libpng,
libjpeg-turbo en libwebp. Een kwetsbaarheid in zo'n meegecompileerd onderdeel verschijnt niet als
NuGet-advisory, dus ook niet in Trivy. Mitigatie: de generator verwerkt alleen tekst uit de eigen
database (geen afbeeldingen of uploads), en QuestPDF komt via Dependabot altijd als eigen PR — met
daarbij een nieuwe licentiebeoordeling, omdat de licentie per release kan wijzigen. Zie
[docs/ARCHITECTUUR-PDF-EXPORT.md](docs/ARCHITECTUUR-PDF-EXPORT.md) §2 en §4.

### Laag 3 — .gitignore (passieve blokkade)

Bepaalde bestandstypen worden nooit getrackt door git, ongeacht wat er gedaan wordt:
- `*.csv`, `*.xlsx`, `*.xls` — overal in de repo, niet alleen in `exports/` (#978). Enige
  uitzonderingen: seed-bestanden onder `scripts/migrations/` en testfixtures onder een
  `*.Tests/`-project — geen van beide bevat ledendata.
- `**/local.settings.json` — lokale verbindingsstrings van élk projectpad, dus ook
  `FunctionApp.Postgres/local.settings.json` (de productietier)
- `.env` en `.env.*` — environment-bestanden, met uitzondering van `.env.template` en `.env.example`

### Laag 4 — Database (data at rest)

Persoonsgegevens worden opgeslagen in de database van de actieve tier, nooit in bestanden:
`avg.teambegeleiding` en `avg.importlog` op Postgres (de tier die in productie draait, gehost),
`avg.Teambegeleiding` en `avg.ImportLog` op SQL Server. Het `avg`-schema is bedoeld voor
AVG-beschermde data; de toegang moet beperkt zijn tot bevoegde gebruikers.

**Row-Level Security op de Postgres-tier (#1198) — verplicht op élke tabel.** Een gehost
Postgres-platform als Supabase genereert voor elke tabel in het `public`-schema automatisch een
PostgREST-REST-endpoint, bereikbaar met de bewust publieke anon-key, **ongeacht of deze applicatie
die API ooit gebruikt**. Zonder RLS is zo'n tabel dus extern leesbaar, schrijfbaar en verwijderbaar
voor iedereen die de project-URL kent. Migratie
`Database.Postgres/migrations/021_enable_row_level_security.sql` zet RLS aan op alle bestaande
tabellen; `022` en `023` trekken daarnaast de overbodige rechten van de platformrollen `anon` en
`authenticated` in.

Twee regels die hieruit volgen:

1. **Elke nieuwe tabel krijgt in dezelfde migratie een
   `ALTER TABLE <schema>.<tabel> ENABLE ROW LEVEL SECURITY;`.** CI dwingt dit af tegen een levende
   database (`scripts/ci/check-rls-enabled.sh` en `scripts/ci/check-splinter-lints.sh` in de job
   `fresh-db-postgres`).
2. **Bewust geen policies.** De applicatie verbindt via één rol die tabeleigenaar is; die omzeilt
   RLS hoe dan ook. RLS is hier uitsluitend de schakelaar die de PostgREST-rollen buitensluit —
   geen per-rij-autorisatie. Voeg dus geen policies toe zonder expliciete aanleiding.

**De historie- en stagingtabellen (`his.*`, `stg.*`) krijgen RLS uit de code (#1698).** Die tabellen
maakt geen migratie aan maar `PostgresSchemaGenerator` (tijdens de sync en via
`Database.Postgres.Cli --ensure-his-tables` bij elke deploy). De generator zet RLS aan, zonder
policies; daarvoor hing de bescherming af van Supabase's platformtrigger `ensure_rls`, die geen diff
in git achterlaat. `check-rls-enabled.sh` bewaakt ook `his` en `stg`; CI draait hem na
`--ensure-his-tables` en bewijst met een negatieve controle dat hij op een his-tabel zonder RLS rood
wordt.

Controleer bij een gehost platform periodiek het beveiligingsadvies van de provider: configuratie
die je in een dashboard wijzigt, laat geen diff in git achter en is daardoor onzichtbaar voor
codereview.

### Laag 5 — Azure Function logs / Application Insights (AVG #210)

Persoonsgegevens mogen **nooit** in logs of Application Insights terechtkomen.

**Wat wordt NIET gelogd:**
- E-mailadressen (afzender, ontvanger)
- Onderwerpregels van emails
- Emailinhoud, AI-classificatieresultaten
- Sportlink-request-URL's (bevatten de clientId als queryparameter) — log het endpoint en de
  wedstrijdcode, nooit de volledige URL. De CI-job `PII Pattern Scan (AVG/GDPR)` blokkeert een
  logtemplate met een URL-placeholder (#1200).
- Exception-teksten in CI-uitvoer. De uitvoer van een GitHub Actions-job van een publieke
  repository is zelf publiek, en GitHub maskeert alleen de exacte, volledige waarde van een
  secret — niet een deelstring ervan in een foutmelding (een databasefout noemt host, poort of
  gebruikersnaam). Meld daar het exceptietype en de stap, nooit `ex.Message`; zie
  `Database.Postgres/MigratieFoutRapportage.cs`. Dezelfde CI-job blokkeert een
  `Console.Error.WriteLine` met een geïnterpoleerde exception (#1225).

**Wat WEL wordt gelogd:**
- MessageId (technische Graph API identifier, geen PII)
- VerwerkingId (intern rowId)
- Status en foutmeldingen zonder PII

**Application Insights retentie:** stel in op **30 dagen** via Azure Portal → Application Insights → Usage and estimated costs → Data retention. Standaard is 90 dagen.

---

### Laag 6 — Automatische AVG-retentie (AVG #208, #2107)

`planner.EmailVerwerking` bevat emailinhoud en afzendergegevens van clubleden. Dat geldt ook voor
berichten die de eerste fase niet doorkomen (buiten scope, automatische afzender, uitgesloten adres) en voor
de audit-rij van een handmatig doorgestuurde teamcontactvraag. **Na 30 dagen wordt alles verwijderd**
(besluit eigenaar, #2107); er is geen anonimiseringsfase.

| Wat | Wanneer | Actie |
|---|---|---|
| `planner.EmailVerwerking` | ouder dan 30 dagen na opslag (`mta_inserted`) | rij verwijderd |
| `planner.ClassificatieCorrectie`, herkomst `Reply` | ouder dan 30 dagen, of verwijst naar een te verwijderen verwerking | rij verwijderd |
| `planner.EmailTrace` | ouder dan 30 dagen, of hoort bij een te verwijderen verwerking | rij verwijderd |
| `planner.OnbekendeTeamTekst` | 90 dagen niet meer gezien | rij verwijderd |

De cleanup draait dagelijks om 03:00 UTC (`CleanupEmailVerwerking`, beide tiers) en is idempotent; een rij
bestaat daardoor hoogstens ongeveer 31 dagen. Mislukt een run, dan haalt de volgende hem in. De termijn staat
voor C# op één plek: `EmailBewaartermijn.Dagen` (`Planner.Shared`); een test bewaakt dat de SQL Server-procedure
hetzelfde getal gebruikt.

Gevolgen: replyherkenning, de antwoordlimiet per gesprek en het leren van replies kijken hoogstens 30 dagen
terug. Omdat de rij die een tweede antwoord tegenhoudt verdwijnt, haalt de verwerker alleen ongelezen
berichten op die jonger zijn dan 29 dagen (Graph-filter op `receivedDateTime`, plus een controle in code). Die
innamegrens is bewust één dag korter dan de bewaartermijn: de rij van een eerder antwoord kan zo niet
verdwijnen terwijl het bericht nog in verwerking is.

**Inzage in de beheerinterface (#2107).** Alleen de rol `admin` ziet in *E-maillog* afzender, onderwerp,
berichttekst en antwoord, ongemaskeerd. De lijst bevat geen berichtteksten; die worden per bericht
opgevraagd, altijd op de eigen club gefilterd. De knop *Kopieer voor Claude* zet alles volledig op het
klembord (besluit eigenaar). Die tekst bevat persoonsgegevens: nooit in GitHub of een andere openbare plek
plakken. Plakken in een externe AI-dienst is een doorgifte die niet onder de registerrij van de
e-mailclassificatie valt; de club beoordeelt grondslag en verwerkersovereenkomst vóór gebruik.

**Opnieuw beoordelen (#2112).** Een beheerder kan een bewaard bericht als proefrun opnieuw door de AI laten
classificeren: dezelfde provider, velden en registerrij als de e-mailclassificatie, niets wordt opgeslagen of
verstuurd. De server leest het bericht zelf met clubfilter en weigert berichten van uitgesloten (ook later uitgesloten)
en automatische afzenders, zodat die ook langs deze weg nooit bij de provider komen.

**`planner.EmailTrace` (#1568, sinds #2107 niet meer permanent).** De opslag bevat ook binnen de termijn
**geen ruwe tekst uit de mail**, en dat wordt afgedwongen, niet verondersteld (Codex R1-F1):
`BeslissingsTrace.VoorOpslag()` (`TraceOpslagProjectie`, `Planner.Shared`) is de enige weg naar
`planner.EmailTrace` en laat uitsluitend een **allowlist** van detailsleutels per stapcode door, elk in een
strikte waardevorm: vaste codes en enum-waarden, tellingen, datums, de bron van een teamherkenning, de
gevalideerde canonieke teamnaam en de namen van kandidaat-clubteams. De ruwe, door de AI uit de mail
gehaalde teamtekst (en een tegenstander) wordt niet bewaard; daarvoor in de plaats komt een vormkenmerk
(lengte en tekensoorten, bijvoorbeeld `6 tekens: letters+cijfers+streepje`). Een onbekende sleutel, een waarde in
een onverwachte vorm of een onbekende stapcode wordt bij opslag weggelaten; de titels en uitkomsten zijn
vaste teksten en de redenen worden opnieuw afgeleid uit de geprojecteerde stappen. De volledige trace
bestaat alleen transiënt (e-mailtester: de beheerder typte die mail zelf; niets wordt opgeslagen). Er is
geen foreign key naar `EmailVerwerking`; de cleanup verwijdert de trace zelf.
Wie hier later een nieuw veld aan toevoegt, voegt het toe aan de allowlist in `TraceOpslagProjectie` mét een
vaste waardevorm, en een test; een veld met vrije tekst uit een mail kan er niet op. Een test bewaakt dat
elke stapcode een allowlist-regel heeft.

**Leren vanuit de trace: auditspoor, wachtrij en admin-leermomenten (#1568 deel C).**

* **Wie het deed.** `public.teamaliassen`/`dbo.TeamAliassen` (aanmaken, beoordelen) en
  `planner.ClassificatieCorrectie` (admin-leermoment) leggen vast *wie* en *wanneer*: de Entra object-ID
  (pseudoniem, art. 4 lid 5), een momentopname van de weergavenaam en een UTC-tijdstip. Uitsluitend uit het
  Easy Auth-principal, nooit uit de requestbody, en geen e-mailadres — dezelfde regel als bij de feedbackmelder
  (#764). Grondslag: art. 6 lid 1 sub f (verantwoording van wijzigingen aan het zelflerende systeem). De
  gegevens leven zolang de bijbehorende rij bestaat; een verwijderde alias neemt zijn auditspoor mee. **De audit
  staat uitsluitend in de tabelkolommen** (`AangemaaktDoor`/`BeoordeeldDoor` en de naammomentopname): de
  leren-functionaliteit schrijft nergens een object-ID of naam naar het applicatielog — het log bevat alleen
  rij-id's en tellingen. Een verwijdering laat dus bewust geen identificator achter buiten de tabel zelf.
* **Wachtrij `planner.OnbekendeTeamTekst`.** De enige opslag die een ruwe teamschrijfwijze langer dan 30 dagen
  kan bewaren, en bedoeld voor *Koppel aan team*. Voor opslag moet de tekst een structurele vormguard passeren
  (`OnbekendeTeamTekstExtractie.ZietEruitAlsTeamlabel`: ≤ 24 tekens, alleen letters, cijfers, spatie, `-`, `/`, `.`, `+`,
  hoogstens twee tokens met letters, minstens één cijfer; ook de genormaliseerde sleutel); een zin of naam uit
  de mail wordt niet bewaard. Daarna: gesaneerd (80 tekens, e-mailadressen en cijferreeksen gemaskeerd door
  `TraceBuilder.Saneer`, nooit de mailbody), tellers en een verwerking-id zonder foreign key. Restrisico: een
  enkel woord met een cijfer (bijvoorbeeld een voornaam met een getal) past wel in de vorm; de retentie van 90 dagen
  begrenst dat. Een regel die 90 dagen niet meer is gezien wordt door
  `CleanupEmailVerwerking` verwijderd (beide tiers). RLS staat aan (migratie 039).
* **Admin-leermomenten verlopen niet, maar zijn wel verwijderbaar (besluit eigenaar 2026-10-06; verwijderen
  toegevoegd na review).** `sp_CleanupClassificatieCorrectie`, `sp_CleanupEmailVerwerking` en
  `PostgresCleanupProcedures` raken uitsluitend herkomst `Reply`; een admin-leermoment wordt dus nooit
  automatisch verwijderd. Een beheerder kan hem wél expliciet verwijderen
  (`DELETE /api/beheer/leermomenten/{id}`, knop "Verwijderen" met bevestiging in het scherm Leermomenten): alleen
  herkomst `Admin` en alleen de eigen club (een rij van een andere club geeft 404, een `Reply`-rij 409, want die
  valt onder de gewone retentie). Dat is verantwoord omdat de samenvatting
  (max 500 tekens) door de beheerder is geredigeerd én door `TraceBuilder.Saneer` is gehaald (geen e-mailadressen
  of nummers, geen mailbody), en omdat een leermoment zijn waarde verliest als hij verloopt. **Restrisico:**
  een naam van een persoon in vrije tekst herkent de sanering niet; de beheerder wordt daarvoor in het
  formulier gewaarschuwd. Een verwijderverzoek (art. 17) voor een admin-leermoment is nu een gewone
  beheerdershandeling in het scherm; het enige wat blijft is dat de verwijdering zelf geen auditregel
  achterlaat (zie "De audit staat uitsluitend in de tabelkolommen").
* **`HerkomstVerwerkingId` hoort bij de eigen club.** Een meegestuurd verwerking-id wordt in dezelfde SQL-instructie
  tegen `planner.EmailVerwerking` van de eigen club gelezen; een id van een andere club of een onbestaand id wordt
  NULL, zodat een beheerder via dit veld geen verwijzing naar andermans verwerking kan leggen.
* **Geen harde FK.** `HerkomstVerwerkingId` (alias, leermoment) en `LaatsteVerwerkingId` (wachtrij) zijn losse
  getallen: een FK naar `planner.EmailVerwerking` zou de retentie-DELETE van die tabel laten falen (#424) of
  een rij met een langere termijn laten verdwijnen.
* **Autorisatie.** Alle nieuwe endpoints (`POST /api/beheer/teamaliassen`, `POST /api/beheer/leermomenten`,
  `DELETE /api/beheer/leermomenten/{id}`, `GET/PUT /api/beheer/onbekende-teamteksten`, `GET /api/beheer/teams/keuzelijst`) lopen via
  `AdminEndpoint.ExecuteAsync` (alleen rol `admin`); `EndpointAutorisatieTests` bewijst per tier 401/403/poortpassage.
  De e-mailtester schrijft niets (een lege teamlijst van de gekozen club wordt eenmalig opgebouwd).

`avg.Teambegeleiding` bevat persoonsgegevens van teambegeleiders. De rijen van de club worden bij
elke import volledig vervangen (club-scoped DELETE + insert, nooit een TRUNCATE — dat zou andere
clubs' rijen ook wissen; #1131/#1132 maakten dit atomisch per import en, op de Postgres-tier,
geserialiseerd per club).

`avg.ImportLog` legt per import vast wie hem uitvoerde (`ImporterendeDoor`, een Entra-gebruikersnaam)
en welk bestand daarbij hoorde (`CsvBestand`, kan herleidbare informatie bevatten). Beide zijn
persoonsgegevens.

`avg.TeambegeleidingInzageLog` (#1701) legt elke opvraging van contactgegevens vast
(`GET /api/beheer/teambegeleiding/{team}`, open voor elke ingelogde rol): wie (Entra object-ID als
pseudoniem en de weergavenaam als momentopname, uitsluitend uit het Easy Auth-principal), wanneer, welk
team en hoeveel kaarten. Het bevat nooit gegevens van de ingeziene begeleiders (afgedwongen door het
record `TeambegeleidingInzageNieuw` in `Planner.Shared`, dat daar geen veld voor heeft). Het vastleggen is
fail-closed: lukt het niet, dan gaan er geen contactgegevens terug. Grondslag en doel: verantwoording
(art. 5 lid 2) richting de begeleiders, wier gegevens voor alle ingelogde gebruikers zichtbaar zijn.
Opvragen per betrokkene: [docs/ADMIN-VERZOEK-VAN-BETROKKENE.md](docs/ADMIN-VERZOEK-VAN-BETROKKENE.md).

Daarnaast geldt voor deze tabellen een automatische retentie:

| Tabel | Fase | Wanneer | Actie |
|---|---|---|---|
| `avg.Teambegeleiding` | Verwijderen | > 1 jaar na de import (`mta_imported` / `ImportDatum`) | Hele rij verwijderd |
| `avg.ImportLog` | Anonimiseren | > 90 dagen na de import | `ImporterendeDoor` en `CsvBestand` → NULL |
| `avg.ImportLog` | Verwijderen | > 1 jaar na de import | Hele rij verwijderd |
| `avg.TeambegeleidingInzageLog` | Verwijderen | > 12 maanden na de opvraging (`TeambegeleidingInzageRetentie`) | Hele rij verwijderd |

De cleanup draait maandelijks (1e van de maand, 04:00 UTC) via `CleanupTeambegeleidingFunction`, op
beide tiers en met dezelfde termijnen; de Postgres-variant gebruikt
`PostgresCleanupProcedures.CleanupTeambegeleidingAsync` / `CleanupImportLogAsync` /
`CleanupTeambegeleidingInzageLogAsync`, de SQL Server-variant de stored procedures
`avg.sp_CleanupTeambegeleiding`, `avg.sp_CleanupImportLog` en `avg.sp_CleanupTeambegeleidingInzageLog`.
Alle zijn idempotent.

Importeer aan het begin van elk seizoen en daarna regelmatig tijdens het seizoen (aanbevolen: wekelijks,
of zodra de begeleiding verandert; zie [ADMIN-TEAMBEGELEIDING-IMPORT.md](docs/ADMIN-TEAMBEGELEIDING-IMPORT.md),
"Hoe vaak moet dit?"). Elke import vervangt de rijen van de club, dus een vertrokken begeleider verdwijnt bij
de eerstvolgende import; de termijn van 1 jaar hierboven is het vangnet als er niet meer wordt geïmporteerd.
Het importscript waarschuwt als de data ouder is dan 90 dagen.

`dbo.AppSettingsAudit` bevat een auditlog van elke instellingenwijziging (#781). `GewijzigdDoor` is
een Entra-gebruikersnaam/UPN; `OudeWaarde`/`NieuweWaarde` kunnen e-mailadressen bevatten (bijv. bij
`GraphMailbox`). Sinds #1977 bewaart de audit voor de review-ontvanger van de club alleen
`[ingesteld]` of `[niet ingesteld]`. Sinds #1003 wordt `GewijzigdDoor` uitsluitend server-side
uit de door Easy Auth gevalideerde claim van de aanroeper bepaald — nooit uit de request-body of een
querystring-parameter — zodat een beheerder de attributie niet zelf kan kiezen.

| Fase | Wanneer | Actie |
|---|---|---|
| Verwijderen | > bewaartermijn (default 730 dagen / 24 maanden) na de wijziging | Hele rij verwijderd |

Bewust géén anonimiseer-fase: het doel van dit log ís "wie heeft wat gewijzigd", dus een
tussentijdse anonimisering van `GewijzigdDoor` zou die traceerbaarheid ondermijnen zonder het
AVG-risico wezenlijk te verkleinen — de tabel is toch al uitsluitend inzichtelijk voor beheerders
via SQL. De bewaartermijn van 730 dagen is een **gedocumenteerd uitgangspunt, geen definitief
beleid** — de repo-eigenaar kan dit aanpassen via `dbo.AppSettings.AppSettingsAuditBewaarDagen`
zonder redeploy. De cleanup wordt maandelijks (1e van de maand, 04:30 UTC) uitgevoerd door
`CleanupAppSettingsAuditFunction`. De stored procedure `dbo.sp_CleanupAppSettingsAudit` is
idempotent.

### E-mail naar de AI-provider: verwerkingsregister (AVG art. 30, #1699)

De e-mailpijplijn stuurt gegevens uit inkomende berichten naar een externe AI-provider om ze te
classificeren. Velden per aanroep, wat er vooraf mee gebeurt, de doorgiftevoorwaarden en de volledige
registerrij: **[docs/EMAIL-VERWERKING.md](docs/EMAIL-VERWERKING.md) §5**. Samengevat:

| Veld | Inhoud |
|---|---|
| Verwerking | Classificatie van inkomende e-mail (incl. correctiedetectie op replies en de e-mailtester) |
| Velden naar de provider | E-mailadres van de afzender, onderwerp en berichttekst (begrensd; HTML verwijderd bij mailboxberichten, niet bij de tester; persoonsgegevens in de tekst worden niet gemaskeerd); clubnaam en datum in de instructies; gesaneerde samenvattingen van leermomenten |
| Verwerker | OpenAI (OpenAI-API, rechtstreeks); model uit de app setting `AiModelName`; alleen waar `EgressGuard` uitgaande integraties toestaat |
| Grondslag | Gerechtvaardigd belang, art. 6 lid 1 sub f (EMAIL-VERWERKING.md §5c) |
| Verwerkersovereenkomst, bewaartermijn bij de verwerker, doorgifte-instrument | Verwerkersovereenkomst: open (op 2026-10-13 is er geen overeenkomst vastgelegd) · bewaartermijn en doorgifte-instrument volgens opgave van de eigenaar, nog te verifiëren · verwerking buiten de EER (EMAIL-VERWERKING.md §5c) |
| Bewaartermijn in de applicatie | `planner.EmailVerwerking` en `planner.EmailTrace`: verwijderen na 30 dagen (Laag 6) |

### Sportlink-historietabellen (`his.matches`, `his.matchdetails`, #1698)

De synchronisatie bewaart wat Sportlink over elke wedstrijd teruggeeft in de historietabellen. Een
deel van die kolommen zijn persoonsgegevens van clubleden en vrijwilligers. Geen scherm of endpoint
leest ze; Sportlink blijft de bron.

| Tabel | Persoonskolommen |
|---|---|
| `his.matches` | `scheidsrechters`, `scheidsrechter`, `rijders` |
| `his.matchdetails` | `rijder`, `opmerkingen` (vrije tekst), `verenigingscheidsrechter(code)`, `overigeofficial(code)`, `scheidsrechters`, `accommodatietelefoon`, `thuisteamtelefoon`, `thuisteamemail`, `uitteamtelefoon`, `uitteamemail` |

| Fase | Wanneer | Actie |
|---|---|---|
| Leegmaken | Na het einde van het seizoen waarin de wedstrijd valt (eigenaarsbesluit 2026-10-12) | Alleen de persoonskolommen → `NULL`; de wedstrijd zelf (teams, datum, uitslag) blijft staan |

* **Termijn = configuratie.** Het seizoenseinde komt uit de seizoenstabel (per club in
  `public.clubseason` / `dbo.ClubSeason` sinds #1715; het clubneutrale `public.season` / `dbo.Season` is in #1747 opgeruimd), die op zijn beurt uit de clubinstelling `SeasonStartMonth` van die club wordt opgebouwd. Een
  seizoen telt als afgerond vanaf de dag ná de einddatum. Zonder afgerond seizoen gebeurt er niets.
* **Welke datum.** `his.matches`: de eerste tien tekens van `wedstrijddatum`, alleen als die strikt
  `yyyy-MM-dd` zijn (ASCII-cijfers, bestaande kalenderdatum); een waarde in een andere vorm wordt niet
  geraden en niet leeggemaakt. De keuze maakt één gedeelde functie voor beide tiers
  (`HisPersoonsgegevensRetentie.IsGeldigDatumdeel`), niet de database. `his.matchdetails`: `MatchDate`, anders
  de datum van `MatchDateTime`. **Restrisico:** een detailrij zonder beide datums wordt niet
  leeggemaakt.
* **Uitvoering.** Als tweede stap in de bestaande dagelijkse AVG-timer `CleanupFeedback` (05:15
  UTC, beide tiers; orkestratie in `Planner.Endpoints/Avg/DagelijkseAvgRetentie.cs`), na de
  feedbackretentie en daarvan onafhankelijk: een fout in de ene stap houdt de andere niet tegen. Op
  beide tiers dezelfde regel (`Planner.Shared/Avg/HisPersoonsgegevensRetentie.cs`; query's in
  `PostgresHisRetentie` en `SqlServerHisRetentie`). Idempotent; het log bevat alleen de grensdatum en
  aantallen. Dagelijks omdat het sync-venster een week terugkijkt en een reset-sync een oud seizoen
  opnieuw ophaalt: beide vullen de kolommen weer, de volgende run maakt ze weer leeg.
* **Grondslag.** Art. 6 lid 1 sub f AVG (gerechtvaardigd belang van de club bij de organisatie van
  de wedstrijden van het lopende seizoen); opslagbeperking (art. 5 lid 1 sub e) via deze termijn.
* **Toegang.** Alleen via de applicatierol; RLS op `his` en `stg` sluit de PostgREST-rollen buiten
  (Laag 4).

### Sportlink-mutatie-audit (`SportlinkMutationAudit`, #1114)

`dbo.SportlinkMutationAudit` / `public.sportlinkmutationaudit` legt bij elke Sportlink-mutatiepoging
vanuit deze app (kleedkamers, veld, wijzigingsverzoek goed-/afkeuren, epic #986) een rij vast.
`TriggerdDoor` is het e-mailadres/UPN van de beheerder die de actie triggerde — server-side bepaald
uit de Easy Auth-claim, nooit uit client-input — en daarmee een persoonsgegeven.

| Fase | Wanneer | Actie |
|---|---|---|
| Verwijderen | > bewaartermijn (default 365 dagen / één seizoen plus marge) na de poging | Hele rij verwijderd |

Zelfde enkele-fase-aanpak en dezelfde redenering als `AppSettingsAudit` hierboven. De default van
365 dagen is een **gedocumenteerd uitgangspunt, geen definitief beleid** — korter dan de 730 van
`AppSettingsAudit` omdat dit log per mutatie groeit en Sportlinks eigen log de mutatie óók bewaart.
De eigenaar (DPO-rol) stelt de termijn vast via `AppSettings.SportlinkMutationAuditBewaarDagen`
(Postgres: `appsettings.sportlinkmutationauditbewaardagen`, migratie 017) zonder redeploy. De
cleanup draait maandelijks (1e van de maand, 04:45 UTC) via `CleanupSportlinkMutationAuditFunction`
op beide tiers; `dbo.sp_CleanupSportlinkMutationAudit` is idempotent.


### Sportlink-extensierollen (`SportlinkExtensieRollen`) — bewust geen bewaartermijn (#1122)

`laatstgekoppelddoor` (UPN van de beheerder) en `sportlinkaccountnaam` in deze tabel zijn
persoonsgegevens, maar de tabel is een **actuele-toestand-record** (één rij per rol per club, bij
elke registratie overschreven), geen groeiend log. Het gegeven "wie heeft deze koppeling voor het
laatst gelegd" is nodig zolang de koppeling bestaat — een bewaartermijn zou het precies dan
verwijderen. Dataminimalisatie is gewaarborgd door de vorm (geen historie); geen opschoning nodig.
Herzien zodra er een "koppeling verwijderen"-functie komt: dan hoort de rij mee te verdwijnen.

### Dry-run van de Sportlink Web Extension is fail-safe (#1122)

De club-instelling `sportlinkDryRun` wordt op alle plekken gelezen als "alles behalve een expliciete
`0` is dry-run". Tot #1122 gebruikte de mutatieclient `== "1"`, waardoor een nog niet geladen
instellingencache (`null`) een bevestigde mutatie écht liet versturen terwijl het statuspaneel
"dry-run aan" toonde. Beide polariteiten zijn nu gelijk; de bewaking hiervan zit in de
statussectie (`SportlinkExtensieHealthFunction`) en de client-registratie in `Program.cs`.

---

## Wat te doen bij een gefaalde check

### Secret Detection gefaald (gitleaks)

Een wachtwoord, token of sleutel is gevonden in code of git-geschiedenis.

**Direct handelen — geen uitstel:**

1. **Roteer het secret onmiddellijk** — ga er van uit dat het al gezien is, ook als de push net gebeurd is

   | Secret type | Waar roteren |
   |---|---|
   | GitHub PAT | github.com → Settings → Developer settings → Personal access tokens |
   | Azure credentials | Azure Portal → App registrations of Key Vault |
   | Sportlink wachtwoord | clubweb.sportlink.com → Accountinstellingen |
   | Database wachtwoord (Postgres-tier) | Dashboard van je provider (bijv. Supabase → Project Settings → Database → Reset database password). Werk daarna **zowel** het GitHub Secret `POSTGRES_CONNECTION_STRING` **als** de gelijknamige Function App-instelling bij |
| Database wachtwoord (SQL Server-tier) | SQL Server Management Studio → Security → Logins; daarna het Secret `SQL_CONNECTION_STRING` en de Function App-instelling `SqlConnectionString` bijwerken |
   | 1Password TOTP-seed | Verwijder en herregistreer 2FA in de betreffende applicatie |

2. Verwijder het secret uit de code en vervang door een omgevingsvariabele of Key Vault-referentie

3. Als het secret al in git-geschiedenis staat (al gepusht):
   - De git-geschiedenis moet herschreven worden (`git filter-branch` of BFG Repo Cleaner)
   - Of de repository moet als gecompromitteerd worden beschouwd en opnieuw worden opgezet
   - Neem altijd contact op met de repo-eigenaar — dit is niet iets om zelf stil op te lossen

4. Maak een nieuw secret aan en sla het op in een wachtwoordmanager (bijv. 1Password, Bitwarden) of **Azure Key Vault** — nooit in plain text op schijf of in git

**Wat nooit mag:** een secret in plain text in code, commentaar, commit-bericht, of documentatie plaatsen — ook niet tijdelijk.

### PII File Detection gefaald

Een CSV- of Excel-bestand staat in de repository.

1. Verwijder het bestand uit git-tracking (maar bewaar het lokaal):
   ```bash
   git rm --cached exports/bestandsnaam.csv
   ```
2. Voeg het toe aan `.gitignore`
3. Als het bestand al gepusht is: de bestandsinhoud staat in de git-geschiedenis en is zichtbaar voor iedereen met toegang tot de repo. Zie stap 3 hierboven.
4. Sla persoonsgegevens uitsluitend op in de beveiligde SQL-database (`avg.Teambegeleiding`)

### PII Pattern Scan gefaald

Persoonsgegevens zijn gevonden in getrackte bestanden (telefoonnummer, e-mailadres, ledencode).

1. Open het genoemde bestand en zoek de exacte waarde
2. Vervang door een placeholder: `<TELEFOONNUMMER>`, `<EMAIL>`, `<LEDENCODE>`
3. Als het al gepusht is: zie "als het secret al in git-geschiedenis staat" hierboven
4. Controleer of vergelijkbare waarden ook in andere bestanden staan

### Check gefaald maar reden onduidelijk

Als een check faalt en de oorzaak niet direct duidelijk is:
- **Ga niet verder** — niet committen, niet pushen, geen merge
- Bekijk de volledige logs via GitHub Actions (niet alleen de samenvatting)
- Vraag om hulp — onduidelijkheid = stop

---

## Wat nooit in git mag

| Categorie | Voorbeelden | Alternatief |
|---|---|---|
| Wachtwoorden | Sportlink, database, Azure | 1Password of Azure Key Vault |
| Tokens en sleutels | GitHub PAT, Azure credentials, API keys | GitHub Secrets of Key Vault |
| Persoonsgegevens | Namen, e-mails, telefoonnummers, geboortedatums | SQL-database (`avg` schema) |
| Databestanden | `*.csv`, `*.xlsx` met ledendata | Lokaal of in SQL-database |
| Verbindingsstrings met credentials | `Server=...;Password=...` | `local.settings.json` (in .gitignore) |
| Lokale paden met gebruikersnaam | `C:\Users\<naam>\...` | Relatieve paden of omgevingsvariabelen |
| TOTP-seeds | `otpauth://totp/...?secret=...` | Alleen in authenticator-app of 1Password |
| Sportlink-logincredentials en `SportlinkAutoLoginEncryptionKey` (#1411) | Gebruikersnaam, wachtwoord, TOTP-instelsleutel, Base64-hostsleutel | Credentials uitsluitend versleuteld in de database via de beheerpagina; hostsleutel als Function App-setting met een recoverykopie in beveiligd secretbeheer. Zie [SPORTLINK-AUTOLOGIN.md](docs/SPORTLINK-AUTOLOGIN.md) |

Bij twijfel: het gaat niet in git.

---

## GitHub branch protection instellen (eenmalig, verplicht)

Om te garanderen dat de Security Gate altijd actief is en niet omzeild kan worden:

1. Ga naar de repository op GitHub
2. **Settings → Branches → Add branch protection rule**
3. Branch name pattern: `main` (herhaal deze stappen voor `develop`)
4. Vink aan:
   - ✅ **Require a pull request before merging**
   - ✅ **Require status checks to pass before merging**
   - ✅ Zoek op en voeg toe: **`Security Gate — blokkeert merge bij fout`**
   - ✅ **Require branches to be up to date before merging**
   - ✅ **Do not allow bypassing the above settings**
5. Laat onder *"Rules applied to everyone including administrators"* **"Allow force pushes" UIT** —
   ook de variant *"Specify who can force push"* met één persoon erin. Zie hieronder waarom dat
   laatste juist de gevaarlijke stand is.
6. Sla op

Hierna kan een merge met een rode Security Gate niet doorgaan, en is een directe push naar `main`
of `develop` geblokkeerd door de verplichte status check — ook voor repo-eigenaren, mits
`enforce_admins` aan staat **en** force pushes uit staan.

### Force pushes verifiëren — niet met één API (#654)

> **Waarom dit een eigen kopje heeft.** Bij #654 leken twee GitHub-API's elkaar tegen te spreken over
> deze instelling op `main`. Er is meer dan een dag aan uitgezocht wélke API loog. Geen van beide:
> ze beantwoorden een verschillende vraag, en niemand had het derde veld opgevraagd. Ondertussen kon
> één account de productiegeschiedenis herschrijven zonder dat een controle dat zichtbaar maakte.

De UI kent drie standen, en twee API-velden dekken die samen pas volledig:

| UI-stand | REST `allow_force_pushes.enabled` | GraphQL `allowsForcePushes` | GraphQL `bypassForcePushAllowances` |
|---|---|---|---|
| Uit (gewenst) | `false` | `false` | `0` |
| Aan → *Everyone* | `true` | `true` | `0` |
| Aan → *Specify who can force push* | `true` | **`false`** ⚠️ | **> 0** |

De onderste rij is de valkuil: **GraphQL `allowsForcePushes` meldt daar `false`** terwijl force
pushen wél kan. Wie alleen dat veld leest, concludeert onterecht "geblokkeerd" — een fout-negatief,
precies de gevaarlijke kant op. De allowlist is **niet** via de REST-API op te vragen; er is geen
veld en geen sub-endpoint voor. (`/protection/restrictions` lijkt het, maar is de gewone
push-restrictie — een andere instelling.)

Controleer daarom altijd **beide** GraphQL-velden:

```bash
gh api graphql -f query='
{ repository(owner: "OWNER", name: "REPO") {
    branchProtectionRules(first: 50) { nodes {
      pattern
      allowsForcePushes
      bypassForcePushAllowances(first: 100) {
        totalCount
        nodes { actor { __typename ... on User { login } ... on Team { slug } ... on App { slug } } }
      }
    } } } }'
```

**Interpretatie:** force pushen is mogelijk als `allowsForcePushes == true` (iedereen met
push-rechten) **óf** `totalCount > 0` (de genoemde actors). Alleen als beide leeg/false zijn kan
niemand het. Let op `pattern`: meerdere regels kunnen dezelfde branch raken, en een verweesde regel
(0 matching refs) telt niet mee — `matchingRefs { totalCount }` verraadt die.

Rulesets zijn een **onafhankelijke tweede bron** en vervangen deze check niet:

```bash
gh api /repos/OWNER/REPO/rules/branches/main   # zoek naar de rule 'non_fast_forward'
```

Dit endpoint dekt géén klassieke branch protection — het geeft een lege lijst terug op een branch die
wél beschermd is. Beide checks zijn dus nodig.

**Uitzetten doe je via GraphQL, niet via de REST-PUT:**

```bash
# 1. regel-id ophalen
gh api graphql -f query='{ repository(owner:"OWNER",name:"REPO"){ branchProtectionRules(first:50){ nodes{ id pattern } } } }'

# 2. uitzetten EN de allowlist expliciet legen
gh api graphql -f query='
mutation($id: ID!) {
  updateBranchProtectionRule(input: {
    branchProtectionRuleId: $id, allowsForcePushes: false, bypassForcePushActorIds: []
  }) { branchProtectionRule { allowsForcePushes bypassForcePushAllowances(first:10){ totalCount } } }
}' -F id=BPR_xxxxx
```

Leeg de allowlist **expliciet**: of `allowsForcePushes: false` hem zelf opruimt is nergens
gedocumenteerd. De GraphQL-mutatie is een *gedeeltelijke* update — weggelaten velden blijven staan.

> ⚠️ **Gebruik `PUT /repos/{o}/{r}/branches/{b}/protection` hier niet.** Dat endpoint is een
> **volledige vervanging** met vier verplichte, nullable velden. Een PUT met alleen
> `allow_force_pushes: false` faalt (422); zet je de rest op `null` om hem geldig te maken, dan wis je
> `required_status_checks`, `enforce_admins`, `required_pull_request_reviews` en `restrictions` — de
> Security Gate-verplichting op `main` verdwijnt dan zonder waarschuwing en zonder dat de
> responsestatus daar iets over zegt.

### Restrisico: oude release-tags

Oude release-tags (v2.1.x–v2.2.0) bevatten nog configuratie-identificatoren uit de tijd vóór #1204
(geen geheimen; in een SPA per ontwerp publiek). Besluit eigenaar 2026-10-04: restrisico
geaccepteerd, geen history-rewrite. Details in het besloten dossier.

### Restrisico: oude issue- en PR-teksten

Besluit eigenaar 2026-10-05: restrisico geaccepteerd, geen verdere redactie. Onderbouwing en
afbakening staan in het besloten dossier. Nieuwe teksten vallen onverkort onder de controleplicht
van dit document.

### Classificatie: Sportlink-clientId

Besluit eigenaar 2026-10-05: de Sportlink-clientId is geclassificeerd als publieke identifier
(restrisico), niet als secret. Onderbouwing staat in het besloten dossier. De classificatie is geen
vrijstelling: de clientId komt niet in git, niet in logs en niet in telemetrie (zie Laag 5). Wijzigt
de leverancier de classificatie, dan wordt het besluit heroverwogen.

### Uitzondering: history-rewrite na een leak

`scripts/security/Clean-GitHistory.ps1` (git-history scrubben na een gepusht secret of PII) eindigt
met `git push --force-with-lease --all`, en daar zit `main` bij. Met force pushes uit is die stap
geblokkeerd — dat is de bedoeling.

Doet dat scenario zich voor, dan zet een beheerder force pushes op `main` **tijdelijk** aan, voert de
scrub uit, en zet ze **direct daarna weer uit** met de mutatie hierboven. Dat is geen omweg maar het
punt van deze instelling: een history-rewrite op productie moet een bewuste, zichtbare handeling zijn
en nooit iets wat per ongeluk kan gebeuren. Een repo-beheerder wordt hierdoor dus nergens
buitengesloten.

---

## Codereview-checklist: geleerde kwetsbaarheidspatronen (securitybatch #1003–#1011, 2026-09-05)

Een CISO-review vond acht kwetsbaarheden die stuk voor stuk een **patroon** zijn, geen incident.
Regressietests per fix voorkomen dat precies díe bug terugkomt; deze checklist voorkomt dat
hetzelfde soort fout ergens anders opnieuw wordt geïntroduceerd. Loop deze door bij codereview
wanneer nieuwe code in een van deze categorieën valt:

| # | Patroon | Regel | Voorbeeld van de fix |
|---|---|---|---|
| 1 | **Identiteits-/auditvelden** | Wie-heeft-dit-gedaan komt altijd uit de server-gevalideerde Easy Auth-claim, nooit uit request-body of querystring. Een client mag nooit zelf claimen wie hij is. | `EasyAuthHelper.GetAuditActor()` (#1003) |
| 2 | **Databaseverbindingen (TLS)** | Een niet-lokale (productie/staging) connectiestring moet certificaat + hostnaam valideren (`VerifyFull`/`verify-full`). Geen normalisatiestap mag dat stilzwijgend afzwakken naar `Require`, ook niet als de aanroeper het expliciet anders vroeg. | `PostgresConnectionStringNormalizer` (#1004) |
| 3 | **PII-/secretscans vóór een externe call** | Een privacy- of secretcheck controleert de **volledige, uiteindelijke** payload (alle velden, inclusief AI-output) **vlak vóór** de externe aanroep — nooit een deelverzameling, en nooit vóór de payload nog aangevuld wordt. | Feedback-PII-gate (#1006) |
| 4 | **Server-side HTTP-aanroepen naar een (deels) door de gebruiker bepaalde URL** | `AllowAutoRedirect=false` + iedere hop opnieuw valideren (schema, poort, adres en host-allowlist van de aanroeper; geen schema-downgrade; begrensde antwoordomvang en looptijd; geen systeemproxy); resolve zelf en verbind met dat exacte IP (voorkomt DNS-rebinding); weiger private/loopback/link-local/CGNAT-bestemmingen en niet-standaardpoorten. | `SsrfProtection` (#1007) |
| 5 | **Publieke foutrapportage** | Nooit vrije `ex.Message`/stacktrace/inner-exceptietekst in een publiek issue/comment. Alleen een vaste allowlist van velden (categorie, exceptietype, fingerprint, tijdstip). Denylist-sanitizers missen per definitie nieuwe foutvormen. | `GitHubIssueReporter` (#1008) |
| 6 | **CI-workflows met productiecredentials** | Een `pull_request`-workflow draait met PR-inhoud (YAML én scripts) — geef zo'n workflow nooit bruikbare productiesecrets. Een privileged stap hoort in een `workflow_run`/protected-environment-context die zijn eigen YAML en bestanden van een vertrouwde ref (main) haalt. | `pre-release-db-check.yml` (#1009) |
| 7 | **Dynamische waarden in gegenereerde HTML** | Alles wat in HTML-tekst of een attribuut terechtkomt wordt context-specifiek geëncodeerd (tekst vs. attribuut), ook als de bron "intern" (de eigen database) lijkt. String-interpolatie zonder encoding is per definitie een injectierisico. | `PlannerHtmlGenerator` (#1010) |
| 8 | **Externe GitHub Actions** | Altijd pinnen op een geverifieerde volledige commit-SHA (met de bedoelde versie als commentaar), nooit op een tag of branch (`@v3`, `@master`) — die zijn wijzigbaar door de upstream-maintainer zonder review hier. | Alle `.github/workflows/*.yml` (#1011) |

**Bij een nieuwe PR:** als de wijziging in een van deze acht categorieën valt, verifieer expliciet
dat het bovenstaande patroon gevolgd wordt — niet alleen dat de functionaliteit werkt. Zie de
individuele issues (#1003, #1004, #1006, #1007, #1008, #1009, #1010, #1011) voor de volledige
analyse, reproductie en acceptatiecriteria per bevinding.

---

## Gedeelde verantwoordelijkheid

Iedereen die aan deze repository werkt — mens of AI-assistent — is verantwoordelijk voor het naleven van dit protocol.

**Voor Claude Code geldt specifiek:**
1. Na elke `git push`: CI-status controleren via `gh pr checks <nr>` of `gh run list` vóór wordt gemeld dat iets klaar is
2. Als een check faalt of de status onduidelijk is: direct stoppen en de gebruiker informeren — nooit stilzwijgend doorgaan
3. Persoonsgegevens, wachtwoorden en tokens worden nooit in bestanden geschreven, ook niet tijdelijk of in commentaar
4. Bij elke twijfel of iets gevoelig is: behandel het als gevoelig en vraag eerst
5. Nooit een merge of push bevestigen zonder geverifieerde groene Security Gate
