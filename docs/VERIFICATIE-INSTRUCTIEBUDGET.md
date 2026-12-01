# Instructiebudget voor Codex en Claude Code

Implementatie- en verificatieplan bij #2060, gemeten op 1 december 2026. De nulmeting gebruikt
`0e49a54ec3cf793ef7e42f7c030fed904bf417a3` op develop. Dit dossier beschrijft die overgang.
De werkafspraken zelf staan in de AGENTS.md-bestanden en de skillbronnen.

## Van twee vrije bytes naar onderhoudsruimte

| Onderdelen | Vóór | Deze wijziging | Vast werkplafond | Bezet na wijziging | Vrij tot blokkade |
|---|---:|---:|---:|---:|---:|
| Root, bytes | 27.572 | 22.054 | 27.574 | 79,98% | 5.520 |
| FunctionApp, bytes | 2.637 | 2.045 | 2.637 | 77,55% | 592 |
| Langste keten, bytes | 30.211 | 24.101 | 30.213 | 79,77% | 6.112 |
| Root, regels | 193 | 140 | | | |
| FunctionApp, regels | 16 | 14 | | | |

De keten telt beide bestanden plus twee scheidingsbytes. De werkplafonds zijn strenger dan de structurele
CI-maxima van 27, 4 en 30 KiB. Van de 32.768 bytes die de Codex-projectlader standaard beschikbaar stelt,
gebruikt de keten nu 73,55% (was 92,20%). De reserve van één bestand kan alleen worden benut zolang ook de keten past.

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
| autonoom | gedeeld | 600 → 335 | 29.869 → 17.659 |
| startdebug | gedeeld | 397 → 397 | 24.082 → 24.082 |
| release | gedeeld | 285 → 294 | 14.229 → 15.073 |
| sluitsessie | gedeeld | 257 → 257 | 13.088 → 13.123 |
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
De release-skill verwijst in R6 naar dezelfde [deploycontrole](../.agents/skills/release/references/deploycontrole.md).
De procedure koppelt alle jobs aan de merge-SHA en vergelijkt die SHA met de remote main vóór en na de
browsercontrole. R7 maakt de geannoteerde tag op diezelfde commit. Bevoegdheid voor de productiehandeling
volgt de bestaande releaseprocedure.

## Verwerking van reviewronde 1

