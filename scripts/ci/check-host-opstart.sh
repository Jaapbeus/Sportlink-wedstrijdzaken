#!/usr/bin/env bash
# check-host-opstart.sh (#2015)
#
# Start de GEBOUWDE Postgres-Function App echt (`func start --no-build`) en faalt als hij niet opkomt.
#
# WAAROM DIT SCRIPT BESTAAT
# -------------------------
# Dependabot-PR #2008 verhoogde Microsoft.Azure.Functions.Worker.Extensions.Storage.Queues naar 5.5.6.
# Elke CI-job was groen, maar een host ouder dan 4.1055 stierf bij het opstarten op
# `Could not load file or assembly 'System.Memory.Data, Version=10.0.0.3'` en indexeerde 0 functies.
# Geen enkele job startte de host, dus CI kon dit niet zien. Dit script is die job.
#
# GEBRUIK
#   scripts/ci/check-host-opstart.sh <build-uitvoermap> <poort>
#       POSTGRES_CONNECTION_STRING  gemigreerde, lokale Postgres (verplicht; alleen localhost)
#       AzureWebJobsStorage         Azurite (verplicht; alleen UseDevelopmentStorage of localhost/127.0.0.1)
#       HOST_OPSTART_TIMEOUT        seconden wachten op /api/health (standaard 150, geen retry)
#       HOST_OPSTART_MIN_FUNCTIES   ondergrens voor het aantal geindexeerde functies (standaard 80)
#       HOST_OPSTART_LOG            pad van het hostlog (standaard: tijdelijk bestand, bij falen bewaard)
#       HOST_OPSTART_VERWACHTE_VERSIE  alleen voor de zelftest/negatieve proef; standaard <Version> uit de csproj
#   scripts/ci/check-host-opstart.sh --evalueer-log <logbestand> [min-functies]
#   scripts/ci/check-host-opstart.sh --evalueer-health <http-code> <json-bestand> <verwachte-versie>
#       De twee pure beoordelingen (zonder host); getest in check-host-opstart.test.sh.
#
# WAT HET TOETST (alles moet slagen)
#   1. /api/health geeft HTTP 200;
#   2. `version` in de health-JSON is gelijk aan <Version> van FunctionApp.Postgres.csproj;
#   3. het hostlog toont minstens HOST_OPSTART_MIN_FUNCTIES functies, waaronder een queueTrigger-functie
#      en een HTTP-functie;
#   4. het hostlog bevat geen `Could not load file or assembly`, `TypeLoadException`,
#      `MissingMethodException`, `A host error has occurred`, `Error indexing method` of `failed indexing`.
#
# OFFLINE (verplicht, #857/#1700)
#   EgressGuard.ExternalIntegrationsAllowed() leest LokaleOntwikkelomgeving.ExterneIntegratiesToegestaan():
#   waar als AllowExternalIntegrations=true, of als WEBSITE_SITE_NAME gezet is (Azure) zonder
#   LOCAL_AUTH_BYPASS=true. Het script zet daarom AllowExternalIntegrations=false en LOCAL_AUTH_BYPASS=false
#   en zet WEBSITE_SITE_NAME nooit, en weigert te draaien (exit 2) als een van beide toegestane-uitkomsten
#   in de omgeving van de aanroeper al zichtbaar is. De host start met `env -i`: alleen een expliciete
#   minimale omgeving, geen Sportlink-/Graph-/AI-instellingen. Er wordt nooit een omgevingsvariabele of
#   connectionstring geprint; het logfragment bij falen wordt van wachtwoord- en sleutelwaarden ontdaan.
#
# Exit: 0 geslaagd, 1 controle gefaald, 2 aanroep of voorwaarde onjuist (geweigerd).
# Draagbaarheid (#1155): bash 3.2 en bash 5; geen declare -A, mapfile, ${x,,} of grep -P.

set -euo pipefail

VERBODEN_PATRONEN="Could not load file or assembly
TypeLoadException
MissingMethodException
A host error has occurred
Error indexing method
failed indexing"

# Regels uit `func start` die een functie aankondigen: "<Naam>: [GET] http://..." of "<Naam>: timerTrigger".
FUNCTIE_REGEL='^[[:space:]]+[A-Za-z0-9_]+: (\[[A-Za-z, ]+\] http|[A-Za-z]+Trigger)'

kleinletters() { printf '%s' "$1" | tr '[:upper:]' '[:lower:]' | tr -d '[:space:]'; }

