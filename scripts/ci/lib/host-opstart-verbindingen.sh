# shellcheck shell=bash
# host-opstart-verbindingen.sh (#2015) — gesourced door scripts/ci/check-host-opstart.sh.
#
# De hostcontrole VALIDEERT geen verbindingsreeksen van de aanroeper meer: een parser in shell en de
# Storage-SDK's verschillen in sleutelherkenning en in het afleiden van standaardeindpunten (Codex,
# reviewronde 2). In plaats daarvan bouwt dit bestand één canonieke reeks per dienst uit losse,
# per tekenklasse gevalideerde onderdelen, met een letterlijk loopbackadres. Geen invoer kan een
# scheidingsteken (';', '=', quote, witruimte) of een tweede sleutel binnensmokkelen.
#
#   Postgres  Host=127.0.0.1;Port=<poort>;Database=<naam>;Username=<naam>;Password=<wachtwoord>
#   Storage   expliciet: AccountName=devstoreaccount1;AccountKey=<sleutel>;Blob/Queue/TableEndpoint=
#             http://127.0.0.1:<poort>/devstoreaccount1 (geen DefaultEndpointsProtocol, dus geen
#             afgeleide eindpunten); kort: UseDevelopmentStorage=true, alleen voor de standaardpoorten.
#
# De vorm staat vast in host-opstart-canoniek.verwacht.txt (naast dit bestand): de zelftest eist dat
# `check-host-opstart.sh --toon-canoniek` exact dat bestand oplevert, en
# FunctionApp.Postgres.Tests/HostOpstartCanoniekeBestemmingenTests.cs bouwt uit datzelfde bestand de
# echte clients (Npgsql via PostgresDatabaseConfig, QueueClient/TableClient via OpslagVerbinding) en
# eist 127.0.0.1 met de verwachte poort per dienst. Wie de vorm wijzigt, moet dus beide laten slagen.
#
# Meldingen noemen nooit een waarde. Draagbaarheid (#1155): bash 3.2 en bash 5.

HV_AZURITE_ACCOUNT="devstoreaccount1"

# Normaliseert een poort naar zijn decimale waarde (05432 -> 5432) en print die; exit 1 als het geen
# poort is. ELKE vergelijking (gereserveerde poorten) en ELKE verbinding gebruikt de genormaliseerde
# waarde: een client leest `Port=05432` als 5432, dus een tekstvergelijking op de ruwe invoer zou de
# weigering van de gedeelde standaardpoort omzeilen.
hv_norm_poort() {
  case "$1" in ''|*[!0-9]*) return 1 ;; esac
  [ "${#1}" -le 10 ] || return 1
  local n=$((10#$1))
  [ "$n" -ge 1 ] && [ "$n" -le 65535 ] || return 1
  printf '%s' "$n"
}
hv_is_poort() { hv_norm_poort "$1" >/dev/null; }

# Database- en gebruikersnaam: een eenvoudige identifier, zonder quoting in elke vorm.
hv_is_naam() {
  case "$1" in ''|[!A-Za-z_]*|*[!A-Za-z0-9_]*) return 1 ;; esac
  [ "${#1}" -le 63 ]
}

# Wachtwoord: alleen tekens die in een connectiestring nooit quoting vragen (geen ';', '=', quotes,
# witruimte of komma). `openssl rand -hex 16` voldoet.
hv_is_wachtwoord() {
  case "$1" in ''|*[!A-Za-z0-9._~+/-]*) return 1 ;; esac
  [ "${#1}" -le 128 ]
}

