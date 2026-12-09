# FlClashKillSwitch

一个零依赖、原生编译的 Windows 系统托盘防火墙 Kill Switch 工具，专为 **FlClash（TUN 模式）** 设计。当 FlClash 核心崩溃、意外退出或 TUN 虚拟网卡断开时，通过 Windows Defender 防火墙的出站默认拦截机制瞬间阻断非白名单出站流量，防止本机应用回退走物理网卡直连导致真实 IP 暴露。

---

## 核心特性

- **三色动态托盘图标**：
  - **灰色**：常规模式（Windows 默认允许出站）
  - **绿色盾牌**：保护模式开启，且 `FlClashCore` 与 TUN 网卡正常在线
  - **红色感叹盾牌**：保护模式开启，但检测到 FlClash 或 TUN 断开（此时已锁死拦截并弹出气泡提醒）
- **自动化白名单与旧规则无损托管**：
  - 开启保护模式时，自动创建白名单放行 `FlClashCore.exe`、`FlClash.exe`、`FlClashHelperService.exe`、TUN 本地 IP、DHCP/DHCPv6、链路本地 ICMPv6 NDP（仅限 SLAAC/网关/邻居发现）及 IPv4 回环。
  - 自动快照备份系统中已启用的非白名单出站 `Allow` 规则（如浏览器、系统组件等自带规则）到 `disabled_rules_backup.json` 后临时禁用，防止通过旧规则绕过默认 `Block`；切回常规模式或卸载时按复合指纹精确还原。
  - 保护模式下支持点击 **「重新应用保护规则」**，并默认开启 **「自动补扫新增放行规则（防更新绕过）」**（每 30 秒后台自动巡检，发现如 Claude 桌面端或微软商店静默更新写入的新出站 `Allow` 规则时，零间隙自动备份并禁用，同时保留还原能力）。
- **开机静默自启（免 UAC）**：内置右键开关，通过 Windows 计划任务（`HighestAvailable`）实现登录后静默以管理员权限启动。
- **独立应急恢复保险丝**：附带 [`紧急恢复上网.bat`](紧急恢复上网.bat) 与 [`emergency_restore.ps1`](emergency_restore.ps1)，即使主程序被误删或无法打开，双击即可一键恢复系统默认出站 `Allow`、还原备份规则并清理白名单与计划任务。

---

## 环境要求与编译

- Windows 10 / 11（x64），自带 **.NET Framework 4.x**（无需安装额外 SDK 或运行时）。
- 克隆后在项目根目录以 PowerShell 运行编译脚本：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

脚本会调用系统自带的 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`，生成单文件 `FlClashKillSwitch.exe`。

---

## 使用与防漏验收

1. **先开启 FlClash 的 TUN 模式**，再双击运行 `FlClashKillSwitch.exe` 并确认 UAC 管理员权限。
   - 首次运行会自动检测正在运行的 FlClash 相关进程路径与 TUN 虚拟网卡本地 IP（也可在托盘右键 **「状态详情与配置...」** 中手动核对或点击 **「自动检测路径/TUN」**）。
2. 双击托盘图标或右键选择 **「开启保护模式（防漏锁死）」**，确认托盘变为绿色盾牌，且通过代理访问目标站点及国内直连均正常。
3. **防漏实测建议**：
   - 在保护模式下，直接从任务管理器结束 `FlClashCore.exe`（模拟核心意外崩溃）；
   - 托盘应迅速转为红色盾牌并弹窗告警，此时在命令行执行 `curl.exe -I --max-time 5 https://www.baidu.com` 应直接连接超时/失败；
   - 重新启动 FlClash 后自动恢复正常联网，或在需要直连时右键 **「切回常规模式（恢复直连）」**。
4. 彻底卸载时，右键点击 **「卸载并还原系统默认...」** 即可清空所有自建规则、还原备份规则并移除计划任务。

### 命令行参数

- `FlClashKillSwitch.exe --selftest`：非提权只读自检（检测进程、TUN 状态、COM 接口读取及规则模板合法性）。
- `FlClashKillSwitch.exe --emergency-restore`：提权执行完整还原与卸载清理。

---

## 注意事项与免责声明

- 开启保护模式会将 Windows 防火墙的域 / 专用 / 公用三个配置文件的**默认出站策略（`DefaultOutboundAction`）**设为 `Block`；因此未运行 FlClash 或未启用 TUN 时整机将无法访问外网（如需连校园网网页认证或临时直连，请切回常规模式）。
- 建议同步在 FlClash 内核规则中避免目标站点自动回退到 `DIRECT`，并开启 `strict-route`。
- 本工具直接操作本机 Windows 防火墙规则与计划任务，请勿在生产服务器上未经测试直接开启；使用前请确认保留应急恢复脚本以便随时还原网络状态。
