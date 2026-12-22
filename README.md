# OLVU

OLVU（ios3.cn）现网网站与订阅平台。仓库只保留重新部署网站所需的资料。

## 目录

- `platform/`：Nuxt 网站、用户中心、管理后台、订阅接口、节点同步脚本、Prisma 数据库结构、Docker Compose 与 Caddy 配置。
- `platform/public/downloads/latest.json`：客户端更新清单。Windows/Android 安装包不进 Git，部署后放到服务器 `platform/downloads/`。
- `platform/docs/`：部署、升级、备份和验证说明。

旧品牌 Vela 的内部标识仍保留在数据库、容器和节点程序中，这是现网兼容需要，不要批量改名。

## 重新部署

准备一台已安装 Docker Engine 与 Compose 的 Linux 服务器，域名解析到服务器，开放 TCP 80/443。

```sh
git clone https://github.com/MM889900/vela-vpn.git olvu
cd olvu/platform
node tools/init.mjs https://ios3.cn owner@example.com
# 按 platform/README.md 补齐 .env：数据库、MASTER_KEY、SMTP、支付等
sudo docker compose -f compose.yaml -f compose.lite.yaml up -d --build
```

小内存机器使用 `compose.lite.yaml`。部署后检查：

- `https://ios3.cn/`
- `https://ios3.cn/status`
- `https://ios3.cn/ios`
- `https://ios3.cn/api/public`

## 数据与密钥

不要把 `.env`、数据库备份、设备私钥、订阅链接、支付密钥、Telegram Token 提交到 Git。恢复现网时先恢复数据库和原 `MASTER_KEY`，再启动服务；丢失 `MASTER_KEY` 会使原设备密钥等加密数据无法恢复。

## 许可

原创代码使用 [MIT](LICENSE) 许可。第三方组件许可见 `platform/docs/DEPENDENCIES.md`。
