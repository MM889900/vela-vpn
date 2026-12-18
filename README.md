# 帆行 Vela VPN · 2.0.0-rc.1

[候选版安装、易支付、SMTP、节点与备份手册](platform/docs/RC1.md) · [Android 客户端](android-client/README.md) · [Windows 客户端](windows-client/README.md)

本版新增 EPay 经典协议、加密商户与发信配置、节点指标、财务汇总、定时备份和客户端更新。测试签名、模拟收款和实验环境验证的适用范围见手册。原始项目代码采用 MIT，外部组件按各自许可证分发。

基于 Nuxt 3、Vue、TypeScript、Pinia、Tailwind CSS 和 Prisma 的独立订阅平台。控制端使用 MySQL 8，Linux 节点通过 WireGuard 提供网络连接。客户端使用 WireGuard 或 Mihomo。

| 路径 | 用途 |
| --- | --- |
| [platform](platform/README.md) | 平台，含网站、后台、订单、签名回调、一级返佣、Docker Compose 与部署说明 |
| [platform/node](platform/node) | 节点程序和专用 Linux 服务器的安装脚本 |
| [windows-client](windows-client/README.md) | Windows x64 测试客户端，含源码、构建、安装、握手判断与故障恢复说明 |
| [windows-test](windows-test/README.md) | 本机体验版，已合入 1.0.1 套餐选择和模拟换购补丁 |
| [patches/windows-1.0.1](patches/windows-1.0.1) | 旧 Windows 体验版的原地更新工具，新下载者无需运行 |

## 一键部署 VPS 节点

在正式版后台选择「节点管理 → 一键部署节点」，生成仅限一次使用的命令，在独立 Debian 或 Ubuntu VPS 上执行。需要 HTTPS 控制端，详情见[部署与故障恢复](platform/README.md#节点部署)。Windows 体验版仍为本机模拟环境。

## Windows 本机测试

启动 Docker Desktop 的 Linux 容器引擎，在 windows-test 目录双击 1-Start.cmd。启动窗口会显示随机生成的账号密码。测试入口为 http://127.0.0.1:3188/auth 。本机体验版模拟收款，不会向真实支付机构发起扣款。禁止将体验版暴露到公网。更新后的测试版允许模拟换购并保留剩余流量和时间。

## 平台部署

先阅读 [平台安装说明](platform/README.md) 和 [验证记录](platform/docs/VERIFICATION.md)。从 platform 目录配置独立的数据库、域名、密钥和发件服务。易支付由管理员在网页配置。平台与体验版各自独立，不要复用数据库和环境文件。

## 验证状态

已在隔离环境测试构建、数据库迁移、模拟支付通知、订阅与返佣。真实商户收款、公网隧道、容量和恢复演练仍待验证。依赖审计记录见 [npm-audit.json](platform/docs/npm-audit.json)，公开运营前请复查风险和适用要求。请勿提交本机凭据、真实设备配置、交易数据和数据库备份。

## 许可

原创代码使用 [MIT](LICENSE) 许可。第三方组件的许可见 [依赖清单](platform/docs/DEPENDENCIES.md)。
