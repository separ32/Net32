using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Net32.Models;
using Net32.Services;

namespace Net32.UI.Panels
{
    public class TopologyPlannerPanel : DoubleBufferedPanel
    {
        private readonly AppConfig _config;
        private readonly PeerNetworkService _peerService;
        private readonly Action _onConfigApplied;

        // Import section
        private Label _lblImportPreview;
        private ComboBox _cbImportAdapter;
        private Button _btnBrowseImport;
        private Button _btnApplyImport;
        private NodeProfile _loadedImportProfile;

        // Designer section
        private NumericUpDown _numCount;
        private ComboBox _cbModel;
        private ComboBox _cbTopology;
        private ComboBox _cbIpMode;
        private TextBox _txtPrefix;
        private NumericUpDown _numStartHost;
        private TextBox _txtWorkgroup;
        private DataGridView _gridNodes;
        private List<NodeProfile> _currentPlan = new List<NodeProfile>();

        public TopologyPlannerPanel(AppConfig config, PeerNetworkService peerService, Action onConfigApplied)
        {
            _config = config;
            _peerService = peerService;
            _onConfigApplied = onConfigApplied;

            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(14);
            this.RightToLeft = RightToLeft.Yes;
            this.AllowDrop = true;

            BuildUI();
            RefreshImportAdapters();
            RebuildPlanPreview();

            this.DragEnter += delegate(object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                    e.Effect = DragDropEffects.Copy;
            };
            this.DragDrop += delegate(object s, DragEventArgs e)
            {
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0 && files[0].EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    LoadProfileFromFile(files[0]);
                }
            };
        }

        private void BuildUI()
        {
            Panel helpBanner = Theme.CreateHelpBanner(
                "طراحی توپولوژی چندسیستمی و ایمپورت یک‌کلیکی پروفایل هر کامپیوتر",
                "روی سیستم اصلی تعداد سیستم‌ها و مدل شبکه را تعریف کنید تا فایل اختصاصی هر کامپیوتر (.net32.json و اسکریپت .bat) ساخته شود؛ سپس روی هر کامپیوتر فایل خودش را ایمپورت کنید تا آی‌پی، Workgroup، فایروال و سرویس‌ها خودکار هماهنگ شوند.");

            // 1. IMPORT CARD (for Client / target PCs)
            Panel importCard = Theme.CreateAccentCard(12, Theme.Success);
            importCard.Dock = DockStyle.Top;
            importCard.Height = 114;

            Label lblImpTitle = new Label
            {
                Text = "📥 ایمپورت فایل تنظیمات برای این سیستم (.net32.json — فایل را انتخاب یا اینجا رها کنید)",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.Success,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 22,
                TextAlign = ContentAlignment.MiddleRight
            };

            FlowLayoutPanel impRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 40,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            _btnBrowseImport = Theme.CreateButton("📂 انتخاب فایل پروفایل...", Theme.Accent, 165, 32);
            _btnBrowseImport.Click += delegate
            {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Filter = "Net32 Profile (*.net32.json)|*.net32.json|JSON Files (*.json)|*.json";
                    ofd.Title = "انتخاب فایل تنظیمات سیستم (.net32.json)";
                    if (ofd.ShowDialog() == DialogResult.OK)
                    {
                        LoadProfileFromFile(ofd.FileName);
                    }
                }
            };

            _cbImportAdapter = Theme.CreateCombo(180);

            _btnApplyImport = Theme.CreateButton("⚡ اعمال خودکار و هماهنگ‌سازی با سرور", Theme.Success, 235, 32);
            _btnApplyImport.Enabled = false;
            _btnApplyImport.Click += delegate { ApplyProfileAsync(_loadedImportProfile); };

            impRow.Controls.Add(_btnBrowseImport);
            impRow.Controls.Add(MakeLbl("کارت شبکه این سیستم:"));
            impRow.Controls.Add(_cbImportAdapter);
            impRow.Controls.Add(_btnApplyImport);

            _lblImportPreview = new Label
            {
                Text = "هنوز فایلی انتخاب نشده است. (برای سیستم‌های کلاینت، فایل مثلاً PC-04_Client.net32.json را اینجا باز کنید)",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };

            importCard.Controls.Add(_lblImportPreview);
            importCard.Controls.Add(impRow);
            importCard.Controls.Add(lblImpTitle);

