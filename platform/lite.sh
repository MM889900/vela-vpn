#!/usr/bin/env bash
# First installation on a small, dedicated host. No DNS, firewall or service changes in check mode.
set -euo pipefail
cd -- "$(dirname -- "$0")"
umask 077
die() { echo "停止：$*" >&2; exit 1; }
mode=${1:-check}
domain=${2:-}
ip=${3:-}
[[ "$mode" == check || "$mode" == install ]] || die '用法：bash lite.sh check|install 域名 公网IPv4'
[[ "$domain" =~ ^[a-z0-9][a-z0-9.-]*\.[a-z]+$ && "$ip" =~ ^[0-9]+(\.[0-9]+){3}$ ]] || die '请填写域名和公网 IPv4'
docker info --format 'Docker Server {{.ServerVersion}}' || die 'Docker 服务不可用'
docker compose version
free -h
df -h /
addresses=$(getent ahostsv4 "$domain" | awk '{print $1}' | sort -u) || die "无法解析域名"
echo "DNS A: $addresses | 预期: $ip"
ports=$(ss -H -lnt '( sport = :80 or sport = :443 )')
echo "TCP 80/443: ${ports:-空闲}"
buildx=0
docker buildx version || buildx=1
[[ -z "$ports" ]] || die '网站端口被占用，请勿直接停止其他服务'
[[ "$addresses" == "$ip" ]] || die '首次部署要求域名直接解析到本机公网 IPv4。检查 A 记录及代理状态。'
[[ "$buildx" == 0 ]] || die '请执行 apt install -y docker-buildx 后重试'
awk '/SwapTotal:/ {exit ($2<1500000)}' /proc/meminfo || die '建议先配置 2 GiB Swap'
[[ $(df -Pk . | awk 'NR==2{print $4}') -gt 8388608 ]] || die '可用空间不足 8 GiB'
echo '预检通过。请另行核实公网 TCP 80/443 可达，且没有错误的 AAAA 记录。'
[[ "$mode" == install ]] || exit 0
[[ $EUID == 0 ]] || die '使用 root 安装'
dc=(docker compose -f compose.yaml -f compose.lite.yaml)
if [[ ! -e .env && ! -L .env ]]; then
  volumes=$(docker volume ls --filter label=com.docker.compose.project=vela -q)
  [[ -z "$volumes" ]] || die '检测到旧项目卷，请恢复原 .env，避免密钥丢失'
  read -rp '请输入你控制的管理员邮箱：' email
  [[ "$email" =~ ^[a-zA-Z0-9._+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]+$ ]] || die '邮箱格式无效'
  docker run --rm -v "$PWD:/app" -w /app node:24-bookworm-slim node tools/init.mjs "https://$domain" "$email"
fi
[[ -f .env && ! -L .env ]] || die '请检查 .env 文件'
grep -Fxq "SITE_URL=https://$domain" .env || die '已有配置的域名不匹配，不会覆盖'
chmod 600 .env
"${dc[@]}" config -q
export COMPOSE_PARALLEL_LIMIT=1
# Never run a cold Nuxt build and bootstrap MySQL at the same time.
"${dc[@]}" build init
"${dc[@]}" build web
"${dc[@]}" up -d --no-build
"${dc[@]}" ps -a
for i in {1..36}; do
  if curl --noproxy '*' --resolve "$domain:443:127.0.0.1" -fsS --max-time 6 "https://$domain/api/public" 2>/dev/null | grep -q '"plans"'; then
    echo "本机 HTTPS 检查通过。请从外部浏览器访问 https://$domain/auth"
    echo '初始管理员信息仅保存在 .env。切勿发送或截图。'
    exit 0
  fi
  sleep 5
done
die 'HTTPS 尚未通过，检查 DNS、端口、证书和 edge 日志，不要删除数据卷。'
