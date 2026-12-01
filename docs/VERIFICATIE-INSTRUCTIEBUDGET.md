# Instructiebudget voor Codex en Claude Code

Implementatie- en verificatieplan bij #2060, gemeten op 1 december 2026. De nulmeting gebruikt
`0e49a54ec3cf793ef7e42f7c030fed904bf417a3` op develop. Dit dossier beschrijft die overgang.
De werkafspraken zelf staan in de AGENTS.md-bestanden en de skillbronnen.

## Van twee vrije bytes naar onderhoudsruimte

| Onderdelen | Vóór | Deze wijziging | Vast werkplafond | Bezet na wijziging | Vrij tot blokkade |
|---|---:|---:|---:|---:|---:|
| Root, bytes | 27.572 | 22.009 | 27.574 | 79,82% | 5.565 |
| FunctionApp, bytes | 2.637 | 2.045 | 2.637 | 77,55% | 592 |
| Langste keten, bytes | 30.211 | 24.056 | 30.213 | 79,62% | 6.157 |
| Root, regels | 193 | 140 | | | |
| FunctionApp, regels | 16 | 14 | | | |

De keten telt beide bestanden plus twee scheidingsbytes. De werkplafonds zijn strenger dan de structurele
CI-maxima van 27, 4 en 30 KiB. Van de 32.768 bytes die de Codex-projectlader standaard beschikbaar stelt,
gebruikt de keten nu 73,41% (was 92,20%). De reserve van één bestand kan alleen worden benut zolang ook de keten past.

1. **Meet op de beperking die vandaag werk tegenhoudt.** Een besparing van meer dan 1.024 bytes verplichtte
   tot verlaging van het CI-plafond. De nieuwe guard houdt de werkplafonds vast. Tot en met 80% is regulier
   onderhoud. Daarboven waarschuwt CI en toont de resterende bytes. Boven het werkplafond blokkeert CI.
   Zonder die wijziging zou dezelfde inkorting opnieuw tot een vrijwel volle instructie leiden.