            // 2. DESIGNER CARD (Master Topology Builder)
            Panel designerCard = Theme.CreateAccentCard(12, Theme.Purple);
            designerCard.Dock = DockStyle.Fill;

            Label lblDesTitle = new Label
            {
                Text = "🗺 طراحی توپولوژی کل شبکه و تولید فایل اختصاصی هر کامپیوتر (سیستم اصلی / سرور)",
                Font = Theme.FontBodyBold,
                ForeColor = Theme.AccentHover,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 24,
                TextAlign = ContentAlignment.MiddleRight
            };

            // Compact settings grid (2 rows)
            FlowLayoutPanel cfgRow1 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 38,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            _numCount = new NumericUpDown
            {
                Minimum = 2,
                Maximum = 50,
                Value = 4,
                Width = 58,
                BackColor = Theme.BgInput,
                ForeColor = Theme.TextPrimary,
                Font = Theme.FontBody
            };
            _numCount.ValueChanged += delegate { RebuildPlanPreview(); };

            _cbModel = Theme.CreateCombo(205);
            _cbModel.Items.Add("سرور + کلاینت‌ها (شیر نت/فایل)");
            _cbModel.Items.Add("شبکه هم‌سطح (فقط اشتراک فایل)");
            _cbModel.SelectedIndex = 0;
            _cbModel.SelectedIndexChanged += delegate { RebuildPlanPreview(); };

            _cbTopology = Theme.CreateCombo(155);
            _cbTopology.Items.Add("لن + لن");
            _cbTopology.Items.Add("لن + وایرلس");
            _cbTopology.Items.Add("وایرلس + وایرلس");
            _cbTopology.SelectedIndex = (int)_config.Topology;
            _cbTopology.SelectedIndexChanged += delegate { RebuildPlanPreview(); };

            _txtWorkgroup = Theme.CreateInput(string.IsNullOrEmpty(_config.PreferredWorkgroup) ? "WORKGROUP" : _config.PreferredWorkgroup, 110);
            _txtWorkgroup.RightToLeft = RightToLeft.No;
            _txtWorkgroup.TextChanged += delegate { RebuildPlanPreview(); };

            cfgRow1.Controls.Add(MakeLbl("تعداد سیستم:"));
            cfgRow1.Controls.Add(_numCount);
            cfgRow1.Controls.Add(MakeLbl("مدل:"));
            cfgRow1.Controls.Add(_cbModel);
            cfgRow1.Controls.Add(MakeLbl("اتصال:"));
            cfgRow1.Controls.Add(_cbTopology);
            cfgRow1.Controls.Add(MakeLbl("Workgroup:"));
            cfgRow1.Controls.Add(_txtWorkgroup);

            FlowLayoutPanel cfgRow2 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 40,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            _cbIpMode = Theme.CreateCombo(160);
            _cbIpMode.Items.Add("رنج آی‌پی ثابت دستی");
            _cbIpMode.Items.Add("خودکار روی مودم (DHCP)");
            _cbIpMode.SelectedIndex = 0;
            _cbIpMode.SelectedIndexChanged += delegate
            {
                bool isStatic = (_cbIpMode.SelectedIndex == 0);
                _txtPrefix.Enabled = isStatic;
                _numStartHost.Enabled = isStatic;
                RebuildPlanPreview();
            };

            _txtPrefix = Theme.CreateInput(string.IsNullOrEmpty(_config.PreferredIpPrefix) ? "192.168.137" : _config.PreferredIpPrefix, 108);
            _txtPrefix.RightToLeft = RightToLeft.No;
            _txtPrefix.TextChanged += delegate { RebuildPlanPreview(); };

