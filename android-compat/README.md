# OLVU UI Preview (Android)

兼容测试版包名和平台保持不变；界面升级、版本码 4。保留 API 26 和现有分流规则，测试签名与旧 APK 可能不同，未正式发布。

# Vela Android 3.0 Alpha 3 兼容测试版

保留 Alpha 2 的平台、WireGuard、账密登录、套餐/设备/节点授权、智能/全局切换。
最低 Android 8.0（API 26），优先测试 Huawei Mate 20 HarmonyOS 4.0 的 Android 兼容层。
采用原 WireGuard tunnel 1.0.20260102（上游 minSdk 24），编译 SDK 36，AGP 8.10.1，
Gradle 8.11.1，JDK 17，启用 core library desugaring。替换 Android 旧版不可用的 readNBytes。
包名 cn.ios3.vela.compat，与 Alpha 2 独立，避免不同测试签名的覆盖冲突。
本测试版需用测试账号和有效套餐验收，不是正式发布签名。
手机安装、打开、VPN 授权、握手、真实网络、后台恢复均需真机验证。
不修改 Vela VPS 数据库、节点、支付和网站文件。构建需从 Google Maven 和 Maven Central 下载依赖。

构建：在本目录执行 gradle :app:assembleDebug。安装 app/build/outputs/apk/debug/app-debug.apk。
如系统提示错误，记录手机 API 级别与安装错误，禁止关闭手机安全防护来绕过兼容性问题。
第三方许可见 LICENSE-APACHE.txt 与 NOTICE.txt。

