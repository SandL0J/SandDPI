using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SandDPI
{
    public sealed class DiagnosticsForm : Form
    {
        private readonly EngineController _controller;
        private readonly AppSettings _settings;
        private readonly Action _onDnsChanged;
        private readonly Action _onNetworkReset;

        private Label _lblTitle;
        private SegmentedControl _tabs;
        private Panel _headerDivider;

        // Tab 0: Connection Check
        private Panel _tabCheck;
        private CalmButton _btnRunCheck;
        private CalmButton _btnResetNet;
        private CalmButton _btnExportReport;
        private Label _lblCheckSummary;
        private CalmDataGridView _gridCheck;
        private List<DiagnosticCheckRow> _lastDiagRows = new List<DiagnosticCheckRow>();

        // Tab 1: DNS Speed Test
        private Panel _tabDns;
        private CalmButton _btnRunDns;
        private CalmButton _btnPickFastestDns;
        private Label _lblDnsSummary;
        private CalmDataGridView _gridDns;

        // Tab 2: Live Log
        private Panel _tabLog;
        private Label _lblLogInfo;
        private CalmButton _btnCopyLog;
        private CalmButton _btnClearLog;
        private RichTextBox _rtbLog;
        private Timer _logTimer;
        private readonly List<string> _logBuffer = new List<string>(256);
        private DpiScaleAdapter _dpiAdapter;
        private float _baselineScale = 1.0f;
        private const int MaxVisibleLogLines = 500;
        private bool _showingEmptyLogPlaceholder;

        private int _activeTab;
        private bool _isBusyCheck;
        private bool _isBusyDns;
        private bool _isBusyReset;
        private Icon _windowIcon;

        public DiagnosticsForm(
            EngineController controller,
            AppSettings settings,
            int initialTabIndex,
            Action onDnsChanged,
            Action onNetworkReset)
        {
            _controller = controller;
            _settings = settings ?? new AppSettings();
            _onDnsChanged = onDnsChanged;
            _onNetworkReset = onNetworkReset;
            _activeTab = (initialTabIndex >= 0 && initialTabIndex <= 2) ? initialTabIndex : 0;

            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.AutoScaleMode = AutoScaleMode.None;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Theme.BgCanvas;
            this.ForeColor = Theme.TextPrimary;
            this.Font = Theme.FontBody;
            this.DoubleBuffered = true;
            this.KeyPreview = true;
            _baselineScale = Theme.GetDpiScale(this);
            this.ClientSize = new Size(Theme.Scale(_baselineScale, 640), Theme.Scale(_baselineScale, 500));

            _windowIcon = AppIcon.CreateAppIcon();
            this.Icon = _windowIcon;
            Theme.ApplyDarkTitleBar(this);

            BuildLayout();
            _dpiAdapter = new DpiScaleAdapter(this, 640, 500, _baselineScale);
            ApplyLocalization();
            SwitchTab(_activeTab);

            _logTimer = new Timer();
            _logTimer.Interval = 350;
            _logTimer.Tick += OnLogTimerTick;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Theme.WmDpiChanged && _dpiAdapter != null && _dpiAdapter.HandleWmDpiChanged(ref m))
            {
                return;
            }
            base.WndProc(ref m);
        }

        public void SelectTab(int index)
        {
            if (index >= 0 && index <= 2)
            {
                _tabs.SelectedIndex = index;
                SwitchTab(index);
            }
        }

        private void BuildLayout()
        {
            int pad = Theme.Scale(this, 20);
            int w = this.ClientSize.Width;
            int h = this.ClientSize.Height;
            int contentW = w - (pad * 2);

            _lblTitle = new Label();
            _lblTitle.AutoSize = false;
            _lblTitle.UseMnemonic = false;
            _lblTitle.Font = Theme.FontTitle;
            _lblTitle.ForeColor = Theme.TextPrimary;
            _lblTitle.BackColor = Theme.BgCanvas;
            _lblTitle.Bounds = new Rectangle(pad, Theme.Scale(this, 14), contentW, Theme.Scale(this, 26));
            this.Controls.Add(_lblTitle);

            _tabs = new SegmentedControl();
            _tabs.UseAccentActive = false;
            _tabs.Bounds = new Rectangle(pad, Theme.Scale(this, 48), contentW, Theme.Scale(this, 34));
            _tabs.SelectedIndexChanged += delegate
            {
                SwitchTab(_tabs.SelectedIndex);
            };
            this.Controls.Add(_tabs);

            int dividerY = Theme.Scale(this, 92);
            _headerDivider = new Panel();
            _headerDivider.BackColor = Theme.BorderSubtle;
            _headerDivider.Bounds = new Rectangle(0, dividerY, w, 1);
            this.Controls.Add(_headerDivider);

            int bodyTop = dividerY + Theme.Scale(this, 14);
            int bodyH = h - bodyTop - Theme.Scale(this, 16);

            BuildCheckTab(pad, bodyTop, contentW, bodyH);
            BuildDnsTab(pad, bodyTop, contentW, bodyH);
            BuildLogTab(pad, bodyTop, contentW, bodyH);
        }

        private void BuildCheckTab(int left, int top, int width, int height)
        {
            _tabCheck = new Panel();
            _tabCheck.BackColor = Theme.BgCanvas;
            _tabCheck.Bounds = new Rectangle(left, top, width, height);
            this.Controls.Add(_tabCheck);

            int btnH = Theme.Scale(this, 34);
            int gap = Theme.Scale(this, 8);

            _btnRunCheck = new CalmButton();
            _btnRunCheck.Style = ButtonStyle.Primary;
            _btnRunCheck.Font = Theme.FontSection;
            _btnRunCheck.Bounds = new Rectangle(0, 0, Theme.Scale(this, 142), btnH);
            _btnRunCheck.Click += OnRunCheckClick;
            _tabCheck.Controls.Add(_btnRunCheck);

            _btnResetNet = new CalmButton();
            _btnResetNet.Style = ButtonStyle.Secondary;
            _btnResetNet.Bounds = new Rectangle(_btnRunCheck.Right + gap, 0, Theme.Scale(this, 118), btnH);
            _btnResetNet.Click += OnResetNetworkClick;
            _tabCheck.Controls.Add(_btnResetNet);

            int exportW = Theme.Scale(this, 198);
            _btnExportReport = new CalmButton();
            _btnExportReport.Style = ButtonStyle.Ghost;
            _btnExportReport.Bounds = new Rectangle(width - exportW, 0, exportW, btnH);
            _btnExportReport.Click += OnExportReportClick;
            _tabCheck.Controls.Add(_btnExportReport);

            _lblCheckSummary = new Label();
            _lblCheckSummary.AutoSize = false;
            _lblCheckSummary.UseMnemonic = false;
            _lblCheckSummary.Font = Theme.FontCaption;
            _lblCheckSummary.ForeColor = Theme.TextSecondary;
            _lblCheckSummary.BackColor = Theme.BgCanvas;
            _lblCheckSummary.Bounds = new Rectangle(0, btnH + Theme.Scale(this, 10), width, Theme.Scale(this, 20));
            _tabCheck.Controls.Add(_lblCheckSummary);

            int gridTop = _lblCheckSummary.Bottom + Theme.Scale(this, 8);
            _gridCheck = new CalmDataGridView();
            _gridCheck.Bounds = new Rectangle(0, gridTop, width, Math.Max(100, height - gridTop));
            _gridCheck.ApplyCalmTheme();
            _gridCheck.RowTemplate.Height = Theme.Scale(this, 34);
            _gridCheck.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            _gridCheck.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
            _gridCheck.Columns.Add(CreateColumn("colCheck", string.Empty, Theme.Scale(this, 146), DataGridViewAutoSizeColumnMode.None));
            _gridCheck.Columns.Add(CreateColumn("colStatus", string.Empty, Theme.Scale(this, 74), DataGridViewAutoSizeColumnMode.None));
            _gridCheck.Columns.Add(CreateColumn("colDetails", string.Empty, Theme.Scale(this, 190), DataGridViewAutoSizeColumnMode.Fill));
            _gridCheck.Columns.Add(CreateColumn("colRec", string.Empty, Theme.Scale(this, 180), DataGridViewAutoSizeColumnMode.None));
            _tabCheck.Controls.Add(_gridCheck);
        }

        private void BuildDnsTab(int left, int top, int width, int height)
        {
            _tabDns = new Panel();
            _tabDns.BackColor = Theme.BgCanvas;
            _tabDns.Bounds = new Rectangle(left, top, width, height);
            this.Controls.Add(_tabDns);

            int btnH = Theme.Scale(this, 34);
            int gap = Theme.Scale(this, 8);

            _btnRunDns = new CalmButton();
            _btnRunDns.Style = ButtonStyle.Primary;
            _btnRunDns.Font = Theme.FontSection;
            _btnRunDns.Bounds = new Rectangle(0, 0, Theme.Scale(this, 162), btnH);
            _btnRunDns.Click += OnRunDnsClick;
            _tabDns.Controls.Add(_btnRunDns);

            _btnPickFastestDns = new CalmButton();
            _btnPickFastestDns.Style = ButtonStyle.Secondary;
            _btnPickFastestDns.Bounds = new Rectangle(_btnRunDns.Right + gap, 0, Theme.Scale(this, 212), btnH);
            _btnPickFastestDns.Click += OnPickFastestDnsClick;
            _tabDns.Controls.Add(_btnPickFastestDns);

            _lblDnsSummary = new Label();
            _lblDnsSummary.AutoSize = false;
            _lblDnsSummary.UseMnemonic = false;
            _lblDnsSummary.Font = Theme.FontCaption;
            _lblDnsSummary.ForeColor = Theme.TextSecondary;
            _lblDnsSummary.BackColor = Theme.BgCanvas;
            _lblDnsSummary.Bounds = new Rectangle(0, btnH + Theme.Scale(this, 10), width, Theme.Scale(this, 20));
            _tabDns.Controls.Add(_lblDnsSummary);

            int gridTop = _lblDnsSummary.Bottom + Theme.Scale(this, 8);
            _gridDns = new CalmDataGridView();
            _gridDns.Bounds = new Rectangle(0, gridTop, width, Math.Max(100, height - gridTop));
            _gridDns.ApplyCalmTheme();
            _gridDns.RowTemplate.Height = Theme.Scale(this, 30);
            _gridDns.Columns.Add(CreateColumn("colProvider", string.Empty, Theme.Scale(this, 148), DataGridViewAutoSizeColumnMode.None));
            _gridDns.Columns.Add(CreateColumn("colServer", string.Empty, Theme.Scale(this, 128), DataGridViewAutoSizeColumnMode.None));
            _gridDns.Columns.Add(CreateColumn("colLatency", string.Empty, Theme.Scale(this, 118), DataGridViewAutoSizeColumnMode.None));
            _gridDns.Columns.Add(CreateColumn("colDnsStatus", string.Empty, Theme.Scale(this, 160), DataGridViewAutoSizeColumnMode.Fill));
            _tabDns.Controls.Add(_gridDns);
        }

        private void BuildLogTab(int left, int top, int width, int height)
        {
            _tabLog = new Panel();
            _tabLog.BackColor = Theme.BgCanvas;
            _tabLog.Bounds = new Rectangle(left, top, width, height);
            this.Controls.Add(_tabLog);

            int btnH = Theme.Scale(this, 30);
            int clearW = Theme.Scale(this, 88);
            int copyW = Theme.Scale(this, 108);
            int gap = Theme.Scale(this, 6);

            _btnClearLog = new CalmButton();
            _btnClearLog.Style = ButtonStyle.Ghost;
            _btnClearLog.Bounds = new Rectangle(width - clearW, 0, clearW, btnH);
            _btnClearLog.Click += OnClearLogClick;
            _tabLog.Controls.Add(_btnClearLog);

            _btnCopyLog = new CalmButton();
            _btnCopyLog.Style = ButtonStyle.Ghost;
            _btnCopyLog.Bounds = new Rectangle(_btnClearLog.Left - gap - copyW, 0, copyW, btnH);
            _btnCopyLog.Click += OnCopyLogClick;
            _tabLog.Controls.Add(_btnCopyLog);

            _lblLogInfo = new Label();
            _lblLogInfo.AutoSize = false;
            _lblLogInfo.UseMnemonic = false;
            _lblLogInfo.Font = Theme.FontCaption;
            _lblLogInfo.ForeColor = Theme.TextSecondary;
            _lblLogInfo.BackColor = Theme.BgCanvas;
            _lblLogInfo.TextAlign = ContentAlignment.MiddleLeft;
            _lblLogInfo.Bounds = new Rectangle(0, 0, Math.Max(100, _btnCopyLog.Left - gap), btnH);
            _tabLog.Controls.Add(_lblLogInfo);

            int rtbTop = btnH + Theme.Scale(this, 8);
            _rtbLog = new RichTextBox();
            _rtbLog.ReadOnly = true;
            _rtbLog.WordWrap = false;
            _rtbLog.DetectUrls = false;
            _rtbLog.BorderStyle = BorderStyle.FixedSingle;
            _rtbLog.ScrollBars = RichTextBoxScrollBars.Both;
            _rtbLog.BackColor = Theme.BgInput;
            _rtbLog.ForeColor = Theme.TextPrimary;
            _rtbLog.Font = Theme.FontMono;
            _rtbLog.Bounds = new Rectangle(0, rtbTop, width, Math.Max(100, height - rtbTop));
            Theme.ApplyDarkScrollbar(_rtbLog);
            _tabLog.Controls.Add(_rtbLog);
        }

        private static DataGridViewTextBoxColumn CreateColumn(
            string name,
            string headerText,
            int width,
            DataGridViewAutoSizeColumnMode mode)
        {
            DataGridViewTextBoxColumn col = new DataGridViewTextBoxColumn();
            col.Name = name;
            col.HeaderText = headerText;
            col.Width = width;
            col.AutoSizeMode = mode;
            col.SortMode = DataGridViewColumnSortMode.NotSortable;
            return col;
        }

        private void ApplyLocalization()
        {
            bool en = L.IsEnglish;
            this.Text = en ? "Troubleshoot & Logs" : "Sorun Giderme ve Kayıtlar";
            _lblTitle.Text = en ? "Troubleshoot & Logs" : "Sorun Giderme ve Kayıtlar";

            _tabs.SetItems(new string[]
            {
                L.T("v2.diag.tab_check", "Bağlantı Kontrolü"),
                L.T("v2.diag.tab_dns", "DNS Hız Testi"),
                L.T("v2.diag.tab_log", "Canlı Günlük")
            }, _activeTab);

            _btnRunCheck.Text = _isBusyCheck
                ? L.T("diag.btn.check_running", "Kontrol Ediliyor...")
                : L.T("v2.diag.run_check", "Kontrolü Başlat");
            _btnResetNet.Text = L.T("v2.home.reset_network", "Ağı Sıfırla");
            _btnExportReport.Text = en ? "Save Support Report (.txt)" : "Destek Raporu Kaydet (.txt)";
            if (string.IsNullOrEmpty(_lblCheckSummary.Text))
            {
                _lblCheckSummary.Text = L.T("diag.summary_idle", "Bağlantı sorunlarını kontrol edin.");
            }
            _gridCheck.EmptyStateText = en
                ? "Click Run Check above to verify driver, conflicts, HTTPS, and DoH."
                : "Sürücü, çakışma, HTTPS ve DoH erişimini test etmek için Kontrolü Başlat'a tıklayın.";
            _gridCheck.Columns[0].HeaderText = L.T("diag.col.check", "Kontrol");
            _gridCheck.Columns[1].HeaderText = L.T("diag.col.status", "Durum");
            _gridCheck.Columns[2].HeaderText = L.T("diag.col.details", "Detaylar");
            _gridCheck.Columns[3].HeaderText = L.T("diag.col.rec", "Öneri");

            _btnRunDns.Text = _isBusyDns
                ? L.T("bench.running_btn", "Test Ediliyor...")
                : L.T("v2.diag.run_dns", "Hız Testini Başlat");
            _btnPickFastestDns.Text = en ? "Auto-Select Fastest DNS" : "En Hızlısını Otomatik Seç";
            if (string.IsNullOrEmpty(_lblDnsSummary.Text))
            {
                _lblDnsSummary.Text = L.T("bench.summary_idle", "DNS sunucularının yanıt süresini ve ping değerini ölçün.");
            }
            _gridDns.EmptyStateText = L.T("bench.empty_state", "Henüz hız testi çalıştırılmadı.");
            _gridDns.Columns[0].HeaderText = L.T("bench.col.provider", "Sağlayıcı");
            _gridDns.Columns[1].HeaderText = L.T("bench.col.server", "Sunucu Adresi");
            _gridDns.Columns[2].HeaderText = en ? "Latency" : "Gecikme";
            _gridDns.Columns[3].HeaderText = L.T("bench.col.status", "Durum");

            _lblLogInfo.Text = en
                ? "Live engine events (updated only while this tab is open)"
                : "Canlı motor kayıtları (yalnızca bu sekme açıkken güncellenir)";
            _btnCopyLog.Text = en ? "Copy" : "Kopyala";
            _btnClearLog.Text = L.T("v2.diag.clear_log", "Temizle");
        }

        private void SwitchTab(int index)
        {
            if (index < 0 || index > 2)
            {
                index = 0;
            }
            _activeTab = index;

            _tabCheck.Visible = (index == 0);
            _tabDns.Visible = (index == 1);
            _tabLog.Visible = (index == 2);

            UpdateLogTimerState();
            if (index == 2)
            {
                DrainLogsIntoView();
            }
        }

        private void UpdateLogTimerState()
        {
            if (_logTimer == null)
            {
                return;
            }
            bool shouldRun = this.Visible && !this.IsDisposed && _activeTab == 2;
            if (shouldRun && !_logTimer.Enabled)
            {
                _logTimer.Start();
            }
            else if (!shouldRun && _logTimer.Enabled)
            {
                _logTimer.Stop();
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_dpiAdapter != null)
            {
                _dpiAdapter.SyncToCurrentMonitor();
            }
            UpdateLogTimerState();
            if (_activeTab == 2)
            {
                DrainLogsIntoView();
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            UpdateLogTimerState();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                this.Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private async void OnRunCheckClick(object sender, EventArgs e)
        {
            if (_isBusyCheck)
            {
                return;
            }

            _isBusyCheck = true;
            _btnRunCheck.Enabled = false;
            _btnRunCheck.Text = L.T("diag.btn.check_running", "Kontrol Ediliyor...");
            _lblCheckSummary.Text = L.T("diag.summary_checking", "WinDivert sürücüsü, çakışan servisler, TLS ve DoH erişimi kontrol ediliyor...");

            try
            {
                List<DiagnosticCheckRow> rows = await Task.Run(delegate
                {
                    return NetworkTools.RunDiagnostics(delegate(string line)
                    {
                        if (_controller != null)
                        {
                            _controller.NotifyEngineLog(line);
                        }
                    });
                });

                if (this.IsDisposed)
                {
                    return;
                }

                _lastDiagRows = rows ?? new List<DiagnosticCheckRow>();
                PopulateCheckGrid(_lastDiagRows);
            }
            catch (Exception ex)
            {
                if (!this.IsDisposed)
                {
                    _lblCheckSummary.Text = L.F("diag.summary_err_fmt", ErrorLogger.SanitizeText(ex.Message));
                }
            }
            finally
            {
                _isBusyCheck = false;
                if (!this.IsDisposed)
                {
                    _btnRunCheck.Enabled = true;
                    _btnRunCheck.Text = L.T("v2.diag.run_check", "Kontrolü Başlat");
                }
            }
        }

        private void PopulateCheckGrid(List<DiagnosticCheckRow> rows)
        {
            _gridCheck.Rows.Clear();
            if (rows == null || rows.Count == 0)
            {
                _lblCheckSummary.Text = L.T("diag.summary_empty", "Tanı sonucu alınamadı.");
                return;
            }

            int passed = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                DiagnosticCheckRow r = rows[i];
                if (r == null)
                {
                    continue;
                }
                if (r.Passed)
                {
                    passed++;
                }

                string statusLabel = r.Passed
                    ? L.T("diag.cell.passed", "GEÇTİ")
                    : L.T("diag.cell.warn", "UYARI");

                int idx = _gridCheck.Rows.Add(
                    r.CheckName ?? string.Empty,
                    statusLabel,
                    r.Details ?? string.Empty,
                    r.Recommendation ?? string.Empty);

                DataGridViewCell statusCell = _gridCheck.Rows[idx].Cells[1];
                statusCell.Style.ForeColor = r.Passed ? Theme.AccentPrimary : Theme.Warning;
                statusCell.Style.SelectionForeColor = r.Passed ? Theme.AccentPrimary : Theme.Warning;
            }

            _lblCheckSummary.Text = L.F("diag.summary_done_fmt", passed, rows.Count);
        }

        private async void OnResetNetworkClick(object sender, EventArgs e)
        {
            if (_isBusyReset || _controller == null)
            {
                return;
            }

            bool confirmed = DarkDialog.ShowConfirm(
                this,
                L.T("v2.reset.title", "Ağı Sıfırla"),
                L.T("v2.reset.confirm", "Bağlantı kesilecek, Windows DNS önbelleği temizlenecek ve WinDivert sürücüsü sıfırlanacak. Devam edilsin mi?"),
                L.T("v2.home.reset_network", "Ağı Sıfırla"),
                L.T("v2.action.cancel", "İptal"),
                false);
            if (!confirmed)
            {
                return;
            }

            _isBusyReset = true;
            _btnResetNet.Enabled = false;
            _lblCheckSummary.Text = L.IsEnglish ? "Resetting network state..." : "Ağ durumu sıfırlanıyor...";

            try
            {
                NetworkResetResult res = await _controller.ResetNetworkAsync(false, delegate(string step)
                {
                    if (!this.IsDisposed && this.IsHandleCreated)
                    {
                        try
                        {
                            this.BeginInvoke((MethodInvoker)delegate
                            {
                                if (!this.IsDisposed && !string.IsNullOrEmpty(step))
                                {
                                    _lblCheckSummary.Text = step;
                                }
                            });
                        }
                        catch
                        {
                        }
                    }
                });

                if (this.IsDisposed)
                {
                    return;
                }

                string verdict = (res != null && !string.IsNullOrEmpty(res.Summary))
                    ? res.Summary
                    : L.T("v2.reset.done", "Ağ sıfırlama tamamlandı.");
                _lblCheckSummary.Text = verdict;

                if (_onNetworkReset != null)
                {
                    _onNetworkReset();
                }

                DarkDialog.ShowInfo(this, L.T("v2.reset.title", "Ağı Sıfırla"), verdict, L.T("v2.action.ok", "Tamam"));
            }
            catch (Exception ex)
            {
                if (!this.IsDisposed)
                {
                    DarkDialog.ShowError(this, L.T("v2.reset.title", "Ağı Sıfırla"), ErrorLogger.SanitizeText(ex.Message), L.T("v2.action.ok", "Tamam"));
                }
            }
            finally
            {
                _isBusyReset = false;
                if (!this.IsDisposed)
                {
                    _btnResetNet.Enabled = true;
                }
            }
        }

        private void OnExportReportClick(object sender, EventArgs e)
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = L.T("dlg.report.title", "Destek Raporunu Kaydet");
                sfd.Filter = L.T("dlg.report.filter", "Metin Raporu (*.txt)|*.txt|Tüm Dosyalar (*.*)|*.*");
                sfd.FileName = "sanddpi-support-report-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt";

                if (sfd.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    string report = BuildSanitizedSupportReport();
                    File.WriteAllText(sfd.FileName, report, new UTF8Encoding(false));
                    DarkDialog.ShowInfo(
                        this,
                        L.T("dlg.report.title", "Destek Raporunu Kaydet"),
                        L.T("dlg.report.saved", "Destek raporu kaydedildi."),
                        L.T("v2.action.ok", "Tamam"));
                }
                catch (Exception ex)
                {
                    DarkDialog.ShowError(
                        this,
                        L.T("dlg.error_title", "Hata"),
                        L.F("dlg.report.err_fmt", ErrorLogger.SanitizeText(ex.Message)),
                        L.T("v2.action.ok", "Tamam"));
                }
            }
        }

        private string BuildSanitizedSupportReport()
        {
            DrainLogsIntoBufferOnly();

            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine("=== SandDPI Support Report (Privacy-Sanitized) ===");
            sb.AppendLine("Timestamp (UTC): " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("App Version: v" + NetworkTools.CurrentVersion);
            sb.AppendLine("OS: " + Environment.OSVersion);
            sb.AppendLine("64-bit OS / Process: " + Environment.Is64BitOperatingSystem + " / " + Environment.Is64BitProcess);
            sb.AppendLine();

            sb.AppendLine("--- Active Configuration ---");
            sb.AppendLine("Running: " + (_controller != null && _controller.IsRunning));
            sb.AppendLine("Scope: " + (_settings.ScopeId ?? "all"));
            sb.AppendLine("Mode: " + (_settings.ModeId ?? "balanced"));
            sb.AppendLine("DNS Profile: " + (_settings.DnsId ?? "auto"));
            sb.AppendLine("Block QUIC: " + _settings.BlockQuic);
            sb.AppendLine("Whitelist Enabled: " + _settings.UseWhitelist);
            sb.AppendLine("Auto-Heal Enabled: " + _settings.AutoHealEnabled);
            sb.AppendLine("Language: " + (_settings.Language ?? "tr"));
            sb.AppendLine();

            if (_controller != null)
            {
                DpiStatsSnapshot stats = _controller.GetStats();
                if (stats != null)
                {
                    sb.AppendLine("--- Engine Counters ---");
                    sb.AppendLine("TLS Fragmented: " + stats.TlsHandshakesFragmented);
                    sb.AppendLine("HTTP Fragmented: " + stats.HttpRequestsFragmented);
                    sb.AppendLine("Fake Packets: " + stats.FakePacketsSent);
                    sb.AppendLine("DNS Redirected: " + stats.DnsQueriesRedirected);
                    sb.AppendLine("QUIC Blocked: " + stats.QuicInitialsBlocked);
                    sb.AppendLine("Whitelisted Bypass: " + stats.WhitelistedBypassCount);
                    sb.AppendLine("DoH Failovers: " + stats.DohFailoverSwitches);
                    sb.AppendLine("TCP Retransmissions: " + stats.TcpRetransmissions);
                    sb.AppendLine();
                }
            }

            if (_lastDiagRows != null && _lastDiagRows.Count > 0)
            {
                sb.AppendLine("--- Diagnostics Check ---");
                for (int i = 0; i < _lastDiagRows.Count; i++)
                {
                    DiagnosticCheckRow row = _lastDiagRows[i];
                    if (row == null)
                    {
                        continue;
                    }
                    sb.AppendLine(string.Format(
                        "[{0}] {1}: {2} | Rec: {3}",
                        row.Passed ? "PASS" : "WARN",
                        row.CheckName ?? string.Empty,
                        row.Details ?? string.Empty,
                        row.Recommendation ?? string.Empty));
                }
                sb.AppendLine();
            }

            sb.AppendLine("--- Recent Session Logs ---");
            if (_logBuffer.Count == 0)
            {
                sb.AppendLine("(none)");
            }
            else
            {
                int start = Math.Max(0, _logBuffer.Count - 120);
                for (int i = start; i < _logBuffer.Count; i++)
                {
                    sb.AppendLine(_logBuffer[i]);
                }
            }
            sb.AppendLine();

            sb.AppendLine("--- Recent Error Log Entries ---");
            List<string> recentErrs = ErrorLogger.ReadRecentEntries(80);
            if (recentErrs == null || recentErrs.Count == 0)
            {
                sb.AppendLine("(none)");
            }
            else
            {
                for (int i = 0; i < recentErrs.Count; i++)
                {
                    sb.AppendLine(recentErrs[i]);
                }
            }

            return ErrorLogger.SanitizeForSupportReport(sb.ToString());
        }

        private async void OnRunDnsClick(object sender, EventArgs e)
        {
            if (_isBusyDns)
            {
                return;
            }

            _isBusyDns = true;
            _btnRunDns.Enabled = false;
            _btnPickFastestDns.Enabled = false;
            _btnRunDns.Text = L.T("bench.running_btn", "Test Ediliyor...");
            _lblDnsSummary.Text = L.T("bench.summary_running", "DNS sunucuları test ediliyor...");

            try
            {
                List<DnsBenchmarkRow> rows = await Task.Run(delegate
                {
                    return NetworkTools.RunFullBenchmark(delegate(string line)
                    {
                        if (_controller != null)
                        {
                            _controller.NotifyEngineLog(line);
                        }
                    });
                });

                if (this.IsDisposed)
                {
                    return;
                }

                PopulateDnsGrid(rows);
            }
            catch (Exception ex)
            {
                if (!this.IsDisposed)
                {
                    _lblDnsSummary.Text = L.F("bench.summary_err_fmt", ErrorLogger.SanitizeText(ex.Message));
                }
            }
            finally
            {
                _isBusyDns = false;
                if (!this.IsDisposed)
                {
                    _btnRunDns.Enabled = true;
                    _btnPickFastestDns.Enabled = true;
                    _btnRunDns.Text = L.T("v2.diag.run_dns", "Hız Testini Başlat");
                }
            }
        }

        private void PopulateDnsGrid(List<DnsBenchmarkRow> rows)
        {
            _gridDns.Rows.Clear();
            if (rows == null || rows.Count == 0)
            {
                _lblDnsSummary.Text = L.T("bench.summary_empty", "Test sonucu alınamadı.");
                return;
            }

            DnsBenchmarkRow best = null;
            int bestScore = int.MaxValue;

            for (int i = 0; i < rows.Count; i++)
            {
                DnsBenchmarkRow r = rows[i];
                if (r == null)
                {
                    continue;
                }

                string latency;
                if (r.PingMs.HasValue && r.DnsMs.HasValue)
                {
                    latency = string.Format("{0} ms (DNS {1})", r.PingMs.Value, r.DnsMs.Value);
                }
                else if (r.DnsMs.HasValue)
                {
                    latency = string.Format("DNS {0} ms", r.DnsMs.Value);
                }
                else if (r.PingMs.HasValue)
                {
                    latency = string.Format("{0} ms", r.PingMs.Value);
                }
                else
                {
                    latency = "-";
                }

                string provider = r.ProviderName ?? string.Empty;
                if (!string.IsNullOrEmpty(r.Domain))
                {
                    provider = provider + " (" + r.Domain + ")";
                }

                int idx = _gridDns.Rows.Add(
                    provider,
                    r.DnsIp ?? string.Empty,
                    latency,
                    r.StatusText ?? (r.Success ? L.T("common.ok", "Başarılı") : L.T("common.failed", "Başarısız")));

                DataGridViewCell statusCell = _gridDns.Rows[idx].Cells[3];
                statusCell.Style.ForeColor = r.Success ? Theme.AccentPrimary : Theme.Warning;
                statusCell.Style.SelectionForeColor = r.Success ? Theme.AccentPrimary : Theme.Warning;

                if (r.Success)
                {
                    int score = r.PingMs.HasValue ? r.PingMs.Value : (r.DnsMs.HasValue ? (r.DnsMs.Value + 40) : 9999);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = r;
                    }
                }
            }

            if (best != null)
            {
                string pingStr = best.PingMs.HasValue ? (best.PingMs.Value + " ms ping") : L.T("bench.summary_reachable", "erişim var");
                string dnsStr = best.DnsMs.HasValue ? (best.DnsMs.Value + " ms DNS") : "-";
                _lblDnsSummary.Text = L.F("bench.summary_best_fmt", best.ProviderName, best.DnsIp, pingStr, dnsStr, string.Empty);
            }
            else
            {
                _lblDnsSummary.Text = L.T("bench.summary_done", "Test tamamlandı.");
            }
        }

        private async void OnPickFastestDnsClick(object sender, EventArgs e)
        {
            if (_isBusyDns)
            {
                return;
            }

            _isBusyDns = true;
            _btnRunDns.Enabled = false;
            _btnPickFastestDns.Enabled = false;
            _lblDnsSummary.Text = L.T("bench.summary_autotune_running", "En düşük ping sunan DNS seçiliyor...");

            try
            {
                AutoTuneResult res = await Task.Run(delegate
                {
                    return NetworkTools.RunAutoTune(delegate(string line)
                    {
                        if (_controller != null)
                        {
                            _controller.NotifyEngineLog(line);
                        }
                    });
                });

                if (this.IsDisposed)
                {
                    return;
                }

                if (res == null || !res.Success || string.IsNullOrEmpty(res.BestDnsEndpoint))
                {
                    _lblDnsSummary.Text = (res != null && !string.IsNullOrEmpty(res.Summary))
                        ? res.Summary
                        : L.T("bench.autotune_none", "Uygun DNS sunucusu bulunamadı.");
                    return;
                }

                string customEp;
                string dnsId = SettingsStore.MapStrategyToDnsId(res.BestDnsEndpoint, false, null, out customEp);
                _settings.DnsId = dnsId;
                if (string.Equals(dnsId, SettingsStore.DnsCustom, StringComparison.OrdinalIgnoreCase))
                {
                    _settings.CustomDnsEndpoint = customEp;
                }
                SettingsStore.Save(_settings);

                _lblDnsSummary.Text = L.F("bench.autotune_done_fmt", res.BestDnsName ?? dnsId, res.BestDnsEndpoint);
                if (_onDnsChanged != null)
                {
                    _onDnsChanged();
                }
            }
            catch (Exception ex)
            {
                if (!this.IsDisposed)
                {
                    _lblDnsSummary.Text = L.F("bench.autotune_err_fmt", ErrorLogger.SanitizeText(ex.Message));
                }
            }
            finally
            {
                _isBusyDns = false;
                if (!this.IsDisposed)
                {
                    _btnRunDns.Enabled = true;
                    _btnPickFastestDns.Enabled = true;
                }
            }
        }

        private void OnLogTimerTick(object sender, EventArgs e)
        {
            if (!this.Visible || this.IsDisposed || _activeTab != 2)
            {
                UpdateLogTimerState();
                return;
            }
            DrainLogsIntoView();
        }

        private int DrainLogsIntoBufferOnly()
        {
            if (_controller == null)
            {
                return 0;
            }
            List<string> batch = _controller.DrainLogs(200);
            if (batch == null || batch.Count == 0)
            {
                return 0;
            }

            for (int i = 0; i < batch.Count; i++)
            {
                if (!string.IsNullOrEmpty(batch[i]))
                {
                    _logBuffer.Add(batch[i]);
                }
            }

            if (_logBuffer.Count > MaxVisibleLogLines)
            {
                _logBuffer.RemoveRange(0, _logBuffer.Count - MaxVisibleLogLines);
            }
            return batch.Count;
        }

        private void DrainLogsIntoView()
        {
            int added = DrainLogsIntoBufferOnly();

            if (_logBuffer.Count == 0)
            {
                if (!_showingEmptyLogPlaceholder)
                {
                    _rtbLog.ForeColor = Theme.TextMuted;
                    _rtbLog.Text = L.T("v2.diag.log_empty", "Henüz günlük kaydı yok.");
                    _showingEmptyLogPlaceholder = true;
                }
                return;
            }

            if (added > 0 || _showingEmptyLogPlaceholder || _rtbLog.TextLength == 0)
            {
                _showingEmptyLogPlaceholder = false;
                _rtbLog.ForeColor = Theme.TextPrimary;
                _rtbLog.Text = string.Join(Environment.NewLine, _logBuffer.ToArray());
                _rtbLog.SelectionStart = _rtbLog.TextLength;
                _rtbLog.ScrollToCaret();
            }
        }

        private void OnCopyLogClick(object sender, EventArgs e)
        {
            if (_logBuffer.Count == 0)
            {
                return;
            }
            try
            {
                Clipboard.SetText(string.Join(Environment.NewLine, _logBuffer.ToArray()));
            }
            catch
            {
            }
        }

        private void OnClearLogClick(object sender, EventArgs e)
        {
            _logBuffer.Clear();
            _showingEmptyLogPlaceholder = false;
            DrainLogsIntoView();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_logTimer != null)
            {
                _logTimer.Stop();
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_logTimer != null)
                {
                    _logTimer.Stop();
                    _logTimer.Dispose();
                    _logTimer = null;
                }
                if (_dpiAdapter != null)
                {
                    _dpiAdapter.Dispose();
                    _dpiAdapter = null;
                }
                if (_windowIcon != null)
                {
                    _windowIcon.Dispose();
                    _windowIcon = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}
