#!/bin/bash
# Run on a dedicated Debian/Ubuntu gateway with a public IPv4 address.
# VLESS/Shadowsocks node agent only; no WireGuard is installed.
set -euo pipefail
[[ $EUID == 0 ]] || { echo 'Run as root'; exit 1; }
cd "$(dirname "$0")"
umask 077
# Legacy registration identity port (DB unique key); nothing listens on it.
PORT=51888
AUTO=false
if [[ ${1:-} == --auto ]]; then
 AUTO=true
 SITE=${2:?Missing HTTPS site}
 PORT=${3:?Missing registration port}
 IFS= read -r CODE
 [[ "$PORT" =~ ^[1-9][0-9]{0,4}$ && "$PORT" -le 65535 && "$CODE" =~ ^[a-f0-9]{64}$ ]] || exit 1
 [[ -d /run/systemd/system && -e /etc/debian_version ]] || { echo "Use a Debian/Ubuntu VPS with systemd."; exit 1; }
 exec 9>/run/vela-install.lock
 flock -n 9 || { echo "Installation already running."; exit 1; }
 for file in /etc/vela-agent/env /etc/vela-agent/env.pending /etc/systemd/system/vela-agent.service; do
   [[ ! -e "$file" ]] || { echo "Existing $file. Stopped without replacing this installation."; exit 1; }
 done
 export DEBIAN_FRONTEND=noninteractive
fi
apt-get update
apt-get install -y python3 ca-certificates
if $AUTO; then
 printf '%s\n' "$CODE" | python3 -B enroll.py check "$SITE" "$PORT"
fi
install -d -m 700 /etc/vela-agent /var/lib/vela-agent
install -m 700 agent.py /etc/vela-agent/agent.py
# Node identity key: random 32 bytes, base64 (not a tunnel key).
if [[ ! -s /etc/vela-agent/key ]]; then
 python3 -c 'import base64,secrets;print(base64.b64encode(secrets.token_bytes(32)).decode())' > /etc/vela-agent/key
 chmod 600 /etc/vela-agent/key
fi
if $AUTO; then
 printf '%s\n' "$CODE" | python3 -B enroll.py register "$SITE" "$PORT"
 unset CODE
 printf '%s\n' "$PORT" > /etc/vela-agent/port
else
 echo "Manual mode: create the node in the admin console first (one-click deployment is preferred)."
 if [[ ! -s /etc/vela-agent/env || ${1:-} == --rotate ]]; then
  read -rp 'Site origin (https://...): ' SITE
  read -rsp 'Gateway secret: ' SECRET
  echo
  [[ "$SITE" =~ ^https://[a-zA-Z0-9.-]+(:[0-9]+)?$ && "$SECRET" =~ ^[0-9a-f]{64}$ ]] || exit 1
  printf 'VELA_URL=%s\nVELA_SECRET=%s\n' "$SITE" "$SECRET" >/etc/vela-agent/env
 fi
fi
cat >/etc/systemd/system/vela-agent.service <<'UNIT'
[Unit]
Description=OLVU gateway agent (VLESS/Shadowsocks)
After=network-online.target
Wants=network-online.target
[Service]
EnvironmentFile=/etc/vela-agent/env
ExecStart=/usr/bin/python3 /etc/vela-agent/agent.py
Restart=always
RestartSec=5
ProtectSystem=strict
ReadWritePaths=/var/lib/vela-agent
PrivateTmp=true
RuntimeDirectory=vela-agent
RuntimeDirectoryMode=0700
NoNewPrivileges=true
UMask=0077
[Install]
WantedBy=multi-user.target
UNIT
systemctl daemon-reload
systemctl enable vela-agent
systemctl restart vela-agent
echo "Allow the selected VLESS/Shadowsocks ports on the provider firewall and the host. Check journalctl -u vela-agent."
if $AUTO; then
 for _ in {1..30}; do
   if [[ -f /run/vela-agent/synced ]] && systemctl is-active --quiet vela-agent; then
     echo "OLVU Agent: first sync succeeded. Test a real client separately."
     exit 0
   fi
   sleep 1
 done
 echo "Registered, but sync is not confirmed. Do not reinstall. Check journalctl -u vela-agent -n 30."
 exit 1
fi
