using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SandDPI
{
    public sealed class DarkDialog : Form
    {
        private enum DialogTone
        {
            Info,
            Warning,
            Error,
            Confirm,
            DangerConfirm
        }

        private sealed class DialogButtonSpec
        {
            public readonly string Text;
            public readonly ButtonStyle Style;
            public readonly DialogResult Result;
            public readonly bool IsAccept;
            public readonly bool IsCancel;

            public DialogButtonSpec(string text, ButtonStyle style, DialogResult result, bool isAccept, bool isCancel)
            {
                Text = text;
                Style = style;
                Result = result;
                IsAccept = isAccept;
                IsCancel = isCancel;
            }
        }

        private readonly string _titleText;
        private readonly string _messageText;
        private readonly DialogTone _tone;
        private readonly List<DialogButtonSpec> _buttonSpecs;

        private DarkDialog(string title, string message, DialogTone tone, List<DialogButtonSpec> buttons, bool hasOwner)
        {
            _titleText = string.IsNullOrEmpty(title) ? "SandDPI" : title;
            _messageText = message ?? string.Empty;
            _tone = tone;
            _buttonSpecs = buttons ?? new List<DialogButtonSpec>();

            this.Text = _titleText;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.ShowIcon = false;
            this.AutoScaleMode = AutoScaleMode.None;
            this.StartPosition = hasOwner ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
            this.BackColor = Theme.BgCanvas;
            this.ForeColor = Theme.TextPrimary;
            this.Font = Theme.FontBody;
            this.KeyPreview = true;
            this.DoubleBuffered = true;

            Theme.ApplyDarkTitleBar(this);
            BuildLayout();
        }

        public static void ShowInfo(IWin32Window owner, string title, string message, string okText = "Tamam")
        {
            List<DialogButtonSpec> buttons = new List<DialogButtonSpec>(1);
            buttons.Add(new DialogButtonSpec(
                string.IsNullOrEmpty(okText) ? "Tamam" : okText,
                ButtonStyle.Primary,
                DialogResult.OK,
                true,
                true));
            ShowCore(owner, title, message, DialogTone.Info, buttons);
        }

        public static void ShowWarning(IWin32Window owner, string title, string message, string okText = "Tamam")
        {
            List<DialogButtonSpec> buttons = new List<DialogButtonSpec>(1);
            buttons.Add(new DialogButtonSpec(
                string.IsNullOrEmpty(okText) ? "Tamam" : okText,
                ButtonStyle.Primary,
                DialogResult.OK,
                true,
                true));
            ShowCore(owner, title, message, DialogTone.Warning, buttons);
        }

        public static void ShowError(IWin32Window owner, string title, string message, string okText = "Tamam")
        {
            List<DialogButtonSpec> buttons = new List<DialogButtonSpec>(1);
            buttons.Add(new DialogButtonSpec(
                string.IsNullOrEmpty(okText) ? "Tamam" : okText,
                ButtonStyle.Secondary,
                DialogResult.OK,
                true,
                true));
            ShowCore(owner, title, message, DialogTone.Error, buttons);
        }

        public static bool ShowConfirm(
            IWin32Window owner,
            string title,
            string message,
            string confirmText,
            string cancelText,
            bool isDanger = false)
        {
            List<DialogButtonSpec> buttons = new List<DialogButtonSpec>(2);
            buttons.Add(new DialogButtonSpec(
                string.IsNullOrEmpty(cancelText) ? "Vazgeç" : cancelText,
                ButtonStyle.Secondary,
                DialogResult.Cancel,
                false,
                true));
            buttons.Add(new DialogButtonSpec(
                string.IsNullOrEmpty(confirmText) ? "Onayla" : confirmText,
                isDanger ? ButtonStyle.Danger : ButtonStyle.Primary,
                DialogResult.OK,
                true,
                false));

            DialogResult result = ShowCore(
                owner,
                title,
                message,
                isDanger ? DialogTone.DangerConfirm : DialogTone.Confirm,
                buttons);
            return result == DialogResult.OK;
        }

        public static DialogResult ShowChoice(
            IWin32Window owner,
            string title,
            string message,
            string primaryText,
            string secondaryText,
            string cancelText)
        {
            List<DialogButtonSpec> buttons = new List<DialogButtonSpec>(3);
            if (!string.IsNullOrEmpty(cancelText))
            {
                buttons.Add(new DialogButtonSpec(cancelText, ButtonStyle.Ghost, DialogResult.Cancel, false, true));
            }
            if (!string.IsNullOrEmpty(secondaryText))
            {
                buttons.Add(new DialogButtonSpec(secondaryText, ButtonStyle.Secondary, DialogResult.No, false, false));
            }
            buttons.Add(new DialogButtonSpec(
                string.IsNullOrEmpty(primaryText) ? "Tamam" : primaryText,
                ButtonStyle.Primary,
                DialogResult.Yes,
                true,
                string.IsNullOrEmpty(cancelText)));

            DialogResult res = ShowCore(owner, title, message, DialogTone.Confirm, buttons);
            if (res != DialogResult.Yes && res != DialogResult.No)
            {
                return DialogResult.Cancel;
            }
            return res;
        }

        private static DialogResult ShowCore(
            IWin32Window owner,
            string title,
            string message,
            DialogTone tone,
            List<DialogButtonSpec> buttons)
        {
            IWin32Window safeOwner = ResolveSafeOwner(owner);
            using (DarkDialog dlg = new DarkDialog(title, message, tone, buttons, safeOwner != null))
            {
                return safeOwner != null ? dlg.ShowDialog(safeOwner) : dlg.ShowDialog();
            }
        }

        private static IWin32Window ResolveSafeOwner(IWin32Window owner)
        {
            if (owner == null)
            {
                return null;
            }

            Control ctrl = owner as Control;
            if (ctrl != null)
            {
                if (ctrl.IsDisposed || !ctrl.IsHandleCreated || !ctrl.Visible)
                {
                    return null;
                }
                return ctrl;
            }

            try
            {
                return owner.Handle != IntPtr.Zero ? owner : null;
            }
            catch
            {
                return null;
            }
        }

        private void BuildLayout()
        {
            int padX = Theme.Scale(this, 20);
            int padTop = Theme.Scale(this, 18);
            int padBottom = Theme.Scale(this, 18);
            int iconSize = Theme.Scale(this, 22);
            int iconGap = Theme.Scale(this, 14);
            int maxWidth = Theme.Scale(this, 420);
            int minWidth = Theme.Scale(this, 340);
            int btnHeight = Theme.Scale(this, 34);
            int btnGap = Theme.Scale(this, 8);
            int btnMinWidth = Theme.Scale(this, 84);
            int footerPadY = Theme.Scale(this, 12);
            int footerHeight = btnHeight + (footerPadY * 2);

            // Compute button sizes first so footer never clips even with 3 choices
            List<CalmButton> buttons = new List<CalmButton>(_buttonSpecs.Count);
            int totalButtonsW = 0;
            for (int i = 0; i < _buttonSpecs.Count; i++)
            {
                DialogButtonSpec spec = _buttonSpecs[i];
                CalmButton btn = new CalmButton();
                btn.Text = spec.Text;
                btn.Style = spec.Style;
                btn.DialogResult = spec.Result;
                btn.Font = spec.Style == ButtonStyle.Primary || spec.Style == ButtonStyle.Danger
                    ? Theme.FontSection
                    : Theme.FontBody;
                Size pref = btn.GetPreferredSize(new Size(int.MaxValue, btnHeight));
                int w = Math.Max(btnMinWidth, pref.Width + Theme.Scale(this, 8));
                btn.Size = new Size(w, btnHeight);
                buttons.Add(btn);
                totalButtonsW += w;
                if (i > 0)
                {
                    totalButtonsW += btnGap;
                }

                if (spec.IsAccept)
                {
                    this.AcceptButton = btn;
                }
                if (spec.IsCancel)
                {
                    this.CancelButton = btn;
                }
            }

            Size singleLine = TextRenderer.MeasureText(
                _messageText,
                Theme.FontBody,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPrefix);
            int naturalW = padX + iconSize + iconGap + singleLine.Width + padX + Theme.Scale(this, 10);
            int dialogW = Math.Max(minWidth, Math.Min(maxWidth, naturalW));
            if (totalButtonsW + (padX * 2) > dialogW)
            {
                dialogW = Math.Min(Theme.Scale(this, 500), totalButtonsW + (padX * 2));
            }

            int textLeft = padX + iconSize + iconGap;
            int textWidth = Math.Max(Theme.Scale(this, 180), dialogW - textLeft - padX);

            Size measured = TextRenderer.MeasureText(
                _messageText,
                Theme.FontBody,
                new Size(textWidth, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);

            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            int maxBodyH = Math.Max(Theme.Scale(this, 160), (int)(wa.Height * 0.55));
            bool needsScroll = measured.Height > maxBodyH;
            int textHeight = needsScroll
                ? maxBodyH
                : Math.Max(iconSize + Theme.Scale(this, 4), measured.Height + Theme.Scale(this, 4));

            int contentH = padTop + textHeight + padBottom;
            int totalH = contentH + footerHeight;

            this.ClientSize = new Size(dialogW, totalH);

            // Tone vector icon box
            ToneIconBox iconBox = new ToneIconBox(_tone);
            iconBox.Bounds = new Rectangle(padX, padTop + Theme.Scale(this, 1), iconSize, iconSize);
            this.Controls.Add(iconBox);

            // Message body (scrollable dark TextBox only if very long; crisp Label otherwise)
            if (needsScroll)
            {
                TextBox box = new TextBox();
                box.Multiline = true;
                box.ReadOnly = true;
                box.BorderStyle = BorderStyle.None;
                box.ScrollBars = ScrollBars.Vertical;
                box.BackColor = Theme.BgCanvas;
                box.ForeColor = Theme.TextPrimary;
                box.Font = Theme.FontBody;
                box.Text = _messageText.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
                box.TabStop = false;
                box.Bounds = new Rectangle(textLeft, padTop, textWidth, textHeight);
                Theme.ApplyDarkScrollbar(box);
                this.Controls.Add(box);
            }
            else
            {
                Label lbl = new Label();
                lbl.AutoSize = false;
                lbl.UseMnemonic = false;
                lbl.BackColor = Theme.BgCanvas;
                lbl.ForeColor = Theme.TextPrimary;
                lbl.Font = Theme.FontBody;
                lbl.Text = _messageText;
                lbl.Bounds = new Rectangle(textLeft, padTop, textWidth, textHeight);
                this.Controls.Add(lbl);
            }

            // Bottom action bar (inset 1px so outer 1px form border stays continuous)
            FooterPanel footer = new FooterPanel();
            footer.Bounds = new Rectangle(1, contentH, Math.Max(1, dialogW - 2), Math.Max(1, footerHeight - 1));
            footer.BackColor = Theme.BgSurface;

            int x = footer.Width - padX + 1;
            for (int i = buttons.Count - 1; i >= 0; i--)
            {
                CalmButton btn = buttons[i];
                x -= btn.Width;
                btn.Location = new Point(x, footerPadY);
                footer.Controls.Add(btn);
                x -= btnGap;
            }

            this.Controls.Add(footer);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.DrawRectangle(Theme.PenBorderSubtle, 0, 0, this.ClientSize.Width - 1, this.ClientSize.Height - 1);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                this.DialogResult = this.CancelButton != null ? this.CancelButton.DialogResult : DialogResult.Cancel;
                this.Close();
                return true;
            }

            if (keyData == (Keys.Control | Keys.C))
            {
                try
                {
                    Clipboard.SetText(_titleText + Environment.NewLine + Environment.NewLine + _messageText);
                }
                catch
                {
                }
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private sealed class FooterPanel : Panel
        {
            public FooterPanel()
            {
                this.DoubleBuffered = true;
                this.SetStyle(
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw,
                    true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(this.BackColor);
                e.Graphics.DrawLine(Theme.PenBorderSubtle, 0, 0, this.Width - 1, 0);
            }
        }

        private sealed class ToneIconBox : Control
        {
            private readonly DialogTone _tone;

            public ToneIconBox(DialogTone tone)
            {
                _tone = tone;
                this.TabStop = false;
                this.BackColor = Theme.BgCanvas;
                this.DoubleBuffered = true;
                this.SetStyle(
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw,
                    true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Theme.BgCanvas);
                g.SmoothingMode = SmoothingMode.AntiAlias;

                float stroke = Math.Max(1.5f, Theme.ScaleF(this, 1.6f));
                float pad = Math.Max(1.0f, stroke * 0.6f);
                RectangleF r = new RectangleF(pad, pad, this.Width - (pad * 2.0f), this.Height - (pad * 2.0f));
                if (r.Width < 6.0f || r.Height < 6.0f)
                {
                    return;
                }

                Color strokeColor;
                Color softBg;
                switch (_tone)
                {
                    case DialogTone.Error:
                    case DialogTone.DangerConfirm:
                        strokeColor = Theme.Danger;
                        softBg = Theme.DangerSoftBg;
                        break;
                    case DialogTone.Warning:
                        strokeColor = Theme.Warning;
                        softBg = Theme.WarningSoftBg;
                        break;
                    case DialogTone.Confirm:
                        strokeColor = Theme.AccentPrimary;
                        softBg = Theme.AccentSoftBg;
                        break;
                    default:
                        strokeColor = Theme.TextSecondary;
                        softBg = Theme.BgElevated;
                        break;
                }

                g.FillEllipse(Theme.GetBrush(softBg), r);
                using (Pen p = new Pen(strokeColor, stroke))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    p.LineJoin = LineJoin.Round;
                    g.DrawEllipse(p, r);

                    float cx = r.X + (r.Width * 0.5f);
                    if (_tone == DialogTone.Error)
                    {
                        float d = r.Width * 0.21f;
                        float cy = r.Y + (r.Height * 0.5f);
                        g.DrawLine(p, cx - d, cy - d, cx + d, cy + d);
                        g.DrawLine(p, cx + d, cy - d, cx - d, cy + d);
                    }
                    else if (_tone == DialogTone.Warning || _tone == DialogTone.DangerConfirm)
                    {
                        g.DrawLine(p, cx, r.Y + (r.Height * 0.26f), cx, r.Y + (r.Height * 0.58f));
                        float dot = Math.Max(1.8f, stroke * 1.1f);
                        g.FillEllipse(Theme.GetBrush(strokeColor), cx - (dot * 0.5f), r.Y + (r.Height * 0.72f) - (dot * 0.5f), dot, dot);
                    }
                    else
                    {
                        float dot = Math.Max(1.8f, stroke * 1.1f);
                        g.FillEllipse(Theme.GetBrush(strokeColor), cx - (dot * 0.5f), r.Y + (r.Height * 0.28f) - (dot * 0.5f), dot, dot);
                        g.DrawLine(p, cx, r.Y + (r.Height * 0.44f), cx, r.Y + (r.Height * 0.74f));
                    }
                }
            }
        }
    }
}
