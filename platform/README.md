# OLVU Platform

**2.0.0-rc.1** 最新版请优先查看 [易支付、SMTP、升级、备份及验证说明](docs/RC1.md)。下面的 Stripe / NOWPayments 环境变量仅针对对应渠道。

基于 Nuxt 3 的独立订阅服务，包含官网、用户中心、管理后台、收款回调和 Linux 节点同步程序。控制面由本项目实现。数据转发由系统 WireGuard 完成。用户使用现有 WireGuard 或 Mihomo 客户端，不包含自研原生客户端。项目从空库初始化，无须任何第三方业务面板。

## 功能和默认规则

- 官网从数据库读取真实套餐和在线节点。提供中文界面、官网和主要用户流程的英文切换，后台及部分业务提示为中文。
- 邮箱验证后登录，密码使用 scrypt。访问令牌 15 分钟，刷新令牌 30 天，刷新时轮换并校验数据库会话。退出、重置密码、封禁都会撤销相应会话。
- 套餐有月、季、年三个独立价格。所有人民币金额使用整数分。GiB 按 2 的 30 次方字节计。购买时一次性分配每月额度乘以月数的总量。同名、同设备数和同等级续订保留剩余额度并延长有效期，按 UTC 自然月计算，跨月末取该月最后一天。到期后重新开通会删除旧设备。管理后台手动调整的流量是所选套餐一个月的额度。
- 每台设备独立分配隧道地址、密钥和订阅令牌。删除设备、重置订阅、暂停、到期或用尽流量后，下一次同步会移除对应公钥。设备上限约束配置数量，不能识别同一份私钥被复制的物理设备数。
- 支付优先显示 USDT TRC20，使用 NOWPayments 收款。支付宝和微信支付通过 Stripe Checkout 处理。密钥只放在服务器。新安装默认关闭收款，示例套餐可编辑。
- 只给直接邀请人返佣。订单保存邀请人、比例 3000 基点、权益、汇率与成交价。返佣为成交分数乘 30% 后向下取整。7 天后可申请提现，最低 10 元。审核通过后管理员实际打款，再登记唯一流水号。收款信息采用 AES-256-GCM 加密。
- 支付超过时限、已取消、账号受限或权益冲突的订单进入人工复核。商户在渠道办理整单退款后登记流水。已开通订单退款时撤回佣金并暂停订阅，由管理员核对其他有效订单后手动调整权益。已提现导致的负余额抵扣以后的佣金。
- 后台管理用户、套餐、订阅、订单、佣金、提现、节点、站点、支付开关和审计日志。普通账户没有后台接口权限。

## 本地启动

使用 Node.js 24、npm 11、MySQL 8.4。Windows 在解压后的 Vela 项目目录打开 PowerShell，如脚本策略拦截 npm，可将下方 npm 改为 npm.cmd。先生成只属于当前安装的随机密钥。

```sh
node tools/init.mjs http://127.0.0.1:3000 admin@example.com
```

替换示例邮箱。脚本以独占方式写入 .env，已有文件不会被覆盖。管理员初始随机密码在 ADMIN_PASSWORD 中。保存 MASTER_KEY 的离线备份，丢失它会使原设备密钥、提现信息和会话无法恢复。

创建独立的空数据库并授权专用账号。下面 SQL 的密码替换为生成的 MYSQL_PASSWORD，连接地址和用户名要与 DATABASE_URL 一致。已有同名库时请换新库。

```sql
CREATE DATABASE vela CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
CREATE USER 'vela'@'127.0.0.1' IDENTIFIED BY 'REPLACE_WITH_MYSQL_PASSWORD';
GRANT ALL PRIVILEGES ON vela.* TO 'vela'@'127.0.0.1';
```

逐行执行。

```sh
npm ci
npm run check
npm run migrate
npm run seed
npm run dev
```

浏览器打开 http://127.0.0.1:3000 。使用这个地址可与写请求的来源校验保持一致。首页为 /，登录为 /auth，注册为 /auth?mode=register，用户中心为 /account，后台为 /admin。管理员使用同一登录页。种子命令不会覆盖已有管理员密码或重复添加默认套餐。

本地 DEV_MAIL=true 时，验证和找回密码链接仅打印在本机开发终端。点击链接后仍需点击确认。对外部署时关闭本地邮件并配置 SMTP。不要将开发服务器、数据库、Prisma Studio 或测试日志暴露到公网。

## 环境变量

