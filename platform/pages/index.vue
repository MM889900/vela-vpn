<script setup lang="ts">
import { usePortal } from "~/stores/portal";
const p=usePortal()
const {data:c}=await useFetch<any>("/api/public",{key:"catalog"})
function choose(a:any,m:number){navigateTo("/auth?mode=register&plan="+encodeURIComponent(a.id)+"&months="+m)}
const faq=computed(()=>[
 [p.t("怎样开始使用？","How do I start?"),p.t("下载对应的客户端，登录有有效套餐的账号，选择线路并点击「一键连接」。首次使用时，请确认系统的 VPN 授权提示。","Install the app, sign in with an active plan, choose a location and select Connect. Allow the VPN request when prompted.")],
 [p.t("智能和全局有什么区别？","Smart or Global?"),p.t("智能模式按内置 IP 规则分流，全局模式让更多流量通过 VPN。请先断开连接再切换模式。","Smart uses built-in IP rules. Global sends more traffic through the VPN. Disconnect before switching modes.")],
 [p.t("流量如何计算？","How is data measured?"),p.t("上传和下载合计。季付和年付一次获得整个周期的流量。同权益续费会延长到期日，剩余流量继续可用。","Uploads and downloads both count. Data is allocated upfront for the entire billing period. Renew the same plan to carry over unused data.")],
 [p.t("iPhone 怎么连接？","How do I connect on iPhone?"),p.t("OLVU 暂未上架 iOS 客户端。iPhone/iPad 推荐使用免费的 Clash Mi、Karing 或 Hiddify，在用户中心复制 Mihomo 订阅后导入。","No OLVU iOS app yet. Use free Clash Mi, Karing or Hiddify and import the Mihomo subscription from your account.")],
 [p.t("可以更换设备吗？","Can I switch devices?"),p.t("可以。先在设备管理中移除旧设备，再添加新设备。订阅链接如有泄露，请立即重置。","Remove the old device in your account before adding a new one. Reset exposed subscription links immediately.")]
])
</script>
<template>
<main class="wrap ov-home">
<section class="ov-hero">
 <svg class="ov-waves" viewBox="0 0 800 540" preserveAspectRatio="none" aria-hidden="true">
 <defs><linearGradient id="ov-silk"><stop stop-color="#6587ff" stop-opacity="0"/><stop offset=".4" stop-color="#799dff"/><stop offset="1" stop-color="#204ad1"/></linearGradient></defs>
 <g fill="none" stroke="url(#ov-silk)" stroke-width="1.1" opacity=".55">
 <path v-for="i in 42" :key="i" :d="'M-10 '+(364+i*4)+' C 255 '+(400-i*8)+' 304 '+(30+i*14)+' 560 '+(206+i*4)+' S 814 '+(0+i*7)+' 851 77'"/>
 </g></svg>
 <div class="ov-intro">
 <h1>{{p.t("一键启程，","One tap.")}}<br/><span>{{p.t("自在连接。","Stay connected.")}}</span></h1>
 <p>{{p.t("电脑和手机共用一个账号，随时切换线路，管理设备和流量。","One account for desktop and mobile. Switch locations, manage devices and check your data usage.")}}</p>
 <div class="ov-cta"><a class="btn" href="#download">{{p.t("下载客户端","Get the app")}}<svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3v12m-5-5 5 5 5-5M4 16v4h16v-4"/></svg></a>
 <a href="#plans" class="btn subtle">{{p.t("查看套餐","View plans")}}</a></div>
 <NuxtLink class="ov-login" to="/auth">{{p.t("已有账号？","Already a member? ")}}<b>{{p.t("登录","Sign in")}} →</b></NuxtLink>
 </div>
 <div class="ov-art" aria-hidden="true">
 <div class="ov-phone">
 <div class="ov-top"><svg width="18" height="18" viewBox="0 0 20 20" stroke="currentColor" stroke-width="1.5"><path d="M2 5h16M2 10h16M2 15h16"/></svg><img src="/olvu-mark.svg" alt=""/>OLVU</div>
 <div class="ov-power"><svg viewBox="0 0 60 60" width="49" height="49" fill="none" stroke="currentColor" stroke-width="4.5" stroke-linecap="round"><path d="M30 5v22M16 13a22 22 0 1 0 28 0"/></svg>{{p.t("一键连接","Connect")}}</div>
 <div class="ov-modes"><span>{{p.t("智能","Smart")}}</span><span>{{p.t("全局","Global")}}</span></div>
 <div class="ov-line"><svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="#3157ce" stroke-width="1.5"><circle cx="12" cy="12" r="10"/><ellipse cx="12" cy="12" rx="4" ry="10"/><path d="M2 12h20"/></svg><div><small>{{p.t("当前线路","Location")}}</small>{{p.t("自动选择","Automatic")}}</div><span>›</span></div>
 </div></div>
