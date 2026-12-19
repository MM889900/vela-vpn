"""Optional OLVU sidecar. Only runs with an explicit local configuration."""
import base64, hashlib, json, os, subprocess, time
from pathlib import Path

ROOT=Path('/etc/vela-agent')
CORE=ROOT/'olvu-core'
USAGE=ROOT/'olvu-usage'
CONFIG=ROOT/'transport.json'

def alias(key):
    return hashlib.sha256(key.encode()).hexdigest()

def build(cfg, peers, password):
    auth=[dict(name='vless-'+alias(p['key']),uuid=p['uuid'],flow='xtls-rprx-vision') for p in peers]
    ss=[dict(name='ss-'+alias(p['key']),password=p['password']) for p in peers]
    ins=[]
    if cfg['vlessPort']:
        ins.append(dict(type='vless',tag='vision',listen='0.0.0.0',listen_port=cfg['vlessPort'],users=auth,
            tls=dict(enabled=True,server_name=cfg['serverName'],reality=dict(enabled=True,
              handshake=dict(server=cfg['serverName'],server_port=443),private_key=cfg['privateKey'],short_id=[cfg['shortId']]))))
    if cfg['ssPort']:
        ins.append(dict(type='shadowsocks',tag='ss',listen='0.0.0.0',listen_port=cfg['ssPort'],
            method='2022-blake3-aes-256-gcm',password=password,users=ss))
    return dict(log=dict(disabled=True),inbounds=ins,outbounds=[dict(type='direct',tag='exit')],
      route=dict(rules=[dict(action='resolve'),dict(ip_is_private=True,action='reject'),
        dict(ip_cidr=['100.64.0.0/10','169.254.0.0/16','224.0.0.0/4','240.0.0.0/4','0.0.0.0/8'],action='reject')]),
      experimental=dict(v2ray_api=dict(listen='127.0.0.1:39851',stats=dict(enabled=True,users=[u['name'] for u in auth+ss]))))

class Sidecar:
    def __init__(self):
        self.cfg=json.loads(CONFIG.read_text())
        self.proc=None
        self.digest=None
        self.last={}
        self.keys={}
    def public(self):
        result={k:self.cfg[k] for k in ('serverName','realityKey','shortId','vlessPort','ssPort')}
        if not self.proc or self.proc.poll() is not None:
            result.update(vlessPort=0,ssPort=0)
        return result
    def stop(self):
        if self.proc and self.proc.poll() is None:
            self.proc.terminate()
            try:self.proc.wait(timeout=4)
            except subprocess.TimeoutExpired:self.proc.kill();self.proc.wait()
        self.proc=None
        self.last={}
    def apply(self,rows,password):
        if not rows or not password or not (self.cfg['vlessPort'] or self.cfg['ssPort']):
            self.stop();return
        rows=sorted(rows,key=lambda p:p['key'])
        data=json.dumps(build(self.cfg,rows,password)).encode()
        digest=hashlib.sha256(data).digest()
        if self.digest==digest and self.proc and self.proc.poll() is None:return
        self.stop()
        self.keys={kind+'-'+alias(row['key']):row['key'] for row in rows for kind in ('ss','vless')}
        self.proc=subprocess.Popen([CORE,'run','-c','stdin'],stdin=subprocess.PIPE,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
        self.proc.stdin.write(data);self.proc.stdin.close()
        self.digest=digest
    def collect(self,batch):
        if not self.proc or self.proc.poll() is not None:return
        raw=json.loads(subprocess.check_output([USAGE],timeout=5))
        current={}
        for k,v in raw.items():
            parts=k.split('>>>')
            if len(parts)!=4 or parts[0]!='user' or parts[1] not in self.keys:continue
            key=parts[1]
            current[key]=current.get(key,0)+int(v)
        merged={s['key']:s for s in batch['samples']}
        for key,n in current.items():
            diff=n-self.last.get(key,0)
            if diff<=0:continue
            kind=key.split('-')[0]
            batch['managed']['bytes'][kind]=str(int(batch['managed']['bytes'][kind])+diff)
            peer=self.keys[key]
            row=merged.setdefault(peer,dict(key=peer,bytes='0'))
            row.update(bytes=str(int(row['bytes'])+diff),online=True)
        batch['samples']=list(merged.values())
        self.last=current
