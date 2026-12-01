#!/usr/bin/env bash
# Bewijst dat naamparen geen schuldmelding geven en een ontbrekende tegenhanger rood maakt.
set -euo pipefail

source_root="$(git rev-parse --show-toplevel)"
fixture="$(mktemp -d)"
trap 'rm -rf "$fixture"' EXIT

export GIT_CONFIG_NOSYSTEM=1
export GIT_CONFIG_GLOBAL=/dev/null
mkdir -p "$fixture"/{scripts/ci,FunctionApp,FunctionApp.Postgres}
cp "$source_root/scripts/ci/check-tier-pariteit.sh" "$fixture/scripts/ci/"
cd "$fixture"
git init --quiet

printf '%s\n' 'Route = "gedeeld"' 'Route = "sync"' '[Function("Gedeeld")]' '[TimerTrigger("0")]' '[Function("Sync")]' '[TimerTrigger("0")]' > FunctionApp/Functies.cs
printf '%s\n' 'Route = "gedeeld"' 'Route = "postgres/sync"' '[Function("Gedeeld")]' '[TimerTrigger("0")]' '[Function("PostgresSync")]' '[TimerTrigger("0")]' > FunctionApp.Postgres/Functies.cs
git add FunctionApp/Functies.cs FunctionApp.Postgres/Functies.cs

manifest="scripts/ci/tier-pariteit-allowlist.txt"
cat > "$manifest" <<'EOF'
route-paar sync postgres/sync Dezelfde functie.
timer-paar Sync PostgresSync Dezelfde taak.
EOF
cp "$manifest" basis.txt

run_guard() {
  bash scripts/ci/check-tier-pariteit.sh > guard.log 2>&1
}

vereis_regel() {
  if ! grep -Fq "$1" guard.log; then
    cat guard.log
    echo "FAIL — uitvoer bevat niet: $1"
    exit 1
  fi
}

verwacht_rood() {
  if run_guard; then
    cat guard.log
    echo "FAIL — guard accepteert afwijking: $1"
    exit 1
  fi
  vereis_regel "$1"
}

verwacht_groen() {
  if ! run_guard; then
    cat guard.log
    exit 1
  fi
}

verwacht_groen
vereis_regel 'Gecontroleerde naamparen: 2.'
if grep -Fq '::notice::' guard.log; then
  cat guard.log
  echo 'FAIL — bekende naamparen geven een notice.'
  exit 1
fi

printf '%s\n' 'Route = "alleen-pg"' >> FunctionApp.Postgres/Functies.cs
verwacht_rood "Route 'alleen-pg' bestaat alleen op de Postgres-tier."
printf '%s\n' 'alleen-postgres alleen-pg Tegenhanger staat nog open.' >> "$manifest"
verwacht_groen
vereis_regel '::notice::1 route- of timeruitzondering(en)'

cat basis.txt >> "$manifest"
verwacht_rood 'Gebruik een gemotiveerde uitzondering of een uniek, gemotiveerd naampaar'

cp basis.txt "$manifest"
printf '%s\n' 'alleen-postgres alleen-pg Tegenhanger staat nog open.' >> "$manifest"
printf '%s\n' 'Route = "sync"' >> FunctionApp.Postgres/Functies.cs
verwacht_rood 'Ongeldig of verouderd route-paar: sync / postgres/sync.'

# Laat de gemeenschappelijke timer bestaan, terwijl de gemapte tegenhanger verdwijnt.
printf '%s\n' 'Route = "gedeeld"' 'Route = "postgres/sync"' '[Function("Gedeeld")]' '[TimerTrigger("0")]' > FunctionApp.Postgres/Functies.cs
cp basis.txt "$manifest"
verwacht_rood 'Ongeldig of verouderd timer-paar: Sync / PostgresSync.'

echo 'OK — naamparen zonder notice, gemotiveerde schuld en afwijzing van echte afwijkingen getest.'
