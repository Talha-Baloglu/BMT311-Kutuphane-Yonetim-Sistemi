using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KutuphaneYonetimSistemi.Forms
{
    public static class ThemeState
    {
        public static bool IsDarkMode { get; set; } = false;

        public static Color PageBg => IsDarkMode ? Color.FromArgb(11, 17, 32) : Color.FromArgb(241, 245, 249);
        public static Color CardBg => IsDarkMode ? Color.FromArgb(30, 41, 59) : Color.White;
        public static Color CardBorder => IsDarkMode ? Color.FromArgb(51, 65, 85) : Color.FromArgb(218, 226, 236);
        public static Color TextPrimary => IsDarkMode ? Color.FromArgb(248, 250, 252) : Color.FromArgb(15, 23, 42);
        public static Color TextMuted => IsDarkMode ? Color.FromArgb(148, 163, 184) : Color.FromArgb(100, 116, 139);
        public static Color InputBg => IsDarkMode ? Color.FromArgb(15, 23, 42) : Color.White;
    }

    public static class NativeRedraw
    {
        private const int WM_SETREDRAW = 0x000B;
        private const uint RDW_INVALIDATE = 0x0001;
        private const uint RDW_ERASE = 0x0004;
        private const uint RDW_ALLCHILDREN = 0x0080;
        private const uint RDW_UPDATENOW = 0x0100;
        private const uint RDW_FRAME = 0x0400;
        private const int DWMWA_TRANSITIONS_FORCEDISABLED = 3;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void DisableDwmTransitions(Control ctrl)
        {
            try
            {
                if (ctrl != null && ctrl.IsHandleCreated)
                {
                    int val = 1;
                    DwmSetWindowAttribute(ctrl.Handle, DWMWA_TRANSITIONS_FORCEDISABLED, ref val, sizeof(int));
                }
            }
            catch { }
        }

        public static void Suspend(Control ctrl)
        {
            if (ctrl != null && ctrl.IsHandleCreated)
            {
                SendMessage(ctrl.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            }
        }

        public static void Resume(Control ctrl)
        {
            if (ctrl != null && ctrl.IsHandleCreated)
            {
                SendMessage(ctrl.Handle, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
                RedrawWindow(ctrl.Handle, IntPtr.Zero, IntPtr.Zero,
                    RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW);
            }
        }

        public static void SuspendTree(Control root)
        {
            if (root == null || !root.IsHandleCreated) return;
            SendMessage(root.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            foreach (Control c in root.Controls)
            {
                if (c.Visible && (c is Panel || c is TableLayoutPanel || c is DataGridView))
                {
                    SuspendTree(c);
                }
            }
        }

        public static void ResumeTree(Control root, bool triggerRedraw = true)
        {
            if (root == null || !root.IsHandleCreated) return;
            foreach (Control c in root.Controls)
            {
                if (c.Visible && (c is Panel || c is TableLayoutPanel || c is DataGridView))
                {
                    ResumeTree(c, false);
                }
            }
            SendMessage(root.Handle, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
            if (triggerRedraw)
            {
                RedrawWindow(root.Handle, IntPtr.Zero, IntPtr.Zero,
                    RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW);
            }
        }

        public static GraphicsPath CreateRoundRectPath(RectangleF rect, float radius)
        {
            float d = radius * 2f;
            var path = new GraphicsPath();
            if (radius <= 0f || rect.Width <= d || rect.Height <= d)
            {
                path.AddRectangle(rect);
                path.CloseFigure();
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public class BufferedPanel : Panel
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool UseCompositedStyle { get; set; } = false;

        public BufferedPanel()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                if (UseCompositedStyle)
                {
                    cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED: Tüm alt kontrolleri tek karede (instant) birleştirir
                }
                return cp;
            }
        }
    }

    public class BufferedTableLayoutPanel : TableLayoutPanel
    {
        public BufferedTableLayoutPanel()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }
    }

    public class BufferedDataGridView : DataGridView
    {
        public BufferedDataGridView()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            // İki kaydırma çubuğunun kesiştiği köşeyi Windows her zaman açık renk çizer; temaya uydurulur
            if (!HorizontalScrollBar.Visible || !VerticalScrollBar.Visible) return;
            using var zemin = new SolidBrush(ThemeState.IsDarkMode ? Color.FromArgb(23, 23, 23) : Color.FromArgb(240, 240, 240));
            e.Graphics.FillRectangle(zemin, VerticalScrollBar.Left, HorizontalScrollBar.Top, VerticalScrollBar.Width, HorizontalScrollBar.Height);
        }
    }

    /// <summary>
    /// Köşeleri pürüzsüz oval (anti-aliased rounded) modern kart paneli.
    /// </summary>
    public class RoundedCardPanel : Panel
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CornerRadius { get; set; } = 16;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color? AccentColor { get; set; } = null;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color CardFillColor { get; set; } = Color.White;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color CardBorderColor { get; set; } = Color.FromArgb(218, 226, 236);
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color OuterBackgroundColor { get; set; } = Color.FromArgb(241, 245, 249);

        public RoundedCardPanel()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            Color outerBg = Parent != null ? Parent.BackColor : OuterBackgroundColor;
            g.Clear(outerBg);

            float r = CornerRadius * (DeviceDpi / 96f);
            var rect = new RectangleF(1f, 1f, Width - 2.5f, Height - 2.5f);

            using var path = NativeRedraw.CreateRoundRectPath(rect, r);
            using (var fillBrush = new SolidBrush(CardFillColor))
            {
                g.FillPath(fillBrush, path);
            }

            if (AccentColor.HasValue)
            {
                float pillW = 6f * (DeviceDpi / 96f);
                float pillMargin = 14f * (DeviceDpi / 96f);
                var pillRect = new RectangleF(rect.X + 8f, rect.Y + pillMargin, pillW, Math.Max(16f, rect.Height - pillMargin * 2f));
                using var pillPath = NativeRedraw.CreateRoundRectPath(pillRect, pillW / 2f);
                using var accentBrush = new SolidBrush(AccentColor.Value);
                g.FillPath(accentBrush, pillPath);
            }

            using (var borderPen = new Pen(CardBorderColor, 1.3f))
            {
                g.DrawPath(borderPen, path);
            }
        }
    }

    /// <summary>
    /// Windows'un varsayılan fade-out animasyonunu devre dışı bırakan,
    /// anında (instant) renk değiştiren ve pürüzsüz oval köşeli modern buton.
    /// </summary>
    public class RoundedButton : Button
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CornerRadius { get; set; } = 10;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color BorderColor { get; set; } = Color.Transparent;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float BorderThickness { get; set; } = 0f;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsOnLoginGradient { get; set; } = false;
        private bool _isHovered = false;

        public RoundedButton()
        {
            SetStyle(ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseMnemonic = false;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _isHovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _isHovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            if (IsOnLoginGradient && Parent != null)
            {
                var pRect = new Rectangle(-Left, -Top, Math.Max(1, Parent.Width), Math.Max(1, Parent.Height));
                using var gBrush = new LinearGradientBrush(pRect,
                    Color.FromArgb(15, 23, 42), Color.FromArgb(30, 64, 175), LinearGradientMode.ForwardDiagonal);
                g.FillRectangle(gBrush, ClientRectangle);
            }
            else
            {
                Color outerBg = Parent != null ? Parent.BackColor : ThemeState.CardBg;
                g.Clear(outerBg);
            }

            float r = CornerRadius * (DeviceDpi / 96f);
            var rect = new RectangleF(0.8f, 0.8f, Width - 2.2f, Height - 2.2f);

            Color fillCol = BackColor;
            Color yaziRengi = ForeColor;
            if (!Enabled)
            {
                fillCol = ThemeState.IsDarkMode ? Color.FromArgb(51, 65, 85) : Color.FromArgb(226, 232, 240);
                yaziRengi = ThemeState.IsDarkMode ? Color.FromArgb(120, 134, 156) : Color.FromArgb(148, 163, 184);
            }
            else if (_isHovered)
            {
                fillCol = ControlPaint.Light(BackColor, 0.12f);
            }

            using var path = NativeRedraw.CreateRoundRectPath(rect, r);
            using (var brush = new SolidBrush(fillCol))
            {
                g.FillPath(brush, path);
            }

            if (BorderThickness > 0f && BorderColor != Color.Transparent)
            {
                using var pen = new Pen(BorderColor, BorderThickness);
                g.DrawPath(pen, path);
            }

            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            if (TextAlign == ContentAlignment.MiddleLeft)
                flags |= TextFormatFlags.Left;
            else
                flags |= TextFormatFlags.HorizontalCenter;

            var textRect = new Rectangle(
                Padding.Left + 4,
                0,
                Width - Padding.Left - Padding.Right - 8,
                Height);
            TextRenderer.DrawText(g, Text, Font, textRect, yaziRengi, flags);
        }
    }
}