# Accountsleutel: base64-alfabet, padding alleen aan het eind, lengte een veelvoud van 4.
hv_is_sleutel() {
  local kern="${1%%=*}" staart="${1#"${1%%=*}"}"
  case "$kern" in ''|*[!A-Za-z0-9+/]*) return 1 ;; esac
  case "$staart" in ''|'='|'==') ;; *) return 1 ;; esac
  [ $(( ${#1} % 4 )) -eq 0 ] && [ "${#1}" -le 512 ]
}

# bouw_postgres_reeks <poort> <database> <gebruiker> <wachtwoord>
bouw_postgres_reeks() {
  printf 'Host=127.0.0.1;Port=%s;Database=%s;Username=%s;Password=%s' "$1" "$2" "$3" "$4"
}

# bouw_storage_reeks <blobpoort> <queuepoort> <tablepoort> [<sleutel>]
# Zonder sleutel en op de standaardpoorten: de korte ontwikkelvorm.
bouw_storage_reeks() {
  if [ -z "${4:-}" ]; then
    printf 'UseDevelopmentStorage=true'
    return 0
  fi
  local a="$HV_AZURITE_ACCOUNT"
  printf 'AccountName=%s;AccountKey=%s;BlobEndpoint=http://127.0.0.1:%s/%s;QueueEndpoint=http://127.0.0.1:%s/%s;TableEndpoint=http://127.0.0.1:%s/%s' \
    "$a" "$4" "$1" "$a" "$2" "$a" "$3" "$a"
}

# De canonieke vorm met vaste voorbeeldwaarden en plaatshouders voor geheimen (nooit echte waarden).
toon_canoniek() {
  printf 'postgres\t%s\n' "$(bouw_postgres_reeks 55532 sportlink_hostcheck ci_postgres wegwerpwachtwoord-niet-geheim)"
  printf 'storage-expliciet\t%s\n' "$(bouw_storage_reeks 21000 21001 21002 dGVzdA==)"
  printf 'storage-kort\t%s\n' "$(bouw_storage_reeks 10000 10001 10002)"
}

hv_waar() { [ "$(printf '%s' "${1:-}" | tr '[:upper:]' '[:lower:]')" = "true" ]; }

# Leest de losse onderdelen uit de omgeving, valideert ze en zet PG_REEKS, STORAGE_REEKS en
# STORAGE_VORM ('kort' of 'expliciet'). Exit 2 + melding op stderr bij een weigering.
#   HOST_OPSTART_PG_POORT, HOST_OPSTART_PG_DATABASE, HOST_OPSTART_PG_GEBRUIKER, HOST_OPSTART_PG_WACHTWOORD
#   HOST_OPSTART_AZURITE_BLOB_POORT/_QUEUE_POORT/_TABLE_POORT (alle drie of geen: dan 10000-10002)
#   HOST_OPSTART_AZURITE_SLEUTEL (verplicht buiten de standaardpoorten)
# De standaardpoorten (Postgres 5432, Azurite 10000-10002) zijn op een ontwikkelmachine die van de
# gedeelde debugomgeving; ze mogen alleen onder GitHub Actions (eigen services van de job) of met
# HOST_OPSTART_STANDAARD_POSTGRES_IS_EIGEN=true resp. HOST_OPSTART_STANDAARD_AZURITE_IS_EIGEN=true.
lees_bestemmingen() {
  local m="::error::" actions=0 pg_poort blob queue table sleutel p
  [ "${GITHUB_ACTIONS:-}" = "true" ] && actions=1
  if [ -n "${POSTGRES_CONNECTION_STRING:-}" ] || [ -n "${AzureWebJobsStorage:-}" ]; then
    echo "${m}POSTGRES_CONNECTION_STRING/AzureWebJobsStorage van de aanroeper worden niet meer geaccepteerd: de controle bouwt ze zelf uit HOST_OPSTART_PG_POORT/_DATABASE/_GEBRUIKER/_WACHTWOORD en HOST_OPSTART_AZURITE_BLOB_POORT/_QUEUE_POORT/_TABLE_POORT/_SLEUTEL. Haal ze uit de omgeving (env -u): geweigerd." >&2
    return 2
  fi
  pg_poort="$(hv_norm_poort "${HOST_OPSTART_PG_POORT:-}")" || { echo "${m}HOST_OPSTART_PG_POORT ontbreekt of is geen poortnummer: geweigerd." >&2; return 2; }
  hv_is_naam "${HOST_OPSTART_PG_DATABASE:-}" || { echo "${m}HOST_OPSTART_PG_DATABASE ontbreekt of bevat andere tekens dan [A-Za-z0-9_]: geweigerd." >&2; return 2; }
  hv_is_naam "${HOST_OPSTART_PG_GEBRUIKER:-}" || { echo "${m}HOST_OPSTART_PG_GEBRUIKER ontbreekt of bevat andere tekens dan [A-Za-z0-9_]: geweigerd." >&2; return 2; }
  hv_is_wachtwoord "${HOST_OPSTART_PG_WACHTWOORD:-}" || { echo "${m}HOST_OPSTART_PG_WACHTWOORD ontbreekt of bevat andere tekens dan [A-Za-z0-9._~+/-]: geweigerd." >&2; return 2; }
  if [ "$pg_poort" = "5432" ] && [ "$actions" -eq 0 ] && ! hv_waar "${HOST_OPSTART_STANDAARD_POSTGRES_IS_EIGEN:-}"; then
    echo "${m}HOST_OPSTART_PG_POORT=5432 is op een ontwikkelmachine de gedeelde database. Gebruik een eigen wegwerpcontainer op een andere poort, of zet HOST_OPSTART_STANDAARD_POSTGRES_IS_EIGEN=true als die database van jou alleen is: geweigerd." >&2
    return 2
  fi
  PG_REEKS="$(bouw_postgres_reeks "$pg_poort" "$HOST_OPSTART_PG_DATABASE" "$HOST_OPSTART_PG_GEBRUIKER" "$HOST_OPSTART_PG_WACHTWOORD")"

  blob="${HOST_OPSTART_AZURITE_BLOB_POORT:-}"; queue="${HOST_OPSTART_AZURITE_QUEUE_POORT:-}"; table="${HOST_OPSTART_AZURITE_TABLE_POORT:-}"
  sleutel="${HOST_OPSTART_AZURITE_SLEUTEL:-}"
  if [ -z "$blob$queue$table" ]; then
    blob=10000; queue=10001; table=10002
  fi
  blob="$(hv_norm_poort "$blob")" && queue="$(hv_norm_poort "$queue")" && table="$(hv_norm_poort "$table")" || blob=""
  for p in "$blob" "$queue" "$table"; do
    hv_is_poort "$p" || { echo "${m}HOST_OPSTART_AZURITE_BLOB_POORT/_QUEUE_POORT/_TABLE_POORT: geef alle drie als poortnummer, of geen: geweigerd." >&2; return 2; }
    case "$p" in 10000|10001|10002)
      if [ "$actions" -eq 0 ] && ! hv_waar "${HOST_OPSTART_STANDAARD_AZURITE_IS_EIGEN:-}"; then
        echo "${m}Azurite-standaardpoort $p is op een ontwikkelmachine de gedeelde emulator (de queue-listener zou berichten uit de gedeelde wachtrij afhandelen). Geef eigen poorten in HOST_OPSTART_AZURITE_BLOB_POORT/_QUEUE_POORT/_TABLE_POORT, of zet HOST_OPSTART_STANDAARD_AZURITE_IS_EIGEN=true als die Azurite van jou alleen is: geweigerd." >&2
        return 2
      fi ;;
    esac
  done
  if [ "$blob $queue $table" = "10000 10001 10002" ] && [ -z "$sleutel" ]; then
    STORAGE_VORM="kort"
    STORAGE_REEKS="$(bouw_storage_reeks "$blob" "$queue" "$table")"
    return 0
  fi
  hv_is_sleutel "$sleutel" || { echo "${m}HOST_OPSTART_AZURITE_SLEUTEL ontbreekt of is geen base64 (nodig voor eigen Azurite-poorten): geweigerd." >&2; return 2; }
  STORAGE_VORM="expliciet"
  STORAGE_REEKS="$(bouw_storage_reeks "$blob" "$queue" "$table" "$sleutel")"
  return 0
}