| 名称 | 用法 |
| --- | --- |
| SITE_URL | 不带尾斜杠的站点源地址。生产使用 https://域名，不能含子路径 |
| DATABASE_URL | 本地 Prisma 连接串。Compose 会为内部服务覆盖为 db 主机 |
| MYSQL_PASSWORD、MYSQL_ROOT_PASSWORD | Compose 创建独立数据库使用的随机密码。沿用生成的十六进制值可避免连接串转义问题 |
| MASTER_KEY | 32 字节随机值，写成 64 位十六进制，勿随意轮换 |
| ADMIN_EMAIL、ADMIN_PASSWORD | 仅初始化管理员使用。首次登录后用密码重置流程更换密码。修改环境变量不会改变已存在账号 |
| SMTP_URL | 如 smtps://user:password@smtp.example.com:465，账号密码特殊字符需 URL 编码 |
| MAIL_FROM | SMTP 服务已验证的发件地址 |
| DEV_MAIL | 仅对回环 HTTP 开发站有效。生产设 false |
| TRUST_EDGE | 本地 false。Compose 中 web 只接受内部网关流量，并由 Caddy 覆盖 X-Real-IP 后开启 |
| NOW_API_KEY、NOW_IPN_SECRET | NOWPayments 的 API 密钥与独立 IPN 密钥 |
| STRIPE_SECRET_KEY、STRIPE_WEBHOOK_SECRET | Stripe API 密钥和对应 Webhook 端点的签名密钥 |
| NUXT_TELEMETRY_DISABLED | 默认 1 |

## Docker Compose 部署

准备已解析到全新服务器的域名、Docker Engine 及 Compose 插件。开放 TCP 80 和 443。现有网站占用这两个端口时，请在独立机器部署或先规划反向代理，避免端口冲突。

在项目根目录用 Node.js 24 生成生产环境文件。将下面的域名和管理员邮箱换成自己的。

```sh
node tools/init.mjs https://vpn.example.com owner@example.com
```

仅有 Docker 的 Linux 主机也可选择使用以下命令生成同一文件。两种方式选一种。

```sh
docker run --rm --user "$(id -u):$(id -g)" -v "$PWD:/app" -w /app node:24-bookworm-slim node tools/init.mjs https://vpn.example.com owner@example.com
```

填写 SMTP、支付密钥并检查管理员初始密码。启动和查看状态。

```sh
docker compose config --quiet
docker compose up -d --build
docker compose ps -a
docker compose logs --tail=80 init web edge
```

数据库健康检查通过后，init 容器执行迁移和初始化并正常退出。web 健康后 edge 启动，Caddy 自动申请证书。数据库不映射公网端口。请求 https://你的域名/api/public 应返回 JSON。初次进入后台，填写客服联系方式、品牌和公告，配置节点并确认真实客户端能联网，再打开收款开关。

使用 npm run build 可单独构建 Node 服务。直接运行生产包时用 node --env-file=.env .output/server/index.mjs 并在前方部署 HTTPS 网关。禁止把整个项目目录作为公开静态目录。

## 配置真实收款

1. 确认商户所在地区、服务类型、结算账户及账户权限能使用目标渠道。分别准备测试和生产环境，勿混用签名密钥。服务器需要准确时间和出站 HTTPS。
2. USDT 使用 https://api.nowpayments.io/v1/payment 。设置 NOW_API_KEY、NOW_IPN_SECRET，回调地址为站点加 /api/payment/now。平台指定 usdttrc20，以人民币分除以后台每美元对应的人民币分得到美元金额，再向上取整到美元分。服务商返回的币数与地址构成支付指令。汇率手动维护。只对 finished、订单号、通道编号、币种、报价和实收均满足要求的通知结算。不接收其他链。先核对服务商最低金额、报价有效期、手续费及少付政策。
3. 在 Stripe 账号启用 Alipay 和 WeChat Pay，创建 Webhook，地址为站点加 /api/payment/stripe。订阅 checkout.session.completed 和 checkout.session.async_payment_succeeded。设置 STRIPE_SECRET_KEY 及该端点的 STRIPE_WEBHOOK_SECRET。支付宝和微信采用人民币 Checkout，微信指定 web 模式。此处不使用直签商户接口。
4. 替换密钥后执行 docker compose up -d --force-recreate web edge，后台确认密钥状态并开启对应渠道。浏览器跳回、用户截图或前端提交均不能触发开通。订单付款后回订单记录点击刷新。渠道异常时先查商户后台流水，禁止据截图直接放行。
5. 先用受控测试账号完成小额真实验证，检查重复通知、少付、迟付、退款、故障重试以及商户结算记录。付款链接生成失败的订单保留到期，若渠道成功创建但服务端未收到响应，必须在商户后台核对。退款、争议、拒付和提现实际转账由人工处理。

## 节点部署

节点与商城分开运行。使用独立 Debian 或 Ubuntu 公网 IPv4 主机，确认没有使用 vela0 接口或 10.96.0.0/12 地址段，内核支持 WireGuard，能访问官网 HTTPS，安全组和主机防火墙允许实际选用的 UDP 端口（默认 51820）。脚本会安装依赖、开启 IPv4 转发、添加限定接口的 NAT 和过滤规则、创建 systemd 服务。先检查本机路由与防火墙，避免与现有 VPN 冲突。

