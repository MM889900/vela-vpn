#!/usr/bin/env bash
# Vela Lite: keep backups outside the checkout and web root.
set -euo pipefail
umask 077
cd -- "$(dirname -- "$0")"
[[ $EUID == 0 && -f .env && ! -L .env ]] || { echo 'Requires root and an existing platform/.env' >&2; exit 1; }
out=/var/backups/vela
[[ ! -L $out ]]
install -d -m 700 "$out"
exec 9>"$out/backup.lock"
flock -n 9 || exit 2
dc=(docker compose -f compose.yaml -f compose.lite.yaml)
case ${1:-run} in
  run)
    stamp=$(date -u +%Y%m%dT%H%M%SZ)
    tmp=$(mktemp -d "$out/.partial.XXXXXX")
    trap 'rm -rf -- "$tmp"' EXIT
    "${dc[@]}" exec -T db sh -ec 'MYSQL_PWD="$MYSQL_PASSWORD" exec mysqldump --single-transaction --quick --hex-blob --no-tablespaces --set-gtid-purged=OFF -u"$MYSQL_USER" "$MYSQL_DATABASE"' | gzip -1 > "$tmp/vela.sql.gz"
    gzip -t "$tmp/vela.sql.gz"
    gzip -dc "$tmp/vela.sql.gz" | grep -F 'CREATE TABLE `Member`' >/dev/null
    install -m 600 .env "$tmp/site.env"
    (cd "$tmp"; sha256sum site.env vela.sql.gz > SHA256SUMS)
    mv -T "$tmp" "$out/$stamp"
    trap - EXIT
    echo "Backup: $out/$stamp"
    find "$out" -mindepth 1 -maxdepth 1 -type d -name '20??????T??????Z' -mtime +14 -exec rm -rf -- {} +
    ;;
  schedule)
    [[ $PWD =~ ^/[A-Za-z0-9._/-]+$ ]]
    printf '23 3 * * * root /bin/bash %s/backup.sh run\n' "$PWD" > /etc/cron.d/vela-backup
    chmod 644 /etc/cron.d/vela-backup
    systemctl is-active --quiet cron || { echo 'cron is not running' >&2; exit 1; }
    echo 'Scheduled daily at 03:23 server time'
    ;;
  *) exit 2;;
esac
