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
#     Bestemmingen: het script BOUWT de verbindingsreeksen zelf, met 127.0.0.1 (lib/host-opstart-verbindingen.sh).
#       HOST_OPSTART_PG_POORT, _PG_DATABASE, _PG_GEBRUIKER, _PG_WACHTWOORD   gemigreerde wegwerp-Postgres
#       HOST_OPSTART_AZURITE_BLOB_POORT, _QUEUE_POORT, _TABLE_POORT, _SLEUTEL  eigen Azurite (of geen poorten:
#           de standaardpoorten met UseDevelopmentStorage=true, alleen onder GitHub Actions of met
#           HOST_OPSTART_STANDAARD_AZURITE_IS_EIGEN=true; Postgres 5432 idem met _STANDAARD_POSTGRES_IS_EIGEN)
#       POSTGRES_CONNECTION_STRING en AzureWebJobsStorage van de aanroeper worden geweigerd.
#     HOST_OPSTART_TIMEOUT        harde deadline in seconden voor de wachtfase op /api/health (standaard 150)
#     HOST_OPSTART_NAWACHT        seconden tussen de eerste 200 en het eindoordeel (standaard 8)
#     HOST_OPSTART_MIN_FUNCTIES   ondergrens voor het aantal aangekondigde functies (standaard 80)
#     HOST_OPSTART_LOG            pad van het hostlog (standaard: in de werkmap; bij falen naar TMPDIR gekopieerd)
#     HOST_OPSTART_VERWACHTE_VERSIE  alleen voor de zelftest/negatieve proef; standaard <Version> uit de csproj
#   scripts/ci/check-host-opstart.sh --valideer-verbindingen   alleen de controle van de onderdelen
#   scripts/ci/check-host-opstart.sh --toon-canoniek           de canonieke vorm, met plaatshouders
#   scripts/ci/check-host-opstart.sh --evalueer-log <logbestand> [min-functies]
#   scripts/ci/check-host-opstart.sh --evalueer-health <http-code> <json-bestand> <verwachte-versie>
#       Pure beoordelingen zonder host; getest in check-host-opstart.test.sh.
#
# WAT HET TOETST (alles moet slagen)
#   1. /api/health geeft HTTP 200 binnen de deadline, met `version` gelijk aan <Version> van de csproj;
#      het verzoek moet volledig slagen (curl-exit 0) en het hele antwoord moet geldig JSON zijn;
#   2. na HOST_OPSTART_NAWACHT leeft het hostproces nog en geeft /api/health opnieuw 200 met die versie;
#   3. het hostlog kondigt minstens HOST_OPSTART_MIN_FUNCTIES functies aan, waaronder een
#      queueTrigger- en een HTTP-functie, en meldt de twee uitgeschakelde timers als disabled;
#   4. het hostlog bevat geen laadfout, indexeringsfout, functie in foutstatus of listener die niet
#      startte (VERBODEN_PATRONEN), en geen uitvoering van een uitgeschakelde timer.
#   Grenzen van deze rooktest: een functie die stil uit het overzicht verdwijnt (boven de ondergrens) of
#   een listener die pas na de nawacht faalt, valt erbuiten. Duur: voorbereiding (kopie) + wachtfase
#   (<= HOST_OPSTART_TIMEOUT) + nawacht + tweede health-verzoek (<= 5 s) + opruimen (<= 10 s).
#
# OFFLINE (verplicht, #857/#1700)
#   EgressGuard.ExternalIntegrationsAllowed() leest LokaleOntwikkelomgeving.ExterneIntegratiesToegestaan():
#   waar als AllowExternalIntegrations=true, of als WEBSITE_SITE_NAME gezet is (Azure) zonder
#   LOCAL_AUTH_BYPASS=true. De host start met `env -i` en een expliciete minimale omgeving
#   (AllowExternalIntegrations=false, LOCAL_AUTH_BYPASS=false, nooit WEBSITE_SITE_NAME, geen Sportlink-,
#   Graph- of AI-instellingen, een eigen lege HOME) vanuit een KOPIE van de uitvoermap waarin lokale
#   configuratie (LOKALE_CONFIGURATIE) tijdens het kopiëren wordt overgeslagen: Core Tools leest
#   local.settings.json uit zijn werkmap en de .NET-worker (FunctionsApplication.CreateBuilder,
#   HostApplicationBuilder-standaard) laadt appsettings.json en appsettings.<omgeving>.json uit zijn
#   werkmap. In de kopie vindt Core Tools ook geen csproj in de bovenliggende mappen, dus geen user secrets.
#   Health-verzoeken en de poortproef gaan direct naar 127.0.0.1: zonder curl-configuratie (-q), zonder
#   proxy. Er wordt nooit een omgevingsvariabele of connectionstring geprint.
#
# Exit: 0 geslaagd, 1 controle gefaald, 2 aanroep of voorwaarde onjuist (geweigerd, host niet gestart).
# Draagbaarheid (#1155): bash 3.2 en bash 5; geen declare -A, mapfile, ${x,,} of grep -P.

