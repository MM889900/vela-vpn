# OLVU Android RC8（Build 32）原生核心兼容修复

这是针对已签名的 RC7（Build 31）APK 的精确 DEX 补丁源码，不是完整安卓客户端源码，也不会部署或修改网站主分支。

## 修复与限制

- 延迟初始化 WireGuard，按协议选择原生核心；进程生命周期中只允许一个独立 Go 运行时。
- 保留 RC7 其余类、登录、界面和服务逻辑。VLESS 与 Shadowsocks 共用核心；WireGuard 与 VLESS/SS 之间切换需要先完全退出并重新打开应用。
- 版本号：3.0.0-rc.8 / Build 32。原 Build 30 使用不同签名，升级到此候选版必须卸载重装。
- 验收（2026-12-27）：1,000 轮策略模拟通过；MuMu Android 15 上使用 VLESS/SS 核心连接连续 35 分钟以上，同一应用进程、无崩溃，5/20 分钟两次前后台切换正常。未宣称三种协议均实测或物理设备均通过。
- 签名测试 APK SHA-256: `d8d30e9c108f6c558b9c7406f8f7f7044a69783f75614f70ba4eac51b1121668`。旧官网仍为 Build 30；未上线。

## 文件及构建参考

需要用户持有的原始签名 RC7 APK（pack.py 会核验 SHA-256），JDK 21、Android SDK 的 android.jar、WireGuard Android AAR 的 classes.jar、R8/D8、dexlib2、Guava 32.1.3-jre、jsr305 3.0.2。将这些依赖分别放入 deps/android.jar、wg.jar、r8.jar、dexlib.jar、guava.jar、jsr.jar（不包含任何签名材料）。
在本目录中执行：

```sh
mkdir -p test-classes helper-classes helper-dex
javac -d test-classes helper/cn/ios3/vela/NativeEnginePolicy.java PolicyTest.java
java -cp test-classes cn.ios3.vela.PolicyTest
unzip -p RC7-signed.apk classes3.dex > base.dex
javac --release 8 -cp deps/android.jar:deps/wg.jar -d helper-classes helper/cn/ios3/vela/*.java
jar cf gate.jar -C helper-classes .
java -cp deps/r8.jar com.android.tools.r8.D8 --lib deps/android.jar --classpath deps/wg.jar --min-api 23 --output helper-dex gate.jar
javac -cp deps/dexlib.jar:deps/guava.jar:deps/jsr.jar PatchGate.java
java -cp .:deps/dexlib.jar:deps/guava.jar:deps/jsr.jar PatchGate
python3 pack.py RC7-signed.apk RC8-unsigned.apk
```

补丁严格校验匹配次数与类数量；不符合预期时停止。使用 Android SDK 的 zipalign 和 apksigner 在可信的签名环境中完成对齐、签名和验收；密钥及口令不应进入 GitHub。以上是源码构建参考，生成的 APK 仍须再次验证后方可发布。