            _numStartHost = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 200,
                Value = 1,
                Width = 55,
                BackColor = Theme.BgInput,
                ForeColor = Theme.TextPrimary,
                Font = Theme.FontBody
            };
            _numStartHost.ValueChanged += delegate { RebuildPlanPreview(); };

            Button btnExportAll = Theme.CreateButton("📦 ساخت فایل همه سیستم‌ها", Theme.Purple, 185, 32);
            btnExportAll.Click += delegate { ExportAllProfiles(); };

            Button btnApplySelectedHere = Theme.CreateButton("⚡ اعمال ردیف انتخابی روی این سیستم", Theme.Accent, 210, 32);
            btnApplySelectedHere.Click += delegate
            {
                if (_gridNodes.SelectedRows.Count > 0)
                {
                    int idx = _gridNodes.SelectedRows[0].Index;
                    if (idx >= 0 && idx < _currentPlan.Count)
                    {
                        ApplyProfileAsync(_currentPlan[idx]);
                    }
                }
            };

            cfgRow2.Controls.Add(MakeLbl("آی‌پی:"));
            cfgRow2.Controls.Add(_cbIpMode);
            cfgRow2.Controls.Add(MakeLbl("رنج:"));
            cfgRow2.Controls.Add(_txtPrefix);
            cfgRow2.Controls.Add(MakeLbl("شروع از:"));
            cfgRow2.Controls.Add(_numStartHost);
            cfgRow2.Controls.Add(btnExportAll);
            cfgRow2.Controls.Add(btnApplySelectedHere);

            _gridNodes = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleDataGrid(_gridNodes);
            _gridNodes.Columns.Add("Num", "#");
            _gridNodes.Columns.Add("Label", "نام سیستم / فایل");
            _gridNodes.Columns.Add("Role", "نقش");
            _gridNodes.Columns.Add("Ip", "آی‌پی اختصاصی");
            _gridNodes.Columns.Add("Gw", "Gateway");
            _gridNodes.Columns.Add("Wg", "Workgroup");
            _gridNodes.Columns[0].FillWeight = 8;
            _gridNodes.Columns[1].FillWeight = 24;
            _gridNodes.Columns[2].FillWeight = 16;
            _gridNodes.Columns[3].FillWeight = 20;
            _gridNodes.Columns[4].FillWeight = 18;
            _gridNodes.Columns[5].FillWeight = 14;

            designerCard.Controls.Add(_gridNodes);
            designerCard.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6, BackColor = Color.Transparent });
            designerCard.Controls.Add(cfgRow2);
            designerCard.Controls.Add(cfgRow1);
            designerCard.Controls.Add(lblDesTitle);

            this.Controls.Add(designerCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10 });
            this.Controls.Add(importCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(helpBanner);
        }

        private Label MakeLbl(string text)
        {
            return new Label
            {
                Text = text,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                AutoSize = true,
                Padding = new Padding(4, 6, 4, 0)
            };
        }

        public void RefreshImportAdapters()
        {
            _cbImportAdapter.Items.Clear();
            List<AdapterInfo> adapters = NetworkConfigService.GetNetworkAdapters();
            AdapterInfo primary = DiagnosticsService.FindPrimaryPhysicalAdapter();
            int sel = 0;
            for (int i = 0; i < adapters.Count; i++)
            {
                _cbImportAdapter.Items.Add(adapters[i].Name);
                if (primary != null && adapters[i].Name == primary.Name) sel = i;
            }
            if (_cbImportAdapter.Items.Count > 0) _cbImportAdapter.SelectedIndex = sel;
        }

        public void LoadProfileFromFile(string filePath)
        {
            try
            {
                _loadedImportProfile = TopologyService.LoadProfileFile(filePath);
                _lblImportPreview.Text = string.Format(
                    "✔ فایل آماده اعمال: {0}  |  نقش: {1}  |  آی‌پی: {2}  |  Gateway: {3}  |  Workgroup: {4}  |  سرور: {5}",
                    _loadedImportProfile.NodeLabel,
                    _loadedImportProfile.IsServer ? "سرور" : "کلاینت",
                    _loadedImportProfile.AssignedIp,
                    string.IsNullOrEmpty(_loadedImportProfile.Gateway) ? "-" : _loadedImportProfile.Gateway,
                    _loadedImportProfile.Workgroup,
                    _loadedImportProfile.ServerIp);
                _lblImportPreview.ForeColor = Theme.Success;
                _btnApplyImport.Enabled = true;
            }
            catch (Exception ex)
            {
                _loadedImportProfile = null;
                _btnApplyImport.Enabled = false;
                MessageBox.Show("خطا در خواندن فایل پروفایل:\n" + ex.Message, "خطای ایمپورت", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RebuildPlanPreview()
        {
            TopologyPlanRequest req = new TopologyPlanRequest();
            req.TopologyName = "Net32-Topology";
            req.TotalComputers = (int)_numCount.Value;
            req.HasDedicatedServer = (_cbModel.SelectedIndex == 0);
            req.Topology = (ConnectionTopology)_cbTopology.SelectedIndex;
            req.IpMode = (_cbIpMode.SelectedIndex == 0) ? IpModePreference.StaticRange : IpModePreference.AutoDhcp;
            req.IpPrefix = _txtPrefix.Text.Trim();
            req.StartHostOctet = (int)_numStartHost.Value;
            req.Workgroup = _txtWorkgroup.Text.Trim();

            _currentPlan = TopologyService.BuildPlan(req);
            _gridNodes.Rows.Clear();
            foreach (NodeProfile n in _currentPlan)
            {
                int idx = _gridNodes.Rows.Add(
                    n.NodeNumber,
                    n.NodeLabel,
                    n.IsServer ? "🖥 سرور (اصلی)" : "💻 کلاینت",
                    n.AssignedIp,
                    string.IsNullOrEmpty(n.Gateway) ? "-" : n.Gateway,
                    n.Workgroup);
                if (n.IsServer)
                {
                    _gridNodes.Rows[idx].Cells[2].Style.ForeColor = Theme.AccentHover;
                    _gridNodes.Rows[idx].Cells[2].Style.Font = Theme.FontBodyBold;
                }
            }
        }

        private void ExportAllProfiles()
        {
            using (FolderBrowserDialog fbd = new FolderBrowserDialog())
            {
                fbd.Description = "پوشه خروجی برای ذخیره فایل تنظیمات همه سیستم‌ها را انتخاب کنید:";
                string defaultDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Net32_Topology");
                fbd.SelectedPath = Directory.Exists(defaultDir) ? defaultDir : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

                if (fbd.ShowDialog() != DialogResult.OK) return;

                string targetDir = Path.Combine(fbd.SelectedPath, "Net32_Topology_" + DateTime.Now.ToString("yyyyMMdd_HHmm"));
                string summaryPath = TopologyService.ExportTopologyBundle(_currentPlan, targetDir);

                MessageBox.Show(
                    string.Format("فایل اختصاصی {0} سیستم با موفقیت ساخته شد!\n\nمسیر پوشه:\n{1}\n\nفایل هر کامپیوتر (.net32.json) را روی همان سیستم در Net32 ایمپورت کنید (یا اسکریپت _AutoSetup.bat آن را با Run as Administrator اجرا کنید).",
                        _currentPlan.Count, targetDir),
                    "توپولوژی شبکه ساخته شد",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                try { Process.Start("explorer.exe", targetDir); } catch { }
            }
        }

        private void ApplyProfileAsync(NodeProfile profile)
        {
            if (profile == null) return;

            string adapterName = _cbImportAdapter.SelectedItem != null ? _cbImportAdapter.SelectedItem.ToString() : null;
            DialogResult dr = MessageBox.Show(
                string.Format("آیا تنظیمات پروفایل «{0}» روی این سیستم (کارت شبکه: {1}) اعمال شود؟\n\n• آی‌پی: {2}\n• Gateway: {3}\n• Workgroup: {4}\n• فایروال، SMB و سرویس‌های شبکه به صورت خودکار هماهنگ می‌شوند.",
                    profile.NodeLabel,
                    string.IsNullOrEmpty(adapterName) ? "خودکار" : adapterName,
                    profile.AssignedIp,
                    string.IsNullOrEmpty(profile.Gateway) ? "-" : profile.Gateway,
                    profile.Workgroup),
                "تایید اعمال پروفایل توپولوژی",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (dr != DialogResult.Yes) return;

            _btnApplyImport.Enabled = false;
            _lblImportPreview.Text = "در حال اعمال پروفایل، تنظیم آی‌پی، Workgroup، سرویس‌ها و تست ارتباط با سرور...";
            _lblImportPreview.ForeColor = Theme.AccentHover;

            ThreadPool.QueueUserWorkItem(delegate
            {
                bool needsReboot;
                string report = TopologyService.ApplyImportedProfile(profile, _config, adapterName, _peerService, out needsReboot);
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        _btnApplyImport.Enabled = (_loadedImportProfile != null);
                        _lblImportPreview.Text = "✔ پروفایل «" + profile.NodeLabel + "» با موفقیت اعمال شد.";
                        _lblImportPreview.ForeColor = Theme.Success;
                        if (_onConfigApplied != null) _onConfigApplied();
                        MessageBox.Show(report, "گزارش همگام‌سازی توپولوژی", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    });
                }
            });
        }
    }
}