set -euo pipefail

script_dir="$(cd "$(dirname "$0")" && pwd)"
# shellcheck source=scripts/ci/lib/host-opstart-verbindingen.sh
. "$script_dir/lib/host-opstart-verbindingen.sh"

# Bronnen van de teksten: Core Tools/host 4.17.0 (laadfouten, #2008), Test-PostgresTier.ps1
# (`Error indexing method|function is in error`), azure-functions-host ScriptHostLoggerExtension
# ("The '{functionName}' function is in error: …"), azure-webjobs-sdk FunctionListenerException
# ("The listener for function '{name}' was unable to start.") en FunctionListener
# ("Retrying to start listener for function '{name}'", alleen bij gedeeltelijke hoststart).
VERBODEN_PATRONEN="Could not load file or assembly
TypeLoadException
MissingMethodException
A host error has occurred
Error indexing method
failed indexing
function is in error
was unable to start.
Retrying to start listener for function"

# Timers die tijdens de controle nooit mogen draaien (#2015, P3): de sync (FETCH_SCHEDULE) en de
# e-mailverwerking (EMAIL_POLL_SCHEDULE; de Postgres-functie leest zijn aan/uit-stand uit de database).
# Uitgeschakeld via de app setting AzureWebJobs_<naam>_Disabled (azure-webjobs-sdk HostListenerFactory
# leest zowel de vorm met punten als, voor Linux, met underscores). Hun schema staat op elke 5 seconden:
# zou het uitschakelen niet werken, dan vuurt de timer binnen HOST_OPSTART_NAWACHT en wordt de controle rood.
UITGESCHAKELDE_TIMERS="PostgresFetchAndStoreApiData ProcessIncomingEmails"
TIMER_SCHEMA_CONTROLE="*/5 * * * * *"

# Regels uit `func start` die een functie aankondigen: "<Naam>: [GET] http://..." of "<Naam>: timerTrigger".
FUNCTIE_REGEL='^[[:space:]]+[A-Za-z0-9_]+: (\[[A-Za-z, ]+\] http|[A-Za-z]+Trigger)'

kleinletters() { printf '%s' "$1" | tr '[:upper:]' '[:lower:]' | tr -d '[:space:]'; }

# Pure beoordeling van het hostlog. Print per gevonden probleem een regel; exit 0 = schoon.
evalueer_log() {
  local log="$1" min="${2:-80}" fout=0 patroon aantal n_queue n_http timer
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
  for timer in $UITGESCHAKELDE_TIMERS; do
    if ! grep -qF -- "Function $timer is disabled." "$log"; then
      echo "Hostlog meldt '$timer' niet als disabled: de timer is niet uitgeschakeld."
      fout=1
    fi
    if grep -qE -- "Executing '(Functions\.)?$timer'" "$log"; then
      echo "Uitgeschakelde timer '$timer' is toch uitgevoerd."
      fout=1
    fi
  done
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
  # Het VOLLEDIGE antwoord moet geldig JSON zijn (een object met een tekstveld "version"): een
  # afgebroken of onvolledig antwoord mag niet als geldig tellen omdat er toevallig een versie in staat.
  gevonden=""
  if [ ! -f "$json" ]; then
    echo "/api/health gaf geen (volledig) antwoord."
    fout=1
  elif ! gevonden="$(python3 -I -c '
import json, sys
with open(sys.argv[1], encoding="utf-8") as f:
    d = json.load(f)
v = d.get("version") if isinstance(d, dict) else None
if not isinstance(v, str):
    sys.exit(3)
print(v)' "$json" 2>/dev/null)"; then
    echo "/api/health gaf geen volledig, geldig JSON-antwoord met een versie."
    gevonden=""
    fout=1
  fi
  if [ "$gevonden" != "$verwacht" ]; then
    echo "Versie in /api/health is '$gevonden', verwacht '$verwacht' (csproj)."
    fout=1
  fi
  return "$fout"
}

