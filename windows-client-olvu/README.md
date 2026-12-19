# OLVU 3.0 Alpha 7 — 客户端字体与色彩升级

独立测试分支，沿用 https://ios3.cn 和现有 WireGuard、账号、设备、支付 API；不迁移数据库。首页采用浅底/中性连接按钮与蓝色已连接状态，布局按约 420×620 DIP 的常规窗口组织，极小窗口保留滚动辅助；菜单、线路、账户、续费、订单、客服和设置沿用同一套样式。Windows 支持浅色/深色；关闭连接后可切换模式、线路。速率来源于真实隧道计数，已连接必须通过握手检查。未启用支付时仍显示套餐价格。

### 安装、回退与测试
- 先断开原版并退出托盘；旧版与新版共用隧道与登录设置，不能同时运行。
- 解压 Windows 自包含测试包，双击 Vela.exe（需要系统管理员许可及已安装的官方 WireGuard）；若 CI 同时提供 Setup，则可直接使用安装器。安装目录 OLVUUiPreview。保持系统防护开启。
- Android APK 保留原包名 cn.ios3.vela.compat，minSdk 26；仅测试签名，若与设备上旧版签名不一致需先断开、退出账号，再卸载旧测试 APK。升级安装兼容性需真机确认。
- 回退：断开、退出客户端，再安装或启动上一版。服务器无需重启。
- 核对测试：浅色、深色、普通窗口/125% 缩放；登录、套餐余量、真实握手、流量、主动断开、模式、节点、退出重连、托盘、续费列表、支付状态、订单、工单。
- 尚无正式签名、完整断网保护、原生 Android 支付页或 iOS 客户端；生产支付渠道需独立配置与真实小额验收。不应将 Alpha 版直接作为商业正式版分发。

以下为上一版技术说明供维护者追溯。

# OLVU UI Preview (3.0 Alpha 4)

基于下列 Vela Alpha 3 源码的独立 UI 测试版；新版安装器文件名 OLVU-Setup-UI-Preview.exe，安装目录 OLVUUiPreview，沿用旧隧道名称和账号。下列 Alpha 3 说明作为技术参考；不能与旧版并行运行。预览未经正式签名、需真机验证。

# 帆行 Vela 3.0 Alpha 3

Windows x64 内部预览。客户端直接连接 https://ios3.cn ，沿用平台候选版 852cdef 的 API。无需迁移数据库或更换节点。请用有权限的测试账户，避免在生产环境误下单。真实订单由服务器结算。

## 安装与回退

1. 断开原 Vela，退出托盘。旧版与新版使用同一隧道服务 VelaDesk 和单实例锁，不能并行。
2. 在 Windows 10/11 x64 运行 Vela-Setup-3.0-Alpha3.exe。安装到 Program Files 下 Vela3Alpha3，不覆盖 2.x、Alpha 1 或 Alpha 2。各 3.0 版本共用 Windows 登录和设置，卸载前请先退出登录。已安装官方 WireGuard 的电脑会复用。否则安装器会询问是否联网从官方站点下载 0.5.3 x64 MSI，校验固定 SHA256 和 Authenticode。若下载失败，先通过 https://www.wireguard.com/install/ 安装官方版本。不要关闭系统防护。安装包未签名。
3. 打开「帆行 Vela 3.0」，同意系统权限提示。第一次登录需输入账号，登录状态独立存储。请只在私人设备勾选记住登录。会员尚未开通时可通过底部续费或工单处理。
4. 从左上角菜单进入节点线路，选择智能或手动。首次连接会尝试匹配同名设备，如已有设备请选择「软件设置」确认对应名额。无匹配且有名额时会新建设备。切换模式、节点前请先断开。
5. 回退时先断开，退出登录，关闭窗口，确认托盘退出。可直接启动原版。Windows 应用列表可卸载预览版，保留共享 WireGuard。若系统意外退出，重新启动 Vela 检查残留隧道。不要删除其他软件的隧道。

## 功能和限制

- WPF + .NET 10 自包含，登录会话由 Windows DPAPI 保护。托盘、收藏、搜索、ICMP 延迟、按套餐返回节点、握手和实时速率。延迟未知不等于故障。自动重连最多五次。软件设置可关闭重连。
- 智能分流沿用 APNIC IPv4 地址分配快照，私网与中国大陆 IPv4 段直连，其余公网 IPv4 走隧道。分配地未必是实际位置。IPv6 配置双半段隧道路由，实际可达性取决于隧道与系统。全局模式使用双栈默认路由。未实现独立断网保护，不承诺无 DNS 或 IPv6 泄漏。规则未自动升级。来源和条件见 APNIC.txt，管理员可运行 python routes.py <APNIC文件路径> 后重新编译。
- 续费按后台返回的套餐与渠道展示，生成真实订单。EPay 收银台由浏览器打开或显示 URL 二维码，USDT 展示地址二维码与独立金额。收款方、币种和金额须单独核对。订单和客服显示最近一页，支付检查查询服务器订单状态。注册和找回密码使用网站。客户端不接触商户密钥。
- Alpha 仍以管理员身份运行，未完成常驻低权限架构、自动更新、后台版本管理、地区负载展示、开机启动、中英文切换或正式签名。未改动服务器，不建议向付费客户分发。

## 复现构建

安装 .NET 10 SDK、Python 3、NSIS 3 Unicode。进入源码目录执行以下命令。发布目录应为空且位于源码目录外。请为正式发布重新核对运行时安全更新、依赖许可证和签名。

~~~powershell
dotnet run --project tests/Tests.csproj
dotnet publish Vela.csproj -c Release -r win-x64 --self-contained true -o ../publish
Copy-Item LICENSE,APNIC.txt,QRCoder-LICENSE.txt ../publish
Copy-Item "$HOME/.nuget/packages/microsoft.netcore.app.runtime.win-x64/10.0.0/LICENSE.TXT","$HOME/.nuget/packages/microsoft.netcore.app.runtime.win-x64/10.0.0/THIRD-PARTY-NOTICES.TXT" ../publish
Copy-Item "$HOME/.nuget/packages/microsoft.windowsdesktop.app.runtime.win-x64/10.0.0/LICENSE" ../publish/WPF-LICENSE
python manifest.py ../publish
makensis /DBUILD=../publish Setup.nsi
~~~

自研代码见 LICENSE。QRCoder 使用 MIT，见 QRCoder-LICENSE.txt。安装目录包含 .NET 许可和第三方声明。WireGuard 由用户单独授权安装。MSI 校验值来源为 microsoft/winget-pkgs 的 WireGuard.WireGuard 0.5.3 x64 清单。

## 极简界面
窗口改为窄版。左上角打开个人中心、节点线路、套餐续费、订单、工单、设置。点击菜单外或 Esc 收起。首页隐藏速率和流量明细，余量在个人中心。点击模式仅在断开时生效。自动优选使用 ICMP，应实机确认首次连接、设备名额与权限。

## Alpha 3 续费页修复
有上架套餐且未开放支付时展示全部套餐和三个周期的价格，支持刷新及联系客服。没有上架套餐时单独提示。配置渠道后点击刷新即可恢复原下单流程。


