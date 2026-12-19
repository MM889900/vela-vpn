<script setup lang="ts">
import {usePortal,date} from "~/stores/portal";
const props=defineProps<{nodes:any[]}>();
const emit=defineEmits<{update:[payload:any]}>();
const p=usePortal(), selected=ref(""), draft=ref<any>(), revision=ref(""), command=ref("");
const items=[["wg","WireGuard","UDP"],["vless","VLESS · REALITY","TCP"],["ss","Shadowsocks","TCP + UDP"]] as const;
const node=computed(()=>props.nodes.find(n=>n.id===selected.value) || props.nodes[0]);
watch(()=>node.value?.id,()=>{draft.value=null; command.value=""});
const m=computed(()=>node.value?.manager||{});
const actual=computed(()=>m.value.actual);
const pending=computed(()=>m.value.desired && m.value.desired.revision!==actual.value?.revision);
const errors:Record<string,string>={idle:"等待符合等级的有效设备",stats:"统计服务异常",core:"代理进程启动失败，请检查端口和节点日志",apply:"应用配置失败，请检查端口占用",waiting:"等待首次配置"};
function state(k:string){
 const n=node.value;
 if(!n.live)return "已停用";
 if(!n.online)return "离线";
 if(!actual.value && !m.value.ports)return k==="wg"?"未核验":"未上报";
 if(actual.value?.error==="apply")return "异常";
 if(k==="wg")return !actual.value?"未核验":!actual.value.config.wg?"已停用":actual.value.wgReady?"已启用":"异常";
 if(m.value.ports?.[k])return "已启用";
 return actual.value&&!actual.value.config[k]?"已停用":"未就绪";
}
function port(k:string){return k==="wg"?node.value.port:m.value.ports?.[k]||actual.value?.config[k+"Port"]||"—"}
function bytes(k:string){
 if(!m.value.totals)return "—";
 const v=Number(m.value.totals[k]||0),i=Math.min(4,Math.floor(Math.log(Math.max(1,v))/Math.log(1024)));
 return (v/1024**i).toFixed(i?2:0)+" "+["B","KiB","MiB","GiB","TiB"][i]
}
function edit(){
 const {revision:r,...cfg}=m.value.desired||actual.value.config;
 draft.value=cfg;revision.value=r||"";
}
function refresh(){return p.run(async()=>{emit('update',await p.api("admin/nodes"))})}
function save(){
 const id=node.value.id,config={...draft.value};
 if(!items.some(([k])=>config[k]))return p.tell("请至少开启一种协议");
 if(new Set(items.map(([k])=>config[k+"Port"])).size!==3)return p.tell("端口不能重复");
 if(!confirm("保存到 "+node.value.name+"？修改可能中断已有连接，请先确认防火墙已放行。"))return;
 p.run(async()=>{
 await p.api("admin/protocols",{id,config,revision:revision.value});
 draft.value=null;
 emit('update',await p.api("admin/nodes"));
 p.tell("已保存，等待节点确认");
 })
}
function upgrade(){
 const id=node.value.id;
 p.run(async()=>{
 const res=await p.api("admin/agent-upgrade",{id});
 if(node.value?.id===id)command.value=res.command
 })
}
</script>
<template>
<section class="pm" v-if="node">
<header><div><small>OLVU / PROTOCOLS</small><h3>协议管理</h3></div><button type="button" :disabled="p.busy" @click="refresh">刷新状态</button></header>
<select aria-label="选择节点" :value="node.id" @change="selected=($event.target as HTMLSelectElement).value"><option v-for="v in nodes" :key="v.id" :value="v.id">{{v.name}} · {{v.host}}</option></select>
<p>Agent {{node.agentVersion||'未上报'}}　{{node.seen?'最近同步 '+date(node.seen):'等待首次同步'}}</p>
<div class="line head"><span>协议</span><span>端口</span><span>节点状态</span><span>累计流量</span></div>
<div class="line" v-for="[k,title,kind] in items" :key="k">
<div><strong>{{title}}</strong><small>{{kind}}</small></div><span>{{port(k)}}</span>
<span :class="{good:state(k)==='已启用',bad:state(k)==='异常'}">{{state(k)}}</span><span>{{bytes(k)}}</span>
</div>
<p>以节点上报为准，未检测公网连通性。流量从 Agent 2.2 首次上报起统计。</p>
<details v-if="actual?.events?.length"><summary>本机检测与最近事件</summary>
<p>每次同步核对 WireGuard 配置与代理本机 TCP 端口，外部网络和 UDP 仍需客户端验证。</p>
<p v-for="(ev,j) in actual.events" :key="j">{{date(new Date(ev.at*1000).toISOString())}} · {{errors[ev.state]||"本机检查通过"}} · {{ev.revision.slice(0,6)||"初始配置"}}</p>
</details>
<p v-if="pending" class="notice">等待节点应用配置 · WireGuard {{m.desired.wg?m.desired.wgPort:'关'}} · VLESS {{m.desired.vless?m.desired.vlessPort:'关'}} · SS {{m.desired.ss?m.desired.ssPort:'关'}}</p>
<p v-if="actual?.error" class="notice">{{errors[actual.error]}}</p>
<template v-if="!actual">
<p v-if="m.ports && node.agentVersion?.startsWith('2.1.')">此节点仅支持查看。<button type="button" @click="upgrade">获取 2.2 升级命令</button></p>
<p v-else>当前节点尚未上报管理能力。原 WireGuard 节点可继续使用，新建节点时请选择多协议部署。</p>
<template v-if="command"><pre>{{command}}</pre><button type="button" @click="p.copy(command)">复制命令，在对应节点以 root 执行</button></template>
</template>
<button v-else-if="!draft" class="primary" type="button" @click="edit">配置协议</button>
<form v-else @submit.prevent="save">
<div class="cfg" v-for="[k,title] in items" :key="k"><label><input type="checkbox" v-model="draft[k]">{{title}}</label><input type="number" :aria-label="title+' 端口'" min="1024" max="65535" required v-model.number="draft[k+'Port']"></div>
<p>请保留至少一种协议。39851 为内部端口。关闭 WireGuard 会清除该节点的对等设备，旧客户端将无法使用该线路。</p>
<button class="primary" :disabled="p.busy">保存配置</button>　<button type="button" @click="draft=null">取消</button>
</form>
</section>
</template>
<style scoped>
.pm{margin:18px 0;padding:clamp(12px,3vw,24px);border:1px solid #dce5ef;background:#fff;border-radius:20px;color:#19263b;min-width:0}
header,.cfg,.cfg label{display:flex;align-items:center;justify-content:space-between;gap:8px}
h3{font-size:21px;font-weight:650;margin:3px 0 12px}
p,small,.head{color:#586980;font-size:12px}small{display:block}header small{color:#355dcc;letter-spacing:1.6px;font-weight:700}
p{margin:12px 0;line-height:1.7}select{width:100%;padding:10px;background:#f4f7fc;border-radius:11px}
.line{display:grid;grid-template-columns:1.6fr .75fr .9fr 1fr;gap:5px;align-items:center;padding:13px 0;border-bottom:1px solid #edf0f6;font-size:clamp(11px,2vw,14px);font-variant-numeric:tabular-nums;overflow-wrap:anywhere}
.line>:last-child{text-align:right}.line.head{font-size:12px}.good{color:#087853}.bad,.notice{color:#a34c08}
button{color:#3052b3;font-size:14px;font-weight:600}.primary{padding:10px 18px;border-radius:12px;color:white;background:#3159cc}
.cfg{padding:7px 0}.cfg input[type=checkbox]{width:18px;height:18px;accent-color:#3159cc}.cfg input[type=number]{width:100px;padding:8px}pre{white-space:pre-wrap;overflow-wrap:anywhere;font-size:12px}
</style>
