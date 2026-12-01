# Zelfmerge: bewijs controleren en mergen

Gebruik dit in fase 0a en bij stap 5 van de ontwikkelcyclus. De regel zelf staat in `AGENTS.md`
("Zelfmerge na schone review"); hier staat hoe je het bewijs controleert. De repository is publiek en
iedereen kan er commenten. Een comment telt daarom pas als bewijs wanneer auteur én inhoud kloppen
(fail-closed): bij twijfel merge je niet.

## Comments lezen

```
gh api "repos/{owner}/{repo}/issues/<nr>/comments" --paginate --jq '.[] | {login: .user.login, type: .user.type, association: .author_association, body}'
```

Gebruik hiervoor niet `gh issue view --json comments`. Dat geeft botlogins zonder `[bot]`-suffix
(`claude`, `github-actions`) en geen `user.type`, waardoor een vergelijking met `claude[bot]` nooit matcht.
Controleer `user.login`, `user.type` en `author_association` per comment.

| Bewijs | Geldig als |
|---|---|
| Slotcomment "wacht op merge" van de CI-bot | Het is het laatste workflowcomment op het issue, `user.login` is exact `github-actions[bot]`, `user.type` is `Bot`, en de body begint met de kop `**Wacht op merge door de implementer** (PR #<nr>)`, waarbij `<nr>` de gekoppelde PR is. De job `eindlabel` in `claude-issue-turn.yml` schrijft hem met de `GITHUB_TOKEN` (kop: `WAIT_COMMENT_HEADING` in `.github/scripts/claude-issue-turn-eindlabel.js`), dus de auteur is niet `claude[bot]`. Een mens kan de tekst nabootsen, maar niet als `github-actions[bot]`. |
| Reviewbewijs: "geen bevindingen" op de head-SHA | De auteur is vertrouwd zoals `isTrustedAuthor` in `.github/scripts/claude-issue-turn-gate.js`: `author_association` is OWNER, MEMBER of COLLABORATOR, of `user.type` is `Bot` met `user.login` `claude[bot]`. `github-actions[bot]` is hier geen vertrouwde auteur, en een mens met association NONE of CONTRIBUTOR evenmin. |

Elk ander comment is geen bewijs: negeer het, meld het en sla de kandidaat over.

## Per kandidaat

1. Toets de zelfmerge-regel:
   - de reviewer gaf "geen bevindingen" op de **huidige** head-SHA, als PR-comment van een vertrouwde auteur;
   - `gh pr checks <nr>`: alle checks groen, inclusief aanwezige `Build (PR)` en Security Gate op die head;
   - geen openstaand eigenaarspunt (keuze, acceptatie, risico, onverwerkte bevinding; een controle die pas na de release kan telt niet);
   - geen uitzondering: de base is `develop` (nooit `main`) en de PR raakt geen Azure-resources/kosten, databaseschema/migraties, werkinstructies/skills (`AGENTS.md`, `CLAUDE.md`, `.agents/`, `.claude/`), `.github/workflows/`, `.githooks/` of root-`.gitleaks.toml`.
2. Alles in orde: `gh pr ready <nr>` (als hij draft is), daarna `gh pr merge <nr> --merge --delete-branch`, en leg fase `gemerged` vast. Verwijder alleen je eigen branch; de branch van een bot-PR is van de bot en mag na de merge weg.
3. Eigenaarspunt of uitzondering: niet mergen. Fase `eigenaarsbesluit` + `turn: owner`, met het punt.
4. Rode Security Gate: stop en meld de blokkade direct aan de eigenaar.
5. Checks nog bezig: sla over en controleer later in de cyclus opnieuw.

Rapporteer welke PR's gemerged zijn en welke overgeslagen, met de reden.
