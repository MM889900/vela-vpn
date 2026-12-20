#!/bin/bash
set -eu
umask 077
d=$(mktemp -d /etc/wireguard/lab.XXXXXXXX)
trap 'if [ -n "${pid:-}" ]; then kill "$pid" || :; fi; ip netns del rc2srv; ip netns del rc2cli || :; rm -rf "$d"' EXIT
for n in srv cli; do
 ip netns add rc2$n
 ip netns exec rc2$n ip link set lo up
 ip link add test$n type wireguard
 wg genkey > "$d/$n.key"
 wg set test$n private-key "$d/$n.key"
done
wg set testsrv listen-port 41344 peer "$(wg show testcli public-key)" allowed-ips 10.88.1.2/32
wg set testcli peer "$(wg show testsrv public-key)" allowed-ips 10.88.1.1/32 endpoint 127.0.0.1:41344
i=1
for n in srv cli; do
 ip link set test$n netns rc2$n
 ip -n rc2$n address add 10.88.1.$i/24 dev test$n
 ip -n rc2$n link set test$n up
 i=2
done
sed -e "s/('127.0.0.1',28991)/('10.88.1.1',28992)/" -e '/if sys.argv\[2\]==.wg.:/a\        time.sleep(180)' qa/bench.py >qa/server.py
# Run the payload server and client as a shared fixture so the random bytes match.
head -c 4194304 /dev/urandom > "$d/data"
sed -i "s|^payload=.*|payload=Path('$d/data').read_bytes()|" qa/server.py
sed "s|^payload=.*|payload=Path('$d/data').read_bytes()|" qa/bench.py >qa/client.py
ip netns exec rc2srv python3 qa/server.py engines/out wg &
pid=$!
sleep 2
ip netns exec rc2cli python3 qa/client.py engines/out wg
