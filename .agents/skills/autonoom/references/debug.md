# Fase 5. Debug in de gereserveerde omgeving

### 5a. Check lopende services

```powershell
# Poortdetectie uitsluitend via DevServices.psm1 — Get-NetTCPConnection zit in de module
# NetTCPIP en bestaat alleen op Windows (#800, #1286).
Import-Module ./scripts/dev/DevServices.psm1 -Force
$p   = Get-DebugPorts
$fa  = Test-PortListening -Port $p.FunctionApp
$bl  = Test-PortListening -Port $p.BlazorAdmin
$az  = Test-PortListening -Port $p.Azurite
```

### 5b. Start wat ontbreekt

Als alle drie al draaien → health-check en klaar:
```powershell
Invoke-RestMethod http://localhost:7094/api/health
```

Als iets mist én deze sessie de exclusieve runtime-eigenaar is → start opnieuw.
Bij andere/onbekende eigenaar: rapporteer de ontbrekende check en laat services intact:
```powershell
# Nooit Stop-Process -Name: dat sloopt élk dotnet/node-proces op de machine, en 'dotnet watch'
# herstart zijn kindproces meteen — poort 5242 is dan direct weer bezet (AGENTS.md).
./scripts/dev/Start-Debug.ps1 -Clean   # stopt, cleant de stale fingerprints en start opnieuw

# Start-Debug pollt zelf tot de services gereed zijn; een vaste Start-Sleep is niet nodig.
Invoke-RestMethod http://localhost:7094/api/health
(Invoke-WebRequest http://localhost:5242/).StatusCode
```

Na elke FunctionApp C#-wijziging in Fase 2 → FunctionApp opnieuw starten (geen hot reload).
Als Start-Debug al draait, gebruikt BlazorAdmin hot reload via `dotnet watch`. Volg voor de buildvolgorde `docs/VERIFICATIE-SCRIPTS.md`, *Verificatielus vóór overdracht*.
