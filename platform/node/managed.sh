#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
[[ $(uname -m) == x86_64 && $EUID == 0 && ! -e /opt/vela/platform ]] || { echo 'Use a dedicated Linux x86_64 gateway'; exit 1; }
if [[ ${1:-} == --upgrade ]]; then
 test -s /etc/vela-agent/env
 test -s /etc/vela-agent/transport.json
 systemctl is-active --quiet vela-agent
 b=$(mktemp -d /var/backups/olvu-agent.XXXXXXXX)
 cp -a /etc/vela-agent/{agent.py,multiprotocol.py} "$b/"
 echo "Backup $b"
 restore(){ trap - ERR; cp -a "$b/"*.py /etc/vela-agent/; systemctl restart vela-agent; exit 1; }
 trap restore ERR
 install -m700 agent.py multiprotocol.py /etc/vela-agent/
 cp -a /etc/systemd/system/vela-agent.service "$b/" 2>/dev/null || true
 sed -i '/wg-quick/d' /etc/systemd/system/vela-agent.service
 systemctl daemon-reload
 systemctl restart vela-agent
 sleep 20
 systemctl is-active --quiet vela-agent
 test -f /run/vela-agent/synced
 trap - ERR
 echo 'Agent sync confirmed (VLESS/Shadowsocks, no WireGuard)'
 exit
fi
[[ ! -e /etc/vela-agent && ! -e /var/lib/vela-agent ]]
host=$3
curl -fsSL --proto '=https' --proto-redir '=https' --max-time 240 -o core.zip https://github.com/MM889900/vela-vpn/releases/download/olvu-v3.0.0-rc.1/OLVU-Agent-2.1.0-rc1-linux-amd64.zip
echo '80e6a7f53295941fba1c2e7352ae2dc81e5f8a58df62e181fc50def70296f030  core.zip' | sha256sum -c -
python3 - "$host" "$4" "$5" <<'PY'
import socket,ssl,sys,zipfile
with zipfile.ZipFile('core.zip') as z:
 for name in ('olvu-usage','olvu-core','COPYING','GPL-3.txt'):z.extract(name)
ctx=ssl.create_default_context()
ctx.minimum_version=ssl.TLSVersion.TLSv1_3
with socket.create_connection((sys.argv[1],443),10) as s,ctx.wrap_socket(s,server_hostname=sys.argv[1]) as t:print(t.version())
for port,kind in [(sys.argv[2],1),(sys.argv[3],1),(sys.argv[3],2),(39851,1)]:
 with socket.socket(socket.AF_INET,kind) as sock:sock.bind(('',int(port)))
PY
chmod 700 olvu-core olvu-usage
./olvu-core version
sha256sum agent.py multiprotocol.py olvu-core olvu-usage > SHA256SUMS
bash setup.sh --auto "$1" "$2"
OLVU_TLS_HOST="$host" VISION_PORT="$4" SS_PORT="$5" bash enable-proxy.sh
echo 'Registered. Verify applied settings and listeners on the admin page.'
