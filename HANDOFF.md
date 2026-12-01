# HANDOFF — open punten na release v3.20.1.0 (stand 2026-12-01)

v3.20.1.0 staat live. Wat daarna op `develop` is gemerged, wacht op de volgende release: zie de tabel hieronder en `CHANGELOG.md` onder `[Unreleased]`. Oudere overdrachten staan in de git-geschiedenis van dit bestand en in de gesloten issues.

## Open werk

| Issue | Stand | Wie aan zet |
|---|---|---|
| #2032 teamrooster | PR #2042 is open (andere Claude Code-sessie). Vervolgwerk staat in #2045, voortbouwend op die branch. Werkafspraken staan op de issues. | Claude Code (andere sessie), Codex reviewt |
| #1964 Planning opruimen en bevriezen bij onbereikbaar Sportlink | Stap 1 (opruimen) is gemerged naar `develop` (PR #2043) en wacht op de release. Het uitgeschreven voorstel voor stap 2 wacht op akkoord van de eigenaar; bouwen pas daarna. | Eigenaar (akkoord stap 2). Codex implementeert, Claude Code reviewt. |
| #2033 bewaartermijn mutatie-auditlog als besluit in commentaar en documentatie | Gemerged naar `develop` (PR #2036), wacht op de release. | Niemand |
| #2034 SQL Server-importtests teambegeleiding in de CI-filter | Gemerged naar `develop` (PR #2037), wacht op de release. #2032 breidt dezelfde filterregel in `build.yml` uit. | Niemand |
| #2035 dit bestand opschonen | Gemerged naar `develop` (PR #2038), wacht op de release. | Niemand |
| #2039 themaguard faalt wisselend (SIGPIPE onder `pipefail`) | Gemerged naar `develop` (PR #2044), wacht op de release. | Niemand |
| #2040 letterlijk sjabloon voor de fasecomment in de werkinstructies | Gemerged naar `develop` (PR #2041), wacht op de release. | Niemand |
| #2046 dit bestand bijwerken na de merges | Deze PR. | Claude Code. Codex reviewt. |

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
- SQL Server: tests met `SqlServerFact` in `FunctionApp.Tests` draaien in CI alleen in de job op een verse database en alleen voor de klassen in het filter van die stap. Bewijs voor andere SQL Server-klassen is lokaal.
- Postgres: `FunctionApp.Postgres.Tests` en `Database.Postgres.Tests` draaien in de job op een verse Postgres-database volledig, zonder klassenfilter. De gewone compilejob slaat de databasetests over.
