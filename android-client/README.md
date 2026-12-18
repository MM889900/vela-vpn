# Vela Android · QA

最低 Android 13（API 33）。使用 Android Studio 打开本目录，安装 Android SDK 35、JDK 17 及 Gradle 8.11.1，执行 gradle :app:assembleDebug。依赖从 Google Maven 和 Maven Central 获取。未提交签名私钥或 Gradle 包。源码使用原生 Java 和 WireGuard Android tunnel 库。

填写自己控制的 HTTPS 根地址，登录已验证且有有效套餐的账号，选择节点并允许系统 VPN 授权。每次安装生成独立设备名，密码、登录 Cookie 和隧道密钥只在内存中使用。卸载后如需重装，可在账户中心释放原设备名额。进入后台仍须遵守 Android 电源管理策略，页面销毁时尝试断开。若进程异常，检查系统 VPN 状态。

只在获得新握手后显示连接状态。设备暂停、密钥变更、套餐过期或长时间无法验证会触发断开。验收时应检查 Wi-Fi / 蜂窝切换、DNS、IPv6、撤销授权、息屏、系统 VPN 撤销、重启和流量统计。当前版本没有常驻重连、推送和应用商店签名。

随附的 QA 包使用独立测试签名，手动构建时由 javac、D8、aapt、zipalign 和 apksigner 生成，仅包含使用的 GoBackend 原生库。重新签名的 APK 不能直接覆盖不同签名的包。第三方依赖声明见 NOTICE.txt。