### 一键注册新节点

1. 使用本目录的正式版并配置可从节点访问的 HTTPS 域名。更新已有部署前备份 MySQL 和环境密钥。在 platform 目录运行 `docker compose up -d --build`，确认 init 成功完成迁移。非 Docker 部署请先执行 `npm run migrate`，再重新构建和启动。Windows 体验版不包含此功能。
2. 在「管理后台 → 节点管理 → 一键部署节点」填写名称、VPS 的公网 IPv4 或直连域名、UDP 端口、节点等级。地址供客户端连接，平台不会自动验证这台机器的所有权。核对后点击「生成安装命令」。
3. 在全新的独立 VPS 上使用 root 的 Bash 终端。需要 systemd、curl、CA 根证书、flock、sha256sum 和可用的软件源。点击「复制安装命令」，在 15 分钟内粘贴执行。该命令允许持有者注册指定节点，只在受信任的私有终端执行，避免终端录屏、共享历史和工单泄露。无需在网页填写 SSH 密码。
4. 安装器从当前站点下载脚本并校验 SHA-256，检查网段和端口冲突，生成本地密钥，向站点提交公钥和同步密钥摘要。安装码单次兑换，注册即启用。请等待终端显示 `first sync succeeded`。节点列表每 15 秒刷新，最近 90 秒有同步且启用才显示在线。
5. 在用户中心添加测试设备，验证握手、出口、DNS、流量记账和停用。同步成功并不能证明 UDP 可达。安全组和主机防火墙需单独放行选定端口。

### 安装异常

- 未注册时可在待注册列表撤销或重新生成，旧命令随即失效。已过期的记录会隐藏，再次填写即可。若后端更新导致摘要验证失败，重新生成命令，切勿跳过校验。
- 已注册但未同步时，检查下方服务日志、站点 HTTPS 和系统时钟。避免重新创建同一节点。中途失败且已生成 `/etc/vela-agent/env` 时，确认对应节点和端口无误，可上传相同版本的 node 目录，运行手动安装脚本继续配置。
- 若存在 `/etc/vela-agent/env.pending`，注册响应可能丢失。核对后台节点地址和 `wg pubkey < /etc/vela-agent/key` 的输出。确认已经注册并匹配时，将 pending 文件重命名为同目录的 env，确保权限 600。自定义端口请将相同的端口号单独写一行到 `/etc/vela-agent/port`，然后继续手动安装。若后台没有对应节点，先撤销旧命令，妥善移走 pending 文件后重新签发。不要公开以上文件。
- 已投入使用的节点请使用轮换密钥功能，自动安装会拒绝覆盖已有服务。未确认节点身份前勿放行客户使用。

### 手动添加节点

将 node 目录上传到节点，进入目录执行以下命令。

```sh
sudo bash setup.sh
```

脚本打印节点公钥并等待输入。在管理后台「节点管理」选择「手动添加节点」，填写名称、真实公网主机名或 IPv4、端口 51820、节点等级和公钥，勾选启用。保存后复制仅显示一次的同步密钥。回到节点输入 HTTPS 站点源地址和同步密钥。

```sh
sudo systemctl status wg-quick@vela0 vela-agent
sudo journalctl -u vela-agent -n 30
sudo wg show vela0
```

节点每 15 秒提交流量差值和近期握手状态，再按服务器返回的有效设备列表更新公钥。重复批次不会重复扣量。连续同步失败超过 120 秒时运行中的代理会清空对等端。服务进程被强制结束、系统卡死或网络中断时仍需独立监控。在后台轮换密钥后使用 sudo bash setup.sh --rotate 输入新密钥。撤销节点前应停用并确认节点已同步，离线机器需手动停止接口。

在用户中心添加设备，复制 Mihomo 配置订阅，或者选择节点下载 WireGuard 的 .conf 文件导入客户端。每台设备使用不同配置。配置文件包含私钥，切勿发给客服或公开分享。后台人工调整套餐会移除全部设备。网关仅提供 IPv4 出口，原生 WireGuard 配置将 IPv6 路由也送入隧道以阻止直出，需根据客户端测试实际 DNS 与 IPv6 行为。Mihomo 的系统代理或 TUN 覆盖范围由客户端配置决定。

## 测试与维护

测试会创建真实测试用户、订单和记录。另建本机独立空数据库，库名必须以 check_ 开头，在该项目的隔离测试副本中把 DATABASE_URL 改为此库。不可指向生产。先按上文生成 .env 并创建测试库，运行以下命令。

