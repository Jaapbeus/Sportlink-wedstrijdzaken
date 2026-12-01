# Lokale reproductie van R6/R7 uit de release-skill. PowerShell 7 en jq vereist.
# Git en gh zijn fixtures. De browserwaarneming is gesimuleerd: dit bewijst geen live rendercheck.
param([string]$Repo = (Get-Location).Path)
$ErrorActionPreference = 'Stop'
$null = Get-Command jq -CommandType Application -ErrorAction Stop

function Get-Codeblok([string]$Markdown) {
    foreach ($match in [regex]::Matches($Markdown, '(?ms)^```powershell\r?\n(.*?)^```[ \t]*\r?$')) {
        $blok = [scriptblock]::Create($match.Groups[1].Value)
        $commandos = $blok.Ast.FindAll({param($node) $node -is [Management.Automation.Language.CommandAst]}, $true)
        foreach ($aanroep in $commandos) {
            if ($aanroep.GetCommandName() -notin @('gh','git','ConvertFrom-Json','Select-Object','Where-Object','Assert-LiveMain','Write-Warning')) {
                throw 'Onverwacht commando in de skill. Controleer het en voeg zo nodig een lokale mock toe.'
            }
        }
        $blok
    }
}
$skillDir = Join-Path $Repo '.agents/skills/release'
$deployBlokken = @(Get-Codeblok (Get-Content -Raw (Join-Path $skillDir 'references/deploycontrole.md')))
$skill = Get-Content -Raw (Join-Path $skillDir 'SKILL.md')
$tagBlokken = @(Get-Codeblok (($skill -split '(?m)^## R7 — Tag en afronding\r?$')[1] -split '(?m)^## ')[0])
if ($deployBlokken.Count -ne 7 -or $tagBlokken.Count -ne 1) {throw 'Onverwachte indeling van R6 of R7.'}