# Pure beoordeling van het hostlog. Print per gevonden probleem een regel; exit 0 = schoon.
evalueer_log() {
  local log="$1" min="${2:-80}" fout=0 patroon aantal n_queue n_http
  [ -f "$log" ] || { echo "Hostlog ontbreekt: $log"; return 1; }
  while IFS= read -r patroon; do
    [ -z "$patroon" ] && continue
    if grep -qF -- "$patroon" "$log"; then
      echo "Hostlog bevat '$patroon'."
      fout=1
    fi
  done <<EOF
$VERBODEN_PATRONEN
EOF
  aantal="$(grep -cE "$FUNCTIE_REGEL" "$log" || true)"
  n_queue="$(grep -cE '^[[:space:]]+[A-Za-z0-9_]+: queueTrigger' "$log" || true)"
  n_http="$(grep -cE '^[[:space:]]+[A-Za-z0-9_]+: \[[A-Za-z, ]+\] http' "$log" || true)"
  echo "Functies in hostlog: $aantal (ondergrens $min), waarvan queueTrigger: $n_queue, HTTP: $n_http."
  if [ "$aantal" -lt "$min" ]; then
    echo "Minder dan $min functies geindexeerd."
    fout=1
  fi
  if [ "$n_queue" -lt 1 ]; then
    echo "Geen queueTrigger-functie in het hostlog (de Storage Queues-extensie is niet geladen?)."
    fout=1
  fi
  if [ "$n_http" -lt 1 ]; then
    echo "Geen HTTP-functie in het hostlog."
    fout=1
  fi
  return "$fout"
}

# Pure beoordeling van het health-antwoord. Argumenten: HTTP-code, JSON-bestand, verwachte versie.
evalueer_health() {
  local code="$1" json="$2" verwacht="$3" gevonden fout=0
  if [ "$code" != "200" ]; then
    echo "/api/health gaf HTTP $code, verwacht 200."
    fout=1
  fi
  gevonden=""
  [ -f "$json" ] && gevonden="$(sed -n 's/.*"version" *: *"\([^"]*\)".*/\1/p' "$json" | head -1)"
  if [ "$gevonden" != "$verwacht" ]; then
    echo "Versie in /api/health is '$gevonden', verwacht '$verwacht' (csproj)."
    fout=1
  fi
  return "$fout"
}

# Het logfragment bij falen, zonder geheimen.
toon_staart() {
  echo "---- laatste 60 regels van het hostlog (wachtwoord- en sleutelwaarden verwijderd) ----"
  tail -n 60 "$1" | sed -e 's/\([Pp]assword\)=[^;" ]*/\1=***/g' -e 's/\(AccountKey\)=[^;" ]*/\1=***/g'
  echo "---- einde hostlog ----"
}

case "${1:-}" in
  --evalueer-log)
    [ $# -ge 2 ] || { echo "Gebruik: $0 --evalueer-log <logbestand> [min-functies]" >&2; exit 2; }
    evalueer_log "$2" "${3:-80}" && exit 0 || exit 1
    ;;
  --evalueer-health)
    [ $# -eq 4 ] || { echo "Gebruik: $0 --evalueer-health <http-code> <json-bestand> <verwachte-versie>" >&2; exit 2; }
    evalueer_health "$2" "$3" "$4" && exit 0 || exit 1
    ;;
esac

if [ $# -ne 2 ]; then
  echo "Gebruik: $0 <build-uitvoermap> <poort>" >&2
  exit 2
fi
uitvoer="$1"
poort="$2"
repo_root="$(cd "$(dirname "$0")/../.." && pwd)"

case "$poort" in ''|*[!0-9]*) echo "::error::Poort '$poort' is geen getal." >&2; exit 2 ;; esac
[ -f "$uitvoer/host.json" ] || { echo "::error::$uitvoer bevat geen host.json: geef de build-uitvoermap van FunctionApp.Postgres op." >&2; exit 2; }

# ── Offline-weigering: de aanroeper mag externe integraties niet openzetten. ─────────────────────
if [ "$(kleinletters "${AllowExternalIntegrations:-}")" = "true" ]; then
  echo "::error::AllowExternalIntegrations staat aan in de omgeving. Deze controle moet offline draaien (#857): geweigerd." >&2
  exit 2
fi
if [ -n "${WEBSITE_SITE_NAME:-}" ]; then
  echo "::error::WEBSITE_SITE_NAME is gezet (Azure-hosting). Deze controle moet offline draaien (#1700): geweigerd." >&2
  exit 2
fi

# ── Voorwaarden aan de invoer; geen waarden printen. ─────────────────────────────────────────────
[ -n "${POSTGRES_CONNECTION_STRING:-}" ] || { echo "::error::POSTGRES_CONNECTION_STRING ontbreekt." >&2; exit 2; }
[ -n "${AzureWebJobsStorage:-}" ] || { echo "::error::AzureWebJobsStorage ontbreekt." >&2; exit 2; }
if ! printf '%s' "$POSTGRES_CONNECTION_STRING" | grep -qiE 'Host=(localhost|127\.0\.0\.1|\[?::1\]?)(;|$)'; then
  echo "::error::POSTGRES_CONNECTION_STRING wijst niet naar localhost: geweigerd (alleen een wegwerpdatabase)." >&2
  exit 2
fi
if ! printf '%s' "$AzureWebJobsStorage" | grep -qiE 'UseDevelopmentStorage=true|127\.0\.0\.1|localhost'; then
  echo "::error::AzureWebJobsStorage wijst niet naar Azurite op localhost: geweigerd." >&2
  exit 2
fi

command -v func >/dev/null 2>&1 || { echo "::error::Azure Functions Core Tools (func) ontbreekt op PATH." >&2; exit 2; }
command -v curl >/dev/null 2>&1 || { echo "::error::curl ontbreekt." >&2; exit 2; }

verwacht_versie="${HOST_OPSTART_VERWACHTE_VERSIE:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$repo_root/FunctionApp.Postgres/FunctionApp.Postgres.csproj" | head -1)}"
[ -n "$verwacht_versie" ] || { echo "::error::Geen <Version> gevonden in FunctionApp.Postgres.csproj." >&2; exit 2; }
timeout_sec="${HOST_OPSTART_TIMEOUT:-150}"
min_functies="${HOST_OPSTART_MIN_FUNCTIES:-80}"

