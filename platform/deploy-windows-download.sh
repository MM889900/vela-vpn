#!/usr/bin/env bash
set -Eeuo pipefail
cd /opt/vela/platform
[[ $# == 2 ]] || { echo "Usage: bash deploy-windows-download.sh /path/Vela-Setup.exe SHA256"; exit 2; }
src=$(realpath "$1")
hash="${2,,}"
[[ "$hash" =~ ^[0-9a-f]{64}$ ]] && [[ -f "$src" ]]
printf '%s  %s\n' "$hash" "$src" | sha256sum -c -
[[ "$(head -c 2 "$src")" == MZ ]]
dc=(docker compose -f compose.yaml -f compose.lite.yaml)
edge=$("${dc[@]}" ps -q edge)
web=$("${dc[@]}" ps -q web)
[[ -n "$edge" && -n "$web" && -f .env && -f Caddyfile ]]
grep -Fq 'reverse_proxy web:3000' Caddyfile
backup=$(mktemp -d /root/vela-download-backup.XXXXXX)
cp -p .env Caddyfile compose.yaml "$backup/"
chmod 700 "$backup"
mkdir -p downloads
if [[ -f downloads/Vela-Setup.exe ]]; then cp -p downloads/Vela-Setup.exe "$backup/"; fi
rollback() {
  cp -p "$backup/.env" .env
  cat "$backup/Caddyfile" > Caddyfile
  cp -p "$backup/compose.yaml" compose.yaml
  if [[ -f "$backup/Vela-Setup.exe" ]]; then cp -p "$backup/Vela-Setup.exe" downloads/; else rm -f downloads/Vela-Setup.exe; fi
  "${dc[@]}" up -d --no-deps --no-build edge || true
  "${dc[@]}" exec -T edge caddy reload --config /etc/caddy/Caddyfile || true
  "${dc[@]}" up -d --no-deps --no-build web || true
  echo "Rollback attempted; backup: $backup"
}
trap rollback ERR
install -m 0644 "$src" downloads/Vela-Setup.exe.new
mv downloads/Vela-Setup.exe.new downloads/Vela-Setup.exe
# Serve the binary from the existing edge container, without rebuilding Nuxt.
python3 - <<'PYM'
from pathlib import Path
p=Path("compose.yaml")
s=p.read_text()
anchor="      - ./Caddyfile:/etc/caddy/Caddyfile:ro"
mount="      - ./downloads:/srv/vela-downloads:ro"
assert s.count(anchor)==1
if mount not in s: p.write_text(s.replace(anchor,anchor+"\n"+mount))
PYM
python3 - <<'PY'
from pathlib import Path
p=Path('Caddyfile')
s=p.read_text()
if 'handle /downloads/Vela-Setup.exe' not in s:
    s=s.replace('\treverse_proxy web:3000', '\thandle /downloads/Vela-Setup.exe {\n\t\troot * /srv/vela-downloads\n\t\trewrite * /Vela-Setup.exe\n\t\theader Content-Disposition "attachment; filename=Vela-Setup.exe"\n\t\tfile_server\n\t}\n\treverse_proxy web:3000',1)
    p.write_text(s)
p=Path('.env')
s=p.read_text()
s='\n'.join(x for x in s.splitlines() if not x.startswith('NUXT_PUBLIC_WINDOWS_URL='))
p.write_text(s+'\nNUXT_PUBLIC_WINDOWS_URL=/downloads/Vela-Setup.exe\n')
PY
"${dc[@]}" config -q
"${dc[@]}" run --rm --no-deps --entrypoint caddy edge validate --config /etc/caddy/Caddyfile
"${dc[@]}" up -d --no-deps --no-build edge
"${dc[@]}" exec -T edge caddy validate --config /etc/caddy/Caddyfile
"${dc[@]}" exec -T edge caddy reload --config /etc/caddy/Caddyfile
"${dc[@]}" up -d --no-deps --no-build web
tmp=$(mktemp)
curl --fail --silent --show-error --retry 10 --retry-all-errors https://ios3.cn/downloads/Vela-Setup.exe -o "$tmp"
printf '%s  %s\n' "$hash" "$tmp" | sha256sum -c -
rm -f "$tmp"
echo "Download verified. Backup: $backup"
