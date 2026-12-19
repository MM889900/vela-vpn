<script setup lang="ts">
import { usePortal, date } from "~/stores/portal";
const props = defineProps<{ invites: any[] }>();
const emit = defineEmits<{
  update: [value: { nodes: any[]; invites: any[] }];
  manual: [];
}>();
const p = usePortal();
const editing = ref(false);
const managed = ref(true);
const protocols=reactive({wg:true,vless:true,ss:true,vlessPort:24443,ssPort:24444});
const draft = reactive({ name: "", host: "", port: 51820, tier: 1 });
const ticket = ref<{
  id: string;
  command: string;
  expiresAt: string;
  name: string;
  port: number;
}>();
const offline = ref(false);
let interval: ReturnType<typeof setInterval>;
let version = 0;
async function refresh() {
  const current = ++version;
  try {
    const result = await p.api("admin/nodes");
    if (current !== version) return;
    offline.value = false;
    emit("update", result);
    if (
      ticket.value &&
      !result.invites.some(
        (x: { id: string; expiresAt: string }) =>
          x.id === ticket.value?.id && x.expiresAt === ticket.value?.expiresAt,
      )
    )
      ticket.value = undefined;
  } catch {
    if (current === version) offline.value = true;
  }
}
onMounted(() => {
  interval = setInterval(() => {
    if (!document.hidden && !p.busy) void refresh();
  }, 15000);
});
onBeforeUnmount(() => {
  version++;
  clearInterval(interval);
});
function issue(id?: string) {
  if (id && !confirm("重新生成会立即作废旧命令，继续？")) return;
  p.run(async () => {
    version++;
    ticket.value = await p.api("admin/node-invite", id ? { id } : {...draft,config:managed.value?{...protocols,wgPort:draft.port}:undefined});
    editing.value = false;
    await refresh();
  });
}
function revoke(id: string) {
  if (!confirm("撤销后，该安装命令将立即失效。继续？")) return;
  p.run(async () => {
    await p.api("admin/node-revoke", { id });
    if (ticket.value?.id === id) ticket.value = undefined;
    await refresh();
  });
}
</script>
<template>
  <div class="space-y-4">
    <div class="flex flex-wrap gap-3">
      <button class="btn" :disabled="p.busy" @click="editing = true">
        ＋ 一键部署节点
      </button>
      <button class="outline-btn" :disabled="p.busy" @click="emit('manual')">
        手动添加节点
      </button>
    </div>
    <p class="quiet">
      每 15 秒更新一次。在线表示已同步权限，连接质量需用客户端验证。
    </p>
    <p v-if="offline" class="danger" role="alert">
      同步状态更新失败，当前列表可能已过时。
    </p>
    <form v-if="editing" class="box space-y-3" @submit.prevent="issue()">
      <h3>部署到独立 VPS</h3>
      <p class="quiet">
        请使用全新的 Debian 或 Ubuntu 服务器。安装将启用 IPv4 转发，添加
        WireGuard 和防火墙规则。请在云安全组和主机防火墙放行指定 UDP 端口。
      </p>
      <div class="grid sm:grid-cols-2 gap-x-5">
        <label
          >节点名称<input
            v-model.trim="draft.name"
            placeholder="例如 东京 01"
            required
            maxlength="60"
        /></label>
        <label
          >公网 IPv4 或域名<input
            v-model.trim="draft.host"
            placeholder="例如 jp.example.com"
            required
            maxlength="190"
        /></label>
        <label
          >UDP 端口<input
            v-model.number="draft.port"
            type="number"
            min="1"
            max="65535"
            required
        /></label>
        <label
          >节点等级<input
            v-model.number="draft.tier"
            type="number"
            min="1"
            max="99"
            required
        /></label>
      </div>
      <label><input type="checkbox" v-model="managed"> 部署 Agent 2.2 多协议版</label>
      <div v-if="managed" class="space-y-3">
        <label><input type="checkbox" v-model="protocols.wg"> WireGuard · UDP {{ draft.port }}</label>
        <div class="grid sm:grid-cols-2 gap-3">
          <label><input type="checkbox" v-model="protocols.vless"> VLESS + REALITY · TCP<input type="number" required min="1024" max="65535" v-model.number="protocols.vlessPort"></label>
          <label><input type="checkbox" v-model="protocols.ss"> Shadowsocks · TCP / UDP<input type="number" required min="1024" max="65535" v-model.number="protocols.ssPort"></label>
        </div>
        <p class="quiet">使用独立 x86_64 主机，预装 Python 3、curl，允许访问 GitHub。使用本站域名进行 TLS 1.3 握手。只对外放行所选端口，39851 保持本机访问。</p>
      </div>
      <p class="quiet">
        节点注册后自动启用，首次同步成功后才会出现在匹配等级的用户订阅中。
      </p>
      <div class="actions">
        <button class="btn" :disabled="p.busy">生成安装命令</button>
        <button type="button" @click="editing = false">取消</button>
      </div>
    </form>
    <article v-if="ticket" class="box space-y-3" aria-live="polite">
      <h3>{{ ticket.name }} · 等待 VPS 注册</h3>
      <p>
        在目标 VPS 的 root 终端执行一次。需预装 curl，放行 UDP
        {{ ticket.port }}。
      </p>
      <p class="quiet">
        命令含一次性安装码，{{
          date(ticket.expiresAt)
        }}
        到期。请勿分享或截图。隐藏后可重新生成。
      </p>
      <pre
        class="text-xs bg-gray-100 p-4 rounded-xl whitespace-pre-wrap break-all font-mono select-all"
        >{{ ticket.command }}</pre
      >
      <div class="actions">
        <button class="btn" @click="p.copy(ticket.command)">
          复制安装命令
        </button>
        <button @click="ticket = undefined">隐藏命令</button>
      </div>
    </article>
    <div v-for="v in props.invites" :key="v.id" class="row">
      <div>
        <b>{{ v.name }}</b> · 待注册 · L{{ v.tier
        }}<small
          >{{ v.host }}:{{ v.port }} · {{ date(v.expiresAt) }} 到期</small
        >
      </div>
      <div class="actions">
        <button :disabled="p.busy" @click="issue(v.id)">重新生成</button>
        <button class="danger" :disabled="p.busy" @click="revoke(v.id)">
          撤销
        </button>
      </div>
    </div>
  </div>
</template>