2. **Houd beslisregels waar beide agents ze zien.** Bevoegdheid, verboden, stopvoorwaarden en escalatie staan
   in de gedeelde kern. Commando’s, naamvoorbeelden en uitvoeringsstappen hebben een toepasselijk leesmoment.
   Codex ontdekt de projectinstructies van root naar werkmap. Een extra genest bestand op hetzelfde pad
   verbruikt hetzelfde gecombineerde budget. [OpenAI over AGENTS.md](https://learn.chatgpt.com/docs/agent-configuration/agents-md)
3. **Laad een procedure bij de bijbehorende taak.** De twee CLAUDE.md-bestanden blijven stubs van elk 90 bytes
   (repo-maximum 300). Een extra Claude-import zou de volledige inhoud aan de startcontext toevoegen.
   Anthropic adviseert minder dan 200 regels per instructiebestand. Bij de start van een skill wordt de
   eigenlijke werkwijze relevant. Beide leveranciers ondersteunen bijbehorende referentiebestanden.
   [Anthropic over projectgeheugen](https://code.claude.com/docs/en/memory) ·
   [Anthropic over skills](https://code.claude.com/docs/en/skills) ·
   [OpenAI over skills](https://developers.openai.com/codex/skills/)
4. **Toets groei, laden en regelbehoud apart.** De guard kan een byteoverschrijding bewijzen.
   De CLI-proeven laten zien welke bestanden in context komen. De onafhankelijke reviewer beoordeelt of
   actor, aanleiding, verplichting, uitzondering en consequentie van iedere regel gelijkwaardig zijn gebleven.

## Alle ingangen en skills

Regels en bytes in deze tabel betreffen de skillinstructie zelf. Anthropic adviseert minder dan 500 regels
per SKILL.md. Voor deze herindeling is 400 regels het onderhoudsdoel. Dit is een leesbaarheidsrichtlijn.
Codex ontdekt naam en beschrijving vooraf en laadt de volledige skill bij gebruik.

| Skill | Bron | Regels vóór → na | Bytes vóór → na |
|---|---|---:|---:|
| autonoom | gedeeld | 600 → 350 | 29.869 → 17.834 |
| startdebug | gedeeld | 397 → 397 | 24.082 → 24.082 |
| release | gedeeld | 285 → 285 | 14.229 → 14.229 |
| sluitsessie | gedeeld | 257 → 257 | 13.088 → 13.088 |
| review-codex-poller | gedeeld | 128 → 128 | 8.179 → 8.179 |
| zelftest | alleen Claude | 225 → 225 | 10.810 → 10.810 |
| supabase-check | alleen Claude | 123 → 123 | 6.291 → 6.291 |

De vijf gedeelde bronnen staan in `.agents/skills/`. De synchronisatie vergelijkt ook alle bestanden in
de vijf kopieën onder `.claude/skills/`. De twee uitzonderingen staan in `scripts/ci/skills-alleen-claude.txt`.
De projectinstellingen, de drie opdrachtteksten in `.github/workflows/claude-issue-turn.yml` en bestaande
Copilot-laadroutes zijn geïnventariseerd. De workflow geeft context aan afzonderlijke CI-runs. De repo
heeft geen afzonderlijke getrackte Copilot-instructie. Persoonlijke of beheerde instructies buiten de repo
vallen buiten deze meting.

## Herkomst en bestemming voor de review

De regelnummers links verwijzen steeds naar de nulmeting. Gebruik `git show 0e49a54e:AGENTS.md | nl -ba`
en de diff van de aangeboden commit. De onderstaande bereiken bestrijken alle regels van beide oorspronkelijke
bestanden. Witregels en koppen horen bij het aangrenzende onderwerp. Vergelijk binnen elke rij elke verplichting,
in beide richtingen. Controleer bij een verwijzing of de agent vóór de handeling opdracht krijgt het doel te lezen.

| Oorspronkelijke regels | Vindplaats na de wijziging | Wat Claude toetst |
|---|---|---|
| Root 1–6, 176–193 | Inleiding en Leesmomenten | Geldige paden vanaf de repo, taak vóór handeling, canary als laatste regel. |
| Root 7–15 | Absolute veiligheidsregels 1–4, VERSIONING §6b | CI, deploy per job in de voorgrond, uitzonderingen per tier, live gegevens na login, herstel bij falen, executable hooks en privacy. |
| Root 16–24 | Absolute veiligheidsregels 4a–6, SECURITY onder GitHub-publicatie | Alle publicatiekanalen en beide agents. Inclusief verbod op vindaanwijzingen bij een onverholpen risico, voorbeeldwaarden en besloten notitie. |
| Root 25–36 | Kostenbeleid en Rollen | Bevestiging, Learn-prijscheck, termijn, stopmelding en verantwoordelijkheden. |
| Root 37–54 | Gescheiden eigenaarschap en Bevoegdheden | Eén implementer, onafhankelijke reviewer, toewijzing, labels, parallelle scope, overdracht, grenzen van onderzoek en merge. |
| Root 55–74 | Review en turn, Zelfmerge, SHADOW en CONTRIBUTING fasecomments | Eén beurt, bevroren SHA, read-only review, blokkades, teruggave, drie rondes, bewijs en eigenaarspaden. Een geplande review start geen ontwikkeling. |
| Root 75–90 | Gedeelde debugomgeving en Werkinstructies wijzigen | Runtime-reservering, geen vreemde service stoppen, instructiebron, synchronisatie, guards en memory. De vaste onderhoudsruimte is de bedoelde beleidswijziging. |
| Root 91–104 | Sessie-isolatie, CONTRIBUTING onder Sessie-isolatie (S0), VERSIONING §6b | Expliciete basis en pad, naam per agent, hervatten, eigen cleanup en beperkte hotfixbackport. |
| Root 105–116 | Ontwikkelcyclus stappen 1–2b, VERIFICATIE-SCRIPTS onder Verificatielus vóór overdracht | Beide tiers, buildvolgorde, maximaal drie iteraties, CSP, health, browser en documentatiecontrole. |
| Root 117–133 | Stappen 3–5, Afronding, Labels en GitHub-taal | Expliciete staging, draft/ready, escalatie, PR en issue rapporteren, bron bij widgetmeldingen, lifecycle, Nederlandse communicatie. |
| Root 134–148 | Multi-club, Architectuurinvarianten en ARCHITECTUUR §8.1.5 | Testdata uit de bestaande lijst, code-behind, UTC, schema én host bij URL-toetsing, guard moet rood kunnen, autorisatiewrappers en uitzonderingen. |
| Root 149–163 | Architectuurinvarianten van teamresolutie tot live tests | AI-prompt, tierpariteit, RLS en Advisors, indexen, planning, Graph en egress, feedbackprincipal, retentie, Club-token- en schrijfgrens. |
| Root 164–175 | Architectuurinvarianten, Versiebeheer en release, VERSIONING §6 | Beide platformen, auth, OpenAPI, exports, drie csproj’s, versie per wijziging, changelog, securitypoort en migratievolgorde. De auth-test verwijst nu naar de volledige bestaande profielentabel. |
| FunctionApp 1–6 | Inleiding en harde stops in de submap, laadgids | Ook bij ontbrekende rootimport eerst de root lezen. Rechten en rol van beide tiers. |
| FunctionApp 7–16 | Operationele bullets en slotregel in de submap | Pooling, logging, sync (incl. tijdsrichting en adminrol), autologin, feedback, tests en canary. |

Voor de skill autonoom zijn de oorspronkelijke regels 87–137, 257–397, 498–530 en 536–579 te vergelijken
met respectievelijk `references/zelfmerge.md`, `implementatie.md`, `debug.md` en `eindrapport.md` onder de
skillbron. De hoofdinstructie stuurt de agent aan om elk document in de juiste fase te openen. De overige
fasen zijn in de hoofdinstructie terug te vinden. De controles op een productiedeploy in de oude regels
153–168, 342–382, 460, 543 en 594–595 zijn met opzet rechtgezet. Een geslaagde workflow met een
overgeslagen actieve migratie of zonder live browserbewijs mag geen melding ‘productie gezond’ geven.
Bevoegdheid voor de productiehandeling volgt de bestaande releaseprocedure.

## Reproduceren op de aangeboden commit

Voer deze controles vanuit een schone checkout van de aangeboden SHA uit. Python 3.12 draait ook de
TOML-vergelijking die Python 3.9 wegens het ontbreken van de standaardmodule overslaat.

```sh
wc -lc AGENTS.md FunctionApp/AGENTS.md
python3 scripts/ci/check-agent-instructies.py
python3 scripts/ci/check-agent-instructies.test.py
python3 scripts/ci/check-agent-instructies.mutaties.py
python3 scripts/ci/sync-skills.py
python3 scripts/dev/controleer-instructielading.py
```

- **Guard en negatieve tests.** Op de nulmeting slaagden 113 fixtures en werden alle 172 mutanten gedetecteerd. Op de kandidaat slaagden alle 112 fixtures en werden alle 174 mutanten gedetecteerd. De tests voor de verplichte verlaging zijn vervangen door tests voor waarschuwing en hergroei. De skillsynchronisatie en de registerguard slaagden.
- **Praktische onderhoudsproef.** Voeg in een tijdelijke kopie, direct onder de eerste kop, een regel van
  63 ASCII-letters plus newline toe aan de root en 95 plus newline aan FunctionApp. Draai de guard met
  precies dezelfde plafonds. Op de nulmeting geeft dit drie fouten en exit 1. Op de kandidaat geeft dit
  drie waarschuwingen en exit 0. De fixtures toetsen daarnaast de grens bij exact 80% en de eerste byte
  erboven, tot en met het harde plafond en de eerste byte erboven.
- **Werkelijke laadroutes.** Met Codex CLI 0.158.0 bevat de modelinvoer vanuit de root de volledige roottekst
  en vanuit FunctionApp beide volledige teksten in volgorde. Claude Code 2.1.332 vermeldt vanuit de root
  de rootstub en de rootbron. Vanuit de submap toont een schoon tijdelijk profiel beide stubs en de
  submapbron. Met toestemming voor externe imports verschijnt ook de rootbron. De laadgids bevat tevens
  de test voor laden op aanvraag, canaries en andere clients.
- **Inhoudelijke beslissing.** Laat Claude per rij de oude en nieuwe beslisuitkomst vergelijken. Leg prioriteit,
  regel, bewijs en vereiste correctie op de aangeboden SHA vast. Toets in het bijzonder een rode Security Gate,
  een gewijzigde review-SHA, een onverholpen bevinding, een onbevoegde deploy, een overgeslagen actieve migratie,
  een ontbrekende rootimport en een geldige kleine groei. Ga voor de historische verliesgevallen ook
  `DOSSIER-AGENTINSTRUCTIES-BUDGET.md` §7 langs. Een ontbrekende bestemming of verzwakte stop vraagt herstel
  en review op een nieuwe commit. De eigenaar beslist over de merge van werkinstructies.
