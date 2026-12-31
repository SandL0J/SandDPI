using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SandDPI
{
    public sealed class SettingsForm : Form
    {
        private const int EmSetCueBanner = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private readonly EngineController _controller;
        private readonly AppSettings _settings;
        private readonly Action<bool> _onSettingsChanged;
        private readonly Action _onLanguageChanged;
        private readonly Action<int> _onOpenDiagnostics;

        private Label _lblTitle;
        private SegmentedControl _tabs;
        private Panel _headerDivider;
        private int _activeTab;
        private bool _suppressEvents;
        private Icon _windowIcon;
        private DpiScaleAdapter _dpiAdapter;
        private float _baselineScale = 1.0f;

        // Tab 0: General
        private Panel _tabGeneral;
        private CalmCardPanel _cardStartup;
        private CalmCheckBox _chkAutoStart;
        private CalmCheckBox _chkMinimizeToTray;
        private Label _lblLang;
        private CalmComboBox _cboLang;
        private CalmCardPanel _cardVersion;
        private Label _lblVersion;
        private CalmButton _btnCheckUpdate;
        private Label _lblUpdateStatus;
        private CalmProgressBar _pbUpdate;
        private CalmCardPanel _cardBackup;
        private Label _lblBackupSection;
        private CalmButton _btnExport;
        private CalmButton _btnImport;
        private CalmButton _btnCleanUninstall;
        private bool _isCheckingUpdate;
        private bool _isAutoStartBusy;

        // Tab 1: Connection
        private Panel _tabConnection;
        private CalmCardPanel _cardIsp;
        private Label _lblIsp;
        private CalmComboBox _cboIsp;
        private CalmButton _btnApplyIsp;
        private Label _lblIspDesc;
        private CalmCardPanel _cardDns;
        private Label _lblDns;
        private CalmComboBox _cboDns;
        private CalmButton _btnDnsSpeedTest;
        private Label _lblCustomDns;
        private TextBox _txtCustomDns;
        private CalmButton _btnApplyCustomDns;
        private CalmCardPanel _cardProtection;
        private CalmCheckBox _chkWhitelist;
        private CalmCheckBox _chkBlockQuic;
        private CalmCheckBox _chkAutoHeal;
        private IspPreset[] _ispPresets;

        // Tab 2: Sites
        private Panel _tabSites;
        private SegmentedControl _sitesMode;
        private CalmComboBox _cboCountryPack;
        private TextBox _txtQuickAdd;
        private CalmButton _btnQuickAdd;
        private TextBox _txtSearch;
        private Label _lblSearchCount;
        private TextBox _txtDomainEditor;
        private Label _lblDomainSummary;
        private CalmButton _btnSaveList;
        private List<CountryPack> _countryPacks = new List<CountryPack>();
        private string _currentListPath = string.Empty;
        private int _lastSearchIndex = -1;

        // Tab 3: Advanced
        private Panel _tabAdvanced;
        private Label _lblAdvNote;
        private CalmCardPanel _cardProfile;
        private Label _lblMode;
        private CalmComboBox _cboMode;
        private CalmButton _btnCustomOptions;
        private CalmCardPanel _cardExtras;
        private CalmCheckBox _chkHotkeys;
        private CalmCheckBox _chkMiniOverlay;
        private CalmCheckBox _chkEuRoblox;
        private CalmCardPanel _cardTools;
        private CalmButton _btnExclusionGuide;
        private CalmButton _btnOpenDiagnostics;

        private static readonly string[] DnsIds = new string[]
        {
            SettingsStore.DnsAuto,
            SettingsStore.DnsCloudflareUdp,
            SettingsStore.DnsCloudflareDoh,
            SettingsStore.DnsAdguardDoh,
            SettingsStore.DnsGoogleDoh,
            SettingsStore.DnsOpenDns5353,
            SettingsStore.DnsAdguard5353,
            SettingsStore.DnsCustom
        };

        private static readonly string[] ModeIds = new string[]
        {
            SettingsStore.ModeLight,
            SettingsStore.ModeBalanced,
            SettingsStore.ModeClassic,
            SettingsStore.ModeSuperonline,
            SettingsStore.ModeCustom
        };

        public SettingsForm(
            EngineController controller,
            AppSettings settings,
            int initialTabIndex,
            Action<bool> onSettingsChanged,
            Action onLanguageChanged,
            Action<int> onOpenDiagnostics)
        {
            _controller = controller;
            _settings = settings ?? new AppSettings();
            _onSettingsChanged = onSettingsChanged;
            _onLanguageChanged = onLanguageChanged;
            _onOpenDiagnostics = onOpenDiagnostics;
            _activeTab = (initialTabIndex >= 0 && initialTabIndex <= 3) ? initialTabIndex : 0;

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
            this.ClientSize = new Size(Theme.Scale(_baselineScale, 640), Theme.Scale(_baselineScale, 520));

            _windowIcon = AppIcon.CreateAppIcon();
            this.Icon = _windowIcon;
            Theme.ApplyDarkTitleBar(this);

            _ispPresets = IspPresets.GetAll();
            _countryPacks = CountryPacks.DiscoverAll(AppDomain.CurrentDomain.BaseDirectory);

            BuildLayout();
            _dpiAdapter = new DpiScaleAdapter(this, 640, 520, _baselineScale);
            ApplyLocalization();
            BindSettingsToControls();
            SwitchTab(_activeTab);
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
            if (index >= 0 && index <= 3)
            {
                _tabs.SelectedIndex = index;
                SwitchTab(index);
            }
        }

        public void RefreshFromSettings()
        {
            BindSettingsToControls();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplySitesCueBanners();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_dpiAdapter != null)
            {
                _dpiAdapter.SyncToCurrentMonitor();
            }
            ApplySitesCueBanners();
            LoadAutoStartAsync();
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

            BuildGeneralTab(pad, bodyTop, contentW, bodyH);
            BuildConnectionTab(pad, bodyTop, contentW, bodyH);
            BuildSitesTab(pad, bodyTop, contentW, bodyH);
            BuildAdvancedTab(pad, bodyTop, contentW, bodyH);
        }

        private void BuildGeneralTab(int left, int top, int width, int height)
        {
            _tabGeneral = new Panel();
            _tabGeneral.BackColor = Theme.BgCanvas;
            _tabGeneral.Bounds = new Rectangle(left, top, width, height);
            this.Controls.Add(_tabGeneral);

            int cardPadX = Theme.Scale(this, 16);
            int cardPadY = Theme.Scale(this, 14);
            int cardGap = Theme.Scale(this, 12);
            int innerW = width - (cardPadX * 2);

            // Card 1: Startup & Language
            _cardStartup = new CalmCardPanel();
            _cardStartup.Bounds = new Rectangle(0, 0, width, Theme.Scale(this, 128));
            _tabGeneral.Controls.Add(_cardStartup);

            _chkAutoStart = new CalmCheckBox();
            _chkAutoStart.BackColor = Theme.BgSurface;
            _chkAutoStart.Enabled = false;
            _chkAutoStart.Bounds = new Rectangle(cardPadX, cardPadY, innerW, Theme.Scale(this, 24));
            _chkAutoStart.CheckedChanged += OnAutoStartCheckedChanged;
            _cardStartup.Controls.Add(_chkAutoStart);

            _chkMinimizeToTray = new CalmCheckBox();
            _chkMinimizeToTray.BackColor = Theme.BgSurface;
            _chkMinimizeToTray.Bounds = new Rectangle(cardPadX, _chkAutoStart.Bottom + Theme.Scale(this, 10), innerW, Theme.Scale(this, 24));
            _chkMinimizeToTray.CheckedChanged += delegate
            {
                if (_suppressEvents) { return; }
                _settings.MinimizeToTrayOnClose = _chkMinimizeToTray.Checked;
                SaveAndNotify(false);
            };
            _cardStartup.Controls.Add(_chkMinimizeToTray);

            int langY = _chkMinimizeToTray.Bottom + Theme.Scale(this, 12);
            _lblLang = new Label();
            _lblLang.AutoSize = false;
            _lblLang.UseMnemonic = false;
            _lblLang.BackColor = Theme.BgSurface;
            _lblLang.ForeColor = Theme.TextSecondary;
            _lblLang.Font = Theme.FontBody;
            _lblLang.TextAlign = ContentAlignment.MiddleLeft;
            _lblLang.Bounds = new Rectangle(cardPadX, langY, Theme.Scale(this, 120), Theme.Scale(this, 30));
            _cardStartup.Controls.Add(_lblLang);

            _cboLang = new CalmComboBox();
            _cboLang.Bounds = new Rectangle(width - cardPadX - Theme.Scale(this, 180), langY, Theme.Scale(this, 180), Theme.Scale(this, 30));
            _cboLang.Items.Add("Türkçe");
            _cboLang.Items.Add("English");
            _cboLang.SelectedIndexChanged += OnLanguageComboChanged;
            _cardStartup.Controls.Add(_cboLang);

            // Card 2: Version & Updates
            _cardVersion = new CalmCardPanel();
            _cardVersion.Bounds = new Rectangle(0, _cardStartup.Bottom + cardGap, width, Theme.Scale(this, 96));
            _tabGeneral.Controls.Add(_cardVersion);

            int btnW = Theme.Scale(this, 176);
            int btnH = Theme.Scale(this, 32);

            _btnCheckUpdate = new CalmButton();
            _btnCheckUpdate.Style = ButtonStyle.Secondary;
            _btnCheckUpdate.Bounds = new Rectangle(width - cardPadX - btnW, cardPadY, btnW, btnH);
            _btnCheckUpdate.Click += OnCheckUpdateClick;
            _cardVersion.Controls.Add(_btnCheckUpdate);

            _lblVersion = new Label();
            _lblVersion.AutoSize = false;
            _lblVersion.UseMnemonic = false;
            _lblVersion.BackColor = Theme.BgSurface;
            _lblVersion.ForeColor = Theme.TextPrimary;
            _lblVersion.Font = Theme.FontSection;
            _lblVersion.TextAlign = ContentAlignment.MiddleLeft;
            _lblVersion.Bounds = new Rectangle(cardPadX, cardPadY, Math.Max(120, _btnCheckUpdate.Left - cardPadX - Theme.Scale(this, 10)), btnH);
            _cardVersion.Controls.Add(_lblVersion);

            _lblUpdateStatus = new Label();
            _lblUpdateStatus.AutoSize = false;
            _lblUpdateStatus.UseMnemonic = false;
            _lblUpdateStatus.BackColor = Theme.BgSurface;
            _lblUpdateStatus.ForeColor = Theme.TextSecondary;
            _lblUpdateStatus.Font = Theme.FontCaption;
            _lblUpdateStatus.Bounds = new Rectangle(cardPadX, _lblVersion.Bottom + Theme.Scale(this, 6), innerW, Theme.Scale(this, 18));
            _cardVersion.Controls.Add(_lblUpdateStatus);

            _pbUpdate = new CalmProgressBar();
            _pbUpdate.Visible = false;
            _pbUpdate.BarThickness = 6;
            _pbUpdate.Bounds = new Rectangle(cardPadX, _lblUpdateStatus.Bottom + Theme.Scale(this, 4), innerW, Theme.Scale(this, 10));
            _cardVersion.Controls.Add(_pbUpdate);

            // Card 3: Backup & Reset
            _cardBackup = new CalmCardPanel();
            _cardBackup.Bounds = new Rectangle(0, _cardVersion.Bottom + cardGap, width, Theme.Scale(this, 96));
            _tabGeneral.Controls.Add(_cardBackup);

            _lblBackupSection = new Label();
            _lblBackupSection.AutoSize = false;
            _lblBackupSection.UseMnemonic = false;
            _lblBackupSection.BackColor = Theme.BgSurface;
            _lblBackupSection.ForeColor = Theme.TextSecondary;
            _lblBackupSection.Font = Theme.FontCaption;
            _lblBackupSection.Bounds = new Rectangle(cardPadX, cardPadY, innerW, Theme.Scale(this, 18));
            _cardBackup.Controls.Add(_lblBackupSection);

            int rowY = _lblBackupSection.Bottom + Theme.Scale(this, 10);
            int smallBtnW = Theme.Scale(this, 152);
            int gap = Theme.Scale(this, 8);

            _btnExport = new CalmButton();
            _btnExport.Style = ButtonStyle.Secondary;
            _btnExport.Bounds = new Rectangle(cardPadX, rowY, smallBtnW, btnH);
            _btnExport.Click += OnExportClick;
            _cardBackup.Controls.Add(_btnExport);

            _btnImport = new CalmButton();
            _btnImport.Style = ButtonStyle.Secondary;
            _btnImport.Bounds = new Rectangle(_btnExport.Right + gap, rowY, smallBtnW, btnH);
            _btnImport.Click += OnImportClick;
            _cardBackup.Controls.Add(_btnImport);

            int uninstallW = Theme.Scale(this, 194);
            _btnCleanUninstall = new CalmButton();
            _btnCleanUninstall.Style = ButtonStyle.DangerSubtle;
            _btnCleanUninstall.Bounds = new Rectangle(width - cardPadX - uninstallW, rowY, uninstallW, btnH);
            _btnCleanUninstall.Click += OnCleanUninstallClick;
            _cardBackup.Controls.Add(_btnCleanUninstall);
        }

        private void BuildConnectionTab(int left, int top, int width, int height)
        {
            _tabConnection = new Panel();
            _tabConnection.BackColor = Theme.BgCanvas;
            _tabConnection.Bounds = new Rectangle(left, top, width, height);
            this.Controls.Add(_tabConnection);

            int cardPadX = Theme.Scale(this, 16);
            int cardPadY = Theme.Scale(this, 14);
            int cardGap = Theme.Scale(this, 12);
            int innerW = width - (cardPadX * 2);
            int ctrlH = Theme.Scale(this, 30);
            int gap = Theme.Scale(this, 8);

            // Card 1: ISP Preset
            _cardIsp = new CalmCardPanel();
            _cardIsp.Bounds = new Rectangle(0, 0, width, Theme.Scale(this, 104));
            _tabConnection.Controls.Add(_cardIsp);

            _lblIsp = new Label();
            _lblIsp.AutoSize = false;
            _lblIsp.UseMnemonic = false;
            _lblIsp.BackColor = Theme.BgSurface;
            _lblIsp.ForeColor = Theme.TextSecondary;
            _lblIsp.Font = Theme.FontCaption;
            _lblIsp.Bounds = new Rectangle(cardPadX, cardPadY, innerW, Theme.Scale(this, 18));
            _cardIsp.Controls.Add(_lblIsp);

            int applyW = Theme.Scale(this, 104);
            _cboIsp = new CalmComboBox();
            _cboIsp.Bounds = new Rectangle(cardPadX, _lblIsp.Bottom + Theme.Scale(this, 6), innerW - applyW - gap, ctrlH);
            for (int i = 0; i < _ispPresets.Length; i++)
            {
                _cboIsp.Items.Add(_ispPresets[i].Name);
            }
            _cboIsp.SelectedIndexChanged += delegate
            {
                UpdateIspDescription();
            };
            _cardIsp.Controls.Add(_cboIsp);

            _btnApplyIsp = new CalmButton();
            _btnApplyIsp.Style = ButtonStyle.Secondary;
            _btnApplyIsp.Bounds = new Rectangle(_cboIsp.Right + gap, _cboIsp.Top, applyW, ctrlH);
            _btnApplyIsp.Click += OnApplyIspClick;
            _cardIsp.Controls.Add(_btnApplyIsp);

            _lblIspDesc = new Label();
            _lblIspDesc.AutoSize = false;
            _lblIspDesc.UseMnemonic = false;
            _lblIspDesc.BackColor = Theme.BgSurface;
            _lblIspDesc.ForeColor = Theme.TextMuted;
            _lblIspDesc.Font = Theme.FontCaption;
            _lblIspDesc.Bounds = new Rectangle(cardPadX, _cboIsp.Bottom + Theme.Scale(this, 6), innerW, Theme.Scale(this, 18));
            _cardIsp.Controls.Add(_lblIspDesc);

            // Card 2: DNS Server
            _cardDns = new CalmCardPanel();
            _cardDns.Bounds = new Rectangle(0, _cardIsp.Bottom + cardGap, width, Theme.Scale(this, 134));
            _tabConnection.Controls.Add(_cardDns);

            _lblDns = new Label();
            _lblDns.AutoSize = false;
            _lblDns.UseMnemonic = false;
            _lblDns.BackColor = Theme.BgSurface;
            _lblDns.ForeColor = Theme.TextSecondary;
            _lblDns.Font = Theme.FontCaption;
            _lblDns.Bounds = new Rectangle(cardPadX, cardPadY, innerW, Theme.Scale(this, 18));
            _cardDns.Controls.Add(_lblDns);

            int speedW = Theme.Scale(this, 136);
            _cboDns = new CalmComboBox();
            _cboDns.Bounds = new Rectangle(cardPadX, _lblDns.Bottom + Theme.Scale(this, 6), innerW - speedW - gap, ctrlH);
            _cboDns.SelectedIndexChanged += OnDnsComboChanged;
            _cardDns.Controls.Add(_cboDns);

            _btnDnsSpeedTest = new CalmButton();
            _btnDnsSpeedTest.Style = ButtonStyle.Secondary;
            _btnDnsSpeedTest.Bounds = new Rectangle(_cboDns.Right + gap, _cboDns.Top, speedW, ctrlH);
            _btnDnsSpeedTest.Click += delegate
            {
                if (_onOpenDiagnostics != null)
                {
                    _onOpenDiagnostics(1);
                }
            };
            _cardDns.Controls.Add(_btnDnsSpeedTest);

            int customTop = _cboDns.Bottom + Theme.Scale(this, 10);
            _lblCustomDns = new Label();
            _lblCustomDns.AutoSize = false;
            _lblCustomDns.UseMnemonic = false;
            _lblCustomDns.BackColor = Theme.BgSurface;
            _lblCustomDns.ForeColor = Theme.TextSecondary;
            _lblCustomDns.Font = Theme.FontCaption;
            _lblCustomDns.Bounds = new Rectangle(cardPadX, customTop, innerW, Theme.Scale(this, 16));
            _cardDns.Controls.Add(_lblCustomDns);

            _txtCustomDns = new TextBox();
            _txtCustomDns.BackColor = Theme.BgInput;
            _txtCustomDns.ForeColor = Theme.TextPrimary;
            _txtCustomDns.BorderStyle = BorderStyle.FixedSingle;
            _txtCustomDns.Font = Theme.FontMono;
            _txtCustomDns.Bounds = new Rectangle(cardPadX, _lblCustomDns.Bottom + Theme.Scale(this, 4), innerW - applyW - gap, Theme.Scale(this, 26));
            _cardDns.Controls.Add(_txtCustomDns);

            _btnApplyCustomDns = new CalmButton();
            _btnApplyCustomDns.Style = ButtonStyle.Secondary;
            _btnApplyCustomDns.Bounds = new Rectangle(_txtCustomDns.Right + gap, _txtCustomDns.Top - 1, applyW, Theme.Scale(this, 28));
            _btnApplyCustomDns.Click += OnApplyCustomDnsClick;
            _cardDns.Controls.Add(_btnApplyCustomDns);

            // Card 3: Protection checkboxes
            _cardProtection = new CalmCardPanel();
            _cardProtection.Bounds = new Rectangle(0, _cardDns.Bottom + cardGap, width, Theme.Scale(this, 120));
            _tabConnection.Controls.Add(_cardProtection);

            _chkWhitelist = new CalmCheckBox();
            _chkWhitelist.BackColor = Theme.BgSurface;
            _chkWhitelist.Bounds = new Rectangle(cardPadX, cardPadY, innerW, Theme.Scale(this, 24));
            _chkWhitelist.CheckedChanged += delegate
            {
                if (_suppressEvents) { return; }
                _settings.UseWhitelist = _chkWhitelist.Checked;
                SaveAndNotify(true);
            };
            _cardProtection.Controls.Add(_chkWhitelist);

            _chkBlockQuic = new CalmCheckBox();
            _chkBlockQuic.BackColor = Theme.BgSurface;
            _chkBlockQuic.Bounds = new Rectangle(cardPadX, _chkWhitelist.Bottom + Theme.Scale(this, 10), innerW, Theme.Scale(this, 24));
            _chkBlockQuic.CheckedChanged += delegate
            {
                if (_suppressEvents) { return; }
                _settings.BlockQuic = _chkBlockQuic.Checked;
                SaveAndNotify(true);
            };
            _cardProtection.Controls.Add(_chkBlockQuic);

            _chkAutoHeal = new CalmCheckBox();
            _chkAutoHeal.BackColor = Theme.BgSurface;
            _chkAutoHeal.Bounds = new Rectangle(cardPadX, _chkBlockQuic.Bottom + Theme.Scale(this, 10), innerW, Theme.Scale(this, 24));
            _chkAutoHeal.CheckedChanged += delegate
            {
                if (_suppressEvents) { return; }
                _settings.AutoHealEnabled = _chkAutoHeal.Checked;
                SaveAndNotify(false);
            };
            _cardProtection.Controls.Add(_chkAutoHeal);
        }

        private void BuildSitesTab(int left, int top, int width, int height)
        {
            _tabSites = new Panel();
            _tabSites.BackColor = Theme.BgCanvas;
            _tabSites.Bounds = new Rectangle(left, top, width, height);
            this.Controls.Add(_tabSites);

            int gap = Theme.Scale(this, 8);
            int row1H = Theme.Scale(this, 32);
            int packW = Theme.Scale(this, 286);

            _sitesMode = new SegmentedControl();
            _sitesMode.UseAccentActive = false;
            _sitesMode.Bounds = new Rectangle(0, 0, width - packW - gap, row1H);
            _sitesMode.SelectedIndexChanged += delegate
            {
                if (_suppressEvents) { return; }
                LoadSitesEditorForCurrentMode();
            };
            _tabSites.Controls.Add(_sitesMode);

            _cboCountryPack = new CalmComboBox();
            _cboCountryPack.Bounds = new Rectangle(width - packW, 1, packW, Theme.Scale(this, 30));
            _cboCountryPack.SelectedIndexChanged += OnCountryPackChanged;
            _tabSites.Controls.Add(_cboCountryPack);

            int row2Y = row1H + Theme.Scale(this, 10);
            int row2H = Theme.Scale(this, 28);
            int addBtnW = Theme.Scale(this, 72);
            int addBoxW = Theme.Scale(this, 220);

            _txtQuickAdd = new TextBox();
            _txtQuickAdd.BackColor = Theme.BgInput;
            _txtQuickAdd.ForeColor = Theme.TextPrimary;
            _txtQuickAdd.BorderStyle = BorderStyle.FixedSingle;
            _txtQuickAdd.Font = Theme.FontBody;
            _txtQuickAdd.Bounds = new Rectangle(0, row2Y + 1, addBoxW, Theme.Scale(this, 26));
            _txtQuickAdd.HandleCreated += delegate { ApplySitesCueBanners(); };
            _txtQuickAdd.KeyDown += delegate(object s, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.Enter)
                {
                    ke.SuppressKeyPress = true;
                    QuickAddDomain();
                }
            };
            _tabSites.Controls.Add(_txtQuickAdd);

            _btnQuickAdd = new CalmButton();
            _btnQuickAdd.Style = ButtonStyle.Secondary;
            _btnQuickAdd.Bounds = new Rectangle(_txtQuickAdd.Right + Theme.Scale(this, 6), row2Y, addBtnW, row2H);
            _btnQuickAdd.Click += delegate { QuickAddDomain(); };
            _tabSites.Controls.Add(_btnQuickAdd);

            int searchLeft = _btnQuickAdd.Right + Theme.Scale(this, 12);
            int countW = Theme.Scale(this, 74);
            int searchW = Math.Max(100, width - searchLeft);

            _txtSearch = new TextBox();
            _txtSearch.BackColor = Theme.BgInput;
            _txtSearch.ForeColor = Theme.TextPrimary;
            _txtSearch.BorderStyle = BorderStyle.FixedSingle;
            _txtSearch.Font = Theme.FontBody;
            _txtSearch.Bounds = new Rectangle(searchLeft, row2Y + 1, searchW, Theme.Scale(this, 26));
            _txtSearch.HandleCreated += delegate { ApplySitesCueBanners(); };
            _txtSearch.TextChanged += delegate
            {
                _lastSearchIndex = -1;
                UpdateSearchMatchCount();
            };
            _txtSearch.KeyDown += delegate(object s, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.Enter)
                {
                    ke.SuppressKeyPress = true;
                    FindNextInEditor();
                }
            };
            _tabSites.Controls.Add(_txtSearch);

            _lblSearchCount = new Label();
            _lblSearchCount.AutoSize = false;
            _lblSearchCount.UseMnemonic = false;
            _lblSearchCount.BackColor = Theme.BgCanvas;
            _lblSearchCount.ForeColor = Theme.TextSecondary;
            _lblSearchCount.Font = Theme.FontCaption;
            _lblSearchCount.TextAlign = ContentAlignment.MiddleRight;
            _lblSearchCount.Visible = false;
            _lblSearchCount.Bounds = new Rectangle(width - countW, row2Y, countW, row2H);
            _tabSites.Controls.Add(_lblSearchCount);

            int footerH = Theme.Scale(this, 36);
            int editorTop = row2Y + row2H + Theme.Scale(this, 10);
            int editorH = Math.Max(120, height - editorTop - footerH - Theme.Scale(this, 10));

            _txtDomainEditor = new TextBox();
            _txtDomainEditor.Multiline = true;
            _txtDomainEditor.AcceptsReturn = true;
            _txtDomainEditor.WordWrap = false;
            _txtDomainEditor.ScrollBars = ScrollBars.Both;
            _txtDomainEditor.BackColor = Theme.BgInput;
            _txtDomainEditor.ForeColor = Theme.TextPrimary;
            _txtDomainEditor.BorderStyle = BorderStyle.FixedSingle;
            _txtDomainEditor.Font = Theme.FontMono;
            _txtDomainEditor.Bounds = new Rectangle(0, editorTop, width, editorH);
            _txtDomainEditor.TextChanged += delegate
            {
                if (!string.IsNullOrEmpty(_txtSearch.Text))
                {
                    UpdateSearchMatchCount();
                }
            };
            Theme.ApplyDarkScrollbar(_txtDomainEditor);
            _tabSites.Controls.Add(_txtDomainEditor);

            int footerY = height - footerH;
            int saveW = Theme.Scale(this, 112);

            _btnSaveList = new CalmButton();
            _btnSaveList.Style = ButtonStyle.Primary;
            _btnSaveList.Font = Theme.FontSection;
            _btnSaveList.Bounds = new Rectangle(width - saveW, footerY, saveW, Theme.Scale(this, 34));
            _btnSaveList.Click += OnSaveListClick;
            _tabSites.Controls.Add(_btnSaveList);

            _lblDomainSummary = new Label();
            _lblDomainSummary.AutoSize = false;
            _lblDomainSummary.UseMnemonic = false;
            _lblDomainSummary.BackColor = Theme.BgCanvas;
            _lblDomainSummary.ForeColor = Theme.TextSecondary;
            _lblDomainSummary.Font = Theme.FontCaption;
            _lblDomainSummary.TextAlign = ContentAlignment.MiddleLeft;
            _lblDomainSummary.Bounds = new Rectangle(0, footerY, width - saveW - gap, Theme.Scale(this, 34));
            _tabSites.Controls.Add(_lblDomainSummary);
        }

        private void BuildAdvancedTab(int left, int top, int width, int height)
        {
            _tabAdvanced = new Panel();
            _tabAdvanced.BackColor = Theme.BgCanvas;
            _tabAdvanced.Bounds = new Rectangle(left, top, width, height);
            this.Controls.Add(_tabAdvanced);

            int cardPadX = Theme.Scale(this, 16);
            int cardPadY = Theme.Scale(this, 14);
            int cardGap = Theme.Scale(this, 12);
            int innerW = width - (cardPadX * 2);
            int gap = Theme.Scale(this, 8);

            _lblAdvNote = new Label();
            _lblAdvNote.AutoSize = false;
            _lblAdvNote.UseMnemonic = false;
            _lblAdvNote.BackColor = Theme.BgCanvas;
            _lblAdvNote.ForeColor = Theme.TextMuted;
            _lblAdvNote.Font = Theme.FontCaption;
            _lblAdvNote.Bounds = new Rectangle(0, 0, width, Theme.Scale(this, 18));
            _tabAdvanced.Controls.Add(_lblAdvNote);

            // Card 1: Manual Profile
            _cardProfile = new CalmCardPanel();
            _cardProfile.Bounds = new Rectangle(0, _lblAdvNote.Bottom + Theme.Scale(this, 8), width, Theme.Scale(this, 84));
            _tabAdvanced.Controls.Add(_cardProfile);

            _lblMode = new Label();
            _lblMode.AutoSize = false;
            _lblMode.UseMnemonic = false;
            _lblMode.BackColor = Theme.BgSurface;
            _lblMode.ForeColor = Theme.TextSecondary;
            _lblMode.Font = Theme.FontCaption;
            _lblMode.Bounds = new Rectangle(cardPadX, cardPadY, innerW, Theme.Scale(this, 18));
            _cardProfile.Controls.Add(_lblMode);

            int customBtnW = Theme.Scale(this, 206);
            int ctrlH = Theme.Scale(this, 30);

            _cboMode = new CalmComboBox();
            _cboMode.Bounds = new Rectangle(cardPadX, _lblMode.Bottom + Theme.Scale(this, 6), innerW - customBtnW - gap, ctrlH);
            _cboMode.SelectedIndexChanged += OnModeComboChanged;
            _cardProfile.Controls.Add(_cboMode);

            _btnCustomOptions = new CalmButton();
            _btnCustomOptions.Style = ButtonStyle.Secondary;
            _btnCustomOptions.Bounds = new Rectangle(_cboMode.Right + gap, _cboMode.Top, customBtnW, ctrlH);
            _btnCustomOptions.Click += OnCustomOptionsClick;
            _cardProfile.Controls.Add(_btnCustomOptions);

            // Card 2: Opt-in Extras
            _cardExtras = new CalmCardPanel();
            _cardExtras.Bounds = new Rectangle(0, _cardProfile.Bottom + cardGap, width, Theme.Scale(this, 120));
            _tabAdvanced.Controls.Add(_cardExtras);

            _chkHotkeys = new CalmCheckBox();
            _chkHotkeys.BackColor = Theme.BgSurface;
            _chkHotkeys.Bounds = new Rectangle(cardPadX, cardPadY, innerW, Theme.Scale(this, 24));
            _chkHotkeys.CheckedChanged += delegate
            {
                if (_suppressEvents) { return; }
                _settings.HotkeysEnabled = _chkHotkeys.Checked;
                SaveAndNotify(false);
            };
            _cardExtras.Controls.Add(_chkHotkeys);

            _chkMiniOverlay = new CalmCheckBox();
            _chkMiniOverlay.BackColor = Theme.BgSurface;
            _chkMiniOverlay.Bounds = new Rectangle(cardPadX, _chkHotkeys.Bottom + Theme.Scale(this, 10), innerW, Theme.Scale(this, 24));
            _chkMiniOverlay.CheckedChanged += delegate
            {
                if (_suppressEvents) { return; }
                _settings.MiniOverlayEnabled = _chkMiniOverlay.Checked;
                SaveAndNotify(false);
            };
            _cardExtras.Controls.Add(_chkMiniOverlay);

            _chkEuRoblox = new CalmCheckBox();
            _chkEuRoblox.BackColor = Theme.BgSurface;
            _chkEuRoblox.Bounds = new Rectangle(cardPadX, _chkMiniOverlay.Bottom + Theme.Scale(this, 10), innerW, Theme.Scale(this, 24));
            _chkEuRoblox.CheckedChanged += delegate
            {
                if (_suppressEvents) { return; }
                _settings.BlockNonEuRobloxServers = _chkEuRoblox.Checked;
                if (_controller != null)
                {
                    _controller.SetBlockNonEuRobloxServers(_chkEuRoblox.Checked);
                }
                SaveAndNotify(false);
            };
            _cardExtras.Controls.Add(_chkEuRoblox);

            // Card 3: System Tools
            _cardTools = new CalmCardPanel();
            _cardTools.Bounds = new Rectangle(0, _cardExtras.Bottom + cardGap, width, Theme.Scale(this, 64));
            _tabAdvanced.Controls.Add(_cardTools);

            int toolY = Theme.Scale(this, 15);
            int toolH = Theme.Scale(this, 34);

            _btnExclusionGuide = new CalmButton();
            _btnExclusionGuide.Style = ButtonStyle.Secondary;
            _btnExclusionGuide.Bounds = new Rectangle(cardPadX, toolY, Theme.Scale(this, 210), toolH);
            _btnExclusionGuide.Click += delegate
            {
                ExclusionGuideDialog.ShowGuide(this);
            };
            _cardTools.Controls.Add(_btnExclusionGuide);

            int diagBtnW = Theme.Scale(this, 232);
            _btnOpenDiagnostics = new CalmButton();
            _btnOpenDiagnostics.Style = ButtonStyle.Ghost;
            _btnOpenDiagnostics.Bounds = new Rectangle(width - cardPadX - diagBtnW, toolY, diagBtnW, toolH);
            _btnOpenDiagnostics.Click += delegate
            {
                if (_onOpenDiagnostics != null)
                {
                    _onOpenDiagnostics(0);
                }
            };
            _cardTools.Controls.Add(_btnOpenDiagnostics);
        }

        private void ApplyLocalization()
        {
            _suppressEvents = true;
            try
            {
                bool en = L.IsEnglish;
                this.Text = L.T("v2.settings.title", "Ayarlar");
                _lblTitle.Text = L.T("v2.settings.title", "Ayarlar");

                _tabs.SetItems(new string[]
                {
                    L.T("v2.settings.tab_general", "Genel"),
                    L.T("v2.settings.tab_connection", "Bağlantı"),
                    L.T("v2.settings.tab_sites", "Siteler"),
                    L.T("v2.settings.tab_advanced", "Gelişmiş")
                }, _activeTab);

                // Tab 0
                _chkAutoStart.Text = en
                    ? "Start in background when Windows starts"
                    : "Bilgisayar açıldığında arka planda başlat";
                _chkMinimizeToTray.Text = en
                    ? "Keep running in system tray when window is closed"
                    : "Pencereyi kapatınca sistem tepsisinde çalışmaya devam et";
                _lblLang.Text = L.T("v2.settings.language", "Dil");
                _lblVersion.Text = (en ? "Version v" : "Sürüm v") + NetworkTools.CurrentVersion;
                _btnCheckUpdate.Text = _isCheckingUpdate
                    ? L.T("update.checking_btn", "Kontrol Ediliyor...")
                    : (en ? "Check for Updates" : "Güncelleme Kontrol Et");
                if (string.IsNullOrEmpty(_lblUpdateStatus.Text))
                {
                    _lblUpdateStatus.Text = en ? "GitHub Releases (SandL0J/SandDPI)" : "GitHub Sürümleri (SandL0J/SandDPI)";
                }
                _lblBackupSection.Text = en ? "Backup & Reset" : "Yedekleme ve Sıfırlama";
                _btnExport.Text = L.T("v2.settings.export_settings", "Ayarları Dışa Aktar");
                _btnImport.Text = L.T("v2.settings.import_settings", "Ayarları İçe Aktar");
                _btnCleanUninstall.Text = en ? "Clean Uninstall / Reset" : "Temiz Kaldırma / Sıfırla";

                // Tab 1
                _lblIsp.Text = L.T("v2.settings.isp_label", "İnternet sağlayıcı hazır ayarı");
                _btnApplyIsp.Text = L.T("v2.action.apply", "Uygula");
                _lblDns.Text = L.T("v2.settings.dns_label", "DNS sunucusu");
                _btnDnsSpeedTest.Text = L.T("v2.diag.tab_dns", "DNS Hız Testi");
                _lblCustomDns.Text = L.T("v2.settings.custom_dns_label", "Özel DNS (IPv4 veya IPv4:Port)");
                _btnApplyCustomDns.Text = L.T("v2.action.apply", "Uygula");
                _chkWhitelist.Text = en
                    ? "Do not touch banking, government, or game anti-cheat sites"
                    : "Banka, e-Devlet ve oyun korumalarına dokunma";
                _chkBlockQuic.Text = en
                    ? "Prevent browser QUIC stalls"
                    : "Tarayıcı QUIC takılmalarını önle";
                _chkAutoHeal.Text = en
                    ? "Automatically heal connection on network changes"
                    : "Ağ değişince bağlantıyı otomatik onar";

                int savedDnsIdx = _cboDns.SelectedIndex;
                _cboDns.Items.Clear();
                _cboDns.Items.Add(en ? "Automatic (Recommended)" : "Otomatik (Önerilen)");
                _cboDns.Items.Add("Cloudflare (UDP)");
                _cboDns.Items.Add(en ? "Encrypted Cloudflare (DoH)" : "Şifreli Cloudflare (DoH)");
                _cboDns.Items.Add(en ? "Encrypted AdGuard (DoH)" : "Şifreli AdGuard (DoH)");
                _cboDns.Items.Add(en ? "Encrypted Google (DoH)" : "Şifreli Google (DoH)");
                _cboDns.Items.Add("OpenDNS (5353)");
                _cboDns.Items.Add("AdGuard (5353)");
                _cboDns.Items.Add(en ? "Custom DNS..." : "Özel DNS...");
                if (savedDnsIdx >= 0 && savedDnsIdx < _cboDns.Items.Count)
                {
                    _cboDns.SelectedIndex = savedDnsIdx;
                }

                // Tab 2
                int sitesIdx = _sitesMode.SelectedIndex >= 0 ? _sitesMode.SelectedIndex : 0;
                _sitesMode.SetItems(new string[]
                {
                    en ? "Sites to Unblock" : "Açılacak Siteler",
                    en ? "Excluded Sites" : "Muaf Siteler"
                }, sitesIdx);
                _btnQuickAdd.Text = en ? "Add" : "Ekle";
                _btnSaveList.Text = L.T("v2.action.save", "Kaydet");
                ApplySitesCueBanners();
                PopulateCountryPackCombo();

                // Tab 3
                _lblAdvNote.Text = en
                    ? "You normally do not need to change these settings."
                    : "Normal kullanımda bu ayarları değiştirmeniz gerekmez.";
                _lblMode.Text = L.T("v2.settings.mode_label", "Bağlantı modu");
                _btnCustomOptions.Text = en ? "Edit custom techniques (19)" : "Özel teknikleri düzenle (19)";
                _chkHotkeys.Text = en
                    ? "Enable global hotkeys (Ctrl+Shift+D / O)"
                    : "Global kısayolları etkinleştir (Ctrl+Shift+D / O)";
                _chkMiniOverlay.Text = en
                    ? "Show in-game mini status bar"
                    : "Oyun içi mini bilgi çubuğunu göster";
                _chkEuRoblox.Text = en
                    ? "Experimental: Block distant Roblox servers (restart required)"
                    : "Deneysel: Uzak Roblox sunucularını engelle (yeniden başlatma gerekir)";
                _btnExclusionGuide.Text = en ? "Antivirus Exclusion Guide" : "Antivirüs İstisna Rehberi";
                _btnOpenDiagnostics.Text = en ? "Troubleshoot & Logs" : "Sorun Giderme ve Günlükler";

                int savedModeIdx = _cboMode.SelectedIndex;
                _cboMode.Items.Clear();
                _cboMode.Items.Add(en ? "Light" : "Hafif");
                _cboMode.Items.Add(en ? "Smart Balanced" : "Akıllı Dengeli");
                _cboMode.Items.Add(en ? "Classic" : "Klasik");
                _cboMode.Items.Add(en ? "Full Power (Superonline)" : "Tam Güç (Superonline)");
                _cboMode.Items.Add(en ? "Custom" : "Özel");
                if (savedModeIdx >= 0 && savedModeIdx < _cboMode.Items.Count)
                {
                    _cboMode.SelectedIndex = savedModeIdx;
                }

                UpdateIspDescription();
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private void BindSettingsToControls()
        {
            _suppressEvents = true;
            try
            {
                _chkMinimizeToTray.Checked = _settings.MinimizeToTrayOnClose;
                _cboLang.SelectedIndex = string.Equals(_settings.Language, "en", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

                // ISP selection
                int ispIdx = 0;
                for (int i = 0; i < _ispPresets.Length; i++)
                {
                    if (string.Equals(_ispPresets[i].Id, _settings.SelectedIspId, StringComparison.OrdinalIgnoreCase))
                    {
                        ispIdx = i;
                        break;
                    }
                }
                if (_cboIsp.Items.Count > 0)
                {
                    _cboIsp.SelectedIndex = ispIdx;
                }
                UpdateIspDescription();

                // DNS selection
                int dnsIdx = IndexOfIgnoreCase(DnsIds, _settings.DnsId);
                _cboDns.SelectedIndex = dnsIdx >= 0 ? dnsIdx : 0;
                _txtCustomDns.Text = _settings.CustomDnsEndpoint ?? string.Empty;
                UpdateCustomDnsVisibility();

                _chkWhitelist.Checked = _settings.UseWhitelist;
                _chkBlockQuic.Checked = _settings.BlockQuic;
                _chkAutoHeal.Checked = _settings.AutoHealEnabled;

                // Mode selection
                int modeIdx = IndexOfIgnoreCase(ModeIds, _settings.ModeId);
                _cboMode.SelectedIndex = modeIdx >= 0 ? modeIdx : 1;

                _chkHotkeys.Checked = _settings.HotkeysEnabled;
                _chkMiniOverlay.Checked = _settings.MiniOverlayEnabled;
                _chkEuRoblox.Checked = _settings.BlockNonEuRobloxServers;

                SelectActiveCountryPack();
                LoadSitesEditorForCurrentMode();
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private void SwitchTab(int index)
        {
            if (index < 0 || index > 3)
            {
                index = 0;
            }
            _activeTab = index;
            _tabGeneral.Visible = (index == 0);
            _tabConnection.Visible = (index == 1);
            _tabSites.Visible = (index == 2);
            _tabAdvanced.Visible = (index == 3);
        }

        private async void LoadAutoStartAsync()
        {
            try
            {
                bool enabled = await Task.Run(delegate
                {
                    return NetworkTools.IsAutoStartEnabled();
                });

                if (this.IsDisposed)
                {
                    return;
                }

                _suppressEvents = true;
                try
                {
                    _chkAutoStart.Checked = enabled;
                    _chkAutoStart.Enabled = true;
                }
                finally
                {
                    _suppressEvents = false;
                }
            }
            catch
            {
                if (!this.IsDisposed)
                {
                    _chkAutoStart.Enabled = true;
                }
            }
        }

        private async void OnAutoStartCheckedChanged(object sender, EventArgs e)
        {
            if (_suppressEvents || _isAutoStartBusy)
            {
                return;
            }

            bool target = _chkAutoStart.Checked;
            _isAutoStartBusy = true;
            _chkAutoStart.Enabled = false;

            try
            {
                string exePath = Application.ExecutablePath;
                string err = null;
                bool ok = await Task.Run(delegate
                {
                    return NetworkTools.SetAutoStart(target, exePath, out err);
                });

                if (this.IsDisposed)
                {
                    return;
                }

                if (!ok)
                {
                    _suppressEvents = true;
                    try
                    {
                        _chkAutoStart.Checked = !target;
                    }
                    finally
                    {
                        _suppressEvents = false;
                    }
                    DarkDialog.ShowWarning(
                        this,
                        L.T("dlg.error_title", "Hata"),
                        L.F("dlg.autostart.err_fmt", string.IsNullOrEmpty(err) ? L.T("dlg.autostart.task_err", "Görev Zamanlayıcı güncellenemedi.") : err),
                        L.T("v2.action.ok", "Tamam"));
                }
            }
            finally
            {
                _isAutoStartBusy = false;
                if (!this.IsDisposed)
                {
                    _chkAutoStart.Enabled = true;
                }
            }
        }

        private void OnLanguageComboChanged(object sender, EventArgs e)
        {
            if (_suppressEvents)
            {
                return;
            }
            string lang = _cboLang.SelectedIndex == 1 ? "en" : "tr";
            _settings.Language = lang;
            L.SetLanguage(lang);
            SettingsStore.Save(_settings);
            ApplyLocalization();
            LoadSitesEditorForCurrentMode();
            if (_onLanguageChanged != null)
            {
                _onLanguageChanged();
            }
        }

        private async void OnCheckUpdateClick(object sender, EventArgs e)
        {
            if (_isCheckingUpdate)
            {
                return;
            }

            _isCheckingUpdate = true;
            _btnCheckUpdate.Enabled = false;
            _btnCheckUpdate.Text = L.T("update.checking_btn", "Kontrol Ediliyor...");
            _lblUpdateStatus.Text = L.T("update.checking_btn", "Kontrol Ediliyor...");

            try
            {
                UpdateCheckResult res = await Task.Run(delegate
                {
                    return NetworkTools.CheckGitHubUpdate();
                });

                if (this.IsDisposed)
                {
                    return;
                }

                if (res == null)
                {
                    _lblUpdateStatus.Text = L.T("nt.update.failed", "GitHub sürüm kontrolü başarısız.");
                    return;
                }

                if (!string.IsNullOrEmpty(res.ErrorMessage))
                {
                    _lblUpdateStatus.Text = res.ErrorMessage;
                    return;
                }

                if (!res.HasUpdate)
                {
                    _lblUpdateStatus.Text = L.T("update.up_to_date", "Güncel sürümü kullanıyorsunuz.");
                    return;
                }

                _lblUpdateStatus.Text = L.F("update.summary_available_fmt", res.LatestVersion, res.CurrentVersion);

                if (!string.IsNullOrEmpty(res.DownloadUrl) && !string.IsNullOrEmpty(res.ExpectedSha256))
                {
                    bool install = DarkDialog.ShowConfirm(
                        this,
                        L.T("update.available_title", "Güncelleme Mevcut"),
                        L.F("update.summary_available_fmt", res.LatestVersion, res.CurrentVersion) + "\n\n" +
                        L.T("update.install_prompt", "Yeni sürüm indirilsin ve kurulsun mu?"),
                        L.T("v2.action.continue", "Devam Et"),
                        L.T("v2.action.cancel", "İptal"),
                        false);

                    if (!install)
                    {
                        return;
                    }

                    _pbUpdate.Value = 0;
                    _pbUpdate.Visible = true;
                    _lblUpdateStatus.Text = L.T("update.downloading", "Güncelleme indiriliyor...");

                    UpdateDownloadResult dl = await AutoUpdater.DownloadAndStageUpdateAsync(
                        res.DownloadUrl,
                        res.ExpectedSha256,
                        delegate(int pct)
                        {
                            if (!this.IsDisposed && this.IsHandleCreated)
                            {
                                try
                                {
                                    this.BeginInvoke((MethodInvoker)delegate
                                    {
                                        if (!this.IsDisposed)
                                        {
                                            _pbUpdate.Value = Math.Max(0, Math.Min(100, pct));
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

                    _pbUpdate.Visible = false;
                    if (dl == null || !dl.Success)
                    {
                        string msg = (dl != null && !string.IsNullOrEmpty(dl.Message))
                            ? dl.Message
                            : L.T("update.download_failed", "Güncelleme indirilemedi.");
                        _lblUpdateStatus.Text = msg;
                        DarkDialog.ShowError(this, L.T("update.available_title", "Güncelleme Mevcut"), msg, L.T("v2.action.ok", "Tamam"));
                        return;
                    }

                    if (_controller != null && _controller.IsRunning)
                    {
                        await _controller.StopAsync(true);
                    }

                    string launchErr;
                    if (AutoUpdater.LaunchSelfReplaceAndRestart(dl.StagingDir, Application.ExecutablePath, out launchErr))
                    {
                        Application.Exit();
                    }
                    else
                    {
                        DarkDialog.ShowError(
                            this,
                            L.T("update.available_title", "Güncelleme Mevcut"),
                            string.IsNullOrEmpty(launchErr) ? L.T("update.launch_failed", "Güncelleyici başlatılamadı.") : launchErr,
                            L.T("v2.action.ok", "Tamam"));
                    }
                }
                else if (!string.IsNullOrEmpty(res.ReleaseUrl))
                {
                    bool openWeb = DarkDialog.ShowConfirm(
                        this,
                        L.T("update.available_title", "Güncelleme Mevcut"),
                        L.F("update.browser_prompt_fmt", res.CurrentVersion, res.LatestVersion),
                        L.T("v2.action.continue", "Devam Et"),
                        L.T("v2.action.cancel", "İptal"),
                        false);
                    if (openWeb)
                    {
                        try
                        {
                            ProcessStartInfo psi = new ProcessStartInfo(res.ReleaseUrl);
                            psi.UseShellExecute = true;
                            using (Process.Start(psi)) { }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (!this.IsDisposed)
                {
                    _pbUpdate.Visible = false;
                    _lblUpdateStatus.Text = L.F("update.summary_err_fmt", ErrorLogger.SanitizeText(ex.Message));
                }
            }
            finally
            {
                _isCheckingUpdate = false;
                if (!this.IsDisposed)
                {
                    _btnCheckUpdate.Enabled = true;
                    _btnCheckUpdate.Text = L.IsEnglish ? "Check for Updates" : "Güncelleme Kontrol Et";
                }
            }
        }

        private void OnExportClick(object sender, EventArgs e)
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = L.T("dlg.profile.export_title", "Ayarları Dışa Aktar");
                sfd.Filter = L.T("dlg.profile.filter", "SandDPI Ayarları (*.json)|*.json|Tüm Dosyalar (*.*)|*.*");
                sfd.FileName = "sanddpi-settings.json";
                if (sfd.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    SettingsStore.ExportToFile(_settings, sfd.FileName);
                    DarkDialog.ShowInfo(this, L.T("dlg.profile.export_title", "Ayarları Dışa Aktar"), L.T("dlg.profile.exported", "Ayarlar dışa aktarıldı."), L.T("v2.action.ok", "Tamam"));
                }
                catch (Exception ex)
                {
                    DarkDialog.ShowError(this, L.T("dlg.error_title", "Hata"), L.F("dlg.profile.export_err_fmt", ErrorLogger.SanitizeText(ex.Message)), L.T("v2.action.ok", "Tamam"));
                }
            }
        }

        private void OnImportClick(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = L.T("dlg.profile.import_title", "Ayar Dosyası İçe Aktar");
                ofd.Filter = L.T("dlg.profile.filter", "SandDPI Ayarları (*.json)|*.json|Tüm Dosyalar (*.*)|*.*");
                if (ofd.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    AppSettings imported = SettingsStore.ImportFromFile(ofd.FileName);
                    CopyInto(_settings, imported);
                    L.SetLanguage(_settings.Language);
                    SettingsStore.Save(_settings);
                    ApplyLocalization();
                    BindSettingsToControls();
                    if (_onLanguageChanged != null)
                    {
                        _onLanguageChanged();
                    }
                    if (_onSettingsChanged != null)
                    {
                        _onSettingsChanged(true);
                    }
                    DarkDialog.ShowInfo(this, L.T("dlg.profile.import_title", "Ayar Dosyası İçe Aktar"), L.T("dlg.profile.imported", "Ayarlar içe aktarıldı."), L.T("v2.action.ok", "Tamam"));
                }
                catch (Exception ex)
                {
                    DarkDialog.ShowError(this, L.T("dlg.error_title", "Hata"), L.F("dlg.profile.import_err_fmt", ErrorLogger.SanitizeText(ex.Message)), L.T("v2.action.ok", "Tamam"));
                }
            }
        }

        private async void OnCleanUninstallClick(object sender, EventArgs e)
        {
            if (_controller == null)
            {
                return;
            }

            bool confirmed = DarkDialog.ShowConfirm(
                this,
                L.T("v2.reset.uninstall_title", "Temiz Kaldırma"),
                L.T("v2.reset.uninstall_confirm", "Bu işlem bağlantıyı keser, otomatik başlatma görevini kaldırır, Windows ağ ayarlarını geri alır ve sürücü kalıntılarını temizler. Devam edilsin mi?"),
                L.T("v2.reset.uninstall_title", "Temiz Kaldırma"),
                L.T("v2.action.cancel", "İptal"),
                true);

            if (!confirmed)
            {
                return;
            }

            _btnCleanUninstall.Enabled = false;
            try
            {
                NetworkResetResult res = await _controller.ResetNetworkAsync(true, null);
                if (this.IsDisposed)
                {
                    return;
                }

                _suppressEvents = true;
                try
                {
                    _chkAutoStart.Checked = false;
                }
                finally
                {
                    _suppressEvents = false;
                }

                string msg = (res != null && !string.IsNullOrEmpty(res.Summary))
                    ? (res.Summary + "\n\n" + L.T("v2.reset.uninstall_done", "Temiz kaldırma tamamlandı."))
                    : L.T("v2.reset.uninstall_done", "Temiz kaldırma tamamlandı.");

                DarkDialog.ShowInfo(this, L.T("v2.reset.uninstall_title", "Temiz Kaldırma"), msg, L.T("v2.action.ok", "Tamam"));
            }
            catch (Exception ex)
            {
                if (!this.IsDisposed)
                {
                    DarkDialog.ShowError(this, L.T("dlg.error_title", "Hata"), ErrorLogger.SanitizeText(ex.Message), L.T("v2.action.ok", "Tamam"));
                }
            }
            finally
            {
                if (!this.IsDisposed)
                {
                    _btnCleanUninstall.Enabled = true;
                }
            }
        }

        private void UpdateIspDescription()
        {
            if (_ispPresets == null || _cboIsp.SelectedIndex < 0 || _cboIsp.SelectedIndex >= _ispPresets.Length)
            {
                _lblIspDesc.Text = string.Empty;
                return;
            }
            _lblIspDesc.Text = _ispPresets[_cboIsp.SelectedIndex].GetDescription(L.CurrentLanguage);
        }

        private void OnApplyIspClick(object sender, EventArgs e)
        {
            if (_ispPresets == null || _cboIsp.SelectedIndex < 0 || _cboIsp.SelectedIndex >= _ispPresets.Length)
            {
                return;
            }

            IspPreset preset = _ispPresets[_cboIsp.SelectedIndex];
            SettingsStore.ApplyIspPreset(_settings, preset);
            SettingsStore.Save(_settings);
            BindSettingsToControls();
            if (_onSettingsChanged != null)
            {
                _onSettingsChanged(true);
            }

            DarkDialog.ShowInfo(
                this,
                L.T("isp.applied", "ISS ayarı uygulandı"),
                preset.Name + "\n" + preset.GetDescription(L.CurrentLanguage),
                L.T("v2.action.ok", "Tamam"));
        }

        private void OnDnsComboChanged(object sender, EventArgs e)
        {
            if (_suppressEvents)
            {
                return;
            }

            int idx = _cboDns.SelectedIndex;
            if (idx < 0 || idx >= DnsIds.Length)
            {
                return;
            }

            string selectedId = DnsIds[idx];
            UpdateCustomDnsVisibility();

            if (string.Equals(selectedId, SettingsStore.DnsCustom, StringComparison.OrdinalIgnoreCase))
            {
                // Wait for user to enter valid endpoint and click Apply unless already valid
                IPAddress addr;
                int port;
                if (NetworkTools.ParseDnsEndpoint(_txtCustomDns.Text, out addr, out port))
                {
                    _settings.DnsId = SettingsStore.DnsCustom;
                    _settings.CustomDnsEndpoint = port == 53 ? addr.ToString() : (addr + ":" + port);
                    SaveAndNotify(true);
                }
                return;
            }

            _settings.DnsId = selectedId;
            SaveAndNotify(true);
        }

        private void UpdateCustomDnsVisibility()
        {
            bool isCustom = _cboDns.SelectedIndex == (DnsIds.Length - 1);
            _lblCustomDns.Visible = isCustom;
            _txtCustomDns.Visible = isCustom;
            _btnApplyCustomDns.Visible = isCustom;

            int targetH = Theme.Scale(this, isCustom ? 140 : 86);
            if (_cardDns.Height != targetH)
            {
                _cardDns.Height = targetH;
                _cardProtection.Top = _cardDns.Bottom + Theme.Scale(this, 12);
            }
        }

        private void OnApplyCustomDnsClick(object sender, EventArgs e)
        {
            IPAddress addr;
            int port;
            if (!NetworkTools.ParseDnsEndpoint(_txtCustomDns.Text, out addr, out port))
            {
                DarkDialog.ShowWarning(
                    this,
                    L.T("dlg.dns.title", "Özel DNS (IPv4:Port)"),
                    L.T("dlg.dns.invalid", "Geçersiz format. Örnek: 1.0.0.1 veya 94.140.15.15:5353"),
                    L.T("v2.action.ok", "Tamam"));
                return;
            }

            string formatted = port == 53 ? addr.ToString() : (addr + ":" + port);
            _txtCustomDns.Text = formatted;
            _settings.DnsId = SettingsStore.DnsCustom;
            _settings.CustomDnsEndpoint = formatted;
            SaveAndNotify(true);
        }

        private void PopulateCountryPackCombo()
        {
            _cboCountryPack.Items.Clear();
            if (_countryPacks == null || _countryPacks.Count == 0)
            {
                _cboCountryPack.Items.Add(L.T("country.empty", "(Ülke listesi bulunamadı)"));
                _cboCountryPack.SelectedIndex = 0;
                _cboCountryPack.Enabled = false;
                return;
            }

            _cboCountryPack.Enabled = true;
            for (int i = 0; i < _countryPacks.Count; i++)
            {
                _cboCountryPack.Items.Add(_countryPacks[i].GetDisplayName(L.CurrentLanguage));
            }
            SelectActiveCountryPack();
        }

        private void SelectActiveCountryPack()
        {
            if (_countryPacks == null || _countryPacks.Count == 0)
            {
                return;
            }
            int idx = 0;
            for (int i = 0; i < _countryPacks.Count; i++)
            {
                if (string.Equals(_countryPacks[i].Id, _settings.ActiveCountryPackId, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
            _cboCountryPack.SelectedIndex = idx;
        }

        private void OnCountryPackChanged(object sender, EventArgs e)
        {
            if (_suppressEvents || _countryPacks == null || _cboCountryPack.SelectedIndex < 0 || _cboCountryPack.SelectedIndex >= _countryPacks.Count)
            {
                return;
            }

            CountryPack pack = _countryPacks[_cboCountryPack.SelectedIndex];
            _settings.ActiveCountryPackId = pack.Id;
            SettingsStore.Save(_settings);

            if (_sitesMode.SelectedIndex == 0)
            {
                LoadFileIntoEditor(pack.FilePath, false);
                if (string.Equals(_settings.ScopeId, SettingsStore.ScopeCustom, StringComparison.OrdinalIgnoreCase))
                {
                    // Keep save target as user_custom.txt so custom list remains user-owned
                    _currentListPath = SettingsStore.ResolveUserCustomListPath();
                }
                if (_controller != null)
                {
                    _controller.ReloadLists(_settings);
                }
            }
        }

        private void LoadSitesEditorForCurrentMode()
        {
            bool isWhitelist = (_sitesMode.SelectedIndex == 1);
            _cboCountryPack.Visible = !isWhitelist;

            string path = isWhitelist
                ? SettingsStore.ResolveWhitelistPath()
                : (string.Equals(_settings.ScopeId, SettingsStore.ScopeCustom, StringComparison.OrdinalIgnoreCase)
                    ? SettingsStore.ResolveUserCustomListPath()
                    : SettingsStore.ResolveCountryPackPath(_settings.ActiveCountryPackId));

            if (!isWhitelist && !File.Exists(path))
            {
                string fallback = SettingsStore.ResolveDomainListPath(_settings);
                if (File.Exists(fallback))
                {
                    LoadFileIntoEditor(fallback, false);
                    _currentListPath = path;
                    return;
                }
            }

            LoadFileIntoEditor(path, isWhitelist);
        }

        private void LoadFileIntoEditor(string path, bool isWhitelist)
        {
            _currentListPath = path ?? string.Empty;
            string content = string.Empty;

            try
            {
                if (!string.IsNullOrEmpty(_currentListPath) && File.Exists(_currentListPath))
                {
                    content = File.ReadAllText(_currentListPath, Encoding.UTF8);
                }
            }
            catch (Exception ex)
            {
                DarkDialog.ShowError(
                    this,
                    L.T("dlg.error_title", "Hata"),
                    L.F("dlg.domains.read_err_fmt", Path.GetFileName(_currentListPath), ErrorLogger.SanitizeText(ex.Message)),
                    L.T("v2.action.ok", "Tamam"));
            }

            _txtDomainEditor.Text = content.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
            UpdateDomainSummary(isWhitelist);
            UpdateSearchMatchCount();
        }

        private void UpdateDomainSummary(bool isWhitelist)
        {
            int count = CountDomainsInText(_txtDomainEditor.Text);
            string kind = isWhitelist
                ? L.T("domains.kind_whitelist", "Muaf listesi")
                : (string.IsNullOrEmpty(_currentListPath) ? L.T("domains.kind_blacklist", "Site listesi") : Path.GetFileName(_currentListPath));
            _lblDomainSummary.Text = L.F("domains.count_fmt", kind, count);
        }

        private static int CountDomainsInText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }
            string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int count = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.Length > 0 && trimmed[0] != '#')
                {
                    count++;
                }
            }
            return count;
        }

        private void QuickAddDomain()
        {
            string clean = NetworkTools.ExtractCleanDomainFromInput(_txtQuickAdd.Text);
            if (string.IsNullOrEmpty(clean))
            {
                return;
            }

            string current = _txtDomainEditor.Text ?? string.Empty;
            string[] lines = current.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                if (string.Equals(lines[i].Trim(), clean, StringComparison.OrdinalIgnoreCase))
                {
                    _txtQuickAdd.Clear();
                    return;
                }
            }

            if (current.Length > 0 && !current.EndsWith("\n", StringComparison.Ordinal))
            {
                _txtDomainEditor.AppendText(Environment.NewLine);
            }
            _txtDomainEditor.AppendText(clean + Environment.NewLine);
            _txtQuickAdd.Clear();
            UpdateDomainSummary(_sitesMode.SelectedIndex == 1);
        }

        private void ApplySitesCueBanners()
        {
            bool en = L.IsEnglish;
            try
            {
                if (_txtQuickAdd != null && _txtQuickAdd.IsHandleCreated)
                {
                    SendMessage(_txtQuickAdd.Handle, EmSetCueBanner, (IntPtr)1, en ? "Add domain..." : "alanadi.com ekle...");
                }
                if (_txtSearch != null && _txtSearch.IsHandleCreated)
                {
                    SendMessage(_txtSearch.Handle, EmSetCueBanner, (IntPtr)1, en ? "Search list..." : "Listede ara...");
                }
            }
            catch
            {
            }
        }

        private void UpdateSearchMatchCount()
        {
            string query = _txtSearch.Text != null ? _txtSearch.Text.Trim() : string.Empty;
            if (query.Length == 0)
            {
                _lblSearchCount.Visible = false;
                _lblSearchCount.Text = string.Empty;
                _txtSearch.Width = Math.Max(100, _tabSites.Width - _txtSearch.Left);
                return;
            }

            string text = _txtDomainEditor.Text ?? string.Empty;
            string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int matches = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    matches++;
                }
            }

            _lblSearchCount.Text = L.F("domains.search_matches_fmt", matches);
            _lblSearchCount.Visible = true;
            _txtSearch.Width = Math.Max(100, _lblSearchCount.Left - _txtSearch.Left - Theme.Scale(this, 6));
        }

        private void FindNextInEditor()
        {
            string query = _txtSearch.Text != null ? _txtSearch.Text.Trim() : string.Empty;
            if (query.Length == 0)
            {
                return;
            }

            string text = _txtDomainEditor.Text ?? string.Empty;
            int start = _lastSearchIndex >= 0 ? (_lastSearchIndex + 1) : 0;
            if (start >= text.Length)
            {
                start = 0;
            }

            int found = text.IndexOf(query, start, StringComparison.OrdinalIgnoreCase);
            if (found < 0 && start > 0)
            {
                found = text.IndexOf(query, 0, StringComparison.OrdinalIgnoreCase);
            }

            if (found >= 0)
            {
                _lastSearchIndex = found;
                _txtDomainEditor.Focus();
                _txtDomainEditor.Select(found, query.Length);
                _txtDomainEditor.ScrollToCaret();
            }
        }

        private void OnSaveListClick(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_currentListPath))
            {
                return;
            }

            try
            {
                string dir = Path.GetDirectoryName(_currentListPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string normalized = (_txtDomainEditor.Text ?? string.Empty).Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
                File.WriteAllText(_currentListPath, normalized, new UTF8Encoding(false));

                if (_controller != null)
                {
                    _controller.ReloadLists(_settings);
                }

                bool isWhitelist = (_sitesMode.SelectedIndex == 1);
                int count = CountDomainsInText(normalized);
                UpdateDomainSummary(isWhitelist);

                string msg;
                if (isWhitelist)
                {
                    string liveSuffix = (_controller != null && _controller.IsRunning)
                        ? L.T("dlg.domains.saved_whitelist_live_suffix", " ve aktif bağlantıya uygulandı")
                        : string.Empty;
                    msg = L.F("dlg.domains.saved_whitelist_fmt", count, liveSuffix);
                }
                else
                {
                    msg = (_controller != null && _controller.IsRunning)
                        ? L.F("dlg.domains.saved_live_fmt", count)
                        : L.F("dlg.domains.saved_fmt", count);
                }

                DarkDialog.ShowInfo(this, L.T("v2.settings.tab_sites", "Siteler"), msg, L.T("v2.action.ok", "Tamam"));
            }
            catch (Exception ex)
            {
                DarkDialog.ShowError(
                    this,
                    L.T("dlg.error_title", "Hata"),
                    L.F("dlg.domains.save_err_fmt", ErrorLogger.SanitizeText(ex.Message)),
                    L.T("v2.action.ok", "Tamam"));
            }
        }

        private void OnModeComboChanged(object sender, EventArgs e)
        {
            if (_suppressEvents)
            {
                return;
            }
            int idx = _cboMode.SelectedIndex;
            if (idx < 0 || idx >= ModeIds.Length)
            {
                return;
            }
            _settings.ModeId = ModeIds[idx];
            SaveAndNotify(true);
        }

        private void OnCustomOptionsClick(object sender, EventArgs e)
        {
            SerializableCustomOptions working = _settings.CustomOptions != null
                ? _settings.CustomOptions.Clone()
                : new SerializableCustomOptions();

            using (CustomOptionsModal modal = new CustomOptionsModal(working))
            {
                if (modal.ShowDialog(this) == DialogResult.OK)
                {
                    _settings.CustomOptions = modal.ResultOptions;
                    if (modal.ActivateCustomMode)
                    {
                        _settings.ModeId = SettingsStore.ModeCustom;
                        _suppressEvents = true;
                        try
                        {
                            _cboMode.SelectedIndex = ModeIds.Length - 1;
                        }
                        finally
                        {
                            _suppressEvents = false;
                        }
                    }
                    SaveAndNotify(true);
                }
            }
        }

        private void SaveAndNotify(bool requiresRestart)
        {
            SettingsStore.Save(_settings);
            if (_onSettingsChanged != null)
            {
                _onSettingsChanged(requiresRestart);
            }
        }

        private static int IndexOfIgnoreCase(string[] items, string value)
        {
            if (items == null || string.IsNullOrEmpty(value))
            {
                return -1;
            }
            for (int i = 0; i < items.Length; i++)
            {
                if (string.Equals(items[i], value, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        private static void CopyInto(AppSettings target, AppSettings source)
        {
            if (target == null || source == null)
            {
                return;
            }
            target.OnboardingCompleted = source.OnboardingCompleted;
            target.Language = source.Language;
            target.ScopeId = source.ScopeId;
            target.ModeId = source.ModeId;
            target.DnsId = source.DnsId;
            target.CustomDnsEndpoint = source.CustomDnsEndpoint;
            target.ActiveCountryPackId = source.ActiveCountryPackId;
            target.SelectedIspId = source.SelectedIspId;
            target.UseWhitelist = source.UseWhitelist;
            target.BlockQuic = source.BlockQuic;
            target.AutoHealEnabled = source.AutoHealEnabled;
            target.MinimizeToTrayOnClose = source.MinimizeToTrayOnClose;
            target.HotkeysEnabled = source.HotkeysEnabled;
            target.MiniOverlayEnabled = source.MiniOverlayEnabled;
            target.BlockNonEuRobloxServers = source.BlockNonEuRobloxServers;
            target.GameModeAutoStart = source.GameModeAutoStart;
            target.GameModeAutoStop = source.GameModeAutoStop;
            target.CustomOptions = source.CustomOptions != null ? source.CustomOptions.Clone() : new SerializableCustomOptions();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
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

    internal sealed class CustomOptionsModal : Form
    {
        private readonly SerializableCustomOptions _opts;
        private CalmCheckBox _chkTlsFrag;
        private CalmCheckBox _chkTls3Way;
        private CalmCheckBox _chkReverse;
        private CalmCheckBox _chkMidSni;
        private CalmCheckBox _chkRandSni;
        private CalmCheckBox _chkFakeAutoTtl;
        private CalmCheckBox _chkFakeTtl5;
        private CalmCheckBox _chkFakeBadSeq;
        private CalmCheckBox _chkFakeWrongChksum;
        private CalmCheckBox _chkFakeNoAck;
        private CalmCheckBox _chkFakeDynamic;
        private CalmCheckBox _chkFakeBurst2x;
        private CalmCheckBox _chkHttpHost;
        private CalmCheckBox _chkHttpFrag;
        private CalmCheckBox _chkPassiveDpi;
        private CalmCheckBox _chkBlockQuic;
        private CalmCheckBox _chkDiscordRtc;
        private CalmCheckBox _chkDiscordMulti;
        private CalmCheckBox _chkBlockIpv6;

        public SerializableCustomOptions ResultOptions { get { return _opts; } }
        public bool ActivateCustomMode { get; private set; }

        public CustomOptionsModal(SerializableCustomOptions initial)
        {
            _opts = initial != null ? initial.Clone() : new SerializableCustomOptions();

            bool en = L.IsEnglish;
            this.Text = L.T("custom.header", "Özel Bypass Teknikleri");
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.ShowIcon = false;
            this.AutoScaleMode = AutoScaleMode.None;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Theme.BgCanvas;
            this.ForeColor = Theme.TextPrimary;
            this.Font = Theme.FontBody;
            this.DoubleBuffered = true;
            this.KeyPreview = true;
            this.ClientSize = new Size(Theme.Scale(this, 600), Theme.Scale(this, 452));
            Theme.ApplyDarkTitleBar(this);

            int pad = Theme.Scale(this, 18);
            int w = this.ClientSize.Width;
            int contentW = w - (pad * 2);

            Label lblSub = new Label();
            lblSub.AutoSize = false;
            lblSub.UseMnemonic = false;
            lblSub.BackColor = Theme.BgCanvas;
            lblSub.ForeColor = Theme.TextSecondary;
            lblSub.Font = Theme.FontCaption;
            lblSub.Text = L.T("custom.sub", "Mod olarak 'Özel' seçildiğinde aşağıdaki işaretli teknikler birlikte çalışır.");
            lblSub.Bounds = new Rectangle(pad, Theme.Scale(this, 12), contentW, Theme.Scale(this, 20));
            this.Controls.Add(lblSub);

            // Preset copy strip
            int stripY = lblSub.Bottom + Theme.Scale(this, 8);
            Label lblCopy = new Label();
            lblCopy.AutoSize = false;
            lblCopy.UseMnemonic = false;
            lblCopy.BackColor = Theme.BgCanvas;
            lblCopy.ForeColor = Theme.TextSecondary;
            lblCopy.Font = Theme.FontCaption;
            lblCopy.TextAlign = ContentAlignment.MiddleLeft;
            lblCopy.Text = L.T("custom.copy_label", "Şablon Kopyala:");
            lblCopy.Bounds = new Rectangle(pad, stripY, Theme.Scale(this, 108), Theme.Scale(this, 28));
            this.Controls.Add(lblCopy);

            int px = lblCopy.Right + Theme.Scale(this, 6);
            px = AddPresetButton(px, stripY, L.T("custom.copy.pure", "Hafif"), DpiMode.PureFragmentation);
            px = AddPresetButton(px, stripY, L.T("custom.copy.balanced", "Dengeli"), DpiMode.ZeroStutterAutoTtl);
            px = AddPresetButton(px, stripY, L.T("custom.copy.classic", "Klasik"), DpiMode.ClassicFixedTtl5);
            AddPresetButton(px, stripY, L.T("custom.copy.badseq", "Tam Güç"), DpiMode.SuperonlineBadSeq);

            // Two-column card
            int cardTop = stripY + Theme.Scale(this, 36);
            int cardH = Theme.Scale(this, 304);
            CalmCardPanel card = new CalmCardPanel();
            card.Bounds = new Rectangle(pad, cardTop, contentW, cardH);
            this.Controls.Add(card);

            int colW = (contentW - Theme.Scale(this, 36)) / 2;
            int col1X = Theme.Scale(this, 14);
            int col2X = col1X + colW + Theme.Scale(this, 10);
            int rowH = Theme.Scale(this, 24);
            int step = Theme.Scale(this, 27);
            int y1 = Theme.Scale(this, 14);
            int y2 = Theme.Scale(this, 14);

            _chkTlsFrag = AddCheck(card, col1X, y1, colW, rowH, L.T("custom.chk.tls_frag", "TLS ClientHello Parçalama")); y1 += step;
            _chkTls3Way = AddCheck(card, col1X, y1, colW, rowH, L.T("custom.chk.tls_3way", "3'lü TLS Parçalama")); y1 += step;
            _chkReverse = AddCheck(card, col1X, y1, colW, rowH, L.T("custom.chk.reverse", "Ters Sıralı Gönderim")); y1 += step;
            _chkMidSni = AddCheck(card, col1X, y1, colW, rowH, L.T("custom.chk.mid_sni", "Mid-SNI Ortadan Bölme")); y1 += step;
            _chkRandSni = AddCheck(card, col1X, y1, colW, rowH, L.T("custom.chk.rand_sni", "Rastgele SNI Kaydırma")); y1 += step;
            _chkHttpHost = AddCheck(card, col1X, y1, colW, rowH, L.T("custom.chk.http_host", "HTTP Host Başlığı Dönüşümü")); y1 += step;
            _chkHttpFrag = AddCheck(card, col1X, y1, colW, rowH, L.T("custom.chk.http_frag", "HTTP (Port 80) Parçalama")); y1 += step;
            _chkPassiveDpi = AddCheck(card, col1X, y1, colW, rowH, L.T("custom.chk.passive_dpi", "Pasif DPI Engelleme")); y1 += step;
            _chkBlockQuic = AddCheck(card, col1X, y1, colW, rowH, L.T("custom.chk.quic", "QUIC (UDP 443) Engelleme")); y1 += step;
            _chkBlockIpv6 = AddCheck(card, col1X, y1, colW, rowH, L.T("custom.chk.ipv6_dns", "IPv6 DNS Sızıntı Koruması"));

            _chkFakeAutoTtl = AddCheck(card, col2X, y2, colW, rowH, L.T("custom.chk.fake_autottl", "Auto-TTL Sahte Paket")); y2 += step;
            _chkFakeTtl5 = AddCheck(card, col2X, y2, colW, rowH, L.T("custom.chk.fake_ttl5", "Sabit TTL=5 Sahte Paket")); y2 += step;
            _chkFakeBadSeq = AddCheck(card, col2X, y2, colW, rowH, L.T("custom.chk.fake_badseq", "BadSeq Sahte Paket")); y2 += step;
            _chkFakeWrongChksum = AddCheck(card, col2X, y2, colW, rowH, L.T("custom.chk.fake_chksum", "Bozuk Checksum")); y2 += step;
            _chkFakeNoAck = AddCheck(card, col2X, y2, colW, rowH, en ? "Fake Packet No-ACK Flag" : "Sahte Paket No-ACK Bayrağı"); y2 += step;
            _chkFakeDynamic = AddCheck(card, col2X, y2, colW, rowH, L.T("custom.chk.fake_dynamic", "Dinamik Sahte TLS Havuzu")); y2 += step;
            _chkFakeBurst2x = AddCheck(card, col2X, y2, colW, rowH, L.T("custom.chk.fake_burst2x", "2x Çift Sahte Paket")); y2 += step;
            _chkDiscordRtc = AddCheck(card, col2X, y2, colW, rowH, L.T("custom.chk.discord_rtc", "Discord Ses (RTC) Desync")); y2 += step;
            _chkDiscordMulti = AddCheck(card, col2X, y2, colW, rowH, L.T("custom.chk.discord_multi", "Discord 2x Çoklu Desync"));

            BindFromOptions();

            // Footer buttons
            int btnY = card.Bottom + Theme.Scale(this, 14);
            int btnH = Theme.Scale(this, 34);

            CalmButton btnCancel = new CalmButton();
            btnCancel.Style = ButtonStyle.Secondary;
            btnCancel.Text = L.T("v2.action.cancel", "İptal");
            btnCancel.DialogResult = DialogResult.Cancel;
            btnCancel.Bounds = new Rectangle(pad, btnY, Theme.Scale(this, 96), btnH);
            this.CancelButton = btnCancel;
            this.Controls.Add(btnCancel);

            CalmButton btnSave = new CalmButton();
            btnSave.Style = ButtonStyle.Primary;
            btnSave.Font = Theme.FontSection;
            btnSave.Text = L.T("v2.action.save", "Kaydet");
            btnSave.Bounds = new Rectangle(w - pad - Theme.Scale(this, 110), btnY, Theme.Scale(this, 110), btnH);
            btnSave.Click += delegate
            {
                WriteToOptions();
                this.DialogResult = DialogResult.OK;
                this.Close();
            };
            this.AcceptButton = btnSave;
            this.Controls.Add(btnSave);

            CalmButton btnActivate = new CalmButton();
            btnActivate.Style = ButtonStyle.Secondary;
            btnActivate.Text = L.T("custom.activate_btn", "Özel Profili Seç");
            btnActivate.Bounds = new Rectangle(btnSave.Left - Theme.Scale(this, 152), btnY, Theme.Scale(this, 144), btnH);
            btnActivate.Click += delegate
            {
                WriteToOptions();
                ActivateCustomMode = true;
                this.DialogResult = DialogResult.OK;
                this.Close();
            };
            this.Controls.Add(btnActivate);
        }

        private int AddPresetButton(int x, int y, string text, DpiMode presetMode)
        {
            CalmButton btn = new CalmButton();
            btn.Style = ButtonStyle.Ghost;
            btn.Text = text;
            btn.Font = Theme.FontCaption;
            Size pref = btn.GetPreferredSize(new Size(int.MaxValue, Theme.Scale(this, 28)));
            btn.Bounds = new Rectangle(x, y, Math.Max(Theme.Scale(this, 68), pref.Width), Theme.Scale(this, 28));
            btn.Click += delegate
            {
                SerializableCustomOptions preset = SerializableCustomOptions.FromEngineOptions(CustomBypassOptions.FromPreset(presetMode));
                CopyOpts(_opts, preset);
                BindFromOptions();
            };
            this.Controls.Add(btn);
            return btn.Right + Theme.Scale(this, 4);
        }

        private static CalmCheckBox AddCheck(Control parent, int x, int y, int w, int h, string text)
        {
            CalmCheckBox chk = new CalmCheckBox();
            chk.BackColor = Theme.BgSurface;
            chk.Text = text;
            chk.Font = Theme.FontCaption;
            chk.Bounds = new Rectangle(x, y, w, h);
            parent.Controls.Add(chk);
            return chk;
        }

        private void BindFromOptions()
        {
            _chkTlsFrag.Checked = _opts.TlsFragmentation;
            _chkTls3Way.Checked = _opts.TlsThreeWaySplit;
            _chkReverse.Checked = _opts.ReverseOrderSplit;
            _chkMidSni.Checked = _opts.MidSniSplit;
            _chkRandSni.Checked = _opts.RandomizeSniSplit;
            _chkFakeAutoTtl.Checked = _opts.FakeAutoTtl;
            _chkFakeTtl5.Checked = _opts.FakeFixedTtl5;
            _chkFakeBadSeq.Checked = _opts.FakeBadSeq;
            _chkFakeWrongChksum.Checked = _opts.FakeWrongChecksum;
            _chkFakeNoAck.Checked = _opts.FakeNoAck;
            _chkFakeDynamic.Checked = _opts.FakeDynamicTls;
            _chkFakeBurst2x.Checked = _opts.FakeBurst2x;
            _chkHttpHost.Checked = _opts.HttpHostTamper;
            _chkHttpFrag.Checked = _opts.HttpFragmentation;
            _chkPassiveDpi.Checked = _opts.BlockPassiveDpi;
            _chkBlockQuic.Checked = _opts.BlockQuic;
            _chkDiscordRtc.Checked = _opts.DiscordRtcDesync;
            _chkDiscordMulti.Checked = _opts.DiscordMultiDesync;
            _chkBlockIpv6.Checked = _opts.BlockIpv6Dns;
        }

        private void WriteToOptions()
        {
            _opts.TlsFragmentation = _chkTlsFrag.Checked;
            _opts.TlsThreeWaySplit = _chkTls3Way.Checked;
            _opts.ReverseOrderSplit = _chkReverse.Checked;
            _opts.MidSniSplit = _chkMidSni.Checked;
            _opts.RandomizeSniSplit = _chkRandSni.Checked;
            _opts.FakeAutoTtl = _chkFakeAutoTtl.Checked;
            _opts.FakeFixedTtl5 = _chkFakeTtl5.Checked;
            _opts.FakeBadSeq = _chkFakeBadSeq.Checked;
            _opts.FakeWrongChecksum = _chkFakeWrongChksum.Checked;
            _opts.FakeNoAck = _chkFakeNoAck.Checked;
            _opts.FakeDynamicTls = _chkFakeDynamic.Checked;
            _opts.FakeBurst2x = _chkFakeBurst2x.Checked;
            _opts.HttpHostTamper = _chkHttpHost.Checked;
            _opts.HttpFragmentation = _chkHttpFrag.Checked;
            _opts.BlockPassiveDpi = _chkPassiveDpi.Checked;
            _opts.BlockQuic = _chkBlockQuic.Checked;
            _opts.DiscordRtcDesync = _chkDiscordRtc.Checked;
            _opts.DiscordMultiDesync = _chkDiscordMulti.Checked;
            _opts.BlockIpv6Dns = _chkBlockIpv6.Checked;
        }

        private static void CopyOpts(SerializableCustomOptions dst, SerializableCustomOptions src)
        {
            dst.TlsFragmentation = src.TlsFragmentation;
            dst.TlsThreeWaySplit = src.TlsThreeWaySplit;
            dst.ReverseOrderSplit = src.ReverseOrderSplit;
            dst.MidSniSplit = src.MidSniSplit;
            dst.RandomizeSniSplit = src.RandomizeSniSplit;
            dst.FakeAutoTtl = src.FakeAutoTtl;
            dst.FakeFixedTtl5 = src.FakeFixedTtl5;
            dst.FakeBadSeq = src.FakeBadSeq;
            dst.FakeWrongChecksum = src.FakeWrongChecksum;
            dst.FakeNoAck = src.FakeNoAck;
            dst.FakeDynamicTls = src.FakeDynamicTls;
            dst.FakeBurst2x = src.FakeBurst2x;
            dst.HttpHostTamper = src.HttpHostTamper;
            dst.HttpFragmentation = src.HttpFragmentation;
            dst.BlockPassiveDpi = src.BlockPassiveDpi;
            dst.BlockQuic = src.BlockQuic;
            dst.DiscordRtcDesync = src.DiscordRtcDesync;
            dst.DiscordMultiDesync = src.DiscordMultiDesync;
            dst.BlockIpv6Dns = src.BlockIpv6Dns;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                this.DialogResult = DialogResult.Cancel;
                this.Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    internal sealed class ExclusionGuideDialog : Form
    {
        private ExclusionGuideDialog()
        {
            bool en = L.IsEnglish;
            this.Text = L.T("dlg.defender.title", "Windows Güvenliği (Defender) İstisna Rehberi");
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.ShowIcon = false;
            this.AutoScaleMode = AutoScaleMode.None;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Theme.BgCanvas;
            this.ForeColor = Theme.TextPrimary;
            this.Font = Theme.FontBody;
            this.DoubleBuffered = true;
            this.KeyPreview = true;
            this.ClientSize = new Size(Theme.Scale(this, 500), Theme.Scale(this, 326));
            Theme.ApplyDarkTitleBar(this);

            int pad = Theme.Scale(this, 20);
            int w = this.ClientSize.Width;
            int contentW = w - (pad * 2);

            Label lblBody = new Label();
            lblBody.AutoSize = false;
            lblBody.UseMnemonic = false;
            lblBody.BackColor = Theme.BgCanvas;
            lblBody.ForeColor = Theme.TextPrimary;
            lblBody.Font = Theme.FontBody;
            lblBody.Text = L.T("dlg.defender.body", NetworkTools.GetWindowsDefenderGuideText());
            lblBody.Bounds = new Rectangle(pad, Theme.Scale(this, 18), contentW, Theme.Scale(this, 160));
            this.Controls.Add(lblBody);

            string folderPath = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);

            Label lblPathHint = new Label();
            lblPathHint.AutoSize = false;
            lblPathHint.UseMnemonic = false;
            lblPathHint.BackColor = Theme.BgCanvas;
            lblPathHint.ForeColor = Theme.TextSecondary;
            lblPathHint.Font = Theme.FontCaption;
            lblPathHint.Text = en ? "Application folder path:" : "Uygulama klasör yolu:";
            lblPathHint.Bounds = new Rectangle(pad, lblBody.Bottom + Theme.Scale(this, 6), contentW, Theme.Scale(this, 18));
            this.Controls.Add(lblPathHint);

            int copyW = Theme.Scale(this, 148);
            int gap = Theme.Scale(this, 8);

            TextBox txtPath = new TextBox();
            txtPath.ReadOnly = true;
            txtPath.BackColor = Theme.BgInput;
            txtPath.ForeColor = Theme.TextPrimary;
            txtPath.BorderStyle = BorderStyle.FixedSingle;
            txtPath.Font = Theme.FontMono;
            txtPath.Text = folderPath;
            txtPath.Bounds = new Rectangle(pad, lblPathHint.Bottom + Theme.Scale(this, 4), contentW - copyW - gap, Theme.Scale(this, 26));
            this.Controls.Add(txtPath);

            CalmButton btnCopyPath = new CalmButton();
            btnCopyPath.Style = ButtonStyle.Secondary;
            btnCopyPath.Text = en ? "Copy Folder Path" : "Klasör Yolunu Kopyala";
            btnCopyPath.Bounds = new Rectangle(txtPath.Right + gap, txtPath.Top - 1, copyW, Theme.Scale(this, 28));
            btnCopyPath.Click += delegate
            {
                try
                {
                    Clipboard.SetText(folderPath);
                    btnCopyPath.Text = en ? "Copied" : "Kopyalandı";
                }
                catch
                {
                }
            };
            this.Controls.Add(btnCopyPath);

            int btnY = txtPath.Bottom + Theme.Scale(this, 22);
            int btnH = Theme.Scale(this, 34);

            CalmButton btnOpenDefender = new CalmButton();
            btnOpenDefender.Style = ButtonStyle.Primary;
            btnOpenDefender.Font = Theme.FontSection;
            btnOpenDefender.Text = L.T("dlg.defender.open_btn", "Windows Güvenliği'ni Aç");
            btnOpenDefender.Bounds = new Rectangle(pad, btnY, Theme.Scale(this, 198), btnH);
            btnOpenDefender.Click += delegate
            {
                string err;
                if (!NetworkTools.OpenWindowsDefenderSettings(out err))
                {
                    DarkDialog.ShowWarning(this, this.Text, L.F("dlg.defender.open_err_fmt", err ?? string.Empty), L.T("v2.action.ok", "Tamam"));
                }
            };
            this.Controls.Add(btnOpenDefender);

            CalmButton btnClose = new CalmButton();
            btnClose.Style = ButtonStyle.Secondary;
            btnClose.Text = L.T("dlg.defender.close_btn", "Kapat");
            btnClose.DialogResult = DialogResult.OK;
            btnClose.Bounds = new Rectangle(w - pad - Theme.Scale(this, 96), btnY, Theme.Scale(this, 96), btnH);
            this.CancelButton = btnClose;
            this.Controls.Add(btnClose);
        }

        public static void ShowGuide(IWin32Window owner)
        {
            using (ExclusionGuideDialog dlg = new ExclusionGuideDialog())
            {
                if (owner != null)
                {
                    dlg.ShowDialog(owner);
                }
                else
                {
                    dlg.ShowDialog();
                }
            }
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
    }
}
