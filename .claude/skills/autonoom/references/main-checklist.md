# Stap F — Controle vóór een release of hotfix naar `main`

Elke merge naar `main` activeert de productiedeploy. Een feature volgt de zelfmerge-regel naar
`develop`; deze checklist is verplicht vóór iedere merge naar `main` binnen de door de eigenaar gestarte
`/release` (fase 3.5). Laat de andere agent een hotfix op de actuele head-SHA reviewen en verwerk de
bevindingen. De release zelf volgt de one-shotprocedure, zonder agentreview.

Toets elk punt aan de actuele head:

1. **CI volledig groen**: alle Actions-checks gecontroleerd, inclusief een geslaagde Security Gate en CodeQL. Alleen een aantoonbaar niet-toepasselijke job mag `skipped` zijn.
2. **Geen hardcoded club-identifiers** (resourcenamen, tenant- of client-ID's, Azure-URL's, SWA-URL's, domeinnamen). Het resultaat van deze scan moet leeg zijn; anders eerst herstellen:
   ```
   gh pr diff <nr> | grep -iE "(func-|swa-|\.azurewebsites\.|\.database\.windows\.|[0-9a-f]{8}-[0-9a-f]{4})"
   ```
3. **Geen persoonsgegevens** (namen, e-mailadressen) in gewijzigde code, docs of comments.
4. **CHANGELOG** bevat de entry voor dit issue onder `[Unreleased]`, en na de versieafsluiting in R4 onder het juiste releaseversienummer.
5. **Geen nieuwe betaalde Azure-resources** (kostencheck).
6. **API-responses lekken geen e-mail, telefoon of naam** naar de client. Controleer de gewijzigde Function-bestanden: zoek op `EmailAdres`, `Telefoonnummer` en naamvelden in SQL-query's die als JSON teruggaan.

Eén rood, openstaand of onbewezen punt blokkeert de merge naar `main`; een overgeslagen Security Gate
ook. Bij een rode Security Gate of AVG-schending stop je en meld je het. Een gewone buildfout herstel je
op de eigen branch, waarna je de nieuwe push controleert, of je behoudt de draft-PR voor het
eigenaarsbesluit.

Na een groene checklist voert alleen de geautoriseerde `/release` de merge naar `main` uit. Volg bij R6
de gedeelde deploycontrole, inclusief de pagina met gegevens na login. Ontbrekend bewijs blokkeert de
tag en de succesmelding.
