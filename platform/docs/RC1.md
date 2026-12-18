# Vela 2.0.0-rc.1 · 部署与验收

这是首轮集成候选版。平台、数据库、节点、邮件、商户和密钥全部独立配置。升级不会导入第三方系统的用户或配置。先在隔离环境演练，再决定是否切换生产。不要把测试签名客户端分发给付费用户。

## 已有 Lite 站点

适用于用本项目 lite.sh 创建、Compose 项目名为 vela、服务名为 db/init/web/edge 的单机安装。确认原项目根目录为 /opt/vela，Git 工作区干净，.env 存在，数据库、网站和 HTTPS 正常。已有站点不要再执行 lite.sh install。先把可恢复的独立备份存到主机之外。主机只有 1 GiB 内存时需要可用的交换空间，构建仍可能因资源不足而失败。在维护窗口执行以下命令。代码和脚本取自候选分支，运行前核对提交。

```bash
sudo git -C /opt/vela fetch origin release/vela-2.0-rc1
sudo git -C /opt/vela switch --detach FETCH_HEAD
sudo bash /opt/vela/platform/upgrade-lite.sh
```

脚本先检查原站点和配置，保留原运行镜像，依次构建 init 和 web。构建成功后暂停 web，备份 MySQL 与 .env，再执行增量迁移、重建 web、验证 HTTPS。不会重置管理员或删除卷。迁移后新增渠道表、SMTP 配置、订单费用、节点统计字段。没有自动降级 SQL。脚本出错时尝试恢复旧 Web 镜像，保留数据库和当前检出代码。断电、进程强杀、磁盘损坏和 Docker 故障不能依靠这个回退处理。若迁移失败先核查 Prisma 迁移状态和日志，不要盲目重试或删除卷。上线后再次运行旧版部署命令可能覆盖 web 镜像。

首次部署按 [安装文档](../README.md) 的 Lite 步骤处理。新站默认没有可用网关，收款默认关闭。管理员私下保存主密钥，首次登录后更换初始密码。配置生产邮件后再对外开放。

## 易支付

1. 在超级管理员的「支付管理」添加渠道。PID 按字符串处理。填写专用商户密钥和 HTTPS 网关根路径或以 /submit.php 结尾的地址。分别选择 alipay、wxpay，填写显示名和排序。先用专门的测试商户或隔离站点。
2. 使用 EPay 经典 MD5 签名协议。表单参数按键排序，剔除空值、sign 和 sign_type，再拼接商户密钥，按 UTF-8 计算十六进制 MD5。浏览器 GET 跳转至收银台。服务商须支持相同协议和 TRADE_SUCCESS，回调须包含 sign_type=MD5、sign、pid、type、out_trade_no、trade_no、money、trade_status。RSA、JSON 专用通知或自定义网关需另配适配器。
3. 通知地址固定为 SITE_URL 加 /api/payment/epay。允许 GET 或表单 POST。返回页为 /account?tab=orders，返回后轮询，浏览器跳转不会改变订单状态。签名无效、金额不一致、重复键、交易流水冲突均拒绝。仅在事务成功或相同交易重送时回复 success。
4. 渠道每次编辑创建新版本，停用和归档禁止新单，历史订单继续按原版本验签。密钥用 MASTER_KEY 派生的独立密钥加密。换钥前需要核实支付商给在途订单使用的签名版本。商户密钥泄露时立即在服务商侧撤销，停用渠道，核查所有在途交易。回调域名不可使用其他项目的旧密钥。
5. 数据以分为单位。向买家加收的费用为套餐价乘以基点除以 10000，四舍五入到分，再加固定分数。默认零。返佣仅针对套餐价，按 30% 向下取整。支付商实际扣款成本未自动导入。超时、已取消、封禁或权益冲突的有效到账单进入 REVIEW。退款仍须人工在商户侧执行后登记。
6. 上线验收需分别支付一笔微信和支付宝小额订单，核对商户流水、订单状态、套餐期限、唯一收据及佣金。重复发送相同通知后期限不应再次增加。拒绝错误签名和错误金额。不要把真实密钥或支付链接写入工单、截图和 Git。

## 邮件与财务

