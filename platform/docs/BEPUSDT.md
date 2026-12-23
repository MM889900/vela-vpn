# OLVU 内置 USDT 收款

网关使用 X 节点相同的开源 BEpusdt **v1.24.4**，固定上游 commit
`8a91be6a155c28cc07db18aaad0ecd06aae71582`。
上游源码 https://github.com/v03413/BEpusdt/tree/v1.24.4 （遵循其 LICENSE）。
Dockerfile 从官方 release 下载 AMD64/ARM64 可执行文件，并校验固定 SHA-256。
不暴露 8080 端口；仅 OLVU 后端访问。原有易支付和 NOWPayments 不变。

## 上线步骤（先备份数据库、站点配置和现有部署）

1. 在已有 compose 文件之外加 `-f compose.bepusdt.yaml`；部署同一版本 web/init 及新增 bepusdt 服务。
   小内存机器保留 `compose.lite.yaml`，先检查 RAM 和磁盘余量。
2. 登录 OLVU 管理员后台 → 支付管理 → USDT 内置收款 → 初始化内部网关。
   管理凭据保存在 OLVU 数据库、由 MASTER_KEY 加密。切勿对公网暴露 BEpusdt 管理路由。
3. 同步 USDT/CNY 汇率，添加自己控制的公开收款地址，分别启用 TRC20 或 BEP20。
   不输入钱包私钥；支付方式默认关闭。
4. 用小额真实订单核对链上金额、回调、套餐开通和重复回调幂等。没有做真实付款前不宣布已正式上线。
5. 关停新订单时使用 OLVU 支付方式开关；保留网关进程、数据库及历史订单直至全部结算。
   备份 MySQL、MASTER_KEY 和 bepusdt_data 卷；不删除或替换历史商户密钥。
   不直接修改网关订单为已付；只有确认区块号 > 0 且链、金额、钱包、交易哈希一致才会开通。

## 验收
`npm run check`、`npm run build`；
`node tests/bepusdt.mjs /path/to/pinned/bepusdt` 使用隔离 SQLite、测试汇率、无真实转账。
测试真实网关安全入口、管理认证、两网络地址添加/停用、签名下单、网关订单查询和错误签名，
以及本地模拟已确认/伪造/不匹配回调的确认条件。
没有连接生产 MySQL，也没有发起真实链上交易。

CI 提供 MySQL 8.4 隔离数据库及原版网关的端到端测试脚本 `tests/bepusdt-full.mjs`，使用测试订单和模拟链上确认，不触及生产服务或真实资金。
