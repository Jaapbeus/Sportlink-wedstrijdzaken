#!/usr/bin/env bash
# check-host-opstart.test.sh (#2015)
#
# Bewijst dat check-host-opstart.sh rood kan worden, zonder echte host. Drie lagen:
#   1. de pure beoordelingen van het hostlog en het health-antwoord;
#   2. de weigeringen (exit 2) op dubbelzinnige of niet-lokale verbindingsreeksen, met een nep-`func`
#      op PATH die vastlegt OF hij is aangeroepen: bij een weigering mag dat nooit gebeuren;
#   3. het volledige script tegen die nep-`func` (een kleine python3-HTTP-server op een vrije
#      loopbackpoort): schone kopie zonder local.settings.json, minimale omgeving, uitgeschakelde
#      timers, een host die na zijn eerste antwoord stopt, een achtergebleven kindproces, een trage
#      health-respons tegen een korte deadline.
# Schrijft alleen in een tijdelijke map; raakt de werkboom niet aan. Bindt alleen 127.0.0.1 op een
# zelfgekozen vrije poort (nooit 5432, 7071 of 10000-10002) en laat geen processen achter (getoetst).
# CHECK_HOST_OPSTART_SCRIPT mag naar een ander script wijzen (mutatieproef: oude of gesaboteerde versie).
#
# Draagbaarheid (#1155): bash 3.2 en bash 5.

set -uo pipefail

repo_root="$(git rev-parse --show-toplevel)"
SCRIPT="${CHECK_HOST_OPSTART_SCRIPT:-$repo_root/scripts/ci/check-host-opstart.sh}"
command -v python3 >/dev/null 2>&1 || { echo "::error::python3 ontbreekt (nodig voor de nep-host)."; exit 1; }
tmp="$(cd "$(mktemp -d "${TMPDIR:-/tmp}/host-opstart-test.XXXXXX")" && pwd -P)"
merk="host-opstart-nep-$$"
opruimen() {
  # Vangnet: niets van de nep-host mag blijven leven, ook niet bij een afgebroken test.
  ps -A -o pid=,command= 2>/dev/null | grep -F -- "$merk" | grep -v grep | awk '{ print $1 }' \
    | while read -r p; do kill -KILL "$p" 2>/dev/null || true; done
  rm -rf "$tmp"
}
trap opruimen EXIT

mislukt=0
ok() { echo "  ok — $1"; }
faal() { echo "::error::TEST MISLUKT — $1"; mislukt=$((mislukt + 1)); }
verwacht() {  # verwacht <exitcode> <omschrijving> <commando...>
  local verwacht_rc="$1" omschrijving="$2"
  shift 2
  "$@" >"$tmp/uit.txt" 2>&1
  local rc=$?
  if [ "$rc" -eq "$verwacht_rc" ]; then ok "$omschrijving"; else faal "$omschrijving (exit $rc, verwacht $verwacht_rc)"; sed 's/^/      /' "$tmp/uit.txt" | tail -8; fi
}

# ── 1. Pure beoordelingen ─────────────────────────────────────────────────────────────────────
# Een goed log, in het formaat van `func start` (Core Tools 4.17): functies met en zonder HTTP-route,
# en de twee uitgeschakelde timers zoals Core Tools ze meldt (DisplayFunctionsInfoUtilities).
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
    echo "Function PostgresFetchAndStoreApiData is disabled."
    echo "Function ProcessIncomingEmails is disabled."
    echo "For detailed output, run func with --verbose flag."
    echo "[2026-11-30T11:55:59.232Z] Host lock lease acquired by instance ID '0000'."
  } > "$1"
}

goed_log "$tmp/goed.log"
verwacht 0 "goed hostlog is groen" "$BASH" "$SCRIPT" --evalueer-log "$tmp/goed.log"

