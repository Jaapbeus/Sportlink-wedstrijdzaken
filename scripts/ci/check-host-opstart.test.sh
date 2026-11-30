#!/usr/bin/env bash
# check-host-opstart.test.sh (#2015)
#
# Bewijst dat check-host-opstart.sh rood kan worden, zonder echte host. Drie lagen:
#   1. de pure beoordelingen van het hostlog en het health-antwoord, en de canonieke vorm
#      (`--toon-canoniek` moet exact lib/host-opstart-canoniek.verwacht.txt opleveren; dat bestand toetst
#      FunctionApp.Postgres.Tests/HostOpstartCanoniekeBestemmingenTests.cs met de echte clients);
#   2. de weigeringen (exit 2) op onvolledige of onveilige onderdelen, met een nep-`func` op PATH die
#      vastlegt OF hij is aangeroepen: bij een weigering mag dat nooit gebeuren;
#   3. het volledige script tegen die nep-`func` (python3-HTTP-server op een vrije loopbackpoort): kopie
#      zonder lokale configuratie, minimale omgeving, uitgeschakelde timers, een host die na zijn eerste
#      antwoord stopt, een achtergebleven kindproces, een trage health-respons tegen een korte deadline,
#      en een lokvogel achter .curlrc en proxyvariabelen die de health-client niet mag bereiken.
# Alles in één tijdelijke map; geen erfenis van HOST_OPSTART_* van de aanroeper. Bindt alleen 127.0.0.1
# op zelfgekozen vrije poorten (nooit 5432, 7071 of 10000-10002). Ruimt alleen processen op waarvan de
# PID door deze run is vastgelegd én waarvan de opdrachtregel deze tijdelijke map noemt.
# CHECK_HOST_OPSTART_SCRIPT mag naar een ander script wijzen (mutatieproef: oude of gesaboteerde versie).
#
# Draagbaarheid (#1155): bash 3.2 en bash 5.

set -uo pipefail

repo_root="$(git rev-parse --show-toplevel)"
SCRIPT="${CHECK_HOST_OPSTART_SCRIPT:-$repo_root/scripts/ci/check-host-opstart.sh}"
VERWACHT_CANONIEK="$repo_root/scripts/ci/lib/host-opstart-canoniek.verwacht.txt"
command -v python3 >/dev/null 2>&1 || { echo "::error::python3 ontbreekt (nodig voor de nep-host)."; exit 1; }

# Een logbestand van de aanroeper moet onaangeroerd blijven; daarna geen enkele HOST_OPSTART_* erven.
aanroeper_log="${HOST_OPSTART_LOG:-}"
aanroeper_log_voor="$( [ -n "$aanroeper_log" ] && [ -e "$aanroeper_log" ] && cksum < "$aanroeper_log" || echo afwezig)"
for v in $(compgen -e | grep '^HOST_OPSTART_'); do unset "$v"; done

