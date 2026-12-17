#!/bin/bash
# Run on a dedicated Debian/Ubuntu gateway with a public IPv4 address.
set -euo pipefail
[[ $EUID == 0 ]] || { echo 'Run as root'; exit 1; }
cd "$(dirname "$0")"
umask 077
apt-get update
apt-get install -y wireguard-tools iproute2 iptables python3 ca-certificates
install -d -m 700 /etc/vela-agent /var/lib/vela-agent
install -m 700 agent.py /etc/vela-agent/agent.py
if [[ ! -s /etc/vela-agent/key ]]; then wg genkey > /etc/vela-agent/key; fi
echo 'WireGuard public key:'
wg pubkey < /etc/vela-agent/key
echo 'Add this key and UDP port 51820 to the admin console.'
if [[ ! -s /etc/vela-agent/env || ${1:-} == --rotate ]]; then
 read -rp 'Site origin (https://...): ' SITE
 read -rsp 'Gateway secret: ' SECRET
 echo
 [[ "$SITE" =~ ^https://[a-zA-Z0-9.-]+(:[0-9]+)?$ && "$SECRET" =~ ^[0-9a-f]{64}$ ]] || exit 1
 printf 'VELA_URL=%s\nVELA_SECRET=%s\n' "$SITE" "$SECRET" >/etc/vela-agent/env
fi
WAN=$(ip -4 route show default | awk 'NR==1 {print $5}')
[[ "$WAN" =~ ^[a-zA-Z0-9_.:-]+$ ]] || exit 1
if [[ ! -f /etc/wireguard/vela0.conf ]]; then
 mkdir -p /etc/wireguard
 cat >/etc/wireguard/vela0.conf <<EOF
[Interface]
Address = 10.96.0.1/12
PrivateKey = $(cat /etc/vela-agent/key)
ListenPort = 51820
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
echo 'Allow UDP 51820 on the provider firewall and the host. Check journalctl -u vela-agent.'