# Elke verboden melding afzonderlijk moet rood maken, ook bij een verder volledig functieoverzicht.
for patroon in "Could not load file or assembly 'System.Memory.Data, Version=10.0.0.3'" \
               "System.TypeLoadException: kon type niet laden" \
               "System.MissingMethodException: Method not found" \
               "A host error has occurred during startup operation" \
               "Error indexing method 'Functions.Iets'" \
               "Function 'Functions.Iets' failed indexing and will be disabled." \
               "The 'SyncJobProcessor' function is in error: Microsoft.Azure.WebJobs.Host: Error." \
               "The listener for function 'Functions.SyncJobProcessor' was unable to start." \
               "Retrying to start listener for function 'Functions.SyncJobProcessor' (Attempt 1)"; do
  goed_log "$tmp/slecht.log"
  echo "[2026-11-30T11:56:00.000Z] $patroon" >> "$tmp/slecht.log"
  verwacht 1 "91 functies plus '${patroon:0:60}' is rood" "$BASH" "$SCRIPT" --evalueer-log "$tmp/slecht.log"
done

# Uitgeschakelde timers: melding ontbreekt, of de timer is toch uitgevoerd.
grep -v 'PostgresFetchAndStoreApiData is disabled' "$tmp/goed.log" > "$tmp/timeraan.log"
verwacht 1 "log zonder 'is disabled' voor de sync-timer is rood" "$BASH" "$SCRIPT" --evalueer-log "$tmp/timeraan.log"
goed_log "$tmp/uitgevoerd.log"
echo "[2026-11-30T11:56:05.001Z] Executing 'Functions.ProcessIncomingEmails' (Reason='Timer fired at 2026-11-30T11:56:05', Id=0)" >> "$tmp/uitgevoerd.log"
verwacht 1 "uitgevoerde uitgeschakelde e-mailtimer is rood" "$BASH" "$SCRIPT" --evalueer-log "$tmp/uitgevoerd.log"

# Een host die niet opkomt: leeg log (0 functies).
: > "$tmp/leeg.log"
verwacht 1 "leeg hostlog (0 functies) is rood" "$BASH" "$SCRIPT" --evalueer-log "$tmp/leeg.log"
verwacht 1 "ontbrekend logbestand is rood" "$BASH" "$SCRIPT" --evalueer-log "$tmp/bestaat-niet.log"
grep -v -e 'Functie[4-9]' -e 'Functie[1-9][0-9]' "$tmp/goed.log" > "$tmp/weinig.log"
verwacht 1 "log met te weinig functies is rood" "$BASH" "$SCRIPT" --evalueer-log "$tmp/weinig.log"
verwacht 0 "dezelfde log slaagt met een lagere ondergrens" "$BASH" "$SCRIPT" --evalueer-log "$tmp/weinig.log" 3
grep -v 'queueTrigger' "$tmp/goed.log" > "$tmp/zonderqueue.log"
verwacht 1 "log zonder queueTrigger-functie is rood" "$BASH" "$SCRIPT" --evalueer-log "$tmp/zonderqueue.log"
grep -v '\[GET\]' "$tmp/goed.log" > "$tmp/zonderhttp.log"
verwacht 1 "log zonder HTTP-functie is rood" "$BASH" "$SCRIPT" --evalueer-log "$tmp/zonderhttp.log" 1

printf '%s' '{"status":"degraded","version":"3.20.0.0","database":"online"}' > "$tmp/health.json"
verwacht 0 "health 200 met juiste versie is groen" "$BASH" "$SCRIPT" --evalueer-health 200 "$tmp/health.json" 3.20.0.0
verwacht 1 "health met andere versie is rood" "$BASH" "$SCRIPT" --evalueer-health 200 "$tmp/health.json" 3.21.0.0
verwacht 1 "health HTTP 503 is rood" "$BASH" "$SCRIPT" --evalueer-health 503 "$tmp/health.json" 3.20.0.0
verwacht 1 "health HTTP 000 (geen antwoord) is rood" "$BASH" "$SCRIPT" --evalueer-health 000 "$tmp/leeg.log" 3.20.0.0

