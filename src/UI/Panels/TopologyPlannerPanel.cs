using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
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
        private ComboBox _cbSwitchType;
        private ComboBox _cbCableType;
        private ComboBox _cbIpMode;
        private TextBox _txtPrefix;
        private NumericUpDown _numStartHost;
        private TextBox _txtWorkgroup;
        private Label _lblPhysicalAdvice;

        private TopologyVisualCanvas _canvas;
        private DataGridView _gridNodes;
        private List<NodeProfile> _currentPlan = new List<NodeProfile>();

        public TopologyPlannerPanel(AppConfig config, PeerNetworkService peerService, Action onConfigApplied)
        {
            _config = config;
            _peerService = peerService;
            _onConfigApplied = onConfigApplied;

            this.Dock = DockStyle.Fill;
            this.BackColor = Theme.BgMain;
            this.Padding = new Padding(12);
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
            // 1. IMPORT CARD (Compact top bar for Client PCs)
            Panel importCard = Theme.CreateAccentCard(10, Theme.Success);
            importCard.Dock = DockStyle.Top;
            importCard.Height = 90;

            FlowLayoutPanel impRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 38,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent
            };

            _btnBrowseImport = Theme.CreateButton("📥 ایمپورت فایل (.net32.json)", Theme.Accent, 180, 32);
            _btnBrowseImport.Click += delegate
            {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Filter = "Net32 Profile (*.net32.json)|*.net32.json|JSON Files (*.json)|*.json";
                    if (ofd.ShowDialog() == DialogResult.OK) LoadProfileFromFile(ofd.FileName);
                }
            };

            _cbImportAdapter = Theme.CreateCombo(165);

            _btnApplyImport = Theme.CreateButton("⚡ اعمال روی این سیستم", Theme.Success, 165, 32);
            _btnApplyImport.Enabled = false;
            _btnApplyImport.Click += delegate { ApplyProfileAsync(_loadedImportProfile); };

            Button btnPinout = Theme.CreateButton("🎨 رنگ‌بندی سوکت RJ45", Theme.Warning, 150, 32);
            btnPinout.Click += delegate { ShowRj45PinoutGuide(); };

            impRow.Controls.Add(_btnBrowseImport);
            impRow.Controls.Add(MakeLbl("کارت:"));
            impRow.Controls.Add(_cbImportAdapter);
            impRow.Controls.Add(_btnApplyImport);
            impRow.Controls.Add(btnPinout);

            _lblImportPreview = new Label
            {
                Text = "برای کلاینت‌ها می‌توانید فایل Setup.exe اختصاصی بسازید (بدون نیاز به Net32) یا فایل .net32.json را اینجا رها کنید.",
                Font = Theme.FontSmall,
                ForeColor = Theme.TextSecondary,
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };

            importCard.Controls.Add(_lblImportPreview);
            importCard.Controls.Add(impRow);

            // 2. DESIGNER & GRAPHICAL TOPOLOGY CARD
            Panel designerCard = Theme.CreateAccentCard(10, Theme.Purple);
            designerCard.Dock = DockStyle.Fill;

            // Row 1: Count, Model, Topology, Switch/Hub, Cable
            FlowLayoutPanel cfgRow1 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 36,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent
            };

            _numCount = new NumericUpDown
            {
                Minimum = 2,
                Maximum = 50,
                Value = 5,
                Width = 52,
                BackColor = Theme.BgInput,
                ForeColor = Theme.TextPrimary,
                Font = Theme.FontBody
            };
            _numCount.ValueChanged += delegate { RebuildPlanPreview(); };

            _cbModel = Theme.CreateCombo(165);
            _cbModel.Items.Add("سرور + کلاینت‌ها");
            _cbModel.Items.Add("شبکه هم‌سطح");
            _cbModel.SelectedIndex = 0;
            _cbModel.SelectedIndexChanged += delegate { RebuildPlanPreview(); };

            _cbTopology = Theme.CreateCombo(120);
            _cbTopology.Items.Add("لن + لن");
            _cbTopology.Items.Add("لن + وایرلس");
            _cbTopology.Items.Add("وایرلس + وایرلس");
            _cbTopology.SelectedIndex = (int)_config.Topology;
            _cbTopology.SelectedIndexChanged += delegate { RebuildPlanPreview(); };

            _cbSwitchType = Theme.CreateCombo(145);
            _cbSwitchType.Items.Add("سوئیچ گیگابیتی");
            _cbSwitchType.Items.Add("سوئیچ 10/100");
            _cbSwitchType.Items.Add("هاب قدیمی");
            _cbSwitchType.Items.Add("روتر میکروتیک");
            _cbSwitchType.SelectedIndex = 0;
            _cbSwitchType.SelectedIndexChanged += delegate { RebuildPlanPreview(); };

            _cbCableType = Theme.CreateCombo(105);
            _cbCableType.Items.Add("Cat6");
            _cbCableType.Items.Add("Cat5e");
            _cbCableType.Items.Add("Cat5 قدیمی");
            _cbCableType.SelectedIndex = 0;
            _cbCableType.SelectedIndexChanged += delegate { RebuildPlanPreview(); };

            cfgRow1.Controls.Add(MakeLbl("تعداد:"));
            cfgRow1.Controls.Add(_numCount);
            cfgRow1.Controls.Add(MakeLbl("مدل:"));
            cfgRow1.Controls.Add(_cbModel);
            cfgRow1.Controls.Add(MakeLbl("اتصال:"));
            cfgRow1.Controls.Add(_cbTopology);
            cfgRow1.Controls.Add(MakeLbl("سوئیچ/هاب:"));
            cfgRow1.Controls.Add(_cbSwitchType);
            cfgRow1.Controls.Add(MakeLbl("کابل:"));
            cfgRow1.Controls.Add(_cbCableType);

            // Row 2: IP Mode, Prefix, Start, Workgroup, Export EXE/JSON
            FlowLayoutPanel cfgRow2 = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 38,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Color.Transparent
            };

            _cbIpMode = Theme.CreateCombo(130);
            _cbIpMode.Items.Add("آی‌پی ثابت دستی");
            _cbIpMode.Items.Add("خودکار (DHCP)");
            _cbIpMode.SelectedIndex = 0;
            _cbIpMode.SelectedIndexChanged += delegate
            {
                bool isStatic = (_cbIpMode.SelectedIndex == 0);
                _txtPrefix.Enabled = isStatic;
                _numStartHost.Enabled = isStatic;
                RebuildPlanPreview();
            };

            _txtPrefix = Theme.CreateInput(string.IsNullOrEmpty(_config.PreferredIpPrefix) ? "192.168.137" : _config.PreferredIpPrefix, 98);
            _txtPrefix.RightToLeft = RightToLeft.No;
            _txtPrefix.TextChanged += delegate { RebuildPlanPreview(); };

            _numStartHost = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 200,
                Value = 1,
                Width = 48,
                BackColor = Theme.BgInput,
                ForeColor = Theme.TextPrimary,
                Font = Theme.FontBody
            };
            _numStartHost.ValueChanged += delegate { RebuildPlanPreview(); };

            _txtWorkgroup = Theme.CreateInput(string.IsNullOrEmpty(_config.PreferredWorkgroup) ? "WORKGROUP" : _config.PreferredWorkgroup, 95);
            _txtWorkgroup.RightToLeft = RightToLeft.No;
            _txtWorkgroup.TextChanged += delegate { RebuildPlanPreview(); };

            Button btnExportAll = Theme.CreateButton("📦 ساخت خروجی EXE و JSON همه سیستم‌ها", Theme.Purple, 245, 32);
            btnExportAll.Click += delegate { ExportAllProfiles(); };

            Button btnApplySelectedHere = Theme.CreateButton("⚡ اعمال ردیف انتخابی", Theme.Accent, 138, 32);
            btnApplySelectedHere.Click += delegate
            {
                if (_gridNodes.SelectedRows.Count > 0)
                {
                    int idx = _gridNodes.SelectedRows[0].Index;
                    if (idx >= 0 && idx < _currentPlan.Count) ApplyProfileAsync(_currentPlan[idx]);
                }
            };

            cfgRow2.Controls.Add(MakeLbl("آی‌پی:"));
            cfgRow2.Controls.Add(_cbIpMode);
            cfgRow2.Controls.Add(MakeLbl("رنج:"));
            cfgRow2.Controls.Add(_txtPrefix);
            cfgRow2.Controls.Add(MakeLbl("شروع:"));
            cfgRow2.Controls.Add(_numStartHost);
            cfgRow2.Controls.Add(MakeLbl("WG:"));
            cfgRow2.Controls.Add(_txtWorkgroup);
            cfgRow2.Controls.Add(btnExportAll);
            cfgRow2.Controls.Add(btnApplySelectedHere);

            // Physical Layer Smart Advisor Strip
            _lblPhysicalAdvice = new Label
            {
                Text = "✔ لایه فیزیکی بهینه است.",
                Font = Theme.FontSmall,
                ForeColor = Theme.Success,
                BackColor = Color.Transparent,
                Dock = DockStyle.Top,
                Height = 24,
                TextAlign = ContentAlignment.MiddleRight
            };

            // LIVE GRAPHICAL TOPOLOGY CANVAS (double-click any PC node to toggle LAN / Wi-Fi!)
            _canvas = new TopologyVisualCanvas();
            _canvas.Dock = DockStyle.Top;
            _canvas.Height = 195;
            _canvas.NodeClicked += delegate(int nodeIdx)
            {
                if (nodeIdx >= 0 && nodeIdx < _gridNodes.Rows.Count)
                {
                    _gridNodes.ClearSelection();
                    _gridNodes.Rows[nodeIdx].Selected = true;
                }
            };
            _canvas.NodeDoubleClicked += delegate(int nodeIdx)
            {
                ToggleNodeConnectionType(nodeIdx);
            };

            _gridNodes = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleDataGrid(_gridNodes);
            _gridNodes.ReadOnly = false;
            _gridNodes.EditMode = DataGridViewEditMode.EditOnEnter;
            _gridNodes.Columns.Add("Num", "#");
            _gridNodes.Columns.Add("Label", "نام سیستم (قابل ویرایش)");
            _gridNodes.Columns.Add("Role", "نقش (دبل‌کلیک)");
            _gridNodes.Columns.Add("Link", "اتصال (دبل‌کلیک)");
            _gridNodes.Columns.Add("Ip", "آی‌پی (قابل ویرایش)");
            _gridNodes.Columns.Add("Gw", "Gateway (قابل ویرایش)");
            _gridNodes.Columns.Add("Wg", "Workgroup (قابل ویرایش)");
            _gridNodes.Columns[0].ReadOnly = true;
            _gridNodes.Columns[2].ReadOnly = true;
            _gridNodes.Columns[3].ReadOnly = true;
            _gridNodes.Columns[0].FillWeight = 6;
            _gridNodes.Columns[1].FillWeight = 22;
            _gridNodes.Columns[2].FillWeight = 14;
            _gridNodes.Columns[3].FillWeight = 14;
            _gridNodes.Columns[4].FillWeight = 16;
            _gridNodes.Columns[5].FillWeight = 15;
            _gridNodes.Columns[6].FillWeight = 13;
            _gridNodes.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0 || e.RowIndex >= _currentPlan.Count) return;
                if (e.ColumnIndex == 3)
                {
                    ToggleNodeConnectionType(e.RowIndex);
                }
                else if (e.ColumnIndex == 2)
                {
                    _currentPlan[e.RowIndex].IsServer = !_currentPlan[e.RowIndex].IsServer;
                    _currentPlan[e.RowIndex].Scenario = _currentPlan[e.RowIndex].IsServer ? ScenarioType.Server : ScenarioType.Client;
                    BindPlanGridAndCanvas((ConnectionTopology)_cbTopology.SelectedIndex);
                }
            };
            _gridNodes.CellEndEdit += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0 || e.RowIndex >= _currentPlan.Count) return;
                NodeProfile node = _currentPlan[e.RowIndex];
                string val = Convert.ToString(_gridNodes.Rows[e.RowIndex].Cells[e.ColumnIndex].Value ?? "").Trim();
                if (e.ColumnIndex == 1 && !string.IsNullOrEmpty(val)) node.NodeLabel = val;
                else if (e.ColumnIndex == 4 && !string.IsNullOrEmpty(val)) node.AssignedIp = val;
                else if (e.ColumnIndex == 5) node.Gateway = (val == "-") ? "" : val;
                else if (e.ColumnIndex == 6 && !string.IsNullOrEmpty(val)) node.Workgroup = val;
                _canvas.Invalidate();
            };
            _gridNodes.SelectionChanged += delegate
            {
                if (_gridNodes.SelectedRows.Count > 0)
                {
                    _canvas.SelectedIndex = _gridNodes.SelectedRows[0].Index;
                    _canvas.Invalidate();
                }
            };

            designerCard.Controls.Add(_gridNodes);
            designerCard.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6, BackColor = Color.Transparent });
            designerCard.Controls.Add(_canvas);
            designerCard.Controls.Add(_lblPhysicalAdvice);
            designerCard.Controls.Add(cfgRow2);
            designerCard.Controls.Add(cfgRow1);

            this.Controls.Add(designerCard);
            this.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            this.Controls.Add(importCard);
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
                Padding = new Padding(3, 6, 3, 0)
            };
        }

        private void ShowRj45PinoutGuide()
        {
            MessageBox.Show(
                "استاندارد جهانی رنگ‌بندی سوکت شبکه RJ45 (T568B):\n" +
                "(وقتی گیره پلاستیکی سوکت به سمت پشت و پین‌های طلایی رو به شماست، از چپ به راست)\n\n" +
                "  1. سفید-نارنجی  (TX+)\n" +
                "  2. نارنجی       (TX-)\n" +
                "  3. سفید-سبز     (RX+)\n" +
                "  4. آبی          (گیگابیت)\n" +
                "  5. سفید-آبی     (گیگابیت)\n" +
                "  6. سبز          (RX-)\n" +
                "  7. سفید-قهوه‌ای (گیگابیت)\n" +
                "  8. قهوه‌ای      (گیگابیت)\n\n" +
                "💡 نکته عیب‌یابی مهم:\n" +
                "• اگر هر دو سر کابل دقیقاً همین ترتیب را نداشته باشد یا یکی از پین‌های ۴، ۵، ۷، ۸ شل باشد، سرعت شبکه از 1000Mbps به 100Mbps افت می‌کند یا پینگ تایم‌اوت می‌دهد.\n" +
                "• برای متراژ بالای ۵۰ متر حتماً از کابل Cat6 تمام‌مس (100% Copper) و سوئیچ گیگابیتی استفاده کنید.",
                "راهنمای استاندارد سوکت‌زنی و کابل شبکه",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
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
                    "✔ فایل آماده اعمال: {0}  |  نقش: {1}  |  آی‌پی: {2}  |  Gateway: {3}  |  Workgroup: {4}",
                    _loadedImportProfile.NodeLabel,
                    _loadedImportProfile.IsServer ? "سرور" : "کلاینت",
                    _loadedImportProfile.AssignedIp,
                    string.IsNullOrEmpty(_loadedImportProfile.Gateway) ? "-" : _loadedImportProfile.Gateway,
                    _loadedImportProfile.Workgroup);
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
            BindPlanGridAndCanvas(req.Topology);

            // Physical Layer Smart Advisor
            string hubName = _cbSwitchType.SelectedItem != null ? _cbSwitchType.SelectedItem.ToString() : "سوئیچ گیگابیتی";
            int nCount = req.TotalComputers;
            int swIdx = _cbSwitchType.SelectedIndex;
            int cbIdx = _cbCableType.SelectedIndex;
            if (swIdx == 2) // Old Hub
            {
                _lblPhysicalAdvice.Text = "⚠ هشدار سخت‌افزاری: هاب قدیمی ترافیک را بین همه پورت‌ها پخش (Collision) می‌کند و باعث افت شدید سرعت و پینگ می‌شود! حتماً سوئیچ گیگابیتی جایگزین کنید.";
                _lblPhysicalAdvice.ForeColor = Theme.Danger;
            }
            else if (swIdx == 1 || cbIdx == 2) // 10/100 switch or Cat5
            {
                _lblPhysicalAdvice.Text = "⚠ محدودیت سرعت فیزیکی: سوئیچ 10/100 یا کابل Cat5 حداکثر ~11 MB/s سرعت انتقال فایل می‌دهد. برای شبکه سریع از Cat5e/Cat6 و سوئیچ گیگابیتی استفاده کنید.";
                _lblPhysicalAdvice.ForeColor = Theme.Warning;
            }
            else if (nCount >= 8 && swIdx != 3)
            {
                _lblPhysicalAdvice.Text = string.Format("💡 پیشنهاد شبکه {0} سیستمه: برای پایداری بهتر از سوئیچ گیگابیتی ۱۶ پورت یا روتر میکروتیک (تب ابزارها ← میکروتیک) و کابل Cat6 با سوکت T568B استفاده کنید.", nCount);
                _lblPhysicalAdvice.ForeColor = Theme.AccentHover;
            }
            else
            {
                _lblPhysicalAdvice.Text = string.Format("✔ لایه فیزیکی مناسب است ({0} + کابل {1} برای {2} سیستم — برای تغییر لن/وایرلس هر سیستم روی آن دبل‌کلیک کنید).", hubName, _cbCableType.SelectedItem, nCount);
                _lblPhysicalAdvice.ForeColor = Theme.Success;
            }
        }

        private void ToggleNodeConnectionType(int idx)
        {
            if (idx < 0 || idx >= _currentPlan.Count) return;
            _currentPlan[idx].UseWireless = !_currentPlan[idx].UseWireless;
            BindPlanGridAndCanvas((ConnectionTopology)_cbTopology.SelectedIndex);
            if (idx < _gridNodes.Rows.Count)
            {
                _gridNodes.ClearSelection();
                _gridNodes.Rows[idx].Selected = true;
            }
        }

        private void BindPlanGridAndCanvas(ConnectionTopology topo)
        {
            _gridNodes.Rows.Clear();
            foreach (NodeProfile n in _currentPlan)
            {
                int idx = _gridNodes.Rows.Add(
                    n.NodeNumber,
                    n.NodeLabel,
                    n.IsServer ? "🖥 سرور (اصلی)" : "💻 کلاینت",
                    n.UseWireless ? "📶 Wi-Fi" : "🔌 LAN",
                    n.AssignedIp,
                    string.IsNullOrEmpty(n.Gateway) ? "-" : n.Gateway,
                    n.Workgroup);
                if (n.IsServer)
                {
                    _gridNodes.Rows[idx].Cells[2].Style.ForeColor = Theme.AccentHover;
                    _gridNodes.Rows[idx].Cells[2].Style.Font = Theme.FontBodyBold;
                }
                _gridNodes.Rows[idx].Cells[3].Style.ForeColor = n.UseWireless ? Theme.Purple : Theme.AccentHover;
            }
            string hubName = _cbSwitchType.SelectedItem != null ? _cbSwitchType.SelectedItem.ToString() : "سوئیچ گیگابیتی";
            _canvas.UpdateTopology(_currentPlan, topo, hubName);
        }

        private void ExportAllProfiles()
        {
            using (FolderBrowserDialog fbd = new FolderBrowserDialog())
            {
                fbd.Description = "پوشه خروجی برای ذخیره فایل‌های EXE و JSON هر کامپیوتر را انتخاب کنید:";
                fbd.SelectedPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (fbd.ShowDialog() != DialogResult.OK) return;

                string targetDir = Path.Combine(fbd.SelectedPath, "Net32_Topology_" + DateTime.Now.ToString("yyyyMMdd_HHmm"));
                _lblImportPreview.Text = "در حال کامپایل فایل اجرایی (EXE) اختصاصی برای هر سیستم...";
                _lblImportPreview.ForeColor = Theme.AccentHover;

                ThreadPool.QueueUserWorkItem(delegate
                {
                    TopologyService.ExportTopologyBundle(_currentPlan, targetDir);
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            _lblImportPreview.Text = "✔ فایل‌های Setup.exe و .net32.json همه سیستم‌ها با موفقیت ساخته شد!";
                            _lblImportPreview.ForeColor = Theme.Success;
                            MessageBox.Show(
                                string.Format("برای تمام {0} سیستم هم فایل اجرایی مستقیم (PC-XX_Setup.exe) و هم فایل پروفایل (.net32.json) ساخته شد!\n\nمسیر پوشه:\n{1}\n\nکافی است فایل EXE هر کامپیوتر را روی همان سیستم اجرا کنید.",
                                    _currentPlan.Count, targetDir),
                                "خروجی توپولوژی ساخته شد",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Information);
                            try { Process.Start("explorer.exe", targetDir); } catch { }
                        });
                    }
                });
            }
        }

        private void ApplyProfileAsync(NodeProfile profile)
        {
            if (profile == null) return;
            string adapterName = _cbImportAdapter.SelectedItem != null ? _cbImportAdapter.SelectedItem.ToString() : null;
            DialogResult dr = MessageBox.Show(
                string.Format("آیا تنظیمات پروفایل «{0}» روی این سیستم (کارت: {1}) اعمال شود؟\nآی‌پی: {2} | Gateway: {3} | Workgroup: {4}",
                    profile.NodeLabel, string.IsNullOrEmpty(adapterName) ? "خودکار" : adapterName,
                    profile.AssignedIp, string.IsNullOrEmpty(profile.Gateway) ? "-" : profile.Gateway, profile.Workgroup),
                "تایید اعمال پروفایل",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (dr != DialogResult.Yes) return;

            _btnApplyImport.Enabled = false;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool needsReboot;
                string report = TopologyService.ApplyImportedProfile(profile, _config, adapterName, _peerService, out needsReboot);
                if (!this.IsDisposed && this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        _btnApplyImport.Enabled = (_loadedImportProfile != null);
                        if (_onConfigApplied != null) _onConfigApplied();
                        MessageBox.Show(report, "گزارش همگام‌سازی توپولوژی", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    });
                }
            });
        }
    }

    internal class TopologyVisualCanvas : DoubleBufferedPanel
    {
        private List<NodeProfile> _nodes = new List<NodeProfile>();
        private ConnectionTopology _topology = ConnectionTopology.LanToLan;
        private string _hubLabel = "سوئیچ گیگابیتی";
        private readonly List<Rectangle> _hitBoxes = new List<Rectangle>();

        public int SelectedIndex { get; set; }
        public event Action<int> NodeClicked;
        public event Action<int> NodeDoubleClicked;

        public TopologyVisualCanvas()
        {
            SelectedIndex = 0;
            this.BackColor = Theme.BgInput;
            this.Cursor = Cursors.Hand;
            this.MouseClick += delegate(object s, MouseEventArgs e)
            {
                for (int i = 0; i < _hitBoxes.Count; i++)
                {
                    if (_hitBoxes[i].Contains(e.Location))
                    {
                        SelectedIndex = i;
                        Invalidate();
                        Action<int> h = NodeClicked;
                        if (h != null) h(i);
                        break;
                    }
                }
            };
            this.MouseDoubleClick += delegate(object s, MouseEventArgs e)
            {
                for (int i = 0; i < _hitBoxes.Count; i++)
                {
                    if (_hitBoxes[i].Contains(e.Location))
                    {
                        Action<int> h = NodeDoubleClicked;
                        if (h != null) h(i);
                        break;
                    }
                }
            };
        }

        public void UpdateTopology(List<NodeProfile> nodes, ConnectionTopology topology, string hubLabel)
        {
            _nodes = nodes ?? new List<NodeProfile>();
            _topology = topology;
            _hubLabel = hubLabel ?? "سوئیچ";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            _hitBoxes.Clear();

            Rectangle outer = new Rectangle(1, 1, this.Width - 3, this.Height - 3);
            using (GraphicsPath bgPath = IconGenerator.RoundedRect(outer, 12))
            using (LinearGradientBrush bg = new LinearGradientBrush(outer, Color.FromArgb(10, 15, 29), Color.FromArgb(18, 28, 52), 90f))
            {
                g.FillPath(bg, bgPath);
                using (Pen border = new Pen(Theme.Border, 1)) g.DrawPath(border, bgPath);
            }

            if (_nodes.Count == 0 || this.Width < 120) return;

            int visibleCount = Math.Min(_nodes.Count, 8);
            int hubW = 148, hubH = 42;
            Rectangle hubRect = new Rectangle((this.Width - hubW) / 2, 16, hubW, hubH);
            Point hubBottom = new Point(hubRect.X + hubRect.Width / 2, hubRect.Bottom);

            int cardW = Math.Min(116, Math.Max(78, (this.Width - 36) / visibleCount - 8));
            int cardH = 62;
            int totalW = visibleCount * cardW + (visibleCount - 1) * 8;
            int startX = (this.Width - totalW) / 2;
            int cardY = this.Height - cardH - 18;

            // Draw glowing links from Hub to each PC node
            for (int i = 0; i < visibleCount; i++)
            {
                NodeProfile n = _nodes[i];
                int cx = startX + i * (cardW + 8);
                Rectangle nodeRect = new Rectangle(cx, cardY, cardW, cardH);
                _hitBoxes.Add(nodeRect);

                Point nodeTop = new Point(nodeRect.X + nodeRect.Width / 2, nodeRect.Y);
                bool isWifiLink = n.UseWireless;

                using (Pen linkPen = new Pen(n.IsServer ? Theme.Success : (isWifiLink ? Theme.Purple : Theme.Accent), i == SelectedIndex ? 2.5f : 1.6f))
                {
                    if (isWifiLink) linkPen.DashStyle = DashStyle.Dash;
                    g.DrawBezier(linkPen, hubBottom, new Point(hubBottom.X, hubBottom.Y + 26), new Point(nodeTop.X, nodeTop.Y - 26), nodeTop);
                }

                // Draw PC Card
                using (GraphicsPath np = IconGenerator.RoundedRect(nodeRect, 9))
                {
                    Color fillC = (i == SelectedIndex) ? Color.FromArgb(30, 56, 102) : Theme.BgCard;
                    using (SolidBrush nb = new SolidBrush(fillC)) g.FillPath(nb, np);
                    using (Pen nbPen = new Pen(n.IsServer ? Theme.Success : (i == SelectedIndex ? Theme.AccentHover : Theme.Border), i == SelectedIndex ? 2f : 1f))
                        g.DrawPath(nbPen, np);
                }

                string shortName = !string.IsNullOrEmpty(n.NodeLabel) ? n.NodeLabel : ("PC-" + n.NodeNumber.ToString("00"));
                if (shortName.Length > 12) shortName = shortName.Substring(0, 12);
                string iconTitle = (n.IsServer ? "🖥 " : "💻 ") + shortName;
                TextRenderer.DrawText(g, iconTitle, Theme.FontBodyBold, new Rectangle(nodeRect.X + 2, nodeRect.Y + 6, nodeRect.Width - 4, 20),
                    n.IsServer ? Theme.Success : Theme.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                TextRenderer.DrawText(g, n.AssignedIp, Theme.FontSmall, new Rectangle(nodeRect.X + 2, nodeRect.Y + 26, nodeRect.Width - 4, 18),
                    Theme.AccentHover, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                TextRenderer.DrawText(g, isWifiLink ? "📶 Wi-Fi" : "🔌 LAN", new Font(Theme.FontSmall.FontFamily, 7.2f), new Rectangle(nodeRect.X + 2, nodeRect.Y + 43, nodeRect.Width - 4, 16),
                    Theme.TextSecondary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            // Draw Central Hub/Switch/MikroTik Node
            using (GraphicsPath hp = IconGenerator.RoundedRect(hubRect, 11))
            using (LinearGradientBrush hg = new LinearGradientBrush(hubRect, Theme.Indigo, Theme.Accent, 0f))
            {
                g.FillPath(hg, hp);
                using (Pen hpPen = new Pen(Color.FromArgb(140, 255, 255, 255), 1.2f)) g.DrawPath(hpPen, hp);
            }
            TextRenderer.DrawText(g, "📡 " + _hubLabel, Theme.FontBodyBold, hubRect, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft);

            if (_nodes.Count > visibleCount)
            {
                string more = string.Format("+ {0} سیستم دیگر در جدول پایین", _nodes.Count - visibleCount);
                TextRenderer.DrawText(g, more, Theme.FontSmall, new Rectangle(10, 8, 220, 22), Theme.Warning, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft);
            }
        }
    }
}
