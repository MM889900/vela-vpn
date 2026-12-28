# RC7 Build 25 后续 7 项证据（2026-12-28）

## Shadowsocks 真实联网（隔离实测，非生产账号）
- 环境：日本服务器 日本节点出口IP，临时端口 24445（127.0.0.1），olvu-core（sing-box），
  method=2022-blake3-aes-256-gcm，EIH 格式 serverPassword:userPassword，测试密码随机生成、测后删除。
- 时间：2026-12-28T10:57:19Z
- 经 SS SOCKS 出口 IP：日本节点出口IP
- 经 SS 访问 https://www.google.com：HTTP 200
- 错误用户密码：连接失败（被拒绝，符合预期）
- 清理：临时进程已杀、临时目录已删，24445/11080/11081 无监听；生产 24443/24444 未动。
- 未验证：生产账号 SS 连接（需 kan 实机），不得视为通过。

## 单目标检测误断线复现（逻辑层）
- 旧版 ProxyEngine.Probe（Build 24 备份源码）：仅连接 1.1.1.1:443 并做 one.one.one.one TLS，
  失败即判定整条通道不健康；core 日志 disabled=true，失败无日志。
- 复现：目标结果 {1.1.1.1: 失败, 8.8.8.8: 成功, 9.9.9.9: 成功} 时
  旧逻辑 healthy=false（误断线），新逻辑（三目标任一成功）healthy=true。
- 新版 Targets：1.1.1.1/one.one.one.one、8.8.8.8/dns.google、9.9.9.9/dns.quad9.net 并行，
  任一成功即健康（ProxyEngine.cs TestAddress）。
