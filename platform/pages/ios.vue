<template>
  <main class="wrap py-12">
    <article class="box max-w-3xl mx-auto space-y-6">
      <p class="kicker">iOS · SHADOWROCKET</p>
      <h2>iPhone / iPad 连接教程</h2>
      <p>
        OLVU 暂未上架 iOS 客户端。iPhone 和 iPad 现阶段通过 Shadowrocket
        订阅连接；Shadowrocket 需要用户自行从 App Store 获取，OLVU
        不代售应用，也不共享 Apple ID。
      </p>
      <ol class="list-decimal pl-6 space-y-3">
        <li>登录用户中心，确认套餐有效，并为 iPhone 或 iPad 添加一台设备。</li>
        <li>在该设备卡片中点击「复制 Shadowrocket 订阅」。</li>
        <li>
          打开 Shadowrocket，点击右上角「+」，类型选择「Subscribe / 订阅」。
        </li>
        <li>粘贴订阅地址并保存，等待节点更新完成。</li>
        <li>选择延迟较低的节点，首次连接时允许系统 VPN 授权。</li>
        <li>日常使用建议选择规则模式；需要更多流量走线路时再切换全局模式。</li>
      </ol>
      <section class="space-y-3">
        <h3>连不上时先检查</h3>
        <ul class="list-disc pl-6 space-y-2">
          <li>复制的是 Shadowrocket 订阅，不是 Mihomo 订阅。</li>
          <li>套餐未到期、流量未用完，设备授权没有暂停。</li>
          <li>在 Shadowrocket 中手动更新订阅，再重新测延迟。</li>
          <li>切换 Wi-Fi / 蜂窝网络，或换一个节点测试。</li>
          <li>订阅泄露或换设备时，先在用户中心重置或移除旧设备。</li>
        </ul>
      </section>
      <div class="actions">
        <NuxtLink class="btn" to="/account">去用户中心复制订阅</NuxtLink>
        <NuxtLink class="outline-btn" to="/status">查看节点状态</NuxtLink>
      </div>
    </article>
  </main>
</template>
