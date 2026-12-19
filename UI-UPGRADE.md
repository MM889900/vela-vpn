# OLVU UI upgrade — first preview

## Scope and acceptance
- Starting points: Windows 3.0 Alpha 3 source archive and Android compatibility branch `98195c8f8591f075550b538e2897f17b81a72134`.
- OLVU wordmark and open-ring symbol. Blue #3157CE, titanium #141619, paper #F5F7FA, silver #B6C0CC. Native appearance assets, no proprietary UI clone.
- Windows: revised login/home/route/renewal/settings styling; clear primary connect and disconnect action, current route and membership/remaining quota on the home page. Verified handshake is required for connected state. Existing I/O, DPAPI, WireGuard service, payment logic and split route resource unchanged.
- Android: login, compact home, independent menu/routes/member/settings views, real selected node and quota. Existing API, package identifier, minSdk 26, device preference name, tunnel name and route asset preserved. Connected state only after a new verified handshake; stale node selection cannot silently choose another node. Renewal remains HTTPS website entry (not native payment). No automatic latency selection is claimed for Android.
- Android preview version code 4; original package cn.ios3.vela.compat retained. Existing APK may have been signed with a different QA key; Android refuses a mismatched signature. Do not uninstall a working version casually; device identity may be lost if app data is removed.
- Windows independent installer path/name. Shared Vela tunnel and authentication registry kept deliberately; exit old and new clients before switching. Preview not intended for paid distribution; main/server not changed.
- Tests before release: clean install; 320–450 dp Android viewport, larger font, landscape, Android 8/Huawei; Windows DPI 100/125/150/200%; no-node and no-plan; payment browse-only and checkout; select node, Smart/Global, valid/invalid handshake, pause or quota expiry, disconnect/network recovery. Verify real traffic separately. Test certificate, trademark clearance, complete dark theme, iOS and macOS are future release gates.

## Build
Windows: .NET 10 SDK, `dotnet run --project windows-client-olvu/tests/Tests.csproj` then `dotnet publish windows-client-olvu/Vela.csproj -c Release -r win-x64 --self-contained true`. The installed program is still Vela.exe for compatibility; OLVU is the product label. For installer packaging follow the original README with new Setup.nsi names.

Android: JDK 17, Android SDK 36, Gradle 8.11.1, `cd android-compat && gradle --no-daemon :app:assembleDebug`. Debug signing only. Existing API base remains https://ios3.cn.


## Alpha 6 统一优化
Windows：420×650 DIP 目标窗口，206 DIP 连接区域，中性未连接、蓝色已连接、握手等待提示、时间与真实速率；图标导航、整行线路入口、紧凑会员卡、搜索与收藏、浅深色、订单状态中文化。
Android：同一品牌状态视觉、210 DP 连接区域、紧凑线路与会员余量。保留 Android 8.0/API 26 和原包名；订单/续费仍由官网处理，不宣称原生支付。
首页一屏为正常视口目标；系统缩放或长文本时保留滚动。服务器、原有授权、路由、账单、隧道逻辑未变。GitHub CI 验证构建与现存业务测试；真机视觉、断网及生产付款需另行验收。


## Alpha 7 字体与视觉规范
- Windows Segoe UI + Microsoft YaHei UI 回退，Android 系统 sans-serif + medium，字号单位分别为 DIP/SP，尊重系统显示缩放。品牌 26、主连接 18、节点 16、状态/会员 15、正文/按钮/数值 14、次级信息 13、标签最低 12。
- 主文字 #141619、次级 #525D6B、辅助 #626C79（为小字号提高对比度）、品牌 #3157CE、状态绿 #16865D；Windows 深色采用独立高对比色。状态与连接时间分别排版。
- 双端简化连接环，放大主操作区域；Windows 620 DIP 目标窗口，保留小窗口滚动；连接中模式仍锁定但保持清晰选中状态。
- 此次不修改后端、隧道、支付、线路选择、授权、账号逻辑；官网与 iOS 未同步。