$sha = 'a' * 40
$andereSha = 'b' * 40
$prNr = 12
$gewoneJobs = @('Production ref guard','build','deploy','test','blazor-deploy','Deploymentrapportage — status per job')
function New-Run($id, $head, $workflow='deploy.yml', $branch='main', $event='push') {
    @{databaseId=$id; headSha=$head; workflow=$workflow; headBranch=$branch; event=$event}
}
function Get-Optie($argumenten, $optie) {
    $i = [array]::IndexOf($argumenten,$optie)
    if ($i -lt 0 -or $i + 1 -ge $argumenten.Count) {throw "MOCK: ontbrekende optie $optie"}
    $argumenten[$i+1]
}
function gh {
    $global:LASTEXITCODE = 0
    switch ($args[0..1] -join ' ') {
        'pr view' {
            if ($args[2] -ne $prNr) {throw 'MOCK: verkeerde PR'}
            $f.PR | ConvertTo-Json -Depth 3 | jq -r (Get-Optie $args '--jq')
        }
        'run list' {
            $workflow = Get-Optie $args '--workflow'
            if ($workflow -in @('release.yml','close-released-issues.yml')) {
                if (-not $f.Gepusht) {throw 'MOCK: tagworkflow opgevraagd vóór een geslaagde push'}
                return
            }
            $global:LASTEXITCODE = $f.ListExit
            if ($f.ListExit) {return}
            $filters = @{workflow=$workflow;headBranch=(Get-Optie $args '--branch');headSha=(Get-Optie $args '--commit');event=(Get-Optie $args '--event')}
            $treffers = foreach ($run in $f.Runs) {
                if ($f.NegeerFilters -or @($filters.Keys | Where-Object {$filters[$_] -ne $run[$_]}).Count -eq 0) {$run}
            }
            ConvertTo-Json -InputObject @($treffers | Where-Object {$_} | Select-Object -First (Get-Optie $args '--limit')) -Compress
        }
        'run watch' {
            if (($args -join ' ') -ne 'run watch 5 --exit-status') {throw 'MOCK: verkeerde watch-opdracht'}
            $f.Gevolgd = $true
            $global:LASTEXITCODE = $f.WatchExit
        }
        'run view' {
            if (-not $f.Gevolgd -or $args[2] -ne 5) {throw 'MOCK: verkeerde run of watch overgeslagen'}
            $f.Gelezen = $true
            $global:LASTEXITCODE = $f.ViewExit
            if (-not $f.ViewExit) {$f.Deploy | ConvertTo-Json -Depth 4 -Compress}
        }
        default {throw "MOCK: onbekende gh-opdracht $($args[0])"}
    }
}
# De echte procedure geeft een waarschuwing die de agent direct aan de eigenaar moet doorgeven.
# Deze mock controleert de melding en het moment; er wordt geen echt bericht verstuurd.
function Write-Warning([string]$Message) {
    if ($Message -notlike 'Mogelijke productiestoring*' -or -not $f.BrowserBezocht -or $f.Probes[1] -ne 0) {
        throw 'MOCK: incidentmelding ontbreekt of komt te laat.'
    }
    $f.Meldingen++
}
function git {
    $global:LASTEXITCODE = 0
    switch ($args[0]) {
        'ls-remote' {
            if (($args -join ' ') -ne 'ls-remote --exit-code origin refs/heads/main') {throw 'MOCK: verkeerde remote-ref'}
            $index = [int]$f.BrowserBezocht
            $f.Probes[$index]++
            if ($index -eq 1) { $f.WaarnemingBijProbe = $browserUitkomst }
            $global:LASTEXITCODE = $f.ProbeExit[$index]
            if (-not $global:LASTEXITCODE) {"$($f.LiveMain[$index])`trefs/heads/main"}
        }
        'fetch' {
            if (($args -join ' ') -ne 'fetch origin main --tags') {throw 'MOCK: verkeerde fetch'}
            $global:LASTEXITCODE = $f.FetchExit
            $f.Opgehaald = -not $f.FetchExit
        }
        'rev-parse' {
            if (-not $f.Opgehaald -or ($args -join ' ') -ne 'rev-parse --verify origin/main^{commit}') {throw 'MOCK: onjuiste of niet-ververste main-ref'}
            $f.TagMain
        }
        'tag' {
            $f.TagPogingen++
            if (($args -join ' ') -ne "tag vX.Y.Z.R $sha -m Release vX.Y.Z.R") {throw 'MOCK: onjuiste tag, annotatie of commit'}
            $global:LASTEXITCODE = $f.TagExit
            $f.Getagd = -not $f.TagExit
        }
        'push' {
            $f.PushPogingen++
            if (-not $f.Getagd -or ($args -join ' ') -ne 'push origin vX.Y.Z.R') {throw 'MOCK: ongeoorloofde push'}
            $global:LASTEXITCODE = $f.PushExit
            $f.Gepusht = -not $f.PushExit
        }
        default {throw "MOCK: onbekende git-opdracht $($args[0])"}
    }
}