Claude Code heeft de oorspronkelijke afspraken onafhankelijk vergeleken op `1e088d7b`. De nummers
hieronder verwijzen naar de [eerste review op de PR](https://github.com/Jaapbeus/Sportlink-wedstrijdzaken/pull/2061#issuecomment-7319338563).

| Bevindingen | Wat nu getoetst kan worden |
|---|---|
| P2-1, P3-1 en P3-2 | De root noemt de toegestane labelsoorten. Een ontbrekende tool of onuitgevoerde check telt nooit als geslaagd. Gereedmelding vergt alle groene Actions en het toepasselijke bewijs, inclusief controle per deployjob. |
| P2-2, P3-3 t/m P3-7 | De kern benoemt geaggregeerd lezen en rapporteren van MCP-logs, geen branchwissel in de hoofd-checkout, bijwerken van de eigen branch, de bevoegdheidsgrens van memory, publicatie na raadplegen van SECURITY en zelfstandig lezen van de publieke dataservice. |
| P2-3, P3-9 | Stap F geldt vóór de merge naar main en blokkeert bij ieder rood of onbewezen punt. Fase 3.5 laat deze stap vooraf lezen. Fase 0d/3d en stap R6 gebruiken dezelfde procedure voor de merge-SHA van de productie-PR. De selectie is alleen-lezen bevestigd tegen de bestaande deploy van PR #2055. Op verzoek van de eigenaar vereist ook een zelfstandig gestarte release de geslaagde actieve migratie en een werkende pagina met gegevens na login vóór de tag. |
| P2-4 | De guard controleert Markdown-codeblokken en lokale procedurelinks in de skillmappen. In een tijdelijke kopie van beide volledige bomen veroorzaakt een open codeblok in debug.md een fout in zowel bron als spiegel. Hernoem het bestand in beide bomen en de guard meldt twee gebroken links. Beide mutaties bleven met de oude guard groen, ook wanneer de synchronisatie slaagde. |
| P3-8 | De Entra- en ontwikkelverwijzingen wijzen rechtstreeks naar de actuele gebruikersrollentest of de verificatielus vóór overdracht. Sluit- en debugprocedures verwijzen naar de uitvoerbare stap. |

## Verwerking van reviewronde 2

Claude bevestigde het herstel van alle dertien bevindingen en meldde P3-10. Een verwijzing op een
vervolgregel met vier spaties onder een lijstpunt werd als code overgeslagen. In dezelfde proef geeft
de guard nu twee fouten op regel 2, één voor de skillbron en één voor de spiegel. Tests dekken ook
geneste lijsten, tabs en echte codevoorbeelden. De R6-uitbreiding volgt het besluit van de eigenaar.
[Review van ronde 2](https://github.com/Jaapbeus/Sportlink-wedstrijdzaken/pull/2061#issuecomment-7320830344)

## Verwerking van reviewronde 3

Claude bevestigde het herstel van P3-10 en vond één resterende afwijking in R6. Bij een waargenomen
fout in de live GUI krijgt de eigenaar nu direct een storingsmelding, ook als `main` ondertussen
verschuift. Bij een verschoven of onleesbare SHA worden de deploy en de browser opnieuw gecontroleerd
op de actuele `main` vóór het hotfixbesluit. Bij een bevestigde SHA volgt direct de hotfixroute.
De proef toetst ook dat ontbrekend browserbewijs de tag blokkeert.
[Review van ronde 3](https://github.com/Jaapbeus/Sportlink-wedstrijdzaken/pull/2061#issuecomment-7322389319)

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
pwsh -NoProfile -File scripts/dev/Test-ReleaseDeploycontrole.ps1
```

- **Guard en negatieve tests.** Op de nulmeting slaagden 113 fixtures en werden alle 172 mutanten gedetecteerd. Op de kandidaat slaagden alle 119 fixtures en werden alle 181 mutanten gedetecteerd. De tests voor de verplichte verlaging zijn vervangen door tests voor waarschuwing en hergroei. De skillsynchronisatie en de registerguard slaagden.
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
- **Releasecontrole.** De laatste proef vereist PowerShell 7 en jq. Ze voert de opdrachten uit R6 en R7
  uit met gesimuleerde Git-, GitHub- en browserresultaten. De 37 gevallen omvatten een ontbrekende job,
  een overgeslagen actieve migratie, een ontbrekende merge-SHA en een gewijzigde main vóór of na de
  browsercheck of bij de tag. Bij een waargenomen live fout wordt ook de directe storingsmelding getoetst.
  Bij een verschoven of onleesbare SHA volgt hercontrole op de actuele main vóór het hotfixbesluit.
  Een productiebrowser en echte tag vallen buiten deze proef.
- **Inhoudelijke beslissing.** Laat Claude per rij de oude en nieuwe beslisuitkomst vergelijken. Leg prioriteit,
  regel, bewijs en vereiste correctie op de aangeboden SHA vast. Toets in het bijzonder een rode Security Gate,
  een gewijzigde review-SHA, een onverholpen bevinding, een onbevoegde deploy, een overgeslagen actieve migratie,
  een ontbrekende rootimport en een geldige kleine groei. Ga voor de historische verliesgevallen ook
  `DOSSIER-AGENTINSTRUCTIES-BUDGET.md` §7 langs. Een ontbrekende bestemming of verzwakte stop vraagt herstel
  en review op een nieuwe commit. De eigenaar beslist over de merge van werkinstructies.
