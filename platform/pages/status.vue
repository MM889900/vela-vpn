<script setup lang="ts">
const { data: c } = await useFetch<any>("/api/public", {
  key: "status-catalog",
  default: () => ({ nodes: [] }),
});
</script>
<template>
  <main class="wrap py-12">
    <section class="box max-w-3xl mx-auto space-y-6">
      <div class="heading">
        <div>
          <p class="kicker">STATUS</p>
          <h2>节点状态</h2>
        </div>
        <small class="quiet">最近 90 秒内同步的节点会显示为在线</small>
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
        节点名称中的地区用于识别线路，实际延迟和可用性会随运营商、地区和时段变化。连接前建议在客户端内测速，并优先选择延迟较低的节点。
      </p>
      <div class="actions">
        <NuxtLink class="btn" to="/account">用户中心</NuxtLink>
        <NuxtLink class="outline-btn" to="/ios">iOS 教程</NuxtLink>
      </div>
    </section>
  </main>
</template>
