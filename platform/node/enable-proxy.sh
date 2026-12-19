#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
[[ $EUID == 0 && -f /etc/vela-agent/env && $(uname -m) == x86_64 ]]
umask 077
: "${OLVU_TLS_HOST:?Set OLVU_TLS_HOST to your own TLS 1.3 hostname}"
sha256sum -c SHA256SUMS
test ! -e /etc/vela-agent/transport.json
python3 - <<'PY'
import subprocess,json,secrets,os,re,socket
host=os.environ['OLVU_TLS_HOST']
assert re.fullmatch('[a-zA-Z0-9.-]{1,190}',host)
v=int(os.getenv("VISION_PORT","24443"));s=int(os.getenv("SS_PORT","24444"))
assert v!=s and all(x==0 or 1024<=x<=65535 for x in (v,s))
for port in [v,s,39851]:
 if port:
  with socket.socket() as sock:sock.bind(('',port))
if s:
 with socket.socket(type=socket.SOCK_DGRAM) as sock:sock.bind(('',s))
keys=subprocess.check_output(['./olvu-core','generate','reality-keypair'],text=True)
private,public=re.findall(r':\s*([a-zA-Z0-9_-]{43})',keys)
with open('/etc/vela-agent/transport.json','x') as out:
 json.dump(dict(serverName=host,privateKey=private,realityKey=public,shortId=secrets.token_hex(8),vlessPort=v,ssPort=s),out)
PY
install -m 700 agent.py multiprotocol.py olvu-usage olvu-core /etc/vela-agent/
systemctl restart vela-agent
systemctl is-active vela-agent
