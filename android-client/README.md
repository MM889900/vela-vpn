# OLVU Android client (RC7)
Patch sources compiled into classes4.dex (Stability, ProtocolSwitch,
ConnState, KeepAlive, NativeCheckout) plus smali patches documented in
docs/OLVU-Android-RC7-Build34-report.md. Original Android project source
is unavailable; builds use apktool tree + same signing keystore
(keystore/password never committed).
Build: javac --release 8 (android.jar + stubs) -> d8 --min-api 26 ->
classes4.dex -> apktool b -> zipalign -> apksigner (same cert as Build 30).