# ── Nep-host ──────────────────────────────────────────────────────────────────────────────────
# `func` op een tijdelijke PATH start fake_host.py met een scenariobestand. Het script start de host
# met `env -i`; het scenario staat daarom in een bestand, niet in de omgeving.
cat > "$tmp/fake_host.py" <<'PY'
import http.server, json, os, subprocess, sys, time
cfg = dict(r.rstrip("\n").split("=", 1) for r in open(sys.argv[1]) if "=" in r)
port = int(sys.argv[sys.argv.index("--port") + 1])
with open(cfg["rec"], "w") as f:
    json.dump({"cwd": os.getcwd(), "args": sys.argv[2:],
               "local_settings": os.path.exists("local.settings.json"),
               "marker": os.path.exists("merkteken.txt"), "env": dict(os.environ)}, f)
if cfg.get("kind") == "1":
    k = subprocess.Popen([sys.executable, "-I", "-c", "import time; time.sleep(300)", sys.argv[-1]])
    open(cfg["rec"] + ".kind", "w").write(str(k.pid))
sys.stdout.write(open(cfg["log"]).read()); sys.stdout.flush()
staat = {"n": 0}
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_GET(self):
        time.sleep(float(cfg.get("vertraging", "0")))
        staat["n"] += 1
        goed = self.path == "/api/health" and staat["n"] <= int(cfg.get("antwoorden", "1000"))
        body = json.dumps({"status": "healthy", "version": cfg["versie"]}).encode()
        self.send_response(200 if goed else 503); self.end_headers(); self.wfile.write(body); self.wfile.flush()
        if goed and cfg.get("stop_na_eerste") == "1":
            os._exit(0)
s = http.server.HTTPServer(("127.0.0.1", port), H)
s.timeout = 0.2
eind = time.time() + 60
while time.time() < eind:
    s.handle_request()
PY

vrije_poort() {
  python3 -c '
import socket
while True:
    s = socket.socket(); s.bind(("127.0.0.1", 0)); p = s.getsockname()[1]; s.close()
    if p not in (5432, 7071) and not 10000 <= p <= 10002: print(p); break'
}

# maak_scenario <naam> <sleutel=waarde...>: schrijft scenario + nep-func; zet $bin en $rec.
maak_scenario() {
  local naam="$1"
  shift
  bin="$tmp/$naam/bin"
  rec="$tmp/$naam/rec.json"
  mkdir -p "$bin"
  goed_log "$tmp/$naam/canned.log"
  { echo "rec=$rec"; echo "log=$tmp/$naam/canned.log"; echo "versie=9.9.9.9"; printf '%s\n' "$@"; } > "$tmp/$naam/scenario"
  printf '#!/bin/sh\nexec python3 -I "%s" "%s" "$@" %s\n' "$tmp/fake_host.py" "$tmp/$naam/scenario" "$merk" > "$bin/func"
  chmod +x "$bin/func"
}

# Synthetische uitvoermap met een (lege) local.settings.json: die mag de host nooit zien.
uitvoer="$tmp/uitvoer"
mkdir -p "$uitvoer"
echo '{}' > "$uitvoer/host.json"
: > "$uitvoer/local.settings.json"
echo x > "$uitvoer/merkteken.txt"

PG_OK="Host=localhost;Port=5432;Database=x"
ST_OK="AccountName=devstoreaccount1;AccountKey=dGVzdA==;BlobEndpoint=http://127.0.0.1:21000/devstoreaccount1;QueueEndpoint=http://127.0.0.1:21001/devstoreaccount1;TableEndpoint=http://127.0.0.1:21002/devstoreaccount1"

# draai <scenario> <VAR=waarde...>: het volledige script met de nep-func voorop op PATH.
draai() {
  local naam="$1"
  shift
  env -u GITHUB_ACTIONS -u AllowExternalIntegrations -u WEBSITE_SITE_NAME -u HOST_OPSTART_STANDAARD_AZURITE_IS_EIGEN \
    PATH="$tmp/$naam/bin:$PATH" POSTGRES_CONNECTION_STRING="$PG_OK" AzureWebJobsStorage="$ST_OK" \
    HOST_OPSTART_VERWACHTE_VERSIE=9.9.9.9 HOST_OPSTART_NAWACHT=1 HOST_OPSTART_TIMEOUT=10 \
    "$@" "$BASH" "$SCRIPT" "$uitvoer" "$(vrije_poort)" >"$tmp/uit.txt" 2>&1
}

