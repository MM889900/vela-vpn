import zipfile as z,struct,sys,hashlib
from pathlib import Path
here=Path(__file__).resolve().parent
base=Path(sys.argv[1])
if hashlib.sha256(base.read_bytes()).hexdigest()!='e22e1479efa2b414eb8bd8ec7128d978fd49d5dee146a3cdf1ec36e9320324ef':
 raise SystemExit("STOP: expected signed RC7 build 31")
def newManifest(buf):
 def change(a,b):
  nonlocal buf
  if len(a)!=len(b) or buf.count(a)!=1:raise SystemExit("unexpected manifest")
  buf=buf.replace(a,b)
 for a,b in [('OLVU RC7','OLVU RC8'),('3.0.0-rc.7','3.0.0-rc.8')]:
  change(a.encode('utf-16le'),b.encode('utf-16le'))
 change(bytes.fromhex('3e0000000e000000ffffffff080000101f000000'),bytes.fromhex('3e0000000e000000ffffffff0800001020000000'))
 return buf
with z.ZipFile(base) as src,z.ZipFile(sys.argv[2],'w') as dst:
 def put(name,content,kind):
  item=z.ZipInfo(name,(2026,12,20,0,0,0))
  if kind==0:
   pad=(-(dst.fp.tell()+30+len(name.encode())))%4
   if pad:item.extra=struct.pack('<HH',0xfeed,pad)+bytes(pad)
  dst.writestr(item,content,compress_type=kind,compresslevel=5 if kind else None)
 for i in src.infolist():
  name=i.filename
  if name in ('META-INF/MANIFEST.MF','META-INF/OLVU.SF','META-INF/OLVU.RSA','classes3.dex','assets/dexopt/baseline.prof','assets/dexopt/baseline.profm'):continue
  data=src.read(i)
  if name=='AndroidManifest.xml':data=newManifest(data)
  put(name,data,i.compress_type)
 put('classes3.dex',(here/'new.dex').read_bytes(),8)
