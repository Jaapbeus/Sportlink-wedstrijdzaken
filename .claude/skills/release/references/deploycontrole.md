# Productiedeploy controleren

Voor het bewijs na een merge vul je `$prNr` in met het nummer van de gemergde productie-PR. Bepaal de
merge-SHA uit die PR en zoek de door die push gestarte deployrun:

```powershell
$mergeSha = gh pr view $prNr --json state,baseRefName,mergeCommit --jq 'select(.state == "MERGED" and .baseRefName == "main") | .mergeCommit.oid'
if ($LASTEXITCODE -ne 0 -or -not $mergeSha -or $mergeSha -notmatch '^[0-9a-f]{40}$') { throw 'Merge naar main niet vastgesteld.' }
$runJson = gh run list --workflow deploy.yml --branch main --event push --commit $mergeSha --limit 2 --json databaseId,headSha,status,conclusion
if ($LASTEXITCODE -ne 0) { throw 'Deployruns konden niet worden gelezen.' }
$runs = @($runJson | ConvertFrom-Json)
```

Bij nul treffers herhaal je de zoekopdracht binnen drie minuten. Bij meerdere treffers, een andere SHA
of een toegangsfout blijft de deploy onbevestigd. Volg uitsluitend de unieke bijbehorende run op de
voorgrond en lees de jobs ook na exitcode 0:

```powershell
if ($runs.Count -ne 1 -or $runs[0].headSha -ne $mergeSha) { throw 'Geen unieke deployrun voor de merge-SHA.' }
$runId = $runs[0].databaseId
gh run watch $runId --exit-status
$watchExit = $LASTEXITCODE
$details = gh run view $runId --json headSha,status,conclusion,jobs,url
if ($LASTEXITCODE -ne 0) { throw 'De jobresultaten ontbreken.' }
$deploy = $details | ConvertFrom-Json
$deploy.jobs | Select-Object name,conclusion
if ($watchExit -ne 0 -or $deploy.headSha -ne $mergeSha -or $deploy.status -ne 'completed' -or $deploy.conclusion -ne 'success') { throw 'Deploy niet geslaagd op de merge-SHA.' }
```

Controleer de lijst van jobs tegen `.github/workflows/deploy.yml` op de merge-SHA. Open via `$deploy.url`
de Deploymentrapportage van dezelfde run en neem de daar vermelde actieve tier over als `$tier` (`Postgres`
of `SqlServer`). Een onbekende tier of ontbrekende job laat de deploy onbevestigd.

```powershell
$verwacht = @('Production ref guard', 'db-check', 'build', 'deploy', 'db-migrate', 'db-migrate-postgres',
             'test', 'blazor-deploy', 'Deploymentrapportage — status per job')
foreach ($naam in $verwacht) {
    if (@($deploy.jobs | Where-Object name -eq $naam).Count -ne 1) { throw "Deployjob ontbreekt of komt meermaals voor: $naam" }
}
switch ($tier) {
    'Postgres'  { $inactief = @('db-check','db-migrate') }
    'SqlServer' { $inactief = @('db-migrate-postgres') }
    default     { throw 'Actieve databasetier niet vastgesteld voor deze deploy.' }
}
foreach ($job in $deploy.jobs) {
    if ($job.conclusion -eq 'skipped' -and $job.name -in $inactief) { continue }
    if ($job.conclusion -ne 'success') { throw "Deployjob niet geslaagd: $($job.name)" }
}
```

Herstel een tijdelijke deployfout volgens `AGENTS.md` of meld de mislukking direct. Stop en meld een rode
Security Gate of AVG-schending. Controleer direct vóór de Playwright-interactie dat de remote `main`
nog op de merge-SHA van de geselecteerde deploy staat:

```powershell
function Assert-LiveMain {
    $ref = @(git ls-remote --exit-code origin refs/heads/main)
    if ($LASTEXITCODE -ne 0 -or $ref.Count -ne 1) { throw 'Actuele main kon niet worden vastgesteld.' }
    $velden = $ref[0] -split '\s+'
    if ($velden.Count -ne 2 -or $velden[1] -ne 'refs/heads/main' -or $velden[0] -ne $mergeSha) { throw 'Main wijkt af van de geselecteerde merge-SHA.' }
}
Assert-LiveMain
```

Open de live Admin GUI met Playwright en controleer `docs/VERSIONING.md` §6b:

- De browserconsole is foutvrij, inclusief CSP, platformstart en `/_framework/`-assets.
- `window.Blazor` is aanwezig en de Microsoft-loginredirect of ingelogde UI werkt zonder foutbanner.
- Open na inloggen een pagina met gegevens en controleer dat die gegevens daadwerkelijk laden.

Controleer direct na de laatste browserwaarneming de remote `main` opnieuw, ook bij een browserfout:

```powershell
Assert-LiveMain
```

Is `main` opgeschoven of kon de SHA op een van beide momenten niet worden bevestigd, rapporteer de
uitslag van de geselecteerde deployrun apart. De browseruitkomst kan dan niet aan die deploy worden
toegeschreven. Geef geen tag vrij en start op grond van die uitkomst geen hotfix. Bij een bevestigde
SHA en een mislukte rendercheck meld je dit direct en volg je de hotfixroute vanaf `main`. Meld bij
ontbrekend bewijs welke controle openstaat. Alleen na alle controles mag `$mergeSha` door naar R7.
