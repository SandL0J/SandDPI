using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SandDPI
{
    public sealed class MainForm : Form
    {
        private const int WmHotKey = 0x0312;
        private const uint ModControl = 0x0002;
        private const uint ModShift = 0x0004;
        private const int HotkeyIdToggle = 0x5344;
        private const int HotkeyIdOverlay = 0x5345;

        [DllImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private enum BodyState
        {
            Onboarding,
            Home,
            AutoTuning,
            Error
        }

        private readonly bool _startMinimized;
        private readonly AppSettings _settings;
        private readonly EngineController _controller;
        private readonly ToolTip _toolTip;
        private readonly CancellationTokenSource _lifeCts = new CancellationTokenSource();

        private bool _allowInitialShow;
        private bool _suppressScopeEvents;
        private bool _isExiting;
        private bool _isShuttingDown;
        private bool _hotkeysRegistered;
        private int _pingPollInFlight;
        private int _lastPingMs;
        private bool _errorIsDriverMissing;
        private string _errorTitle = string.Empty;
        private string _errorBody = string.Empty;
        private BodyState _bodyState = BodyState.Home;
        private CancellationTokenSource _autoTuneCts;

        // Icons & Graphics
        private Icon _windowIcon;
        private Icon _currentTrayIcon;
        private Bitmap _headerShieldBmp;
        private Bitmap _onboardingShieldBmp;

        // Header
        private PictureBox _picLogo;
        private Label _lblBrand;
        private CalmButton _btnHeaderSettings;
        private CalmButton _btnHeaderMinimize;
        private Panel _headerDivider;

        // State A: Onboarding
        private Panel _panelOnboarding;
        private CalmCardPanel _cardOnboarding;
        private PictureBox _picOnboardingLogo;
        private Label _lblOnboardingTitle;
        private Label _lblOnboardingBody;
        private CalmButton _btnOnboardingStart;
        private CalmButton _btnOnboardingSkip;

        // State B: Home (Idle & Connected)
        private Panel _panelHome;
        private StatusPillControl _statusPill;
        private Label _lblHomeHeading;
        private Label _lblHomeSub;
        private CalmButton _btnPrimaryAction;
        private Label _lblScopeTitle;
        private SegmentedControl _segScope;
        private CalmCardPanel _cardInfo;
        private Label _lblInfoRow1Key;
        private Label _lblInfoRow1Val;
        private Panel _infoDivider;
        private Label _lblInfoRow2Val;
        private CalmButton _btnInfoChange;
        private Label _lblRecoveryPrompt;
        private CalmButton _btnAutoTune;
        private CalmButton _btnUpdateBanner;

        // State C: Auto-Tuning Progress
        private Panel _panelAutoTune;
        private CalmCardPanel _cardAutoTune;
        private Label _lblTuneTitle;
        private Label _lblTuneStep;
        private CalmProgressBar _pbAutoTune;
        private CalmButton _btnCancelTune;

        // State D: Error / Blocked Card
        private Panel _panelError;
        private CalmCardPanel _cardError;
        private Label _lblErrTitle;
        private Label _lblErrBody;
        private CalmButton _btnErrExclusion;
        private CalmButton _btnErrRetry;
        private CalmButton _btnErrReset;
        private CalmButton _btnErrDismiss;

        // Footer
        private Panel _footerDivider;
        private CalmButton _btnFooterTroubleshoot;
        private CalmButton _btnFooterReset;

        // Tray
        private NotifyIcon _notifyIcon;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _miTrayHeader;
        private ToolStripMenuItem _miTrayOpen;
        private ToolStripMenuItem _miTrayToggle;
        private ToolStripMenuItem _miTrayAutoTune;
        private ToolStripMenuItem _miTrayScope;
        private ToolStripMenuItem _miTrayScopeAll;
        private ToolStripMenuItem _miTrayScopeGames;
        private ToolStripMenuItem _miTrayScopeCustom;
        private ToolStripMenuItem _miTrayReset;
        private ToolStripMenuItem _miTrayExit;

        // Timers & Child Windows
        private System.Windows.Forms.Timer _pingTimer;
        private System.Windows.Forms.Timer _updateCheckTimer;
        private MiniOverlayForm _miniOverlay;
        private SettingsForm _settingsForm;
        private DiagnosticsForm _diagnosticsForm;
        private UpdateCheckResult _pendingUpdate;
        private DpiScaleAdapter _dpiAdapter;
        private float _baselineScale = 1.0f;

        public MainForm()
            : this(false)
        {
        }

        public MainForm(bool startMinimized)
        {
            _startMinimized = startMinimized;
            _allowInitialShow = !startMinimized;

            _settings = SettingsStore.Load();
            L.SetLanguage(_settings.Language);

            _controller = new EngineController();
            _controller.RunningStateChanged += OnEngineRunningStateChanged;
            _controller.Faulted += OnEngineFaulted;
            _controller.StatusNotice += OnEngineStatusNotice;

            _toolTip = new ToolTip();
            _toolTip.AutoPopDelay = 4000;
            _toolTip.InitialDelay = 450;

            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.MinimizeBox = true;
            this.AutoScaleMode = AutoScaleMode.None;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Theme.BgCanvas;
            this.ForeColor = Theme.TextPrimary;
            this.Font = Theme.FontBody;
            this.DoubleBuffered = true;
            this.ShowInTaskbar = !startMinimized;
            _baselineScale = Theme.GetDpiScale(this);
            this.ClientSize = new Size(Theme.Scale(_baselineScale, 440), Theme.Scale(_baselineScale, 520));

            _windowIcon = AppIcon.CreateAppIcon();
            this.Icon = _windowIcon;
            Theme.ApplyDarkTitleBar(this);

            BuildHeader();
            BuildOnboardingPanel();
            BuildHomePanel();
            BuildAutoTunePanel();
            BuildErrorPanel();
            BuildFooter();
            BuildTrayIcon();

            _dpiAdapter = new DpiScaleAdapter(this, 440, 520, _baselineScale);

            _pingTimer = new System.Windows.Forms.Timer();
            _pingTimer.Interval = 6000;
            _pingTimer.Tick += OnPingTimerTick;

            _updateCheckTimer = new System.Windows.Forms.Timer();
            _updateCheckTimer.Interval = 4000;
            _updateCheckTimer.Tick += OnUpdateCheckTimerTick;

            // Ensure HWND exists even when started minimized via --autostart so
            // ShowExistingInstanceMsg and optional hotkeys work immediately.
            IntPtr ensureHandle = this.Handle;
            if (ensureHandle != IntPtr.Zero)
            {
                SyncHotkeys();
                _dpiAdapter.SyncToCurrentMonitor();
            }

            ApplyLocalization();
            SyncMiniOverlay();
            SetBodyState(_settings.OnboardingCompleted ? BodyState.Home : BodyState.Onboarding);
            RefreshVisualState();

            StartBackgroundStartupTasks();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_dpiAdapter != null)
            {
                _dpiAdapter.SyncToCurrentMonitor();
                AlignInfoChangeButton();
            }
        }

        protected override void SetVisibleCore(bool value)
        {
            if (!_allowInitialShow && value)
            {
                base.SetVisibleCore(false);
                return;
            }
            base.SetVisibleCore(value);
        }

        protected override void WndProc(ref Message m)
        {
            if (Program.ShowExistingInstanceMsg != 0 && m.Msg == (int)Program.ShowExistingInstanceMsg)
            {
                ShowFromTray();
                return;
            }

            if (m.Msg == WmHotKey && _settings.HotkeysEnabled)
            {
                int id = m.WParam.ToInt32();
                if (id == HotkeyIdToggle)
                {
                    TriggerToggleConnection();
                    return;
                }
                if (id == HotkeyIdOverlay)
                {
                    ToggleMiniOverlayByHotkey();
                    return;
                }
            }

            if (m.Msg == Theme.WmDpiChanged && _dpiAdapter != null)
            {
                if (_dpiAdapter.HandleWmDpiChanged(ref m))
                {
                    AlignInfoChangeButton();
                    if (_bodyState == BodyState.Error)
                    {
                        LayoutErrorCardButtons();
                    }
                    return;
                }
            }

            base.WndProc(ref m);
        }

        private void BuildHeader()
        {
            int w = this.ClientSize.Width;
            int headerH = Theme.Scale(this, 48);
            int padX = Theme.Scale(this, 20);
            int iconSz = Theme.Scale(this, 24);

            _headerShieldBmp = AppIcon.CreateShieldBitmap(iconSz, true, false);
            _picLogo = new PictureBox();
            _picLogo.BackColor = Theme.BgCanvas;
            _picLogo.SizeMode = PictureBoxSizeMode.CenterImage;
            _picLogo.Image = _headerShieldBmp;
            _picLogo.Bounds = new Rectangle(padX, (headerH - iconSz) / 2, iconSz, iconSz);
            this.Controls.Add(_picLogo);

            _lblBrand = new Label();
            _lblBrand.AutoSize = false;
            _lblBrand.UseMnemonic = false;
            _lblBrand.BackColor = Theme.BgCanvas;
            _lblBrand.ForeColor = Theme.TextPrimary;
            _lblBrand.Font = Theme.FontTitle;
            _lblBrand.TextAlign = ContentAlignment.MiddleLeft;
            _lblBrand.Bounds = new Rectangle(_picLogo.Right + Theme.Scale(this, 10), 0, Theme.Scale(this, 180), headerH);
            this.Controls.Add(_lblBrand);

            int btnSide = Theme.Scale(this, 34);
            int btnY = (headerH - btnSide) / 2;

            _btnHeaderMinimize = new CalmButton();
            _btnHeaderMinimize.Style = ButtonStyle.Ghost;
            _btnHeaderMinimize.IconKind = ButtonIcon.Minimize;
            _btnHeaderMinimize.Text = string.Empty;
            _btnHeaderMinimize.Bounds = new Rectangle(w - padX - btnSide, btnY, btnSide, btnSide);
            _btnHeaderMinimize.Click += delegate { MinimizeToTray(false); };
            this.Controls.Add(_btnHeaderMinimize);

            _btnHeaderSettings = new CalmButton();
            _btnHeaderSettings.Style = ButtonStyle.Ghost;
            _btnHeaderSettings.IconKind = ButtonIcon.Settings;
            _btnHeaderSettings.Text = string.Empty;
            _btnHeaderSettings.Bounds = new Rectangle(_btnHeaderMinimize.Left - Theme.Scale(this, 4) - btnSide, btnY, btnSide, btnSide);
            _btnHeaderSettings.Click += delegate { OpenSettings(0); };
            this.Controls.Add(_btnHeaderSettings);

            _headerDivider = new Panel();
            _headerDivider.BackColor = Theme.BorderSubtle;
            _headerDivider.Bounds = new Rectangle(0, headerH, w, 1);
            this.Controls.Add(_headerDivider);
        }

        private Rectangle GetBodyBounds()
        {
            int top = Theme.Scale(this, 49);
            int footerH = Theme.Scale(this, 47);
            return new Rectangle(0, top, this.ClientSize.Width, this.ClientSize.Height - top - footerH);
        }

        private void BuildOnboardingPanel()
        {
            Rectangle body = GetBodyBounds();
            int padX = Theme.Scale(this, 24);
            int cardW = body.Width - (padX * 2);
            int cardH = Theme.Scale(this, 304);
            int cardY = Math.Max(Theme.Scale(this, 20), (body.Height - cardH) / 2 - Theme.Scale(this, 8));

            _panelOnboarding = new Panel();
            _panelOnboarding.BackColor = Theme.BgCanvas;
            _panelOnboarding.Bounds = body;
            _panelOnboarding.Visible = false;
            this.Controls.Add(_panelOnboarding);

            _cardOnboarding = new CalmCardPanel();
            _cardOnboarding.Bounds = new Rectangle(padX, cardY, cardW, cardH);
            _panelOnboarding.Controls.Add(_cardOnboarding);

            int innerPad = Theme.Scale(this, 22);
            int innerW = cardW - (innerPad * 2);
            int logoSz = Theme.Scale(this, 44);

            _onboardingShieldBmp = AppIcon.CreateShieldBitmap(logoSz, true, false);
            _picOnboardingLogo = new PictureBox();
            _picOnboardingLogo.BackColor = Theme.BgSurface;
            _picOnboardingLogo.SizeMode = PictureBoxSizeMode.CenterImage;
            _picOnboardingLogo.Image = _onboardingShieldBmp;
            _picOnboardingLogo.Bounds = new Rectangle((cardW - logoSz) / 2, Theme.Scale(this, 26), logoSz, logoSz);
            _cardOnboarding.Controls.Add(_picOnboardingLogo);

            _lblOnboardingTitle = new Label();
            _lblOnboardingTitle.AutoSize = false;
            _lblOnboardingTitle.UseMnemonic = false;
            _lblOnboardingTitle.BackColor = Theme.BgSurface;
            _lblOnboardingTitle.ForeColor = Theme.TextPrimary;
            _lblOnboardingTitle.Font = Theme.FontHero;
            _lblOnboardingTitle.TextAlign = ContentAlignment.MiddleCenter;
            _lblOnboardingTitle.Bounds = new Rectangle(innerPad, _picOnboardingLogo.Bottom + Theme.Scale(this, 14), innerW, Theme.Scale(this, 30));
            _cardOnboarding.Controls.Add(_lblOnboardingTitle);

            _lblOnboardingBody = new Label();
            _lblOnboardingBody.AutoSize = false;
            _lblOnboardingBody.UseMnemonic = false;
            _lblOnboardingBody.BackColor = Theme.BgSurface;
            _lblOnboardingBody.ForeColor = Theme.TextSecondary;
            _lblOnboardingBody.Font = Theme.FontBody;
            _lblOnboardingBody.TextAlign = ContentAlignment.TopCenter;
            _lblOnboardingBody.Bounds = new Rectangle(innerPad, _lblOnboardingTitle.Bottom + Theme.Scale(this, 8), innerW, Theme.Scale(this, 48));
            _cardOnboarding.Controls.Add(_lblOnboardingBody);

            _btnOnboardingStart = new CalmButton();
            _btnOnboardingStart.Style = ButtonStyle.Primary;
            _btnOnboardingStart.Font = Theme.FontPrimaryCta;
            _btnOnboardingStart.Bounds = new Rectangle(innerPad, _lblOnboardingBody.Bottom + Theme.Scale(this, 16), innerW, Theme.Scale(this, 44));
            _btnOnboardingStart.Click += delegate { RunAutoTuneFlow(true); };
            _cardOnboarding.Controls.Add(_btnOnboardingStart);

            _btnOnboardingSkip = new CalmButton();
            _btnOnboardingSkip.Style = ButtonStyle.Ghost;
            _btnOnboardingSkip.Font = Theme.FontBody;
            _btnOnboardingSkip.Bounds = new Rectangle(innerPad, _btnOnboardingStart.Bottom + Theme.Scale(this, 10), innerW, Theme.Scale(this, 34));
            _btnOnboardingSkip.Click += delegate
            {
                _settings.OnboardingCompleted = true;
                SettingsStore.Save(_settings);
                SetBodyState(BodyState.Home);
                RefreshVisualState();
            };
            _cardOnboarding.Controls.Add(_btnOnboardingSkip);
        }

        private void BuildHomePanel()
        {
            Rectangle body = GetBodyBounds();
            int padX = Theme.Scale(this, 24);
            int contentW = body.Width - (padX * 2);

            _panelHome = new Panel();
            _panelHome.BackColor = Theme.BgCanvas;
            _panelHome.Bounds = body;
            this.Controls.Add(_panelHome);

            // Top Status Block
            _statusPill = new StatusPillControl();
            _statusPill.Location = new Point((body.Width - Theme.Scale(this, 140)) / 2, Theme.Scale(this, 18));
            _panelHome.Controls.Add(_statusPill);

            _lblHomeHeading = new Label();
            _lblHomeHeading.AutoSize = false;
            _lblHomeHeading.UseMnemonic = false;
            _lblHomeHeading.BackColor = Theme.BgCanvas;
            _lblHomeHeading.ForeColor = Theme.TextPrimary;
            _lblHomeHeading.Font = Theme.FontHero;
            _lblHomeHeading.TextAlign = ContentAlignment.MiddleCenter;
            _lblHomeHeading.Bounds = new Rectangle(padX, Theme.Scale(this, 54), contentW, Theme.Scale(this, 30));
            _panelHome.Controls.Add(_lblHomeHeading);

            _lblHomeSub = new Label();
            _lblHomeSub.AutoSize = false;
            _lblHomeSub.UseMnemonic = false;
            _lblHomeSub.BackColor = Theme.BgCanvas;
            _lblHomeSub.ForeColor = Theme.TextSecondary;
            _lblHomeSub.Font = Theme.FontCaption;
            _lblHomeSub.TextAlign = ContentAlignment.MiddleCenter;
            _lblHomeSub.Bounds = new Rectangle(padX, Theme.Scale(this, 86), contentW, Theme.Scale(this, 20));
            _panelHome.Controls.Add(_lblHomeSub);

            _btnPrimaryAction = new CalmButton();
            _btnPrimaryAction.Style = ButtonStyle.Primary;
            _btnPrimaryAction.Font = Theme.FontPrimaryCta;
            _btnPrimaryAction.Bounds = new Rectangle(padX, Theme.Scale(this, 116), contentW, Theme.Scale(this, 44));
            _btnPrimaryAction.Click += delegate { TriggerToggleConnection(); };
            _panelHome.Controls.Add(_btnPrimaryAction);

            // Scope SegmentedControl
            _lblScopeTitle = new Label();
            _lblScopeTitle.AutoSize = false;
            _lblScopeTitle.UseMnemonic = false;
            _lblScopeTitle.BackColor = Theme.BgCanvas;
            _lblScopeTitle.ForeColor = Theme.TextSecondary;
            _lblScopeTitle.Font = Theme.FontCaption;
            _lblScopeTitle.Bounds = new Rectangle(padX, Theme.Scale(this, 176), contentW, Theme.Scale(this, 18));
            _panelHome.Controls.Add(_lblScopeTitle);

            _segScope = new SegmentedControl();
            _segScope.UseAccentActive = false;
            _segScope.Bounds = new Rectangle(padX, Theme.Scale(this, 198), contentW, Theme.Scale(this, 34));
            _segScope.SelectedIndexChanged += OnScopeSegmentChanged;
            _panelHome.Controls.Add(_segScope);

            // Calm Info Card (2 compact rows, opaque Theme.BgSurface labels)
            int cardY = Theme.Scale(this, 246);
            int cardH = Theme.Scale(this, 84);
            _cardInfo = new CalmCardPanel();
            _cardInfo.Bounds = new Rectangle(padX, cardY, contentW, cardH);
            _panelHome.Controls.Add(_cardInfo);

            int cardPadX = Theme.Scale(this, 14);
            int row1H = Theme.Scale(this, 26);
            int row1Y = Theme.Scale(this, 8);
            int keyW = Theme.Scale(this, 72);

            _lblInfoRow1Key = new Label();
            _lblInfoRow1Key.AutoSize = false;
            _lblInfoRow1Key.UseMnemonic = false;
            _lblInfoRow1Key.BackColor = Theme.BgSurface;
            _lblInfoRow1Key.ForeColor = Theme.TextSecondary;
            _lblInfoRow1Key.Font = Theme.FontCaption;
            _lblInfoRow1Key.TextAlign = ContentAlignment.MiddleLeft;
            _lblInfoRow1Key.Bounds = new Rectangle(cardPadX, row1Y, keyW, row1H);
            _cardInfo.Controls.Add(_lblInfoRow1Key);

            _lblInfoRow1Val = new Label();
            _lblInfoRow1Val.AutoSize = false;
            _lblInfoRow1Val.UseMnemonic = false;
            _lblInfoRow1Val.BackColor = Theme.BgSurface;
            _lblInfoRow1Val.ForeColor = Theme.TextPrimary;
            _lblInfoRow1Val.Font = Theme.FontCaption;
            _lblInfoRow1Val.TextAlign = ContentAlignment.MiddleRight;
            _lblInfoRow1Val.Bounds = new Rectangle(_lblInfoRow1Key.Right + Theme.Scale(this, 6), row1Y, contentW - (cardPadX * 2) - keyW - Theme.Scale(this, 6), row1H);
            _cardInfo.Controls.Add(_lblInfoRow1Val);

            _infoDivider = new Panel();
            _infoDivider.BackColor = Theme.BorderSubtle;
            _infoDivider.Bounds = new Rectangle(cardPadX, cardH / 2, contentW - (cardPadX * 2), 1);
            _cardInfo.Controls.Add(_infoDivider);

            int row2Y = (cardH / 2) + Theme.Scale(this, 7);
            int row2H = Theme.Scale(this, 28);
            int changeW = Theme.Scale(this, 80);

            _btnInfoChange = new CalmButton();
            _btnInfoChange.Style = ButtonStyle.Ghost;
            _btnInfoChange.Font = Theme.FontCaption;
            _btnInfoChange.Bounds = new Rectangle(contentW - cardPadX - changeW + Theme.Scale(this, 4), row2Y, changeW, row2H);
            _btnInfoChange.Click += delegate { OpenSettings(1); };
            _cardInfo.Controls.Add(_btnInfoChange);

            _lblInfoRow2Val = new Label();
            _lblInfoRow2Val.AutoSize = false;
            _lblInfoRow2Val.UseMnemonic = false;
            _lblInfoRow2Val.BackColor = Theme.BgSurface;
            _lblInfoRow2Val.ForeColor = Theme.TextSecondary;
            _lblInfoRow2Val.Font = Theme.FontCaption;
            _lblInfoRow2Val.TextAlign = ContentAlignment.MiddleLeft;
            _lblInfoRow2Val.Bounds = new Rectangle(cardPadX, row2Y, Math.Max(80, _btnInfoChange.Left - cardPadX - Theme.Scale(this, 6)), row2H);
            _cardInfo.Controls.Add(_lblInfoRow2Val);

            // Calm Recovery Row
            int recY = _cardInfo.Bottom + Theme.Scale(this, 14);
            int autoBtnW = Theme.Scale(this, 144);
            int autoBtnH = Theme.Scale(this, 32);

            _btnAutoTune = new CalmButton();
            _btnAutoTune.Style = ButtonStyle.Secondary;
            _btnAutoTune.Bounds = new Rectangle(padX + contentW - autoBtnW, recY, autoBtnW, autoBtnH);
            _btnAutoTune.Click += delegate { RunAutoTuneFlow(false); };
            _panelHome.Controls.Add(_btnAutoTune);

            _lblRecoveryPrompt = new Label();
            _lblRecoveryPrompt.AutoSize = false;
            _lblRecoveryPrompt.UseMnemonic = false;
            _lblRecoveryPrompt.BackColor = Theme.BgCanvas;
            _lblRecoveryPrompt.ForeColor = Theme.TextSecondary;
            _lblRecoveryPrompt.Font = Theme.FontCaption;
            _lblRecoveryPrompt.TextAlign = ContentAlignment.MiddleLeft;
            _lblRecoveryPrompt.Bounds = new Rectangle(padX, recY, Math.Max(100, _btnAutoTune.Left - padX - Theme.Scale(this, 8)), autoBtnH);
            _panelHome.Controls.Add(_lblRecoveryPrompt);

            // Subtle Update Banner (hidden unless newer release found)
            _btnUpdateBanner = new CalmButton();
            _btnUpdateBanner.Style = ButtonStyle.Ghost;
            _btnUpdateBanner.Font = Theme.FontCaption;
            _btnUpdateBanner.Visible = false;
            _btnUpdateBanner.Bounds = new Rectangle(padX, body.Height - Theme.Scale(this, 30), contentW, Theme.Scale(this, 26));
            _btnUpdateBanner.Click += delegate { OpenSettings(0); };
            _panelHome.Controls.Add(_btnUpdateBanner);
        }

        private void BuildAutoTunePanel()
        {
            Rectangle body = GetBodyBounds();
            int padX = Theme.Scale(this, 24);
            int cardW = body.Width - (padX * 2);
            int cardH = Theme.Scale(this, 224);
            int cardY = Math.Max(Theme.Scale(this, 24), (body.Height - cardH) / 2 - Theme.Scale(this, 10));

            _panelAutoTune = new Panel();
            _panelAutoTune.BackColor = Theme.BgCanvas;
            _panelAutoTune.Bounds = body;
            _panelAutoTune.Visible = false;
            this.Controls.Add(_panelAutoTune);

            _cardAutoTune = new CalmCardPanel();
            _cardAutoTune.Bounds = new Rectangle(padX, cardY, cardW, cardH);
            _panelAutoTune.Controls.Add(_cardAutoTune);

            int innerPad = Theme.Scale(this, 22);
            int innerW = cardW - (innerPad * 2);

            _lblTuneTitle = new Label();
            _lblTuneTitle.AutoSize = false;
            _lblTuneTitle.UseMnemonic = false;
            _lblTuneTitle.BackColor = Theme.BgSurface;
            _lblTuneTitle.ForeColor = Theme.TextPrimary;
            _lblTuneTitle.Font = Theme.FontTitle;
            _lblTuneTitle.TextAlign = ContentAlignment.MiddleCenter;
            _lblTuneTitle.Bounds = new Rectangle(innerPad, Theme.Scale(this, 28), innerW, Theme.Scale(this, 28));
            _cardAutoTune.Controls.Add(_lblTuneTitle);

            _lblTuneStep = new Label();
            _lblTuneStep.AutoSize = false;
            _lblTuneStep.UseMnemonic = false;
            _lblTuneStep.BackColor = Theme.BgSurface;
            _lblTuneStep.ForeColor = Theme.TextSecondary;
            _lblTuneStep.Font = Theme.FontBody;
            _lblTuneStep.TextAlign = ContentAlignment.MiddleCenter;
            _lblTuneStep.Bounds = new Rectangle(innerPad, _lblTuneTitle.Bottom + Theme.Scale(this, 10), innerW, Theme.Scale(this, 38));
            _cardAutoTune.Controls.Add(_lblTuneStep);

            _pbAutoTune = new CalmProgressBar();
            _pbAutoTune.BarThickness = 6;
            _pbAutoTune.Value = 0;
            _pbAutoTune.Bounds = new Rectangle(innerPad, _lblTuneStep.Bottom + Theme.Scale(this, 14), innerW, Theme.Scale(this, 14));
            _cardAutoTune.Controls.Add(_pbAutoTune);

            int cancelW = Theme.Scale(this, 132);
            _btnCancelTune = new CalmButton();
            _btnCancelTune.Style = ButtonStyle.Secondary;
            _btnCancelTune.Bounds = new Rectangle((cardW - cancelW) / 2, _pbAutoTune.Bottom + Theme.Scale(this, 24), cancelW, Theme.Scale(this, 36));
            _btnCancelTune.Click += OnCancelAutoTuneClick;
            _cardAutoTune.Controls.Add(_btnCancelTune);
        }

        private void BuildErrorPanel()
        {
            Rectangle body = GetBodyBounds();
            int padX = Theme.Scale(this, 24);
            int cardW = body.Width - (padX * 2);
            int cardH = Theme.Scale(this, 272);
            int cardY = Math.Max(Theme.Scale(this, 20), (body.Height - cardH) / 2 - Theme.Scale(this, 8));

            _panelError = new Panel();
            _panelError.BackColor = Theme.BgCanvas;
            _panelError.Bounds = body;
            _panelError.Visible = false;
            this.Controls.Add(_panelError);

            _cardError = new CalmCardPanel();
            _cardError.BackColor = Theme.DangerSoftBg;
            _cardError.BorderColor = Theme.Danger;
            _cardError.CornerRadius = 10;
            _cardError.Bounds = new Rectangle(padX, cardY, cardW, cardH);
            _panelError.Controls.Add(_cardError);

            int innerPad = Theme.Scale(this, 20);
            int innerW = cardW - (innerPad * 2);

            _lblErrTitle = new Label();
            _lblErrTitle.AutoSize = false;
            _lblErrTitle.UseMnemonic = false;
            _lblErrTitle.BackColor = Theme.DangerSoftBg;
            _lblErrTitle.ForeColor = Theme.TextPrimary;
            _lblErrTitle.Font = Theme.FontTitle;
            _lblErrTitle.Bounds = new Rectangle(innerPad, Theme.Scale(this, 20), innerW, Theme.Scale(this, 44));
            _cardError.Controls.Add(_lblErrTitle);

            _lblErrBody = new Label();
            _lblErrBody.AutoSize = false;
            _lblErrBody.UseMnemonic = false;
            _lblErrBody.BackColor = Theme.DangerSoftBg;
            _lblErrBody.ForeColor = Theme.TextSecondary;
            _lblErrBody.Font = Theme.FontBody;
            _lblErrBody.Bounds = new Rectangle(innerPad, _lblErrTitle.Bottom + Theme.Scale(this, 6), innerW, Theme.Scale(this, 90));
            _cardError.Controls.Add(_lblErrBody);

            int gap = Theme.Scale(this, 8);
            int row1Y = _lblErrBody.Bottom + Theme.Scale(this, 12);
            int row1H = Theme.Scale(this, 36);
            int halfW = (innerW - gap) / 2;

            _btnErrExclusion = new CalmButton();
            _btnErrExclusion.Style = ButtonStyle.Primary;
            _btnErrExclusion.Font = Theme.FontSection;
            _btnErrExclusion.Bounds = new Rectangle(innerPad, row1Y, halfW, row1H);
            _btnErrExclusion.Click += delegate { ExclusionGuideDialog.ShowGuide(this); };
            _cardError.Controls.Add(_btnErrExclusion);

            _btnErrRetry = new CalmButton();
            _btnErrRetry.Style = ButtonStyle.Secondary;
            _btnErrRetry.Font = Theme.FontSection;
            _btnErrRetry.Bounds = new Rectangle(_btnErrExclusion.Right + gap, row1Y, innerW - halfW - gap, row1H);
            _btnErrRetry.Click += delegate { RetryFromErrorCard(); };
            _cardError.Controls.Add(_btnErrRetry);

            int row2Y = row1Y + row1H + Theme.Scale(this, 10);
            int row2H = Theme.Scale(this, 34);

            _btnErrReset = new CalmButton();
            _btnErrReset.Style = ButtonStyle.Secondary;
            _btnErrReset.Bounds = new Rectangle(innerPad, row2Y, halfW, row2H);
            _btnErrReset.Click += delegate { TriggerNetworkReset(); };
            _cardError.Controls.Add(_btnErrReset);

            _btnErrDismiss = new CalmButton();
            _btnErrDismiss.Style = ButtonStyle.Ghost;
            _btnErrDismiss.Bounds = new Rectangle(_btnErrReset.Right + gap, row2Y, innerW - halfW - gap, row2H);
            _btnErrDismiss.Click += delegate
            {
                SetBodyState(_settings.OnboardingCompleted ? BodyState.Home : BodyState.Onboarding);
                RefreshVisualState();
            };
            _cardError.Controls.Add(_btnErrDismiss);
        }

        private void BuildFooter()
        {
            int w = this.ClientSize.Width;
            int h = this.ClientSize.Height;
            int footerH = Theme.Scale(this, 47);
            int footerTop = h - footerH;
            int padX = Theme.Scale(this, 20);
            int btnH = Theme.Scale(this, 32);
            int btnY = footerTop + (footerH - btnH) / 2;

            _footerDivider = new Panel();
            _footerDivider.BackColor = Theme.BorderSubtle;
            _footerDivider.Bounds = new Rectangle(0, footerTop, w, 1);
            this.Controls.Add(_footerDivider);

            _btnFooterTroubleshoot = new CalmButton();
            _btnFooterTroubleshoot.Style = ButtonStyle.Ghost;
            _btnFooterTroubleshoot.Font = Theme.FontCaption;
            _btnFooterTroubleshoot.Bounds = new Rectangle(padX - Theme.Scale(this, 6), btnY, Theme.Scale(this, 128), btnH);
            _btnFooterTroubleshoot.Click += delegate { OpenDiagnostics(0); };
            this.Controls.Add(_btnFooterTroubleshoot);

            int resetW = Theme.Scale(this, 118);
            _btnFooterReset = new CalmButton();
            _btnFooterReset.Style = ButtonStyle.Ghost;
            _btnFooterReset.Font = Theme.FontCaption;
            _btnFooterReset.Bounds = new Rectangle(w - padX - resetW + Theme.Scale(this, 6), btnY, resetW, btnH);
            _btnFooterReset.Click += delegate { TriggerNetworkReset(); };
            this.Controls.Add(_btnFooterReset);
        }

        private void BuildTrayIcon()
        {
            _trayMenu = new ContextMenuStrip();
            _trayMenu.Renderer = new CalmToolStripRenderer();
            _trayMenu.ShowImageMargin = false;
            _trayMenu.Font = Theme.FontBody;
            _trayMenu.BackColor = Theme.BgSurface;
            _trayMenu.ForeColor = Theme.TextPrimary;

            _miTrayHeader = new ToolStripMenuItem();
            _miTrayHeader.Enabled = false;
            _trayMenu.Items.Add(_miTrayHeader);

            _trayMenu.Items.Add(new ToolStripSeparator());

            _miTrayOpen = new ToolStripMenuItem();
            _miTrayOpen.Font = Theme.FontSection;
            _miTrayOpen.Click += delegate { ShowFromTray(); };
            _trayMenu.Items.Add(_miTrayOpen);

            _miTrayToggle = new ToolStripMenuItem();
            _miTrayToggle.Click += delegate { TriggerToggleConnection(); };
            _trayMenu.Items.Add(_miTrayToggle);

            _miTrayAutoTune = new ToolStripMenuItem();
            _miTrayAutoTune.Click += delegate
            {
                ShowFromTray();
                RunAutoTuneFlow(false);
            };
            _trayMenu.Items.Add(_miTrayAutoTune);

            _miTrayScope = new ToolStripMenuItem();
            _miTrayScopeAll = new ToolStripMenuItem();
            _miTrayScopeAll.Click += delegate { SetScopeFromTray(SettingsStore.ScopeAll); };
            _miTrayScopeGames = new ToolStripMenuItem();
            _miTrayScopeGames.Click += delegate { SetScopeFromTray(SettingsStore.ScopeDiscordRoblox); };
            _miTrayScopeCustom = new ToolStripMenuItem();
            _miTrayScopeCustom.Click += delegate { SetScopeFromTray(SettingsStore.ScopeCustom); };
            _miTrayScope.DropDownItems.Add(_miTrayScopeAll);
            _miTrayScope.DropDownItems.Add(_miTrayScopeGames);
            _miTrayScope.DropDownItems.Add(_miTrayScopeCustom);
            _trayMenu.Items.Add(_miTrayScope);

            _miTrayReset = new ToolStripMenuItem();
            _miTrayReset.Click += delegate
            {
                ShowFromTray();
                TriggerNetworkReset();
            };
            _trayMenu.Items.Add(_miTrayReset);

            _trayMenu.Items.Add(new ToolStripSeparator());

            _miTrayExit = new ToolStripMenuItem();
            _miTrayExit.Tag = "danger";
            _miTrayExit.Click += delegate
            {
                _isExiting = true;
                this.Close();
            };
            _trayMenu.Items.Add(_miTrayExit);

            _notifyIcon = new NotifyIcon();
            _notifyIcon.ContextMenuStrip = _trayMenu;
            _notifyIcon.Visible = true;
            _notifyIcon.DoubleClick += delegate { ShowFromTray(); };
            _notifyIcon.MouseClick += delegate(object s, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Left)
                {
                    ShowFromTray();
                }
            };

            UpdateTrayVisuals();
        }

        private void ApplyLocalization()
        {
            bool en = L.IsEnglish;
            this.Text = L.T("v2.app.title", "SandDPI");
            _lblBrand.Text = L.T("v2.app.title", "SandDPI");

            _toolTip.SetToolTip(_btnHeaderSettings, L.T("v2.home.settings", "Ayarlar"));
            _toolTip.SetToolTip(_btnHeaderMinimize, en ? "Minimize to Tray" : "Tepsiye Al");

            // Onboarding
            _lblOnboardingTitle.Text = L.T("v2.onboarding.title", "İlk kurulum (yaklaşık 10 saniye)");
            _lblOnboardingBody.Text = en
                ? "Let's automatically find and connect with the best setting for your ISP without slowing your speed."
                : "İnternet sağlayıcına uygun, hızını düşürmeyen en iyi ayarı otomatik bulup bağlanalım.";
            _btnOnboardingStart.Text = L.T("v2.onboarding.primary_btn", "Otomatik Kur ve Bağlan");
            _btnOnboardingSkip.Text = L.T("v2.onboarding.skip_btn", "Atla, varsayılanla devam et");

            // Home
            _lblScopeTitle.Text = L.T("v2.home.scope_label", "Kapsam");
            _suppressScopeEvents = true;
            try
            {
                _segScope.SetItems(new string[]
                {
                    L.T("v2.home.scope_all", "Tüm siteler"),
                    L.T("v2.home.scope_discord_roblox", "Discord ve Roblox"),
                    L.T("v2.home.scope_custom", "Özel liste")
                }, ScopeIdToIndex(_settings.ScopeId));
            }
            finally
            {
                _suppressScopeEvents = false;
            }

            _lblInfoRow1Key.Text = en ? "Status" : "Durum";
            _btnInfoChange.Text = L.T("v2.home.change", "Değiştir");
            AlignInfoChangeButton();
            _btnAutoTune.Text = L.T("v2.home.autotune", "Otomatik Ayarla");

            // Auto-Tune
            _lblTuneTitle.Text = en ? "Finding the best setting..." : "En uygun ayar aranıyor...";
            _btnCancelTune.Text = L.T("v2.action.cancel", "İptal");

            // Error Card buttons
            _btnErrExclusion.Text = L.T("v2.err.open_exclusion_guide", "İstisna Rehberini Aç");
            _btnErrRetry.Text = L.T("v2.err.try_again", "Tekrar Dene");
            _btnErrReset.Text = L.T("v2.home.reset_network", "Ağı Sıfırla");
            _btnErrDismiss.Text = L.T("v2.action.back", "Geri");

            // Footer
            _btnFooterTroubleshoot.Text = L.T("v2.home.troubleshoot", "Sorun Gider");
            _btnFooterReset.Text = L.T("v2.home.reset_network", "Ağı Sıfırla");

            // Tray Menu
            _miTrayOpen.Text = en ? "Open Window" : "Pencereyi Aç";
            _miTrayAutoTune.Text = L.T("v2.tray.autotune", "Otomatik Ayarla");
            _miTrayScope.Text = L.T("v2.home.scope_label", "Kapsam");
            _miTrayScopeAll.Text = L.T("v2.home.scope_all", "Tüm siteler");
            _miTrayScopeGames.Text = L.T("v2.home.scope_discord_roblox", "Discord ve Roblox");
            _miTrayScopeCustom.Text = L.T("v2.home.scope_custom", "Özel liste");
            _miTrayReset.Text = en ? "Reset / Repair Connection" : "Bağlantıyı Sıfırla / Onar";
            _miTrayExit.Text = L.T("v2.tray.exit", "Çıkış");

            if (_miniOverlay != null && !_miniOverlay.IsDisposed)
            {
                _miniOverlay.StoppedText = en ? "Off" : "Kapalı";
            }

            if (_pendingUpdate != null && _pendingUpdate.HasUpdate && !string.IsNullOrEmpty(_pendingUpdate.LatestVersion))
            {
                _btnUpdateBanner.Text = en
                    ? string.Format("Update available: v{0} — Open Settings", _pendingUpdate.LatestVersion)
                    : string.Format("Yeni sürüm mevcut: v{0} — Güncelle", _pendingUpdate.LatestVersion);
            }

            RefreshVisualState();
        }

        private void AlignInfoChangeButton()
        {
            if (_btnInfoChange == null || _lblInfoRow1Val == null || _lblInfoRow2Val == null || _cardInfo == null)
            {
                return;
            }

            Size textSz = TextRenderer.MeasureText(
                _btnInfoChange.Text ?? string.Empty,
                _btnInfoChange.Font ?? Theme.FontCaption,
                new Size(int.MaxValue, _btnInfoChange.Height),
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            int sidePad = Theme.Scale(this, 11);
            int btnW = textSz.Width + (sidePad * 2);
            int desiredLeft = _lblInfoRow1Val.Right - btnW + sidePad;
            int maxRight = _cardInfo.Width - Theme.Scale(this, 3);
            if (desiredLeft + btnW > maxRight)
            {
                desiredLeft = maxRight - btnW;
            }

            _btnInfoChange.Bounds = new Rectangle(desiredLeft, _btnInfoChange.Top, btnW, _btnInfoChange.Height);

            int cardPadX = Theme.Scale(this, 14);
            _lblInfoRow2Val.Width = Math.Max(80, _btnInfoChange.Left - cardPadX - Theme.Scale(this, 6));
        }

        private void SetBodyState(BodyState state)
        {
            _bodyState = state;
            _panelOnboarding.Visible = (state == BodyState.Onboarding);
            _panelHome.Visible = (state == BodyState.Home);
            _panelAutoTune.Visible = (state == BodyState.AutoTuning);
            _panelError.Visible = (state == BodyState.Error);

            if (state == BodyState.Error)
            {
                LayoutErrorCardButtons();
            }
        }

        private void LayoutErrorCardButtons()
        {
            _lblErrTitle.Text = _errorTitle;
            _lblErrBody.Text = _errorBody;

            int innerPad = Theme.Scale(this, 20);
            int innerW = _cardError.Width - (innerPad * 2);
            int gap = Theme.Scale(this, 8);
            int row1Y = _lblErrBody.Bottom + Theme.Scale(this, 12);
            int row1H = Theme.Scale(this, 36);

            if (_errorIsDriverMissing)
            {
                int halfW = (innerW - gap) / 2;
                _btnErrExclusion.Visible = true;
                _btnErrExclusion.Style = ButtonStyle.Primary;
                _btnErrExclusion.Bounds = new Rectangle(innerPad, row1Y, halfW, row1H);
                _btnErrRetry.Style = ButtonStyle.Secondary;
                _btnErrRetry.Bounds = new Rectangle(_btnErrExclusion.Right + gap, row1Y, innerW - halfW - gap, row1H);
            }
            else
            {
                _btnErrExclusion.Visible = false;
                _btnErrRetry.Style = ButtonStyle.Primary;
                _btnErrRetry.Bounds = new Rectangle(innerPad, row1Y, innerW, row1H);
            }
        }

        private void RefreshVisualState()
        {
            bool running = _controller.IsRunning;
            bool busy = _controller.IsBusy;
            bool en = L.IsEnglish;

            // Update Status Pill
            if (busy && _bodyState == BodyState.Home)
            {
                _statusPill.SetState(StatusPillMode.Busy, running
                    ? L.T("v2.action.disconnecting", "Bağlantı kesiliyor...")
                    : L.T("v2.action.connecting", "Bağlanıyor..."));
            }
            else if (running)
            {
                string pillText = _lastPingMs > 0
                    ? string.Format("{0} • {1} ms", L.T("v2.home.status_on", "Bağlı"), _lastPingMs)
                    : L.T("v2.home.status_on", "Bağlı");
                _statusPill.SetState(StatusPillMode.Connected, pillText);
            }
            else
            {
                _statusPill.SetState(StatusPillMode.Idle, en ? "Ready" : "Hazır");
            }
            _statusPill.Location = new Point((_panelHome.Width - _statusPill.Width) / 2, Theme.Scale(this, 18));

            // Status headings & CTA
            if (running)
            {
                _lblHomeHeading.Font = Theme.FontTitle;
                _lblHomeHeading.Text = L.T("v2.home.sub_on", "Engelli sitelere erişim açık");
                _lblHomeSub.Text = L.T("v2.home.refresh_tip", "Açık sayfalar açılmazsa tarayıcıyı yenile.");
                _btnPrimaryAction.Style = ButtonStyle.DangerSubtle;
                _btnPrimaryAction.Text = busy
                    ? L.T("v2.action.disconnecting", "Bağlantı kesiliyor...")
                    : L.T("v2.action.disconnect", "Bağlantıyı Kes");
            }
            else
            {
                _lblHomeHeading.Font = Theme.FontHero;
                _lblHomeHeading.Text = L.T("v2.home.status_off", "Bağlantı kapalı");
                _lblHomeSub.Text = L.T("v2.home.reassurance", "Banka ve e-Devlet siteleri hariç");
                _btnPrimaryAction.Style = ButtonStyle.Primary;
                _btnPrimaryAction.Text = busy
                    ? L.T("v2.action.connecting", "Bağlanıyor...")
                    : L.T("v2.action.connect", "Bağlan");
            }

            _btnPrimaryAction.Enabled = !busy;
            _btnAutoTune.Enabled = !busy;
            _segScope.Enabled = !busy;
            _btnFooterReset.Enabled = !busy;

            // Calm Info Card
            if (running)
            {
                _lblInfoRow1Val.ForeColor = Theme.AccentPrimary;
                _lblInfoRow1Val.Text = en
                    ? "Protection active • Bank & Gov exempt"
                    : "Koruma aktif • Banka & e-Devlet muaf";
            }
            else
            {
                _lblInfoRow1Val.ForeColor = Theme.TextPrimary;
                _lblInfoRow1Val.Text = en ? "Ready" : "Hazır";
            }

            _lblInfoRow2Val.Text = BuildActiveModeDnsSummary();

            // Recovery row prompt
            _lblRecoveryPrompt.Text = running
                ? (en ? "Still can't open a site?" : "Hâlâ açılmayan site var mı?")
                : (en ? "Sites not opening?" : "Siteler açılmıyor mu?");

            // Scope selection sync
            _suppressScopeEvents = true;
            try
            {
                int targetScopeIdx = ScopeIdToIndex(_settings.ScopeId);
                if (_segScope.SelectedIndex != targetScopeIdx)
                {
                    _segScope.SelectedIndex = targetScopeIdx;
                }
            }
            finally
            {
                _suppressScopeEvents = false;
            }

            UpdateTrayVisuals();
            UpdateMiniOverlayStatus();
            UpdatePingTimerState();
        }

        private string BuildActiveModeDnsSummary()
        {
            bool en = L.IsEnglish;
            if (string.Equals(_settings.ModeId, SettingsStore.ModeBalanced, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(_settings.DnsId, SettingsStore.DnsAuto, StringComparison.OrdinalIgnoreCase))
            {
                return en ? "Automatic setting active" : "Otomatik ayar aktif";
            }

            string modeLabel = GetModeLabel(_settings.ModeId);
            string dnsLabel = GetShortDnsLabel(_settings.DnsId);
            return string.Format("{0} • {1}", modeLabel, dnsLabel);
        }

        private static string GetModeLabel(string modeId)
        {
            switch (modeId)
            {
                case SettingsStore.ModeLight:
                    return L.T("v2.mode.light", "Hafif");
                case SettingsStore.ModeClassic:
                    return L.T("v2.mode.classic", "Klasik");
                case SettingsStore.ModeSuperonline:
                    return L.T("v2.mode.superonline", "Tam Güç (Superonline)");
                case SettingsStore.ModeCustom:
                    return L.T("v2.mode.custom", "Özel");
                case SettingsStore.ModeBalanced:
                default:
                    return L.IsEnglish ? "Balanced" : "Dengeli";
            }
        }

        private string GetShortDnsLabel(string dnsId)
        {
            bool en = L.IsEnglish;
            switch (dnsId)
            {
                case SettingsStore.DnsCloudflareUdp:
                    return "Cloudflare";
                case SettingsStore.DnsCloudflareDoh:
                    return "Cloudflare DoH";
                case SettingsStore.DnsAdguardDoh:
                    return "AdGuard DoH";
                case SettingsStore.DnsGoogleDoh:
                    return "Google DoH";
                case SettingsStore.DnsOpenDns5353:
                    return "OpenDNS 5353";
                case SettingsStore.DnsAdguard5353:
                    return "AdGuard 5353";
                case SettingsStore.DnsCustom:
                    return string.IsNullOrEmpty(_settings.CustomDnsEndpoint)
                        ? (en ? "Custom DNS" : "Özel DNS")
                        : _settings.CustomDnsEndpoint;
                case SettingsStore.DnsAuto:
                default:
                    return en ? "Auto DNS" : "Otomatik DNS";
            }
        }

        private void UpdateTrayVisuals()
        {
            if (_notifyIcon == null)
            {
                return;
            }

            bool running = _controller.IsRunning;
            bool busy = _controller.IsBusy;
            bool en = L.IsEnglish;

            Icon nextIcon = AppIcon.CreateTrayIcon(running, busy);
            Icon prevIcon = _currentTrayIcon;
            _currentTrayIcon = nextIcon;
            _notifyIcon.Icon = nextIcon;
            if (prevIcon != null)
            {
                try { prevIcon.Dispose(); } catch { }
            }

            string statusLine;
            if (busy)
            {
                statusLine = en ? "SandDPI — Working..." : "SandDPI — İşlemde...";
            }
            else if (running)
            {
                statusLine = _lastPingMs > 0
                    ? string.Format("SandDPI — {0} ({1} ms)", L.T("v2.home.status_on", "Bağlı"), _lastPingMs)
                    : string.Format("SandDPI — {0}", L.T("v2.home.status_on", "Bağlı"));
            }
            else
            {
                statusLine = en ? "SandDPI — Off" : "SandDPI — Kapalı";
            }

            _notifyIcon.Text = statusLine.Length > 63 ? statusLine.Substring(0, 63) : statusLine;
            _miTrayHeader.Text = statusLine;
            _miTrayToggle.Text = running
                ? L.T("v2.tray.disconnect", "Bağlantıyı Kes")
                : L.T("v2.tray.connect", "Bağlan");
            _miTrayToggle.Enabled = !busy;
            _miTrayAutoTune.Enabled = !busy;
            _miTrayReset.Enabled = !busy;

            _miTrayScopeAll.Checked = string.Equals(_settings.ScopeId, SettingsStore.ScopeAll, StringComparison.OrdinalIgnoreCase);
            _miTrayScopeGames.Checked = string.Equals(_settings.ScopeId, SettingsStore.ScopeDiscordRoblox, StringComparison.OrdinalIgnoreCase);
            _miTrayScopeCustom.Checked = string.Equals(_settings.ScopeId, SettingsStore.ScopeCustom, StringComparison.OrdinalIgnoreCase);
        }

        private void StartBackgroundStartupTasks()
        {
            Task cleanupTask = Task.Run(delegate
            {
                try
                {
                    NetworkTools.RunStartupHealthCleanup();
                }
                catch
                {
                }
            });
            ObserveTaskExceptions(cleanupTask);

            _updateCheckTimer.Start();

            if (_startMinimized && _settings.OnboardingCompleted)
            {
                StartEngineAsync();
            }
        }

        private async void OnUpdateCheckTimerTick(object sender, EventArgs e)
        {
            _updateCheckTimer.Stop();
            try
            {
                UpdateCheckResult res = await Task.Run(delegate
                {
                    return NetworkTools.CheckGitHubUpdate();
                });

                if (this.IsDisposed || res == null || !res.HasUpdate || string.IsNullOrEmpty(res.LatestVersion))
                {
                    return;
                }

                _pendingUpdate = res;
                bool en = L.IsEnglish;
                _btnUpdateBanner.Text = en
                    ? string.Format("Update available: v{0} — Open Settings", res.LatestVersion)
                    : string.Format("Yeni sürüm mevcut: v{0} — Güncelle", res.LatestVersion);
                _btnUpdateBanner.Visible = true;
            }
            catch
            {
            }
        }

        private void TriggerToggleConnection()
        {
            if (_controller.IsBusy || _isShuttingDown)
            {
                return;
            }

            if (_controller.IsRunning)
            {
                StopEngineAsync();
            }
            else
            {
                if (!_settings.OnboardingCompleted)
                {
                    _settings.OnboardingCompleted = true;
                    SettingsStore.Save(_settings);
                    SetBodyState(BodyState.Home);
                }
                StartEngineAsync();
            }
        }

        private async void StartEngineAsync()
        {
            if (_isShuttingDown)
            {
                return;
            }

            _lastPingMs = 0;
            RefreshVisualState();

            try
            {
                EngineStartResult res = await _controller.StartAsync(_settings, _lifeCts.Token);
                if (this.IsDisposed)
                {
                    return;
                }

                if (res == null || !res.Success)
                {
                    bool driverMissing = res != null && res.DriverMissing;
                    string title = driverMissing
                        ? L.T("v2.err.driver_title", "Windows Güvenliği sürücüyü engellemiş olabilir")
                        : L.T("v2.err.start_failed_title", "Bağlantı başlatılamadı");

                    string body = (res != null && !string.IsNullOrEmpty(res.ErrorMessage))
                        ? res.ErrorMessage
                        : L.T("dlg.engine.unknown_err", "Bilinmeyen başlatma hatası.");

                    if (res != null && res.ConflictWarnings != null && res.ConflictWarnings.Count > 0)
                    {
                        body = body + Environment.NewLine + Environment.NewLine +
                               L.T("v2.err.conflict_title", "Çakışan yazılım algılandı") + ": " +
                               string.Join(", ", res.ConflictWarnings.ToArray());
                    }

                    ShowErrorCard(driverMissing, title, body);
                    return;
                }

                SetBodyState(BodyState.Home);
                RefreshVisualState();
                TriggerSinglePingPoll();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!this.IsDisposed)
                {
                    ShowErrorCard(
                        false,
                        L.T("v2.err.start_failed_title", "Bağlantı başlatılamadı"),
                        ErrorLogger.SanitizeText(ex.Message));
                }
            }
        }

        private async void StopEngineAsync()
        {
            RefreshVisualState();
            try
            {
                await _controller.StopAsync(true);
            }
            catch
            {
            }

            if (!this.IsDisposed)
            {
                _lastPingMs = 0;
                RefreshVisualState();
            }
        }

        private async void RestartEngineIfRunningAsync()
        {
            if (!_controller.IsRunning || _controller.IsBusy || _isShuttingDown)
            {
                return;
            }

            _lastPingMs = 0;
            RefreshVisualState();
            try
            {
                EngineStartResult res = await _controller.RestartAsync(_settings, _lifeCts.Token);
                if (this.IsDisposed)
                {
                    return;
                }
                if (res == null || !res.Success)
                {
                    ShowErrorCard(
                        res != null && res.DriverMissing,
                        (res != null && res.DriverMissing)
                            ? L.T("v2.err.driver_title", "Windows Güvenliği sürücüyü engellemiş olabilir")
                            : L.T("v2.err.start_failed_title", "Bağlantı başlatılamadı"),
                        (res != null && !string.IsNullOrEmpty(res.ErrorMessage))
                            ? res.ErrorMessage
                            : L.T("dlg.engine.unknown_err", "Bilinmeyen başlatma hatası."));
                    return;
                }
                RefreshVisualState();
                TriggerSinglePingPoll();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!this.IsDisposed)
                {
                    ShowErrorCard(false, L.T("v2.err.start_failed_title", "Bağlantı başlatılamadı"), ErrorLogger.SanitizeText(ex.Message));
                }
            }
        }

        private void ShowErrorCard(bool driverMissing, string title, string body)
        {
            _errorIsDriverMissing = driverMissing;
            _errorTitle = title ?? L.T("v2.err.start_failed_title", "Bağlantı başlatılamadı");
            _errorBody = body ?? string.Empty;
            SetBodyState(BodyState.Error);
            RefreshVisualState();
        }

        private void RetryFromErrorCard()
        {
            SetBodyState(BodyState.Home);
            StartEngineAsync();
        }

        private async void RunAutoTuneFlow(bool fromOnboarding)
        {
            if (_controller.IsBusy || _isShuttingDown)
            {
                return;
            }

            CancelActiveAutoTuneCts();
            _autoTuneCts = CancellationTokenSource.CreateLinkedTokenSource(_lifeCts.Token);

            _lblTuneStep.Text = L.T("v2.onboarding.running", "Bağlantınız test ediliyor...");
            _pbAutoTune.Value = 0;
            _pbAutoTune.Indeterminate = true;
            _btnCancelTune.Enabled = true;
            SetBodyState(BodyState.AutoTuning);
            UpdateTrayVisuals();

            try
            {
                StrategyFinderResult res = await _controller.RunAutoTuneAsync(
                    _settings,
                    delegate(string stepLabel, int pct)
                    {
                        if (!this.IsDisposed && this.IsHandleCreated)
                        {
                            try
                            {
                                this.BeginInvoke((MethodInvoker)delegate
                                {
                                    if (!this.IsDisposed && _bodyState == BodyState.AutoTuning)
                                    {
                                        if (!string.IsNullOrEmpty(stepLabel))
                                        {
                                            _lblTuneStep.Text = stepLabel;
                                        }
                                        _pbAutoTune.Indeterminate = (pct <= 5);
                                        _pbAutoTune.Value = Math.Max(0, Math.Min(100, pct));
                                    }
                                });
                            }
                            catch
                            {
                            }
                        }
                    },
                    _autoTuneCts.Token);

                if (this.IsDisposed)
                {
                    return;
                }

                _pbAutoTune.Indeterminate = false;

                if (res == null || res.Cancelled)
                {
                    SetBodyState(_settings.OnboardingCompleted ? BodyState.Home : BodyState.Onboarding);
                    RefreshVisualState();
                    return;
                }

                if (res.IsOffline)
                {
                    SetBodyState(_settings.OnboardingCompleted ? BodyState.Home : BodyState.Onboarding);
                    RefreshVisualState();
                    DarkDialog.ShowWarning(
                        this,
                        L.T("v2.home.autotune", "Otomatik Ayarla"),
                        L.T("v2.onboarding.offline", "İnternet bağlantısı algılanamadı. Bağlantınızı kontrol edip tekrar deneyin."),
                        L.T("v2.action.ok", "Tamam"));
                    return;
                }

                if (res.IsCaptivePortal)
                {
                    SetBodyState(_settings.OnboardingCompleted ? BodyState.Home : BodyState.Onboarding);
                    RefreshVisualState();
                    DarkDialog.ShowWarning(
                        this,
                        L.T("v2.home.autotune", "Otomatik Ayarla"),
                        L.IsEnglish
                            ? "Please sign in via the Wi-Fi login screen first, then try again."
                            : "Önce Wi-Fi giriş ekranından internete bağlan, ardından tekrar dene.",
                        L.T("v2.action.ok", "Tamam"));
                    return;
                }

                if (res.AlreadyUnblocked)
                {
                    _settings.OnboardingCompleted = true;
                    SettingsStore.Save(_settings);
                    SetBodyState(BodyState.Home);
                    RefreshVisualState();

                    bool connectAnyway = DarkDialog.ShowConfirm(
                        this,
                        L.T("v2.home.autotune", "Otomatik Ayarla"),
                        L.IsEnglish
                            ? "No block detected on your network — do you still want to connect?"
                            : "Ağında engel görünmüyor — yine de bağlanmak ister misin?",
                        L.T("v2.action.connect", "Bağlan"),
                        L.T("v2.action.close", "Kapat"),
                        false);
                    if (connectAnyway)
                    {
                        StartEngineAsync();
                    }
                    return;
                }

                if (res.Success || res.IsPartialSuccess)
                {
                    _settings.OnboardingCompleted = true;
                    SettingsStore.Save(_settings);
                    SetBodyState(BodyState.Home);
                    RefreshVisualState();

                    if (_settingsForm != null && !_settingsForm.IsDisposed)
                    {
                        _settingsForm.RefreshFromSettings();
                    }

                    if (res.IsPartialSuccess)
                    {
                        string partialMsg = !string.IsNullOrEmpty(res.Details)
                            ? (L.T("v2.onboarding.partial", "Kısmi erişim sağlandı.") + "\n\n" + res.Details)
                            : L.T("v2.onboarding.partial", "Kısmi erişim sağlandı.");
                        DarkDialog.ShowInfo(
                            this,
                            L.T("v2.home.autotune", "Otomatik Ayarla"),
                            partialMsg,
                            L.T("v2.action.ok", "Tamam"));
                    }

                    TriggerSinglePingPoll();
                    return;
                }

                // Failed to find working strategy
                if (fromOnboarding)
                {
                    _settings.OnboardingCompleted = true;
                    SettingsStore.Save(_settings);
                }

                string failDetails = !string.IsNullOrEmpty(res.Details)
                    ? res.Details
                    : L.T("v2.onboarding.failed", "Otomatik kurulum çalışan bir ayar bulamadı.");
                ShowErrorCard(
                    true,
                    L.T("v2.home.autotune", "Otomatik Ayarla"),
                    failDetails);
            }
            catch (OperationCanceledException)
            {
                if (!this.IsDisposed)
                {
                    _pbAutoTune.Indeterminate = false;
                    SetBodyState(_settings.OnboardingCompleted ? BodyState.Home : BodyState.Onboarding);
                    RefreshVisualState();
                }
            }
            catch (Exception ex)
            {
                if (!this.IsDisposed)
                {
                    _pbAutoTune.Indeterminate = false;
                    ShowErrorCard(false, L.T("v2.home.autotune", "Otomatik Ayarla"), ErrorLogger.SanitizeText(ex.Message));
                }
            }
            finally
            {
                CancelActiveAutoTuneCts();
            }
        }

        private void OnCancelAutoTuneClick(object sender, EventArgs e)
        {
            _btnCancelTune.Enabled = false;
            _lblTuneStep.Text = L.T("wizard.summary_stopping", "Tarama kullanıcı isteğiyle durduruluyor...");
            if (_autoTuneCts != null)
            {
                try { _autoTuneCts.Cancel(); } catch { }
            }
        }

        private void CancelActiveAutoTuneCts()
        {
            CancellationTokenSource old = _autoTuneCts;
            _autoTuneCts = null;
            if (old != null)
            {
                try { old.Cancel(); } catch { }
                try { old.Dispose(); } catch { }
            }
        }

        private void OnScopeSegmentChanged(object sender, EventArgs e)
        {
            if (_suppressScopeEvents)
            {
                return;
            }
            ApplyScopeChange(IndexToScopeId(_segScope.SelectedIndex));
        }

        private void SetScopeFromTray(string scopeId)
        {
            ApplyScopeChange(scopeId);
        }

        private void ApplyScopeChange(string scopeId)
        {
            if (string.Equals(_settings.ScopeId, scopeId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _settings.ScopeId = scopeId;
            SettingsStore.Save(_settings);
            RefreshVisualState();

            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.RefreshFromSettings();
            }

            if (_controller.IsRunning)
            {
                RestartEngineIfRunningAsync();
            }
        }

        private async void TriggerNetworkReset()
        {
            if (_controller.IsBusy || _isShuttingDown)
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

            _btnFooterReset.Enabled = false;
            try
            {
                NetworkResetResult res = await _controller.ResetNetworkAsync(false, null);
                if (this.IsDisposed)
                {
                    return;
                }

                _lastPingMs = 0;
                SetBodyState(_settings.OnboardingCompleted ? BodyState.Home : BodyState.Onboarding);
                RefreshVisualState();

                string verdict = (res != null && !string.IsNullOrEmpty(res.Summary))
                    ? res.Summary
                    : L.T("v2.reset.done", "Ağ sıfırlama tamamlandı.");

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
                if (!this.IsDisposed)
                {
                    RefreshVisualState();
                }
            }
        }

        private void OpenSettings(int initialTabIndex)
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.SelectTab(initialTabIndex);
                _settingsForm.Activate();
                return;
            }

            _settingsForm = new SettingsForm(
                _controller,
                _settings,
                initialTabIndex,
                OnChildSettingsChanged,
                OnChildLanguageChanged,
                OpenDiagnostics);
            _settingsForm.FormClosed += delegate
            {
                _settingsForm = null;
            };
            _settingsForm.Show(this);
        }

        private void OpenDiagnostics(int initialTabIndex)
        {
            if (_diagnosticsForm != null && !_diagnosticsForm.IsDisposed)
            {
                _diagnosticsForm.SelectTab(initialTabIndex);
                _diagnosticsForm.Activate();
                return;
            }

            _diagnosticsForm = new DiagnosticsForm(
                _controller,
                _settings,
                initialTabIndex,
                delegate
                {
                    if (_settingsForm != null && !_settingsForm.IsDisposed)
                    {
                        _settingsForm.RefreshFromSettings();
                    }
                    RefreshVisualState();
                    if (_controller.IsRunning)
                    {
                        RestartEngineIfRunningAsync();
                    }
                },
                delegate
                {
                    _lastPingMs = 0;
                    RefreshVisualState();
                });
            _diagnosticsForm.FormClosed += delegate
            {
                _diagnosticsForm = null;
            };
            _diagnosticsForm.Show(this);
        }

        private void OnChildSettingsChanged(bool requiresEngineRestart)
        {
            SyncHotkeys();
            SyncMiniOverlay();
            RefreshVisualState();
            if (requiresEngineRestart && _controller.IsRunning)
            {
                RestartEngineIfRunningAsync();
            }
        }

        private void OnChildLanguageChanged()
        {
            ApplyLocalization();
        }

        private void OnEngineRunningStateChanged(bool isRunning)
        {
            if (this.IsDisposed || !this.IsHandleCreated)
            {
                return;
            }
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    if (!this.IsDisposed)
                    {
                        if (!isRunning)
                        {
                            _lastPingMs = 0;
                        }
                        RefreshVisualState();
                    }
                });
            }
            catch
            {
            }
        }

        private void OnEngineFaulted(string message)
        {
            if (this.IsDisposed || !this.IsHandleCreated)
            {
                return;
            }
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    if (!this.IsDisposed)
                    {
                        _lastPingMs = 0;
                        ShowErrorCard(
                            false,
                            L.T("v2.err.start_failed_title", "Bağlantı başlatılamadı"),
                            ErrorLogger.SanitizeText(message ?? string.Empty));
                    }
                });
            }
            catch
            {
            }
        }

        private void OnEngineStatusNotice(string notice)
        {
            if (string.IsNullOrEmpty(notice) || this.IsDisposed || !this.IsHandleCreated)
            {
                return;
            }
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    if (!this.IsDisposed)
                    {
                        RefreshVisualState();
                        if (_notifyIcon != null && !this.Visible)
                        {
                            try
                            {
                                _notifyIcon.ShowBalloonTip(3000, "SandDPI", notice, ToolTipIcon.None);
                            }
                            catch
                            {
                            }
                        }
                    }
                });
            }
            catch
            {
            }
        }

        private void UpdatePingTimerState()
        {
            if (_pingTimer == null)
            {
                return;
            }

            bool windowVisible = this.Visible && this.WindowState != FormWindowState.Minimized;
            bool overlayVisible = _miniOverlay != null && !_miniOverlay.IsDisposed && _miniOverlay.Visible;
            bool shouldPoll = _controller.IsRunning && !_isShuttingDown && (windowVisible || overlayVisible);

            if (shouldPoll && !_pingTimer.Enabled)
            {
                _pingTimer.Start();
            }
            else if (!shouldPoll && _pingTimer.Enabled)
            {
                _pingTimer.Stop();
            }
        }

        private void OnPingTimerTick(object sender, EventArgs e)
        {
            bool windowVisible = this.Visible && this.WindowState != FormWindowState.Minimized;
            bool overlayVisible = _miniOverlay != null && !_miniOverlay.IsDisposed && _miniOverlay.Visible;
            if (!_controller.IsRunning || (!windowVisible && !overlayVisible))
            {
                UpdatePingTimerState();
                return;
            }
            TriggerSinglePingPoll();
        }

        private async void TriggerSinglePingPoll()
        {
            if (!_controller.IsRunning || _isShuttingDown)
            {
                return;
            }
            if (Interlocked.CompareExchange(ref _pingPollInFlight, 1, 0) != 0)
            {
                return;
            }

            try
            {
                string dnsIp;
                ushort dnsPort;
                bool useDoh;
                string dohUrl;
                SettingsStore.ResolveDns(_settings, out dnsIp, out dnsPort, out useDoh, out dohUrl);
                string target = string.IsNullOrEmpty(dnsIp) ? "1.1.1.1" : dnsIp;

                int? measured = await Task.Run(delegate
                {
                    int? ping;
                    if (NetworkTools.MeasureLiveHostPing(target, 1500, out ping))
                    {
                        return ping;
                    }
                    return (int?)null;
                });

                if (this.IsDisposed || !_controller.IsRunning)
                {
                    return;
                }

                if (measured.HasValue && measured.Value > 0)
                {
                    _lastPingMs = measured.Value;
                    string pillText = string.Format("{0} • {1} ms", L.T("v2.home.status_on", "Bağlı"), _lastPingMs);
                    _statusPill.SetState(StatusPillMode.Connected, pillText);
                    _statusPill.Location = new Point((_panelHome.Width - _statusPill.Width) / 2, Theme.Scale(this, 18));
                    UpdateTrayVisuals();
                    UpdateMiniOverlayStatus();
                }
            }
            catch
            {
            }
            finally
            {
                Interlocked.Exchange(ref _pingPollInFlight, 0);
            }
        }

        private void SyncHotkeys()
        {
            if (!this.IsHandleCreated || this.IsDisposed)
            {
                return;
            }

            if (_settings.HotkeysEnabled && !_hotkeysRegistered)
            {
                try
                {
                    bool r1 = RegisterHotKey(this.Handle, HotkeyIdToggle, ModControl | ModShift, (uint)Keys.D);
                    bool r2 = RegisterHotKey(this.Handle, HotkeyIdOverlay, ModControl | ModShift, (uint)Keys.O);
                    _hotkeysRegistered = r1 || r2;
                }
                catch
                {
                }
            }
            else if (!_settings.HotkeysEnabled && _hotkeysRegistered)
            {
                UnregisterHotkeysSafe();
            }
        }

        private void UnregisterHotkeysSafe()
        {
            if (!_hotkeysRegistered)
            {
                return;
            }
            try
            {
                if (this.IsHandleCreated)
                {
                    UnregisterHotKey(this.Handle, HotkeyIdToggle);
                    UnregisterHotKey(this.Handle, HotkeyIdOverlay);
                }
            }
            catch
            {
            }
            _hotkeysRegistered = false;
        }

        private void ToggleMiniOverlayByHotkey()
        {
            _settings.MiniOverlayEnabled = !_settings.MiniOverlayEnabled;
            SettingsStore.Save(_settings);
            SyncMiniOverlay();
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.RefreshFromSettings();
            }
        }

        private void SyncMiniOverlay()
        {
            if (_settings.MiniOverlayEnabled)
            {
                if (_miniOverlay == null || _miniOverlay.IsDisposed)
                {
                    _miniOverlay = new MiniOverlayForm();
                    _miniOverlay.StoppedText = L.IsEnglish ? "Off" : "Kapalı";
                }
                UpdateMiniOverlayStatus();
                if (!_miniOverlay.Visible)
                {
                    _miniOverlay.Show();
                }
            }
            else if (_miniOverlay != null)
            {
                try
                {
                    _miniOverlay.Hide();
                    _miniOverlay.Dispose();
                }
                catch
                {
                }
                _miniOverlay = null;
            }

            UpdatePingTimerState();
        }

        private void UpdateMiniOverlayStatus()
        {
            if (_miniOverlay == null || _miniOverlay.IsDisposed)
            {
                return;
            }
            _miniOverlay.UpdateStatus(_controller.IsRunning, _lastPingMs, null);
        }

        private void MinimizeToTray(bool fromCloseButton)
        {
            this.Hide();
            this.ShowInTaskbar = false;
            UpdatePingTimerState();

            if (fromCloseButton && !_settings.MinimizeNoticeShown && _notifyIcon != null)
            {
                _settings.MinimizeNoticeShown = true;
                SettingsStore.Save(_settings);
                try
                {
                    _notifyIcon.ShowBalloonTip(3000, "SandDPI", L.T("v2.home.minimize_notice", "SandDPI sistem tepsisinde çalışmaya devam ediyor."), ToolTipIcon.None);
                }
                catch
                {
                }
            }
        }

        public void ShowFromTray()
        {
            if (this.IsDisposed)
            {
                return;
            }

            _allowInitialShow = true;
            this.ShowInTaskbar = true;
            if (!this.Visible)
            {
                this.Show();
            }
            if (this.WindowState == FormWindowState.Minimized)
            {
                this.WindowState = FormWindowState.Normal;
            }
            this.Activate();
            try
            {
                SetForegroundWindow(this.Handle);
            }
            catch
            {
            }

            RefreshVisualState();
            if (_controller.IsRunning)
            {
                TriggerSinglePingPoll();
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            UpdatePingTimerState();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdatePingTimerState();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_isExiting &&
                e.CloseReason == CloseReason.UserClosing &&
                _controller.IsRunning &&
                _settings.MinimizeToTrayOnClose)
            {
                e.Cancel = true;
                MinimizeToTray(true);
                return;
            }

            if (!_isShuttingDown &&
                e.CloseReason != CloseReason.WindowsShutDown &&
                e.CloseReason != CloseReason.TaskManagerClosing &&
                _controller.IsRunning)
            {
                e.Cancel = true;
                BeginAsyncShutdown();
                return;
            }

            CleanupResourcesSync();
            base.OnFormClosing(e);
        }

        private async void BeginAsyncShutdown()
        {
            _isShuttingDown = true;
            _isExiting = true;

            // Hide UI & tray immediately so exit feels instant and clean
            try { this.Hide(); } catch { }
            if (_notifyIcon != null)
            {
                try { _notifyIcon.Visible = false; } catch { }
            }

            StopTimersAndChildWindows();
            CancelActiveAutoTuneCts();
            try { _lifeCts.Cancel(); } catch { }

            try
            {
                await _controller.StopAsync(true);
            }
            catch
            {
            }

            try
            {
                SettingsStore.Save(_settings);
            }
            catch
            {
            }

            if (!this.IsDisposed)
            {
                this.Close();
            }
        }

        private void StopTimersAndChildWindows()
        {
            UnregisterHotkeysSafe();

            if (_pingTimer != null)
            {
                _pingTimer.Stop();
            }
            if (_updateCheckTimer != null)
            {
                _updateCheckTimer.Stop();
            }
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                try { _settingsForm.Close(); } catch { }
            }
            if (_diagnosticsForm != null && !_diagnosticsForm.IsDisposed)
            {
                try { _diagnosticsForm.Close(); } catch { }
            }
            if (_miniOverlay != null && !_miniOverlay.IsDisposed)
            {
                try
                {
                    _miniOverlay.Hide();
                    _miniOverlay.Dispose();
                }
                catch
                {
                }
                _miniOverlay = null;
            }
        }

        private void CleanupResourcesSync()
        {
            _isShuttingDown = true;
            StopTimersAndChildWindows();
            CancelActiveAutoTuneCts();
            try { _lifeCts.Cancel(); } catch { }

            if (_controller != null)
            {
                try
                {
                    if (_controller.IsRunning)
                    {
                        _controller.StopAsync(true).Wait(3000);
                    }
                }
                catch
                {
                }
                try { _controller.Dispose(); } catch { }
            }

            try { SettingsStore.Save(_settings); } catch { }

            if (_notifyIcon != null)
            {
                try
                {
                    _notifyIcon.Visible = false;
                    _notifyIcon.Dispose();
                }
                catch
                {
                }
                _notifyIcon = null;
            }
            if (_currentTrayIcon != null)
            {
                try { _currentTrayIcon.Dispose(); } catch { }
                _currentTrayIcon = null;
            }
            if (_trayMenu != null)
            {
                try { _trayMenu.Dispose(); } catch { }
                _trayMenu = null;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_pingTimer != null)
                {
                    _pingTimer.Dispose();
                    _pingTimer = null;
                }
                if (_updateCheckTimer != null)
                {
                    _updateCheckTimer.Dispose();
                    _updateCheckTimer = null;
                }
                if (_toolTip != null)
                {
                    _toolTip.Dispose();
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
                if (_headerShieldBmp != null)
                {
                    _headerShieldBmp.Dispose();
                    _headerShieldBmp = null;
                }
                if (_onboardingShieldBmp != null)
                {
                    _onboardingShieldBmp.Dispose();
                    _onboardingShieldBmp = null;
                }
                if (_lifeCts != null)
                {
                    try { _lifeCts.Dispose(); } catch { }
                }
            }
            base.Dispose(disposing);
        }

        private static int ScopeIdToIndex(string scopeId)
        {
            if (string.Equals(scopeId, SettingsStore.ScopeDiscordRoblox, StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }
            if (string.Equals(scopeId, SettingsStore.ScopeCustom, StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }
            return 0;
        }

        private static string IndexToScopeId(int index)
        {
            if (index == 1)
            {
                return SettingsStore.ScopeDiscordRoblox;
            }
            if (index == 2)
            {
                return SettingsStore.ScopeCustom;
            }
            return SettingsStore.ScopeAll;
        }

        private static void ObserveTaskExceptions(Task task)
        {
            if (task == null)
            {
                return;
            }
            task.ContinueWith(delegate(Task t)
            {
                Exception ignored = t.Exception;
                if (ignored != null)
                {
                    // Observed safely
                }
            }, TaskContinuationOptions.OnlyOnFaulted);
        }

        private enum StatusPillMode
        {
            Idle,
            Connected,
            Busy
        }

        private sealed class StatusPillControl : Control
        {
            private StatusPillMode _mode = StatusPillMode.Idle;
            private string _text = string.Empty;

            public StatusPillControl()
            {
                this.DoubleBuffered = true;
                this.TabStop = false;
                this.BackColor = Theme.BgCanvas;
                this.SetStyle(
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw,
                    true);
                this.Size = new Size(Theme.Scale(this, 120), Theme.Scale(this, 28));
            }

            public void SetState(StatusPillMode mode, string text)
            {
                string next = text ?? string.Empty;
                if (_mode == mode && string.Equals(_text, next, StringComparison.Ordinal))
                {
                    return;
                }

                _mode = mode;
                _text = next;

                int height = Theme.Scale(this, 28);
                int padX = Theme.Scale(this, 12);
                int dotSz = Math.Max(7, Theme.Scale(this, 8));
                int gap = Theme.Scale(this, 8);
                Size measured = TextRenderer.MeasureText(
                    _text,
                    Theme.FontCaption,
                    new Size(int.MaxValue, height),
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

                int desiredW = Math.Max(Theme.Scale(this, 88), Math.Min(Theme.Scale(this, 280), (padX * 2) + dotSz + gap + measured.Width + Theme.Scale(this, 4)));
                this.Size = new Size(desiredW, height);
                this.Invalidate();
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                // Fully painted in OnPaint.
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Theme.BgCanvas);
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Color bg;
                Color border;
                Color dotColor;
                Color textColor;

                switch (_mode)
                {
                    case StatusPillMode.Connected:
                        bg = Theme.AccentSoftBg;
                        border = Theme.AccentPrimary;
                        dotColor = Theme.AccentPrimary;
                        textColor = Theme.TextPrimary;
                        break;
                    case StatusPillMode.Busy:
                        bg = Theme.WarningSoftBg;
                        border = Theme.Warning;
                        dotColor = Theme.Warning;
                        textColor = Theme.TextPrimary;
                        break;
                    default:
                        bg = Theme.BgSurface;
                        border = Theme.BorderSubtle;
                        dotColor = Theme.TextMuted;
                        textColor = Theme.TextSecondary;
                        break;
                }

                RectangleF rect = new RectangleF(0.5f, 0.5f, this.Width - 1.5f, this.Height - 1.5f);
                float radius = (this.Height - 1.0f) * 0.5f;
                using (GraphicsPath path = Theme.CreateRoundedRect(rect, radius))
                {
                    g.FillPath(Theme.GetBrush(bg), path);
                    g.DrawPath(Theme.GetPen(border, 1.0f), path);
                }

                int dotSz = Math.Max(7, Theme.Scale(this, 8));
                int dotX = Theme.Scale(this, 12);
                int dotY = (this.Height - dotSz) / 2;
                g.FillEllipse(Theme.GetBrush(dotColor), dotX, dotY, dotSz, dotSz);

                int textX = dotX + dotSz + Theme.Scale(this, 8);
                Rectangle textRect = new Rectangle(textX, 0, Math.Max(1, this.Width - textX - Theme.Scale(this, 10)), this.Height);
                TextRenderer.DrawText(
                    g,
                    _text,
                    Theme.FontCaption,
                    textRect,
                    textColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
