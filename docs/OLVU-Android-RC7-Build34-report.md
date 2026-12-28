# OLVU Android RC7 Build 34 稳定性重构报告（2026-12-28）

独立测试包，未覆盖官网、未开启自动更新。Windows 26 未动。
APK `OLVU-Android-34-test.apk`，39,623,480 字节，
SHA256 `502a2fb4c3cb6fe7f55c8e9b8a5e221acf19f83a582332160fba50e3f9a0a8b6`，
versionCode 34，versionName 3.0.0-rc.7，minSdk 26，包名 cn.ios3.vela.compat，
证书 SHA256 `b3bc30e4702b4a14d73030a9b3fe37704a2ad849cb00b96ff9815c0c16e58e99`
与 Build 30–33 相同，理论可覆盖升级保留登录/配置（真机未验）。

## 根因（代码审查；无真机 logcat/tombstone）
1. **自动退出登录**：`requestText` 非同步，`retrying` 为普通 boolean。
   多线程并发请求同时 401 时会并发 `auth/refresh`；刷新令牌轮换后，
   旧令牌的刷新返回 401，代码直接 `vault.clear()` + 清 Cookie → 被登出。
   另 `storeSession()` 只要没在 CookieStore 找到 vela_refresh（路径/时序）
   就 `vault.clear()`，一次保存失败即删掉已保存登录。
2. **协议切换闪退**：Build 33 已串行化双 VpnService 生命周期（见 33 报告）；
   本机仍无 32/33 真机崩溃日志，native 层根因未确认。
3. **锁屏/后台断线**：WireGuard 的 GoBackend VpnService 无前台通知、
   manifest 无 foregroundServiceType，后台易被系统回收；OlvuVpn 有前台服务。
4. 桌面标签仍为 "OLVU RC5"。

与 Hiddify 的差异（设计层）：Hiddify 单一 sing-box core + 统一连接状态机 +
前台服务保活；OLVU 双 core（WG GoBackend + sing-box OlvuVpn）双 VpnService，
状态分散在 MainActivity 多个 boolean（up/busy/waitingRetry/running），
这是切换竞态的结构性来源。未复制 Hiddify 代码，保留 OLVU 自研客户端。

## Build 34 修改
- `requestText` 改 `synchronized`：所有 API 请求串行，刷新令牌轮换不再并发
  竞争，CookieStore 不再并发读写（递归 401 重试为重入锁，安全）。
- `storeSession` 失败不再 `vault.clear()`：网络/时序异常不删登录凭据，
  仅提示本次未保存。
- 新增 `ConnState.java` 统一连接状态机（IDLE/CONNECTING/CONNECTED/
  SWITCHING/RECOVERING/DISCONNECTED），非法转换拒绝并记录；切换锁单赢家；
  ProtocolSwitch 接入，诊断导出含状态历史。
- 新增 `KeepAlive.java`：WireGuard VpnService onCreate 启动前台通知；
  manifest 给 WG service 加 `foregroundServiceType=systemExempted`。
- 诊断导出增加 Android 11+ `ApplicationExitInfo` 历史退出原因
  （区分崩溃/被杀/ANR），build 标识更新为 34。
- 应用标签 "OLVU RC5" → "OLVU"；versionCode 33→34。
- 保留 33 的串行切换、三目标探活、冷却、脱敏崩溃/切换日志。

## 已实测（自动化，非真机）
- JVM 状态机测试：100 次 CONNECTING→CONNECTED→SWITCHING→CONNECTED
  循环全 PASS；非法转换 IDLE→CONNECTED 被拒绝；
  20 线程并发 beginSwitch 恰 1 个赢家。
- 冷却隔离测试：跨节点/跨网络不串扰，自动过滤冷却协议，
  成功后清冷却，PASS。
- javac --release 8 + D8 --min-api 26 编译成功；apktool 组装成功；
  zipalign -c 通过；apksigner verify 通过，证书与 30–33 一致；
  aapt versionCode 34 / 标签 OLVU；解包确认 classes4 含
  ConnState/KeepAlive/ProtocolSwitch/Stability。

## 未实测（不得视为通过）
本机无 /dev/kvm、无 Android 设备/模拟器、无可用测试账号，以下均未做：
真机连续协议切换 100 次、连接/断开 100 次、网络切换 30 次、
弱网/断网恢复 20 次、后台 2 小时、覆盖安装保留登录、
三协议真实公网访问、锁屏保活效果、自动退出登录是否根除。
需 kan 真机覆盖安装 34 后按上述项目验证；若仍闪退，
导出诊断（含 exit reason 与状态历史）并抓 logcat。
官网 Android 31 下载入口恢复为 30、暂停推送，属官网发布操作，
需父 agent 执行（本任务未改官网）。
