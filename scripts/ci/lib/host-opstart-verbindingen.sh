# shellcheck shell=bash
# host-opstart-verbindingen.sh (#2015) — gesourced door scripts/ci/check-host-opstart.sh.
#
# Controleert de EFFECTIEVE bestemmingen van POSTGRES_CONNECTION_STRING en AzureWebJobsStorage
# voordat de Functions-host start. Geen tekstfragmenten zoeken ("staat er ergens localhost in?"),
# maar elke reeks ontleden zoals de client hem leest en alles weigeren wat dubbelzinnig is.
#
# Ontleedregels (beide reeksen), afgeleid van DbConnectionStringBuilder/Npgsql en de Azure
# Storage-parser: segmenten gescheiden door ';', sleutel tot de eerste '=', sleutels
# hoofdletterongevoelig en zonder omringende witruimte. Om de interpretatie eenduidig te houden
# weigeren we: aanhalingstekens (een waarde tussen quotes mag ';' bevatten), regeleinden, een
# segment zonder '=', een sleutel met andere tekens dan letters/cijfers/spatie, en dubbele sleutels
# (Npgsql laat bij een dubbele sleutel stil de LAATSTE winnen: `Host=localhost;Server=elders`).
#
# Postgres: precies één van Host/Server (de enige twee sleutelnamen van Npgsql 10 voor de host),
#   waarde exact localhost, 127.0.0.1, ::1 of [::1]; geen lijst (`a,b`), geen host:poort, geen
#   socketpad; Port, indien aanwezig, een getal. De URI-vorm (postgres://…, die de app via
#   PostgresConnectionStringNormalizer ook accepteert) wordt geweigerd: één vorm, één ontleding.
# Storage: alleen (a) exact `UseDevelopmentStorage=true` zonder andere sleutel (dus ook zonder
#   DevelopmentStorageProxyUri), of (b) BlobEndpoint, QueueEndpoint en TableEndpoint alle drie
#   expliciet, elk een http(s)-URL met loopback-host. Toegestaan daarnaast: AccountName,
#   AccountKey, FileEndpoint (ook loopback). Geweigerd: EndpointSuffix, SharedAccessSignature en
#   elke andere sleutel (secundaire eindpunten e.d.). DefaultEndpointsProtocol laat de SDK ontbrekende
#   eindpunten afleiden van AccountName + core.windows.net; die sleutel mag daarom alleen als ook
#   FileEndpoint expliciet op loopback staat, zodat er geen afgeleid eindpunt overblijft.
#
# Meldingen noemen hooguit een sleutelnaam, nooit een waarde. Draagbaarheid (#1155): bash 3.2 en 5.

hv_klein() { printf '%s' "$1" | tr '[:upper:]' '[:lower:]'; }
hv_trim() {
  local s="$1"
  s="${s#"${s%%[![:space:]]*}"}"
  s="${s%"${s##*[![:space:]]}"}"
  printf '%s' "$s"
}

# Ontleedt een reeks naar regels "sleutel<TAB>waarde" (sleutel in kleine letters, zonder spaties).
# Exit 2 + melding op stderr bij alles wat dubbelzinnig is.
hv_ontleed() {
  local naam="$1" reeks="$2" segment sleutel waarde gezien="|" tab
  tab="$(printf '\t')"
  case "$reeks" in
    *'"'*|*"'"*) echo "$naam bevat aanhalingstekens: geweigerd (dubbelzinnige ontleding)." >&2; return 2 ;;
    *$'\n'*|*$'\r'*|*"$tab"*) echo "$naam bevat een regeleinde of tab: geweigerd." >&2; return 2 ;;
  esac
  while IFS= read -r segment; do
    segment="$(hv_trim "$segment")"
    [ -z "$segment" ] && continue
    case "$segment" in
      *=*) ;;
      *) echo "$naam bevat een segment zonder '=': geweigerd." >&2; return 2 ;;
    esac
    sleutel="$(hv_trim "${segment%%=*}")"
    waarde="$(hv_trim "${segment#*=}")"
    case "$sleutel" in
      ''|[!A-Za-z]*|*[!A-Za-z0-9\ ]*) echo "$naam bevat een ongeldige sleutelnaam: geweigerd." >&2; return 2 ;;
    esac
    sleutel="$(hv_klein "$sleutel" | tr -d ' ')"
    case "$gezien" in
      *"|$sleutel|"*) echo "$naam bevat de sleutel '$sleutel' meer dan eens: geweigerd." >&2; return 2 ;;
    esac
    gezien="$gezien$sleutel|"
    printf '%s\t%s\n' "$sleutel" "$waarde"
  done <<EOF
$(printf '%s' "$reeks" | tr ';' '\n')
EOF
}

# Waarde van een sleutel uit de ontlede regels; leeg als de sleutel ontbreekt.
hv_waarde() { printf '%s\n' "$1" | awk -F '\t' -v k="$2" '$1 == k { sub(/^[^\t]*\t/, ""); print; exit }'; }
hv_heeft() { printf '%s\n' "$1" | awk -F '\t' -v k="$2" '$1 == k { gevonden = 1 } END { exit gevonden ? 0 : 1 }'; }

hv_is_loopback_host() {
  case "$(hv_klein "$1")" in
    localhost|127.0.0.1|::1|'[::1]') return 0 ;;
  esac
  return 1
}

hv_is_poort() {
  case "$1" in ''|*[!0-9]*) return 1 ;; esac
  [ "${#1}" -le 5 ] && [ "$1" -ge 1 ] && [ "$1" -le 65535 ]
}