# Een host van een andere sessie op dezelfde poort zou onze controle vervalsen.
if curl -s -o /dev/null -m 2 "http://127.0.0.1:$poort/" 2>/dev/null; then
  echo "::error::Poort $poort is al in gebruik door een ander proces: kies een vrije poort." >&2
  exit 2
fi

log="${HOST_OPSTART_LOG:-$(mktemp "${TMPDIR:-/tmp}/host-opstart.XXXXXX")}"
health_json="$(mktemp "${TMPDIR:-/tmp}/host-health.XXXXXX")"
host_pid=""

stop_host() {
  if [ -n "$host_pid" ] && kill -0 "$host_pid" 2>/dev/null; then
    # Eigen procesgroep (set -m): ook het workerproces dat func start.
    kill -TERM -- "-$host_pid" 2>/dev/null || kill -TERM "$host_pid" 2>/dev/null || true
    for _ in 1 2 3 4 5 6 7 8 9 10; do
      kill -0 "$host_pid" 2>/dev/null || break
      sleep 1
    done
    kill -KILL -- "-$host_pid" 2>/dev/null || true
    wait "$host_pid" 2>/dev/null || true
  fi
  host_pid=""
  rm -f "$health_json"
}
trap stop_host EXIT

# De minimale, expliciete omgeving van de host. Geen Sportlink-, Graph- of AI-instellingen.
# Timer-schema's staan op 1 januari: de twee %...%-timers moeten een waarde hebben om te indexeren,
# maar mogen tijdens deze controle nooit afgaan.
omgeving=("PATH=$PATH" "HOME=${HOME:-/tmp}" "LANG=${LANG:-C}"
  "FUNCTIONS_WORKER_RUNTIME=dotnet-isolated"
  "POSTGRES_CONNECTION_STRING=$POSTGRES_CONNECTION_STRING"
  "AzureWebJobsStorage=$AzureWebJobsStorage"
  "AllowExternalIntegrations=false" "LOCAL_AUTH_BYPASS=false"
  "FETCH_SCHEDULE=0 0 4 1 1 *" "EMAIL_POLL_SCHEDULE=0 0 4 1 1 *" "EmailProcessorEnabled=false"
  "DOTNET_NOLOGO=1" "DOTNET_CLI_TELEMETRY_OPTOUT=1" "FUNCTIONS_CORE_TOOLS_TELEMETRY_OPTOUT=1")
[ -n "${TMPDIR:-}" ] && omgeving+=("TMPDIR=$TMPDIR")
[ -n "${DOTNET_ROOT:-}" ] && omgeving+=("DOTNET_ROOT=$DOTNET_ROOT")

echo "Host starten op poort $poort vanuit $uitvoer (verwachte versie $verwacht_versie, timeout ${timeout_sec}s)."
: > "$log"
set -m
(cd "$uitvoer" && exec env -i "${omgeving[@]}" func start --port "$poort" --no-build) >"$log" 2>&1 &
host_pid=$!
set +m

# Wachten op /api/health, begrensd; geen blinde retry van de hoststart zelf.
code="000"
waited=0
while [ "$waited" -lt "$timeout_sec" ]; do
  if ! kill -0 "$host_pid" 2>/dev/null; then
    echo "Het hostproces is gestopt voordat /api/health antwoordde."
    break
  fi
  code="$(curl -s -m 5 -o "$health_json" -w '%{http_code}' "http://127.0.0.1:$poort/api/health" 2>/dev/null || true)"
  [ "$code" = "200" ] && break
  sleep 2
  waited=$((waited + 2))
done
[ "$code" = "200" ] || echo "Geen HTTP 200 van /api/health binnen ${timeout_sec}s (laatste code: $code)."

# Het functieoverzicht en eventuele indexeringsfouten staan op dit moment in het log; even laten uitschrijven.
sleep 3

fout=0
evalueer_health "$code" "$health_json" "$verwacht_versie" || fout=1
evalueer_log "$log" "$min_functies" || fout=1

if [ "$fout" -ne 0 ]; then
  toon_staart "$log"
  echo "::error::Opstartcontrole van de Functions-host gefaald (#2015). Volledig hostlog: $log"
  exit 1
fi

# Bij succes het (tijdelijke) log opruimen; een door de aanroeper opgegeven logbestand blijft staan.
[ -n "${HOST_OPSTART_LOG:-}" ] || rm -f "$log"
echo "Opstartcontrole geslaagd: host kwam op, /api/health 200, versie $verwacht_versie, functies geindexeerd, geen laadfouten."
