<script setup lang="ts">
const { data: c, refresh } = await useFetch<any>("/api/public", {
  key: "status-catalog",
  default: () => ({ nodes: [] }),
});
const checkedAt = ref("");
let timer: ReturnType<typeof setInterval> | undefined;
function stamp() {
  checkedAt.value = new Date().toLocaleTimeString("zh-CN", { hour12: false });
}
async function reload() {
  await refresh();
  stamp();
}
onMounted(() => {
  stamp();
  timer = setInterval(reload, 30000);
});
onUnmounted(() => clearInterval(timer));
</script>
<template>
  <main class="wrap py-12">
    <section class="box max-w-3xl mx-auto space-y-6">
      <div class="heading">
        <div>
          <p class="kicker">STATUS</p>
          <h2>节点状态</h2>
        </div>
        <small class="quiet">
          当前在线 {{ c?.nodes?.length || 0 }} 个 · 最后检查
          {{ checkedAt || "刚刚" }}
        </small>
      </div>
      <div v-if="c?.nodes?.length" class="grid sm:grid-cols-2 gap-3">
        <div class="gateway-tag" v-for="n in c.nodes" :key="n.id">
          <i />{{ n.name }} <small>L{{ n.tier }} · 在线</small>
        </div>
      </div>
      <p v-else class="quiet">
        当前没有在线节点。可能是维护或线路故障，请稍后刷新；已付费用户可通过客服工单反馈。
      </p>
      <p class="quiet">
        节点每 90 秒内同步一次，本页每 30
        秒自动刷新。实际延迟和可用性会随运营商、地区和时段变化，连接前建议在客户端内测速。
      </p>
      <div class="actions">
        <button class="btn" @click="reload">立即刷新</button>
        <NuxtLink class="outline-btn" to="/account">用户中心</NuxtLink>
        <NuxtLink class="outline-btn" to="/ios">iOS 教程</NuxtLink>
      </div>
    </section>
  </main>
</template>