# Een http(s)-URL waarvan de host loopback is. Weigert userinfo en alle tekens buiten
# [A-Za-z0-9.:[]-] in het authority-deel (dus ook '?', '#', '\', '@', '%').
hv_is_loopback_url() {
  local url="$1" rest authority host poort=""
  case "$(hv_klein "$url")" in http://*|https://*) ;; *) return 1 ;; esac
  rest="${url#*://}"
  authority="${rest%%/*}"
  case "$authority" in ''|*[!A-Za-z0-9.:\[\]-]*) return 1 ;; esac
  case "$authority" in
    \[*)
      host="${authority%%]*}]"
      poort="${authority#"$host"}"
      case "$poort" in '') ;; :*) poort="${poort#:}"; hv_is_poort "$poort" || return 1 ;; *) return 1 ;; esac
      ;;
    *:*:*) return 1 ;;
    *:*) host="${authority%%:*}"; poort="${authority#*:}"; hv_is_poort "$poort" || return 1 ;;
    *) host="$authority" ;;
  esac
  hv_is_loopback_host "$host"
}

valideer_postgres_reeks() {
  local reeks="$1" paren aantal host poort
  case "$(hv_klein "$(hv_trim "$reeks")")" in
    *://*) echo "POSTGRES_CONNECTION_STRING in URI-vorm wordt niet geaccepteerd: gebruik Host=…;Port=…; (één vorm, één ontleding)." >&2; return 2 ;;
  esac
  paren="$(hv_ontleed POSTGRES_CONNECTION_STRING "$reeks")" || return 2
  aantal="$(printf '%s\n' "$paren" | awk -F '\t' '$1 == "host" || $1 == "server"' | grep -c . || true)"
  if [ "$aantal" -ne 1 ]; then
    echo "POSTGRES_CONNECTION_STRING moet precies één Host/Server-sleutel hebben (gevonden: $aantal): geweigerd." >&2
    return 2
  fi
  host="$(hv_waarde "$paren" host)"
  [ -n "$host" ] || host="$(hv_waarde "$paren" server)"
  if ! hv_is_loopback_host "$host"; then
    echo "POSTGRES_CONNECTION_STRING wijst niet naar localhost (alleen localhost, 127.0.0.1, ::1; geen lijst, poort of socketpad in Host): geweigerd." >&2
    return 2
  fi
  if hv_heeft "$paren" port; then
    poort="$(hv_waarde "$paren" port)"
    hv_is_poort "$poort" || { echo "POSTGRES_CONNECTION_STRING: Port is geen geldig poortnummer: geweigerd." >&2; return 2; }
  fi
  return 0
}

# Zet STORAGE_VORM op 'kort' (UseDevelopmentStorage) of 'expliciet'.
valideer_storage_reeks() {
  local reeks="$1" paren sleutels sleutel eindpunt
  STORAGE_VORM=""
  paren="$(hv_ontleed AzureWebJobsStorage "$reeks")" || return 2
  sleutels="$(printf '%s\n' "$paren" | awk -F '\t' 'NF { print $1 }' | tr '\n' ' ')"
  if hv_heeft "$paren" usedevelopmentstorage; then
    if [ "$sleutels" != "usedevelopmentstorage " ] || [ "$(hv_klein "$(hv_waarde "$paren" usedevelopmentstorage)")" != "true" ]; then
      echo "AzureWebJobsStorage: UseDevelopmentStorage alleen als exact 'UseDevelopmentStorage=true' zonder andere sleutel (ook geen DevelopmentStorageProxyUri): geweigerd." >&2
      return 2
    fi
    STORAGE_VORM="kort"
    return 0
  fi
  for sleutel in $sleutels; do
    case "$sleutel" in
      accountname|accountkey|defaultendpointsprotocol|blobendpoint|queueendpoint|tableendpoint|fileendpoint) ;;
      endpointsuffix|sharedaccesssignature)
        echo "AzureWebJobsStorage bevat '$sleutel': geweigerd (alleen expliciete loopback-eindpunten met accountsleutel)." >&2; return 2 ;;
      *) echo "AzureWebJobsStorage bevat de niet-toegestane sleutel '$sleutel': geweigerd." >&2; return 2 ;;
    esac
  done
  for eindpunt in blobendpoint queueendpoint tableendpoint; do
    if ! hv_heeft "$paren" "$eindpunt"; then
      echo "AzureWebJobsStorage mist '$eindpunt': alle drie (blob, queue, table) moeten expliciet op loopback staan: geweigerd." >&2
      return 2
    fi
  done
  for eindpunt in blobendpoint queueendpoint tableendpoint fileendpoint; do
    hv_heeft "$paren" "$eindpunt" || continue
    if ! hv_is_loopback_url "$(hv_waarde "$paren" "$eindpunt")"; then
      echo "AzureWebJobsStorage: '$eindpunt' is geen http(s)-URL op loopback (localhost, 127.0.0.1, [::1]): geweigerd." >&2
      return 2
    fi
  done
  if hv_heeft "$paren" defaultendpointsprotocol && ! hv_heeft "$paren" fileendpoint; then
    echo "AzureWebJobsStorage: met DefaultEndpointsProtocol leidt de SDK het file-eindpunt af van AccountName (core.windows.net); laat DefaultEndpointsProtocol weg of geef FileEndpoint op loopback: geweigerd." >&2
    return 2
  fi
  STORAGE_VORM="expliciet"
  return 0
}
