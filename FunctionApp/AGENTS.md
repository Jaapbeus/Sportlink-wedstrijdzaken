# AGENTS.md — FunctionApp/ (SQL Server-tier)

De rootregels gelden ook hier en zijn leidend. Ontbreken ze in je context, lees **vóór elke actie** `../AGENTS.md`. Claude Code kan bij start in deze submap de rootimport overslaan als externe imports geen projecttoestemming hebben. Codex laadt beide bestanden.

**Harde stops.** Rode Security Gate: stop, meld, geen merge. Geen geheimen, persoonsgegevens of clubwaarden in bestanden of GitHub. Werk in je eigen worktree. Nooit direct naar main/develop. Azure-resources en tierwijzigingen vragen expliciete bevestiging. Merge/deploy alleen volgens de autorisatie van de eigenaar.

- SQL Server, `net10.0` isolated, namespace `SportlinkFunction`. Productie draait op Postgres. Lever op beide gebouwde tiers. Behoud `Pooling=false` in `SystemUtilities.DatabaseConfig`: gepoolde sessies blokkeren na `Dispose()` de auto-pause.
- Log endpoint en `wedstrijdcode`. Nooit de Sportlink-request-URL of `clientId` in git, logs of telemetrie. CI blokkeert URL-placeholders (#1200).
- Alleen `/programma` levert toekomstige wedstrijden. `/uitslagen` verrijkt scores en voegt uitsluitend verleden wedstrijden toe. Overschrijf geen gedeelde wedstrijd-, team-, veld- of aanvangsgegevens. Handmatige `GET /api/sync-matches` vereist Entra-Bearer met rol `admin`. De master key geeft geen toegang.
- Voer nooit de automatische Sportlink-login uit. Geen credentials of `SportlinkAutoLoginEncryptionKey` in code, logs of tekst. Lees vóór dit werk `../docs/SPORTLINK-AUTOLOGIN.md`.
- `POST feedback/*` staat open voor admin én user via `ExecuteAuthenticatedAsync`. Melder alleen uit de Easy Auth-principal, nooit in het publieke issue. Lees vooraf `../docs/FEEDBACK.md`.
- Test vanaf de reporoot met `dotnet test FunctionApp.Tests/FunctionApp.Tests.csproj`. SQL Server lokaal in Docker (DEVELOPER-SETUP §4.4). Lees voor velden, nieuwe bronnen en debug-SQL `../docs/SPORTLINK-DATASERVICE.md` en voor routes `../docs/API.md`.

Laadcontrole: einde van FunctionApp/AGENTS.md bereikt (canary FUNCTIONAPP-EINDE-1898).