tmp="$(cd "$(mktemp -d "${TMPDIR:-/tmp}/host-opstart-test.XXXXXX")" && pwd -P)"
mkdir -p "$tmp/tmpdir"
opruimen() {
  local f p
  for f in "$tmp"/pids "$tmp"/*/pids; do
    [ -f "$f" ] || continue
    for p in $(cat "$f"); do
      case "$p" in ''|*[!0-9]*) continue ;; esac
      # Alleen een vastgelegde PID die nog altijd een proces van déze run is.
      if ps -o command= -p "$p" 2>/dev/null | grep -qF -- "$tmp/"; then kill -KILL "$p" 2>/dev/null || true; fi
    done
  done
  rm -rf "$tmp"
}
trap opruimen EXIT
trap 'exit 143' TERM INT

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

grep -v 'PostgresFetchAndStoreApiData is disabled' "$tmp/goed.log" > "$tmp/timeraan.log"
verwacht 1 "log zonder 'is disabled' voor de sync-timer is rood" "$BASH" "$SCRIPT" --evalueer-log "$tmp/timeraan.log"
goed_log "$tmp/uitgevoerd.log"
echo "[2026-11-30T11:56:05.001Z] Executing 'Functions.ProcessIncomingEmails' (Reason='Timer fired at 2026-11-30T11:56:05', Id=0)" >> "$tmp/uitgevoerd.log"
verwacht 1 "uitgevoerde uitgeschakelde e-mailtimer is rood" "$BASH" "$SCRIPT" --evalueer-log "$tmp/uitgevoerd.log"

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
printf '{"status":"healthy","version":"3.20.0.0"' > "$tmp/health-afgebroken.json"
verwacht 1 "health 200 met afgebroken JSON (versie staat erin) is rood" "$BASH" "$SCRIPT" --evalueer-health 200 "$tmp/health-afgebroken.json" 3.20.0.0
printf '["3.20.0.0"]' > "$tmp/health-geen-object.json"
verwacht 1 "health 200 met JSON zonder versieveld is rood" "$BASH" "$SCRIPT" --evalueer-health 200 "$tmp/health-geen-object.json" 3.20.0.0

# De canonieke vorm mag niet stil afwijken van het bestand dat de .NET-test met de echte clients toetst.
"$BASH" "$SCRIPT" --toon-canoniek > "$tmp/canoniek.txt" 2>&1
if grep -v '^#' "$VERWACHT_CANONIEK" | cmp -s - "$tmp/canoniek.txt"; then ok "--toon-canoniek is gelijk aan host-opstart-canoniek.verwacht.txt"
else faal "--toon-canoniek wijkt af van host-opstart-canoniek.verwacht.txt (werk beide en de .NET-test bij)"; fi

# ── Nep-host en lokvogel ──────────────────────────────────────────────────────────────────────
# `func` op een tijdelijke PATH start fake_host.py met een scenariobestand (het script start de host
# met `env -i`, dus het scenario staat in een bestand). De nep-host legt eerst zijn eigen PID en die
# van zijn kind vast, zodat de opruiming alleen die exacte processen raakt.
cat > "$tmp/fake_host.py" <<'PY'
import http.server, json, os, subprocess, sys, time
cfg = dict(r.rstrip("\n").split("=", 1) for r in open(sys.argv[1]) if "=" in r)
pids = open(cfg["pids"], "a"); pids.write("%d\n" % os.getpid()); pids.flush()
port = int(sys.argv[sys.argv.index("--port") + 1])
lijst = sorted(os.path.relpath(os.path.join(d, n), ".") for d, ds, fs in os.walk(".") for n in ds + fs)
with open(cfg["rec"], "w") as f:
    json.dump({"cwd": os.getcwd(), "args": sys.argv[2:], "bestanden": lijst, "env": dict(os.environ)}, f)
if cfg.get("kind") == "1":
    k = subprocess.Popen([sys.executable, "-I", "-c", "import time; time.sleep(300)", cfg["merk"]])
    pids.write("%d\n" % k.pid); pids.flush()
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
        self.send_response(200 if goed else 503)
        if cfg.get("onvolledig") == "1":
            # Headers melden meer bytes dan er komen: de overdracht breekt af NA de 200 en na de versie.
            self.send_header("Content-Length", str(len(body) + 64))
        self.end_headers(); self.wfile.write(body); self.wfile.flush()
        if goed and cfg.get("stop_na_eerste") == "1":
            os._exit(0)
s = http.server.HTTPServer(("127.0.0.1", port), H)
s.timeout = 0.2
eind = time.time() + 60
while time.time() < eind:
    s.handle_request()
PY
# Lokvogel: antwoordt op ELK verzoek (ook als proxy) 200 met een opgegeven versie.
cat > "$tmp/lokvogel.py" <<'PY'
import http.server, json, sys, time
versie, port = sys.argv[1], int(sys.argv[2])
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_GET(self):
        body = json.dumps({"status": "healthy", "version": versie}).encode()
        self.send_response(200); self.end_headers(); self.wfile.write(body)
s = http.server.HTTPServer(("127.0.0.1", port), H)
s.timeout = 0.2
eind = time.time() + 120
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

# maak_scenario <naam> <sleutel=waarde...>: schrijft scenario + nep-func; zet $rec.
maak_scenario() {
  local naam="$1"
  shift
  rec="$tmp/$naam/rec.json"
  mkdir -p "$tmp/$naam/bin"
  goed_log "$tmp/$naam/canned.log"
  { echo "rec=$rec"; echo "pids=$tmp/$naam/pids"; echo "merk=$tmp/$naam/kind"; echo "log=$tmp/$naam/canned.log"
    echo "versie=9.9.9.9"; printf '%s\n' "$@"; } > "$tmp/$naam/scenario"
  printf '#!/bin/sh\nexec python3 -I "%s" "%s" "$@"\n' "$tmp/fake_host.py" "$tmp/$naam/scenario" > "$tmp/$naam/bin/func"
  chmod +x "$tmp/$naam/bin/func"
}

# Synthetische uitvoermap: de echte buildartefacten plus elk soort lokale configuratie als merkbestand.
uitvoer="$tmp/uitvoer"
mkdir -p "$uitvoer/.azurefunctions" "$uitvoer/sub" "$uitvoer/runtimes/linux-x64/lib"
ARTEFACTEN="host.json functions.metadata extensions.json worker.config.json FunctionApp.Postgres.dll .azurefunctions/Microsoft.Azure.WebJobs.Extensions.Storage.Queues.dll runtimes/linux-x64/lib/x.dll"
LOKAAL="local.settings.json appsettings.json appsettings.Development.json secrets.json .env .env.local FunctionApp.Postgres.csproj.user sub/appsettings.Production.json sub/local.settings.json"
for f in $ARTEFACTEN; do echo '{}' > "$uitvoer/$f"; done
for f in $LOKAAL; do echo merk > "$uitvoer/$f"; done

KEY="dGVzdA=="
# draai <scenario> <VAR=waarde...>: het volledige script met de nep-func voorop op PATH; eigen log en
# eigen TMPDIR binnen de testmap.
draai() {
  local naam="$1"
  shift
  env -u GITHUB_ACTIONS -u AllowExternalIntegrations -u WEBSITE_SITE_NAME -u POSTGRES_CONNECTION_STRING -u AzureWebJobsStorage \
    -u http_proxy -u HTTP_PROXY -u https_proxy -u HTTPS_PROXY -u all_proxy -u ALL_PROXY \
    PATH="$tmp/$naam/bin:$PATH" TMPDIR="$tmp/tmpdir" HOST_OPSTART_LOG="$tmp/$naam/host.log" \
    HOST_OPSTART_PG_POORT=55532 HOST_OPSTART_PG_DATABASE=hostcheck HOST_OPSTART_PG_GEBRUIKER=ci_postgres \
    HOST_OPSTART_PG_WACHTWOORD=wegwerp HOST_OPSTART_AZURITE_BLOB_POORT=21000 HOST_OPSTART_AZURITE_QUEUE_POORT=21001 \
    HOST_OPSTART_AZURITE_TABLE_POORT=21002 HOST_OPSTART_AZURITE_SLEUTEL="$KEY" \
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
weiger "POSTGRES_CONNECTION_STRING van de aanroeper" POSTGRES_CONNECTION_STRING="Host=127.0.0.1;Database=x"
weiger "AzureWebJobsStorage van de aanroeper" AzureWebJobsStorage="UseDevelopmentStorage=true"
weiger "Postgres-poort ontbreekt" HOST_OPSTART_PG_POORT=
weiger "Postgres-poort niet numeriek" HOST_OPSTART_PG_POORT=5o432
weiger "Postgres-poort buiten bereik" HOST_OPSTART_PG_POORT=70000
weiger "Postgres-poort met tweede sleutel" "HOST_OPSTART_PG_POORT=55532;Host=db.voorbeeld.test"
weiger "databasenaam met scheidingsteken" "HOST_OPSTART_PG_DATABASE=x;Host=db.voorbeeld.test"
weiger "databasenaam met spatie" "HOST_OPSTART_PG_DATABASE=host check"
weiger "gebruikersnaam met '='" "HOST_OPSTART_PG_GEBRUIKER=a=b"
weiger "wachtwoord ontbreekt" HOST_OPSTART_PG_WACHTWOORD=
weiger "wachtwoord met ';'" "HOST_OPSTART_PG_WACHTWOORD=a;Host=db.voorbeeld.test"
weiger "wachtwoord met '='" "HOST_OPSTART_PG_WACHTWOORD=a=b"
weiger "wachtwoord met aanhalingsteken" "HOST_OPSTART_PG_WACHTWOORD=a\"b"
weiger "wachtwoord met spatie" "HOST_OPSTART_PG_WACHTWOORD=a b"
weiger "wachtwoord met komma" "HOST_OPSTART_PG_WACHTWOORD=a,b"
weiger "Postgres 5432 buiten Actions zonder opt-in" HOST_OPSTART_PG_POORT=5432
weiger "Postgres 05432 (voorloopnul) buiten Actions zonder opt-in" HOST_OPSTART_PG_POORT=05432
weiger "Postgres 0005432 (voorloopnullen) buiten Actions zonder opt-in" HOST_OPSTART_PG_POORT=0005432
weiger "maar één Azurite-poort" HOST_OPSTART_AZURITE_QUEUE_POORT= HOST_OPSTART_AZURITE_TABLE_POORT=
weiger "Azurite-poort met tweede sleutel" "HOST_OPSTART_AZURITE_QUEUE_POORT=21001;QueueEndpoint=https://opslag.voorbeeld.test"
weiger "Azurite-standaardpoorten buiten Actions zonder opt-in" HOST_OPSTART_AZURITE_BLOB_POORT= HOST_OPSTART_AZURITE_QUEUE_POORT= HOST_OPSTART_AZURITE_TABLE_POORT= HOST_OPSTART_AZURITE_SLEUTEL=
weiger "één standaardpoort tussen eigen poorten" HOST_OPSTART_AZURITE_QUEUE_POORT=10001
weiger "Azurite-standaardpoort met voorloopnul tussen eigen poorten" HOST_OPSTART_AZURITE_QUEUE_POORT=010001
weiger "eigen Azurite-poorten zonder sleutel" HOST_OPSTART_AZURITE_SLEUTEL=
weiger "sleutel met scheidingsteken" "HOST_OPSTART_AZURITE_SLEUTEL=dGVzdA==;BlobEndpoint=https://opslag.voorbeeld.test"
weiger "sleutel met '=' midden in" "HOST_OPSTART_AZURITE_SLEUTEL=dG=zdA=="
weiger "sleutel met verkeerde lengte" "HOST_OPSTART_AZURITE_SLEUTEL=dGVzdA="

geaccepteerd() {  # geaccepteerd <omschrijving> <VAR=waarde...>: alleen de onderdelencontrole
  local omschrijving="$1"
  shift
  verwacht 0 "$omschrijving wordt geaccepteerd" env -u GITHUB_ACTIONS -u AllowExternalIntegrations -u WEBSITE_SITE_NAME \
    -u POSTGRES_CONNECTION_STRING -u AzureWebJobsStorage \
    HOST_OPSTART_PG_POORT=55532 HOST_OPSTART_PG_DATABASE=hostcheck HOST_OPSTART_PG_GEBRUIKER=ci_postgres \
    HOST_OPSTART_PG_WACHTWOORD=wegwerp HOST_OPSTART_AZURITE_BLOB_POORT=21000 HOST_OPSTART_AZURITE_QUEUE_POORT=21001 \
    HOST_OPSTART_AZURITE_TABLE_POORT=21002 HOST_OPSTART_AZURITE_SLEUTEL="$KEY" "$@" "$BASH" "$SCRIPT" --valideer-verbindingen
}
geaccepteerd "eigen poorten met sleutel (expliciete vorm)"
geaccepteerd "wachtwoord met alle toegestane tekens" "HOST_OPSTART_PG_WACHTWOORD=Ab9._~+/-zZ"
geaccepteerd "sleutel met '+', '/' en padding" "HOST_OPSTART_AZURITE_SLEUTEL=ab+/cd9Z+/=="
geaccepteerd "standaardpoorten onder GitHub Actions (korte vorm)" GITHUB_ACTIONS=true HOST_OPSTART_PG_POORT=5432 \
  HOST_OPSTART_AZURITE_BLOB_POORT= HOST_OPSTART_AZURITE_QUEUE_POORT= HOST_OPSTART_AZURITE_TABLE_POORT= HOST_OPSTART_AZURITE_SLEUTEL=
geaccepteerd "standaardpoorten met expliciete opt-in" HOST_OPSTART_STANDAARD_AZURITE_IS_EIGEN=true HOST_OPSTART_STANDAARD_POSTGRES_IS_EIGEN=true \
  HOST_OPSTART_PG_POORT=5432 HOST_OPSTART_AZURITE_BLOB_POORT= HOST_OPSTART_AZURITE_QUEUE_POORT= HOST_OPSTART_AZURITE_TABLE_POORT= HOST_OPSTART_AZURITE_SLEUTEL=

# ── 3. Het volledige script tegen de nep-host ─────────────────────────────────────────────────
rec_veld() { python3 -I -c 'import json,sys; d=json.load(open(sys.argv[1])); print(eval(sys.argv[2], {"d": d}))' "$rec" "$1" 2>/dev/null; }

# 3a. Gezonde host: groen; gestart vanuit een kopie zonder lokale configuratie, met de gebouwde reeksen.
maak_scenario gezond
draai gezond GraphClientId=kanarie OpenAiApiKey=kanarie HOST_OPSTART_KANARIE=1
rc=$?
if [ "$rc" -eq 0 ]; then ok "gezonde nep-host is groen"; else faal "gezonde nep-host (exit $rc)"; tail -8 "$tmp/uit.txt"; fi
if [ -e "$rec" ]; then
  rec_veld 'd["bestanden"]' | tr -d "[]' " | tr ',' '\n' > "$tmp/gezien.txt"
  ontbreekt=""; gelekt=""
  for f in $ARTEFACTEN; do grep -qxF "$f" "$tmp/gezien.txt" || ontbreekt="$ontbreekt $f"; done
  for f in $LOKAAL; do grep -qxF "$f" "$tmp/gezien.txt" && gelekt="$gelekt $f"; done
  if [ -z "$gelekt" ] && [ "$(rec_veld 'd["cwd"]')" != "$uitvoer" ]; then ok "host start in een kopie zonder lokale configuratie (bij de start van de host gecontroleerd)"
  else faal "lokale configuratie bij de host:${gelekt:- (geen)}; cwd=$(rec_veld 'd["cwd"]')"; fi
  if [ -z "$ontbreekt" ]; then ok "alle buildartefacten staan in de kopie"; else faal "buildartefacten ontbreken in de kopie:$ontbreekt"; fi
  verdwenen=""; for f in $LOKAAL $ARTEFACTEN; do [ -f "$uitvoer/$f" ] || verdwenen="$verdwenen $f"; done
  if [ -z "$verdwenen" ]; then ok "originele uitvoermap onaangetast"; else faal "uit het origineel verdwenen:$verdwenen"; fi
  if [ "$(rec_veld '[k for k in ("GraphClientId","OpenAiApiKey","HOST_OPSTART_KANARIE","EmailProcessorEnabled","WEBSITE_SITE_NAME") if k in d["env"]]')" = "[]" ] \
     && [ "$(rec_veld 'd["env"].get("AllowExternalIntegrations")')" = "false" ] \
     && [ "$(rec_veld 'd["env"]["HOME"] != __import__("os").environ.get("HOME")')" = "True" ]; then ok "minimale omgeving: geen doorgelekte instellingen, eigen HOME"
  else faal "omgeving van de host bevat doorgelekte of ontbrekende instellingen"; fi
  if [ "$(rec_veld 'd["env"]["POSTGRES_CONNECTION_STRING"].startswith("Host=127.0.0.1;Port=55532;Database=hostcheck;")')" = "True" ] \
     && [ "$(rec_veld '"QueueEndpoint=http://127.0.0.1:21001/" in d["env"]["AzureWebJobsStorage"]')" = "True" ]; then ok "host krijgt de door het script gebouwde loopbackreeksen"
  else faal "host kreeg niet de gebouwde loopbackreeksen"; fi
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
else faal "kindproces ${kind:-?} leeft nog na de opruiming"; fi

# 3b2. Onvolledige overdracht: de host meldt 200 en stuurt de juiste versie, maar breekt het antwoord
# af (minder bytes dan aangekondigd). Dat is geen geldig antwoord: rood.
maak_scenario onvolledig onvolledig=1
draai onvolledig HOST_OPSTART_TIMEOUT=4
rc=$?
if [ "$rc" -eq 1 ] && grep -q 'Geen HTTP 200 van /api/health' "$tmp/uit.txt"; then ok "afgebroken health-antwoord (200 + versie, onvolledige overdracht) is rood"
else faal "afgebroken health-antwoord (exit $rc)"; tail -6 "$tmp/uit.txt"; fi

# 3b3. Een poort met voorloopnullen wordt genormaliseerd: de host krijgt dezelfde waarde die is gecontroleerd.
maak_scenario voorloopnul
draai voorloopnul HOST_OPSTART_PG_POORT=055532 HOST_OPSTART_AZURITE_QUEUE_POORT=021001
rc=$?
if [ "$rc" -eq 0 ] && [ "$(rec_veld '"Port=55532;" in d["env"]["POSTGRES_CONNECTION_STRING"] and "QueueEndpoint=http://127.0.0.1:21001/" in d["env"]["AzureWebJobsStorage"]')" = "True" ]; then ok "poorten met voorloopnul: host krijgt de genormaliseerde waarde"
else faal "poorten met voorloopnul niet genormaliseerd doorgegeven (exit $rc)"; tail -4 "$tmp/uit.txt"; fi

# 3c. Trage health-respons: de WACHTFASE (door het script zelf gemeten) blijft binnen de deadline.
# Deadline 3 s: het eerste verzoek valt vaak vóór de nep-host luistert, het volgende (na 2 s) hangt en
# mag nog 1 s duren. Zonder begrenzing per verzoek kost één verzoek 5 s (wachtfase >= 5 s).
maak_scenario traag vertraging=30
draai traag HOST_OPSTART_TIMEOUT=3
rc=$?
wacht="$(sed -n 's/^Wachtfase op \/api\/health: \([0-9]*\)s.*/\1/p' "$tmp/uit.txt")"
if [ "$rc" -eq 1 ] && [ -n "$wacht" ] && [ "$wacht" -le 4 ]; then ok "trage health-respons: wachtfase ${wacht}s bij een deadline van 3s"
else faal "trage health-respons (exit $rc, wachtfase ${wacht:-?}s bij deadline 3s)"; fi

# 3d. Health-client geïsoleerd: een .curlrc en proxyvariabelen van de aanroeper wijzen naar een
# lokvogel. Die mag geen vrije poort als bezet laten lijken en geen oordeel over de host vellen.
lokvogel_test() {  # lokvogel_test <scenario> <curlrc|proxy|beide> <lokvogelversie> <verwachte exit> <omschrijving> [scenario-opties]
  local naam="$1" bron="$2" versie="$3" verwacht_rc="$4" omschrijving="$5" lpoort i=0
  shift 5
  maak_scenario "$naam" "$@"
  lpoort="$(vrije_poort)"
  python3 -I "$tmp/lokvogel.py" "$versie" "$lpoort" >/dev/null 2>&1 &
  echo "$!" >> "$tmp/$naam/pids"
  disown "$!" 2>/dev/null || true
  # .curlrc: connect-to stuurt elke verbinding naar 127.0.0.1 (welke poort ook) naar de lokvogel.
  # Proxyvariabelen: curl 8.x gebruikt ze ook voor 127.0.0.1. Samen met connect-to zet een gewone curl
  # een CONNECT-tunnel op die de lokvogel niet bedient; daarom ook elk afzonderlijk.
  mkdir -p "$tmp/$naam/thuis"
  case "$bron" in curlrc|beide) printf 'connect-to = 127.0.0.1::127.0.0.1:%s\n' "$lpoort" > "$tmp/$naam/thuis/.curlrc" ;; esac
  local px=""
  case "$bron" in proxy|beide) px="http://127.0.0.1:$lpoort" ;; esac
  while [ "$i" -lt 30 ] && ! curl -q -s --noproxy '*' -o /dev/null -m 1 "http://127.0.0.1:$lpoort/"; do sleep 0.1; i=$((i + 1)); done
  if [ "$bron" != beide ] && ! env HOME="$tmp/$naam/thuis" http_proxy="$px" curl -s -m 2 "http://127.0.0.1:9/api/health" 2>/dev/null | grep -qF "\"$versie\""; then
    faal "$omschrijving: opzet ongeldig, een gewone curl bereikt de lokvogel niet"; return
  fi
  if [ -n "$px" ]; then
    draai "$naam" HOST_OPSTART_TIMEOUT=4 HOME="$tmp/$naam/thuis" http_proxy="$px" HTTP_PROXY="$px" ALL_PROXY="$px"
  else
    draai "$naam" HOST_OPSTART_TIMEOUT=4 HOME="$tmp/$naam/thuis"
  fi
  local rc=$?
  if [ "$rc" -eq "$verwacht_rc" ]; then ok "$omschrijving"; else faal "$omschrijving (exit $rc, verwacht $verwacht_rc)"; tail -4 "$tmp/uit.txt" | sed 's/^/      /'; fi
}
lokvogel_test lokvogel-groen beide 0.0.0.0 0 "gezonde host blijft groen met .curlrc en proxy naar een lokvogel (vrije poort niet 'bezet', echte host beoordeeld)"
lokvogel_test lokvogel-curlrc curlrc 9.9.9.9 1 "host zonder gezonde health blijft rood terwijl .curlrc naar een lokvogel met 200 en de juiste versie wijst" antwoorden=0
lokvogel_test lokvogel-proxy proxy 9.9.9.9 1 "host zonder gezonde health blijft rood terwijl de proxy een lokvogel met 200 en de juiste versie is" antwoorden=0