```sh
npm ci
npm run migrate
npm run seed
npm run check
npm run build
npm test
python3 -B tests/agent_test.py
node --env-file=.env tests/enrollment.mjs
```

节点安装测试还需 Linux、Bash、OpenSSL、curl 和 Python 3，使用 3023 和 3024 两个本地端口，故意测试错误摘要时会看到一次 sha256sum 警告。集成测试临时启动 127.0.0.1:3019，以测试进程专用的网络替身模拟外部收款 API，请求经过实际 HTTP 路由、签名验证和 MySQL 事务。测试文件没有生产收款开关。Python 测试模拟 wg 输出，不会修改本机网卡。详细测试范围见 docs/VERIFICATION.md。

备份 MySQL 和 MASTER_KEY 并分开加密保管。升级先恢复到隔离环境演练，再做数据库备份、代码更新与 docker compose up -d --build。保留数据库卷与证书卷，禁止用删除卷的方式处理一般故障。监测支付回调失败、异常订单、节点心跳、磁盘、数据库连接与过期任务。使用前完成代码审计、依赖修补、商户审核、隐私告知与适用地区的运营合规核查。

## 开源

项目原创代码使用 MIT 协议，见 LICENSE。项目名为暂定名，开源和品牌发布前核对名称、商标与权利人。外部软件、支付服务、客户端和依赖各自的许可及服务条款独立适用。依赖版本与许可清单在 docs/DEPENDENCIES.md。不得将 .env、日志、用户记录、订阅链接、私钥、构建缓存或商户凭据上传到公共仓库。

## 管理、客服和 Windows 连接

升级前备份数据库及环境密钥，随后在 platform 目录执行 `docker compose up -d --build` 并确认 init 迁移成功。本次迁移保留既有 ADMIN 的超级管理员权限，新增 SUPPORT 客服管理员。不要直接修改数据库角色。旧节点仍可同步。要显示一分钟负载和 CPU 核心数，需以新版本更新节点的 agent.py 并重启 vela-agent。旧客户端未上报时显示暂无数据。

- 超级管理员在「用户与订阅」可授予或撤销已验证账号的客服权限，变更后需重新登录。客服仅能从 /support 查看及回复工单，无权调用管理员接口。请告知用户不要在工单发送密钥或订阅链接。工单以明文存储。
- 管理首页展示最近三分钟活跃设备及去重账号、节点心跳和待办。负载不等于 CPU 百分比。告警只显示在管理页面，未配置站外推送。站点 Logo 可放在 public/images 下，重新构建后在系统设置填写 /images/logo.png 等本地路径。
- 用户中心的设备授权开关调用 POST /api/device/pause，暂停后禁止获取配置，在线节点在下一轮成功同步时撤销相应公钥。GET /api/desktop 读取本账号的套餐、设备及可选节点，POST /api/desktop/profile 按登录账号、设备、节点等级、用量和状态校验后提供结构化配置。请勿记录接口响应、Cookie 或私钥。
- 详见 [Windows 测试客户端](../windows-client/README.md)。官网 Windows 下载入口默认展示源码。仅在自行测试并签名后，将 NUXT_PUBLIC_WINDOWS_URL 设置成受信任的 HTTPS 安装包地址，或把文件放入 public/downloads 并配置 /downloads/文件名，重新构建部署。其他系统继续使用官方 WireGuard。

## 小内存独立主站首次部署

仅用于低负载试运行。建议 Ubuntu 24.04 x64、约 1 GiB RAM、2 GiB Swap、至少 8 GiB 可用硬盘。先安装 Docker Engine、Compose v2、Buildx、curl 和 Git。准备专用域名并指向本机，检查没有残留的 AAAA 记录，放行 TCP 80 和 443。请使用已审核版本，在 platform 目录以 root 执行下列命令，替换示例域名和公网地址。

```bash
bash lite.sh check vpn.example.com 192.0.2.10
bash lite.sh install vpn.example.com 192.0.2.10
```

check 只检查本机条件，不能证明外部访问正常。install 会询问邮箱，生成 .env，依次构建、迁移、初始化和启动，然后从本机验证 HTTPS。它保留已有的 .env，不能用来重置密码。安装成功后仅在私密终端查看初始凭据。备份 .env 和数据库，配置 SMTP 后再开放注册。不要把 .env、完整配置或安装凭据粘贴到聊天或工单。

后续维护请在 platform 目录使用两个配置文件。例如查看状态和资源用量：

```bash
docker compose -f compose.yaml -f compose.lite.yaml ps -a
docker stats --no-stream
```

该配置限制数据库连接、缓冲池、Node 堆及容器内存，关闭 MySQL performance_schema 并限制日志大小。构建仍会使用 Swap，可能较慢。小内存方案未在真实 1 GiB 主机上完成压力测试。避免在运行网站的同一台小主机上并行构建或部署网关。
