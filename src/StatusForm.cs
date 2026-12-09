using System;
using System.Drawing;
using System.Windows.Forms;

namespace FlClashKillSwitch
{
    public class StatusForm : Form
    {
        private readonly AppConfig _config;
        private readonly Func<bool> _toggleProtectionAction;

        private Label _lblProtection;
        private Label _lblCore;
        private Label _lblHelper;
        private Label _lblTun;
        private Label _lblBackup;
        private Label _lblLeak;

        private TextBox _txtCore;
        private TextBox _txtUi;
        private TextBox _txtHelper;
        private TextBox _txtTunV4;
        private TextBox _txtTunV6;

        private Button _btnToggle;
        private Button _btnRefresh;
        private Button _btnAutoDetect;
        private Button _btnSave;

        public StatusForm(AppConfig config, Func<bool> toggleProtectionAction)
        {
            _config = config;
            _toggleProtectionAction = toggleProtectionAction;
            InitializeUi();
            LoadConfigToInputs();
            RefreshView();
        }

        private void InitializeUi()
        {
            Text = "FlClash Kill Switch — 状态详情与配置";
            Size = new Size(640, 520);
            MinimumSize = new Size(600, 480);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9.5f);

            var mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14),
                ColumnCount = 1,
                RowCount = 3
            };
            mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Status Group
            var grpStatus = new GroupBox
            {
                Text = "实时运行状态",
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(10)
            };
            var statusGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2
            };
            statusGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
            statusGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            _lblProtection = AddStatusRow(statusGrid, 0, "防火墙保护模式：");
            _lblCore = AddStatusRow(statusGrid, 1, "FlClashCore 进程：");
            _lblHelper = AddStatusRow(statusGrid, 2, "Helper 服务进程：");
            _lblTun = AddStatusRow(statusGrid, 3, "TUN 虚拟网卡：");
            _lblBackup = AddStatusRow(statusGrid, 4, "已托管备份规则：");
            _lblLeak = AddStatusRow(statusGrid, 5, "非白名单出站Allow：");

            grpStatus.Controls.Add(statusGrid);
            mainLayout.Controls.Add(grpStatus, 0, 0);

            // Config Group
            var grpConfig = new GroupBox
            {
                Text = "路径与 TUN 参数配置",
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(10),
                Margin = new Padding(0, 10, 0, 10)
            };
            var cfgGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2
            };
            cfgGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
            cfgGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            _txtCore = AddInputRow(cfgGrid, 0, "FlClashCore.exe：");
            _txtUi = AddInputRow(cfgGrid, 1, "FlClash.exe：");
            _txtHelper = AddInputRow(cfgGrid, 2, "HelperService.exe：");
            _txtTunV4 = AddInputRow(cfgGrid, 3, "TUN 本地 IPv4：");
            _txtTunV6 = AddInputRow(cfgGrid, 4, "TUN IPv6（可选）：");

            grpConfig.Controls.Add(cfgGrid);
            mainLayout.Controls.Add(grpConfig, 0, 1);

            // Action Buttons
            var btnPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0, 4, 0, 0)
            };

            _btnToggle = new Button { Text = "开启保护模式", Width = 145, Height = 34 };
            _btnToggle.Click += OnToggleClick;

            _btnRefresh = new Button { Text = "刷新状态", Width = 100, Height = 34 };
            _btnRefresh.Click += (s, e) => RefreshView();

            _btnAutoDetect = new Button { Text = "自动检测路径/TUN", Width = 145, Height = 34 };
            _btnAutoDetect.Click += OnAutoDetectClick;

            _btnSave = new Button { Text = "保存配置", Width = 100, Height = 34 };
            _btnSave.Click += OnSaveClick;

            btnPanel.Controls.Add(_btnToggle);
            btnPanel.Controls.Add(_btnRefresh);
            btnPanel.Controls.Add(_btnAutoDetect);
            btnPanel.Controls.Add(_btnSave);
            mainLayout.Controls.Add(btnPanel, 0, 2);

            Controls.Add(mainLayout);
        }

        private static Label AddStatusRow(TableLayoutPanel panel, int row, string caption)
        {
            var lblKey = new Label
            {
                Text = caption,
                AutoSize = true,
                Margin = new Padding(0, 4, 6, 4)
            };
            var lblVal = new Label
            {
                Text = "-",
                AutoSize = true,
                Margin = new Padding(0, 4, 0, 4),
                Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold)
            };
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.Controls.Add(lblKey, 0, row);
            panel.Controls.Add(lblVal, 1, row);
            return lblVal;
        }

        private static TextBox AddInputRow(TableLayoutPanel panel, int row, string caption)
        {
            var lblKey = new Label
            {
                Text = caption,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 6, 6, 6)
            };
            var txt = new TextBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 0, 4)
            };
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.Controls.Add(lblKey, 0, row);
            panel.Controls.Add(txt, 1, row);
            return txt;
        }

        private void LoadConfigToInputs()
        {
            _txtCore.Text = _config.FlClashCoreExe ?? "";
            _txtUi.Text = _config.FlClashExe ?? "";
            _txtHelper.Text = _config.FlClashHelperExe ?? "";
            _txtTunV4.Text = _config.TunIPv4 ?? "";
            _txtTunV6.Text = _config.TunIPv6 ?? "";
        }

        private void SaveInputsToConfig()
        {
            _config.FlClashCoreExe = _txtCore.Text.Trim();
            _config.FlClashExe = _txtUi.Text.Trim();
            _config.FlClashHelperExe = _txtHelper.Text.Trim();
            _config.TunIPv4 = _txtTunV4.Text.Trim();
            _config.TunIPv6 = _txtTunV6.Text.Trim();
            _config.Save();
        }

        public void RefreshView()
        {
            try
            {
                var fw = FirewallManager.GetStatus();
                var health = MonitorService.Check(_config);

                _lblProtection.Text = fw.ProtectionEnabled
                    ? "已开启（默认出站 Block，白名单 " + fw.WhitelistRuleCount + " 条）"
                    : "常规模式（默认出站 Allow）";
                _lblProtection.ForeColor = fw.ProtectionEnabled ? Color.ForestGreen : Color.DimGray;

                _lblCore.Text = health.CoreRunning ? "运行中" : "未运行";
                _lblCore.ForeColor = health.CoreRunning ? Color.ForestGreen : Color.Firebrick;

                _lblHelper.Text = health.HelperRunning ? "运行中" : "未运行";
                _lblHelper.ForeColor = health.HelperRunning ? Color.ForestGreen : Color.DarkOrange;

                _lblTun.Text = health.TunUp
                    ? string.Format("已就绪 ({0} | {1})", health.DetectedTunName, health.DetectedTunIPv4)
                    : (string.IsNullOrEmpty(health.DetectedTunIPv4) ? "未检测到活动 TUN 网卡" : "IP 不匹配 (" + health.DetectedTunIPv4 + ")");
                _lblTun.ForeColor = health.TunUp ? Color.ForestGreen : Color.Firebrick;

                _lblBackup.Text = fw.BackedUpRuleCount + " 条";
                _lblBackup.ForeColor = Color.Black;

                if (fw.ProtectionEnabled)
                {
                    _lblLeak.Text = fw.RemainingNonWhitelistOutboundAllowCount == 0
                        ? (_config.AutoSweepEnabled ? "0 条（已开启自动补扫，防更新绕过）" : "0 条（无旧出站 Allow 绕过风险）")
                        : fw.RemainingNonWhitelistOutboundAllowCount + " 条（建议点击“重新应用保护规则”）";
                    _lblLeak.ForeColor = fw.RemainingNonWhitelistOutboundAllowCount == 0 ? Color.ForestGreen : Color.Firebrick;
                }
                else
                {
                    _lblLeak.Text = fw.RemainingNonWhitelistOutboundAllowCount + " 条（开启保护时将自动备份并临时禁用）";
                    _lblLeak.ForeColor = Color.DimGray;
                }

                _btnToggle.Text = fw.ProtectionEnabled ? "切回常规模式" : "开启保护模式";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "读取状态失败：\n" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnToggleClick(object sender, EventArgs e)
        {
            try
            {
                SaveInputsToConfig();
                if (_toggleProtectionAction != null)
                    _toggleProtectionAction();
                RefreshView();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "操作失败：\n" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnAutoDetectClick(object sender, EventArgs e)
        {
            _config.AutoDetect();
            LoadConfigToInputs();
            RefreshView();
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            try
            {
                SaveInputsToConfig();
                MessageBox.Show(this, "配置已保存到 config.json。\n若当前已开启保护模式，请再点一次“重新应用保护规则”使新配置生效。", "已保存", MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshView();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "保存配置失败：\n" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