# ── 2. Weigeringen: exit 2, melding, en de host is nooit aangeroepen ──────────────────────────
maak_scenario weiger
weiger() {  # weiger <omschrijving> <VAR=waarde...>
  local omschrijving="$1"
  shift
  rm -f "$rec"
  draai weiger "$@"
  local rc=$?
  if [ "$rc" -eq 2 ] && [ ! -e "$rec" ] && grep -q 'geweigerd' "$tmp/uit.txt"; then ok "$omschrijving"
  else faal "$omschrijving (exit $rc, host aangeroepen: $([ -e "$rec" ] && echo ja || echo nee))"; sed 's/^/      /' "$tmp/uit.txt" | tail -4; fi
}
weiger "AllowExternalIntegrations=true" AllowExternalIntegrations=true
weiger "AllowExternalIntegrations=TRUE (hoofdletters)" AllowExternalIntegrations=TRUE
weiger "WEBSITE_SITE_NAME gezet (Azure-hosting)" WEBSITE_SITE_NAME=iets
weiger "database niet op localhost" POSTGRES_CONNECTION_STRING="Host=db.voorbeeld.test;Database=x"
weiger "dubbele Host-sleutel (laatste wint in Npgsql)" POSTGRES_CONNECTION_STRING="Host=localhost;Host=db.voorbeeld.test"
weiger "Host plus alias Server" POSTGRES_CONNECTION_STRING="Host=localhost;Server=db.voorbeeld.test"
weiger "hoofdlettervariant als dubbele sleutel" POSTGRES_CONNECTION_STRING="host=localhost;HOST=db.voorbeeld.test"
weiger "meerdere hosts" POSTGRES_CONNECTION_STRING="Host=localhost,db.voorbeeld.test"
weiger "host:poort in Host" POSTGRES_CONNECTION_STRING="Host=localhost:5432"
weiger "socketpad als host" POSTGRES_CONNECTION_STRING="Host=/var/run/postgresql;Database=x"
weiger "loopbacktekst in een andere sleutel" POSTGRES_CONNECTION_STRING="Host=db.voorbeeld.test;Database=localhost;Application Name=Host=localhost"
weiger "geen Host-sleutel" POSTGRES_CONNECTION_STRING="Database=localhost"
weiger "niet-numerieke poort" POSTGRES_CONNECTION_STRING="Host=localhost;Port=vijf"
weiger "URI-vorm" POSTGRES_CONNECTION_STRING="postgresql://u@localhost:5432/x"
weiger "aanhalingstekens" POSTGRES_CONNECTION_STRING="Host=\"localhost;Host=db.voorbeeld.test\""
weiger "storage niet op loopback" AzureWebJobsStorage="BlobEndpoint=https://opslag.voorbeeld.test/blob"
weiger "korte vorm met proxy" AzureWebJobsStorage="UseDevelopmentStorage=true;DevelopmentStorageProxyUri=http://proxy.voorbeeld.test"
weiger "UseDevelopmentStorage=false" AzureWebJobsStorage="UseDevelopmentStorage=false"
weiger "loopback-blob maar queue ontbreekt" AzureWebJobsStorage="AccountName=a;AccountKey=dGVzdA==;BlobEndpoint=http://127.0.0.1:21000/a;TableEndpoint=http://127.0.0.1:21002/a"
weiger "EndpointSuffix aanwezig" AzureWebJobsStorage="$ST_OK;EndpointSuffix=core.windows.net"
# Met spaties rond "=": de parser trimt de sleutel; de pre-commit-hook blokkeert de vorm zonder spaties.
weiger "SharedAccessSignature aanwezig (met witruimte)" AzureWebJobsStorage="$ST_OK;SharedAccessSignature = sv=x"
weiger "secundair eindpunt (onbekende sleutel)" AzureWebJobsStorage="$ST_OK;QueueSecondaryEndpoint=https://opslag.voorbeeld.test"
weiger "DefaultEndpointsProtocol zonder FileEndpoint" AzureWebJobsStorage="DefaultEndpointsProtocol=http;$ST_OK"
weiger "loopback als accountnaam, eindpunt elders" AzureWebJobsStorage="AccountName=127.0.0.1;AccountKey=dGVzdA==;BlobEndpoint=https://opslag.voorbeeld.test/a;QueueEndpoint=http://127.0.0.1:21001/a;TableEndpoint=http://127.0.0.1:21002/a"
weiger "loopback als subdomein" AzureWebJobsStorage="AccountName=a;AccountKey=dGVzdA==;BlobEndpoint=http://127.0.0.1.opslag.voorbeeld.test/a;QueueEndpoint=http://127.0.0.1:21001/a;TableEndpoint=http://127.0.0.1:21002/a"
weiger "userinfo vóór de echte host" AzureWebJobsStorage="AccountName=a;AccountKey=dGVzdA==;BlobEndpoint=http://127.0.0.1@opslag.voorbeeld.test/a;QueueEndpoint=http://127.0.0.1:21001/a;TableEndpoint=http://127.0.0.1:21002/a"
weiger "dubbel queue-eindpunt" AzureWebJobsStorage="$ST_OK;queueendpoint=https://opslag.voorbeeld.test/a"
weiger "korte vorm buiten Actions zonder opt-in" AzureWebJobsStorage="UseDevelopmentStorage=true"