# Verwacht de eerste stop op de aangegeven grens. Een afgekeurde release mag de tag/push nooit proberen.
$gevallen = @(
    @('Postgres + afleidende runs','klaar',{}),
    @('SQL Server-groen','klaar',{$tier='SqlServer'}),
    @('Open PR','selectie',{$f.PR.state='OPEN'}),
    @('PR naar develop','selectie',{$f.PR.baseRefName='develop'}),
    @('Geen merge-SHA','selectie',{$f.PR.mergeCommit=$null}),
    @('Runlijst onbereikbaar','selectie',{$f.ListExit=1}),
    @('Geen match','run',{$f.Runs=@()}),
    @('Twee matches','run',{$f.Runs+=New-Run 6 $sha}),
    @('Run met andere SHA','run',{$f.Runs=@(New-Run 5 $andereSha);$f.NegeerFilters=$true}),
    @('Watch faalt','run',{$f.WatchExit=1}),
    @('Runbewijs onbereikbaar','run',{$f.ViewExit=1}),
    @('Jobbewijs voor andere SHA','run',{$f.Deploy.headSha=$andereSha}),
    @('Run loopt nog','run',{$f.Deploy.status='in_progress'}),
    @('Run gefaald','run',{$f.Deploy.conclusion='failure'}),
    @('Onbekende tier','jobs',{$tier='Onbekend'}),
    @('Gewone job ontbreekt','jobs',{$f.Deploy.jobs=@($f.Deploy.jobs | Where-Object name -ne 'deploy')}),
    @('Gewone job dubbel','jobs',{$f.Deploy.jobs+=@{name='build';conclusion='success'}}),
    @('Gewone job overgeslagen','jobs',{($f.Deploy.jobs | Where-Object name -eq 'test').conclusion='skipped'}),
    @('Postgres-migratie overgeslagen','jobs',{$f.Deploy.jobs+=@{name='db-migrate-postgres';conclusion='skipped'};$f.VervangTierjob='db-migrate-postgres'}),
    @('SQL Server-precheck overgeslagen','jobs',{$tier='SqlServer';$f.Deploy.jobs+=@{name='db-check';conclusion='skipped'};$f.VervangTierjob='db-check'}),
    @('SQL Server-migratie overgeslagen','jobs',{$tier='SqlServer';$f.Deploy.jobs+=@{name='db-migrate';conclusion='skipped'};$f.VervangTierjob='db-migrate'}),
    @('Actieve tierjob ontbreekt','jobs',{$f.VervangTierjob='db-migrate-postgres'}),
    @('Main verder vóór browser','voor browser',{$f.LiveMain[0]=$andereSha}),
    @('Remote-ref vóór browser onleesbaar','voor browser',{$f.ProbeExit[0]=1}),
    @('Main verder tijdens browser','na browser',{$f.LiveMain[1]=$andereSha}),
    @('Remote-ref na browser onleesbaar','na browser',{$f.ProbeExit[1]=1}),
    @('Browserfout met verdergaande main','na browser',{$f.BrowserUitkomst='mislukt';$f.LiveMain[1]=$andereSha}),
    @('Browserfout met stabiele main','browser',{$f.BrowserUitkomst='mislukt'}),
    @('Browserfout met onleesbare main','na browser',{$f.BrowserUitkomst='mislukt';$f.ProbeExit[1]=1}),
    @('Browserfout met ontbrekende main-SHA','na browser',{$f.BrowserUitkomst='mislukt';$f.LiveMain[1]=$null}),
    @('Browserbewijs ontbreekt met stabiele main','browser',{$f.BrowserUitkomst=$null}),
    @('Browserbewijs ontbreekt met verdergaande main','na browser',{$f.BrowserUitkomst=$null;$f.LiveMain[1]=$andereSha}),
    @('Browserbewijs ontbreekt met onleesbare main','na browser',{$f.BrowserUitkomst=$null;$f.ProbeExit[1]=1}),
    @('Main verder bij tag','tag',{$f.TagMain=$andereSha}),
    @('Fetch mislukt','tag',{$f.FetchExit=1}),
    @('Tag bestaat al, push verboden','tag',{$f.TagExit=1}),
    @('Push geweigerd','tag',{$f.PushExit=1})
)
foreach ($geval in $gevallen) {
    $gevalNaam, $verwachteStap, $wijzig = $geval
    $tier='Postgres'
    $f=@{PR=@{state='MERGED';baseRefName='main';mergeCommit=@{oid=$sha}};
        Runs=@((New-Run 1 $andereSha),(New-Run 2 $sha 'deploy.yml' 'main' 'workflow_dispatch'),
               (New-Run 3 $sha 'build.yml'),(New-Run 4 $sha 'deploy.yml' 'develop'),(New-Run 5 $sha));
        Deploy=@{headSha=$sha;status='completed';conclusion='success';jobs=@($gewoneJobs|ForEach-Object {@{name=$_;conclusion='success'}})};
        LiveMain=@($sha,$sha);Probes=@(0,0);ProbeExit=@(0,0);BrowserBezocht=$false;BrowserUitkomst='geslaagd';TagMain=$sha;
        WaarnemingBijProbe=$null;Meldingen=0;
        TagPogingen=0;PushPogingen=0;Getagd=$false;Gepusht=$false;ListExit=0;WatchExit=0;ViewExit=0;FetchExit=0;TagExit=0;PushExit=0}
    . $wijzig
    foreach ($job in @('db-check','db-migrate','db-migrate-postgres')) {
        if ($job -eq $f.VervangTierjob) {continue}
        $actief = ($tier -eq 'Postgres') -eq ($job -eq 'db-migrate-postgres')
        $f.Deploy.jobs += @{name=$job;conclusion=$(if ($actief) {'success'} else {'skipped'})}
    }
    $stap='selectie'; $reden=''
    try {
        . $deployBlokken[0] > $null
        $stap='run'; . $deployBlokken[1] > $null
        $stap='jobs'; . $deployBlokken[2] > $null
        $stap='voor browser'; . $deployBlokken[3] > $null
        if ($f.Probes[0] -ne 1) {throw 'MOCK: remote main niet direct vóór de browser gecontroleerd'}
        $f.BrowserBezocht=$true
        if ($null -ne $f.BrowserUitkomst) { $browserUitkomst=$f.BrowserUitkomst }  # simuleert alleen de waarneming
        $stap='melding'; . $deployBlokken[4] > $null
        $stap='na browser'; . $deployBlokken[5] > $null
        $stap='browser'; . $deployBlokken[6] > $null
        $stap='tag'; . $tagBlokken[0] > $null
        $stap='klaar'
    } catch {
        $reden=$_.Exception.Message
        if ($reden -like 'MOCK:*') {throw}
    }
    if ($f.BrowserBezocht) {
        $verwachteUitkomst = $f.BrowserUitkomst ?? 'ontbreekt'
        $verwachteMeldingen = [int]($verwachteUitkomst -eq 'mislukt')
        if ($f.Probes[1] -ne 1 -or $f.WaarnemingBijProbe -ne $verwachteUitkomst -or $f.Meldingen -ne $verwachteMeldingen) {
            throw "$gevalNaam – uitkomst, tweede probe of tijdige incidentmelding wijkt af."
        }
        if ($verwachteStap -eq 'na browser' -and $reden -notlike '*Herhaal R6 op de actuele main-SHA vóór een hotfixbesluit.*') {
            throw "$gevalNaam – hercontrole op de actuele SHA ontbreekt."
        }
        if ($verwachteStap -eq 'browser') {
            $route = if ($verwachteUitkomst -eq 'mislukt') {'*start direct de hotfixroute*'} else {'*Browserbewijs ontbreekt*'}
            if ($reden -notlike $route) { throw "$gevalNaam – verkeerde vervolgactie: $reden" }
        }
    }
    $tagPoging = [int]($verwachteStap -eq 'klaar' -or $f.TagExit -or $f.PushExit)
    $pushPoging = [int]($verwachteStap -eq 'klaar' -or $f.PushExit)
    if ($stap -ne $verwachteStap -or $f.TagPogingen -ne $tagPoging -or $f.PushPogingen -ne $pushPoging -or $f.Gepusht -ne ($verwachteStap -eq 'klaar')) {
        throw "$gevalNaam – verwacht $verwachteStap, kreeg $stap; tagpogingen $($f.TagPogingen), pushpogingen $($f.PushPogingen). $reden"
    }
    if (($f.WatchExit -or $f.ViewExit) -and -not $f.Gelezen) {throw "$gevalNaam – jobbewijs niet opgevraagd na watch."}
    Write-Output "OK  $gevalNaam"
}
Write-Output "$($gevallen.Count) fixtures geslaagd. Alle gh/git-operaties en de browser waren gesimuleerd."
