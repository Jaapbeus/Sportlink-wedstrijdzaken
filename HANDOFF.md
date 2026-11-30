# HANDOFF — open punten na release v3.20.1.0 (stand 2026-11-30)

v3.20.1.0 staat live. `develop` en `main` hebben dezelfde inhoud. Oudere overdrachten staan in de git-geschiedenis van dit bestand en in de gesloten issues.

## Open werk

| Issue | Stand | Wie aan zet |
|---|---|---|
| #2032 teamrooster (plan) | Planversie 3 met planreview van Codex. De verwerking loopt in een andere Claude Code-sessie. | Claude Code (andere sessie) |
| #1964 Planning opruimen en bevriezen bij onbereikbaar Sportlink | Toegewezen op 2026-11-30. Stap 1: opruimen. Stap 2: eerst een uitgeschreven voorstel. Bouwen pas na akkoord van de eigenaar. | Codex (implementer, door de eigenaar te starten). Claude Code reviewt. |
| #2033 bewaartermijn mutatie-auditlog als besluit in commentaar en documentatie | In uitvoering. | Claude Code. Codex reviewt. |
| #2034 SQL Server-importtests teambegeleiding in de CI-filter | In uitvoering. Workflowwijziging: de eigenaar keurt de merge goed. | Claude Code. Codex reviewt. |
| #2035 dit bestand opschonen | In uitvoering. | Claude Code. Codex reviewt. |

## Eigenaarsbesluiten van 2026-11-30 (beslissurvey)

1. E-mailverwerking (#42, #43): de testperiode met controle vooraf loopt door. Het eerste voorstel kwam alleen bij de review-ontvanger aan. Na twee weken en minstens tien kloppende voorstellen komt de vraag over fase 2 (#43) terug bij de eigenaar, rond 14 december 2026.
2. Testwedstrijd van 16 januari 2027 (aangemaakt via de app voor de proef van #1917): hij blijft staan tot de volgende proef. De eigenaar verwijdert hem uiterlijk 1 januari 2027 in Sportlink. Daarna controleren we na de synchronisatie alleen lezend dat hij uit de eigen gegevens weg is.
3. Bewaartermijn mutatie-auditlog: 365 dagen, standaard en per club instelbaar. Dit is het definitieve besluit (#2033).
4. De hoofd-checkout is eenmalig, zonder schrijfacties, naar de laatste release gezet. Agents lezen de actuele stand altijd van `origin/develop`, nooit uit de hoofd-checkout.

## Eigenaarsacties zonder besluit

- Na v3.20.1.0 één keer inloggen op de live beheeromgeving. Controleer dat een pagina met gegevens laadt.
- Verwijder de achtergebleven Dependabot-branch voor DevServer 11.0.0 (PR #1973, gesloten zonder merge). Agents mogen geen remote branches verwijderen.

## Bekende beperkingen

- Het commentaar in `Database/dbo/Tables/AppSettings.sql` en `Database/dbo/System Stored Procedures/sp_CleanupSportlinkMutationAudit.sql` noemt 365 dagen nog als uitgangspunt. Aanpassen is een schemawijziging. Dat gaat mee met een volgende schema-PR.
- Tests met `PostgresFact` of `SqlServerFact` draaien in CI alleen in de jobs op een verse database, en alleen voor de klassen in hun filter. Bewijs voor andere klassen is lokaal.
