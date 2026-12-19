#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p out
version=v1.12.12
go mod download -json github.com/sagernet/sing-box@$version > out/module
cp -r "$(python3 -c 'import json;print(json.load(open("out/module"))["Dir"])')" out/core
chmod -R u+w out/core
cp out/core/LICENSE out/COPYING
cd out/core
go mod download
tags=with_utls,with_gvisor,with_v2ray_api
case "$1" in
android)
 python3 - <<'PY'
from pathlib import Path
p=Path("protocol/tun/inbound.go")
s=p.read_text()
assert "tunInterface, err = tun.New(tunOptions)" in s
s=s.replace('tunInterface, err = tun.New(tunOptions)','tunOptions.FileDescriptor, err = strconv.Atoi(os.Getenv("OLVU_TUN_FD")); if err != nil { return err }; tunInterface, err = tun.New(tunOptions)')
p.write_text(s)
PY
 mkdir mobilebridge; cp ../../bridge.* mobilebridge/
 export GOOS=android CGO_ENABLED=1
 for pair in arm64:arm64-v8a:aarch64 arm:armeabi-v7a:armv7a x86_64:x86_64:x86_64; do
   IFS=: read -r arch abi target <<<"$pair"
   export GOARCH="${arch/x86_64/amd64}"
   export CC="$ANDROID_NDK_HOME/toolchains/llvm/prebuilt/linux-x86_64/bin/${target}-linux-android$([ "$arch" = arm ] && echo eabi)26-clang"
   out="../../../android-compat/app/src/main/jniLibs/$abi"; mkdir -p "$out"
   go build -ldflags="-s -w -extldflags=-Wl,-z,max-page-size=16384" -tags "$tags" -buildmode=c-shared -o "$out/libolvu.so" ./mobilebridge
   rm "$out/libolvu.h"
 done
 cp LICENSE ../../../android-compat/app/src/main/assets/COPYING-core.txt
 ;;
linux)
 go build -tags "$tags" -ldflags="-s -w" -o ../olvu-core ./cmd/sing-box
 mkdir -p readusage; cp ../../usage.go readusage/
 go build -tags "$tags" -ldflags="-s -w" -o ../olvu-usage ./readusage
 ;;
windows)
 GOOS=windows GOARCH=amd64 CGO_ENABLED=0 go build -tags "$tags" -ldflags="-s -w" -o ../olvu-core.exe ./cmd/sing-box
 ;;
esac
