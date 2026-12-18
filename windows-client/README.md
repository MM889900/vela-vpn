# 帆行 Vela Desktop · Windows x64 测试版

这是自研的 Windows 控制程序，使用 Windows Forms 和 .NET Framework，网络隧道由另行安装的 [WireGuard for Windows](https://www.wireguard.com/install/) 提供。没有内置公共节点或商户密钥，没有捆绑第三方驱动。仅在可信的测试电脑和自己的站点上使用。本次编译件未做 Windows 数字签名，尚未验证真实 Windows 服务、网络切换和公网握手。不要关闭系统防护来运行程序。

## 候选版更新

平台地址默认 https://ios3.cn，可改成自己的 HTTPS 根地址。双击 Install.cmd 后按系统提示授权。启动时如缺少 WireGuard 会提供官方网站入口。勾选记住登录后，用当前 Windows 账户的 DPAPI 加密保存站点和刷新令牌，保存在 HKCU 软件项 VelaDesktop。退出登录会清除记录，普通关闭保留所选会话。公共电脑请勿勾选。

最小化进入托盘，双击图标还原。显示套餐已用比例、握手状态、时长与本次上下行速率。网络异常触发最多五次延迟重连，间隔 5、10、20、40、80 秒。可以取消，授权失效时停止。掉线和重连期间流量可能经普通网络发送。

## 运行条件

- 64 位 Windows 10 或 11，.NET Framework 4.8，管理员权限。先安装官方 WireGuard x64，确认默认目录中有 wireguard.exe 和 wg.exe。
- 部署本次更新后的 platform，配置可访问的 HTTPS 域名。Windows 本机体验版 127.0.0.1:3188 无法用于真实隧道。
- 使用独立的测试账号。先在网站完成注册、邮箱验证；管理员可在用户与订阅里手动授予测试套餐。至少一个匹配等级的网关应在线且 UDP 可达。

## 使用

1. 如果从 GitHub 下载源码，进入 windows-client，运行 build.cmd 编译和测试。若已下载包含 Vela.exe 的测试包，解压到普通文件夹，可跳过编译。
2. 检查来源及文件校验值后右键 Install.cmd，选择「以管理员身份运行」。它把程序复制到 Program Files 下的 VelaDesktop 并创建公共桌面快捷方式。安装包不修改防火墙或开机自启。也可直接以管理员身份运行 Vela.exe。
3. 右键桌面 Vela，以管理员身份运行。只填写自己信任的站点源地址，例如 https://vpn.example.com，不要包含 /admin 或 /account。输入用户邮箱、密码并登录。连接时使用独立设备名额，不要和其他设备共用。
4. 选择自动或手动节点后点击「连接」。自动选择会向符合套餐的节点发送 ICMP 探测，未测得延迟时按列表顺序尝试第一个节点。测速可能暴露本机出口 IP 给节点。程序仅在匹配到当前节点的新 WireGuard 握手后显示连接成功。切换前先断开。
5. 点击「断开连接」或正常关闭程序会尝试卸载 VelaDesk 隧道服务并删除临时配置。断开后网络恢复原有路由。该版本没有永久断网保护，异常退出可能留下运行的服务。下次启动会检查残留的本应用配置。

## 验收与排查

- 先在测试机连接，确认节点、最近握手、网页出口和 DNS，检查 IPv6、断网重连、休眠恢复和多用户切换。显示的流量是本次隧道计数，计费用量以平台为准。
- 在用户中心暂停设备，确认节点在下次同步时移除授权，客户端在检查到授权变化时断开。恢复授权需要重新点击连接。流量用尽、到期、重置设备密钥、节点失效或长时间无法复核权限时也会尝试断开。
- 若服务状态异常，请在管理员 PowerShell 查看 `Get-Service 'WireGuardTunnel$VelaDesk'` 和 `& "$env:ProgramFiles\WireGuard\wg.exe" show VelaDesk`。先用程序正常断开。仅在确认该服务属于本应用且无法正常清理时执行 `& "$env:ProgramFiles\WireGuard\wireguard.exe" /uninstalltunnelservice VelaDesk`。不要移除其他隧道。
- 运行时私钥位于 %ProgramFiles%\VelaDesktop\Tunnel\VelaDesk.conf，仅授予本机管理员和 SYSTEM 权限。不得发送该文件或放进代码仓库。程序不会保存登录密码。卸载前先确认服务已停止并退出应用，再移除程序目录和桌面快捷方式。
- 未签名测试版请勿分发给付费用户。生产发布前增加签名、升级验证、故障恢复和权限分离，并完成真实环境验收。
