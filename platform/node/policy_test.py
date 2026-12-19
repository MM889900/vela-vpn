from unittest.mock import patch,Mock
import agent as a,multiprotocol as m,json
cfg=a.defaults({'ssPort':24444,'vlessPort':24443},51820)
a.validate(cfg)
for c in [dict(wg=False,ss=False,vless=False),dict(ssPort=39851),dict(wgPort=24443)]:
    try:a.validate({**cfg,**c})
    except ValueError:continue
    raise AssertionError()
p=Mock(cfg={})
with patch.object(a,'wg',return_value='51820') as wg,patch.object(a,'reconcile') as rec:
    a.configure(p,{**cfg,'wg':False,'wgPort':52000,'ss':False},[1],'secret')
    rec.assert_called_once_with([])
    wg.assert_called_with('set','vela0','listen-port','52000')
    assert p.cfg==dict(ssPort=0,vlessPort=24443)
s=object.__new__(m.Sidecar)
s.proc=Mock();s.proc.poll.return_value=None;s.last={}
s.keys={'ss-a':'device','vless-a':'device'}
def batch():
    return dict(samples=[dict(key='device',bytes='12')],managed=dict(bytes=dict(wg='12',ss='0',vless='0')))
with patch.object(m.subprocess,'check_output',return_value=json.dumps({'user>>>ss-a>>>traffic>>>uplink':37,'user>>>vless-a>>>traffic>>>downlink':43})):
    b=batch();s.collect(b)
    assert b['samples'][0]['bytes']=='92' and b['managed']['bytes']==dict(wg='12',ss='37',vless='43')
    b=batch();s.collect(b);assert b['samples'][0]['bytes']=='12'
print('policy and accounting passed')
