using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization.Json;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace FlClashKillSwitch
{
    internal static class Program
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(int dwProcessId);

        [STAThread]
        private static int Main(string[] args)
        {
            foreach (string arg in args)
            {
                if (string.Equals(arg, "--selftest", StringComparison.OrdinalIgnoreCase))
                {
                    if (!Console.IsOutputRedirected)
                        AttachConsole(-1);
                    return RunSelfTest();
                }

                if (string.Equals(arg, "--emergency-restore", StringComparison.OrdinalIgnoreCase))
                {
                    if (!IsAdministrator())
                    {
                        RelaunchElevated("--emergency-restore");
                        return 0;
                    }
                    FirewallManager.UninstallAll();
                    return 0;
                }
            }

            if (!IsAdministrator())
            {
                RelaunchElevated("");
                return 0;
            }

            bool createdNew;
            using (var mutex = new Mutex(true, @"Global\FlClashKillSwitch_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("FlClashKillSwitch 已在系统托盘运行中。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApplicationContext());
                return 0;
            }
        }

        private static bool IsAdministrator()
        {
            using (var identity = WindowsIdentity.GetCurrent())
            {
                var principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        private static void RelaunchElevated(string arguments)
        {
            try
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                var psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = arguments ?? "",
                    UseShellExecute = true,
                    Verb = "runas"
                };
                Process.Start(psi);
            }
            catch (Win32Exception)
            {
                // User cancelled UAC prompt
            }
            catch (Exception ex)
            {
                MessageBox.Show("请求管理员权限失败：\n" + ex.Message, "FlClashKillSwitch", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static int RunSelfTest()
        {
            int failures = 0;
            Console.WriteLine("=== FlClashKillSwitch Self-Test ===");

            AppConfig detectedCfg = null;
            try
            {
                detectedCfg = AppConfig.LoadOrCreate();
                detectedCfg.AutoDetect();
                var health = MonitorService.Check(detectedCfg);
                Console.WriteLine("[PASS] Config & Monitor: CoreRunning={0}, HelperRunning={1}, TunUp={2}, TunIPv4={3}, TunName={4}",
                    health.CoreRunning, health.HelperRunning, health.TunUp,
                    string.IsNullOrEmpty(health.DetectedTunIPv4) ? detectedCfg.TunIPv4 : health.DetectedTunIPv4,
                    health.DetectedTunName);

                if (!health.CoreRunning || !health.TunUp)
                {
                    Console.WriteLine("[FAIL] Expected FlClashCore running and TUN up during self-test.");
                    failures++;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[FAIL] Config/Monitor error: " + ex);
                failures++;
            }

            try
            {
                if (detectedCfg == null) detectedCfg = AppConfig.LoadOrCreate();
                int templateCount = FirewallManager.ValidateWhitelistTemplates(detectedCfg);
                Console.WriteLine("[PASS] COM Whitelist Template Validation: {0} rules validated in memory", templateCount);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[FAIL] COM Whitelist Template Validation error: " + ex);
                failures++;
            }

            try
            {
                var status = FirewallManager.GetStatus();
                Console.WriteLine("[PASS] COM HNetCfg.FwPolicy2: ProtectionEnabled={0}, DefaultOutbound(D/P/Pu)={1}/{2}/{3}, EnabledOutboundAllow={4}, WhitelistCount={5}",
                    status.ProtectionEnabled,
                    status.DomainDefaultOutbound,
                    status.PrivateDefaultOutbound,
                    status.PublicDefaultOutbound,
                    status.RemainingNonWhitelistOutboundAllowCount,
                    status.WhitelistRuleCount);
                if (status.RemainingSampleNames.Count > 0)
                    Console.WriteLine("       Sample rule: " + status.RemainingSampleNames[0]);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[FAIL] COM HNetCfg.FwPolicy2 error: " + ex);
                failures++;
            }

            try
            {
                string tmpBackup = Path.Combine(Path.GetTempPath(), "fk_selftest_backup_" + Guid.NewGuid().ToString("N") + ".json");
                var original = new List<RuleFingerprint>
                {
                    new RuleFingerprint
                    {
                        Name = "核心网络 – 组策略(NP-Out)\r\t",
                        Grouping = "@FirewallAPI.dll,-25000",
                        ApplicationName = @"C:\Program Files\WindowsApps\Claude_test\Claude.exe",
                        ServiceName = "",
                        Protocol = 6,
                        LocalPorts = "*",
                        RemotePorts = "445",
                        LocalAddresses = "*",
                        RemoteAddresses = "*",
                        Profiles = 0x7FFFFFFF,
                        InterfaceTypes = "All",
                        Description = "Test\r\nDesc\tValue"
                    }
                };
                BackupStore.SaveAtomic(tmpBackup, original);
                var loaded = BackupStore.LoadFromPath(tmpBackup);
                BackupStore.DeleteIfExists(tmpBackup);

                if (loaded.Count == 1 && loaded[0].SameIdentity(original[0]))
                    Console.WriteLine("[PASS] RuleFingerprint JSON round-trip (preserving \\r\\t control chars)");
                else
                {
                    Console.WriteLine("[FAIL] RuleFingerprint JSON round-trip mismatch");
                    failures++;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[FAIL] RuleFingerprint JSON round-trip error: " + ex);
                failures++;
            }

            try
            {
                using (var g = IconFactory.CreateShieldIcon(TrayVisualState.ProtectedGreen))
                using (var r = IconFactory.CreateShieldIcon(TrayVisualState.AlertRed))
                using (var n = IconFactory.CreateShieldIcon(TrayVisualState.NormalGray))
                {
                    if (g.Width == 32 && r.Width == 32 && n.Width == 32)
                        Console.WriteLine("[PASS] GDI+ Shield Icon generation (Green/Red/Gray)");
                    else
                    {
                        Console.WriteLine("[FAIL] Unexpected icon dimensions");
                        failures++;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[FAIL] Icon generation error: " + ex);
                failures++;
            }

            try
            {
                string legacyJson = "{ \"TunIPv4\": \"198.18.0.1\", \"PollIntervalMs\": 3000 }";
                using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(legacyJson)))
                {
                    var ser = new DataContractJsonSerializer(typeof(AppConfig));
                    var legacyCfg = ser.ReadObject(ms) as AppConfig;
                    if (legacyCfg != null && legacyCfg.AutoSweepEnabled && legacyCfg.AutoSweepIntervalSeconds == 30)
                        Console.WriteLine("[PASS] AppConfig legacy JSON deserialization defaults (AutoSweepEnabled=True, Interval=30s)");
                    else
                    {
                        Console.WriteLine("[FAIL] AppConfig legacy JSON deserialization defaults mismatch");
                        failures++;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[FAIL] AppConfig legacy JSON deserialization error: " + ex);
                failures++;
            }

            Console.WriteLine(failures == 0 ? "=== ALL SELF-TESTS PASSED ===" : "=== SELF-TEST FAILED (" + failures + ") ===");
            return failures == 0 ? 0 : 1;
        }
    }

    internal class TrayApplicationContext : ApplicationContext
    {
        private readonly AppConfig _config;
        private readonly NotifyIcon _trayIcon;
        private readonly System.Windows.Forms.Timer _pollTimer;

        private ToolStripMenuItem _miStatusHeader;
        private ToolStripMenuItem _miToggle;
        private ToolStripMenuItem _miDetails;
        private ToolStripMenuItem _miReapply;
        private ToolStripMenuItem _miAutoSweep;
        private ToolStripMenuItem _miStartup;
        private ToolStripMenuItem _miUninstall;
        private ToolStripMenuItem _miExit;

        private StatusForm _statusForm;
        private Icon _currentIcon;
        private TrayVisualState? _currentVisualState;
        private bool _lastProtectionEnabled;
        private bool? _lastHealthyWhileProtected;
        private DateTime _lastAutoSweepUtc = DateTime.MinValue;

        public TrayApplicationContext()
        {
            _config = AppConfig.LoadOrCreate();

            var menu = BuildContextMenu();
            _trayIcon = new NotifyIcon
            {
                ContextMenuStrip = menu,
                Visible = true,
                Text = "FlClash Kill Switch"
            };
            _trayIcon.DoubleClick += (s, e) => ToggleProtectionInteractive();

            RefreshUiState(false);

            _pollTimer = new System.Windows.Forms.Timer
            {
                Interval = Math.Max(1500, _config.PollIntervalMs)
            };
            _pollTimer.Tick += (s, e) => RefreshUiState(true);
            _pollTimer.Start();
        }

        private ContextMenuStrip BuildContextMenu()
        {
            var menu = new ContextMenuStrip();

            _miStatusHeader = new ToolStripMenuItem("状态检测中...") { Enabled = false };
            _miToggle = new ToolStripMenuItem("开启保护模式（防漏锁死）", null, (s, e) => ToggleProtectionInteractive());
            _miDetails = new ToolStripMenuItem("状态详情与配置...", null, (s, e) => ShowStatusForm());
            _miReapply = new ToolStripMenuItem("重新应用保护规则", null, (s, e) => ReapplyProtectionInteractive());
            _miAutoSweep = new ToolStripMenuItem("自动补扫新增放行规则（防更新绕过）", null, (s, e) => ToggleAutoSweepInteractive());
            _miStartup = new ToolStripMenuItem("开机静默自启（免 UAC）", null, (s, e) => ToggleStartupInteractive());
            _miUninstall = new ToolStripMenuItem("卸载并还原系统默认...", null, (s, e) => UninstallInteractive());
            _miExit = new ToolStripMenuItem("退出", null, (s, e) => ExitInteractive());

            menu.Items.Add(_miStatusHeader);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_miToggle);
            menu.Items.Add(_miDetails);
            menu.Items.Add(_miReapply);
            menu.Items.Add(_miAutoSweep);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_miStartup);
            menu.Items.Add(_miUninstall);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_miExit);

            return menu;
        }

        private void RefreshUiState(bool allowNotifications)
        {
            try
            {
                var fw = FirewallManager.GetStatus();
                if (fw.ProtectionEnabled
                    && _config.AutoSweepEnabled
                    && fw.RemainingNonWhitelistOutboundAllowCount > 0
                    && (DateTime.UtcNow - _lastAutoSweepUtc).TotalSeconds >= Math.Max(10, _config.AutoSweepIntervalSeconds))
                {
                    _lastAutoSweepUtc = DateTime.UtcNow;
                    var sweep = FirewallManager.SweepNewOutboundAllowRules();
                    fw = FirewallManager.GetStatus();
                    if (sweep.DisabledCount > 0)
                    {
                        if (_statusForm != null && !_statusForm.IsDisposed)
                            _statusForm.RefreshView();
                        if (allowNotifications)
                        {
                            string sample = sweep.SweptRuleNames.Count > 0
                                ? "（" + string.Join("、", sweep.SweptRuleNames.GetRange(0, Math.Min(3, sweep.SweptRuleNames.Count))) + (sweep.SweptRuleNames.Count > 3 ? " 等" : "") + "）"
                                : "";
                            _trayIcon.ShowBalloonTip(
                                4000,
                                "已自动拦截新增出站规则",
                                string.Format("自动备份并禁用了 {0} 条新出现的出站 Allow 规则{1}。", sweep.DisabledCount, sample),
                                ToolTipIcon.Info);
                        }
                    }
                }
                var health = MonitorService.Check(_config);
                _lastProtectionEnabled = fw.ProtectionEnabled;

                TrayVisualState targetState;
                string tooltip;
                string headerText;

                if (fw.ProtectionEnabled)
                {
                    if (health.IsHealthy)
                    {
                        targetState = TrayVisualState.ProtectedGreen;
                        headerText = "保护中（FlClash 正常 | 白名单 " + fw.WhitelistRuleCount + " 条）";
                        tooltip = "FlClash Kill Switch: 保护开启（FlClash 正常）";
                    }
                    else
                    {
                        targetState = TrayVisualState.AlertRed;
                        headerText = "保护中（FlClash 已断开，出站已锁死！）";
                        tooltip = "FlClash Kill Switch: FlClash 断开，出站已锁死！";
                    }

                    if (allowNotifications && _lastHealthyWhileProtected.HasValue)
                    {
                        if (_lastHealthyWhileProtected.Value && !health.IsHealthy)
                        {
                            _trayIcon.ShowBalloonTip(5000, "FlClash 已断开", "FlClash 核心或 TUN 网卡已离线，所有非白名单出站流量已被防火墙锁死防漏！", ToolTipIcon.Warning);
                        }
                        else if (!_lastHealthyWhileProtected.Value && health.IsHealthy)
                        {
                            _trayIcon.ShowBalloonTip(3000, "FlClash 已恢复", "FlClash 与 TUN 网卡已恢复在线，当前仍处于保护模式。", ToolTipIcon.Info);
                        }
                    }
                    _lastHealthyWhileProtected = health.IsHealthy;
                }
                else
                {
                    targetState = TrayVisualState.NormalGray;
                    headerText = "常规模式（默认允许出站" + (health.IsHealthy ? " | FlClash 正常" : " | FlClash 未运行") + "）";
                    tooltip = "FlClash Kill Switch: 常规模式（未拦截）";
                    _lastHealthyWhileProtected = null;
                }

                if (!_currentVisualState.HasValue || _currentVisualState.Value != targetState)
                {
                    var nextIcon = IconFactory.CreateShieldIcon(targetState);
                    var oldIcon = _currentIcon;
                    _currentIcon = nextIcon;
                    _trayIcon.Icon = nextIcon;
                    _currentVisualState = targetState;
                    if (oldIcon != null) oldIcon.Dispose();
                }

                _trayIcon.Text = tooltip.Length > 63 ? tooltip.Substring(0, 63) : tooltip;
                _miStatusHeader.Text = headerText;
                _miToggle.Text = fw.ProtectionEnabled ? "切回常规模式（恢复直连）" : "开启保护模式（防漏锁死）";
                _miReapply.Enabled = fw.ProtectionEnabled;
                _miAutoSweep.Checked = _config.AutoSweepEnabled;
                _miStartup.Checked = StartupManager.IsEnabled();
            }
            catch (Exception ex)
            {
                _miStatusHeader.Text = "状态检测异常: " + ex.Message;
            }
        }

        private bool ToggleProtectionInteractive()
        {
            try
            {
                var fw = FirewallManager.GetStatus();
                if (!fw.ProtectionEnabled)
                {
                    _config.AutoDetect();
                    try { _config.Save(); } catch { }

                    var health = MonitorService.Check(_config);
                    if (!health.IsHealthy)
                    {
                        var confirm = MessageBox.Show(
                            "检测到 FlClashCore 未运行或 TUN 网卡未就绪。\n现在开启保护模式后，整台电脑将立即断网（直到 FlClash 启动或切回常规模式）。\n\n确定要开启保护模式吗？",
                            "确认开启保护模式",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning);
                        if (confirm != DialogResult.Yes)
                            return false;
                    }

                    var res = FirewallManager.EnableProtection(_config);
                    RefreshUiState(false);
                    _trayIcon.ShowBalloonTip(
                        4000,
                        "保护模式已开启",
                        string.Format("已建立 {0} 条白名单，并备份临时禁用了 {1} 条旧出站放行规则。", res.WhitelistCreatedCount, res.DisabledCount),
                        ToolTipIcon.Info);
                    return true;
                }
                else
                {
                    var res = FirewallManager.DisableProtection();
                    RefreshUiState(false);
                    _trayIcon.ShowBalloonTip(
                        3500,
                        "已切回常规模式",
                        string.Format("已恢复默认允许出站，并还原了 {0} 条备份规则。", res.RestoredCount),
                        ToolTipIcon.Info);
                    return true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("切换保护模式失败：\n" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private void ReapplyProtectionInteractive()
        {
            try
            {
                _config.AutoDetect();
                try { _config.Save(); } catch { }
                var res = FirewallManager.EnableProtection(_config);
                RefreshUiState(false);
                if (_statusForm != null && !_statusForm.IsDisposed)
                    _statusForm.RefreshView();
                _trayIcon.ShowBalloonTip(
                    3500,
                    "已重新应用保护规则",
                    string.Format("白名单 {0} 条，新增禁用旧出站 Allow 规则 {1} 条。", res.WhitelistCreatedCount, res.DisabledCount),
                    ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                MessageBox.Show("重新应用规则失败：\n" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ToggleAutoSweepInteractive()
        {
            try
            {
                _config.AutoSweepEnabled = !_config.AutoSweepEnabled;
                if (_config.AutoSweepEnabled)
                    _lastAutoSweepUtc = DateTime.MinValue;
                _config.Save();
                RefreshUiState(false);
                if (_statusForm != null && !_statusForm.IsDisposed)
                    _statusForm.RefreshView();
                _trayIcon.ShowBalloonTip(
                    3000,
                    _config.AutoSweepEnabled ? "已开启自动补扫" : "已暂停自动补扫",
                    _config.AutoSweepEnabled
                        ? string.Format("保护模式下将每 {0} 秒自动备份并禁用新增出站 Allow 规则。", Math.Max(10, _config.AutoSweepIntervalSeconds))
                        : "后续软件更新写入的新放行规则需手动点击“重新应用保护规则”。",
                    ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                MessageBox.Show("切换自动补扫失败：\n" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowStatusForm()
        {
            if (_statusForm != null && !_statusForm.IsDisposed)
            {
                _statusForm.RefreshView();
                _statusForm.Activate();
                return;
            }
            _statusForm = new StatusForm(_config, ToggleProtectionInteractive);
            _statusForm.FormClosed += (s, e) => _statusForm = null;
            _statusForm.Show();
        }

        private void ToggleStartupInteractive()
        {
            try
            {
                if (StartupManager.IsEnabled())
                {
                    StartupManager.Disable();
                    _trayIcon.ShowBalloonTip(2500, "已关闭开机自启", "已移除计划任务 FlClashKillSwitch。", ToolTipIcon.Info);
                }
                else
                {
                    string exePath = Assembly.GetExecutingAssembly().Location;
                    StartupManager.Enable(exePath);
                    _trayIcon.ShowBalloonTip(3000, "已开启开机静默自启", "已创建高权限计划任务，下次登录将免 UAC 弹窗启动。", ToolTipIcon.Info);
                }
                RefreshUiState(false);
            }
            catch (Exception ex)
            {
                MessageBox.Show("设置开机自启失败：\n" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UninstallInteractive()
        {
            var confirm = MessageBox.Show(
                "这将恢复 Windows 防火墙默认出站为允许（Allow）、还原所有备份的出站规则、删除 Kill Switch 白名单，并移除开机自启计划任务。\n\n确定继续吗？",
                "卸载并还原系统默认",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes)
                return;

            try
            {
                var res = FirewallManager.UninstallAll();
                RefreshUiState(false);
                MessageBox.Show(
                    string.Format("已完成还原与清理！\n已还原备份规则：{0} 条\n失败数：{1} 条", res.RestoredCount, res.FailedCount),
                    "还原完成",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("卸载还原失败：\n" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ExitInteractive()
        {
            if (_lastProtectionEnabled)
            {
                var confirm = MessageBox.Show(
                    "当前仍处于【保护模式】！\n退出托盘程序不会关闭防火墙规则，FlClash 断开时仍会断网拦截。\n\n确定要退出托盘吗？",
                    "退出确认",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information);
                if (confirm != DialogResult.Yes)
                    return;
            }

            _pollTimer.Stop();
            _pollTimer.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            if (_currentIcon != null) _currentIcon.Dispose();
            ExitThread();
        }
    }
}
