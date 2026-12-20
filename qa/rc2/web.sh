#!/bin/bash
set -Eeuo pipefail
trap 'echo "STOP line $LINENO (status $?)" >&2' ERR
exec 8>/run/lock/vela-upgrade.lock
flock -n 8
umask 077
root=$(cd "$(dirname "$0")" && pwd)
cd /opt/vela/platform
exec 9>/run/olvu-download.lock
flock -n 9
dc(){ docker compose -f compose.yaml -f compose.lite.yaml "$@"; }
localget(){ curl -fsS --max-time 90 --resolve ios3.cn:443:127.0.0.1 "https://ios3.cn/$1" -o "$2"; }
b=$(mktemp -d /var/backups/olvu-web.XXXXXXXX)
echo "Web backup $b"
localget api/public "$b/api"
grep -q '"plans"' "$b/api"
old=$(docker inspect -f '{{.Image}}' "$(dc ps -q web)")
tag=$(docker inspect -f '{{.Config.Image}}' "$(dc ps -q web)")
docker tag "$old" "vela-web:before-${b##*/}"
printf '%s\n' "$old" "$tag" > "$b/images"
cp -a pages/index.vue "$b/index.vue"
python3 "$root/site.py" "$b/new"
win=OLVU-Windows-14.exe
apk=OLVU-Android-14.apk
zip=OLVU-Android-14-unsigned.zip
manifest=olvu-update.json
dest=public/downloads
for file in "$win" "$apk" "$manifest";do test ! -e "$dest/$file";done
[[ $(df -Pk . | awk 'END{print $4}') -gt 2500000 ]]
(
 cd "$b"
 for f in "$win" "$zip"; do
 curl -fsSL --retry 2 --max-time 480 --proto '=https' --proto-redir '=https' "https://github.com/MM889900/vela-vpn/releases/download/olvu-build-14/$f" -o "$f"
 done
 sha256sum -c "$root/assets.sha256"
 python3 -m zipfile -e "$zip" .
 test -s unsigned.apk
)
docker build -t olvu-signer:14 - <<'DOCKER'
FROM debian:bookworm-slim
RUN apt-get update && apt-get install -y --no-install-recommends openjdk-17-jre-headless apksigner && rm -rf /var/lib/apt/lists/*
DOCKER
key=/var/lib/olvu-signing
if [[ ! -d $key ]];then
 install -d -m700 "$key"
 openssl rand -hex 32 > "$key/pass"
 touch "$key/initial"
fi
[[ -s $key/pass && $(stat -c %u:%a "$key") == 0:700 ]]
docker run --rm -i --network none -v "$key:/keys" -v "$b:/out" olvu-signer:14 sh -eu <<'SIGN'
umask 077
cd /keys
if test -f initial && ! test -e olvu.p12; then
 keytool -genkeypair -keyalg RSA -keysize 3072 -validity 10000 -alias olvu -dname CN=OLVU -storetype PKCS12 -keystore olvu.p12 -storepass:file pass -keypass:file pass
fi
test -s olvu.p12
rm -f initial
apksigner sign --ks olvu.p12 --ks-key-alias olvu --ks-pass file:pass --key-pass file:pass --out /out/OLVU-Android-14.apk /out/unsigned.apk
apksigner verify --verbose --print-certs /out/OLVU-Android-14.apk
SIGN
(
 cd "$b"
 printf '{"build":14,"windows":"%s","android":"%s"}\n' "$(sha256sum "$win"|cut -d' ' -f1)" "$(sha256sum "$apk"|cut -d' ' -f1)" > "$manifest"
 cat "$manifest"
)
cat > "$b/restore.sh" <<'RESTORE'
#!/bin/bash
set -eu
b=$(cd "$(dirname "$0")" && pwd)
cd /opt/vela/platform
cp -a "$b/index.vue" pages/index.vue
rm -f public/downloads/{OLVU-Windows-14.exe,OLVU-Android-14.apk,olvu-update.json}
docker tag "$(head -1 "$b/images")" "$(tail -1 "$b/images")"
docker compose -f compose.yaml -f compose.lite.yaml up -d --no-build --no-deps web
RESTORE
chmod 700 "$b/restore.sh"
trap 'r=$?; if ((r)); then echo "Restoring web"; bash "$b/restore.sh"; fi' EXIT
umask 022
mkdir -p "$dest"
for f in "$win" "$apk" "$manifest"; do install -m644 "$b/$f" "$dest/$f";done
cat "$b/new" > pages/index.vue
dc build web
dc up -d --no-deps --no-build web
for i in {1..30};do if localget api/public "$b/api2" && grep -q '"plans"' "$b/api2";then break;fi;sleep 2;done
grep -q '"plans"' "$b/api2"
localget '' "$b/home"
for f in "$win" "$apk" "$manifest"; do
 if [[ $f != "$manifest" ]];then grep -Fq "$f" "$b/home";fi
 localget "downloads/$f" "$b/check"
 cmp "$b/$f" "$b/check"
done
trap - EXIT
echo "WEB VERIFIED https://ios3.cn/#download - backup signing directory separately: $key"
echo "Rollback before any later updates: sudo bash $b/restore.sh"
