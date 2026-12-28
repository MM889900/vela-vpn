# OLVU RC7 / Windows Build 25 测试报告（2026-12-28）

状态：测试包已编译，未覆盖官网稳定版（官网仍 Build 24 / Setup 25，清单哈希未变）。

## 版本核对
- 官网 olvu-update.json：windowsBuild 24，hash 8e8c16bb…d931，与本地 OLVU-Windows-24.exe 一致。
- latest.json：Windows 24 + windowsInstaller Setup25（clientBuild 24）。
- 源码为反编译重建源码（Shell.cs 3350 行），Build 常量原为 18、界面标 RC6、更新阈值硬编码 24 —— 版本标识不一致已在 Build 25 统一为 Build=25 / RC7 / 阈值 25。
- nav 可见性修复（登录后菜单）已在源码中确认存在。

## Shadowsocks 排查结论
- 客户端：2022-blake3-aes-256-gcm，password = serverPassword:userPassword（EIH）。
- 服务端 multiprotocol.py：同 method，inbound password=serverPassword，users[].password=userPassword。
- 平台 derive() = HMAC-SHA256，32 字节，base64 长度正确。
- 日本节点 24443/24444 TCP+UDP 均监听，agent 与 core 运行中；日本 gateway protocolPolicy=NULL 时 agent 用 defaults() 仍启用 SS，未被禁用。
- 隔离实测（日本机临时端口 24445，测试密码）：EIH 格式真实连接成功，出口 日本节点出口IP；错误用户密码被拒绝。协议与核心本身可用。
- 未验证：生产账号的真实 SS 连接（需 kan 设备/账号实测）。最可能的失败放大器是旧版单目标探活：ProxyEngine 只测 1.1.1.1:443 TLS（one.one.one.one），8 秒超时即判定整条通道失败并断开；且 core 日志被禁用（log.disabled=true），失败无任何日志可查。Build 25 已改为三目标并行探活、启动验证重试 3 次、core warn 日志落盘、SS 密钥格式预检、诊断页显示系统时间偏差（SS2022 对时钟敏感）。

## 自动断线根因（设计层）
- 旧健康检测：每 20 秒单目标探活，连续 3 次失败即断开重连。单一目标被墙/抖动即误断线，自动模式下表现为不定时断线。
- Build 25：三目标（1.1.1.1 / 8.8.8.8 / 9.9.9.9）任一成功即健康；阈值 4 次；健康探活间隔 30 秒；失败协议冷却 60/180/600 秒；稳定优先策略优先上次成功节点+协议；手动断开后禁止自动重连；休眠唤醒/网络恢复时立即复检并提前重连；启动前清理同目录残留 olvu-core；停止后等待 TUN 网卡消失。

## 修改文件
- 新增 Vela/ConnectionManager.cs：上次成功、成功率统计、失败冷却、策略排序、手动断开标记、脱敏事件日志（注册表 HKCU\Software\Vela3，覆盖升级保留）。
- Vela/ProxyEngine.cs：多目标探活、验证重试、core 日志、SS 格式校验、残留核心清理、停止等待网卡。
- Vela/LinkHealth.cs：阈值 4、Reset()。
- Vela/Shell.cs：Build 25/RC7、策略选择、协议统计、网络诊断页（DNS/API/时间偏差/节点延迟/核心/网卡/版本/断线原因/导出脱敏日志到桌面）、休眠与网络恢复处理、手动断开守卫。
- win25.nsi：NSIS 中文安装脚本（桌面+开始菜单快捷方式、卸载、覆盖升级）；本机无 Linux makensis/wine，未能在此生成 NSIS 包，脚本已备。
- 备份：~/workspace/olvu-win-src-bak-build24（Build 24 源码）。

## 测试记录
- 编译：dotnet build Release 成功，0 错误（12 警告，均为原有）。
- 单元测试：LinkHealth 阈值/重置/退避/分类、SS 密钥格式 9 项全部 PASS。
- SS 隔离真实连接：成功（见上）；错误密码拒绝。
- 测试包内容校验：7zz 列包确认 Vela.exe / Vela.dll（511488 B）/ olvu-core.exe 均在包内。
- 未验证（需 Windows 实机）：30 分钟/8 小时稳定性、30 次连接断开、网络中断恢复、休眠唤醒、覆盖安装保留配置、Win10/11 兼容、生产 SS 真实连接。不得视为通过。

## 测试包
- 文件：OLVU-Windows-25-test.exe（SFX，与 Build 24 同方式，安装到 %ProgramFiles%\OlvuRC1 并启动 Vela.exe）
- 大小：约 60 MB（见交付消息精确值）
- SHA256：476afabad602751f2be0223918c646a934ad04ab7424f92fb43aa12ba125b4ce
- Vela.dll SHA256：8dbaeb40d4f81ea675776dd55e70d6f967e8e9ff1f787804c4f61124de77fe54

## 资源占用（服务器侧）
- 日本 olvu-core：CPU 0.2%，RSS 约 27 MB；agent RSS 约 13 MB。客户端占用需实机测。

## 回滚
- 官网未动，Build 24 仍为稳定版；测试包不满意直接重装官网 24 覆盖。源码回滚用 olvu-win-src-bak-build24。

## 待办
1. kan 实机装 25 测试包：菜单/返回/设置/协议切换/账户/诊断页、SS 手动连接、自动模式稳定性。
2. 实机通过后再走正式发布：NSIS Setup、官网清单、GitHub Release olvu-build-25 三处一致（自动更新依赖 GitHub Release digest）。
3. GitHub 源码同步未做（等实机验证后与发布一起做，避免未验证源码冒充发布版）。