</section>
<section id="network" class="ov-net">
 <div><svg viewBox="0 0 24 24"><path d="M12 2 3 6v5q0 7 9 11 9-4 9-11V6Z M8 12l3 3 5-6"/></svg><div><h3>{{p.t("设备独立密钥","Per-device keys")}}</h3><p>{{p.t("单独撤销或重置设备授权","Revoke or reset access individually")}}</p></div></div>
 <div><svg viewBox="0 0 24 24"><path d="M3 20h18M6 16v-5m6 5V4m6 12V8"/></svg><div><h3>{{p.t("流量透明","Clear metering")}}</h3><p>{{p.t("查看剩余流量和到期时间","Check data balance and expiry")}}</p></div></div>
 <div><svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="10"/><ellipse cx="12" cy="12" rx="4" ry="10"/><path d="M2 12h20"/></svg><div><h3>{{p.t("在线节点","Online nodes")}} · {{c?.nodes?.length||0}}</h3><p>{{p.t("最近 90 秒内同步","Synced in the last 90 seconds")}}</p></div></div>
</section>
<div class="ov-nodes" v-if="c?.nodes?.length"><div v-for="n in c.nodes" :key="n.id"><i/>{{n.name}} <small>L{{n.tier}}</small></div></div>
<Plans :plans="c?.plans || []" @choose="choose"/>
<section class="duo my-20">
<div id="download" class="box"><div id="olvu-current">
<p class="kicker">OLVU 3.0 · Windows RC6 · 离线安装 · Android RC5</p>
<h2>{{p.t("下载 OLVU","Download OLVU")}}</h2>
<a class="btn" href="/downloads/OLVU-Windows-18.exe" download="OLVU-Windows-18.exe"><svg viewBox="0 0 24 24"><path d="M2 5l9-1.3v7.4H2zm10.5-1.5L22 2v9.1h-9.5zM2 12.6h9V20l-9-1.3zm10.5 0H22V22l-9.5-1.7z"/></svg>Windows · x64 <span>{{p.t("下载","Download")}} ↓</span></a>
<p class="quiet">{{p.t("Windows 测试版尚未签名。安装包已内置 WireGuard，组件安装失败仍可使用 VLESS。安装后请打开桌面的 OLVU RC6。","Unsigned Windows test build. Includes WireGuard. VLESS remains available if component installation fails. Launch OLVU RC6 from the desktop.")}}</p>
<a class="btn" href="/downloads/OLVU-Android-17.apk" download="OLVU-Android-17.apk"><svg viewBox="0 0 24 24"><path fill-rule="evenodd" d="M1 18a11 11 0 0 1 22 0ZM7 13a1 1 0 1 0 2 0 1 1 0 1 0-2 0m8 0a1 1 0 1 0 2 0 1 1 0 1 0-2 0"/><path stroke="currentColor" stroke-width="1.4" d="m5 4 3 5m11-5-3 5"/></svg>Android · 8+ <span>{{p.t("下载","Download")}} ↓</span></a>
<p class="quiet">{{p.t("已安装 RC4？断开连接后，在软件设置中检查更新。","On RC4? Disconnect, then check for updates in Settings.")}}</p>
<NuxtLink to="/ios" class="btn"><svg viewBox="0 0 384 512" aria-hidden="true"><path fill="currentColor" d="M318.7 268.7c-.2-36.7 16.4-64.4 50-84.8-18.8-26.9-47.2-41.7-84.7-44.6-35.5-2.8-74.3 20.7-88.5 20.7-15 0-49.4-19.7-76.4-19.7C63.3 141.2 4 184.8 4 273.5q0 39.3 14.4 81.2c12.8 36.7 59 126.7 107.2 125.2 25.2-.6 43-17.9 75.8-17.9 31.8 0 48.3 17.9 76.4 17.9 48.6-.7 90.4-82.5 102.6-119.3-65.2-30.7-61.7-90-61.7-91.9zm-56.6-164.2c27.3-32.4 24.8-61.9 24-72.5-24.1 1.4-52 16.4-67.9 34.9-17.5 19.8-27.8 44.3-25.6 71.9 26.1 2 49.9-11.4 69.5-34.3z"/></svg>iPhone / iPad · iOS <span>{{p.t("查看教程","Guide")}} →</span></NuxtLink>
<p class="quiet">{{p.t("免费客户端：Clash Mi、Karing、Hiddify，导入 Mihomo 订阅即可。","Free clients: Clash Mi, Karing or Hiddify with the Mihomo subscription.")}}</p>
<details class="quiet"><summary>{{p.t("版本与文件校验","Version and checksums")}}</summary><p>Windows RC6 · 87.1 MB · SHA256 40732d0db293dd48ab3845c6a45cacd34b283cf2c94321b9e0b3d1727cf49aaf</p><p>Android 17 · 40.0 MB · SHA256 e48e76f8ba229094d226762eab1faada6cb2a43ab322e571227f104b034e7e3f</p><p>{{p.t("当前版保留上一稳定版用于回退；更旧版本已移出公开下载。","The previous stable build is retained for rollback; older builds are no longer public.")}}</p><p>{{p.t("Windows 版暂未做代码签名，首次运行可能出现 SmartScreen 提示。请只从 ios3.cn 下载，并核对上方 SHA256；确认无误后点「更多信息」→「仍要运行」。不要关闭系统防护。","The Windows build is not code-signed yet and may trigger SmartScreen. Download only from ios3.cn, verify the SHA256 above, then choose More info and Run anyway. Do not disable system protection.")}}</p></details>
</div></div>
<div id="faq"><p class="kicker">FAQ</p><h2>{{p.t("常见问题","Common questions")}}</h2>
<details v-for="f in faq" :key="f[0]"><summary>{{f[0]}}</summary><p>{{f[1]}}</p></details></div>
</section>
</main></template>
