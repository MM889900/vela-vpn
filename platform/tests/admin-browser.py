from playwright.sync_api import sync_playwright
import json
from urllib.parse import urlparse
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=__import__('shutil').which('google-chrome'),args=['--no-sandbox'])
 page=b.new_page()
 page.on('pageerror',lambda e:print('error',e))
 page.on('dialog',lambda dialog:dialog.accept())
 cfg=dict(wg=True,wgPort=51820,ss=True,ssPort=24444,vless=True,vlessPort=24443)
 m=dict(actual=dict(config=cfg,wgReady=True,error="",revision="",events=[dict(state="ok",revision="",at=1773423400)]),ports=dict(vless=24443,ss=24444),totals=dict(ss='1234325',vless='23888',wg='23483930'))
 n=dict(id="123",name="台湾测试",agentVersion="2.2.0-rc1",host="node.test",port=51820,live=True,online=True,manager=m,tier=1,seen='2026-12-20T01:01:01Z')
 a=dict(nodes=[n],invites=[],stats={},plans=[],settings={},ready={})
 posts=[]
 def api(route):
  path=urlparse(route.request.url).path
  if path.endswith('protocols'):posts.append(route.request.post_data_json)
  route.fulfill(json={'user':{'role':'ADMIN'}} if path.endswith('/user') else a)
 page.route('**/api/**',api)
 page.goto('http://127.0.0.1:3251/admin')
 page.set_default_timeout(5000)
 page.get_by_text('节点管理',exact=True).first.click()
 page.get_by_text('配置协议',exact=True).click()
 for w in [1280,390]:
  page.set_viewport_size(dict(width=w,height=820))
  assert page.locator('.pm').evaluate('(e)=>e.scrollWidth<=e.clientWidth+1')
  print(w,page.locator('.pm').evaluate('(e)=>[e.clientWidth,e.scrollWidth]'))
  page.locator('.pm').screenshot(path=f'/tmp/pm{w}.png')
 page.locator('.cfg input[type=checkbox]').last.uncheck()
 page.get_by_text('保存配置',exact=True).click()
 page.wait_for_timeout(500)
 assert posts and posts[0]['config']['ss']==False
 print('UI SAVE PASSED')
 b.close()