# De offline-weigeringen en de bestemmingen; exit-code 2 bij weigering, niets gestart.
valideer_invoer() {
  if [ "$(kleinletters "${AllowExternalIntegrations:-}")" = "true" ]; then
    echo "::error::AllowExternalIntegrations staat aan in de omgeving. Deze controle moet offline draaien (#857): geweigerd." >&2
    return 2
  fi
  if [ -n "${WEBSITE_SITE_NAME:-}" ]; then
    echo "::error::WEBSITE_SITE_NAME is gezet (Azure-hosting). Deze controle moet offline draaien (#1700): geweigerd." >&2
    return 2
  fi
  lees_bestemmingen || return 2
}

# Een health- of poortverzoek dat alleen 127.0.0.1 kan bereiken: -q (eerste argument) negeert .curlrc,
# --noproxy '*' en het weglaten van de proxyvariabelen sluiten elke proxy uit, geen redirects.
curl_lokaal() {
  env -u http_proxy -u HTTP_PROXY -u https_proxy -u HTTPS_PROXY -u all_proxy -u ALL_PROXY \
    curl -q --noproxy '*' --max-redirs 0 --proto =http -s "$@"
}

# Lokale configuratie die nooit in de kopie mag belanden (tar --exclude, op elke diepte).
LOKALE_CONFIGURATIE="local.settings.json appsettings*.json secrets.json .env* *.user"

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
  --valideer-verbindingen)
    valideer_invoer && { echo "Bestemmingen geaccepteerd (storage: $STORAGE_VORM)."; exit 0; } || exit 2
    ;;
  --toon-canoniek)
    toon_canoniek
    exit 0
    ;;
esac

if [ $# -ne 2 ]; then
  echo "Gebruik: $0 <build-uitvoermap> <poort>" >&2
  exit 2
fi
uitvoer="$1"
poort="$2"
repo_root="$(cd "$script_dir/../.." && pwd)"

poort="$(hv_norm_poort "$poort")" || { echo "::error::De opgegeven hostpoort is geen geldig poortnummer." >&2; exit 2; }
[ -f "$uitvoer/host.json" ] || { echo "::error::$uitvoer bevat geen host.json: geef de build-uitvoermap van FunctionApp.Postgres op." >&2; exit 2; }
valideer_invoer || exit 2

command -v func >/dev/null 2>&1 || { echo "::error::Azure Functions Core Tools (func) ontbreekt op PATH." >&2; exit 2; }
command -v curl >/dev/null 2>&1 || { echo "::error::curl ontbreekt." >&2; exit 2; }
command -v python3 >/dev/null 2>&1 || { echo "::error::python3 ontbreekt (nodig om het health-antwoord als JSON te beoordelen)." >&2; exit 2; }

# Een getrackt appsettings-bestand zou een bewust productieonderdeel zijn dat de kopie weglaat:
# dan moet deze controle eerst worden aangepast in plaats van stil zonder te draaien.
if git -C "$repo_root" rev-parse --git-dir >/dev/null 2>&1 \
   && [ -n "$(git -C "$repo_root" ls-files -- 'FunctionApp.Postgres/appsettings*.json')" ]; then
  echo "::error::FunctionApp.Postgres bevat een getrackt appsettings*.json; de kopie sluit dat uit. Pas LOKALE_CONFIGURATIE aan: geweigerd." >&2
  exit 2
fi

verwacht_versie="${HOST_OPSTART_VERWACHTE_VERSIE:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$repo_root/FunctionApp.Postgres/FunctionApp.Postgres.csproj" | head -1)}"
[ -n "$verwacht_versie" ] || { echo "::error::Geen <Version> gevonden in FunctionApp.Postgres.csproj." >&2; exit 2; }
timeout_sec="${HOST_OPSTART_TIMEOUT:-150}"
nawacht="${HOST_OPSTART_NAWACHT:-8}"
min_functies="${HOST_OPSTART_MIN_FUNCTIES:-80}"
for getal in "$timeout_sec" "$nawacht" "$min_functies"; do
  case "$getal" in ''|*[!0-9]*) echo "::error::HOST_OPSTART_TIMEOUT/NAWACHT/MIN_FUNCTIES moeten gehele getallen zijn." >&2; exit 2 ;; esac