在「邮件设置」填写 SMTP 主机、登录账号、发件邮箱、授权码。465 使用 TLS，587 强制 STARTTLS。保存后向当前管理员发送测试邮件。服务端确认接收后仍需核实真实收件箱、垃圾箱、验证和重置链接。数据库配置优先于环境变量，停用后不会自动切换到旧账号。保持 DEV_MAIL=false。邮件授权码不通过读取接口返回。

「财务统计」按北京时间展示当前 PAID 的今日、本月、累计收款和加收费用。已退款单会从原付款期剔除。有效佣金包含未解冻金额，提现单独展示。扣佣后收款未扣渠道费、运维成本和税费，不用于直接报税。

## 设备和节点

使用独立的 Debian/Ubuntu VPS。在「节点管理」生成短期命令并在对应节点执行。只放行配置的 UDP 端口。节点每 15 秒同步，90 秒未更新会从可选节点移除，长时间失联会尝试清除授权。已有节点核对配置后备份原 agent.py，将本版 node/agent.py 安装到 /etc/vela-agent/agent.py，权限 0700，重启 vela-agent。不要重新消费安装凭据。旧版本无新增资源指标。

CPU 和内存按系统统计，磁盘为根分区，近期设备为最近约 150 秒有握手的未暂停设备。总量按新版本开始收到的有效设备增量累积，不代表运营商账单。上报批号去重保留七天。离线超期重发、重装、计数器突变和同步间隔可能造成偏差。节点为可信计量端，密钥泄漏需及时隔离。设备名额限制配置条数，私钥复制无法精确识别。

## 定时备份与恢复

```bash
sudo bash /opt/vela/platform/backup.sh run
sudo bash /opt/vela/platform/backup.sh schedule
```

需要 Docker Compose v2、flock、gzip 和系统 cron。第二条安装每日 03:23 的服务器本地时间任务。主机未运行 cron 时先启用该服务。保留约 14 天。备份位于 /var/backups/vela/UTC时间戳。目录权限 0700。里面同时有数据库和能解密它的 site.env，未加密，必须按最高敏感等级保护。拷出主机前加密并单独保管解密凭据。未备份网关主机、TLS 证书和系统本身。

恢复只在独立空实例进行。先在备份目录运行 sha256sum -c SHA256SUMS 和 gzip -t vela.sql.gz。将 site.env 权限 0600 复制为恢复环境 platform/.env，保留 MASTER_KEY，阻断实际邮件和支付外联，禁止同时连接生产网关。进入恢复环境 platform 目录并将 SNAP 指向该备份绝对路径。

```bash
set -eo pipefail
: "${SNAP:?请先设置备份路径}"
dc=(docker compose -f compose.yaml -f compose.lite.yaml)
"${dc[@]}" up -d --wait db
gzip -dc "$SNAP/vela.sql.gz" | "${dc[@]}" exec -T db sh -ec 'MYSQL_PWD="$MYSQL_PASSWORD" exec mysql -u"$MYSQL_USER" "$MYSQL_DATABASE"'
"${dc[@]}" run --rm --no-deps init ./node_modules/.bin/prisma migrate deploy
```

核对 Member、Sale、Receipt、Reward 和 Epay 行数，抽查订单和解密能力，完成验证后再决定是否切换。恢复到含有既有数据的实例会覆盖表，禁止直接对线上环境执行。

## 回归验证

在独立构建机准备 Node 24、Python 3、OpenSSL、MySQL 8.4。创建本机空库 check_qa，设置 DATABASE_URL 为该库连接串，使用无 .env 的干净副本。在 platform 目录执行 npm ci 和 bash tests/release.sh。测试使用临时管理员、独立 TLS 测试证书、模拟支付和本地节点，不使用真实商户。校验和错误测试故意破坏安装资源并验证安装终止。

校验内容包括 Prisma 模型与迁移一致性、Nuxt/TS 构建、角色隔离、用户与设备授权、退款佣金、支付通知重放和金额、邮件投递与脱敏、Agent 安装校验、同步重试。真实收款、公网握手、Windows/Android 真机、SMTP 外部投递、正式签名、低内存满载和灾难恢复需独立验收。
