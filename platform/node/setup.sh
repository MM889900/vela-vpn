#!/bin/bash
# Run on a dedicated Debian/Ubuntu gateway with a public IPv4 address.
set -euo pipefail
[[ $EUID == 0 ]] || { echo 'Run as root'; exit 1; }
cd "$(dirname "$0")"
umask 077
PORT=51820
AUTO=false
if [[ ${1:-} == --auto ]]; then
 AUTO=true
 SITE=${2:?Missing HTTPS site}
 PORT=${3:?Missing UDP port}
 IFS= read -r CODE
 [[ "$PORT" =~ ^[1-9][0-9]{0,4}$ && "$PORT" -le 65535 && "$CODE" =~ ^[a-f0-9]{64}$ ]] || exit 1
 [[ -d /run/systemd/system && -e /etc/debian_version ]] || { echo "Use a Debian/Ubuntu VPS with systemd."; exit 1; }
 exec 9>/run/vela-install.lock
 flock -n 9 || { echo "Installation already running."; exit 1; }
 for file in /etc/vela-agent/env /etc/vela-agent/env.pending /etc/wireguard/vela0.conf /etc/systemd/system/vela-agent.service /sys/class/net/vela0; do
   [[ ! -e "$file" ]] || { echo "Existing $file. Stopped without replacing this installation."; exit 1; }
 done
 export DEBIAN_FRONTEND=noninteractive
fi
apt-get update
apt-get install -y wireguard-tools iproute2 iptables python3 ca-certificates
WAN=$(ip -4 route show default | awk 'NR==1 {print $5}')
[[ "$WAN" =~ ^[a-zA-Z0-9_.:-]+$ ]] || { echo "Missing IPv4 default route."; exit 1; }
if $AUTO; then
 bound=$(ss -H -lun "sport = :$PORT")
 [[ -z "$bound" ]] || { echo "UDP $PORT already in use."; exit 1; }
 printf '%s\n' "$CODE" | python3 -B enroll.py check "$SITE" "$PORT"
 # Probe kernel support before consuming the invitation. Never modify an existing link.
 probe="velaprobe$$"
 ip link add dev "$probe" type wireguard
 ip link del dev "$probe"
fi
install -d -m 700 /etc/vela-agent /var/lib/vela-agent
install -m 700 agent.py /etc/vela-agent/agent.py
if [[ ! -s /etc/vela-agent/key ]]; then wg genkey > /etc/vela-agent/key; fi
if $AUTO; then
 printf '%s\n' "$CODE" | python3 -B enroll.py register "$SITE" "$PORT"
 unset CODE
 printf '%s\n' "$PORT" > /etc/vela-agent/port
else
 if [[ -s /etc/vela-agent/port ]]; then
   read -r PORT < /etc/vela-agent/port
   [[ "$PORT" =~ ^[1-9][0-9]{0,4}$ && "$PORT" -le 65535 ]] || exit 1
 fi
 echo 'WireGuard public key:'
 wg pubkey < /etc/vela-agent/key
 echo "Add this key and UDP port $PORT to the admin console."
 if [[ ! -s /etc/vela-agent/env || ${1:-} == --rotate ]]; then
  read -rp 'Site origin (https://...): ' SITE
  read -rsp 'Gateway secret: ' SECRET
  echo
  [[ "$SITE" =~ ^https://[a-zA-Z0-9.-]+(:[0-9]+)?$ && "$SECRET" =~ ^[0-9a-f]{64}$ ]] || exit 1
  printf 'VELA_URL=%s\nVELA_SECRET=%s\n' "$SITE" "$SECRET" >/etc/vela-agent/env
 fi
fi
if [[ ! -f /etc/wireguard/vela0.conf ]]; then
 mkdir -p /etc/wireguard
 cat >/etc/wireguard/vela0.conf <<EOF
[Interface]
Address = 10.96.0.1/12
PrivateKey = $(cat /etc/vela-agent/key)
ListenPort = $PORT
MTU = 1380
PostUp = iptables -I INPUT -i %i -j DROP
PostUp = iptables -I FORWARD -i %i -j DROP
PostUp = iptables -I FORWARD -i %i -o $WAN -j ACCEPT
PostUp = iptables -I FORWARD -i $WAN -o %i -m conntrack --ctstate RELATED,ESTABLISHED -j ACCEPT
PostUp = iptables -t nat -A POSTROUTING -s 10.96.0.0/12 -o $WAN -j MASQUERADE
PostDown = iptables -D INPUT -i %i -j DROP
PostDown = iptables -D FORWARD -i %i -j DROP
PostDown = iptables -D FORWARD -i %i -o $WAN -j ACCEPT
PostDown = iptables -D FORWARD -i $WAN -o %i -m conntrack --ctstate RELATED,ESTABLISHED -j ACCEPT
PostDown = iptables -t nat -D POSTROUTING -s 10.96.0.0/12 -o $WAN -j MASQUERADE
EOF
 for net in 0.0.0.0/8 10.0.0.0/8 100.64.0.0/10 127.0.0.0/8 169.254.0.0/16 172.16.0.0/12 192.168.0.0/16 224.0.0.0/4 240.0.0.0/4; do
  echo "PostUp = iptables -I FORWARD -i %i -d $net -j DROP" >> /etc/wireguard/vela0.conf
  echo "PostDown = iptables -D FORWARD -i %i -d $net -j DROP" >> /etc/wireguard/vela0.conf
 done
fi
echo 'net.ipv4.ip_forward=1' >/etc/sysctl.d/80-vela.conf
sysctl -p /etc/sysctl.d/80-vela.conf
cat >/etc/systemd/system/vela-agent.service <<'UNIT'
[Unit]
Description=Vela gateway reconciliation
Requires=wg-quick@vela0.service
After=network-online.target wg-quick@vela0.service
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
CapabilityBoundingSet=CAP_NET_ADMIN
UMask=0077
[Install]
WantedBy=multi-user.target
UNIT
systemctl daemon-reload
systemctl enable --now wg-quick@vela0
systemctl enable vela-agent
systemctl restart vela-agent
echo "Allow UDP $PORT on the provider firewall and the host. Check journalctl -u vela-agent."
if $AUTO; then
 for _ in {1..30}; do
   if [[ -f /run/vela-agent/synced ]] && systemctl is-active --quiet vela-agent; then
     echo "Vela Agent: first sync succeeded. Test a real client separately."
     exit 0
   fi
   sleep 1
 done
 echo "Registered, but sync is not confirmed. Do not reinstall. Check journalctl -u vela-agent -n 30."
 exit 1
fi