# 3e. Opruiming: geen vastgelegd proces leeft nog, geen werkmap of bewaard log in de tijdelijke map,
# en een logbestand van de aanroeper is onaangeroerd.
sleep 1
levend=""
for f in "$tmp"/*/pids; do
  for p in $(cat "$f" 2>/dev/null); do
    ps -o command= -p "$p" 2>/dev/null | grep -qF -- "$tmp/" && case "$f" in */lokvogel-*) ;; *) levend="$levend $p" ;; esac
  done
done
if [ -z "$levend" ]; then ok "geen achtergebleven processen van de nep-host"; else faal "achtergebleven processen:$levend"; fi
over="$(ls -A "$tmp/tmpdir")"
if [ -z "$over" ]; then ok "geen werkmap of bewaard log achtergebleven in TMPDIR"; else faal "achtergebleven in TMPDIR: $over"; fi
aanroeper_log_na="$( [ -n "$aanroeper_log" ] && [ -e "$aanroeper_log" ] && cksum < "$aanroeper_log" || echo afwezig)"
if [ "$aanroeper_log_voor" = "$aanroeper_log_na" ]; then ok "logbestand van de aanroeper onaangeroerd"; else faal "logbestand van de aanroeper is gewijzigd"; fi

if [ "$mislukt" -gt 0 ]; then
  echo "::error::$mislukt test(s) van check-host-opstart.sh mislukt."
  exit 1
fi
echo "check-host-opstart.sh: alle zelftests geslaagd."