done

# Een host van een andere sessie op dezelfde poort zou onze controle vervalsen.
if curl_lokaal -o /dev/null -m 2 "http://127.0.0.1:$poort/" 2>/dev/null; then
  echo "::error::Poort $poort is al in gebruik door een ander proces: kies een vrije poort." >&2
  exit 2
fi

werkmap="$(mktemp -d "${TMPDIR:-/tmp}/host-opstart.XXXXXX")"
log="${HOST_OPSTART_LOG:-$werkmap/host.log}"
health_json="$werkmap/health.json"
host_pid=""

# Stopt de hele procesgroep (set -m hieronder), ook als de groepsleider zelf al weg is: een
# achtergebleven workerproces hoort er dan nog in.
stop_host() {
  local i=0
  if [ -n "$host_pid" ]; then
    kill -TERM -- "-$host_pid" 2>/dev/null || true
    while [ "$i" -lt 10 ] && kill -0 -- "-$host_pid" 2>/dev/null; do
      sleep 1
      i=$((i + 1))
    done
    kill -KILL -- "-$host_pid" 2>/dev/null || true
    wait "$host_pid" 2>/dev/null || true
  fi
  host_pid=""
  if [ "${bewaar_log:-0}" = "1" ] && [ -z "${HOST_OPSTART_LOG:-}" ]; then
    local bewaard
    bewaard="$(mktemp "${TMPDIR:-/tmp}/host-opstart-log.XXXXXX")"
    cp "$log" "$bewaard" 2>/dev/null || true
    echo "Volledig hostlog bewaard: $bewaard"
  fi
  rm -rf "$werkmap"
}
trap stop_host EXIT

# Schone kopie van de uitvoermap; lokale configuratie wordt tijdens het kopiëren overgeslagen, zodat
# ze op geen enkel moment in de app-map staat. Daarna een harde controle (GNU- en BSD-tar).
app="$werkmap/app"
mkdir -p "$app" "$werkmap/home"
uitsluiten=()
set -f
for patroon in $LOKALE_CONFIGURATIE; do uitsluiten+=("--exclude=$patroon"); done
set +f
(cd "$uitvoer" && tar -cf - "${uitsluiten[@]}" .) | (cd "$app" && tar -xf -)
gevonden="$(cd "$app" && find . \( -name local.settings.json -o -name 'appsettings*.json' -o -name secrets.json \
  -o -name '.env*' -o -name '*.user' \) -print | head -5)"
[ -z "$gevonden" ] || { echo "::error::Lokale configuratie in de kopie aangetroffen ($gevonden): geweigerd." >&2; exit 2; }

# De minimale, expliciete omgeving van de host. Geen Sportlink-, Graph- of AI-instellingen.
# AZURE_FUNCTIONS_ENVIRONMENT/DOTNET_ENVIRONMENT vast op Development: gelijk aan de standaard van
# `func start` (zo liep de eerste groene run), onafhankelijk van de aanroeper.
omgeving=("PATH=$PATH" "HOME=$werkmap/home" "LANG=${LANG:-C}"
  "FUNCTIONS_WORKER_RUNTIME=dotnet-isolated"
  "AZURE_FUNCTIONS_ENVIRONMENT=Development" "DOTNET_ENVIRONMENT=Development"
  "POSTGRES_CONNECTION_STRING=$PG_REEKS"
  "AzureWebJobsStorage=$STORAGE_REEKS"
  "AllowExternalIntegrations=false" "LOCAL_AUTH_BYPASS=false"
  "FETCH_SCHEDULE=$TIMER_SCHEMA_CONTROLE" "EMAIL_POLL_SCHEDULE=$TIMER_SCHEMA_CONTROLE"
  "DOTNET_NOLOGO=1" "DOTNET_CLI_TELEMETRY_OPTOUT=1" "FUNCTIONS_CORE_TOOLS_TELEMETRY_OPTOUT=1")
