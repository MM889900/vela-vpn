from pathlib import Path
import sys,re
txt=Path("pages/index.vue").read_text()
assert 'OLVU-Setup-RC1.exe' in txt and 'OLVU-Android-RC1.apk' in txt and 'olvu-rc2' not in txt
m=re.search(r'<aside\b[^>]*\bid="olvu-rc1"[^>]*>',txt)
if not m:
 m=re.search(r'<(?:div|section)\b[^>]*\bid="download"[^>]*>',txt)
 assert m
 pos=m.end()
else:pos=m.start()
card="""
<aside id="olvu-rc2" style="background:#f4f7ff;color:#152345;padding:20px;border-radius:18px;margin:16px 0">
 <strong style="font-size:20px">OLVU 3.0 RC2 · Build 14</strong>
 <p style="color:#465779;margin:8px 0">三协议自动切换 · 启动检查更新</p>
 <div style="display:flex;flex-wrap:wrap;gap:10px;margin:14px 0">
 <a href="/downloads/OLVU-Windows-14.exe" download style="padding:12px 16px;border-radius:12px;background:#3154ce;color:white">Windows x64</a>
 <a href="/downloads/OLVU-Android-14.apk" download style="padding:12px 16px;border-radius:12px;background:#3154ce;color:white">Android 8+</a>
 </div>
 <small>测试版 · Windows 安装包未签名。Android 旧测试版如提示签名冲突，请先确认账号和密码，再卸载旧版。旧版下载保留在下方。</small>
</aside>
"""
Path(sys.argv[1]).write_text(txt[:pos]+card+txt[pos:])