geaccepteerd() {  # geaccepteerd <omschrijving> <VAR=waarde...>: alleen de bestemmingscontrole
  local omschrijving="$1"
  shift
  verwacht 0 "$omschrijving wordt geaccepteerd" env -u GITHUB_ACTIONS -u HOST_OPSTART_STANDAARD_AZURITE_IS_EIGEN \
    -u AllowExternalIntegrations -u WEBSITE_SITE_NAME \
    POSTGRES_CONNECTION_STRING="$PG_OK" AzureWebJobsStorage="$ST_OK" "$@" "$BASH" "$SCRIPT" --valideer-verbindingen
}
geaccepteerd "expliciete loopback-eindpunten"
geaccepteerd "kleine letters en witruimte" POSTGRES_CONNECTION_STRING=" server = 127.0.0.1 ; port = 55532 ; database = x ;" \
  AzureWebJobsStorage="accountname=a; accountkey=dGVzdA==; blobendpoint=http://localhost:21000/a; queueendpoint=http://[::1]:21001/a; tableendpoint=http://127.0.0.1:21002/a"
geaccepteerd "Host=::1" POSTGRES_CONNECTION_STRING="Host=::1;Database=x"
geaccepteerd "korte vorm onder GitHub Actions" AzureWebJobsStorage="UseDevelopmentStorage=true" GITHUB_ACTIONS=true
geaccepteerd "korte vorm met expliciete opt-in" AzureWebJobsStorage="UseDevelopmentStorage=true" HOST_OPSTART_STANDAARD_AZURITE_IS_EIGEN=true
geaccepteerd "DefaultEndpointsProtocol met FileEndpoint op loopback" AzureWebJobsStorage="DefaultEndpointsProtocol=http;$ST_OK;FileEndpoint=http://127.0.0.1:21003/a"

# ── 3. Het volledige script tegen de nep-host ─────────────────────────────────────────────────
rec_veld() { python3 -I -c 'import json,sys; d=json.load(open(sys.argv[1])); print(eval(sys.argv[2], {"d": d}))' "$rec" "$1" 2>/dev/null; }

