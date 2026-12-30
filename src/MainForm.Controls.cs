using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SandDPI
{
    public enum ButtonStyle
    {
        Primary,
        Secondary,
        Danger,
        DangerSubtle,
        Ghost
    }

    public enum ButtonIcon
    {
        None,
        Settings,
        Minimize,
        Back,
        Shield,
        Refresh,
        Check,
        Alert
    }

    public sealed class CalmCardPanel : Panel
    {
        private Color _borderColor = Color.Empty;
        private int _cornerRadius = 10;
        private bool _showBorder = true;

        public CalmCardPanel()
        {
            this.DoubleBuffered = true;
            this.BackColor = Theme.BgSurface;
            this.ForeColor = Theme.TextPrimary;
            this.SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
        }

        public Color BorderColor
        {
            get { return _borderColor.IsEmpty ? Theme.BorderSubtle : _borderColor; }
            set
            {
                if (_borderColor != value)
                {
                    _borderColor = value;
                    this.Invalidate();
                }
            }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set
            {
                int next = value < 0 ? 0 : value;
                if (_cornerRadius != next)
                {
                    _cornerRadius = next;
                    this.Invalidate();
                }
            }
        }

        public bool ShowBorder
        {
            get { return _showBorder; }
            set
            {
                if (_showBorder != value)
                {
                    _showBorder = value;
                    this.Invalidate();
                }
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Fully painted in OnPaint to prevent flicker.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parentBg = Theme.ResolveParentBackColor(this);
            Color fill = (this.BackColor != Color.Empty && this.BackColor != Color.Transparent)
                ? this.BackColor
                : Theme.BgSurface;

            g.Clear(parentBg);

            if (this.Width < 2 || this.Height < 2)
            {
                return;
            }

            float radius = Theme.ScaleF(this, _cornerRadius);
            RectangleF rect = new RectangleF(0.5f, 0.5f, this.Width - 1.5f, this.Height - 1.5f);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Theme.CreateRoundedRect(rect, radius))
            {
                g.FillPath(Theme.GetBrush(fill), path);
                if (_showBorder)
                {
                    g.DrawPath(Theme.GetPen(BorderColor, 1.0f), path);
                }
            }
        }
    }

    public sealed class CalmButton : Button
    {
        private ButtonStyle _style = ButtonStyle.Secondary;
        private ButtonIcon _iconKind = ButtonIcon.None;
        private int _cornerRadius = 8;
        private bool _hovered;
        private bool _pressed;

        public CalmButton()
        {
            this.DoubleBuffered = true;
            this.FlatStyle = FlatStyle.Flat;
            this.FlatAppearance.BorderSize = 0;
            this.Font = Theme.FontBody;
            this.Cursor = Cursors.Hand;
            this.UseMnemonic = false;
            this.SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
        }

        public ButtonStyle Style
        {
            get { return _style; }
            set
            {
                if (_style != value)
                {
                    _style = value;
                    this.Invalidate();
                }
            }
        }

        public ButtonIcon IconKind
        {
            get { return _iconKind; }
            set
            {
                if (_iconKind != value)
                {
                    _iconKind = value;
                    this.Invalidate();
                }
            }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set
            {
                int next = value < 0 ? 0 : value;
                if (_cornerRadius != next)
                {
                    _cornerRadius = next;
                    this.Invalidate();
                }
            }
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            int padX = Theme.Scale(this, 14);
            int padY = Theme.Scale(this, 8);
            int iconSize = _iconKind != ButtonIcon.None ? Theme.Scale(this, 15) : 0;
            bool hasText = !string.IsNullOrEmpty(this.Text);

            if (!hasText && iconSize > 0)
            {
                int side = Math.Max(Theme.Scale(this, 32), iconSize + Theme.Scale(this, 16));
                return new Size(side, side);
            }

            Size textSz = TextRenderer.MeasureText(
                this.Text ?? string.Empty,
                this.Font ?? Theme.FontBody,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            int gap = (iconSize > 0 && hasText) ? Theme.Scale(this, 7) : 0;
            int w = (padX * 2) + iconSize + gap + textSz.Width;
            int h = Math.Max(Theme.Scale(this, 32), Math.Max(iconSize, textSz.Height) + (padY * 2));
            return new Size(w, h);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            this.Cursor = this.Enabled ? Cursors.Hand : Cursors.Default;
            if (!this.Enabled)
            {
                _hovered = false;
                _pressed = false;
            }
            this.Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            this.Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            _pressed = false;
            this.Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left)
            {
                _pressed = true;
                this.Invalidate();
            }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            if (_pressed)
            {
                _pressed = false;
                this.Invalidate();
            }
            base.OnMouseUp(mevent);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Fully painted in OnPaint.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parentBg = Theme.ResolveParentBackColor(this);
            g.Clear(parentBg);

            if (this.Width < 2 || this.Height < 2)
            {
                return;
            }

            Color fill;
            Color border;
            Color fg;
            ResolveColors(parentBg, out fill, out border, out fg);

            float radius = Theme.ScaleF(this, _cornerRadius);
            RectangleF rect = new RectangleF(0.5f, 0.5f, this.Width - 1.5f, this.Height - 1.5f);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Theme.CreateRoundedRect(rect, radius))
            {
                g.FillPath(Theme.GetBrush(fill), path);
                if (border != Color.Empty && border != Color.Transparent)
                {
                    g.DrawPath(Theme.GetPen(border, 1.0f), path);
                }
            }

            if (this.Focused && this.ShowFocusCues && this.Enabled)
            {
                float inset = Math.Max(2.0f, Theme.ScaleF(this, 2.0f));
                RectangleF focusRect = new RectangleF(
                    inset,
                    inset,
                    Math.Max(1.0f, this.Width - (inset * 2.0f) - 1.0f),
                    Math.Max(1.0f, this.Height - (inset * 2.0f) - 1.0f));
                Color focusCol = (_style == ButtonStyle.Primary || _style == ButtonStyle.Danger)
                    ? Theme.TextOnAccent
                    : Theme.AccentPrimary;
                using (GraphicsPath focusPath = Theme.CreateRoundedRect(focusRect, Math.Max(2.0f, radius - inset)))
                {
                    g.DrawPath(Theme.GetPen(focusCol, 1.25f), focusPath);
                }
            }

            PaintContent(g, fg);
        }

        private void ResolveColors(Color parentBg, out Color fill, out Color border, out Color fg)
        {
            if (!this.Enabled)
            {
                if (_style == ButtonStyle.Ghost)
                {
                    fill = parentBg;
                    border = Color.Empty;
                }
                else
                {
                    fill = Theme.BgElevated;
                    border = Theme.BorderSubtle;
                }
                fg = Theme.TextMuted;
                return;
            }

            switch (_style)
            {
                case ButtonStyle.Primary:
                    fill = _pressed ? Theme.AccentPressed : (_hovered ? Theme.AccentHover : Theme.AccentPrimary);
                    border = Theme.IsHighContrast ? Theme.BorderStrong : Color.Empty;
                    fg = Theme.TextOnAccent;
                    break;

                case ButtonStyle.Danger:
                    fill = _pressed ? Theme.DangerPressed : (_hovered ? Theme.DangerHover : Theme.Danger);
                    border = Theme.IsHighContrast ? Theme.BorderStrong : Color.Empty;
                    fg = Theme.TextOnAccent;
                    break;

                case ButtonStyle.DangerSubtle:
                    if (_pressed)
                    {
                        fill = Theme.Danger;
                        border = Theme.Danger;
                        fg = Theme.TextOnAccent;
                    }
                    else if (_hovered)
                    {
                        fill = Theme.DangerSoftHover;
                        border = Theme.Danger;
                        fg = Theme.IsHighContrast ? Theme.TextOnAccent : Theme.TextPrimary;
                    }
                    else
                    {
                        fill = Theme.DangerSoftBg;
                        border = Theme.DangerSoftBorder;
                        fg = Theme.Danger;
                    }
                    break;

                case ButtonStyle.Ghost:
                    if (_pressed)
                    {
                        fill = Theme.BgElevatedHover;
                        border = Color.Empty;
                        fg = Theme.IsHighContrast ? Theme.TextOnAccent : Theme.TextPrimary;
                    }
                    else if (_hovered)
                    {
                        fill = Theme.BgElevated;
                        border = Color.Empty;
                        fg = Theme.TextPrimary;
                    }
                    else
                    {
                        fill = parentBg;
                        border = Color.Empty;
                        fg = Theme.TextSecondary;
                    }
                    break;

                default:
                    if (_pressed)
                    {
                        fill = Theme.BgSurface;
                        border = Theme.BorderStrong;
                        fg = Theme.TextPrimary;
                    }
                    else if (_hovered)
                    {
                        fill = Theme.BgElevatedHover;
                        border = Theme.BorderStrong;
                        fg = Theme.IsHighContrast ? Theme.TextOnAccent : Theme.TextPrimary;
                    }
                    else
                    {
                        fill = Theme.BgElevated;
                        border = Theme.BorderSubtle;
                        fg = Theme.TextPrimary;
                    }
                    break;
            }
        }

        private void PaintContent(Graphics g, Color fg)
        {
            Font font = this.Font ?? Theme.FontBody;
            bool hasText = !string.IsNullOrEmpty(this.Text);
            bool hasIcon = _iconKind != ButtonIcon.None;
            int iconSize = hasIcon ? Theme.Scale(this, 15) : 0;
            int gap = (hasIcon && hasText) ? Theme.Scale(this, 7) : 0;

            if (hasIcon && !hasText)
            {
                float ix = (this.Width - iconSize) * 0.5f;
                float iy = (this.Height - iconSize) * 0.5f;
                DrawVectorIcon(g, _iconKind, new RectangleF(ix, iy, iconSize, iconSize), fg, Theme.ScaleF(this, 1.5f));
                return;
            }

            if (!hasIcon && hasText)
            {
                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                Rectangle rect;
                if (this.TextAlign == ContentAlignment.MiddleLeft)
                {
                    int padL = Theme.Scale(this, 12);
                    flags |= TextFormatFlags.Left;
                    rect = new Rectangle(padL, 0, Math.Max(1, this.Width - (padL * 2)), this.Height);
                }
                else
                {
                    flags |= TextFormatFlags.HorizontalCenter;
                    int padH = Theme.Scale(this, 8);
                    rect = new Rectangle(padH, 0, Math.Max(1, this.Width - (padH * 2)), this.Height);
                }
                TextRenderer.DrawText(g, this.Text, font, rect, fg, flags);
                return;
            }

            if (hasIcon && hasText)
            {
                int padH = Theme.Scale(this, 10);
                Size measured = TextRenderer.MeasureText(
                    this.Text,
                    font,
                    new Size(Math.Max(1, this.Width - (padH * 2) - iconSize - gap), this.Height),
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

                int contentW = Math.Min(this.Width - (padH * 2), iconSize + gap + measured.Width);
                int startX = (this.TextAlign == ContentAlignment.MiddleLeft)
                    ? padH
                    : Math.Max(padH, (this.Width - contentW) / 2);

                float iy = (this.Height - iconSize) * 0.5f;
                DrawVectorIcon(g, _iconKind, new RectangleF(startX, iy, iconSize, iconSize), fg, Theme.ScaleF(this, 1.5f));

                int textX = startX + iconSize + gap;
                Rectangle textRect = new Rectangle(textX, 0, Math.Max(1, this.Width - textX - padH), this.Height);
                TextRenderer.DrawText(
                    g,
                    this.Text,
                    font,
                    textRect,
                    fg,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        internal static void DrawVectorIcon(Graphics g, ButtonIcon icon, RectangleF r, Color color, float strokeWidth)
        {
            if (icon == ButtonIcon.None || r.Width < 4.0f || r.Height < 4.0f)
            {
                return;
            }

            float stroke = Math.Max(1.3f, strokeWidth);
            using (Pen pen = new Pen(color, stroke))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                float cx = r.X + (r.Width * 0.5f);
                float cy = r.Y + (r.Height * 0.5f);

                switch (icon)
                {
                    case ButtonIcon.Settings:
                        {
                            float innerR = r.Width * 0.16f;
                            float midR = r.Width * 0.34f;
                            float outerR = r.Width * 0.45f;
                            g.DrawEllipse(pen, cx - innerR, cy - innerR, innerR * 2.0f, innerR * 2.0f);
                            g.DrawEllipse(pen, cx - midR, cy - midR, midR * 2.0f, midR * 2.0f);
                            for (int i = 0; i < 8; i++)
                            {
                                double angle = i * (Math.PI / 4.0);
                                float cos = (float)Math.Cos(angle);
                                float sin = (float)Math.Sin(angle);
                                g.DrawLine(
                                    pen,
                                    cx + (cos * midR),
                                    cy + (sin * midR),
                                    cx + (cos * outerR),
                                    cy + (sin * outerR));
                            }
                        }
                        break;

                    case ButtonIcon.Minimize:
                        g.DrawLine(pen, r.X + (r.Width * 0.18f), r.Y + (r.Height * 0.62f), r.X + (r.Width * 0.82f), r.Y + (r.Height * 0.62f));
                        break;

                    case ButtonIcon.Back:
                        {
                            float leftX = r.X + (r.Width * 0.20f);
                            float rightX = r.X + (r.Width * 0.82f);
                            float head = r.Width * 0.24f;
                            g.DrawLine(pen, leftX, cy, rightX, cy);
                            g.DrawLines(pen, new PointF[]
                            {
                                new PointF(leftX + head, cy - head),
                                new PointF(leftX, cy),
                                new PointF(leftX + head, cy + head)
                            });
                        }
                        break;

                    case ButtonIcon.Shield:
                        {
                            PointF[] pts = new PointF[]
                            {
                                new PointF(cx, r.Y + (r.Height * 0.08f)),
                                new PointF(r.X + (r.Width * 0.85f), r.Y + (r.Height * 0.24f)),
                                new PointF(r.X + (r.Width * 0.81f), r.Y + (r.Height * 0.61f)),
                                new PointF(cx, r.Y + (r.Height * 0.92f)),
                                new PointF(r.X + (r.Width * 0.19f), r.Y + (r.Height * 0.61f)),
                                new PointF(r.X + (r.Width * 0.15f), r.Y + (r.Height * 0.24f))
                            };
                            g.DrawPolygon(pen, pts);
                        }
                        break;

                    case ButtonIcon.Refresh:
                        {
                            RectangleF arcR = new RectangleF(
                                r.X + (r.Width * 0.14f),
                                r.Y + (r.Height * 0.14f),
                                r.Width * 0.72f,
                                r.Height * 0.72f);
                            g.DrawArc(pen, arcR, -50.0f, 290.0f);
                            float ax = r.X + (r.Width * 0.78f);
                            float ay = r.Y + (r.Height * 0.26f);
                            float arm = r.Width * 0.18f;
                            g.DrawLines(pen, new PointF[]
                            {
                                new PointF(ax - arm, ay),
                                new PointF(ax, ay),
                                new PointF(ax, ay - arm)
                            });
                        }
                        break;

                    case ButtonIcon.Check:
                        g.DrawLines(pen, new PointF[]
                        {
                            new PointF(r.X + (r.Width * 0.18f), r.Y + (r.Height * 0.54f)),
                            new PointF(r.X + (r.Width * 0.41f), r.Y + (r.Height * 0.76f)),
                            new PointF(r.X + (r.Width * 0.84f), r.Y + (r.Height * 0.26f))
                        });
                        break;

                    case ButtonIcon.Alert:
                        {
                            PointF[] tri = new PointF[]
                            {
                                new PointF(cx, r.Y + (r.Height * 0.12f)),
                                new PointF(r.X + (r.Width * 0.90f), r.Y + (r.Height * 0.86f)),
                                new PointF(r.X + (r.Width * 0.10f), r.Y + (r.Height * 0.86f))
                            };
                            g.DrawPolygon(pen, tri);
                            g.DrawLine(pen, cx, r.Y + (r.Height * 0.39f), cx, r.Y + (r.Height * 0.62f));
                            float dot = Math.Max(1.6f, stroke);
                            g.FillEllipse(Theme.GetBrush(color), cx - (dot * 0.5f), r.Y + (r.Height * 0.74f) - (dot * 0.5f), dot, dot);
                        }
                        break;
                }
            }
        }
    }

    public sealed class SegmentedControl : Control
    {
        private string[] _items = new string[0];
        private int _selectedIndex = -1;
        private int _hoverIndex = -1;
        private int _cornerRadius = 8;
        private bool _useAccentActive;

        public event EventHandler SelectedIndexChanged;

        public SegmentedControl()
        {
            this.DoubleBuffered = true;
            this.TabStop = true;
            this.Font = Theme.FontBody;
            this.Cursor = Cursors.Hand;
            this.SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);
        }

        public string[] Items
        {
            get { return _items; }
            set { SetItems(value, _selectedIndex >= 0 ? _selectedIndex : 0); }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int next;
                if (_items == null || _items.Length == 0)
                {
                    next = -1;
                }
                else
                {
                    next = Math.Max(0, Math.Min(_items.Length - 1, value));
                }

                if (_selectedIndex != next)
                {
                    _selectedIndex = next;
                    this.Invalidate();
                    OnSelectedIndexChanged(EventArgs.Empty);
                }
            }
        }

        public string SelectedItem
        {
            get
            {
                if (_items != null && _selectedIndex >= 0 && _selectedIndex < _items.Length)
                {
                    return _items[_selectedIndex];
                }
                return null;
            }
        }

        public bool UseAccentActive
        {
            get { return _useAccentActive; }
            set
            {
                if (_useAccentActive != value)
                {
                    _useAccentActive = value;
                    this.Invalidate();
                }
            }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set
            {
                int next = value < 0 ? 0 : value;
                if (_cornerRadius != next)
                {
                    _cornerRadius = next;
                    this.Invalidate();
                }
            }
        }

        public void SetItems(params string[] items)
        {
            SetItems(items, 0);
        }

        public void SetItems(string[] items, int selectedIndex)
        {
            _items = items ?? new string[0];
            _hoverIndex = -1;
            int clamped = _items.Length == 0
                ? -1
                : Math.Max(0, Math.Min(_items.Length - 1, selectedIndex));
            bool changed = _selectedIndex != clamped;
            _selectedIndex = clamped;
            this.Invalidate();
            if (changed)
            {
                OnSelectedIndexChanged(EventArgs.Empty);
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Left || key == Keys.Right || key == Keys.Home || key == Keys.End)
            {
                return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (_items != null && _items.Length > 0 && this.Enabled)
            {
                if (e.KeyCode == Keys.Left)
                {
                    SelectedIndex = (_selectedIndex <= 0) ? _items.Length - 1 : _selectedIndex - 1;
                    e.Handled = true;
                    return;
                }
                if (e.KeyCode == Keys.Right)
                {
                    SelectedIndex = (_selectedIndex >= _items.Length - 1) ? 0 : _selectedIndex + 1;
                    e.Handled = true;
                    return;
                }
                if (e.KeyCode == Keys.Home)
                {
                    SelectedIndex = 0;
                    e.Handled = true;
                    return;
                }
                if (e.KeyCode == Keys.End)
                {
                    SelectedIndex = _items.Length - 1;
                    e.Handled = true;
                    return;
                }
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = HitTestSegment(e.X);
            if (_hoverIndex != idx)
            {
                _hoverIndex = idx;
                this.Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                this.Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && this.Enabled)
            {
                if (this.CanFocus)
                {
                    this.Focus();
                }
                int idx = HitTestSegment(e.X);
                if (idx >= 0)
                {
                    SelectedIndex = idx;
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            this.Cursor = this.Enabled ? Cursors.Hand : Cursors.Default;
            if (!this.Enabled)
            {
                _hoverIndex = -1;
            }
            this.Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Fully painted in OnPaint.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parentBg = Theme.ResolveParentBackColor(this);
            g.Clear(parentBg);

            if (this.Width < 8 || this.Height < 8)
            {
                return;
            }

            float outerRadius = Theme.ScaleF(this, _cornerRadius);
            RectangleF outerRect = new RectangleF(0.5f, 0.5f, this.Width - 1.5f, this.Height - 1.5f);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath outerPath = Theme.CreateRoundedRect(outerRect, outerRadius))
            {
                g.FillPath(Theme.BrushBgInput, outerPath);
                g.DrawPath(Theme.PenBorderSubtle, outerPath);
            }

            int count = _items != null ? _items.Length : 0;
            if (count == 0)
            {
                return;
            }

            int pad = Theme.Scale(this, 3);
            int innerX = pad;
            int innerY = pad;
            int innerW = Math.Max(1, this.Width - (pad * 2));
            int innerH = Math.Max(1, this.Height - (pad * 2));
            float innerRadius = Math.Max(3.0f, outerRadius - pad);
            Font font = this.Font ?? Theme.FontBody;

            for (int i = 0; i < count; i++)
            {
                int segLeft = innerX + ((innerW * i) / count);
                int segRight = innerX + ((innerW * (i + 1)) / count);
                Rectangle segRect = new Rectangle(segLeft, innerY, Math.Max(1, segRight - segLeft), innerH);

                bool isSelected = (i == _selectedIndex);
                bool isHovered = (this.Enabled && i == _hoverIndex && !isSelected);

                if (isSelected)
                {
                    Color segFill = _useAccentActive ? Theme.AccentSoftBg : Theme.BgElevated;
                    Color segBorder = _useAccentActive ? Theme.AccentPrimary : Theme.BorderStrong;
                    if (Theme.IsHighContrast)
                    {
                        segFill = SystemColors.Highlight;
                        segBorder = SystemColors.HighlightText;
                    }

                    RectangleF rf = new RectangleF(segRect.X + 0.5f, segRect.Y + 0.5f, segRect.Width - 1.5f, segRect.Height - 1.5f);
                    using (GraphicsPath segPath = Theme.CreateRoundedRect(rf, innerRadius))
                    {
                        g.FillPath(Theme.GetBrush(segFill), segPath);
                        g.DrawPath(Theme.GetPen(segBorder, 1.0f), segPath);
                    }
                }
                else if (isHovered)
                {
                    RectangleF rf = new RectangleF(segRect.X + 0.5f, segRect.Y + 0.5f, segRect.Width - 1.5f, segRect.Height - 1.5f);
                    using (GraphicsPath segPath = Theme.CreateRoundedRect(rf, innerRadius))
                    {
                        g.FillPath(Theme.BrushBgSurface, segPath);
                    }
                }
                else if (i > 0 && (i - 1) != _selectedIndex && (i - 1) != _hoverIndex)
                {
                    int divMargin = Math.Max(4, innerH / 4);
                    g.DrawLine(Theme.PenBorderSubtle, segRect.Left, innerY + divMargin, segRect.Left, innerY + innerH - divMargin);
                }

                Color textCol;
                if (!this.Enabled)
                {
                    textCol = Theme.TextMuted;
                }
                else if (isSelected)
                {
                    textCol = Theme.IsHighContrast ? SystemColors.HighlightText : Theme.TextPrimary;
                }
                else if (isHovered)
                {
                    textCol = Theme.TextPrimary;
                }
                else
                {
                    textCol = Theme.TextSecondary;
                }

                int textPad = Theme.Scale(this, 6);
                Rectangle textRect = new Rectangle(segRect.X + textPad, segRect.Y, Math.Max(1, segRect.Width - (textPad * 2)), segRect.Height);
                TextRenderer.DrawText(
                    g,
                    _items[i] ?? string.Empty,
                    font,
                    textRect,
                    textCol,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            if (this.Focused && this.ShowFocusCues && this.Enabled)
            {
                RectangleF focusRect = new RectangleF(1.5f, 1.5f, this.Width - 3.5f, this.Height - 3.5f);
                using (GraphicsPath focusPath = Theme.CreateRoundedRect(focusRect, Math.Max(2.0f, outerRadius - 1.0f)))
                {
                    g.DrawPath(Theme.GetPen(Theme.AccentPrimary, 1.25f), focusPath);
                }
            }
        }

        private int HitTestSegment(int x)
        {
            int count = _items != null ? _items.Length : 0;
            if (count == 0)
            {
                return -1;
            }
            int pad = Theme.Scale(this, 3);
            int innerW = Math.Max(1, this.Width - (pad * 2));
            if (x < pad || x > this.Width - pad)
            {
                return -1;
            }
            int idx = ((x - pad) * count) / innerW;
            return Math.Max(0, Math.Min(count - 1, idx));
        }

        private void OnSelectedIndexChanged(EventArgs e)
        {
            EventHandler handler = SelectedIndexChanged;
            if (handler != null)
            {
                handler(this, e);
            }
        }
    }

    public sealed class CalmCheckBox : CheckBox
    {
        private bool _hovered;

        public CalmCheckBox()
        {
            this.DoubleBuffered = true;
            this.Font = Theme.FontBody;
            this.ForeColor = Theme.TextPrimary;
            this.Cursor = Cursors.Hand;
            this.UseMnemonic = false;
            this.SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            int boxSize = Theme.Scale(this, 16);
            int gap = Theme.Scale(this, 8);
            Size textSz = TextRenderer.MeasureText(
                this.Text ?? string.Empty,
                this.Font ?? Theme.FontBody,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            int w = boxSize + gap + textSz.Width + Theme.Scale(this, 6);
            int h = Math.Max(boxSize + Theme.Scale(this, 6), textSz.Height + Theme.Scale(this, 6));
            return new Size(w, h);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            this.Cursor = this.Enabled ? Cursors.Hand : Cursors.Default;
            if (!this.Enabled)
            {
                _hovered = false;
            }
            this.Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            this.Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            this.Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Fully painted in OnPaint.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color bg = (this.BackColor != Color.Empty && this.BackColor != Color.Transparent)
                ? this.BackColor
                : Theme.ResolveParentBackColor(this);
            g.Clear(bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int boxSize = Theme.Scale(this, 16);
            int boxY = Math.Max(1, (this.Height - boxSize) / 2);
            RectangleF boxRect = new RectangleF(1.0f, boxY, boxSize, boxSize);

            Color boxFill;
            Color boxBorder;
            if (!this.Enabled)
            {
                boxFill = this.Checked ? Theme.AccentSoftBg : Theme.BgInput;
                boxBorder = Theme.BorderSubtle;
            }
            else if (this.Checked)
            {
                boxFill = _hovered ? Theme.AccentHover : Theme.AccentPrimary;
                boxBorder = boxFill;
            }
            else
            {
                boxFill = Theme.BgInput;
                boxBorder = _hovered ? Theme.TextSecondary : Theme.BorderStrong;
            }

            float radius = Theme.ScaleF(this, 4.0f);
            using (GraphicsPath boxPath = Theme.CreateRoundedRect(boxRect, radius))
            {
                g.FillPath(Theme.GetBrush(boxFill), boxPath);
                g.DrawPath(Theme.GetPen(boxBorder, 1.0f), boxPath);
            }

            if (this.Checked)
            {
                Color checkColor = this.Enabled ? Theme.TextOnAccent : Theme.TextMuted;
                float penW = Math.Max(1.6f, Theme.ScaleF(this, 1.8f));
                using (Pen checkPen = new Pen(checkColor, penW))
                {
                    checkPen.StartCap = LineCap.Round;
                    checkPen.EndCap = LineCap.Round;
                    checkPen.LineJoin = LineJoin.Round;
                    PointF p1 = new PointF(boxRect.X + (boxSize * 0.22f), boxRect.Y + (boxSize * 0.52f));
                    PointF p2 = new PointF(boxRect.X + (boxSize * 0.42f), boxRect.Y + (boxSize * 0.72f));
                    PointF p3 = new PointF(boxRect.X + (boxSize * 0.78f), boxRect.Y + (boxSize * 0.30f));
                    g.DrawLines(checkPen, new PointF[] { p1, p2, p3 });
                }
            }

            if (this.Focused && this.ShowFocusCues && this.Enabled)
            {
                RectangleF focusBox = new RectangleF(boxRect.X - 1.0f, boxRect.Y - 1.0f, boxRect.Width + 2.0f, boxRect.Height + 2.0f);
                using (GraphicsPath focusPath = Theme.CreateRoundedRect(focusBox, radius + 1.0f))
                {
                    g.DrawPath(Theme.GetPen(Theme.AccentPrimary, 1.0f), focusPath);
                }
            }

            int gap = Theme.Scale(this, 8);
            int textX = (int)Math.Ceiling(boxRect.Right) + gap;
            Rectangle textRect = new Rectangle(textX, 0, Math.Max(1, this.Width - textX), this.Height);
            Color textColor = this.Enabled
                ? (this.Checked ? Theme.TextPrimary : Theme.TextSecondary)
                : Theme.TextMuted;

            TextRenderer.DrawText(
                g,
                this.Text ?? string.Empty,
                this.Font ?? Theme.FontBody,
                textRect,
                textColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    public sealed class CalmComboBox : ComboBox
    {
        private const int WmPaint = 0x000F;
        private const int WmEraseBkgnd = 0x0014;
        private const int WmPrint = 0x0317;
        private const int WmPrintClient = 0x0318;

        [StructLayout(LayoutKind.Sequential)]
        private struct RectNative
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PaintStruct
        {
            public IntPtr hdc;
            public int fErase;
            public RectNative rcPaint;
            public int fRestore;
            public int fIncUpdate;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
            public byte[] rgbReserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ComboBoxInfo
        {
            public int cbSize;
            public RectNative rcItem;
            public RectNative rcButton;
            public int stateButton;
            public IntPtr hwndCombo;
            public IntPtr hwndEdit;
            public IntPtr hwndList;
        }

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr BeginPaint(IntPtr hWnd, ref PaintStruct lpPaint);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool EndPaint(IntPtr hWnd, ref PaintStruct lpPaint);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool GetComboBoxInfo(IntPtr hwndCombo, ref ComboBoxInfo info);

        private Bitmap _backBuffer;
        private bool _hovered;
        private bool _listThemed;

        public CalmComboBox()
        {
            this.DoubleBuffered = true;
            this.DropDownStyle = ComboBoxStyle.DropDownList;
            this.DrawMode = DrawMode.OwnerDrawFixed;
            this.FlatStyle = FlatStyle.Flat;
            this.BackColor = Theme.BgInput;
            this.ForeColor = Theme.TextPrimary;
            this.Font = Theme.FontBody;
            this.IntegralHeight = false;
            this.MaxDropDownItems = 10;
            Theme.ApplyDarkScrollbar(this);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            this.ItemHeight = Math.Max(20, Theme.Scale(this, 24));
            _listThemed = false;
            Theme.ApplyDarkScrollbar(this);
            TryThemeDropDownList();
        }

        protected override void OnDropDown(EventArgs e)
        {
            TryThemeDropDownList();
            this.Invalidate();
            base.OnDropDown(e);
        }

        protected override void OnDropDownClosed(EventArgs e)
        {
            this.Invalidate();
            base.OnDropDownClosed(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            this.Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            this.Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            this.Invalidate();
            base.OnSelectedIndexChanged(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!this.Enabled)
            {
                _hovered = false;
            }
            this.Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            Graphics g = e.Graphics;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color bg = selected ? Theme.BgElevatedHover : Theme.BgSurface;
            Color fg = (!this.Enabled)
                ? Theme.TextMuted
                : (selected && Theme.IsHighContrast ? SystemColors.HighlightText : Theme.TextPrimary);

            g.FillRectangle(Theme.GetBrush(bg), e.Bounds);

            if (e.Index >= 0 && e.Index < this.Items.Count)
            {
                string text = this.GetItemText(this.Items[e.Index]);
                int padX = Theme.Scale(this, 8);
                Rectangle textRect = new Rectangle(
                    e.Bounds.X + padX,
                    e.Bounds.Y,
                    Math.Max(1, e.Bounds.Width - (padX * 2)),
                    e.Bounds.Height);
                TextRenderer.DrawText(
                    g,
                    text,
                    this.Font ?? Theme.FontBody,
                    textRect,
                    fg,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmEraseBkgnd)
            {
                m.Result = (IntPtr)1;
                return;
            }

            if (m.Msg == WmPaint && this.DropDownStyle == ComboBoxStyle.DropDownList && this.IsHandleCreated)
            {
                PaintComboBoxFace();
                return;
            }

            if ((m.Msg == WmPrintClient || m.Msg == WmPrint) &&
                this.DropDownStyle == ComboBoxStyle.DropDownList &&
                m.WParam != IntPtr.Zero &&
                this.Width > 2 &&
                this.Height > 2)
            {
                try
                {
                    int w = this.Width;
                    int h = this.Height;
                    if (_backBuffer == null || _backBuffer.Width != w || _backBuffer.Height != h)
                    {
                        if (_backBuffer != null)
                        {
                            _backBuffer.Dispose();
                        }
                        _backBuffer = new Bitmap(w, h);
                    }
                    using (Graphics bg = Graphics.FromImage(_backBuffer))
                    {
                        DrawFace(bg, w, h);
                    }
                    using (Graphics g = Graphics.FromHdc(m.WParam))
                    {
                        g.DrawImageUnscaled(_backBuffer, 0, 0);
                    }
                }
                catch
                {
                }
                return;
            }

            base.WndProc(ref m);
        }

        private void PaintComboBoxFace()
        {
            PaintStruct ps = new PaintStruct();
            IntPtr hdc = BeginPaint(this.Handle, ref ps);
            try
            {
                int w = this.Width;
                int h = this.Height;
                if (hdc == IntPtr.Zero || w <= 2 || h <= 2)
                {
                    return;
                }

                if (_backBuffer == null || _backBuffer.Width != w || _backBuffer.Height != h)
                {
                    if (_backBuffer != null)
                    {
                        _backBuffer.Dispose();
                    }
                    _backBuffer = new Bitmap(w, h);
                }

                using (Graphics bg = Graphics.FromImage(_backBuffer))
                {
                    DrawFace(bg, w, h);
                }

                using (Graphics screenG = Graphics.FromHdc(hdc))
                {
                    screenG.DrawImageUnscaled(_backBuffer, 0, 0);
                }
            }
            catch
            {
            }
            finally
            {
                EndPaint(this.Handle, ref ps);
            }
        }

        private void DrawFace(Graphics g, int w, int h)
        {
            Color fill = this.Enabled ? Theme.BgInput : Theme.BgSurface;
            Color border;
            if (!this.Enabled)
            {
                border = Theme.BorderSubtle;
            }
            else if (this.DroppedDown || this.Focused)
            {
                border = Theme.AccentPrimary;
            }
            else if (_hovered)
            {
                border = Theme.BorderStrong;
            }
            else
            {
                border = Theme.BorderSubtle;
            }

            g.FillRectangle(Theme.GetBrush(fill), 0, 0, w, h);

            int arrowAreaW = Theme.Scale(this, 26);
            int padLeft = Theme.Scale(this, 9);
            string displayText = (this.SelectedIndex >= 0 && this.SelectedIndex < this.Items.Count)
                ? this.GetItemText(this.Items[this.SelectedIndex])
                : this.Text;

            Rectangle textRect = new Rectangle(
                padLeft,
                1,
                Math.Max(1, w - padLeft - arrowAreaW - Theme.Scale(this, 4)),
                Math.Max(1, h - 2));

            TextRenderer.DrawText(
                g,
                displayText ?? string.Empty,
                this.Font ?? Theme.FontBody,
                textRect,
                this.Enabled ? Theme.TextPrimary : Theme.TextMuted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Crisp vector chevron
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = w - (arrowAreaW * 0.5f);
            float cy = h * 0.5f;
            float halfW = Theme.ScaleF(this, 4.0f);
            float halfH = Theme.ScaleF(this, 2.2f);
            Color chevronCol = this.Enabled ? (_hovered || this.DroppedDown ? Theme.TextPrimary : Theme.TextSecondary) : Theme.TextMuted;
            using (Pen chevPen = new Pen(chevronCol, Math.Max(1.4f, Theme.ScaleF(this, 1.5f))))
            {
                chevPen.StartCap = LineCap.Round;
                chevPen.EndCap = LineCap.Round;
                chevPen.LineJoin = LineJoin.Round;
                g.DrawLines(chevPen, new PointF[]
                {
                    new PointF(cx - halfW, cy - (halfH * 0.5f)),
                    new PointF(cx, cy + (halfH * 0.7f)),
                    new PointF(cx + halfW, cy - (halfH * 0.5f))
                });
            }

            g.SmoothingMode = SmoothingMode.None;
            g.DrawRectangle(Theme.GetPen(border, 1.0f), 0, 0, w - 1, h - 1);
        }

        private void TryThemeDropDownList()
        {
            if (_listThemed || !this.IsHandleCreated)
            {
                return;
            }

            try
            {
                ComboBoxInfo info = new ComboBoxInfo();
                info.cbSize = Marshal.SizeOf(typeof(ComboBoxInfo));
                if (GetComboBoxInfo(this.Handle, ref info) && info.hwndList != IntPtr.Zero)
                {
                    Theme.ApplyDarkScrollbarToHandle(info.hwndList);
                    _listThemed = true;
                }
            }
            catch
            {
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _backBuffer != null)
            {
                _backBuffer.Dispose();
                _backBuffer = null;
            }
            base.Dispose(disposing);
        }
    }

    public sealed class CalmProgressBar : Control
    {
        private int _minimum;
        private int _maximum = 100;
        private int _value;
        private bool _indeterminate;
        private int _barThickness = 6;
        private Color _fillColor = Color.Empty;
        private float _pulsePhase;
        private Timer _pulseTimer;

        public CalmProgressBar()
        {
            this.DoubleBuffered = true;
            this.TabStop = false;
            this.Height = 6;
            this.SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
        }

        public int Minimum
        {
            get { return _minimum; }
            set
            {
                if (_minimum != value)
                {
                    _minimum = value;
                    if (_maximum < _minimum) _maximum = _minimum;
                    if (_value < _minimum) _value = _minimum;
                    this.Invalidate();
                }
            }
        }

        public int Maximum
        {
            get { return _maximum; }
            set
            {
                int next = value < _minimum ? _minimum : value;
                if (_maximum != next)
                {
                    _maximum = next;
                    if (_value > _maximum) _value = _maximum;
                    this.Invalidate();
                }
            }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Math.Max(_minimum, Math.Min(_maximum, value));
                if (_value != clamped)
                {
                    _value = clamped;
                    this.Invalidate();
                }
            }
        }

        public bool Indeterminate
        {
            get { return _indeterminate; }
            set
            {
                if (_indeterminate != value)
                {
                    _indeterminate = value;
                    SyncPulseTimer();
                    this.Invalidate();
                }
            }
        }

        public int BarThickness
        {
            get { return _barThickness; }
            set
            {
                int next = Math.Max(2, value);
                if (_barThickness != next)
                {
                    _barThickness = next;
                    this.Invalidate();
                }
            }
        }

        public Color FillColor
        {
            get { return _fillColor.IsEmpty ? Theme.AccentPrimary : _fillColor; }
            set
            {
                if (_fillColor != value)
                {
                    _fillColor = value;
                    this.Invalidate();
                }
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            SyncPulseTimer();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SyncPulseTimer();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            StopPulseTimer();
            base.OnHandleDestroyed(e);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Fully painted in OnPaint.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parentBg = Theme.ResolveParentBackColor(this);
            g.Clear(parentBg);

            if (this.Width < 4 || this.Height < 2)
            {
                return;
            }

            float barH = Math.Min(this.Height, Theme.ScaleF(this, _barThickness));
            if (barH < 2.0f) barH = this.Height;
            float barY = (this.Height - barH) * 0.5f;
            float radius = barH * 0.5f;
            RectangleF trackRect = new RectangleF(0.0f, barY, this.Width - 0.5f, barH);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath trackPath = Theme.CreateRoundedRect(trackRect, radius))
            {
                g.FillPath(Theme.BrushBgInput, trackPath);

                Region oldClip = g.Clip;
                g.SetClip(trackPath, CombineMode.Intersect);
                try
                {
                    SolidBrush fillBrush = Theme.GetBrush(FillColor);
                    if (_indeterminate)
                    {
                        float segW = Math.Max(barH * 2.0f, trackRect.Width * 0.30f);
                        float travel = trackRect.Width + segW;
                        float eased = 0.5f - (0.5f * (float)Math.Cos(_pulsePhase * Math.PI));
                        float segX = trackRect.X - segW + (eased * travel);
                        RectangleF segRect = new RectangleF(segX, barY, segW, barH);
                        using (GraphicsPath segPath = Theme.CreateRoundedRect(segRect, radius))
                        {
                            g.FillPath(fillBrush, segPath);
                        }
                    }
                    else
                    {
                        int range = _maximum - _minimum;
                        float fraction = range > 0 ? ((float)(_value - _minimum) / (float)range) : 0.0f;
                        if (fraction > 0.0f)
                        {
                            float fillW = Math.Max(barH, trackRect.Width * Math.Min(1.0f, fraction));
                            RectangleF fillRect = new RectangleF(trackRect.X, barY, fillW, barH);
                            using (GraphicsPath fillPath = Theme.CreateRoundedRect(fillRect, radius))
                            {
                                g.FillPath(fillBrush, fillPath);
                            }
                        }
                    }
                }
                finally
                {
                    g.Clip = oldClip;
                }
            }
        }

        private void SyncPulseTimer()
        {
            if (_indeterminate && this.Visible && this.IsHandleCreated && !this.IsDisposed)
            {
                if (_pulseTimer == null)
                {
                    _pulseTimer = new Timer();
                    _pulseTimer.Interval = 30;
                    _pulseTimer.Tick += OnPulseTick;
                }
                if (!_pulseTimer.Enabled)
                {
                    _pulseTimer.Start();
                }
            }
            else
            {
                StopPulseTimer();
            }
        }

        private void StopPulseTimer()
        {
            if (_pulseTimer != null && _pulseTimer.Enabled)
            {
                _pulseTimer.Stop();
            }
        }

        private void OnPulseTick(object sender, EventArgs e)
        {
            _pulsePhase += 0.032f;
            if (_pulsePhase >= 1.0f)
            {
                _pulsePhase -= 1.0f;
            }
            this.Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _pulseTimer != null)
            {
                _pulseTimer.Stop();
                _pulseTimer.Tick -= OnPulseTick;
                _pulseTimer.Dispose();
                _pulseTimer = null;
            }
            base.Dispose(disposing);
        }
    }

    public sealed class CalmDataGridView : DataGridView
    {
        private string _emptyStateText;
        private bool _dpiSized;

        public CalmDataGridView()
        {
            this.DoubleBuffered = true;
            this.BorderStyle = BorderStyle.None;
            this.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            this.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            this.EnableHeadersVisualStyles = false;
            this.RowHeadersVisible = false;
            this.AllowUserToAddRows = false;
            this.AllowUserToDeleteRows = false;
            this.AllowUserToResizeRows = false;
            this.ReadOnly = true;
            this.MultiSelect = false;
            this.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            this.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            this.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            ApplyCalmTheme();
            Theme.ApplyDarkScrollbar(this);
        }

        public string EmptyStateText
        {
            get { return _emptyStateText; }
            set
            {
                if (!string.Equals(_emptyStateText, value, StringComparison.Ordinal))
                {
                    _emptyStateText = value;
                    this.Invalidate();
                }
            }
        }

        public void ApplyCalmTheme()
        {
            this.BackgroundColor = Theme.BgSurface;
            this.GridColor = Theme.BorderSubtle;
            this.Font = Theme.FontBody;

            this.ColumnHeadersDefaultCellStyle.BackColor = Theme.BgCanvas;
            this.ColumnHeadersDefaultCellStyle.ForeColor = Theme.TextSecondary;
            this.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.BgCanvas;
            this.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.TextSecondary;
            this.ColumnHeadersDefaultCellStyle.Font = Theme.FontCaption;
            this.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            this.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 8, 0);

            this.DefaultCellStyle.BackColor = Theme.BgSurface;
            this.DefaultCellStyle.ForeColor = Theme.TextPrimary;
            this.DefaultCellStyle.SelectionBackColor = Theme.BgElevated;
            this.DefaultCellStyle.SelectionForeColor = Theme.IsHighContrast ? SystemColors.HighlightText : Theme.TextPrimary;
            this.DefaultCellStyle.Font = Theme.FontBody;
            this.DefaultCellStyle.Padding = new Padding(8, 0, 8, 0);

            this.RowsDefaultCellStyle.BackColor = Theme.BgSurface;
            this.RowsDefaultCellStyle.ForeColor = Theme.TextPrimary;
            this.AlternatingRowsDefaultCellStyle.BackColor = Theme.BgSurface;
            this.AlternatingRowsDefaultCellStyle.ForeColor = Theme.TextPrimary;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!_dpiSized)
            {
                this.ColumnHeadersHeight = Theme.Scale(this, 32);
                this.RowTemplate.Height = Theme.Scale(this, 34);
                _dpiSized = true;
            }
            Theme.ApplyDarkScrollbar(this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            if (this.ColumnHeadersVisible && this.ColumnHeadersHeight > 0)
            {
                int headerBottom = this.ColumnHeadersHeight - 1;
                e.Graphics.DrawLine(Theme.PenBorderSubtle, 0, headerBottom, this.ClientSize.Width - 1, headerBottom);
            }

            if (this.Rows.Count == 0 && !string.IsNullOrEmpty(_emptyStateText))
            {
                int top = this.ColumnHeadersVisible ? this.ColumnHeadersHeight : 0;
                int h = Math.Max(0, this.ClientSize.Height - top);
                int pad = Theme.Scale(this, 24);
                if (h > Theme.Scale(this, 32) && this.ClientSize.Width > (pad * 2) + 20)
                {
                    Rectangle rect = new Rectangle(pad, top, this.ClientSize.Width - (pad * 2), h);
                    TextRenderer.DrawText(
                        e.Graphics,
                        _emptyStateText,
                        Theme.FontBody,
                        rect,
                        Theme.TextMuted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                }
            }
        }
    }

    public sealed class CalmToolStripRenderer : ToolStripProfessionalRenderer
    {
        public CalmToolStripRenderer()
            : base(new CalmColorTable())
        {
            this.RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.FillRectangle(Theme.BrushBgSurface, e.AffectedBounds);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            Rectangle rect = new Rectangle(3, 1, Math.Max(1, e.Item.Width - 6), Math.Max(1, e.Item.Height - 2));
            if (e.Item.Enabled && (e.Item.Selected || e.Item.Pressed))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = Theme.CreateRoundedRect(rect, 4))
                {
                    e.Graphics.FillPath(Theme.BrushBgElevated, path);
                }
            }
            else
            {
                e.Graphics.FillRectangle(Theme.BrushBgSurface, e.Item.ContentRectangle);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (!e.Item.Enabled)
            {
                e.TextColor = Theme.TextMuted;
            }
            else if (IsDangerItem(e.Item))
            {
                e.TextColor = Theme.Danger;
            }
            else if (e.Item.ForeColor == Theme.Warning)
            {
                e.TextColor = Theme.Warning;
            }
            else if (e.Item.Selected && Theme.IsHighContrast)
            {
                e.TextColor = SystemColors.HighlightText;
            }
            else
            {
                e.TextColor = Theme.TextPrimary;
            }

            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            float scale = Theme.GetDpiScale(e.ToolStrip);
            int inset = Math.Max(2, Theme.Scale(scale, 2));
            Rectangle box = new Rectangle(
                e.ImageRectangle.X + inset,
                e.ImageRectangle.Y + inset,
                Math.Max(8, e.ImageRectangle.Width - (inset * 2)),
                Math.Max(8, e.ImageRectangle.Height - (inset * 2)));

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath boxPath = Theme.CreateRoundedRect(box, Math.Max(2, Theme.Scale(scale, 3))))
            {
                g.FillPath(Theme.BrushAccentSoftBg, boxPath);
                g.DrawPath(Theme.PenAccentPrimary, boxPath);
            }

            float stroke = Math.Max(1.6f, 1.8f * scale);
            using (Pen checkPen = new Pen(Theme.AccentPrimary, stroke))
            {
                checkPen.StartCap = LineCap.Round;
                checkPen.EndCap = LineCap.Round;
                checkPen.LineJoin = LineJoin.Round;
                PointF p1 = new PointF(box.Left + (box.Width * 0.22f), box.Top + (box.Height * 0.52f));
                PointF p2 = new PointF(box.Left + (box.Width * 0.43f), box.Top + (box.Height * 0.72f));
                PointF p3 = new PointF(box.Left + (box.Width * 0.78f), box.Top + (box.Height * 0.30f));
                g.DrawLines(checkPen, new PointF[] { p1, p2, p3 });
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item.Enabled ? Theme.TextSecondary : Theme.TextMuted;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            e.Graphics.DrawLine(Theme.PenBorderSubtle, 8, y, e.Item.Width - 8, y);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            e.Graphics.DrawRectangle(
                Theme.PenBorderStrong,
                0,
                0,
                e.AffectedBounds.Width - 1,
                e.AffectedBounds.Height - 1);
        }

        private static bool IsDangerItem(ToolStripItem item)
        {
            if (item == null)
            {
                return false;
            }
            if (item.ForeColor == Theme.Danger)
            {
                return true;
            }
            string tag = item.Tag as string;
            return !string.IsNullOrEmpty(tag) && string.Equals(tag, "danger", StringComparison.OrdinalIgnoreCase);
        }

        private sealed class CalmColorTable : ProfessionalColorTable
        {
            public override Color MenuItemSelected { get { return Theme.BgElevated; } }
            public override Color MenuItemSelectedGradientBegin { get { return Theme.BgElevated; } }
            public override Color MenuItemSelectedGradientEnd { get { return Theme.BgElevated; } }
            public override Color MenuItemPressedGradientBegin { get { return Theme.BgElevated; } }
            public override Color MenuItemPressedGradientEnd { get { return Theme.BgElevated; } }
            public override Color MenuItemBorder { get { return Theme.BorderStrong; } }
            public override Color MenuBorder { get { return Theme.BorderStrong; } }
            public override Color ToolStripDropDownBackground { get { return Theme.BgSurface; } }
            public override Color ImageMarginGradientBegin { get { return Theme.BgSurface; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.BgSurface; } }
            public override Color ImageMarginGradientEnd { get { return Theme.BgSurface; } }
            public override Color CheckBackground { get { return Theme.BgSurface; } }
            public override Color CheckSelectedBackground { get { return Theme.BgElevated; } }
            public override Color CheckPressedBackground { get { return Theme.BgElevated; } }
            public override Color SeparatorDark { get { return Theme.BorderSubtle; } }
            public override Color SeparatorLight { get { return Theme.BorderSubtle; } }
        }
    }

    public sealed class MiniOverlayForm : Form
    {
        private const int WsExTransparent = 0x00000020;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExLayered = 0x00080000;
        private const int WsExNoActivate = 0x08000000;
        private const int WmNcHitTest = 0x0084;
        private static readonly IntPtr HtTransparent = new IntPtr(-1);

        private bool _isRunning;
        private string _displayText;
        private string _stoppedText = "Kapalı";
        private bool _displayHooked;

        public MiniOverlayForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.AutoScaleMode = AutoScaleMode.None;
            this.BackColor = Theme.BgCanvas;
            this.ForeColor = Theme.TextPrimary;
            this.Font = Theme.FontCaption;
            this.Opacity = 0.86;
            this.DoubleBuffered = true;
            this.SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);

            _displayText = "SandDPI  " + _stoppedText;
            this.Size = new Size(Theme.Scale(this, 148), Theme.Scale(this, 28));

            try
            {
                SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
                _displayHooked = true;
            }
            catch
            {
            }

            PositionOnActiveMonitor();
        }

        public string StoppedText
        {
            get { return _stoppedText; }
            set
            {
                string next = string.IsNullOrEmpty(value) ? "Kapalı" : value;
                if (!string.Equals(_stoppedText, next, StringComparison.Ordinal))
                {
                    _stoppedText = next;
                    if (!_isRunning)
                    {
                        UpdateStatus(false, 0, null);
                    }
                }
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WsExTransparent | WsExLayered | WsExToolWindow | WsExNoActivate;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            PositionOnActiveMonitor();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmNcHitTest)
            {
                m.Result = HtTransparent;
                return;
            }
            base.WndProc(ref m);
        }

        public void PositionOnActiveMonitor()
        {
            try
            {
                Screen active = Screen.FromPoint(Cursor.Position);
                Rectangle wa = active != null
                    ? active.WorkingArea
                    : new Rectangle(0, 0, 1280, 800);
                int marginRight = Theme.Scale(this, 16);
                int marginTop = Theme.Scale(this, 14);
                this.Location = new Point(wa.Right - this.Width - marginRight, wa.Top + marginTop);
            }
            catch
            {
            }
        }

        public void UpdateStatus(bool running, int pingMs, string extraTag = null)
        {
            string trimmedTag = string.IsNullOrEmpty(extraTag) ? null : extraTag.Trim();
            string nextText;

            if (!running)
            {
                nextText = !string.IsNullOrEmpty(trimmedTag)
                    ? ("SandDPI  " + trimmedTag)
                    : ("SandDPI  " + _stoppedText);
            }
            else if (pingMs > 0 && !string.IsNullOrEmpty(trimmedTag))
            {
                nextText = string.Format("SandDPI  {0} ms  ·  {1}", pingMs, trimmedTag);
            }
            else if (pingMs > 0)
            {
                nextText = string.Format("SandDPI  {0} ms", pingMs);
            }
            else if (!string.IsNullOrEmpty(trimmedTag))
            {
                nextText = "SandDPI  " + trimmedTag;
            }
            else
            {
                nextText = "SandDPI";
            }

            if (_isRunning == running && string.Equals(_displayText, nextText, StringComparison.Ordinal))
            {
                return;
            }

            _isRunning = running;
            _displayText = nextText;

            int height = Theme.Scale(this, 28);
            Size measured = TextRenderer.MeasureText(
                _displayText,
                Theme.FontCaption,
                new Size(int.MaxValue, height),
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            int padLeft = Theme.Scale(this, 10);
            int dotSize = Math.Max(6, Theme.Scale(this, 6));
            int dotGap = Theme.Scale(this, 8);
            int padRight = Theme.Scale(this, 10);
            int desiredW = Math.Max(Theme.Scale(this, 112), Math.Min(Theme.Scale(this, 360), padLeft + dotSize + dotGap + measured.Width + padRight));

            if (this.Width != desiredW || this.Height != height)
            {
                this.Size = new Size(desiredW, height);
                PositionOnActiveMonitor();
            }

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
            g.DrawRectangle(Theme.GetPen(Theme.OverlayBorder, 1.0f), 0, 0, this.Width - 1, this.Height - 1);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            int dotSize = Math.Max(6, Theme.Scale(this, 6));
            int dotX = Theme.Scale(this, 10);
            int dotY = (this.Height - dotSize) / 2;
            SolidBrush dotBrush = _isRunning ? Theme.BrushAccentPrimary : Theme.BrushTextMuted;
            g.FillEllipse(dotBrush, dotX, dotY, dotSize, dotSize);

            int textX = dotX + dotSize + Theme.Scale(this, 8);
            Rectangle textRect = new Rectangle(textX, 0, Math.Max(1, this.Width - textX - Theme.Scale(this, 8)), this.Height);
            TextRenderer.DrawText(
                g,
                _displayText ?? "SandDPI",
                Theme.FontCaption,
                textRect,
                Theme.TextPrimary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            try
            {
                if (this.IsDisposed || !this.IsHandleCreated)
                {
                    return;
                }
                if (this.InvokeRequired)
                {
                    this.BeginInvoke((MethodInvoker)PositionOnActiveMonitor);
                }
                else
                {
                    PositionOnActiveMonitor();
                }
            }
            catch
            {
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _displayHooked)
            {
                try
                {
                    SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
                }
                catch
                {
                }
                _displayHooked = false;
            }
            base.Dispose(disposing);
        }
    }
}
