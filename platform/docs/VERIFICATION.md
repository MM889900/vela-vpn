# 商用与开源检查记录

## 本次已运行

| 范围 | 结果与证据 |
| --- | --- |
| 安装和构建 | Linux，Node 24.24.0，npm 11.21.3。npm ci、Prisma 生成和校验、Nuxt 类型检查、服务端 tsc、npm run build 均通过 |
| MySQL | 8.4.9 独立空库，迁移与 seed 成功，Prisma migrate diff 比对未发现模型差异。原生 CHECK 由迁移维护 |
| 认证 | 实际 HTTP 注册、邮箱一次性链接、JWT、刷新轮换、旧令牌拒绝、密码重置撤销会话、来源及管理权限测试通过。测试邮件只在本机进程读取 |
| 成交 | 测试进程模拟外部发起收款接口。三种渠道向生产构建的 HTTP 路由各并发发出三次相同有效签名通知，金额错误被拒绝。应用原订单快照，订单只开通一次 |
| 分销 | 同邮箱别名的直接邀请被拒绝。三人上下级关系中只有直接上级收到 30%。冻结余额、超额申请拒绝、资料解密、人工打款登记和终态保护通过 |
| 节点 | API 实测设备新增、订阅输出、重置后旧链接拒绝、流量批次去重、过期撤销。Python 使用模拟 wg 输出来验证计数器、对等端增删和地址校验 |
| 一键部署 | 本机 HTTPS 和 MySQL 测试通过。覆盖脚本下载、故意篡改摘要后中止、过期、重发、撤销、并发兑换、Python 自动注册与首次同步。浏览器实测 390 和 1366 像素宽度下的节点表单与复制流程。未执行真实 VPS 上的 root 系统变更或公网隧道测试 |
| 浏览器 | Chromium 下 390 和 1366 像素首页无横向溢出。季付选择、登录、用户中心、管理后台九个栏目切换、编辑套餐并保存通过 |
| 部署文件 | Docker Compose config、Caddy validate、bash -n node/setup.sh 均通过 |

## 上线前必须补齐的验证

1. 用可用的 Docker 主机实跑 Compose，检查证书续期、重启、备份恢复、管理员轮换和失去数据库后的恢复。当前执行环境没有 Docker 守护进程。
2. 按当地要求、商户协议与业务准入情况完成独立审查。对允许的服务使用真实商户做端到端验收，核对收款、提现、退款和争议处理。尚未连真实商户或实际扣款。商户签名格式、最低金额、汇率、支付有效期和启用范围以实际账户为准。未执行真实 SMTP 投递。
3. 使用隔离公网网关和真实 OLVU / Mihomo 客户端确认 VLESS / Shadowsocks 路由、DNS、IPv6、断线与重连。近期活跃设备数是近似在线状态，不能作为精确并发连接数。
4. 同步服务每 15 秒轮询全量授权公钥，以批次上报流量，延迟期间可能小幅超额。单次请求最多 5000 个样本，网关 API 有 1 MiB 限制。没有进行压力测试或高可用演练。大规模部署前需做批次拆分、增量同步和容量评估。节点主机与同步密钥属于受信任边界，失陷后应立即隔离。
5. npm audit 在锁定版本下列出 4 个中危依赖项，涉及 nuxt、@nuxt/schema、@nuxt/nitro-server 和 @nuxt/vite-builder。高危和严重级别均为 0。具体告警附在本目录的 npm-audit.json。不要公网运行开发服务器。避免依赖路由规则实现授权。本项目直接在服务端校验会话和角色。发布前需逐项复审、修补和回归，不能据此推断不存在其他漏洞。
6. 一个自然人使用多个互不关联的邮箱仍可能绕过自邀限制。需自行建立适当的提现复核与欺诈处理流程。普通管理员使用邮箱密码与会话认证，正式上线建议对管理入口额外实施独立的强认证与访问控制。
7. 上线前替换示例品牌、套餐和客服信息，补全运营主体、数据保留、退款及隐私政策。定期复核操作日志，建立备份和密钥恢复演练。设备密钥由平台派生，运营方具备重新生成配置的能力，不应宣称只有用户持有私钥。
8. 提供 MIT 许可的范围是本项目原创源码。未纳入现成业务面板、品牌素材或商业客户端二进制文件。第三方包与系统组件仍适用各自许可。未进行法律权属鉴证、独立渗透测试或商业等级认证。

## 接口入口

- 公共数据 GET /api/public，包含套餐、开放渠道、站点配置与在线节点。
- 注册和会话 POST /api/auth/{register,verify,resend,login,refresh,logout,forgot,reset}。
- 用户中心 GET /api/user?page=1，含最多 20 行一页的订单、佣金、提现和邀请记录。
- 下单 POST /api/order，传 planId、months、channel 和 requestId。请求号由客户端生成 UUID，金额只从服务器读取。
- 提现 POST /api/invite/withdraw，传 fen、account、requestId。余额由已到期未冲销佣金减去未拒绝提现计算。
- 设备 POST /api/device/{add,rotate,remove}。个人配置 GET /api/subscribe/{token}（Mihomo YAML；format=shadowrocket 为 Shadowrocket，format=json 为 JSON；format=wg 已下线返回 410）。
- 安装 GET /api/node-installer 获取公开脚本。POST /api/enroll/check 检查一次性安装码，POST /api/enroll 原子兑换。GET /api/admin/nodes 查看注册与同步状态，POST /api/admin/node-invite 签发或重发，POST /api/admin/node-revoke 撤销。
- 节点 POST /api/sync。使用 Authorization Bearer 密钥及 batch、samples。节点无权读取用户密码和客户端私钥。
- 支付 POST /api/payment/{stripe,now}。必须使用支付服务商签名。
- 管理 GET /api/admin?page=1&search=，写入 POST /api/admin/{settings,plan,archive,node,node-key,delete-node,ban,grant,suspend,rotate,cancel,refund,payout,reveal}。所有写操作均通过服务端管理员角色校验。

浏览器写接口要求同源 Origin 与 JSON。公开回调使用独立签名，节点使用独立凭证。具体输入与输出见服务端源码及 tests/contract.mjs。

## Windows 客户端与支持中心更新

通过正式版构建、MySQL 8.4 三项迁移和模型差异检查、工单隔离及角色变更、设备暂停恢复、节点负载和桌面配置接口测试。浏览器覆盖 390 / 1366 宽度、下载切换、工单收发与套餐周期切换。Windows 程序在 Linux 上使用 Mono 编译为 x64 PE，运行了 JSON 解析、配置校验、握手时间、设备修订和套餐状态测试。Windows 原生安装、系统服务、真实出口及异常断开恢复仍待实机验证。尚未进行代码签名。