# 3a. Gezonde host: groen; gestart vanuit een kopie zonder local.settings.json, origineel onaangetast.
maak_scenario gezond
draai gezond GraphClientId=kanarie OpenAiApiKey=kanarie HOST_OPSTART_KANARIE=1
rc=$?
if [ "$rc" -eq 0 ]; then ok "gezonde nep-host is groen"; else faal "gezonde nep-host (exit $rc)"; tail -8 "$tmp/uit.txt"; fi
if [ -e "$rec" ]; then
  if [ "$(rec_veld 'd["local_settings"]')" = "False" ] && [ "$(rec_veld 'd["marker"]')" = "True" ] \
     && [ "$(rec_veld 'd["cwd"]')" != "$uitvoer" ]; then ok "host start in een kopie van de uitvoermap zonder local.settings.json"
  else faal "host zag local.settings.json of draaide niet in een kopie (cwd=$(rec_veld 'd["cwd"]'))"; fi
  if [ -f "$uitvoer/local.settings.json" ] && [ ! -s "$uitvoer/local.settings.json" ]; then ok "origineel local.settings.json onaangetast"
  else faal "origineel local.settings.json is gewijzigd of weg"; fi
  if [ "$(rec_veld '[k for k in ("GraphClientId","OpenAiApiKey","HOST_OPSTART_KANARIE","EmailProcessorEnabled","WEBSITE_SITE_NAME") if k in d["env"]]')" = "[]" ] \
     && [ "$(rec_veld 'd["env"].get("AllowExternalIntegrations")')" = "false" ] \
     && [ "$(rec_veld 'd["env"]["HOME"] != __import__("os").environ.get("HOME")')" = "True" ]; then ok "minimale omgeving: geen doorgelekte instellingen, eigen HOME"
  else faal "omgeving van de host bevat doorgelekte of ontbrekende instellingen"; fi
  if [ "$(rec_veld 'd["env"].get("AzureWebJobs_PostgresFetchAndStoreApiData_Disabled")')" = "true" ] \
     && [ "$(rec_veld 'd["env"].get("AzureWebJobs_ProcessIncomingEmails_Disabled")')" = "true" ] \
     && [ "$(rec_veld 'd["env"].get("FETCH_SCHEDULE")')" = "*/5 * * * * *" ]; then ok "sync- en e-mailtimer uitgeschakeld via app setting, schema elke 5 s"
  else faal "uitschakelinstellingen van de timers ontbreken in de hostomgeving"; fi
else
  faal "gezonde nep-host is nooit aangeroepen"
fi

# 3b. Host die na zijn eerste 200 stopt en een kindproces achterlaat: rood, en het kind is opgeruimd.
maak_scenario sterft stop_na_eerste=1 kind=1
draai sterft
rc=$?
if [ "$rc" -eq 1 ] && grep -q 'leeft niet meer' "$tmp/uit.txt"; then ok "host die na de eerste 200 stopt is rood"
else faal "host die na de eerste 200 stopt (exit $rc)"; tail -6 "$tmp/uit.txt"; fi
kind="$(cat "$rec.kind" 2>/dev/null || true)"
if [ -n "$kind" ] && ! kill -0 "$kind" 2>/dev/null; then ok "kindproces van een al gestopte groepsleider is opgeruimd"
else faal "kindproces ${kind:-?} leeft nog na de opruiming"; [ -n "$kind" ] && kill -KILL "$kind" 2>/dev/null; fi

# 3c. Trage health-respons tegen een korte deadline: binnen de deadline afgebroken.
maak_scenario traag vertraging=10
begin=$(date +%s)
# Deadline 4 s: het eerste verzoek valt vaak vóór de nep-host luistert; het tweede (na 2 s) hangt dan
# en mag maar de resterende 2 s duren. Zonder deadline per verzoek kost dat er 5 (totaal >= 7 s).
draai traag HOST_OPSTART_TIMEOUT=4
rc=$?
duur=$(( $(date +%s) - begin ))
if [ "$rc" -eq 1 ] && [ "$duur" -le 5 ]; then ok "trage health-respons: rood na ${duur}s bij een deadline van 4s"
else faal "trage health-respons (exit $rc, ${duur}s bij deadline 4s)"; fi

# 3d. Geen proces van de nep-host mag overblijven.
sleep 1
over="$(ps -A -o pid=,command= 2>/dev/null | grep -F -- "$merk" | grep -v grep || true)"
if [ -z "$over" ]; then ok "geen achtergebleven processen"; else faal "achtergebleven processen: $over"; fi

if [ "$mislukt" -gt 0 ]; then
  echo "::error::$mislukt test(s) van check-host-opstart.sh mislukt."
  exit 1
fi
echo "check-host-opstart.sh: alle zelftests geslaagd."
