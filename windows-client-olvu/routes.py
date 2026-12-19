"""Rebuild the embedded Windows route list from a local APNIC delegated stats file."""
import ipaddress as ip, sys, pathlib
data=pathlib.Path(sys.argv[1]).read_text().splitlines()
rows=[l.split('|') for l in data if l.startswith('apnic|')]
assert sum(r[2]=='ipv4' and r[1]!='*' for r in rows)==int(next(r[4] for r in rows if r[1]=='*' and r[2]=='ipv4'))
regions=[(int(ip.IPv4Address(r[3])),int(r[4])) for r in rows if r[1:3]==['CN','ipv4'] and r[6] in ['allocated','assigned']]
assert len(regions)>5000
for net in '0.0.0.0/8 10.0.0.0/8 127.0.0.0/8 169.254.0.0/16 172.16.0.0/12 192.168.0.0/16 224.0.0.0/3'.split():
 n=ip.ip_network(net)
 regions.append((int(n.network_address),n.num_addresses))
out=[]
cursor=0
for first,count in sorted(regions):
 if first>cursor: out.extend(ip.summarize_address_range(ip.IPv4Address(cursor),ip.IPv4Address(first-1)))
 cursor=max(cursor,first+count)
assert cursor==2**32
assert sum(n.num_addresses for n in out)+sum(c for f,c in regions)==2**32
for addr in '1.1.1.1 8.8.8.8 128.14.230.235'.split(): assert any(ip.ip_address(addr) in n for n in out)
for addr in '223.5.5.5 114.114.114.114 192.168.1.1 10.0.0.1 172.17.0.1'.split(): assert not any(ip.ip_address(addr) in n for n in out)
pathlib.Path('APNIC.txt').write_text('\n'.join(l for l in data if l.startswith(('#','2|apnic|')))+'\nhttps://ftp.apnic.net/stats/apnic/delegated-apnic-latest\n')
pathlib.Path('Smart.txt').write_bytes(('\n'.join(map(str,out))+'\n').encode())
print(len(regions),len(out))
