using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KutuphaneYonetimSistemi.Forms
{
    /// <summary>Açık/koyu temayı bir kontrol ağacına uygular. Ana ekran ve tüm pencereler aynı yöntemi kullanır.</summary>
    public static class ThemeApplier
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string subAppName, string subIdList);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        /// <summary>Kontrolün altındaki tüm kontrolleri geçerli temaya göre renklendirir.</summary>
        public static void Apply(Control parent)
        {
            bool dark = ThemeState.IsDarkMode;
            Color cardBg = ThemeState.CardBg, textPrimary = ThemeState.TextPrimary, inputBg = ThemeState.InputBg;
            foreach (Control ctrl in parent.Controls)
            {
                switch (ctrl)
                {
                    case TableLayoutPanel tlp:
                        tlp.BackColor = ThemeState.PageBg;
                        Apply(tlp);
                        break;
                    case RoundedCardPanel rcp:
                        rcp.BackColor = cardBg;
                        rcp.CardFillColor = cardBg;
                        rcp.CardBorderColor = ThemeState.CardBorder;
                        rcp.OuterBackgroundColor = ThemeState.PageBg;
                        Apply(rcp);
                        break;
                    case Panel pnl:
                        pnl.BackColor = cardBg;
                        KaydirmaCubugu(pnl);
                        Apply(pnl);
                        break;
                    case Label lbl:
                        lbl.BackColor = cardBg;
                        switch (lbl.Tag?.ToString())
                        {
                            case "accent": break; // vurgu rengini koru
                            case "muted": lbl.ForeColor = ThemeState.TextMuted; break;
                            case "uyari": lbl.ForeColor = dark ? Color.FromArgb(252, 165, 165) : Color.FromArgb(185, 28, 28); break;
                            default: lbl.ForeColor = textPrimary; break;
                        }
                        break;
                    case TextBox txt:
                        txt.BorderStyle = dark ? BorderStyle.FixedSingle : BorderStyle.Fixed3D;
                        txt.BackColor = txt.ReadOnly && !txt.Multiline ? (dark ? Color.FromArgb(23, 32, 51) : Color.FromArgb(248, 250, 252)) : inputBg;
                        txt.ForeColor = textPrimary;
                        KaydirmaCubugu(txt);
                        break;
                    case ComboBox cmb:
                        cmb.BackColor = inputBg;
                        cmb.ForeColor = textPrimary;
                        cmb.Invalidate();
                        break;
                    case ListBox lst:
                        lst.BackColor = inputBg;
                        lst.ForeColor = textPrimary;
                        lst.BorderStyle = BorderStyle.FixedSingle;
                        KaydirmaCubugu(lst);
                        break;
                    case ThemedDatePicker dtp:
                        dtp.TemaUygula();
                        break;
                    case ButtonBase btn when btn is RadioButton or CheckBox:
                        btn.BackColor = cardBg;
                        btn.ForeColor = textPrimary;
                        break;
                    case DataGridView dgv:
                        Tablo(dgv);
                        break;
                }
            }
        }

        private static void Tablo(DataGridView dgv)
        {
            bool dark = ThemeState.IsDarkMode;
            Color baslikBg = dark ? Color.FromArgb(15, 23, 42) : Color.FromArgb(248, 250, 252);
            Color baslikYazi = dark ? Color.FromArgb(226, 232, 240) : Color.FromArgb(51, 65, 85);
            dgv.BackgroundColor = ThemeState.CardBg;
            dgv.GridColor = dark ? Color.FromArgb(51, 65, 85) : Color.FromArgb(241, 245, 249);
            // Seçili hücrenin sütun başlığı da diğer başlıklarla aynı renkte kalır
            dgv.ColumnHeadersDefaultCellStyle.BackColor = dgv.ColumnHeadersDefaultCellStyle.SelectionBackColor = baslikBg;
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = dgv.ColumnHeadersDefaultCellStyle.SelectionForeColor = baslikYazi;
            dgv.DefaultCellStyle.BackColor = ThemeState.CardBg;
            dgv.DefaultCellStyle.ForeColor = ThemeState.TextPrimary;
            dgv.AlternatingRowsDefaultCellStyle.BackColor = dark ? Color.FromArgb(23, 32, 51) : Color.FromArgb(250, 252, 255);
            dgv.AlternatingRowsDefaultCellStyle.ForeColor = ThemeState.TextPrimary;
            dgv.DefaultCellStyle.SelectionBackColor = dark ? Color.FromArgb(37, 99, 235) : Color.FromArgb(219, 234, 254);
            dgv.DefaultCellStyle.SelectionForeColor = dark ? Color.White : Color.FromArgb(30, 58, 138);
            foreach (Control c in dgv.Controls)
                if (c is ScrollBar) KaydirmaCubugu(c);
        }

        /// <summary>Windows'un koyu kaydırma çubuklarını kullanır; kontrol henüz oluşmadıysa oluştuğunda uygular.</summary>
        public static void KaydirmaCubugu(Control c)
        {
            c.HandleCreated -= KaydirmaCubuguOlustu;
            c.HandleCreated += KaydirmaCubuguOlustu;
            if (c.IsHandleCreated) KaydirmaCubuguOlustu(c, EventArgs.Empty);
        }

        private static void KaydirmaCubuguOlustu(object sender, EventArgs e) => KaydirmaCubugu(((Control)sender).Handle);

        public static void KaydirmaCubugu(IntPtr pencere)
        {
            try { SetWindowTheme(pencere, ThemeState.IsDarkMode ? "DarkMode_Explorer" : "Explorer", null); } catch { }
        }

        /// <summary>Pencere başlık çubuğunu temaya uydurur (Windows 10 20H1 ve sonrası; eski sürümde etkisizdir).</summary>
        public static void BaslikCubugu(Form f)
        {
            if (!f.IsHandleCreated) { f.HandleCreated += (s, e) => BaslikCubugu(f); return; }
            int koyu = ThemeState.IsDarkMode ? 1 : 0;
            try { DwmSetWindowAttribute(f.Handle, 20, ref koyu, sizeof(int)); } catch { }
        }
    }

    /// <summary>Her iki temada da çerçevesi ve oku tema renkleriyle çizilen, uzun seçeneklerde listesi genişleyen açılır kutu.</summary>
    public class ThemedComboBox : ComboBox
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct COMBOBOXINFO
        {
            public int cbSize;
            public RECT rcItem, rcButton;
            public int stateButton;
            public IntPtr hwndCombo, hwndItem, hwndList;
        }

        [DllImport("user32.dll")]
        private static extern bool GetComboBoxInfo(IntPtr hwnd, ref COMBOBOXINFO pcbi);

        public ThemedComboBox()
        {
            FlatStyle = FlatStyle.Flat;
            DropDownStyle = ComboBoxStyle.DropDownList;
        }

        protected override void OnDropDown(EventArgs e)
        {
            int genislik = Width;
            foreach (var oge in Items)
                genislik = Math.Max(genislik, TextRenderer.MeasureText(GetItemText(oge), Font).Width + SystemInformation.VerticalScrollBarWidth + 6);
            DropDownWidth = Math.Min(genislik, Math.Max(Width, 560 * DeviceDpi / 96));

            var bilgi = new COMBOBOXINFO { cbSize = Marshal.SizeOf<COMBOBOXINFO>() };
            if (GetComboBoxInfo(Handle, ref bilgi)) ThemeApplier.KaydirmaCubugu(bilgi.hwndList);
            base.OnDropDown(e);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg != 0x000F && m.Msg != 0x0318) return; // WM_PAINT, WM_PRINTCLIENT
            using var g = m.Msg == 0x0318 ? Graphics.FromHdc(m.WParam) : Graphics.FromHwnd(Handle);
            CerceveCiz(g);
        }

        private void CerceveCiz(Graphics g)
        {
            float o = DeviceDpi / 96f;
            int okAlani = (int)(20 * o);
            using (var zemin = new SolidBrush(BackColor))
                g.FillRectangle(zemin, Width - okAlani - 1, 1, okAlani, Height - 2);
            using (var kalem = new Pen(ThemeState.IsDarkMode ? Color.FromArgb(100, 116, 139) : Color.FromArgb(160, 174, 192)))
                g.DrawRectangle(kalem, 0, 0, Width - 1, Height - 1);
            float ox = Width - okAlani / 2f - 1, oy = Height / 2f;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var ok = new Pen(Enabled ? ThemeState.TextMuted : ThemeState.CardBorder, 1.6f * o);
            g.DrawLines(ok, new[] { new PointF(ox - 4 * o, oy - 2 * o), new PointF(ox, oy + 2 * o), new PointF(ox + 4 * o, oy - 2 * o) });
        }
    }

    /// <summary>Koyu temada kendi zeminini çizen tarih seçici (Windows'un tarih kutusu koyu rengi desteklemez).</summary>
    public class ThemedDatePicker : DateTimePicker
    {
        public void TemaUygula()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, ThemeState.IsDarkMode);
            Invalidate();
        }

        protected override void OnValueChanged(EventArgs e) { base.OnValueChanged(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!ThemeState.IsDarkMode) { base.OnPaint(e); return; }
            float o = DeviceDpi / 96f;
            var g = e.Graphics;
            g.Clear(ThemeState.InputBg);
            using (var kalem = new Pen(Focused ? Color.FromArgb(96, 165, 250) : Color.FromArgb(100, 116, 139)))
                g.DrawRectangle(kalem, 0, 0, Width - 1, Height - 1);
            TextRenderer.DrawText(g, Value.ToString("d.MM.yyyy"), Font, new Rectangle((int)(2 * o), 0, Width - (int)(30 * o), Height),
                ThemeState.TextPrimary, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            var takvim = new RectangleF(Width - 24 * o, Height / 2f - 6 * o, 14 * o, 12 * o);
            using var cizgi = new Pen(ThemeState.TextMuted, 1.2f * o);
            g.DrawRectangle(cizgi, takvim.X, takvim.Y, takvim.Width, takvim.Height);
            g.DrawLine(cizgi, takvim.X, takvim.Y + 4 * o, takvim.Right, takvim.Y + 4 * o);
        }
    }

    /// <summary>Uygulamadaki tüm küçük pencerelerin ortak tabanı: aynı yazı tipi, tema renkleri, düğmeler ve ekran ölçeklemesi.</summary>
    public class ThemedDialog : Form
    {
        public ThemedDialog(string baslik, int genislik, int yukseklik)
        {
            Text = baslik;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(genislik, yukseklik);
            Font = new Font("Segoe UI", 9.5F);
        }

        public Label Etiket(string metin, int x, int y, bool kalin = false, string tag = null, Size? boyut = null)
        {
            var l = new Label
            {
                Text = metin,
                Tag = tag,
                UseMnemonic = false,
                Location = new Point(x, y),
                AutoSize = boyut == null,
                Font = new Font("Segoe UI", tag == null ? 9F : 8.8F, kalin ? FontStyle.Bold : FontStyle.Regular)
            };
            if (boyut != null) l.Size = boyut.Value;
            Controls.Add(l);
            return l;
        }

        public RoundedButton Dugme(string metin, int x, int y, int genislik, Color? renk, Action tiklama)
        {
            var b = new RoundedButton
            {
                Text = metin,
                CornerRadius = 10,
                Font = new Font("Segoe UI", 9.2F, FontStyle.Bold),
                BackColor = renk ?? (ThemeState.IsDarkMode ? Color.FromArgb(51, 65, 85) : Color.FromArgb(226, 232, 240)),
                ForeColor = renk != null || ThemeState.IsDarkMode ? Color.White : Color.FromArgb(51, 65, 85),
                Location = new Point(x, y),
                Size = new Size(genislik, 36)
            };
            b.Click += (s, e) => tiklama();
            Controls.Add(b);
            return b;
        }

        /// <summary>Kontroller eklendikten sonra ölçekleme ve temayı uygulayıp pencereyi açar.</summary>
        public DialogResult Goster(IWin32Window sahip)
        {
            Hazirla();
            return ShowDialog(sahip);
        }

        public void Hazirla()
        {
            BackColor = ThemeState.CardBg;
            ForeColor = ThemeState.TextPrimary;
            ThemeApplier.Apply(this);
            ThemeApplier.BaslikCubugu(this);
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
        }
    }
}
