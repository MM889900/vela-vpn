<template>
  <main class="wrap py-12">
    <article class="box max-w-3xl mx-auto space-y-6">
      <p class="kicker">iOS · FREE CLIENTS</p>
      <h2>iPhone / iPad 连接教程</h2>
      <p>
        OLVU 暂未上架 iOS 客户端。iPhone 和 iPad 推荐使用免费客户端导入 Mihomo
        订阅：
        <b>Clash Mi</b>、<b>Karing</b> 或 <b>Hiddify</b>。 已购买 Shadowrocket
        的用户，也可以使用 Shadowrocket 订阅。
      </p>
      <section class="space-y-3">
        <h3>推荐客户端</h3>
        <ul class="list-disc pl-6 space-y-2">
          <li><b>Clash Mi</b>：免费，适合导入 Mihomo 订阅。</li>
          <li>
            <b>Karing</b>：免费，支持 Clash、V2Ray、sing-box 等订阅，也可使用
            Mihomo 订阅。
          </li>
          <li><b>Hiddify</b>：免费开源，支持多种订阅。</li>
        </ul>
        <p class="quiet">
          这些 App 在中国大陆区 App Store 可能搜不到，通常需要美区、港区或台区
          Apple ID。OLVU 不代售应用，也不共享 Apple ID。
        </p>
      </section>
      <ol class="list-decimal pl-6 space-y-3">
        <li>登录用户中心，确认套餐有效，并为 iPhone 或 iPad 添加一台设备。</li>
        <li>
          在设备卡片中点击对应客户端的「一键导入」。若未成功打开客户端，请点击相应的复制按钮：Clash Mi 使用「复制 Clash Mi 订阅」，Shadowrocket 使用「复制 Shadowrocket 订阅」，其他客户端使用「复制 Mihomo 订阅」。
        </li>
        <li>若选择手动导入，请在对应客户端中添加订阅并粘贴链接；Shadowrocket 选择 Subscribe 类型。</li>
        <li>更新订阅后选择延迟较低的节点（名称带 VLESS 或 SS），首次连接时允许系统 VPN 授权。Clash Mi / Karing / Hiddify 默认「自动选择」会挑延迟最低的可用节点。</li>
        <li>日常使用建议选择规则模式；需要更多流量走线路时再切换全局模式。</li>
      </ol>
      <section class="space-y-3">
        <h3>连不上时先检查</h3>
        <ul class="list-disc pl-6 space-y-2">
          <li>Clash Mi 优先使用专用 YAML 链接（.yaml）；Karing、Hiddify 使用通用 Mihomo 订阅。</li>
          <li>套餐未到期、流量未用完，设备授权没有暂停。</li>
          <li>请将客户端更新至最新稳定版。如一键导入未拉起客户端，可先打开客户端，再手动粘贴专用订阅链接，更新后重新测试。</li>
          <li>如果节点列表里没有 VLESS / SS 节点，说明客户端里还是旧订阅：请在客户端中手动更新订阅，或删除该订阅后重新一键导入。</li>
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