## Android Alpha 8 设备绑定修复
重新安装测试 APK 会清除随机设备名称。若旧 Android 记录已占用名额，平台 device/add 返回 400；现有客户端此前隐藏具体错误。新版使用实际设备列表、名额、暂停状态及本机绑定记录决定是否复用或创建。重装后由用户明确确认旧 Android 记录（仅识别旧版自动生成的 Android-8位十六进制名称），不自动选择电脑、删除设备或绕过名额。服务器仍最终决定授权。错误响应仅显示白名单消息和接口阶段，禁止输出原始响应或密钥。测试包括名额已满、暂停、旧手机绑定及拒绝电脑绑定。此修复不能凭空增加设备额度；如旧记录全部不可用，请通过官网正常管理设备。未改变生产服务。


## UI 9 — independent device management
- Windows, Android and the account portal show bound/allowed counts, editable display names, client-reported platform/model/version, creation time, most recent config request and node activity. No historical login time is invented.
- Rename stores a separate label; it never changes the old identity, WireGuard keys or subscription URL. Pause retains the slot; remove frees it and revokes the peer on subsequent sync. Confirm before revoking a device. Local connected devices are disconnected before pausing/removing.
- Older records remain readable: missing metadata is unknown, and current device is determined only by the local binding/selection. Old servers remain usable via the account response, without rename.
- Device data is scoped to the authenticated member. Never expose keys or URLs in the new inventory endpoint.
- Schema patch adds five nullable columns. Back up and migrate the database before activating the server build. Preserve production-only website download patches and environment; do not blindly replace the running tree. No deployment from the preview branch is automatic.
- Debug Android packages are not release-signed and may require uninstall/reinstall if the signing certificate changes; bind the correct existing phone record, do not delete a working desktop record.
- Real hardware and production rollout require separate verification.
## Android UI 10 — native shop and navigation
- Home, menu, routes, member and device management use the OLVU card/list visual language. Connection duration and real sampled transfer rate appear only on the home screen.
- All renewal entry points (including device management) lead to the native plan catalog. Show real monthly/quarterly/yearly prices even when no channels are enabled. Active subscriptions can only renew identical rights under existing server policy.
- Native payment method selection, fee/total breakdown, explicit order confirmation and order history with pagination. Retry the same in-memory idempotency key after an ambiguous order request; use the existing server ownership checks and payment callbacks.
- HTTPS hosted checkout opens only from the explicit payment button, without copying auth cookies into a browser or embedding credentials. USDT/TRC20 uses server-returned address/amount with copy actions. Do not pay expired orders. Poll pending orders in the foreground with a bounded retry count; on returning from the checkout, query the server again.
- Server and database unchanged. Live payment needs a configured channel; APK uses preview signing, not release signing. Real device visuals and live gateway payment remain manual acceptance steps.
## Android UI 11 — refined sign-in
- White login screen with a centered OLVU brand lockup, outlined labeled fields, clear focused/error states, native password visibility control, and a single primary login button.
- Keyboard next/done, validation, loading feedback, and platform errors inside the login form. Prevent repeated submission. Password is masked on backgrounding, cleared on successful login/logout, and never persisted by the app.
- Registration and password-recovery links go directly to their corresponding existing website flows. This is a login UI-only release: authenticated screens, tunnel logic, commerce APIs and production configuration remain unchanged.
## Android UI 12 — restrained multicolor menu and restored native help desk
- Remove the redundant “我的 OLVU” heading while keeping the brand lockup. Menus use category-specific subdued accents, light tint backgrounds, consistent line weight and dark labels. Non-menu screens retain their existing brand colors.
- Restore the user-facing 在线客服 destination. Users can submit a text ticket, refresh and page through their own tickets, and read staff replies and actual server timestamps. This is an asynchronous help desk rather than live agent chat.
- Keep the draft on uncertain submissions; clear it only after server-confirmed creation. Require 1–1500 characters, avoid asking for credentials, clear private draft/history on logout. Reuse the authenticated bounded HTTPS transport; requests for ticket arrays use the real existing endpoint.
- Login, tunnel, renewal, device authorization, platform and database configuration unchanged.