for timer in $UITGESCHAKELDE_TIMERS; do
  omgeving+=("AzureWebJobs_${timer}_Disabled=true")
done
[ -n "${TMPDIR:-}" ] && omgeving+=("TMPDIR=$TMPDIR")
[ -n "${DOTNET_ROOT:-}" ] && omgeving+=("DOTNET_ROOT=$DOTNET_ROOT")

echo "Host starten op poort $poort vanuit een schone kopie van $uitvoer (storage: $STORAGE_VORM, verwachte versie $verwacht_versie, deadline ${timeout_sec}s)."
: > "$log"
set -m
(cd "$app" && exec env -i "${omgeving[@]}" func start --port "$poort" --no-build) >"$log" 2>&1 &
host_pid=$!
set +m

# Eén health-verzoek, begrensd tot $1 seconden; zet $code.
vraag_health() {
  local curl_rc=0
  rm -f "$health_json"
  code="$(curl_lokaal -m "$1" -o "$health_json" -w '%{http_code}' "http://127.0.0.1:$poort/api/health" 2>/dev/null)" || curl_rc=$?
  # Een mislukte of afgebroken overdracht is geen antwoord, ook niet als de headers al 200 meldden:
  # curl geeft dan de statuscode WEL terug maar eindigt met een fout (bijv. 18, onvolledige overdracht).
  if [ "$curl_rc" -ne 0 ] || [ -z "$code" ]; then
    [ "$curl_rc" -eq 0 ] || [ "$code" = "000" ] || [ -z "$code" ] || echo "Health-verzoek afgebroken (curl-exit $curl_rc na HTTP $code): telt niet als antwoord."
    code="000"
    rm -f "$health_json"
  fi
}

# Wachtfase op /api/health met een echte deadline: ook een traag antwoord telt mee.
code="000"
begin_wacht=$(date +%s)
deadline=$(( begin_wacht + timeout_sec ))
while :; do
  rest=$(( deadline - $(date +%s) ))
  [ "$rest" -gt 0 ] || break
  if ! kill -0 "$host_pid" 2>/dev/null; then
    echo "Het hostproces is gestopt voordat /api/health antwoordde."
    break
  fi
  vraag_health "$([ "$rest" -lt 5 ] && echo "$rest" || echo 5)"
  [ "$code" = "200" ] && break
  rest=$(( deadline - $(date +%s) ))
  [ "$rest" -gt 0 ] || break
  sleep "$([ "$rest" -lt 2 ] && echo "$rest" || echo 2)"
done
echo "Wachtfase op /api/health: $(( $(date +%s) - begin_wacht ))s (deadline ${timeout_sec}s)."

fout=0
if [ "$code" != "200" ]; then
  echo "Geen HTTP 200 van /api/health binnen ${timeout_sec}s (laatste code: $code)."
  evalueer_health "$code" "$health_json" "$verwacht_versie" || true
  fout=1
else
  evalueer_health "$code" "$health_json" "$verwacht_versie" || fout=1
  # Het functieoverzicht en eventuele listener-/indexeringsfouten verschijnen rond dit moment; een
  # uitgeschakelde timer met het 5-secondenschema zou in deze tijd vuren.
  sleep "$nawacht"
  if ! kill -0 "$host_pid" 2>/dev/null; then
    echo "Het hostproces leeft niet meer bij het eindoordeel (gestopt na de eerste HTTP 200)."
    fout=1
  fi
  vraag_health 5
  echo "Tweede health-verzoek bij het eindoordeel: HTTP $code."
  evalueer_health "$code" "$health_json" "$verwacht_versie" || fout=1
fi
evalueer_log "$log" "$min_functies" || fout=1

if [ "$fout" -ne 0 ]; then
  toon_staart "$log"
  bewaar_log=1
  echo "::error::Opstartcontrole van de Functions-host gefaald (#2015)."
  exit 1
fi
echo "Opstartcontrole geslaagd: host kwam op en bleef op, /api/health 200 (twee keer), versie $verwacht_versie, functies geindexeerd, uitgeschakelde timers niet uitgevoerd, geen laad- of listenerfouten."
