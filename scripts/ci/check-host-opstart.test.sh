#!/usr/bin/env bash
# check-host-opstart.test.sh (#2015)
#
# Bewijst dat check-host-opstart.sh rood kan worden, zonder echte host: de pure beoordelingen van
# het hostlog en het health-antwoord, en de weigering om met open externe integraties te draaien.
# Schrijft alleen in een tijdelijke map; raakt de werkboom niet aan.
#
# Draagbaarheid (#1155): bash 3.2 en bash 5.

set -uo pipefail

repo_root="$(git rev-parse --show-toplevel)"
SCRIPT="$repo_root/scripts/ci/check-host-opstart.sh"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT

mislukt=0
verwacht() {  # verwacht <exitcode> <omschrijving> <commando...>
  local verwacht_rc="$1" omschrijving="$2"
  shift 2
  "$@" >"$tmp/uit.txt" 2>&1
  local rc=$?
  if [ "$rc" -eq "$verwacht_rc" ]; then echo "  ok — $omschrijving"
  else echo "::error::TEST MISLUKT — $omschrijving (exit $rc, verwacht $verwacht_rc)"; mislukt=$((mislukt + 1)); fi
}

# Een goed log, in het formaat van `func start` (Core Tools 4.17): functies met en zonder HTTP-route.
goed_log() {
  {
    echo "Azure Functions Core Tools"
    echo "[2026-11-30T11:55:54.244Z] Worker process started and initialized."
    echo "Functions:"
    echo ""
    local i=1
    while [ "$i" -le 90 ]; do
      printf '\tFunctie%s: [GET] http://localhost:7491/api/beheer/voorbeeld%s\n\n' "$i" "$i"
      i=$((i + 1))
    done
    printf '\tCleanupTeambegeleiding: timerTrigger\n\n'
    printf '\tSyncJobProcessor: queueTrigger\n\n'
    echo "For detailed output, run func with --verbose flag."
    echo "[2026-11-30T11:55:59.232Z] Host lock lease acquired by instance ID '0000'."
  } > "$1"
}

goed_log "$tmp/goed.log"
verwacht 0 "goed hostlog is groen" bash "$SCRIPT" --evalueer-log "$tmp/goed.log"

# Elke verboden melding afzonderlijk moet rood maken.
for patroon in "Could not load file or assembly 'System.Memory.Data, Version=10.0.0.3'" \
               "System.TypeLoadException: kon type niet laden" \
               "System.MissingMethodException: Method not found" \
               "A host error has occurred during startup operation" \
               "Error indexing method 'Functions.Iets'" \
               "Function 'Functions.Iets' failed indexing and will be disabled."; do
  goed_log "$tmp/slecht.log"
  echo "[2026-11-30T11:56:00.000Z] $patroon" >> "$tmp/slecht.log"
  verwacht 1 "hostlog met '${patroon%% *} ${patroon#* }' is rood" bash "$SCRIPT" --evalueer-log "$tmp/slecht.log"
done

# Een host die niet opkomt: leeg log (0 functies).
: > "$tmp/leeg.log"
verwacht 1 "leeg hostlog (0 functies) is rood" bash "$SCRIPT" --evalueer-log "$tmp/leeg.log"
verwacht 1 "ontbrekend logbestand is rood" bash "$SCRIPT" --evalueer-log "$tmp/bestaat-niet.log"

# Te weinig functies.
grep -v -e 'Functie[4-9]' -e 'Functie[1-9][0-9]' "$tmp/goed.log" > "$tmp/weinig.log"
verwacht 1 "log met te weinig functies is rood" bash "$SCRIPT" --evalueer-log "$tmp/weinig.log"
verwacht 0 "dezelfde log slaagt met een lagere ondergrens" bash "$SCRIPT" --evalueer-log "$tmp/weinig.log" 3

# Zonder queueTrigger-functie (extensie niet geladen), zonder HTTP-functie.
grep -v 'queueTrigger' "$tmp/goed.log" > "$tmp/zonderqueue.log"
verwacht 1 "log zonder queueTrigger-functie is rood" bash "$SCRIPT" --evalueer-log "$tmp/zonderqueue.log"
grep -v '\[GET\]' "$tmp/goed.log" > "$tmp/zonderhttp.log"
verwacht 1 "log zonder HTTP-functie is rood" bash "$SCRIPT" --evalueer-log "$tmp/zonderhttp.log" 1

# Health-antwoord.
printf '%s' '{"status":"degraded","version":"3.20.0.0","database":"online"}' > "$tmp/health.json"
verwacht 0 "health 200 met juiste versie is groen" bash "$SCRIPT" --evalueer-health 200 "$tmp/health.json" 3.20.0.0
verwacht 1 "health met andere versie is rood" bash "$SCRIPT" --evalueer-health 200 "$tmp/health.json" 3.21.0.0
verwacht 1 "health HTTP 503 is rood" bash "$SCRIPT" --evalueer-health 503 "$tmp/health.json" 3.20.0.0
verwacht 1 "health HTTP 000 (geen antwoord) is rood" bash "$SCRIPT" --evalueer-health 000 "$tmp/leeg.log" 3.20.0.0

# Offline-weigering: exit 2 met de bedoelde melding, vóór er iets gestart wordt.
mkdir -p "$tmp/uitvoer" && echo '{}' > "$tmp/uitvoer/host.json"
export POSTGRES_CONNECTION_STRING="Host=localhost;Database=x" AzureWebJobsStorage="UseDevelopmentStorage=true"
weiger() {  # weiger <omschrijving> <patroon in melding> <VAR=waarde...>
  local omschrijving="$1" patroon="$2"
  shift 2
  env "$@" bash "$SCRIPT" "$tmp/uitvoer" 7499 >"$tmp/uit.txt" 2>&1
  local rc=$?
  if [ "$rc" -eq 2 ] && grep -qF -- "$patroon" "$tmp/uit.txt"; then echo "  ok — $omschrijving"
  else echo "::error::TEST MISLUKT — $omschrijving (exit $rc, melding zonder '$patroon')"; mislukt=$((mislukt + 1)); fi
}
weiger "AllowExternalIntegrations=true wordt geweigerd" "AllowExternalIntegrations staat aan" AllowExternalIntegrations=true
weiger "AllowExternalIntegrations=TRUE (hoofdletters) wordt geweigerd" "AllowExternalIntegrations staat aan" AllowExternalIntegrations=TRUE
weiger "WEBSITE_SITE_NAME (Azure-hosting) wordt geweigerd" "WEBSITE_SITE_NAME is gezet" WEBSITE_SITE_NAME=iets
weiger "een niet-lokale database wordt geweigerd" "niet naar localhost" POSTGRES_CONNECTION_STRING="Host=db.voorbeeld.test;Database=x"
weiger "niet-lokale storage wordt geweigerd" "niet naar Azurite" AzureWebJobsStorage="BlobEndpoint=https://opslag.voorbeeld.test/blob"

if [ "$mislukt" -gt 0 ]; then
  echo "::error::$mislukt test(s) van check-host-opstart.sh mislukt."
  exit 1
fi
echo "check-host-opstart.sh: alle zelftests geslaagd."
