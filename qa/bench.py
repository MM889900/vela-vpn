"""Ephemeral local transport fixtures. No production accounts, external targets or secrets."""
import os,sys,time,tempfile,threading,http.server,subprocess as sp,hashlib,statistics,json
from pathlib import Path
root=Path(sys.argv[1]).resolve()
node=Path(__file__).resolve().parents[1]/'platform/node'
sys.path.insert(0,str(node))
exec((node/'loopback_test.py').read_text().split('with tempfile.TemporaryDirectory()')[0])
payload=os.urandom(4*1024*1024)
digest=hashlib.sha256(payload).digest()
def fetch(args):
    t=time.monotonic()
    data=sp.check_output(['curl','--silent','--fail','--max-time','7','--noproxy','']+args,env={k:v for k,v in os.environ.items() if not k.lower().endswith('_proxy')})
    elapsed=time.monotonic()-t
    assert hashlib.sha256(data).digest()==digest
    return round(8*len(data)/elapsed/1e6,1)
def measure(name,args):
    values=[]
    for _ in range(30):
        values.append(fetch(args))
        time.sleep(.4)
    print('RESULT',name,len(values),'x4MiB median_Mbps',statistics.median(values),'min',min(values),flush=True)
class Handler(http.server.SimpleHTTPRequestHandler):
    def log_message(self,*a):pass
with tempfile.TemporaryDirectory() as d:
    os.chdir(d)
    Path('probe').write_bytes(payload)
    http=http.server.ThreadingHTTPServer(('127.0.0.1',28991),Handler)
    threading.Thread(target=http.serve_forever,daemon=True).start()
    if sys.argv[2]=='wg':
        measure('WireGuard',['http://10.88.1.1:28992/probe'])
        sys.exit()
    sp.run(['openssl','req','-x509','-newkey','rsa:2048','-keyout','key','-out','cert','-nodes','-subj','/CN=localhost'],check=True,stderr=sp.DEVNULL)
    tls=sp.Popen(['openssl','s_server','-accept','127.0.0.1:27443','-cert','cert','-key','key','-www','-tls1_3'],stdout=sp.DEVNULL,stderr=sp.DEVNULL)
    for i in config['inbounds']:i['listen']='127.0.0.1'
    config['inbounds'][0]['tls']['reality']['handshake']=dict(server='127.0.0.1',server_port=27443)
    config.pop('route')
    server=run(config)
    outputs={}
    for out in [dict(type='shadowsocks',server_port=24444,method='2022-blake3-aes-256-gcm',password=secret+':'+peer['password']),
      dict(type='vless',server_port=24443,uuid=peer['uuid'],flow='xtls-rprx-vision',tls=dict(enabled=True,server_name='localhost',utls=dict(enabled=True,fingerprint='chrome'),reality=dict(enabled=True,public_key=public,short_id=cfg['shortId'])))]:
        out['server']='127.0.0.1'
        outputs[out['type']]=out
        client=run(dict(inbounds=[dict(type='socks',listen='127.0.0.1',listen_port=28990)],outbounds=[out]))
        try:measure(out['type'],['--socks5','127.0.0.1:28990','http://127.0.0.1:28991/probe'])
        finally:client.terminate();client.wait()
    classes=Path(d)/'classes'
    sp.check_call(['javac','-d',str(classes),node.parents[1]/'android-compat/app/src/main/java/cn/ios3/vela/ProtocolOrder.java',node.parents[1]/'qa/Recovery.java'])
    order=sp.check_output(['java','-cp',str(classes),'cn.ios3.vela.Recovery'],text=True).split()
    args=['--socks5','127.0.0.1:28990','http://127.0.0.1:28991/probe']
    def start(k):
        return run(dict(inbounds=[dict(type='socks',listen='127.0.0.1',listen_port=28990)],outbounds=[outputs[k]]))
    client=start('vless')
    fetch(args)
    client.terminate();client.wait()
    try:fetch(args)
    except sp.CalledProcessError:pass
    else:raise RuntimeError('failed to interrupt')
    assert order[0]=='3'
    client=start('shadowsocks')
    fetch(args)
    print('RESULT VLESS interrupted -> Android candidate 3 -> Shadowsocks verified 4 MiB')
    client.terminate();client.wait()
    server.terminate();tls.terminate()
