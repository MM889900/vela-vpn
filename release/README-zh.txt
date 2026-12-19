OLVU Agent 2.1.0 RC1 | Linux amd64 | 仅用于独立测试节点
先备份平台数据库，在测试环境部署 OLVU-RC1-Source.zip 中的 platform 并执行项目的 Prisma migrate deploy（包含 202612200001_transports）。不可只复制客户端。随附安卓包连接 ios3.cn，使用独立测试域名时需从源码修改 API 地址并重新构建。
在测试后台创建一次性节点邀请码。准备空闲 Ubuntu 24.04 x86_64 公网 VPS。setup.sh 会安装软件、配置 WireGuard、网络转发、防火墙和 systemd，勿在现有业务机器直接执行。
解压后进入本目录，把下面两个示例域名换成你的测试平台和自有 TLS 1.3 服务域名。先执行 sudo -v，再逐行执行。
chmod 755 olvu-core olvu-usage
sha256sum -c SHA256SUMS
sudo -v
read -rsp '邀请码 ' CODE; echo
printf '%s\n' "$CODE" | sudo bash setup.sh --auto https://panel.example.org 51820
unset CODE
sudo env OLVU_TLS_HOST=tls.example.org bash enable-proxy.sh
sudo systemctl status vela-agent
sudo journalctl -u vela-agent -n 30 --no-pager
每步成功再继续。开放 UDP 51820、TCP 24443、TCP/UDP 24444；本机统计端口 39851 不对外开放。不要分享 /etc/vela-agent 下的密钥和环境文件。
测试双端连接、切网、锁屏、断线、设备解绑及流量统计。成员变化可能导致代理进程短暂重启。回退至 WireGuard 时执行
sudo mv /etc/vela-agent/transport.json /etc/vela-agent/transport.json.off && sudo systemctl restart vela-agent
并在后台确认新增协议已停止下发。以上操作不会卸载 WireGuard。
内含 sing-box v1.12.12，授权见 COPYING 和 GPL-3.txt。配套源码见 OLVU-RC1-Source.zip。CI 缓存过期后可参考 engines/build.sh 分别构建 linux、windows、android 内核。
