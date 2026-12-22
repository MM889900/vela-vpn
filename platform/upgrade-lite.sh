#!/usr/bin/env bash
# For an existing Lite installation. This release adds nullable or defaulted fields only.
set -euo pipefail
cd -- "$(dirname -- "$0")"
[[ $EUID == 0 && -s .env && ! -L .env ]]
exec 8>/run/lock/vela-upgrade.lock
flock -n 8
dc=(docker compose -f compose.yaml -f compose.lite.yaml)
"${dc[@]}" config -q
domain=$(sed -n 's|^SITE_URL=https://||p' .env)
[[ "$domain" =~ ^[a-zA-Z0-9.-]+$ ]]
probe(){ curl --noproxy '*' --max-time 8 --resolve "$domain:443:127.0.0.1" -fsS "https://$domain/api/public" | grep '"plans"' >/dev/null; }
probe
web=$("${dc[@]}" ps -q web)
old=$(docker inspect --format '{{.Image}}' "$web")
docker tag "$old" vela-web:before-rc1
export COMPOSE_PARALLEL_LIMIT=1
"${dc[@]}" build init
"${dc[@]}" build web
fallback(){
 trap - ERR
 echo 'Upgrade interrupted. Attempting to restore previous web image. Database and volumes are retained.' >&2
 docker tag vela-web:before-rc1 vela-web:latest
 "${dc[@]}" up -d --no-deps --no-build --force-recreate web
 exit 1
}
trap fallback ERR
"${dc[@]}" stop web
bash backup.sh run
"${dc[@]}" run --no-deps --rm init ./node_modules/.bin/prisma migrate deploy
"${dc[@]}" up -d --no-deps --no-build --force-recreate web
for i in {1..30}; do
 if probe 2>/dev/null && curl --noproxy '*' --max-time 8 --resolve "$domain:443:127.0.0.1" -fsS "https://$domain/api/public" | grep '"methods"' >/dev/null; then
    trap - ERR
    echo 'Vela RC1 HTTPS OK'
    exit 0
 fi
 sleep 4
done
fallback
