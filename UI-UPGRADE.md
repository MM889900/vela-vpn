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
