"""Local end-to-end transport checks. Isolated ephemeral keys, no external targets."""
import json,subprocess as sp,sys,os,base64,uuid,tempfile,time,threading,http.server
from pathlib import Path
import multiprotocol as m
root=Path(sys.argv[1]).resolve()
core=root/'olvu-core'
key=lambda:base64.b64encode(os.urandom(32)).decode()
private,public=[x.split(':')[1].strip() for x in sp.check_output([core,'generate','reality-keypair'],text=True).splitlines()]
cfg=dict(vlessPort=24443,ssPort=24444,serverName='localhost',privateKey=private,shortId='1234567890abcdef')
peer=dict(key=key(),uuid=str(uuid.uuid4()),password=key())
secret=key()
config=m.build(cfg,[peer],secret)
def run(conf):
    proc=sp.Popen([core,'run','-c','stdin'],stdin=sp.PIPE)
    proc.stdin.write(json.dumps(conf).encode());proc.stdin.close();time.sleep(.4)
    assert proc.poll() is None
    return proc
with tempfile.TemporaryDirectory() as d:
    os.chdir(d)
    sp.run(['openssl','req','-x509','-newkey','rsa:2048','-keyout','key','-out','cert','-nodes','-subj','/CN=localhost'],check=True,stderr=sp.DEVNULL)
    tls=sp.Popen(['openssl','s_server','-accept','127.0.0.1:27443','-cert','cert','-key','key','-www','-tls1_3'],stdout=sp.DEVNULL,stderr=sp.DEVNULL)
    server=None
    try:
        for i in config['inbounds']:i['listen']='127.0.0.1'
        config['inbounds'][0]['tls']['reality']['handshake']=dict(server='127.0.0.1',server_port=27443)
        sp.run([core,'check','-c','stdin'],input=json.dumps(config).encode(),check=True)
        config.pop('route') # test fixture permits local echo only
        Path('probe').write_text('olvu-probe')
        http=http.server.ThreadingHTTPServer(('127.0.0.1',28991),http.server.SimpleHTTPRequestHandler)
        threading.Thread(target=http.serve_forever,daemon=True).start()
        server=run(config)
        for out in [dict(type='shadowsocks',server_port=24444,method='2022-blake3-aes-256-gcm',password=secret+':'+peer['password']),
          dict(type='vless',server_port=24443,uuid=peer['uuid'],flow='xtls-rprx-vision',tls=dict(enabled=True,server_name='localhost',utls=dict(enabled=True,fingerprint='chrome'),reality=dict(enabled=True,public_key=public,short_id=cfg['shortId'])))]:
            out['server']='127.0.0.1'
            client=run(dict(inbounds=[dict(type='socks',listen='127.0.0.1',listen_port=28990)],outbounds=[out]))
            try:
                assert sp.check_output(['curl','-fsS','--max-time','7','--noproxy','','--socks5','127.0.0.1:28990','http://127.0.0.1:28991/probe'])==b'olvu-probe'
                print(out['type'],'payload verified')
                stat=json.loads(sp.check_output([root/'olvu-usage']))
                assert sum(n for k,n in stat.items() if (("ss" if out["type"]=="shadowsocks" else "vless")+"-"+m.alias(peer["key"])) in k)>0
            finally:client.terminate();client.wait()
    finally:
        if server:server.terminate();server.wait()
        tls.terminate();tls.wait()
