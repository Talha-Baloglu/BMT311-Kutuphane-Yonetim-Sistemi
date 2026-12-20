using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KutuphaneYonetimSistemi.Database;

namespace KutuphaneYonetimSistemi.Forms
{
    public class MainForm : Form
    {
        private readonly PgDatabaseService _db;
        private readonly List<RoundedButton> _navButtons = new();
        private readonly List<Panel> _pages = new();
        private readonly List<RoundedCardPanel> _cards = new();
        private readonly List<DataGridView> _grids = new();
        private Panel _mainArea;
        private Panel _topBar;
        private Panel _contentHost;
        private Label _lblPageTitle;
        private Label _lblPageSubtitle;
        private Label _lblDateBadge;
        private RoundedButton _btnThemeToggle;
        private System.Windows.Forms.Timer _clockTimer;
        private int _activePageIndex = 0;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool ReturnToLoginRequested { get; private set; } = false;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsScreenshotMode { get; set; } = false;

        // 7. Kitap Yorumları ve Değerlendirmeler kontrolleri
        private DataGridView _dgvYorumlar;
        private ComboBox _cmbYorumFiltreKitap, _cmbYorumKitap, _cmbYorumPuan;
        private TextBox _txtYorumAra, _txtYorumMetni;
        private Label _lblSeciliYorumBaslik, _lblSeciliYorumDetay, _lblYorumIstatistik, _lblYorumYapan, _lblYorumBilgi;
        private Button _btnYorumEkle, _btnLike, _btnDislike, _btnDeleteReview;
        private int _seciliYorumId = 0;
        private Button _btnBanMember, _btnLiftBan;
        private DataGridView _dgvEngelliler;

        // Rol bazlı sayfa yapısı
        private readonly List<(string Nav, string Title, string Subtitle)> _pageMeta = new();
        private classAktifKullanici U => _db.CurrentUser;
        private bool IsMember => U?.IsMember == true;
        private bool IsAdmin => U?.IsAdmin == true;
        private bool IsStaff => U?.IsStaff == true;

        // Üye (okuyucu) sayfaları kontrolleri
        private Label _kpiMyLoans, _kpiMyDue, _kpiMyDebt, _kpiMyRez, _kpiMyReviews, _kpiMyType;
        private DataGridView _dgvMyActiveLoans, _dgvTopBooks, _dgvMyLoans, _dgvMyFines, _dgvMyRez;
        private TextBox _txtProfEposta, _txtProfTel, _txtProfIl, _txtProfIlce, _txtProfAdres;
        private Label _lblProfOzet, _lblKitapDetay;
        private ComboBox _cmbKopyaDurum;
        private Label _lblOduncKural;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeRedraw.DisableDwmTransitions(this);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (!IsScreenshotMode)
            {
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Normal;
                Bounds = Screen.FromControl(this).Bounds;
                WindowState = FormWindowState.Maximized;
            }
        }

        // 1. Ana Sayfa (Dashboard) kontrolleri
        private Label _kpiKitap, _kpiMevcut, _kpiUye, _kpiOdunc, _kpiCeza, _kpiRez;
        private DataGridView _dgvDashSubeler, _dgvDashOdunc, _dgvDashLogs;

        // 2. Kitap Kataloğu kontrolleri
        private DataGridView _dgvKitaplar, _dgvKopyalar;
        private TextBox _txtKitapAra, _txtIsbn, _txtKitapAdi, _txtBasimYili, _txtSayfaSayisi, _txtDil, _txtKopyaAdet, _txtRafKonumu;
        private ComboBox _cmbFiltreKategori, _cmbFiltreSube, _cmbKitapKategori, _cmbKitapYayinevi, _cmbKitapSube, _cmbKitapYazar, _cmbKopyaKondisyon;
        private int _seciliKitapId = 0;

        // 3. Ödünç ve İade kontrolleri
        private DataGridView _dgvOdunc, _dgvCezalar;
        private ComboBox _cmbOduncDurumFiltre, _cmbOduncUye, _cmbOduncKitap, _cmbOduncKopya, _cmbIadeKondisyon;
        private TextBox _txtOduncAra;

        // 4. Üyeler ve Rezervasyon kontrolleri
        private DataGridView _dgvUyeler, _dgvRezervasyonlar;
        private TextBox _txtUyeAra, _txtUyeKulAdi, _txtUyeAd, _txtUyeSoyad, _txtUyeTc, _txtUyeEposta, _txtUyeTel, _txtUyeIl, _txtUyeIlce, _txtUyeAdres;
        private DateTimePicker _dtpUyeDogum;
        private ComboBox _cmbUyeTipi, _cmbRezUye, _cmbRezKitap;
        private int _seciliUyeId = 0;

        // 5. Personel ve Şubeler kontrolleri
        private DataGridView _dgvPersoneller, _dgvKategoriler, _dgvYazarlar;
        private TextBox _txtPerKulAdi, _txtPerAd, _txtPerSoyad, _txtPerTc, _txtPerEposta, _txtPerTel, _txtPerSicil, _txtPerUnvan, _txtPerMaas;
        private ComboBox _cmbPerSube, _cmbPerYonetici;
        private DateTimePicker _dtpPerGiris;
        private int _seciliPersonelId = 0;

        // 6. Raporlar ve Kayıtlar kontrolleri
        private DataGridView _dgvRaporSonuc, _dgvIslemGecmisi;
        private Label _lblAktifRaporBaslik;
        private ComboBox _cmbTabloSecici;

        public MainForm(PgDatabaseService db)
        {
            _db = db;
            DoubleBuffered = true;
            InitializeModernShell();
            ApplyTheme(onlyActivePage: false);
            RefreshAllViews();
            SelectNavigationTab(0);
        }

        public int PageCount => _pages.Count;

        public void SelectNavigationTab(int index)
        {
            if (index < 0 || index >= _pages.Count) return;

            NativeRedraw.Suspend(this);
            try
            {
                _activePageIndex = index;
                ThemeSinglePage(_pages[index]);

                for (int i = 0; i < _pages.Count; i++)
                {
                    _pages[i].Visible = (i == index);
                    if (i == index)
                    {
                        _pages[i].BringToFront();
                        _navButtons[i].BackColor = Color.FromArgb(37, 99, 235);
                        _navButtons[i].ForeColor = Color.White;
                    }
                    else
                    {
                        _navButtons[i].BackColor = Color.FromArgb(15, 23, 42);
                        _navButtons[i].ForeColor = Color.FromArgb(203, 213, 225);
                    }
                }

                _lblPageTitle.Text = _pageMeta[index].Title;
                _lblPageSubtitle.Text = _pageMeta[index].Subtitle;
                ApplyAllColumnWeights();
            }
            finally
            {
                NativeRedraw.Resume(this);
            }
        }

        private string GetRoleTitle(classAktifKullanici user) => user?.RolBasligi ?? "Misafir";

        /// <summary>
        /// Rol bazlı yetkilendirme: Her rol yalnızca kendi işini yapabileceği sayfaları görür.
        ///  • Yönetici : Tüm sayfalar (personel/maaş yönetimi ve ham tablo görüntüleme dahil)
        ///  • Görevli  : Katalog, ödünç/iade/ceza, üye ve rezervasyon, raporlar, yorum moderasyonu
        ///  • Üye      : Kendi paneli, katalog arama + rezervasyon, kendi ödünç/ceza/rezervasyonları, yorumlar, profil
        /// </summary>
        private void BuildRolePages()
        {
            void Add(string nav, string title, string sub, Func<Panel> build)
            {
                _pageMeta.Add((nav, title, sub));
                _pages.Add(build());
            }

            if (IsMember)
            {
                Add("🏠   Panelim", $"Hoş geldiniz, {U.AdSoyad}", "Ödünç durumunuz, yaklaşan iade tarihleriniz ve kütüphanenin en beğenilen kitapları", BuildMemberDashboard);
                Add("📚   Kitap Kataloğu", "Kitap Kataloğu", "Kitap arayın, nüsha durumunu görün, ödünçteki kitaplar için sıraya girin", BuildPage2Catalog);
                Add("🔄   Ödünç ve Rezervasyonlarım", "Ödünçlerim ve Rezervasyonlarım", "Elinizdeki kitaplar, iade tarihleri, süre uzatma, gecikme cezaları ve bekleme sıranız", BuildMemberLoansPage);
                Add("💬   Kitap Yorumları", "Kitap Yorumları", "Okuduğunuz kitaplara yorum yazın, diğer okuyucuların yorumlarını değerlendirin", BuildPage7Reviews);
                Add("👤   Profilim", "Profilim ve Hesap Ayarları", "İletişim ve adres bilgilerinizi güncelleyin, şifrenizi değiştirin", BuildMemberProfilePage);
                return;
            }

            Add("🏠   Ana Sayfa", "Ana Sayfa", "Kütüphane genel durumu, şube envanter özeti ve son işlemler", BuildPage1Dashboard);
            Add("📚   Kitap Kataloğu", "Kitap Kataloğu ve Nüshalar", "Kitap arama, yeni kitap kaydı ve raftaki fiziksel kopyaların yönetimi", BuildPage2Catalog);
            Add("🔄   Ödünç ve İade", "Ödünç, İade ve Ceza İşlemleri", "Üyelere kitap ödünç verme, iade alma ve gecikme cezası tahsilatı", BuildPage3Loans);
            Add("👥   Üyeler ve Rezervasyon", "Üyeler ve Kitap Rezervasyonları", "Kütüphane üye kayıtları, iletişim bilgileri ve kitap ayırtma talepleri", BuildPage4Members);
            if (IsAdmin)
                Add("🏛️   Personel ve Şubeler", "Personel, Şube ve Kategoriler", "Kütüphane görevlileri, şube bilgileri, kitap kategorileri ve yazarlar", BuildPage5Staff);
            Add("📊   Raporlar ve Kayıtlar", "Raporlar ve İşlem Geçmişi", "Kütüphane istatistik raporları, detaylı listeler ve sistem kayıtları", BuildPage6Reports);
            Add("💬   Kitap Yorumları", "Kitap Yorumları (Moderasyon)", "Üyelerin yorumlarını görüntüleyin; uygunsuz içerikleri kaldırın", BuildPage7Reviews);
        }

        private void InitializeModernShell()
        {
            var user = _db.CurrentUser;
            string roleTitle = GetRoleTitle(user);
            Text = $"Kütüphane Yönetim Sistemi — {roleTitle}";
            FormBorderStyle = FormBorderStyle.None;
            ClientSize = new Size(1440, 840);
            MinimumSize = new Size(1240, 740);
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            BackColor = Color.FromArgb(241, 245, 249);
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);

            // SOL NAVİGASYON MENÜSÜ (SIDEBAR)
            var sidebar = new BufferedPanel
            {
                Dock = DockStyle.Left,
                Width = 250,
                BackColor = Color.FromArgb(15, 23, 42)
            };

            var brandPanel = new BufferedPanel
            {
                Dock = DockStyle.Top,
                Height = 86,
                BackColor = Color.FromArgb(15, 23, 42)
            };
            brandPanel.Controls.Add(new Label
            {
                Text = "📚 Kütüphane",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 15F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(22, 16),
                AutoSize = true
            });
            brandPanel.Controls.Add(new Label
            {
                Text = "Yönetim Sistemi",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 10F, FontStyle.Regular),
                ForeColor = Color.FromArgb(147, 197, 253),
                Location = new Point(26, 48),
                AutoSize = true
            });
            sidebar.Controls.Add(brandPanel);

            BuildRolePages();
            for (int i = 0; i < _pageMeta.Count; i++)
            {
                int idx = i;
                var btn = new RoundedButton
                {
                    Text = _pageMeta[i].Nav,
                    CornerRadius = 11,
                    Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                    Location = new Point(12, 98 + i * 47),
                    Size = new Size(226, 40),
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(10, 0, 0, 0)
                };
                btn.Click += (s, e) => SelectNavigationTab(idx);
                _navButtons.Add(btn);
                sidebar.Controls.Add(btn);
            }

            // Sol alt aktif oturum kartı
            var userCard = new BufferedPanel
            {
                Dock = DockStyle.Bottom,
                Height = 132,
                BackColor = Color.FromArgb(30, 41, 59),
                Padding = new Padding(16, 12, 16, 12)
            };
            userCard.Controls.Add(new Label
            {
                Text = $"👤 {user?.AdSoyad}",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(16, 12),
                AutoSize = true
            });
            userCard.Controls.Add(new Label
            {
                Text = $"{roleTitle}  •  {user?.KullaniciAdi}",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.8F, FontStyle.Regular),
                ForeColor = Color.FromArgb(147, 197, 253),
                Location = new Point(18, 36),
                AutoSize = true
            });
            userCard.Controls.Add(new Label
            {
                Text = _db.IsPostgresLiveConnected ? $"● PostgreSQL: {_db.DatabaseName}" : "● Çevrimdışı mod (yerel veri)",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.2F, FontStyle.Regular),
                ForeColor = _db.IsPostgresLiveConnected ? Color.FromArgb(74, 222, 128) : Color.FromArgb(251, 191, 36),
                Location = new Point(18, 58),
                AutoSize = true
            });
            var btnSifre = new RoundedButton
            {
                Text = "🔒  Şifremi Değiştir",
                CornerRadius = 9,
                Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                Location = new Point(14, 84),
                Size = new Size(220, 32)
            };
            btnSifre.Click += (s, e) => ShowChangePasswordDialog();
            userCard.Controls.Add(btnSifre);
            sidebar.Controls.Add(userCard);

            // SAĞ ANA GÖVDE (ÜST BAŞLIK + SAYFA İÇERİĞİ)
            _mainArea = new BufferedPanel
            {
                UseCompositedStyle = true,
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(241, 245, 249)
            };

            _topBar = new BufferedPanel
            {
                Dock = DockStyle.Top,
                Height = 72,
                BackColor = Color.White
            };
            _topBar.Paint += (s, e) =>
            {
                var borderCol = ThemeState.IsDarkMode ? Color.FromArgb(51, 65, 85) : Color.FromArgb(226, 232, 240);
                using var pen = new Pen(borderCol, 1);
                e.Graphics.DrawLine(pen, 0, _topBar.Height - 1, _topBar.Width, _topBar.Height - 1);
            };

            _lblPageTitle = new Label
            {
                Text = "Ana Sayfa",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 16F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(24, 10),
                AutoSize = true
            };

            _lblPageSubtitle = new Label
            {
                Text = "Kütüphane genel durumu, şube envanter özeti ve son işlemler",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(26, 42),
                AutoSize = true
            };

            var topRightFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 18, 18, 0)
            };

            _btnThemeToggle = new RoundedButton
            {
                Text = "🌙 Karanlık Tema",
                CornerRadius = 11,
                BorderThickness = 1.2f,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Size = new Size(148, 34),
                Margin = new Padding(0, 0, 12, 0)
            };
            _btnThemeToggle.Click += (s, e) =>
            {
                ThemeState.IsDarkMode = !ThemeState.IsDarkMode;
                ApplyTheme();
            };

            DateTime trNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(3)).DateTime;
            _lblDateBadge = new Label
            {
                Text = $"🕒 {trNow:HH:mm:ss}   |   📅 {trNow:dd.MM.yyyy}",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 58, 138),
                BackColor = Color.FromArgb(239, 246, 255),
                Padding = new Padding(12, 7, 12, 7),
                Margin = new Padding(0, 1, 12, 0),
                AutoSize = true
            };

            _clockTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _clockTimer.Tick += (s, e) =>
            {
                DateTime nowTr = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(3)).DateTime;
                _lblDateBadge.Text = $"🕒 {nowTr:HH:mm:ss}   |   📅 {nowTr:dd.MM.yyyy}";
            };
            _clockTimer.Start();

            var btnReturnLogin = new RoundedButton
            {
                Text = "🔑 Oturumu Kapat",
                CornerRadius = 11,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                BackColor = Color.FromArgb(79, 70, 229),
                ForeColor = Color.White,
                Size = new Size(140, 34),
                Margin = new Padding(0, 0, 8, 0)
            };
            btnReturnLogin.Click += (s, e) =>
            {
                _db.Logout();
                ReturnToLoginRequested = true;
                Close();
            };

            var btnTopExit = new RoundedButton
            {
                Text = "🚪 Uygulamayı Kapat",
                CornerRadius = 11,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                BackColor = Color.FromArgb(220, 38, 38),
                ForeColor = Color.White,
                Size = new Size(148, 34),
                Margin = new Padding(0)
            };
            btnTopExit.Click += (s, e) =>
            {
                var answer = MessageBox.Show("Uygulamayı tamamen kapatmak istediğinize emin misiniz?",
                    "Çıkış Onayı", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer == DialogResult.Yes)
                {
                    _db.Logout();
                    ReturnToLoginRequested = false;
                    Application.Exit();
                }
            };

            topRightFlow.Controls.Add(_btnThemeToggle);
            topRightFlow.Controls.Add(_lblDateBadge);
            topRightFlow.Controls.Add(btnReturnLogin);
            topRightFlow.Controls.Add(btnTopExit);

            _topBar.Controls.AddRange(new Control[] { topRightFlow, _lblPageTitle, _lblPageSubtitle });

            _contentHost = new BufferedPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16),
                BackColor = Color.FromArgb(241, 245, 249)
            };

            foreach (var p in _pages)
            {
                p.Dock = DockStyle.Fill;
                p.Visible = false;
                _contentHost.Controls.Add(p);
            }

            _mainArea.Controls.Add(_contentHost);
            _mainArea.Controls.Add(_topBar);

            Controls.Add(_mainArea);
            Controls.Add(sidebar);
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
        }

        // =========================================================================
        // KARANLIK TEMA / AÇIK TEMA YÖNETİMİ (ANINDA / INSTANT GEÇİŞ)
        // =========================================================================
        public void ApplyTheme(bool onlyActivePage = true)
        {
            NativeRedraw.Suspend(this);
            try
            {
                bool dark = ThemeState.IsDarkMode;
                Color pageBg = ThemeState.PageBg;
                Color cardBg = ThemeState.CardBg;
                Color borderCol = ThemeState.CardBorder;
                Color textPrimary = ThemeState.TextPrimary;

                BackColor = pageBg;
                _mainArea.BackColor = pageBg;
                _contentHost.BackColor = pageBg;
                _topBar.BackColor = cardBg;
                foreach (Control c in _topBar.Controls)
                {
                    if (c is FlowLayoutPanel flp) flp.BackColor = cardBg;
                }
                _lblPageTitle.BackColor = cardBg;
                _lblPageTitle.ForeColor = textPrimary;
                _lblPageSubtitle.BackColor = cardBg;
                _lblPageSubtitle.ForeColor = ThemeState.TextMuted;

                _btnThemeToggle.Text = dark ? "☀️ Açık Tema" : "🌙 Karanlık Tema";
                _btnThemeToggle.BackColor = dark ? Color.FromArgb(15, 23, 42) : Color.FromArgb(241, 245, 249);
                _btnThemeToggle.ForeColor = textPrimary;
                _btnThemeToggle.BorderColor = borderCol;

                _lblDateBadge.BackColor = dark ? Color.FromArgb(15, 23, 42) : Color.FromArgb(239, 246, 255);
                _lblDateBadge.ForeColor = dark ? Color.FromArgb(147, 197, 253) : Color.FromArgb(30, 58, 138);

                if (onlyActivePage && _activePageIndex >= 0 && _activePageIndex < _pages.Count)
                {
                    ThemeSinglePage(_pages[_activePageIndex]);
                }
                else
                {
                    foreach (var p in _pages)
                    {
                        ThemeSinglePage(p);
                    }
                }
            }
            finally
            {
                NativeRedraw.Resume(this);
            }
        }

        private void ThemeSinglePage(Panel page)
        {
            bool dark = ThemeState.IsDarkMode;
            Color pageBg = ThemeState.PageBg;
            Color cardBg = ThemeState.CardBg;
            Color textPrimary = ThemeState.TextPrimary;
            Color textMuted = ThemeState.TextMuted;
            Color inputBg = ThemeState.InputBg;

            page.BackColor = pageBg;
            ApplyThemeRecursive(page, dark, pageBg, cardBg, textPrimary, textMuted, inputBg);
        }

        private void ApplyThemeRecursive(Control parent, bool dark, Color pageBg, Color cardBg, Color textPrimary, Color textMuted, Color inputBg)
        {
            foreach (Control ctrl in parent.Controls)
            {
                if (ctrl is TableLayoutPanel tlp)
                {
                    tlp.BackColor = pageBg;
                    ApplyThemeRecursive(tlp, dark, pageBg, cardBg, textPrimary, textMuted, inputBg);
                }
                else if (ctrl is RoundedCardPanel rcp)
                {
                    rcp.BackColor = cardBg;
                    rcp.CardFillColor = cardBg;
                    rcp.CardBorderColor = ThemeState.CardBorder;
                    rcp.OuterBackgroundColor = pageBg;
                    ApplyThemeRecursive(rcp, dark, pageBg, cardBg, textPrimary, textMuted, inputBg);
                }
                else if (ctrl is Panel pnl)
                {
                    pnl.BackColor = cardBg;
                    ApplyThemeRecursive(pnl, dark, pageBg, cardBg, textPrimary, textMuted, inputBg);
                }
                else if (ctrl is Label lbl)
                {
                    lbl.BackColor = cardBg;
                    if (lbl.Tag?.ToString() == "accent")
                    {
                        // KPI sayısal değer rengini koru
                    }
                    else if (lbl.Tag?.ToString() == "muted")
                    {
                        lbl.ForeColor = textMuted;
                    }
                    else
                    {
                        lbl.ForeColor = textPrimary;
                    }
                }
                else if (ctrl is TextBox txt)
                {
                    txt.BackColor = inputBg;
                    txt.ForeColor = textPrimary;
                }
                else if (ctrl is ComboBox cmb)
                {
                    cmb.BackColor = inputBg;
                    cmb.ForeColor = textPrimary;
                }
                else if (ctrl is DataGridView dgv)
                {
                    dgv.BackgroundColor = cardBg;
                    dgv.GridColor = dark ? Color.FromArgb(51, 65, 85) : Color.FromArgb(241, 245, 249);
                    dgv.ColumnHeadersDefaultCellStyle.BackColor = dark ? Color.FromArgb(15, 23, 42) : Color.FromArgb(248, 250, 252);
                    dgv.ColumnHeadersDefaultCellStyle.ForeColor = dark ? Color.FromArgb(226, 232, 240) : Color.FromArgb(51, 65, 85);
                    dgv.DefaultCellStyle.BackColor = cardBg;
                    dgv.DefaultCellStyle.ForeColor = textPrimary;
                    dgv.AlternatingRowsDefaultCellStyle.BackColor = dark ? Color.FromArgb(23, 32, 51) : Color.FromArgb(250, 252, 255);
                    dgv.AlternatingRowsDefaultCellStyle.ForeColor = textPrimary;
                    dgv.DefaultCellStyle.SelectionBackColor = dark ? Color.FromArgb(37, 99, 235) : Color.FromArgb(219, 234, 254);
                    dgv.DefaultCellStyle.SelectionForeColor = dark ? Color.White : Color.FromArgb(30, 58, 138);
                }
                else if (ctrl is NumericUpDown num)
                {
                    num.BackColor = inputBg;
                    num.ForeColor = textPrimary;
                }
            }
        }

        // =========================================================================
        // SAYFA 1: ANA SAYFA (DASHBOARD)
        // =========================================================================
        private Panel BuildPage1Dashboard()
        {
            var page = new BufferedPanel { BackColor = Color.FromArgb(241, 245, 249) };

            var kpiGrid = new BufferedTableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 104,
                ColumnCount = 6,
                RowCount = 1,
                Margin = new Padding(0)
            };
            for (int i = 0; i < 6; i++)
                kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16.66F));

            kpiGrid.Controls.Add(CreateKpiCard("TOPLAM ESER", out _kpiKitap, Color.FromArgb(59, 130, 246), "Katalog ve nüsha sayısı"), 0, 0);
            kpiGrid.Controls.Add(CreateKpiCard("RAFTA MEVCUT", out _kpiMevcut, Color.FromArgb(16, 185, 129), "Ödünç verilebilir nüsha"), 1, 0);
            kpiGrid.Controls.Add(CreateKpiCard("KAYITLI ÜYE", out _kpiUye, Color.FromArgb(99, 102, 241), "Aktif kütüphane üyesi"), 2, 0);
            kpiGrid.Controls.Add(CreateKpiCard("ÖDÜNÇTEKİ KİTAP", out _kpiOdunc, Color.FromArgb(139, 92, 246), "Üyelerde bulunan kitap"), 3, 0);
            kpiGrid.Controls.Add(CreateKpiCard("BEKLEYEN CEZA", out _kpiCeza, Color.FromArgb(245, 158, 11), "Tahsil edilecek gecikme"), 4, 0);
            kpiGrid.Controls.Add(CreateKpiCard("REZERVASYON", out _kpiRez, Color.FromArgb(14, 165, 233), "Bekleyen kitap talebi"), 5, 0);

            var bodyGrid = new BufferedTableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Padding = new Padding(0, 12, 0, 0)
            };
            bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46F));
            bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54F));
            bodyGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 48F));
            bodyGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 52F));

            var cardSubeler = CreateCardPanel("🏛️  Kütüphane Şubeleri ve Kitap Sayıları", out var pnlSubeBody);
            _dgvDashSubeler = CreateModernGrid();
            pnlSubeBody.Controls.Add(_dgvDashSubeler);

            var cardOdunc = CreateCardPanel("🔄  Son Ödünç ve İade İşlemleri", out var pnlOduncBody);
            _dgvDashOdunc = CreateModernGrid();
            pnlOduncBody.Controls.Add(_dgvDashOdunc);

            var cardLogs = CreateCardPanel("📋  Son Sistem Hareketleri", out var pnlLogBody);
            _dgvDashLogs = CreateModernGrid();
            pnlLogBody.Controls.Add(_dgvDashLogs);

            bodyGrid.Controls.Add(cardSubeler, 0, 0);
            bodyGrid.Controls.Add(cardOdunc, 1, 0);
            bodyGrid.Controls.Add(cardLogs, 0, 1);
            bodyGrid.SetColumnSpan(cardLogs, 2);

            page.Controls.Add(bodyGrid);
            page.Controls.Add(kpiGrid);
            return page;
        }

        private Panel CreateKpiCard(string title, out Label valueLabel, Color accentColor, string subText)
        {
            var card = new RoundedCardPanel
            {
                CornerRadius = 18,
                AccentColor = accentColor,
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(5, 0, 5, 0)
            };
            _cards.Add(card);

            var lblTitle = new Label
            {
                Text = title,
                Tag = "muted",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.2F, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(22, 13),
                AutoSize = true
            };

            valueLabel = new Label
            {
                Text = "0",
                Tag = "accent",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 12.2F, FontStyle.Bold),
                ForeColor = accentColor,
                Location = new Point(22, 35),
                AutoSize = true
            };

            var lblSub = new Label
            {
                Text = subText,
                Name = "kpiAlt",
                Tag = "muted",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8F, FontStyle.Regular),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(22, 71),
                AutoSize = true
            };

            card.Controls.AddRange(new Control[] { lblTitle, valueLabel, lblSub });
            return card;
        }

        // =========================================================================
        // SAYFA 2: KİTAP KATALOĞU VE NÜSHALAR
        // =========================================================================
        private Panel BuildPage2Catalog()
        {
            var page = new BufferedPanel { BackColor = Color.FromArgb(241, 245, 249) };

            var filterBar = CreateTopFilterCard();
            filterBar.Controls.Add(new Label { Text = "🔍 Kitap Ara:", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Location = new Point(16, 15), AutoSize = true });
            _txtKitapAra = new TextBox { Location = new Point(110, 12), Width = 240, PlaceholderText = "Kitap adı, yazar veya ISBN..." };
            _txtKitapAra.TextChanged += (s, e) => RefreshBooksTab();

            filterBar.Controls.Add(new Label { Text = "Kategori:", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Location = new Point(370, 15), AutoSize = true });
            _cmbFiltreKategori = new ComboBox { Location = new Point(440, 12), Width = 210, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbFiltreKategori.SelectedIndexChanged += (s, e) => RefreshBooksTab();

            filterBar.Controls.Add(new Label { Text = "Şube:", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Location = new Point(670, 15), AutoSize = true });
            _cmbFiltreSube = new ComboBox { Location = new Point(718, 12), Width = 210, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbFiltreSube.SelectedIndexChanged += (s, e) => RefreshBooksTab();

            var btnClear = CreateActionButton("Filtreyi Temizle", new Point(945, 10), new Size(130, 30), Color.FromArgb(100, 116, 139), () =>
            {
                _txtKitapAra.Text = "";
                if (_cmbFiltreKategori.Items.Count > 0) _cmbFiltreKategori.SelectedIndex = 0;
                if (_cmbFiltreSube.Items.Count > 0) _cmbFiltreSube.SelectedIndex = 0;
            });
            filterBar.Controls.AddRange(new Control[] { _txtKitapAra, _cmbFiltreKategori, _cmbFiltreSube, btnClear });

            var split = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(0, 10, 0, 0) };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 60F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 40F));

            var cardKitaplar = CreateCardPanel("📚  Kitap Listesi", out var pnlKitapGrid);
            _dgvKitaplar = CreateModernGrid();
            _dgvKitaplar.SelectionChanged += DgvKitaplar_SelectionChanged;
            pnlKitapGrid.Controls.Add(_dgvKitaplar);

            var cardKopyalar = CreateCardPanel("🏷️  Seçili Kitabın Nüshaları (Barkod ve Raf Durumu)", out var pnlKopyaGrid);
            _dgvKopyalar = CreateModernGrid();
            pnlKopyaGrid.Controls.Add(_dgvKopyalar);

            var cardForm = CreateCardPanel(IsMember ? "📖  Kitap Detayı ve Rezervasyon" : "✏️  Kitap Bilgileri ve Nüsha Ekleme", out var pnlForm);
            pnlForm.AutoScroll = !IsMember;

            if (IsMember)
            {
                BuildMemberBookPanel(pnlForm);
            }
            else
            {
            int fy = 10;
            AddFormRow(pnlForm, "ISBN Numarası:", out _txtIsbn, ref fy, "978-605-000-000-0");
            AddFormRow(pnlForm, "Kitap Adı:", out _txtKitapAdi, ref fy, "");
            AddComboRow(pnlForm, "Kategori:", out _cmbKitapKategori, ref fy);
            AddComboRow(pnlForm, "Yayınevi:", out _cmbKitapYayinevi, ref fy);
            AddComboRow(pnlForm, "Bulunduğu Şube:", out _cmbKitapSube, ref fy);
            AddComboRow(pnlForm, "Yazar:", out _cmbKitapYazar, ref fy);
            AddFormRow(pnlForm, "Basım Yılı:", out _txtBasimYili, ref fy, "2024");
            AddFormRow(pnlForm, "Sayfa Sayısı:", out _txtSayfaSayisi, ref fy, "350");
            AddFormRow(pnlForm, "Dil:", out _txtDil, ref fy, "Türkçe");
            AddFormRow(pnlForm, "Eklenecek Adet:", out _txtKopyaAdet, ref fy, "2");
            AddFormRow(pnlForm, "Raf Konumu:", out _txtRafKonumu, ref fy, "RAF-A1 / Sıra 1");

            fy += 6;
            var btnEkle = CreateActionButton("Yeni Kitap Ekle", new Point(12, fy), new Size(118, 36), Color.FromArgb(22, 163, 74), BtnKitapEkle_Click);
            var btnGuncelle = CreateActionButton("Bilgileri Güncelle", new Point(136, fy), new Size(128, 36), Color.FromArgb(37, 99, 235), BtnKitapGuncelle_Click);
            var btnSil = CreateActionButton("Kitabı Sil", new Point(270, fy), new Size(98, 36), Color.FromArgb(220, 38, 38), BtnKitapSil_Click);
            pnlForm.Controls.AddRange(new Control[] { btnEkle, btnGuncelle, btnSil });

            fy += 50;
            pnlForm.Controls.Add(new Label
            {
                Text = "Seçili Kitaba Yeni Fiziksel Nüsha Ekle",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(12, fy),
                AutoSize = true
            });
            fy += 26;

            pnlForm.Controls.Add(new Label { Text = "Kondisyon:", Location = new Point(12, fy + 4), AutoSize = true });
            _cmbKopyaKondisyon = new ComboBox { Location = new Point(140, fy), Width = 228, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbKopyaKondisyon.Items.AddRange(new object[] { "Yeni", "İyi", "Orta", "Yıpranmış" });
            _cmbKopyaKondisyon.SelectedIndex = 0;
            pnlForm.Controls.Add(_cmbKopyaKondisyon);
            fy += 36;

            var btnKopyaEkle = CreateActionButton("➕  Seçili Kitaba Yeni Nüsha (Kopya) Ekle", new Point(12, fy), new Size(356, 36), Color.FromArgb(217, 119, 6), BtnKopyaEkle_Click);
            pnlForm.Controls.Add(btnKopyaEkle);
            fy += 52;

            pnlForm.Controls.Add(new Label
            {
                Text = "Seçili Nüshanın Durumunu Değiştir (alttaki listeden seçin)",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Location = new Point(12, fy),
                AutoSize = true
            });
            fy += 26;
            pnlForm.Controls.Add(new Label { Text = "Yeni Durum:", Location = new Point(12, fy + 4), AutoSize = true });
            _cmbKopyaDurum = new ComboBox { Location = new Point(140, fy), Width = 228, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbKopyaDurum.Items.AddRange(new object[] { "Rafta", "Bakımda", "Kayıp" });
            _cmbKopyaDurum.SelectedIndex = 1;
            pnlForm.Controls.Add(_cmbKopyaDurum);
            fy += 36;
            pnlForm.Controls.Add(CreateActionButton("🔧  Nüsha Durumunu Güncelle", new Point(12, fy), new Size(356, 36), Color.FromArgb(71, 85, 105), BtnKopyaDurum_Click));
            }

            split.Controls.Add(cardKitaplar, 0, 0);
            split.Controls.Add(cardKopyalar, 0, 1);
            split.Controls.Add(cardForm, 1, 0);
            split.SetRowSpan(cardForm, 2);

            page.Controls.Add(split);
            page.Controls.Add(filterBar);
            return page;
        }

        // =========================================================================
        // SAYFA 3: ÖDÜNÇ, İADE VE CEZA İŞLEMLERİ
        // =========================================================================
        private Panel BuildPage3Loans()
        {
            var page = new BufferedPanel { BackColor = Color.FromArgb(241, 245, 249) };

            var filterBar = CreateTopFilterCard();
            filterBar.Controls.Add(new Label { Text = "🔍 Üye veya Kitap Ara:", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Location = new Point(16, 15), AutoSize = true });
            _txtOduncAra = new TextBox { Location = new Point(172, 12), Width = 240, PlaceholderText = "Üye adı veya kitap adı..." };
            _txtOduncAra.TextChanged += (s, e) => RefreshLoansTab();

            filterBar.Controls.Add(new Label { Text = "İşlem Durumu:", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Location = new Point(435, 15), AutoSize = true });
            _cmbOduncDurumFiltre = new ComboBox { Location = new Point(538, 12), Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbOduncDurumFiltre.Items.AddRange(new object[] { "Tümü", "Ödünçte", "Gecikmiş", "İade Edildi" });
            _cmbOduncDurumFiltre.SelectedIndex = 0;
            _cmbOduncDurumFiltre.SelectedIndexChanged += (s, e) => RefreshLoansTab();
            filterBar.Controls.AddRange(new Control[] { _txtOduncAra, _cmbOduncDurumFiltre });

            var split = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(0, 10, 0, 0) };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 60F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 40F));

            var cardOdunc = CreateCardPanel("🔄  Ödünç ve İade Kayıtları", out var pnlOduncGrid);
            _dgvOdunc = CreateModernGrid();
            pnlOduncGrid.Controls.Add(_dgvOdunc);

            var cardCeza = CreateCardPanel("⚠️  Gecikme Cezaları", out var pnlCezaGrid);
            _dgvCezalar = CreateModernGrid();
            pnlCezaGrid.Controls.Add(_dgvCezalar);

            var cardActions = CreateCardPanel("⚡  Ödünç Verme, İade ve Ceza İşlemleri", out var pnlAct);
            pnlAct.AutoScroll = true;

            int sy = 12;
            pnlAct.Controls.Add(new Label
            {
                Text = "1. Yeni Kitap Ödünç Ver",
                Tag = "accent",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(59, 130, 246),
                Location = new Point(12, sy),
                AutoSize = true
            });
            sy += 28;

            AddComboRow(pnlAct, "Okuyucu Üye:", out _cmbOduncUye, ref sy);
            _cmbOduncUye.SelectedIndexChanged += (s, e) => UpdateLoanRuleLabel();
            AddComboRow(pnlAct, "Verilecek Kitap:", out _cmbOduncKitap, ref sy);
            _cmbOduncKitap.SelectedIndexChanged += (s, e) => PopulateAvailableCopiesForLoan();
            AddComboRow(pnlAct, "Raftaki Nüsha:", out _cmbOduncKopya, ref sy);

            // Ödünç süresi ve limiti üyelik türüne göre veritabanından (uyelik_tipleri) gelir; elle girilmez.
            // İşlemi yapan görevli, oturum açmış kullanıcıdır; başkası adına işlem yapılamaz.
            _lblOduncKural = new Label
            {
                Tag = "muted",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.8F, FontStyle.Regular),
                Location = new Point(12, sy),
                Size = new Size(356, 62)
            };
            pnlAct.Controls.Add(_lblOduncKural);
            sy += 66;

            var btnOduncVer = CreateActionButton("📖  Kitap Ödünç Ver", new Point(12, sy), new Size(356, 38), Color.FromArgb(37, 99, 235), BtnSpOduncVer_Click);
            pnlAct.Controls.Add(btnOduncVer);
            sy += 56;

            pnlAct.Controls.Add(new Label
            {
                Text = "2. Kitap İadesi Al",
                Tag = "accent",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(16, 185, 129),
                Location = new Point(12, sy),
                AutoSize = true
            });
            sy += 28;

            pnlAct.Controls.Add(new Label { Text = "Kitap Durumu:", Font = new Font("Segoe UI", 8.8F, FontStyle.Bold), Location = new Point(12, sy + 4), AutoSize = true });
            _cmbIadeKondisyon = new ComboBox { Location = new Point(140, sy), Width = 228, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbIadeKondisyon.Items.AddRange(new object[] { "İyi", "Orta", "Yıpranmış" });
            _cmbIadeKondisyon.SelectedIndex = 0;
            pnlAct.Controls.Add(_cmbIadeKondisyon);
            sy += 36;

            var btnIadeAl = CreateActionButton("📥  Listeden Seçili Ödüncü İade Al", new Point(12, sy), new Size(356, 38), Color.FromArgb(13, 148, 136), BtnSpIadeAl_Click);
            pnlAct.Controls.Add(btnIadeAl);
            sy += 56;

            pnlAct.Controls.Add(new Label
            {
                Text = "3. Gecikme Cezası Tahsilatı",
                Tag = "accent",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(245, 158, 11),
                Location = new Point(12, sy),
                AutoSize = true
            });
            sy += 28;

            var btnCezaTahsil = CreateActionButton("💳  Seçili Cezayı Tahsil Et (Ödendi İşaretle)", new Point(12, sy), new Size(356, 38), Color.FromArgb(217, 119, 6), BtnSpCezaTahsil_Click);
            pnlAct.Controls.Add(btnCezaTahsil);

            split.Controls.Add(cardOdunc, 0, 0);
            split.Controls.Add(cardCeza, 0, 1);
            split.Controls.Add(cardActions, 1, 0);
            split.SetRowSpan(cardActions, 2);

            page.Controls.Add(split);
            page.Controls.Add(filterBar);
            return page;
        }

        // =========================================================================
        // SAYFA 4: ÜYELER VE KİTAP REZERVASYONLARI
        // =========================================================================
        private Panel BuildPage4Members()
        {
            var page = new BufferedPanel { BackColor = Color.FromArgb(241, 245, 249) };

            var filterBar = CreateTopFilterCard();
            filterBar.Controls.Add(new Label { Text = "🔍 Üye Ara:", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Location = new Point(16, 15), AutoSize = true });
            _txtUyeAra = new TextBox { Location = new Point(105, 12), Width = 280, PlaceholderText = "Ad, soyad, TC kimlik veya üyelik no..." };
            _txtUyeAra.TextChanged += (s, e) => RefreshMembersTab();
            filterBar.Controls.Add(_txtUyeAra);

            var split = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(0, 10, 0, 0) };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));

            var cardUyeler = CreateCardPanel("👥  Kayıtlı Kütüphane Üyeleri", out var pnlUyeGrid);
            _dgvUyeler = CreateModernGrid();
            _dgvUyeler.SelectionChanged += DgvUyeler_SelectionChanged;
            pnlUyeGrid.Controls.Add(_dgvUyeler);

            var cardRez = CreateCardPanel("📅  Kitap Rezervasyon Talepleri", out var pnlRezGrid);
            _dgvRezervasyonlar = CreateModernGrid();
            pnlRezGrid.Controls.Add(_dgvRezervasyonlar);

            var cardForm = CreateCardPanel("✏️  Üye Kayıt ve Rezervasyon İşlemleri", out var pnlForm);
            pnlForm.AutoScroll = true;

            int uy = 10;
            AddFormRow(pnlForm, "Kullanıcı Adı:", out _txtUyeKulAdi, ref uy, "");
            AddFormRow(pnlForm, "Adı:", out _txtUyeAd, ref uy, "");
            AddFormRow(pnlForm, "Soyadı:", out _txtUyeSoyad, ref uy, "");
            AddFormRow(pnlForm, "TC Kimlik No:", out _txtUyeTc, ref uy, "");
            AddFormRow(pnlForm, "E-Posta:", out _txtUyeEposta, ref uy, "");
            AddFormRow(pnlForm, "Telefon:", out _txtUyeTel, ref uy, "");

            pnlForm.Controls.Add(new Label { Text = "Doğum Tarihi:", Font = new Font("Segoe UI", 8.8F, FontStyle.Bold), Location = new Point(12, uy + 4), AutoSize = true });
            _dtpUyeDogum = new DateTimePicker { Location = new Point(140, uy), Width = 228, Format = DateTimePickerFormat.Short, Value = new DateTime(2003, 5, 10) };
            pnlForm.Controls.Add(_dtpUyeDogum);
            uy += 30;

            AddFormRow(pnlForm, "İl:", out _txtUyeIl, ref uy, "Ankara");
            AddFormRow(pnlForm, "İlçe:", out _txtUyeIlce, ref uy, "Yenimahalle");
            AddFormRow(pnlForm, "Açık Adres:", out _txtUyeAdres, ref uy, "Beşevler Mah.");

            pnlForm.Controls.Add(new Label { Text = "Üyelik Türü:", Font = new Font("Segoe UI", 8.8F, FontStyle.Bold), Location = new Point(12, uy + 4), AutoSize = true });
            _cmbUyeTipi = new ComboBox { Location = new Point(140, uy), Width = 228, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbUyeTipi.Items.AddRange(new object[] { "Standart", "Öğrenci", "Akademisyen", "VIP" });
            _cmbUyeTipi.SelectedIndex = 0;
            pnlForm.Controls.Add(_cmbUyeTipi);
            uy += 36;

            var btnUyeEkle = CreateActionButton("Yeni Üye Ekle", new Point(12, uy), new Size(115, 35), Color.FromArgb(22, 163, 74), BtnUyeEkle_Click);
            var btnUyeGuncelle = CreateActionButton("Güncelle", new Point(133, uy), new Size(118, 35), Color.FromArgb(37, 99, 235), BtnUyeGuncelle_Click);
            var btnUyeSil = CreateActionButton("Üyeliği Sonlandır", new Point(257, uy), new Size(111, 35), Color.FromArgb(220, 38, 38), BtnUyeSil_Click);
            pnlForm.Controls.AddRange(new Control[] { btnUyeEkle, btnUyeGuncelle, btnUyeSil });
            uy += 42;
            pnlForm.Controls.Add(CreateActionButton("🔐  Seçili Üyenin Hesabını Aktif / Pasif Yap", new Point(12, uy), new Size(356, 32), Color.FromArgb(71, 85, 105), BtnUyeAktifPasif_Click));
            uy += 40;
            pnlForm.Controls.Add(new Label
            {
                Text = "Yeni üyeye geçici şifre üretilir. Kullanıcı adı ve TC sonradan değiştirilemez.",
                Tag = "muted",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.3F),
                Location = new Point(12, uy),
                Size = new Size(356, 32)
            });
            uy += 36;

            pnlForm.Controls.Add(new Label
            {
                Text = "Yeni Kitap Rezervasyonu",
                Tag = "accent",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(139, 92, 246),
                Location = new Point(12, uy),
                AutoSize = true
            });
            uy += 24;

            AddComboRow(pnlForm, "Talep Eden Üye:", out _cmbRezUye, ref uy);
            AddComboRow(pnlForm, "İstenen Kitap:", out _cmbRezKitap, ref uy);

            var btnRezEkle = CreateActionButton("Rezervasyon Oluştur", new Point(12, uy), new Size(175, 34), Color.FromArgb(109, 40, 217), BtnRezEkle_Click);
            var btnRezIptal = CreateActionButton("Seçili Talebi İptal Et", new Point(193, uy), new Size(175, 34), Color.FromArgb(220, 38, 38), BtnRezIptal_Click);
            pnlForm.Controls.AddRange(new Control[] { btnRezEkle, btnRezIptal });

            split.Controls.Add(cardUyeler, 0, 0);
            split.Controls.Add(cardRez, 0, 1);
            split.Controls.Add(cardForm, 1, 0);
            split.SetRowSpan(cardForm, 2);

            page.Controls.Add(split);
            page.Controls.Add(filterBar);
            return page;
        }

        // =========================================================================
        // SAYFA 5: PERSONEL, ŞUBE VE KATEGORİLER
        // =========================================================================
        private Panel BuildPage5Staff()
        {
            var page = new BufferedPanel { BackColor = Color.FromArgb(241, 245, 249) };

            var split = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 54F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 46F));

            var cardPer = CreateCardPanel("👔  Kütüphane Personel Listesi", out var pnlPerGrid);
            _dgvPersoneller = CreateModernGrid();
            _dgvPersoneller.SelectionChanged += DgvPersoneller_SelectionChanged;
            pnlPerGrid.Controls.Add(_dgvPersoneller);

            var subSplit = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            subSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            subSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            var cardKat = CreateCardPanel("🗂️  Kitap Kategorileri ve Raf Kodları", out var pnlKatGrid);
            _dgvKategoriler = CreateModernGrid();
            pnlKatGrid.Controls.Add(_dgvKategoriler);

            var cardYaz = CreateCardPanel("✍️  Kayıtlı Yazarlar", out var pnlYazGrid);
            _dgvYazarlar = CreateModernGrid();
            pnlYazGrid.Controls.Add(_dgvYazarlar);

            subSplit.Controls.Add(cardKat, 0, 0);
            subSplit.Controls.Add(cardYaz, 1, 0);

            var cardForm = CreateCardPanel("✏️  Personel Bilgileri ve Maaş İşlemleri", out var pnlForm);
            pnlForm.AutoScroll = true;

            int py = 12;
            AddFormRow(pnlForm, "Kullanıcı Adı:", out _txtPerKulAdi, ref py, "");
            AddFormRow(pnlForm, "Adı:", out _txtPerAd, ref py, "");
            AddFormRow(pnlForm, "Soyadı:", out _txtPerSoyad, ref py, "");
            AddFormRow(pnlForm, "TC Kimlik No:", out _txtPerTc, ref py, "");
            AddFormRow(pnlForm, "E-Posta:", out _txtPerEposta, ref py, "");
            AddFormRow(pnlForm, "Telefon:", out _txtPerTel, ref py, "");
            AddComboRow(pnlForm, "Görev Şubesi:", out _cmbPerSube, ref py);
            AddComboRow(pnlForm, "Birim Yöneticisi:", out _cmbPerYonetici, ref py);
            AddFormRow(pnlForm, "Sicil Numarası:", out _txtPerSicil, ref py, "");
            AddFormRow(pnlForm, "Görev Unvanı:", out _txtPerUnvan, ref py, "");
            AddFormRow(pnlForm, "Aylık Maaş (TL):", out _txtPerMaas, ref py, "");

            pnlForm.Controls.Add(new Label { Text = "İşe Giriş Tarihi:", Font = new Font("Segoe UI", 8.8F, FontStyle.Bold), Location = new Point(12, py + 4), AutoSize = true });
            _dtpPerGiris = new DateTimePicker { Location = new Point(140, py), Width = 228, Format = DateTimePickerFormat.Short, Value = new DateTime(2022, 6, 15) };
            pnlForm.Controls.Add(_dtpPerGiris);
            py += 38;

            var btnPerEkle = CreateActionButton("Personel Ekle", new Point(12, py), new Size(115, 36), Color.FromArgb(22, 163, 74), BtnPerEkle_Click);
            var btnPerGuncelle = CreateActionButton("Güncelle", new Point(133, py), new Size(118, 36), Color.FromArgb(37, 99, 235), BtnPerGuncelle_Click);
            var btnPerSil = CreateActionButton("Görevden Ayır", new Point(257, py), new Size(111, 36), Color.FromArgb(220, 38, 38), BtnPerSil_Click);
            pnlForm.Controls.AddRange(new Control[] { btnPerEkle, btnPerGuncelle, btnPerSil });
            py += 52;

            var btnKidem = CreateActionButton("📈  Yıllık Kıdem Maaş Güncellemesi Uygula", new Point(12, py), new Size(356, 40), Color.FromArgb(217, 119, 6), BtnSpKidemZammi_Click);
            pnlForm.Controls.Add(btnKidem);

            split.Controls.Add(cardPer, 0, 0);
            split.Controls.Add(subSplit, 0, 1);
            split.Controls.Add(cardForm, 1, 0);
            split.SetRowSpan(cardForm, 2);

            page.Controls.Add(split);
            return page;
        }

        // =========================================================================
        // SAYFA 6: RAPORLAR VE İŞLEM GEÇMİŞİ
        // =========================================================================
        private Panel BuildPage6Reports()
        {
            var page = new BufferedPanel { BackColor = Color.FromArgb(241, 245, 249) };

            var reportBar = CreateTopFilterCard();
            reportBar.Height = 62;
            reportBar.Padding = new Padding(10, 6, 14, 6);

            // Rapor butonları akış düzeninde dizilir: görünmeyen buton (görevlide personel raporu) boşluk bırakmaz,
            // pencere daraldığında butonlar alt satıra geçer ve kart yüksekliği buna göre büyür.
            var flowRapor = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, BackColor = Color.White, Margin = Padding.Empty, Padding = Padding.Empty };
            var btnR1 = CreateActionButton("Gecikmeler ve Cezalar", Point.Empty, new Size(158, 36), Color.FromArgb(217, 119, 6), () => ShowReport(1));
            var btnR2 = CreateActionButton("Kitap ve Yazarlar", Point.Empty, new Size(138, 36), Color.FromArgb(37, 99, 235), () => ShowReport(2));
            var btnR3 = CreateActionButton("Şube Envanteri", Point.Empty, new Size(122, 36), Color.FromArgb(13, 148, 136), () => ShowReport(3));
            var btnR4 = CreateActionButton("Personel Görevleri", Point.Empty, new Size(142, 36), Color.FromArgb(29, 78, 216), () => ShowReport(4));
            var btnR5 = CreateActionButton("Kategori ve Raflar", Point.Empty, new Size(142, 36), Color.FromArgb(109, 40, 217), () => ShowReport(5));
            var btnR6 = CreateActionButton("Popüler Kitaplar", Point.Empty, new Size(128, 36), Color.FromArgb(190, 24, 93), () => ShowReport(6));
            btnR4.Visible = IsAdmin; // Maaş bilgisi içerir: yalnızca yönetici
            foreach (var b in new[] { btnR1, btnR2, btnR3, btnR4, btnR5, btnR6 }) b.Margin = new Padding(0, 6, 6, 6);
            flowRapor.Controls.AddRange(new Control[] { btnR1, btnR2, btnR3, btnR4, btnR5, btnR6 });

            // Ham tablo seçimi (yalnızca yönetici): kartın sağında sabit genişlikte ayrı bir alan
            var pnlTablo = new Panel { Dock = DockStyle.Right, Width = 240, BackColor = Color.White, Visible = IsAdmin };
            var lblTablo = new Label { Text = "Tablo Seçimi:", Font = new Font("Segoe UI", 9F, FontStyle.Bold), Location = new Point(0, 16), AutoSize = true };
            _cmbTabloSecici = new ComboBox { Location = new Point(92, 12), Width = 148, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbTabloSecici.Items.AddRange(new object[]
            {
                "Kitaplar", "Kitap Nüshaları", "Kitap Yazarları", "Yazarlar", "Yayınevleri",
                "Kategoriler", "Ödünç İşlemleri", "Cezalar", "Rezervasyonlar",
                "Üyeler", "Personeller", "Şubeler", "Kullanıcılar", "Roller", "Sistem Kayıtları", "Kitap Yorumları",
                "Yorum Oyları", "Üyelik Tipleri", "Yorum Engelleri"
            });
            _cmbTabloSecici.SelectedIndexChanged += CmbTabloSecici_SelectedIndexChanged;
            pnlTablo.Controls.AddRange(new Control[] { lblTablo, _cmbTabloSecici });

            reportBar.Controls.Add(flowRapor);
            reportBar.Controls.Add(pnlTablo);
            bool boyutlaniyor = false;
            reportBar.SizeChanged += (s, e) =>
            {
                if (boyutlaniyor || flowRapor.Width <= 0) return;
                boyutlaniyor = true;
                int gerekli = flowRapor.GetPreferredSize(new Size(flowRapor.Width, 0)).Height + reportBar.Padding.Vertical;
                int enAz = (int)Math.Round(62 * DeviceDpi / 96f);
                reportBar.Height = Math.Max(enAz, gerekli);
                boyutlaniyor = false;
            };

            var split = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(0, 10, 0, 0) };
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));

            var cardReport = CreateCardPanel("📊  Rapor Sonucu", out var pnlRepBody);
            _lblAktifRaporBaslik = new Label
            {
                Text = "Rapor: Geciken ve Cezalı Ödünç İşlemleri",
                Tag = "accent",
                UseMnemonic = false,
                Dock = DockStyle.Top,
                Height = 28,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(59, 130, 246),
                Padding = new Padding(4, 4, 0, 0)
            };
            _dgvRaporSonuc = CreateModernGrid();
            pnlRepBody.Controls.Add(_dgvRaporSonuc);
            pnlRepBody.Controls.Add(_lblAktifRaporBaslik);

            var cardHistory = CreateCardPanel("📋  Sistem İşlem Geçmişi (Denetim Kayıtları)", out var pnlHistBody);
            _dgvIslemGecmisi = CreateModernGrid();
            pnlHistBody.Controls.Add(_dgvIslemGecmisi);

            split.Controls.Add(cardReport, 0, 0);
            split.Controls.Add(cardHistory, 0, 1);

            page.Controls.Add(split);
            page.Controls.Add(reportBar);
            return page;
        }

        // =========================================================================
        // SAYFA 7: KİTAP YORUMLARI VE BEĞENİ / BEĞENMEME SİSTEMİ (ÖZGÜN ÖZELLİK)
        //  • Üye: yalnızca KENDİ adına ve yalnızca ödünç alıp okuduğu kitaplara yorum yazar.
        //         Bir kitaba tek yorum yapar (tekrar kaydederse güncellenir), yalnızca kendi yorumunu siler,
        //         başkalarının yorumlarını oylar (kendi yorumunu oylayamaz).
        //  • Görevli/Yönetici: yorum yazmaz ve oylamaz; uygunsuz yorumları kaldırır (moderasyon) ve
        //         yorum yazan üyeyi yorum bölümünden GEÇİCİ (1–365 gün) veya KALICI olarak engelleyebilir.
        // =========================================================================
        private Panel BuildPage7Reviews()
        {
            var page = new BufferedPanel { BackColor = Color.FromArgb(241, 245, 249) };

            var filterBar = CreateTopFilterCard();
            filterBar.Controls.Add(new Label { Text = "📚 Kitaba Göre Filtrele:", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Location = new Point(16, 16), AutoSize = true });
            _cmbYorumFiltreKitap = new ComboBox { Location = new Point(172, 13), Width = 290, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbYorumFiltreKitap.SelectedIndexChanged += (s, e) => RefreshReviewsTab();

            filterBar.Controls.Add(new Label { Text = "🔍 Yorum Ara:", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Location = new Point(480, 16), AutoSize = true });
            _txtYorumAra = new TextBox { Location = new Point(580, 13), Width = 220, PlaceholderText = "Yorum içeriği veya üye ara..." };
            _txtYorumAra.TextChanged += (s, e) => RefreshReviewsTab();

            _lblYorumIstatistik = new Label
            {
                Text = "",
                Tag = "accent",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(217, 119, 6),
                Location = new Point(820, 16),
                AutoSize = true
            };
            filterBar.Controls.AddRange(new Control[] { _cmbYorumFiltreKitap, _txtYorumAra, _lblYorumIstatistik });

            var split = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(0, 10, 0, 0) };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64F));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 64F));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 36F));

            var cardGrid = CreateCardPanel("💬  Okuyucu Kitap Yorumları ve Değerlendirmeleri", out var pnlGridBody);
            _dgvYorumlar = CreateModernGrid();
            _dgvYorumlar.SelectionChanged += DgvYorumlar_SelectionChanged;
            pnlGridBody.Controls.Add(_dgvYorumlar);

            var cardDetail = CreateCardPanel(IsMember ? "👍  Seçili Yorum Detayı ve Değerlendirme" : "🛡️  Seçili Yorum Detayı ve Moderasyon", out var pnlDetailBody);
            _lblSeciliYorumBaslik = new Label
            {
                Text = "Seçili Yorum:",
                Tag = "accent",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(37, 99, 235),
                Dock = DockStyle.Top,
                Height = 26,
                AutoEllipsis = true
            };
            _lblSeciliYorumDetay = new Label
            {
                Text = IsMember
                    ? "Tablodan bir yorum seçerek tamamını okuyabilir, başka okuyucuların yorumlarını beğenebilir veya beğenmeyebilirsiniz. Aynı butona tekrar basmak oyunuzu geri alır."
                    : "Tablodan bir yorum seçerek tamamını okuyabilirsiniz. Kurallara aykırı (hakaret, reklam, spoiler vb.) yorumları kaldırabilir, yorumu yazan üyeyi yorum bölümünden geçici veya kalıcı olarak engelleyebilirsiniz.",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                Dock = DockStyle.Top,
                Height = 60,
                AutoEllipsis = true
            };
            var reviewButtons = new Panel { Dock = DockStyle.Top, Height = 48 };

            if (IsMember)
            {
                _btnLike = CreateActionButton("👍  Beğen", new Point(0, 6), new Size(150, 38), Color.FromArgb(22, 163, 74), () => VoteSelectedReview(true));
                _btnDislike = CreateActionButton("👎  Beğenme", new Point(158, 6), new Size(150, 38), Color.FromArgb(217, 119, 6), () => VoteSelectedReview(false));
                _btnDeleteReview = CreateActionButton("🗑️  Yorumumu Sil", new Point(316, 6), new Size(170, 38), Color.FromArgb(220, 38, 38), BtnYorumSil_Click);
                reviewButtons.Controls.AddRange(new Control[] { _btnLike, _btnDislike, _btnDeleteReview });
            }
            else
            {
                _btnDeleteReview = CreateActionButton("🛡️  Yorumu Kaldır (Moderasyon)", new Point(0, 6), new Size(250, 38), Color.FromArgb(220, 38, 38), BtnYorumSil_Click);
                _btnBanMember = CreateActionButton("🚫  Yorum Yazarını Engelle", new Point(258, 6), new Size(220, 38), Color.FromArgb(194, 65, 12), BtnYorumYazariEngelle_Click);
                _btnLiftBan = CreateActionButton("✅  Engeli Kaldır", new Point(486, 6), new Size(160, 38), Color.FromArgb(22, 163, 74), BtnYorumYazariEngelKaldir_Click);
                reviewButtons.Controls.AddRange(new Control[] { _btnDeleteReview, _btnBanMember, _btnLiftBan });
                _btnBanMember.Enabled = false;
                _btnLiftBan.Visible = false;
            }
            // Dock=Top kontrollerde son eklenen en üstte yerleşir
            pnlDetailBody.Controls.Add(reviewButtons);
            pnlDetailBody.Controls.Add(_lblSeciliYorumDetay);
            pnlDetailBody.Controls.Add(_lblSeciliYorumBaslik);
            _btnDeleteReview.Enabled = false;
            if (IsMember) _btnDeleteReview.Visible = false; // üye: yalnızca kendi yorumunda görünür
            if (_btnLike != null) { _btnLike.Enabled = false; _btnDislike.Enabled = false; }

            var cardForm = CreateCardPanel(IsMember ? "✍️  Okuduğunuz Kitap Hakkında Yorum Yazın" : "ℹ️  Yorum Kuralları", out var pnlForm);
            pnlForm.AutoScroll = true;

            if (IsMember)
            {
                int ry = 14;
                pnlForm.Controls.Add(new Label { Text = "Yorum Yapan:", UseMnemonic = false, Font = new Font("Segoe UI", 9F, FontStyle.Bold), Location = new Point(12, ry + 2), AutoSize = true });
                _lblYorumYapan = new Label
                {
                    Text = $"👤 {U.AdSoyad}",
                    Tag = "accent",
                    UseMnemonic = false,
                    Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                    ForeColor = Color.FromArgb(37, 99, 235),
                    Location = new Point(140, ry + 2),
                    AutoSize = true
                };
                pnlForm.Controls.Add(_lblYorumYapan);
                ry += 32;

                AddComboRow(pnlForm, "Okuduğunuz Kitap:", out _cmbYorumKitap, ref ry);
                _cmbYorumKitap.SelectedIndexChanged += (s, e) => LoadOwnReviewForSelectedBook();

                pnlForm.Controls.Add(new Label { Text = "Kitap Puanı:", UseMnemonic = false, Font = new Font("Segoe UI", 9F, FontStyle.Bold), Location = new Point(12, ry + 4), AutoSize = true });
                _cmbYorumPuan = new ComboBox { Font = new Font("Segoe UI", 9.5F), Location = new Point(140, ry), Width = 228, DropDownStyle = ComboBoxStyle.DropDownList };
                _cmbYorumPuan.Items.AddRange(new object[]
                {
                    "5 - ⭐⭐⭐⭐⭐ (Mükemmel)",
                    "4 - ⭐⭐⭐⭐ (Çok İyi)",
                    "3 - ⭐⭐⭐ (İyi)",
                    "2 - ⭐⭐ (Orta)",
                    "1 - ⭐ (Zayıf)"
                });
                _cmbYorumPuan.SelectedIndex = 0;
                pnlForm.Controls.Add(_cmbYorumPuan);
                ry += 38;

                pnlForm.Controls.Add(new Label { Text = "Yorumunuz (10–1000 karakter):", UseMnemonic = false, Font = new Font("Segoe UI", 9F, FontStyle.Bold), Location = new Point(12, ry), AutoSize = true });
                ry += 24;
                _txtYorumMetni = new TextBox
                {
                    Multiline = true,
                    ScrollBars = ScrollBars.Vertical,
                    MaxLength = 1000,
                    Font = new Font("Segoe UI", 9.5F),
                    Location = new Point(12, ry),
                    Size = new Size(356, 130),
                    PlaceholderText = "Kitap hakkındaki düşüncelerinizi ve bu kitabı ödünç alacak okuyuculara tavsiyelerinizi yazın..."
                };
                pnlForm.Controls.Add(_txtYorumMetni);
                ry += 138;

                _lblYorumBilgi = new Label
                {
                    Tag = "muted",
                    UseMnemonic = false,
                    Font = new Font("Segoe UI", 8.5F),
                    Location = new Point(12, ry),
                    Size = new Size(356, 66)
                };
                pnlForm.Controls.Add(_lblYorumBilgi);
                ry += 70;

                _btnYorumEkle = CreateActionButton("💬  Yorumu Yayınla", new Point(12, ry), new Size(356, 42), Color.FromArgb(37, 99, 235), BtnYorumEkle_Click);
                pnlForm.Controls.Add(_btnYorumEkle);
            }
            else
            {
                var lblKurallar = new Label
                {
                    Text = "• Yorumları yalnızca okuyucu üyeler, kendi hesaplarıyla ve yalnızca ödünç alıp okudukları kitaplara yazabilir (kitap başına tek yorum).\n\n" +
                           "• Üyeler kendi yorumlarını oylayamaz; her üyenin bir yoruma tek oyu vardır.\n\n" +
                           "• Görevliler ve yöneticiler yorum yazmaz ve oy kullanmaz. Kurallara aykırı yorumları 'Yorumu Kaldır' ile silebilir.\n\n" +
                           "• Kuralları ihlal eden üye 'Yorum Yazarını Engelle' ile geçici (1–365 gün) veya kalıcı olarak engellenebilir. Engelli üye yorumları okuyabilir; ancak yorum yazamaz, yorumunu düzenleyemez ve oy kullanamaz. Geçici engel süre dolunca kendiliğinden kalkar. Tüm işlemler sistem kayıtlarına işlenir.",
                    Tag = "muted",
                    UseMnemonic = false,
                    Font = new Font("Segoe UI", 9F),
                    Dock = DockStyle.Top,
                    Padding = new Padding(4, 4, 4, 0)
                };
                var lblEngelBaslik = new Label
                {
                    Text = "⛔  Yorum Bölümünden Engelli Üyeler",
                    Tag = "accent",
                    UseMnemonic = false,
                    Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                    ForeColor = Color.FromArgb(37, 99, 235),
                    Dock = DockStyle.Top,
                    Height = 34,
                    TextAlign = ContentAlignment.BottomLeft
                };
                _dgvEngelliler = CreateModernGrid(); // Dock = Fill
                _dgvEngelliler.MultiSelect = false;
                var pnlListeAlt = new Panel { Dock = DockStyle.Bottom, Height = 52 };
                var btnListeKaldir = CreateActionButton("✅  Seçili Üyenin Engelini Kaldır", new Point(0, 8), new Size(356, 40), Color.FromArgb(22, 163, 74), BtnEngelListesindenKaldir_Click);
                btnListeKaldir.Dock = DockStyle.Bottom;
                pnlListeAlt.Controls.Add(btnListeKaldir);

                // Dock sırası: son eklenen önce yerleşir -> kurallar en üstte, liste kalan alanı doldurur, buton en altta
                pnlForm.AutoScroll = false;
                pnlForm.Controls.Add(_dgvEngelliler);
                pnlForm.Controls.Add(pnlListeAlt);
                pnlForm.Controls.Add(lblEngelBaslik);
                pnlForm.Controls.Add(lblKurallar);
                void KuralYuksekligi() => lblKurallar.Height = TextRenderer.MeasureText(lblKurallar.Text, lblKurallar.Font,
                    new Size(Math.Max(100, lblKurallar.ClientSize.Width - 8), int.MaxValue), TextFormatFlags.WordBreak).Height + 10;
                lblKurallar.Resize += (s, e) => { if (lblKurallar.Width > 0) KuralYuksekligi(); };
                KuralYuksekligi();
            }

            split.Controls.Add(cardGrid, 0, 0);
            split.Controls.Add(cardDetail, 0, 1);
            split.Controls.Add(cardForm, 1, 0);
            split.SetRowSpan(cardForm, 2);

            page.Controls.Add(split);
            page.Controls.Add(filterBar);
            return page;
        }

        // =========================================================================
        // ÜYE (OKUYUCU) SAYFALARI
        // =========================================================================
        private Panel BuildMemberDashboard()
        {
            var page = new BufferedPanel { BackColor = Color.FromArgb(241, 245, 249) };

            var kpiGrid = new BufferedTableLayoutPanel { Dock = DockStyle.Top, Height = 104, ColumnCount = 6, RowCount = 1, Margin = new Padding(0) };
            for (int i = 0; i < 6; i++)
                kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16.66F));

            kpiGrid.Controls.Add(CreateKpiCard("ÖDÜNÇTEKİ KİTAPLARIM", out _kpiMyLoans, Color.FromArgb(59, 130, 246), "Elinizdeki / üyelik limiti"), 0, 0);
            kpiGrid.Controls.Add(CreateKpiCard("EN YAKIN İADE TARİHİ", out _kpiMyDue, Color.FromArgb(139, 92, 246), "Gecikmeyin, ceza işler"), 1, 0);
            kpiGrid.Controls.Add(CreateKpiCard("CEZA BORCUM", out _kpiMyDebt, Color.FromArgb(245, 158, 11), "Bankoda ödenir"), 2, 0);
            kpiGrid.Controls.Add(CreateKpiCard("REZERVASYONLARIM", out _kpiMyRez, Color.FromArgb(14, 165, 233), "Sırada beklediğim kitap"), 3, 0);
            kpiGrid.Controls.Add(CreateKpiCard("YORUMLARIM", out _kpiMyReviews, Color.FromArgb(16, 185, 129), "Yazdığım değerlendirme"), 4, 0);
            kpiGrid.Controls.Add(CreateKpiCard("ÜYELİK TÜRÜ", out _kpiMyType, Color.FromArgb(99, 102, 241), "Limit ve süre kuralı"), 5, 0);

            var bodyGrid = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(0, 12, 0, 0) };
            bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
            bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));

            var cardLoans = CreateCardPanel("📖  Şu An Elimdeki Kitaplar", out var pnlLoans);
            _dgvMyActiveLoans = CreateModernGrid();
            pnlLoans.Controls.Add(_dgvMyActiveLoans);

            var cardTop = CreateCardPanel("🏆  Okuyucuların En Beğendiği Kitaplar", out var pnlTop);
            _dgvTopBooks = CreateModernGrid();
            pnlTop.Controls.Add(_dgvTopBooks);

            bodyGrid.Controls.Add(cardLoans, 0, 0);
            bodyGrid.Controls.Add(cardTop, 1, 0);

            page.Controls.Add(bodyGrid);
            page.Controls.Add(kpiGrid);
            return page;
        }

        private Panel BuildMemberLoansPage()
        {
            var page = new BufferedPanel { BackColor = Color.FromArgb(241, 245, 249) };

            var grid = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 56F));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 44F));

            // Ödünç geçmişi + süre uzatma
            var cardLoans = CreateCardPanel("🔄  Ödünç Geçmişim", out var pnlLoans);
            _dgvMyLoans = CreateModernGrid();
            var loanBar = new Panel { Dock = DockStyle.Top, Height = 48 };
            loanBar.Controls.Add(CreateActionButton("⏱️  Seçili Ödüncün Süresini Uzat", new Point(0, 4), new Size(250, 36), Color.FromArgb(37, 99, 235), BtnSureUzat_Click));
            pnlLoans.Controls.Add(_dgvMyLoans);
            pnlLoans.Controls.Add(new Label
            {
                Text = "Süre uzatma: her ödünç için 1 kez, gecikmemiş ve başka üyenin rezervasyonu olmayan kitaplarda yapılabilir. Kitap iadesi kütüphane bankosunda yapılır.",
                Tag = "muted",
                UseMnemonic = false,
                Dock = DockStyle.Top,
                Height = 24,
                Font = new Font("Segoe UI", 8.5F)
            });
            pnlLoans.Controls.Add(loanBar);

            // Cezalar
            var cardFines = CreateCardPanel("⚠️  Gecikme Cezalarım", out var pnlFines);
            _dgvMyFines = CreateModernGrid();
            pnlFines.Controls.Add(_dgvMyFines);
            pnlFines.Controls.Add(new Label
            {
                Text = $"Gecikme cezası günlük {PgDatabaseService.GunlukCezaTutari:N2} TL'dir. Ödenmemiş borcunuz varken yeni kitap alamaz ve süre uzatamazsınız. Ödeme kütüphane bankosunda yapılır.",
                Tag = "muted",
                UseMnemonic = false,
                Dock = DockStyle.Top,
                Height = 40,
                Font = new Font("Segoe UI", 8.5F)
            });

            // Rezervasyonlar
            var cardRez = CreateCardPanel("📅  Rezervasyonlarım (Bekleme Sırası)", out var pnlRez);
            _dgvMyRez = CreateModernGrid();
            var rezBar = new Panel { Dock = DockStyle.Top, Height = 48 };
            rezBar.Controls.Add(CreateActionButton("✖  Seçili Rezervasyonu İptal Et", new Point(0, 4), new Size(250, 36), Color.FromArgb(220, 38, 38), BtnMyRezIptal_Click));
            pnlRez.Controls.Add(_dgvMyRez);
            pnlRez.Controls.Add(new Label
            {
                Text = $"Yeni rezervasyonu 'Kitap Kataloğu' sayfasından, tüm nüshaları ödünçte olan kitaplar için yapabilirsiniz (en fazla {PgDatabaseService.MaxBekleyenRezervasyon} bekleyen talep).",
                Tag = "muted",
                UseMnemonic = false,
                Dock = DockStyle.Top,
                Height = 40,
                Font = new Font("Segoe UI", 8.5F)
            });
            pnlRez.Controls.Add(rezBar);

            grid.Controls.Add(cardLoans, 0, 0);
            grid.SetColumnSpan(cardLoans, 2);
            grid.Controls.Add(cardFines, 0, 1);
            grid.Controls.Add(cardRez, 1, 1);

            page.Controls.Add(grid);
            return page;
        }

        private Panel BuildMemberProfilePage()
        {
            var page = new BufferedPanel { BackColor = Color.FromArgb(241, 245, 249) };

            var grid = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            var cardInfo = CreateCardPanel("🪪  Üyelik Bilgilerim", out var pnlInfo);
            pnlInfo.AutoScroll = true;
            _lblProfOzet = new Label
            {
                UseMnemonic = false,
                Font = new Font("Segoe UI", 10F),
                Dock = DockStyle.Top,
                Height = 370,
                Padding = new Padding(8, 6, 8, 0)
            };
            pnlInfo.Controls.Add(new Label
            {
                Text = "Ad, soyad, TC kimlik numarası, doğum tarihi ve üyelik türü kimlik doğrulaması gerektirdiğinden yalnızca kütüphane görevlisi tarafından değiştirilebilir.",
                Tag = "muted",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.5F),
                Dock = DockStyle.Top,
                Height = 44,
                Padding = new Padding(8, 0, 8, 0)
            });
            pnlInfo.Controls.Add(_lblProfOzet);

            var cardEdit = CreateCardPanel("✏️  İletişim Bilgilerimi Güncelle", out var pnlEdit);
            pnlEdit.AutoScroll = true;
            int y = 12;
            AddFormRow(pnlEdit, "E-Posta:", out _txtProfEposta, ref y, "");
            AddFormRow(pnlEdit, "Telefon:", out _txtProfTel, ref y, "");
            AddFormRow(pnlEdit, "İl:", out _txtProfIl, ref y, "");
            AddFormRow(pnlEdit, "İlçe:", out _txtProfIlce, ref y, "");
            AddFormRow(pnlEdit, "Açık Adres:", out _txtProfAdres, ref y, "");
            _txtProfTel.PlaceholderText = "05XXXXXXXXX";
            y += 8;
            pnlEdit.Controls.Add(CreateActionButton("💾  Bilgilerimi Kaydet", new Point(12, y), new Size(356, 38), Color.FromArgb(22, 163, 74), BtnProfilKaydet_Click));
            y += 50;
            pnlEdit.Controls.Add(CreateActionButton("🔒  Şifremi Değiştir", new Point(12, y), new Size(356, 38), Color.FromArgb(71, 85, 105), ShowChangePasswordDialog));

            grid.Controls.Add(cardInfo, 0, 0);
            grid.Controls.Add(cardEdit, 1, 0);
            page.Controls.Add(grid);
            return page;
        }

        /// <summary>Katalog sayfasında üyeye gösterilen sağ panel: kitap detayı + rezervasyon.</summary>
        private void BuildMemberBookPanel(Panel pnl)
        {
            _lblKitapDetay = new Label
            {
                Text = "Listeden bir kitap seçin.",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.6F),
                Location = new Point(12, 10),
                Size = new Size(356, 300)
            };
            pnl.Controls.Add(_lblKitapDetay);
            pnl.Controls.Add(CreateActionButton("📅  Bu Kitap İçin Rezervasyon Yap", new Point(12, 318), new Size(356, 40), Color.FromArgb(109, 40, 217), BtnUyeRezervasyon_Click));
            pnl.Controls.Add(new Label
            {
                Text = "Rafta nüshası olan kitaplar için rezervasyon gerekmez; kütüphaneye gelerek görevliden ödünç alabilirsiniz. Tüm nüshalar ödünçteyse sıraya girersiniz; kitap iade edildiğinde sıradaki üyeye ayrılır.",
                Tag = "muted",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.5F),
                Location = new Point(12, 366),
                Size = new Size(356, 70)
            });
        }

        private void ShowChangePasswordDialog()
        {
            using var dlg = new Form
            {
                Text = "Şifre Değiştir",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(400, 250),
                Font = new Font("Segoe UI", 9.5F),
                BackColor = Color.White
            };
            TextBox Row(string label, int y)
            {
                dlg.Controls.Add(new Label { Text = label, Location = new Point(20, y + 4), AutoSize = true, Font = new Font("Segoe UI", 9F, FontStyle.Bold) });
                var t = new TextBox { Location = new Point(170, y), Width = 205, UseSystemPasswordChar = true };
                dlg.Controls.Add(t);
                return t;
            }
            var txtMevcut = Row("Mevcut Şifre:", 20);
            var txtYeni = Row("Yeni Şifre:", 58);
            var txtTekrar = Row("Yeni Şifre (Tekrar):", 96);
            dlg.Controls.Add(new Label
            {
                Text = "En az 8 karakter; en az bir harf ve bir rakam içermelidir.",
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(20, 134),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5F)
            });
            var btnOk = new Button { Text = "Şifreyi Değiştir", Location = new Point(170, 180), Size = new Size(130, 34) };
            var btnCancel = new Button { Text = "Vazgeç", Location = new Point(306, 180), Size = new Size(70, 34), DialogResult = DialogResult.Cancel };
            btnOk.Click += (s, e) =>
            {
                var res = _db.ChangePassword(txtMevcut.Text, txtYeni.Text, txtTekrar.Text);
                MessageBox.Show(dlg, res.Message, "Şifre Değiştir", MessageBoxButtons.OK, res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                if (res.Success) dlg.DialogResult = DialogResult.OK;
            };
            dlg.Controls.AddRange(new Control[] { btnOk, btnCancel });
            dlg.AcceptButton = btnOk;
            dlg.CancelButton = btnCancel;
            dlg.ShowDialog(this);
        }

        // =========================================================================
        // VERİ YÜKLEME VE DOĞAL TÜRKÇE SÜTUN BAŞLIKLARI
        // =========================================================================
        private static int ToInt(object v) => v == null || v == DBNull.Value ? 0 : Convert.ToInt32(v);
        private static string Tarih(object v, string fmt = "dd.MM.yyyy") => v == null || v == DBNull.Value ? "-" : Convert.ToDateTime(v).ToString(fmt);
        private IEnumerable<DataRow> T(string name) => _db.Db.Tables[name].AsEnumerable();

        private Dictionary<int, string> KullaniciAdMap() =>
            T("kullanicilar").ToDictionary(r => ToInt(r["kullanici_id"]), r => $"{r["ad"]} {r["soyad"]}");

        private Dictionary<int, string> UyeAdMap()
        {
            var kul = KullaniciAdMap();
            return T("uyeler").ToDictionary(r => ToInt(r["uye_id"]), r => kul.GetValueOrDefault(ToInt(r["kullanici_id"]), ""));
        }

        private Dictionary<int, string> KitapAdMap() =>
            T("kitaplar").ToDictionary(r => ToInt(r["kitap_id"]), r => r["kitap_adi"].ToString());

        private void ShowResult((bool Success, string Message) res, string title)
        {
            MessageBox.Show(this, res.Message, title, MessageBoxButtons.OK, res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            if (res.Success) RefreshAllViews();
        }

        private bool Confirm(string message, string title) =>
            MessageBox.Show(this, message, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        private void RefreshAllViews()
        {
            PopulateDropdowns();
            if (IsMember)
            {
                RefreshMemberDashboard();
                RefreshBooksTab();
                RefreshMemberLoans();
                RefreshReviewsTab();
                RefreshMemberProfile();
                ApplyAllColumnWeights();
                return;
            }
            RefreshDashboardTab();
            RefreshBooksTab();
            RefreshLoansTab();
            RefreshMembersTab();
            RefreshStaffTab();
            ShowReport(1);
            RefreshAuditHistory();
            RefreshReviewsTab();
            ApplyAllColumnWeights();
        }

        private void PopulateDropdowns()
        {
            var katTable = _db.Db.Tables["kategoriler"];
            var subeTable = _db.Db.Tables["kutuphane_subeleri"];
            if (_cmbFiltreKategori != null && _cmbFiltreKategori.Items.Count == 0)
            {
                _cmbFiltreKategori.Items.Add("Tüm Kategoriler");
                foreach (DataRow r in katTable.Rows) _cmbFiltreKategori.Items.Add(r["kategori_adi"].ToString());
                _cmbFiltreKategori.SelectedIndex = 0;
            }
            if (_cmbFiltreSube != null && _cmbFiltreSube.Items.Count == 0)
            {
                _cmbFiltreSube.Items.Add("Tüm Şubeler");
                foreach (DataRow r in subeTable.Rows) _cmbFiltreSube.Items.Add(r["sube_adi"].ToString());
                _cmbFiltreSube.SelectedIndex = 0;
            }

            // Yorum filtresi her yenilemede yeniden kurulur (yeni eklenen kitaplar da görünsün)
            if (_cmbYorumFiltreKitap != null)
            {
                string prev = _cmbYorumFiltreKitap.SelectedItem?.ToString();
                _cmbYorumFiltreKitap.BeginUpdate();
                _cmbYorumFiltreKitap.Items.Clear();
                _cmbYorumFiltreKitap.Items.Add("Tüm Kitaplar");
                foreach (DataRow kr in _db.Db.Tables["kitaplar"].Rows)
                    _cmbYorumFiltreKitap.Items.Add(kr["kitap_adi"].ToString());
                _cmbYorumFiltreKitap.EndUpdate();
                int idx = prev != null ? _cmbYorumFiltreKitap.Items.IndexOf(prev) : -1;
                _cmbYorumFiltreKitap.SelectedIndex = idx >= 0 ? idx : 0;
            }

            if (IsMember)
            {
                // Yorum yazılabilecek kitaplar: yalnızca üyenin ödünç geçmişindeki kitaplar
                var okunan = new HashSet<int>(_db.GetReviewableBookIds(U.UyeId.Value));
                var dtOkunan = new DataTable();
                dtOkunan.Columns.Add("kitap_id", typeof(int));
                dtOkunan.Columns.Add("etiket", typeof(string));
                foreach (DataRow kr in T("kitaplar").Where(r => okunan.Contains(ToInt(r["kitap_id"]))).OrderBy(r => r["kitap_adi"].ToString()))
                {
                    bool yorumVar = _db.GetOwnReview(U.UyeId.Value, ToInt(kr["kitap_id"])) != null;
                    dtOkunan.Rows.Add(kr["kitap_id"], kr["kitap_adi"] + (yorumVar ? "  ✓ (yorumladınız)" : ""));
                }
                BindCombo(_cmbYorumKitap, dtOkunan, "etiket", "kitap_id");
                LoadOwnReviewForSelectedBook();
                return;
            }

            BindCombo(_cmbKitapKategori, katTable, "kategori_adi", "kategori_id");
            BindCombo(_cmbKitapYayinevi, _db.Db.Tables["yayinevleri"], "yayinevi_adi", "yayinevi_id");
            BindCombo(_cmbKitapSube, subeTable, "sube_adi", "sube_id");

            var dtYazarCombo = new DataTable();
            dtYazarCombo.Columns.Add("yazar_id", typeof(int));
            dtYazarCombo.Columns.Add("ad_soyad", typeof(string));
            foreach (DataRow r in T("yazarlar").OrderBy(r => r["yazar_ad"].ToString()))
                dtYazarCombo.Rows.Add(r["yazar_id"], $"{r["yazar_ad"]} {r["yazar_soyad"]}");
            BindCombo(_cmbKitapYazar, dtYazarCombo, "ad_soyad", "yazar_id");

            // Ödünç ve rezervasyon için yalnızca hesabı AKTİF olan üyeler listelenir
            var kulRows = T("kullanicilar").ToDictionary(r => ToInt(r["kullanici_id"]), r => r);
            var dtUyeCombo = new DataTable();
            dtUyeCombo.Columns.Add("uye_id", typeof(int));
            dtUyeCombo.Columns.Add("uye_etiket", typeof(string));
            foreach (DataRow ur in T("uyeler"))
            {
                if (!kulRows.TryGetValue(ToInt(ur["kullanici_id"]), out var kr)) continue;
                if (kr["aktif_mi"] != DBNull.Value && !Convert.ToBoolean(kr["aktif_mi"])) continue;
                dtUyeCombo.Rows.Add(ur["uye_id"], $"{kr["ad"]} {kr["soyad"]} ({ur["uyelik_no"]} · {ur["uyelik_tipi"]})");
            }
            BindCombo(_cmbOduncUye, dtUyeCombo, "uye_etiket", "uye_id");
            BindCombo(_cmbRezUye, dtUyeCombo.Copy(), "uye_etiket", "uye_id");

            var dtKitapCombo = new DataTable();
            dtKitapCombo.Columns.Add("kitap_id", typeof(int));
            dtKitapCombo.Columns.Add("etiket", typeof(string));
            foreach (DataRow kr in T("kitaplar").OrderBy(r => r["kitap_adi"].ToString()))
                dtKitapCombo.Rows.Add(kr["kitap_id"], $"{kr["kitap_adi"]}  (rafta {kr["mevcut_adet"]}/{kr["toplam_adet"]})");
            BindCombo(_cmbOduncKitap, dtKitapCombo, "etiket", "kitap_id");
            BindCombo(_cmbRezKitap, dtKitapCombo.Copy(), "etiket", "kitap_id");
            PopulateAvailableCopiesForLoan();
            UpdateLoanRuleLabel();

            if (_cmbPerSube != null)
            {
                var kulAd = KullaniciAdMap();
                var dtPerCombo = new DataTable();
                dtPerCombo.Columns.Add("personel_id", typeof(int));
                dtPerCombo.Columns.Add("per_etiket", typeof(string));
                dtPerCombo.Rows.Add(0, "— Yok (en üst yönetici) —");
                foreach (DataRow pr in T("personeller"))
                    dtPerCombo.Rows.Add(pr["personel_id"], $"{kulAd.GetValueOrDefault(ToInt(pr["kullanici_id"]), pr["sicil_no"].ToString())} ({pr["unvan"]})");
                BindCombo(_cmbPerSube, subeTable.Copy(), "sube_adi", "sube_id");
                BindCombo(_cmbPerYonetici, dtPerCombo, "per_etiket", "personel_id");
            }
        }

        private void BindCombo(ComboBox cmb, DataTable dt, string displayMember, string valueMember)
        {
            if (cmb == null) return;
            object prev = cmb.SelectedValue;
            cmb.DataSource = dt;
            cmb.DisplayMember = displayMember;
            cmb.ValueMember = valueMember;
            if (prev != null)
            {
                try { cmb.SelectedValue = prev; } catch { }
            }
        }

        private static int SelectedId(ComboBox cmb)
        {
            if (cmb?.SelectedValue == null) return 0;
            return int.TryParse(cmb.SelectedValue.ToString(), out int v) ? v : 0;
        }

        private void PopulateAvailableCopiesForLoan()
        {
            if (_cmbOduncKopya == null) return;
            int kitapId = SelectedId(_cmbOduncKitap);

            var dtKopya = new DataTable();
            dtKopya.Columns.Add("kopya_no", typeof(int));
            dtKopya.Columns.Add("etiket", typeof(string));
            foreach (DataRow kr in T("kitap_kopyalari").Where(r => ToInt(r["kitap_id"]) == kitapId && r["kopya_durumu"].ToString() == "Rafta"))
                dtKopya.Rows.Add(kr["kopya_no"], $"Nüsha #{kr["kopya_no"]} — {kr["barkod_no"]} ({kr["kondisyon_durumu"]})");
            if (dtKopya.Rows.Count == 0)
                dtKopya.Rows.Add(0, "Rafta uygun nüsha yok");

            _cmbOduncKopya.DataSource = dtKopya;
            _cmbOduncKopya.DisplayMember = "etiket";
            _cmbOduncKopya.ValueMember = "kopya_no";
        }

        private void UpdateLoanRuleLabel()
        {
            if (_lblOduncKural == null) return;
            int uyeId = SelectedId(_cmbOduncUye);
            var ur = T("uyeler").FirstOrDefault(r => ToInt(r["uye_id"]) == uyeId);
            if (ur == null) { _lblOduncKural.Text = $"İşlemi yapan görevli: {U?.AdSoyad}"; return; }
            var kural = _db.GetUyelikKuraliByUye(uyeId);
            decimal borc = Convert.ToDecimal(ur["toplam_ceza_borcu"]);
            _lblOduncKural.Text =
                $"Üyelik: {kural.Tip} · Limit {ToInt(ur["aktif_odunc_sayisi"])}/{kural.MaxOdunc} kitap · Süre {kural.SureGun} gün" +
                (borc > 0 ? $"\n⚠ Ödenmemiş ceza borcu: {borc:N2} TL" : "\nCeza borcu yok") +
                $"\nİşlemi yapan görevli: {U?.AdSoyad}";
        }

        private void RefreshDashboardTab()
        {
            if (_kpiKitap == null) return;
            int topKitap = T("kitaplar").Count();
            int topNusha = T("kitap_kopyalari").Count();
            int raftaNusha = T("kitap_kopyalari").Count(r => r["kopya_durumu"].ToString() == "Rafta");
            var aktifKul = new HashSet<int>(T("kullanicilar").Where(r => r["aktif_mi"] == DBNull.Value || Convert.ToBoolean(r["aktif_mi"])).Select(r => ToInt(r["kullanici_id"])));
            int aktifUye = T("uyeler").Count(r => aktifKul.Contains(ToInt(r["kullanici_id"])));
            int aktifOdunc = T("odunc_islemleri").Count(r => r["odunc_durumu"].ToString() != "İade Edildi");
            int geciken = T("odunc_islemleri").Count(r => r["odunc_durumu"].ToString() == "Gecikmiş");
            decimal topCeza = T("cezalar").Where(r => !Convert.ToBoolean(r["odeme_durumu"])).Sum(r => Convert.ToDecimal(r["toplam_ceza_tutari"]));
            int bekleyenRez = T("rezervasyonlar").Count(r => r["rezervasyon_durumu"].ToString() == "Beklemede");

            _kpiKitap.Text = $"{topKitap} Kitap ({topNusha} Nüsha)";
            _kpiMevcut.Text = $"{raftaNusha} Nüsha Rafta";
            _kpiUye.Text = $"{aktifUye} Aktif Üye";
            _kpiOdunc.Text = $"{aktifOdunc} Kitap Ödünçte";
            // Gecikme sayısı alt satırda gösterilir: büyük sayılarda başlık kart dışına taşmaz
            if (_kpiOdunc.Parent?.Controls["kpiAlt"] is Label kpiOduncAlt)
                kpiOduncAlt.Text = geciken > 0 ? $"⚠ {geciken} tanesinin iade süresi geçti" : "Üyelerde bulunan kitap";
            _kpiCeza.Text = $"{topCeza:N2} TL";
            _kpiRez.Text = $"{bekleyenRez} Talep";

            var dtSube = new DataTable();
            dtSube.Columns.Add("No", typeof(int));
            dtSube.Columns.Add("Şube Adı", typeof(string));
            dtSube.Columns.Add("Şehir / İlçe", typeof(string));
            dtSube.Columns.Add("Telefon", typeof(string));
            dtSube.Columns.Add("Toplam Nüsha", typeof(int));
            foreach (DataRow sr in T("kutuphane_subeleri"))
                dtSube.Rows.Add(sr["sube_id"], sr["sube_adi"], $"{sr["sehir"]} / {sr["ilce"]}", sr["telefon"], sr["toplam_kitap_sayisi"]);
            _dgvDashSubeler.DataSource = dtSube;

            _dgvDashOdunc.DataSource = BuildCleanLoanTable("", "Tümü");
            _dgvDashLogs.DataSource = BuildCleanAuditTable(8);
        }

        private void RefreshBooksTab()
        {
            if (_dgvKitaplar == null) return;
            string q = (_txtKitapAra?.Text ?? "").Trim().ToLowerInvariant();
            string katFilter = _cmbFiltreKategori?.SelectedIndex > 0 ? _cmbFiltreKategori.SelectedItem.ToString() : "";
            string subeFilter = _cmbFiltreSube?.SelectedIndex > 0 ? _cmbFiltreSube.SelectedItem.ToString() : "";

            var dt = new DataTable();
            dt.Columns.Add("No", typeof(int));
            dt.Columns.Add("ISBN", typeof(string));
            dt.Columns.Add("Kitap Adı", typeof(string));
            dt.Columns.Add("Yazar", typeof(string));
            dt.Columns.Add("Kategori", typeof(string));
            dt.Columns.Add("Yayınevi", typeof(string));
            dt.Columns.Add("Şube", typeof(string));
            dt.Columns.Add("Basım Yılı", typeof(int));
            dt.Columns.Add("Sayfa", typeof(int));
            dt.Columns.Add("Toplam", typeof(int));
            dt.Columns.Add("Rafta", typeof(int));
            dt.Columns.Add("Puan", typeof(string));

            var katMap = T("kategoriler").ToDictionary(r => ToInt(r["kategori_id"]), r => r["kategori_adi"].ToString());
            var yayMap = T("yayinevleri").ToDictionary(r => ToInt(r["yayinevi_id"]), r => r["yayinevi_adi"].ToString());
            var subeMap = T("kutuphane_subeleri").ToDictionary(r => ToInt(r["sube_id"]), r => r["sube_adi"].ToString());
            var yazMap = T("yazarlar").ToDictionary(r => ToInt(r["yazar_id"]), r => $"{r["yazar_ad"]} {r["yazar_soyad"]}");
            var puanlar = _db.GetBookRatings();

            foreach (DataRow kr in T("kitaplar"))
            {
                int kid = ToInt(kr["kitap_id"]);
                string katAdi = katMap.GetValueOrDefault(ToInt(kr["kategori_id"]), "");
                string yayAdi = yayMap.GetValueOrDefault(ToInt(kr["yayinevi_id"]), "");
                string subeAdi = subeMap.GetValueOrDefault(ToInt(kr["sube_id"]), "");
                var yazarAdlari = T("kitap_yazarlari").Where(x => ToInt(x["kitap_id"]) == kid)
                    .Select(x => yazMap.GetValueOrDefault(ToInt(x["yazar_id"]), "")).ToList();
                string yazarStr = yazarAdlari.Count > 0 ? string.Join(", ", yazarAdlari) : "-";

                if (!string.IsNullOrEmpty(katFilter) && katAdi != katFilter) continue;
                if (!string.IsNullOrEmpty(subeFilter) && subeAdi != subeFilter) continue;
                if (!string.IsNullOrEmpty(q) &&
                    !kr["kitap_adi"].ToString().ToLowerInvariant().Contains(q) &&
                    !kr["isbn"].ToString().ToLowerInvariant().Contains(q) &&
                    !yazarStr.ToLowerInvariant().Contains(q))
                    continue;

                string puan = puanlar.TryGetValue(kid, out var p) ? $"⭐ {p.Ortalama:F1} ({p.Adet})" : "-";
                dt.Rows.Add(kid, kr["isbn"], kr["kitap_adi"], yazarStr, katAdi, yayAdi, subeAdi, kr["basim_yili"], kr["sayfa_sayisi"], kr["toplam_adet"], kr["mevcut_adet"], puan);
            }

            _dgvKitaplar.DataSource = dt;
            if (IsMember)
            {
                // Okuyucu için sadeleştirilmiş katalog görünümü
                foreach (var col in new[] { "ISBN", "Yayınevi", "Sayfa" })
                    if (_dgvKitaplar.Columns.Contains(col)) _dgvKitaplar.Columns[col].Visible = false;
            }
            RefreshSelectedBookCopies(_seciliKitapId);
            if (IsMember) UpdateMemberBookDetail();
        }

        private void RefreshSelectedBookCopies(int kitapId)
        {
            if (_dgvKopyalar == null) return;
            var dt = new DataTable();
            dt.Columns.Add("Nüsha No", typeof(int));
            dt.Columns.Add("Barkod Numarası", typeof(string));
            dt.Columns.Add("Fiziksel Kondisyon", typeof(string));
            dt.Columns.Add("Mevcut Durumu", typeof(string));
            dt.Columns.Add("Raf Konumu", typeof(string));
            if (!IsMember) dt.Columns.Add("Tahmini Dönüş", typeof(string));

            var aktifOdunc = T("odunc_islemleri").Where(o => ToInt(o["kitap_id"]) == kitapId && o["odunc_durumu"].ToString() != "İade Edildi")
                .ToDictionary(o => ToInt(o["kopya_no"]), o => Tarih(o["son_iade_tarihi"]));

            foreach (DataRow kr in T("kitap_kopyalari").Where(r => ToInt(r["kitap_id"]) == kitapId))
            {
                if (IsMember)
                    dt.Rows.Add(kr["kopya_no"], kr["barkod_no"], kr["kondisyon_durumu"], kr["kopya_durumu"], kr["raf_konumu"]);
                else
                    dt.Rows.Add(kr["kopya_no"], kr["barkod_no"], kr["kondisyon_durumu"], kr["kopya_durumu"], kr["raf_konumu"],
                        aktifOdunc.GetValueOrDefault(ToInt(kr["kopya_no"]), "-"));
            }
            _dgvKopyalar.DataSource = dt;
        }

        private void UpdateMemberBookDetail()
        {
            if (_lblKitapDetay == null) return;
            var kr = T("kitaplar").FirstOrDefault(r => ToInt(r["kitap_id"]) == _seciliKitapId);
            if (kr == null) { _lblKitapDetay.Text = "Listeden bir kitap seçin."; return; }

            int uyeId = U.UyeId.Value;
            int rafta = ToInt(kr["mevcut_adet"]);
            var yazar = string.Join(", ", T("kitap_yazarlari").Where(x => ToInt(x["kitap_id"]) == _seciliKitapId)
                .Select(x => T("yazarlar").FirstOrDefault(y => ToInt(y["yazar_id"]) == ToInt(x["yazar_id"])))
                .Where(y => y != null).Select(y => $"{y["yazar_ad"]} {y["yazar_soyad"]}"));
            var sube = T("kutuphane_subeleri").FirstOrDefault(s => ToInt(s["sube_id"]) == ToInt(kr["sube_id"]))?["sube_adi"];
            var puanlar = _db.GetBookRatings();
            string puan = puanlar.TryGetValue(_seciliKitapId, out var p) ? $"⭐ {p.Ortalama:F1} / 5  ({p.Adet} yorum)" : "Henüz yorum yok";

            var enYakinDonus = T("odunc_islemleri")
                .Where(o => ToInt(o["kitap_id"]) == _seciliKitapId && o["odunc_durumu"].ToString() != "İade Edildi")
                .Select(o => Convert.ToDateTime(o["son_iade_tarihi"])).OrderBy(d => d).FirstOrDefault();
            int bekleyen = T("rezervasyonlar").Count(r => ToInt(r["kitap_id"]) == _seciliKitapId && r["rezervasyon_durumu"].ToString() == "Beklemede");
            bool bendeMi = T("odunc_islemleri").Any(o => ToInt(o["kitap_id"]) == _seciliKitapId && ToInt(o["uye_id"]) == uyeId && o["odunc_durumu"].ToString() != "İade Edildi");
            var benimRez = T("rezervasyonlar").FirstOrDefault(r => ToInt(r["kitap_id"]) == _seciliKitapId && ToInt(r["uye_id"]) == uyeId && r["rezervasyon_durumu"].ToString() == "Beklemede");

            string durum;
            if (bendeMi) durum = "📗 Bu kitap şu an sizde.";
            else if (benimRez != null) durum = $"⏳ Rezervasyon sıranız: {_db.GetReservationQueuePosition(ToInt(benimRez["rezervasyon_id"]))}. sıra";
            else if (rafta > 0) durum = $"✅ Rafta {rafta} nüsha var — kütüphaneye gelerek ödünç alabilirsiniz.";
            else durum = $"⛔ Tüm nüshalar ödünçte. En erken dönüş: {(enYakinDonus == default ? "-" : enYakinDonus.ToString("dd.MM.yyyy"))}" +
                         $"\nSırada bekleyen: {bekleyen} kişi — rezervasyon yapabilirsiniz.";

            _lblKitapDetay.Text =
                $"📖 {kr["kitap_adi"]}\n\n" +
                $"Yazar: {(string.IsNullOrEmpty(yazar) ? "-" : yazar)}\n" +
                $"ISBN: {kr["isbn"]}\n" +
                $"Basım: {kr["basim_yili"]} · {kr["sayfa_sayisi"]} sayfa · {kr["dil"]}\n" +
                $"Şube: {sube}\n" +
                $"Puan: {puan}\n\n" +
                durum;
        }

        private DataTable BuildCleanLoanTable(string search, string statusFilter)
        {
            var dt = new DataTable();
            dt.Columns.Add("İşlem No", typeof(int));
            dt.Columns.Add("Üye Adı Soyadı", typeof(string));
            dt.Columns.Add("Kitap Adı", typeof(string));
            dt.Columns.Add("Nüsha No", typeof(int));
            dt.Columns.Add("Veren Görevli", typeof(string));
            dt.Columns.Add("Veriliş Tarihi", typeof(string));
            dt.Columns.Add("Son İade Tarihi", typeof(string));
            dt.Columns.Add("İade Tarihi", typeof(string));
            dt.Columns.Add("Uzatma", typeof(int));
            dt.Columns.Add("Durum", typeof(string));

            var kulMap = KullaniciAdMap();
            var uyeMap = T("uyeler").ToDictionary(r => ToInt(r["uye_id"]), r => $"{kulMap.GetValueOrDefault(ToInt(r["kullanici_id"]), "")} ({r["uyelik_no"]})");
            var kitMap = KitapAdMap();
            var perMap = T("personeller").ToDictionary(r => ToInt(r["personel_id"]), r => kulMap.GetValueOrDefault(ToInt(r["kullanici_id"]), ""));

            string q = (search ?? "").Trim().ToLowerInvariant();
            foreach (DataRow or in T("odunc_islemleri").OrderByDescending(r => ToInt(r["odunc_id"])))
            {
                string durum = or["odunc_durumu"].ToString();
                if (!string.IsNullOrEmpty(statusFilter) && statusFilter != "Tümü" && durum != statusFilter) continue;

                string uyeStr = uyeMap.GetValueOrDefault(ToInt(or["uye_id"]), "");
                string kitStr = kitMap.GetValueOrDefault(ToInt(or["kitap_id"]), "");
                string perStr = perMap.GetValueOrDefault(ToInt(or["teslim_eden_personel_id"]), "");
                if (!string.IsNullOrEmpty(q) && !uyeStr.ToLowerInvariant().Contains(q) && !kitStr.ToLowerInvariant().Contains(q)) continue;

                dt.Rows.Add(or["odunc_id"], uyeStr, kitStr, or["kopya_no"], perStr,
                    Tarih(or["odunc_tarihi"]), Tarih(or["son_iade_tarihi"]),
                    or["gercek_iade_tarihi"] == DBNull.Value ? "İade edilmedi" : Tarih(or["gercek_iade_tarihi"]),
                    ToInt(or["uzatma_sayisi"]), durum);
            }
            return dt;
        }

        private void RefreshLoansTab()
        {
            if (_dgvOdunc == null) return;
            _dgvOdunc.DataSource = BuildCleanLoanTable(_txtOduncAra?.Text ?? "", _cmbOduncDurumFiltre?.SelectedItem?.ToString() ?? "Tümü");
            _dgvCezalar.DataSource = BuildFineTable(null);
        }

        private DataTable BuildFineTable(int? sadeceUyeId)
        {
            var dtCeza = new DataTable();
            dtCeza.Columns.Add("Ceza No", typeof(int));
            dtCeza.Columns.Add("Ödünç No", typeof(int));
            if (sadeceUyeId == null) dtCeza.Columns.Add("Üye Adı Soyadı", typeof(string));
            dtCeza.Columns.Add("Kitap Adı", typeof(string));
            dtCeza.Columns.Add("Gecikme (Gün)", typeof(int));
            dtCeza.Columns.Add("Toplam Tutar", typeof(string));
            dtCeza.Columns.Add("Ödeme Durumu", typeof(string));
            dtCeza.Columns.Add("Ödeme Tarihi", typeof(string));
            if (sadeceUyeId == null) dtCeza.Columns.Add("Tahsil Eden", typeof(string));

            var kulMap = KullaniciAdMap();
            var uyeMap = UyeAdMap();
            var kitMap = KitapAdMap();
            var oduncKitap = T("odunc_islemleri").ToDictionary(o => ToInt(o["odunc_id"]), o => ToInt(o["kitap_id"]));
            var perMap = T("personeller").ToDictionary(r => ToInt(r["personel_id"]), r => kulMap.GetValueOrDefault(ToInt(r["kullanici_id"]), ""));

            foreach (DataRow cr in T("cezalar").OrderBy(r => Convert.ToBoolean(r["odeme_durumu"])).ThenByDescending(r => ToInt(r["ceza_id"])))
            {
                if (sadeceUyeId != null && ToInt(cr["uye_id"]) != sadeceUyeId) continue;
                bool odendi = Convert.ToBoolean(cr["odeme_durumu"]);
                string kitap = kitMap.GetValueOrDefault(oduncKitap.GetValueOrDefault(ToInt(cr["odunc_id"])), "");
                var row = new List<object> { cr["ceza_id"], cr["odunc_id"] };
                if (sadeceUyeId == null) row.Add(uyeMap.GetValueOrDefault(ToInt(cr["uye_id"]), ""));
                row.Add(kitap);
                row.Add(cr["gecikme_gun_sayisi"]);
                row.Add($"{Convert.ToDecimal(cr["toplam_ceza_tutari"]):N2} TL");
                row.Add(odendi ? "Ödendi" : "Ödenmedi");
                row.Add(Tarih(cr["odeme_tarihi"], "dd.MM.yyyy HH:mm"));
                if (sadeceUyeId == null) row.Add(cr["tahsil_eden_personel_id"] == DBNull.Value ? "-" : perMap.GetValueOrDefault(ToInt(cr["tahsil_eden_personel_id"]), "-"));
                dtCeza.Rows.Add(row.ToArray());
            }
            return dtCeza;
        }

        private void RefreshMembersTab()
        {
            if (_dgvUyeler == null) return;
            string q = (_txtUyeAra?.Text ?? "").Trim().ToLowerInvariant();
            var dt = new DataTable();
            dt.Columns.Add("No", typeof(int));
            dt.Columns.Add("Üyelik No", typeof(string));
            dt.Columns.Add("Ad Soyad", typeof(string));
            dt.Columns.Add("Kullanıcı Adı", typeof(string));
            dt.Columns.Add("TC Kimlik No", typeof(string));
            dt.Columns.Add("Telefon", typeof(string));
            dt.Columns.Add("E-Posta", typeof(string));
            dt.Columns.Add("Üyelik Türü", typeof(string));
            dt.Columns.Add("Ödünçteki", typeof(string));
            dt.Columns.Add("Ceza Borcu", typeof(string));
            dt.Columns.Add("Hesap", typeof(string));

            var kulMap = T("kullanicilar").ToDictionary(r => ToInt(r["kullanici_id"]), r => r);
            foreach (DataRow ur in T("uyeler"))
            {
                if (!kulMap.TryGetValue(ToInt(ur["kullanici_id"]), out DataRow kr)) continue;
                string adSoyad = $"{kr["ad"]} {kr["soyad"]}";
                string tc = kr["tc_kimlik_no"].ToString();
                string uNo = ur["uyelik_no"].ToString();
                if (!string.IsNullOrEmpty(q) && !adSoyad.ToLowerInvariant().Contains(q) && !tc.Contains(q) &&
                    !uNo.ToLowerInvariant().Contains(q) && !kr["kullanici_adi"].ToString().ToLowerInvariant().Contains(q))
                    continue;

                bool aktif = kr["aktif_mi"] == DBNull.Value || Convert.ToBoolean(kr["aktif_mi"]);
                var kural = _db.GetUyelikKurali(ur["uyelik_tipi"].ToString());
                dt.Rows.Add(ur["uye_id"], uNo, adSoyad, kr["kullanici_adi"], tc, kr["telefon"], kr["eposta"], ur["uyelik_tipi"],
                    $"{ToInt(ur["aktif_odunc_sayisi"])} / {kural.MaxOdunc}", $"{Convert.ToDecimal(ur["toplam_ceza_borcu"]):N2} TL",
                    aktif ? "Aktif" : "Pasif");
            }
            _dgvUyeler.DataSource = dt;
            _dgvRezervasyonlar.DataSource = BuildReservationTable(null);
        }

        private DataTable BuildReservationTable(int? sadeceUyeId)
        {
            var dtRez = new DataTable();
            dtRez.Columns.Add("Talep No", typeof(int));
            if (sadeceUyeId == null) dtRez.Columns.Add("Üye Adı Soyadı", typeof(string));
            dtRez.Columns.Add("Kitap Adı", typeof(string));
            dtRez.Columns.Add("Talep Tarihi", typeof(string));
            dtRez.Columns.Add("Geçerlilik", typeof(string));
            dtRez.Columns.Add("Sıra", typeof(string));
            dtRez.Columns.Add("Durum", typeof(string));

            var uyeAdMap = UyeAdMap();
            var kitMap = KitapAdMap();
            foreach (DataRow rr in T("rezervasyonlar").OrderBy(r => r["rezervasyon_durumu"].ToString() == "Beklemede" ? 0 : 1).ThenByDescending(r => ToInt(r["rezervasyon_id"])))
            {
                if (sadeceUyeId != null && ToInt(rr["uye_id"]) != sadeceUyeId) continue;
                int rezId = ToInt(rr["rezervasyon_id"]);
                int sira = _db.GetReservationQueuePosition(rezId);
                var row = new List<object> { rezId };
                if (sadeceUyeId == null) row.Add(uyeAdMap.GetValueOrDefault(ToInt(rr["uye_id"]), ""));
                row.Add(kitMap.GetValueOrDefault(ToInt(rr["kitap_id"]), ""));
                row.Add(Tarih(rr["talep_tarihi"], "dd.MM.yyyy HH:mm"));
                row.Add(Tarih(rr["gecerlilik_bitis_tarihi"]));
                row.Add(sira > 0 ? $"{sira}. sıra" : "-");
                row.Add(rr["rezervasyon_durumu"].ToString());
                dtRez.Rows.Add(row.ToArray());
            }
            return dtRez;
        }

        private void RefreshStaffTab()
        {
            var dt = BuildStaffTable();
            if (_dgvPersoneller == null) return;
            _dgvPersoneller.DataSource = dt;

            var dtKat = new DataTable();
            dtKat.Columns.Add("No", typeof(int));
            dtKat.Columns.Add("Kategori Adı", typeof(string));
            dtKat.Columns.Add("Raf Kodu", typeof(string));
            dtKat.Columns.Add("Açıklama", typeof(string));
            foreach (DataRow kr in T("kategoriler"))
                dtKat.Rows.Add(kr["kategori_id"], kr["kategori_adi"], kr["raf_kodu"], kr["aciklama"]);
            _dgvKategoriler.DataSource = dtKat;

            var dtYaz = new DataTable();
            dtYaz.Columns.Add("No", typeof(int));
            dtYaz.Columns.Add("Yazar Adı Soyadı", typeof(string));
            dtYaz.Columns.Add("Ülke", typeof(string));
            dtYaz.Columns.Add("Doğum Yılı", typeof(string));
            foreach (DataRow yr in T("yazarlar"))
                dtYaz.Rows.Add(yr["yazar_id"], $"{yr["yazar_ad"]} {yr["yazar_soyad"]}", yr["ulke"], yr["dogum_yili"] == DBNull.Value ? "-" : yr["dogum_yili"].ToString());
            _dgvYazarlar.DataSource = dtYaz;
        }

        private DataTable BuildStaffTable()
        {
            var dt = new DataTable();
            dt.Columns.Add("No", typeof(int));
            dt.Columns.Add("Sicil No", typeof(string));
            dt.Columns.Add("Ad Soyad", typeof(string));
            dt.Columns.Add("Görev Unvanı", typeof(string));
            dt.Columns.Add("Görev Şubesi", typeof(string));
            dt.Columns.Add("Birim Yöneticisi", typeof(string));
            dt.Columns.Add("Maaş (TL)", typeof(string));
            dt.Columns.Add("İşe Giriş", typeof(string));
            dt.Columns.Add("Hizmet Yılı", typeof(string));
            dt.Columns.Add("Hesap", typeof(string));

            var kulRows = T("kullanicilar").ToDictionary(r => ToInt(r["kullanici_id"]), r => r);
            var subeMap = T("kutuphane_subeleri").ToDictionary(r => ToInt(r["sube_id"]), r => r["sube_adi"].ToString());
            var perAdMap = T("personeller").ToDictionary(r => ToInt(r["personel_id"]),
                r => kulRows.TryGetValue(ToInt(r["kullanici_id"]), out var k) ? $"{k["ad"]} {k["soyad"]}" : "");

            foreach (DataRow pr in T("personeller"))
            {
                kulRows.TryGetValue(ToInt(pr["kullanici_id"]), out var kr);
                string yonStr = pr["yonetici_id"] == DBNull.Value ? "— (En üst yönetici)" : perAdMap.GetValueOrDefault(ToInt(pr["yonetici_id"]), "-");
                DateTime giris = Convert.ToDateTime(pr["ise_giris_tarihi"]);
                int kidem = Math.Max(0, (int)((DateTime.Today - giris).TotalDays / 365.25));
                bool aktif = kr == null || kr["aktif_mi"] == DBNull.Value || Convert.ToBoolean(kr["aktif_mi"]);
                dt.Rows.Add(pr["personel_id"], pr["sicil_no"], perAdMap.GetValueOrDefault(ToInt(pr["personel_id"]), ""),
                    pr["unvan"], subeMap.GetValueOrDefault(ToInt(pr["sube_id"]), ""), yonStr,
                    $"{Convert.ToDecimal(pr["maas"]):N2} TL", giris.ToString("dd.MM.yyyy"), $"{kidem} Yıl", aktif ? "Aktif" : "Pasif");
            }
            return dt;
        }

        private DataTable BuildCleanAuditTable(int maxRows = 50)
        {
            var dt = new DataTable();
            dt.Columns.Add("Kayıt No", typeof(int));
            dt.Columns.Add("Kullanıcı", typeof(string));
            dt.Columns.Add("İşlem Türü", typeof(string));
            dt.Columns.Add("İlgili Bölüm", typeof(string));
            dt.Columns.Add("Açıklama", typeof(string));
            dt.Columns.Add("Tarih ve Saat", typeof(string));

            var kulMap = T("kullanicilar").ToDictionary(r => ToInt(r["kullanici_id"]), r => r["kullanici_adi"].ToString());
            foreach (DataRow lr in T("sistem_loglari").OrderByDescending(r => ToInt(r["log_id"])).Take(maxRows))
            {
                string kul = lr["kullanici_id"] == DBNull.Value ? "sistem" : kulMap.GetValueOrDefault(ToInt(lr["kullanici_id"]), "-");
                dt.Rows.Add(lr["log_id"], kul, lr["islem_tipi"], lr["ilgili_tablo"], lr["aciklama"], Tarih(lr["islem_zamani"], "dd.MM.yyyy HH:mm"));
            }
            return dt;
        }

        private void RefreshAuditHistory()
        {
            if (_dgvIslemGecmisi == null) return;
            _dgvIslemGecmisi.DataSource = BuildCleanAuditTable(100);
        }

        private void ShowReport(int repNo)
        {
            if (_dgvRaporSonuc == null) return;
            var dt = new DataTable();
            if (repNo == 1)
            {
                _lblAktifRaporBaslik.Text = "📊  Rapor 1: Geciken Ödünçler ve Ödenmemiş Cezalar";
                dt.Columns.Add("İşlem No", typeof(int));
                dt.Columns.Add("Üye", typeof(string));
                dt.Columns.Add("Telefon", typeof(string));
                dt.Columns.Add("Kitap", typeof(string));
                dt.Columns.Add("Son İade Tarihi", typeof(string));
                dt.Columns.Add("Gecikme (Gün)", typeof(int));
                dt.Columns.Add("Tahmini / Kesin Ceza", typeof(string));
                dt.Columns.Add("Durum", typeof(string));

                var kulRows = T("kullanicilar").ToDictionary(r => ToInt(r["kullanici_id"]), r => r);
                var uyeKul = T("uyeler").ToDictionary(r => ToInt(r["uye_id"]), r => ToInt(r["kullanici_id"]));
                var kitMap = KitapAdMap();
                var cezaMap = T("cezalar").GroupBy(c => ToInt(c["odunc_id"])).ToDictionary(g => g.Key, g => g.First());

                foreach (DataRow o in T("odunc_islemleri").OrderBy(r => Convert.ToDateTime(r["son_iade_tarihi"])))
                {
                    int oid = ToInt(o["odunc_id"]);
                    bool iade = o["odunc_durumu"].ToString() == "İade Edildi";
                    DateTime son = Convert.ToDateTime(o["son_iade_tarihi"]);
                    cezaMap.TryGetValue(oid, out var ceza);
                    bool cezaOdenmedi = ceza != null && !Convert.ToBoolean(ceza["odeme_durumu"]);
                    bool geciken = !iade && son < DateTime.Today;
                    if (!geciken && !cezaOdenmedi) continue;

                    kulRows.TryGetValue(uyeKul.GetValueOrDefault(ToInt(o["uye_id"])), out var kr);
                    int gun = geciken ? (DateTime.Today - son).Days : ToInt(ceza?["gecikme_gun_sayisi"]);
                    decimal tutar = ceza != null ? Convert.ToDecimal(ceza["toplam_ceza_tutari"]) : gun * PgDatabaseService.GunlukCezaTutari;
                    dt.Rows.Add(oid, kr != null ? $"{kr["ad"]} {kr["soyad"]}" : "", kr?["telefon"]?.ToString() ?? "",
                        kitMap.GetValueOrDefault(ToInt(o["kitap_id"]), ""), son.ToString("dd.MM.yyyy"), gun,
                        $"{tutar:N2} TL" + (ceza == null ? " (tahmini)" : ""),
                        geciken ? "İade edilmedi — gecikmiş" : "İade edildi — ceza ödenmedi");
                }
            }
            else if (repNo == 2)
            {
                _lblAktifRaporBaslik.Text = "📊  Rapor 2: Kitap ve Yazar Eşleşme Listesi";
                dt.Columns.Add("Kitap No", typeof(int));
                dt.Columns.Add("ISBN", typeof(string));
                dt.Columns.Add("Kitap Adı", typeof(string));
                dt.Columns.Add("Yazar Adı Soyadı", typeof(string));
                dt.Columns.Add("Ülke", typeof(string));
                dt.Columns.Add("Katkı Rolü", typeof(string));

                var kitMap = T("kitaplar").ToDictionary(r => ToInt(r["kitap_id"]), r => r);
                var yazMap = T("yazarlar").ToDictionary(r => ToInt(r["yazar_id"]), r => r);
                foreach (DataRow ky in T("kitap_yazarlari"))
                {
                    if (!kitMap.TryGetValue(ToInt(ky["kitap_id"]), out var kr) || !yazMap.TryGetValue(ToInt(ky["yazar_id"]), out var yr)) continue;
                    dt.Rows.Add(kr["kitap_id"], kr["isbn"], kr["kitap_adi"], $"{yr["yazar_ad"]} {yr["yazar_soyad"]}", yr["ulke"], ky["katki_rolu"]);
                }
            }
            else if (repNo == 3)
            {
                _lblAktifRaporBaslik.Text = "📊  Rapor 3: Şube Bazlı Kitap, Nüsha ve Personel Özeti";
                dt.Columns.Add("Şube No", typeof(int));
                dt.Columns.Add("Şube Adı", typeof(string));
                dt.Columns.Add("Şehir / İlçe", typeof(string));
                dt.Columns.Add("Farklı Kitap Sayısı", typeof(int));
                dt.Columns.Add("Toplam Nüsha", typeof(int));
                dt.Columns.Add("Raftaki Nüsha", typeof(int));
                dt.Columns.Add("Personel Sayısı", typeof(int));
                foreach (DataRow sr in T("kutuphane_subeleri"))
                {
                    int sid = ToInt(sr["sube_id"]);
                    var subeKitaplari = T("kitaplar").Where(r => ToInt(r["sube_id"]) == sid).ToList();
                    dt.Rows.Add(sid, sr["sube_adi"], $"{sr["sehir"]} / {sr["ilce"]}", subeKitaplari.Count, sr["toplam_kitap_sayisi"],
                        subeKitaplari.Sum(r => ToInt(r["mevcut_adet"])), T("personeller").Count(r => ToInt(r["sube_id"]) == sid));
                }
            }
            else if (repNo == 4)
            {
                if (!IsAdmin) return; // maaş bilgisi içerir
                _lblAktifRaporBaslik.Text = "📊  Rapor 4: Kütüphane Personelleri ve Yönetici Listesi";
                dt = BuildStaffTable();
            }
            else if (repNo == 5)
            {
                _lblAktifRaporBaslik.Text = "📊  Rapor 5: Üst ve Alt Kitap Kategorileri Listesi";
                dt.Columns.Add("Kategori No", typeof(int));
                dt.Columns.Add("Üst Kategori", typeof(string));
                dt.Columns.Add("Kategori Adı", typeof(string));
                dt.Columns.Add("Raf Kodu", typeof(string));
                dt.Columns.Add("Açıklama", typeof(string));
                var katMap = T("kategoriler").ToDictionary(r => ToInt(r["kategori_id"]), r => r["kategori_adi"].ToString());
                foreach (DataRow kr in T("kategoriler"))
                {
                    string ust = kr["ust_kategori_id"] == DBNull.Value ? "Ana Kategori" : katMap.GetValueOrDefault(ToInt(kr["ust_kategori_id"]), "-");
                    dt.Rows.Add(kr["kategori_id"], ust, kr["kategori_adi"], kr["raf_kodu"], kr["aciklama"]);
                }
            }
            else if (repNo == 6)
            {
                _lblAktifRaporBaslik.Text = "📊  Rapor 6: En Çok Ödünç Alınan ve En Beğenilen Kitaplar";
                dt.Columns.Add("Sıra", typeof(int));
                dt.Columns.Add("Kitap Adı", typeof(string));
                dt.Columns.Add("Toplam Ödünç", typeof(int));
                dt.Columns.Add("Şu An Ödünçte", typeof(int));
                dt.Columns.Add("Bekleyen Rezervasyon", typeof(int));
                dt.Columns.Add("Ortalama Puan", typeof(string));
                dt.Columns.Add("Yorum Sayısı", typeof(int));
                var puanlar = _db.GetBookRatings();
                var liste = T("kitaplar").Select(k =>
                {
                    int kid = ToInt(k["kitap_id"]);
                    return new
                    {
                        Ad = k["kitap_adi"].ToString(),
                        Odunc = T("odunc_islemleri").Count(o => ToInt(o["kitap_id"]) == kid),
                        Aktif = T("odunc_islemleri").Count(o => ToInt(o["kitap_id"]) == kid && o["odunc_durumu"].ToString() != "İade Edildi"),
                        Rez = T("rezervasyonlar").Count(r => ToInt(r["kitap_id"]) == kid && r["rezervasyon_durumu"].ToString() == "Beklemede"),
                        Puan = puanlar.TryGetValue(kid, out var p) ? p : (0.0, 0)
                    };
                }).OrderByDescending(x => x.Odunc).ThenByDescending(x => x.Puan.Item1).ToList();
                int sira = 1;
                foreach (var x in liste)
                    dt.Rows.Add(sira++, x.Ad, x.Odunc, x.Aktif, x.Rez, x.Puan.Item2 > 0 ? $"⭐ {x.Puan.Item1:F1}" : "-", x.Puan.Item2);
            }
            _dgvRaporSonuc.DataSource = dt;
        }

        private void CmbTabloSecici_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!IsAdmin) return;
            string[] map =
            {
                "kitaplar", "kitap_kopyalari", "kitap_yazarlari", "yazarlar", "yayinevleri",
                "kategoriler", "odunc_islemleri", "cezalar", "rezervasyonlar",
                "uyeler", "personeller", "kutuphane_subeleri", "kullanicilar", "roller", "sistem_loglari", "kitap_yorumlari",
                "yorum_oylari", "uyelik_tipleri", "yorum_engelleri"
            };
            int idx = _cmbTabloSecici.SelectedIndex;
            if (idx < 0 || idx >= map.Length) return;
            var tablo = _db.GetTableForDisplay(map[idx]);
            _lblAktifRaporBaslik.Text = $"📊  Ham Tablo Görünümü: {map[idx]} ({tablo.Rows.Count} kayıt)";
            _dgvRaporSonuc.DataSource = tablo;
        }

        // ---------------------------- Üye sayfaları yenileme ----------------------------
        private void RefreshMemberDashboard()
        {
            if (_kpiMyLoans == null) return;
            int uyeId = U.UyeId.Value;
            var ur = T("uyeler").FirstOrDefault(r => ToInt(r["uye_id"]) == uyeId);
            if (ur == null) return;
            var kural = _db.GetUyelikKuraliByUye(uyeId);
            var aktif = T("odunc_islemleri").Where(o => ToInt(o["uye_id"]) == uyeId && o["odunc_durumu"].ToString() != "İade Edildi")
                .OrderBy(o => Convert.ToDateTime(o["son_iade_tarihi"])).ToList();

            _kpiMyLoans.Text = $"{aktif.Count} / {kural.MaxOdunc} Kitap";
            if (aktif.Count == 0) _kpiMyDue.Text = "Ödünç yok";
            else
            {
                DateTime d = Convert.ToDateTime(aktif[0]["son_iade_tarihi"]);
                int kalan = (d.Date - DateTime.Today).Days;
                _kpiMyDue.Text = kalan < 0 ? $"{d:dd.MM.yyyy} ({-kalan} gün gecikti!)" : $"{d:dd.MM.yyyy} ({kalan} gün)";
            }
            _kpiMyDebt.Text = $"{Convert.ToDecimal(ur["toplam_ceza_borcu"]):N2} TL";
            _kpiMyRez.Text = $"{T("rezervasyonlar").Count(r => ToInt(r["uye_id"]) == uyeId && r["rezervasyon_durumu"].ToString() == "Beklemede")} Bekleyen";
            _kpiMyReviews.Text = $"{T("kitap_yorumlari").Count(r => ToInt(r["uye_id"]) == uyeId)} Yorum";
            _kpiMyType.Text = $"{kural.Tip} ({kural.SureGun} gün)";

            var kitMap = KitapAdMap();
            var dt = new DataTable();
            dt.Columns.Add("Kitap", typeof(string));
            dt.Columns.Add("Alış Tarihi", typeof(string));
            dt.Columns.Add("Son İade Tarihi", typeof(string));
            dt.Columns.Add("Kalan Gün", typeof(string));
            dt.Columns.Add("Durum", typeof(string));
            foreach (var o in aktif)
            {
                int kalan = (Convert.ToDateTime(o["son_iade_tarihi"]).Date - DateTime.Today).Days;
                dt.Rows.Add(kitMap.GetValueOrDefault(ToInt(o["kitap_id"]), ""), Tarih(o["odunc_tarihi"]), Tarih(o["son_iade_tarihi"]),
                    kalan < 0 ? $"{-kalan} gün gecikme (~{-kalan * PgDatabaseService.GunlukCezaTutari:N2} TL)" : $"{kalan} gün",
                    o["odunc_durumu"].ToString());
            }
            _dgvMyActiveLoans.DataSource = dt;

            var puanlar = _db.GetBookRatings();
            var dtTop = new DataTable();
            dtTop.Columns.Add("Kitap", typeof(string));
            dtTop.Columns.Add("Puan", typeof(string));
            dtTop.Columns.Add("Yorum", typeof(int));
            dtTop.Columns.Add("Rafta", typeof(string));
            foreach (var kv in puanlar.OrderByDescending(k => k.Value.Ortalama).ThenByDescending(k => k.Value.Adet).Take(10))
            {
                var kr = T("kitaplar").FirstOrDefault(r => ToInt(r["kitap_id"]) == kv.Key);
                if (kr == null) continue;
                dtTop.Rows.Add(kr["kitap_adi"], $"⭐ {kv.Value.Ortalama:F1}", kv.Value.Adet, ToInt(kr["mevcut_adet"]) > 0 ? $"Var ({kr["mevcut_adet"]})" : "Yok");
            }
            _dgvTopBooks.DataSource = dtTop;
        }

        private void RefreshMemberLoans()
        {
            if (_dgvMyLoans == null) return;
            int uyeId = U.UyeId.Value;
            var kitMap = KitapAdMap();
            var dt = new DataTable();
            dt.Columns.Add("İşlem No", typeof(int));
            dt.Columns.Add("Kitap", typeof(string));
            dt.Columns.Add("Nüsha", typeof(int));
            dt.Columns.Add("Alış Tarihi", typeof(string));
            dt.Columns.Add("Son İade Tarihi", typeof(string));
            dt.Columns.Add("İade Tarihi", typeof(string));
            dt.Columns.Add("Kalan / Gecikme", typeof(string));
            dt.Columns.Add("Uzatma", typeof(string));
            dt.Columns.Add("Durum", typeof(string));
            foreach (DataRow o in T("odunc_islemleri").Where(o => ToInt(o["uye_id"]) == uyeId)
                .OrderBy(o => o["odunc_durumu"].ToString() == "İade Edildi" ? 1 : 0).ThenByDescending(o => ToInt(o["odunc_id"])))
            {
                bool iade = o["odunc_durumu"].ToString() == "İade Edildi";
                int kalan = (Convert.ToDateTime(o["son_iade_tarihi"]).Date - DateTime.Today).Days;
                string kalanStr = iade ? "-" : kalan < 0 ? $"{-kalan} gün gecikme (~{-kalan * PgDatabaseService.GunlukCezaTutari:N2} TL)" : $"{kalan} gün kaldı";
                dt.Rows.Add(o["odunc_id"], kitMap.GetValueOrDefault(ToInt(o["kitap_id"]), ""), o["kopya_no"], Tarih(o["odunc_tarihi"]),
                    Tarih(o["son_iade_tarihi"]), iade ? Tarih(o["gercek_iade_tarihi"]) : "Sizde", kalanStr,
                    ToInt(o["uzatma_sayisi"]) > 0 ? "Uzatıldı" : (iade ? "-" : "Uzatılabilir"), o["odunc_durumu"].ToString());
            }
            _dgvMyLoans.DataSource = dt;
            _dgvMyFines.DataSource = BuildFineTable(uyeId);
            _dgvMyRez.DataSource = BuildReservationTable(uyeId);
        }

        private void RefreshMemberProfile()
        {
            if (_lblProfOzet == null) return;
            var k = T("kullanicilar").FirstOrDefault(r => ToInt(r["kullanici_id"]) == U.KullaniciId);
            var u = T("uyeler").FirstOrDefault(r => ToInt(r["uye_id"]) == U.UyeId.Value);
            if (k == null || u == null) return;
            var kural = _db.GetUyelikKuraliByUye(U.UyeId.Value);
            string tc = k["tc_kimlik_no"].ToString();
            string maskeliTc = tc.Length == 11 ? tc.Substring(0, 3) + "******" + tc.Substring(9) : tc;
            _lblProfOzet.Text =
                $"👤 {k["ad"]} {k["soyad"]}\n\n" +
                $"Kullanıcı Adı:   {k["kullanici_adi"]}\n" +
                $"Üyelik No:   {u["uyelik_no"]}\n" +
                $"TC Kimlik No:   {maskeliTc}\n" +
                $"Doğum Tarihi:   {Tarih(u["dogum_tarihi"])}\n" +
                $"Kayıt Tarihi:   {Tarih(k["kayit_tarihi"])}\n" +
                $"Son Giriş:   {Tarih(k["son_giris_tarihi"], "dd.MM.yyyy HH:mm")}\n\n" +
                $"Üyelik Türü:   {kural.Tip}\n" +
                $"Ödünç Hakkı:   aynı anda en fazla {kural.MaxOdunc} kitap, {kural.SureGun} gün süreyle\n" +
                $"Elinizdeki Kitap:   {ToInt(u["aktif_odunc_sayisi"])}\n" +
                $"Ceza Borcu:   {Convert.ToDecimal(u["toplam_ceza_borcu"]):N2} TL";

            if (!_txtProfEposta.Focused) _txtProfEposta.Text = k["eposta"].ToString();
            if (!_txtProfTel.Focused) _txtProfTel.Text = k["telefon"].ToString();
            if (!_txtProfIl.Focused) _txtProfIl.Text = u["adres_il"].ToString();
            if (!_txtProfIlce.Focused) _txtProfIlce.Text = u["adres_ilce"].ToString();
            if (!_txtProfAdres.Focused) _txtProfAdres.Text = u["adres_detay"].ToString();
        }

        // ---------------------------- Yorumlar ----------------------------
        private void RefreshReviewsTab()
        {
            if (_dgvYorumlar == null) return;

            string kitapFilter = _cmbYorumFiltreKitap?.SelectedIndex > 0 ? _cmbYorumFiltreKitap.SelectedItem.ToString() : "";
            string q = (_txtYorumAra?.Text ?? "").Trim().ToLowerInvariant();
            int? benimUyeId = IsMember ? U.UyeId : null;

            var dt = new DataTable();
            dt.Columns.Add("Yorum No", typeof(int));
            dt.Columns.Add("Kitap Adı", typeof(string));
            dt.Columns.Add("Okuyucu Üye", typeof(string));
            dt.Columns.Add("Puan", typeof(string));
            dt.Columns.Add("Okuyucu Yorumu", typeof(string));
            dt.Columns.Add("👍", typeof(int));
            dt.Columns.Add("👎", typeof(int));
            if (benimUyeId != null) dt.Columns.Add("Oyum", typeof(string));
            else dt.Columns.Add("Yazar Durumu", typeof(string));
            dt.Columns.Add("Tarih", typeof(string));

            var uyeMap = UyeAdMap();
            var kitMap = KitapAdMap();
            int toplamPuan = 0, sayac = 0;

            foreach (DataRow yr in T("kitap_yorumlari").OrderByDescending(r => ToInt(r["yorum_id"])))
            {
                string kitapAdi = kitMap.GetValueOrDefault(ToInt(yr["kitap_id"]), "");
                int sahip = ToInt(yr["uye_id"]);
                string uyeAdi = uyeMap.GetValueOrDefault(sahip, "");
                if (benimUyeId == sahip) uyeAdi += " (Siz)";
                string metin = yr["yorum_metni"].ToString();
                int puan = ToInt(yr["puan"]);

                if (!string.IsNullOrEmpty(kitapFilter) && kitapAdi != kitapFilter) continue;
                if (!string.IsNullOrEmpty(q) && !kitapAdi.ToLowerInvariant().Contains(q) && !uyeAdi.ToLowerInvariant().Contains(q) && !metin.ToLowerInvariant().Contains(q))
                    continue;

                toplamPuan += puan;
                sayac++;
                var row = new List<object>
                {
                    yr["yorum_id"], kitapAdi, uyeAdi, new string('⭐', Math.Clamp(puan, 1, 5)) + $" ({puan}/5)", metin,
                    ToInt(yr["begeni_sayisi"]), ToInt(yr["begenmeme_sayisi"])
                };
                if (benimUyeId != null)
                {
                    var oy = sahip == benimUyeId ? null : _db.GetVote(ToInt(yr["yorum_id"]), benimUyeId.Value);
                    row.Add(sahip == benimUyeId ? "Sizin yorumunuz" : oy == true ? "👍 Beğendim" : oy == false ? "👎 Beğenmedim" : "-");
                }
                else
                {
                    string durum = _db.GetReviewBanShortText(sahip);
                    row.Add(string.IsNullOrEmpty(durum) ? "Aktif" : durum);
                }
                string tarih = Tarih(yr["yorum_tarihi"], "dd.MM.yyyy HH:mm");
                if (yr["guncelleme_tarihi"] != DBNull.Value) tarih += " (düzenlendi)";
                row.Add(tarih);
                dt.Rows.Add(row.ToArray());
            }

            int seciliOnce = _seciliYorumId;
            _dgvYorumlar.DataSource = dt;
            // Önceki seçimi koru (oy verdikten sonra seçili yorum kaybolmasın)
            foreach (DataGridViewRow r in _dgvYorumlar.Rows)
            {
                if (ToInt(r.Cells["Yorum No"].Value) == seciliOnce)
                {
                    _dgvYorumlar.CurrentCell = r.Cells[1];
                    break;
                }
            }
            UpdateReviewDetail();

            RefreshBannedMembersList();

            double ort = sayac > 0 ? (double)toplamPuan / sayac : 0.0;
            if (_lblYorumIstatistik != null)
                _lblYorumIstatistik.Text = sayac > 0 ? $"⭐ Ortalama Puan: {ort:F1} / 5.0  ({sayac} Yorum)" : "Henüz yorum yok";
        }

        private void DgvYorumlar_SelectionChanged(object sender, EventArgs e) => UpdateReviewDetail();

        private void UpdateReviewDetail()
        {
            if (_dgvYorumlar?.CurrentRow == null || !int.TryParse(_dgvYorumlar.CurrentRow.Cells["Yorum No"].Value?.ToString(), out int yid))
            {
                _seciliYorumId = 0;
                if (_btnDeleteReview != null) { _btnDeleteReview.Enabled = false; if (IsMember) _btnDeleteReview.Visible = false; }
                if (_btnLike != null) { _btnLike.Enabled = false; _btnDislike.Enabled = false; _btnLike.Visible = true; _btnDislike.Visible = true; }
                if (_btnBanMember != null) { _btnBanMember.Enabled = false; _btnLiftBan.Visible = false; }
                return;
            }
            _seciliYorumId = yid;
            var c = _dgvYorumlar.CurrentRow.Cells;
            _lblSeciliYorumBaslik.Text = $"📖 {c["Kitap Adı"].Value}  —  👤 {c["Okuyucu Üye"].Value}  |  {c["Puan"].Value}   (👍 {c["👍"].Value}  •  👎 {c["👎"].Value})";
            _lblSeciliYorumDetay.Text = $"\"{c["Okuyucu Yorumu"].Value}\"";

            if (IsMember)
            {
                bool benim = _db.GetReviewOwner(yid) == U.UyeId;
                bool engelli = _db.GetActiveReviewBan(U.UyeId.Value) != null;
                // Kendi yorumu: yalnızca "Yorumumu Sil" görünür (kendine oy verilemez; engelli üye de kendi yorumunu silebilir).
                // Başkasının yorumu: yalnızca Beğen / Beğenme görünür (başkasının yorumu silinemez).
                // Yorum bölümünden engelli üye oy kullanamaz: Beğen / Beğenme gösterilmez.
                _btnDeleteReview.Visible = benim;
                _btnDeleteReview.Enabled = benim;
                _btnDeleteReview.Location = new Point(0, 6);
                _btnLike.Visible = _btnDislike.Visible = !benim && !engelli;
                _btnLike.Enabled = !benim;
                _btnDislike.Enabled = !benim;
                var oy = benim ? null : _db.GetVote(yid, U.UyeId.Value);
                _btnLike.Text = oy == true ? "👍  Beğeniyi Geri Al" : "👍  Beğen";
                _btnDislike.Text = oy == false ? "👎  Oyu Geri Al" : "👎  Beğenme";
            }
            else
            {
                _btnDeleteReview.Enabled = true;
                int sahip = _db.GetReviewOwner(yid);
                bool engelli = _db.GetActiveReviewBan(sahip) != null;
                _btnBanMember.Enabled = sahip > 0;
                _btnBanMember.Text = engelli ? "🚫  Engeli Değiştir" : "🚫  Yorum Yazarını Engelle";
                _btnLiftBan.Visible = engelli;
                if (engelli) _lblSeciliYorumDetay.Text = "⛔ Yorumun yazarı engelli — " + _db.GetReviewBanMessage(sahip).Replace("Yorum bölümünü kullanmanız ", "") + "\n" + _lblSeciliYorumDetay.Text;
            }
        }

        // ---------------------------- Yorum engelleri (görevli / yönetici) ----------------------------
        private void RefreshBannedMembersList()
        {
            if (_dgvEngelliler == null) return;
            var dt = new DataTable();
            dt.Columns.Add("Üye No", typeof(int));
            dt.Columns.Add("Üye", typeof(string));
            dt.Columns.Add("Engel / Bitiş", typeof(string));
            dt.Columns.Add("Sebep", typeof(string));
            var uyeMap = UyeAdMap();
            foreach (var uyeId in uyeMap.Keys.OrderBy(k => k))
            {
                var e = _db.GetActiveReviewBan(uyeId);
                if (e == null) continue;
                dt.Rows.Add(uyeId, uyeMap[uyeId], PgDatabaseService.IsPermanentBan(e) ? "⛔ Kalıcı" : "⏳ " + Tarih(e["bitis_tarihi"], "dd.MM.yyyy"), e["sebep"].ToString());
            }
            _dgvEngelliler.DataSource = dt;
            var cols = _dgvEngelliler.Columns;
            if (cols.Contains("Üye No")) { cols["Üye No"].FillWeight = 45; cols["Üye"].FillWeight = 110; cols["Engel / Bitiş"].FillWeight = 120; cols["Sebep"].FillWeight = 170; }
        }

        private string UyeAdi(int uyeId) => UyeAdMap().GetValueOrDefault(uyeId, $"Üye #{uyeId}");

        private void BtnYorumYazariEngelle_Click()
        {
            if (_seciliYorumId == 0) return;
            int uyeId = _db.GetReviewOwner(_seciliYorumId);
            if (uyeId > 0) ShowReviewBanDialog(uyeId);
        }

        private void BtnYorumYazariEngelKaldir_Click()
        {
            if (_seciliYorumId == 0) return;
            int uyeId = _db.GetReviewOwner(_seciliYorumId);
            if (uyeId > 0) LiftReviewBanWithConfirm(uyeId);
        }

        private void BtnEngelListesindenKaldir_Click()
        {
            if (_dgvEngelliler?.CurrentRow == null || !int.TryParse(_dgvEngelliler.CurrentRow.Cells["Üye No"].Value?.ToString(), out int uyeId))
            {
                MessageBox.Show(this, "Lütfen engelli üyeler listesinden bir üye seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            LiftReviewBanWithConfirm(uyeId);
        }

        private void LiftReviewBanWithConfirm(int uyeId)
        {
            if (!Confirm($"{UyeAdi(uyeId)} adlı üyenin yorum engeli kaldırılsın mı?\nÜye yeniden yorum yazabilecek ve oy kullanabilecek.", "Yorum Engelini Kaldır")) return;
            ShowResult(_db.LiftReviewBan(uyeId), "Yorum Engeli");
        }

        /// <summary>Görevlinin bir üyeyi yorum bölümünden geçici (süre seçilir) veya kalıcı olarak engellediği pencere.</summary>
        private void ShowReviewBanDialog(int uyeId)
        {
            string ad = UyeAdi(uyeId);
            string mevcut = _db.GetReviewBanMessage(uyeId);
            using var dlg = new Form
            {
                Text = "Yorum Bölümünden Engelle",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                StartPosition = FormStartPosition.CenterParent,
                Font = new Font("Segoe UI", 9.5F),
                BackColor = Color.White
            };
            int y = 18;
            dlg.Controls.Add(new Label { Text = $"Engellenecek üye: {ad}", UseMnemonic = false, Font = new Font("Segoe UI", 10.5F, FontStyle.Bold), Location = new Point(20, y), AutoSize = true });
            y += 32;
            if (mevcut != null)
            {
                dlg.Controls.Add(new Label
                {
                    Text = "Bu üyenin yürürlükte bir engeli var; yeni engel eskisinin yerine geçer.\n" + mevcut,
                    UseMnemonic = false,
                    ForeColor = Color.FromArgb(185, 28, 28),
                    Font = new Font("Segoe UI", 8.5F),
                    Location = new Point(20, y),
                    Size = new Size(420, 52)
                });
                y += 58;
            }

            var rbGecici = new RadioButton { Text = "⏳  Geçici engel — süre:", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Location = new Point(20, y), AutoSize = true, Checked = true };
            var cmbSure = new ComboBox { Location = new Point(230, y - 2), Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
            int[] sureler = { 1, 3, 7, 15, 30, 90, 180, 365 };
            foreach (int g in sureler) cmbSure.Items.Add($"{g} gün");
            cmbSure.SelectedIndex = 2;
            y += 34;
            var rbKalici = new RadioButton { Text = "⛔  Kalıcı engel (bir görevli kaldırana kadar)", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Location = new Point(20, y), AutoSize = true };
            rbGecici.CheckedChanged += (s, e) => cmbSure.Enabled = rbGecici.Checked;
            y += 38;

            dlg.Controls.Add(new Label { Text = "Engel sebebi (üyeye gösterilir):", Font = new Font("Segoe UI", 9F, FontStyle.Bold), Location = new Point(20, y), AutoSize = true });
            y += 24;
            var txtSebep = new TextBox
            {
                Multiline = true,
                MaxLength = 250,
                ScrollBars = ScrollBars.Vertical,
                Location = new Point(20, y),
                Size = new Size(420, 70),
                PlaceholderText = "Örn. hakaret içeren yorumlar, reklam, spoiler..."
            };
            y += 78;
            dlg.Controls.Add(new Label
            {
                Text = "Engelli üye yorumları okuyabilir; ancak yorum yazamaz, yorumunu düzenleyemez ve oy kullanamaz. Mevcut yorumları yerinde kalır.",
                ForeColor = Color.FromArgb(100, 116, 139),
                Font = new Font("Segoe UI", 8.5F),
                Location = new Point(20, y),
                Size = new Size(420, 36)
            });
            y += 46;

            var btnOk = new Button { Text = "Engeli Uygula", Location = new Point(220, y), Size = new Size(140, 34) };
            var btnCancel = new Button { Text = "Vazgeç", Location = new Point(366, y), Size = new Size(74, 34), DialogResult = DialogResult.Cancel };
            btnOk.Click += (s, e) =>
            {
                int? gun = rbGecici.Checked ? sureler[Math.Max(0, cmbSure.SelectedIndex)] : (int?)null;
                if (gun == null && MessageBox.Show(dlg, $"{ad} yorum bölümünden KALICI olarak engellenecek. Emin misiniz?", "Kalıcı Engel",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    return;
                var res = _db.BanFromReviews(uyeId, gun, txtSebep.Text);
                MessageBox.Show(dlg, res.Message, "Yorum Engeli", MessageBoxButtons.OK, res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                if (res.Success) dlg.DialogResult = DialogResult.OK;
            };
            dlg.Controls.AddRange(new Control[] { rbGecici, cmbSure, rbKalici, txtSebep, btnOk, btnCancel });
            dlg.ClientSize = new Size(460, y + 50);
            dlg.CancelButton = btnCancel;
            if (dlg.ShowDialog(this) == DialogResult.OK) RefreshAllViews();
        }

        private void LoadOwnReviewForSelectedBook()
        {
            if (!IsMember || _cmbYorumKitap == null || _txtYorumMetni == null) return;
            int kitapId = SelectedId(_cmbYorumKitap);
            if (kitapId == 0)
            {
                _lblYorumBilgi.Text = "Henüz ödünç aldığınız bir kitap yok. Yalnızca okuduğunuz (ödünç aldığınız) kitaplara yorum yazabilirsiniz.";
                _btnYorumEkle.Enabled = false;
                return;
            }
            _btnYorumEkle.Enabled = true;
            var mevcut = _db.GetOwnReview(U.UyeId.Value, kitapId);
            if (mevcut != null)
            {
                _cmbYorumPuan.SelectedIndex = 5 - Math.Clamp(ToInt(mevcut["puan"]), 1, 5);
                _txtYorumMetni.Text = mevcut["yorum_metni"].ToString();
                _btnYorumEkle.Text = "💾  Yorumumu Güncelle";
                _lblYorumBilgi.Text = "Bu kitaba daha önce yorum yaptınız. Her kitap için tek yorum yazılabilir; kaydettiğinizde mevcut yorumunuz güncellenir.";
            }
            else
            {
                _cmbYorumPuan.SelectedIndex = 0;
                _txtYorumMetni.Text = "";
                _btnYorumEkle.Text = "💬  Yorumu Yayınla";
                _lblYorumBilgi.Text = "Yorumunuz adınızla yayınlanır. Listede yalnızca ödünç aldığınız kitaplar görünür.";
            }

            // Yorum bölümünden engelli üye yorum yazamaz / düzenleyemez (fn_yorum_engel_mesaji kuralı)
            string engel = _db.GetReviewBanMessage(U.UyeId.Value);
            _txtYorumMetni.ReadOnly = engel != null;
            if (engel != null)
            {
                _btnYorumEkle.Enabled = false;
                _btnYorumEkle.Text = "⛔  Yorum Yazmanız Engellendi";
                _lblYorumBilgi.Text = "⛔ " + engel;
            }
        }

        private void BtnYorumEkle_Click()
        {
            if (!IsMember) return;
            int kitapId = SelectedId(_cmbYorumKitap);
            if (kitapId == 0) { MessageBox.Show(this, "Lütfen yorum yapacağınız kitabı seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            int puan = 5 - Math.Max(0, _cmbYorumPuan.SelectedIndex);
            ShowResult(_db.SaveReview(kitapId, puan, _txtYorumMetni.Text), "Kitap Yorumu");
        }

        private void VoteSelectedReview(bool isLike)
        {
            if (_seciliYorumId == 0)
            {
                MessageBox.Show(this, "Lütfen listeden değerlendirmek istediğiniz yorumu seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var res = _db.VoteBookReview(_seciliYorumId, isLike);
            if (!res.Success) MessageBox.Show(this, res.Message, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else RefreshReviewsTab();
        }

        private void BtnYorumSil_Click()
        {
            if (_seciliYorumId == 0) return;
            string soru = IsMember
                ? "Yorumunuzu ve aldığı tüm oyları silmek istediğinize emin misiniz?"
                : "Bu yorum moderasyon gerekçesiyle kaldırılacak ve işlem sistem kayıtlarına yazılacak. Devam edilsin mi?";
            if (!Confirm(soru, "Yorum Silme")) return;
            ShowResult(_db.DeleteBookReview(_seciliYorumId), "Yorum Silme");
        }

        // =========================================================================
        // KULLANICI İŞLEM EVENTLERİ
        // =========================================================================
        private void DgvKitaplar_SelectionChanged(object sender, EventArgs e)
        {
            if (_dgvKitaplar.CurrentRow == null) return;
            if (!int.TryParse(_dgvKitaplar.CurrentRow.Cells["No"].Value?.ToString(), out int kid)) return;
            _seciliKitapId = kid;
            RefreshSelectedBookCopies(kid);

            if (IsMember) { UpdateMemberBookDetail(); return; }

            var kr = T("kitaplar").FirstOrDefault(r => ToInt(r["kitap_id"]) == kid);
            if (kr == null) return;
            _txtIsbn.Text = kr["isbn"].ToString();
            _txtKitapAdi.Text = kr["kitap_adi"].ToString();
            _txtBasimYili.Text = kr["basim_yili"].ToString();
            _txtSayfaSayisi.Text = kr["sayfa_sayisi"].ToString();
            _txtDil.Text = kr["dil"].ToString();
            _cmbKitapKategori.SelectedValue = ToInt(kr["kategori_id"]);
            _cmbKitapYayinevi.SelectedValue = ToInt(kr["yayinevi_id"]);
            _cmbKitapSube.SelectedValue = ToInt(kr["sube_id"]);
            var anaYazar = T("kitap_yazarlari").Where(x => ToInt(x["kitap_id"]) == kid).OrderBy(x => ToInt(x["yazar_sirasi"])).FirstOrDefault();
            if (anaYazar != null) _cmbKitapYazar.SelectedValue = ToInt(anaYazar["yazar_id"]);
            var ilkNusha = T("kitap_kopyalari").FirstOrDefault(r => ToInt(r["kitap_id"]) == kid);
            if (ilkNusha != null) _txtRafKonumu.Text = ilkNusha["raf_konumu"].ToString();
        }

        private void BtnKitapEkle_Click()
        {
            if (!int.TryParse(_txtBasimYili.Text, out int yil) || !int.TryParse(_txtSayfaSayisi.Text, out int sayfa) || !int.TryParse(_txtKopyaAdet.Text, out int adet))
            {
                MessageBox.Show(this, "Basım yılı, sayfa sayısı ve nüsha adedi sayı olmalıdır.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            ShowResult(_db.AddBook(_txtIsbn.Text, _txtKitapAdi.Text, SelectedId(_cmbKitapKategori), SelectedId(_cmbKitapYayinevi), SelectedId(_cmbKitapSube),
                yil, sayfa, _txtDil.Text, SelectedId(_cmbKitapYazar), adet, _txtRafKonumu.Text), "Kitap Ekleme");
        }

        private void BtnKitapGuncelle_Click()
        {
            if (_seciliKitapId == 0) { MessageBox.Show(this, "Lütfen listeden güncellenecek kitabı seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!int.TryParse(_txtBasimYili.Text, out int yil) || !int.TryParse(_txtSayfaSayisi.Text, out int sayfa))
            {
                MessageBox.Show(this, "Basım yılı ve sayfa sayısı sayı olmalıdır.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            ShowResult(_db.UpdateBook(_seciliKitapId, _txtIsbn.Text, _txtKitapAdi.Text, SelectedId(_cmbKitapKategori), SelectedId(_cmbKitapYayinevi),
                SelectedId(_cmbKitapSube), yil, sayfa, _txtDil.Text, SelectedId(_cmbKitapYazar)), "Kitap Güncelleme");
        }

        private void BtnKitapSil_Click()
        {
            if (_seciliKitapId == 0) return;
            if (!Confirm($"'{_txtKitapAdi.Text}' kitabı ve tüm nüshaları katalogdan silinecek. Emin misiniz?", "Kitap Silme")) return;
            var res = _db.DeleteBook(_seciliKitapId);
            if (res.Success) _seciliKitapId = 0;
            ShowResult(res, "Kitap Silme");
        }

        private void BtnKopyaEkle_Click()
        {
            if (_seciliKitapId == 0) { MessageBox.Show(this, "Lütfen önce listeden bir kitap seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            ShowResult(_db.AddBookCopy(_seciliKitapId, _cmbKopyaKondisyon.SelectedItem?.ToString() ?? "Yeni", _txtRafKonumu.Text), "Yeni Nüsha");
        }

        private void BtnKopyaDurum_Click()
        {
            if (_dgvKopyalar?.CurrentRow == null || _seciliKitapId == 0)
            {
                MessageBox.Show(this, "Lütfen alttaki nüsha listesinden bir nüsha seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            int kopyaNo = ToInt(_dgvKopyalar.CurrentRow.Cells["Nüsha No"].Value);
            string durum = _cmbKopyaDurum.SelectedItem?.ToString() ?? "Bakımda";
            if (durum == "Kayıp" && !Confirm($"Nüsha #{kopyaNo} kayıp olarak işaretlenecek ve envanter toplamından düşülecek. Emin misiniz?", "Nüsha Durumu")) return;
            ShowResult(_db.UpdateCopyStatus(_seciliKitapId, kopyaNo, durum), "Nüsha Durumu");
        }

        private void BtnUyeRezervasyon_Click()
        {
            if (_seciliKitapId == 0) { MessageBox.Show(this, "Lütfen listeden bir kitap seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            ShowResult(_db.AddReservation(U.UyeId.Value, _seciliKitapId), "Rezervasyon");
        }

        private void BtnSpOduncVer_Click()
        {
            int uyeId = SelectedId(_cmbOduncUye), kitapId = SelectedId(_cmbOduncKitap), kopyaNo = SelectedId(_cmbOduncKopya);
            if (uyeId == 0 || kitapId == 0) { MessageBox.Show(this, "Lütfen üye ve kitap seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (kopyaNo == 0) { MessageBox.Show(this, "Bu kitabın rafta ödünç verilebilecek nüshası yok. Üye rezervasyon yaptırabilir.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (U.PersonelId == null) { MessageBox.Show(this, "Bu işlem yalnızca personel kaydı olan hesaplarla yapılabilir.", "Yetki", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            ShowResult(_db.CallSpKitapOduncVer(uyeId, kitapId, kopyaNo, U.PersonelId.Value), "Kitap Ödünç Verme");
        }

        private void BtnSpIadeAl_Click()
        {
            if (_dgvOdunc?.CurrentRow == null)
            {
                MessageBox.Show(this, "Lütfen listeden iade alınacak ödünç kaydını seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (U.PersonelId == null) { MessageBox.Show(this, "Bu işlem yalnızca personel kaydı olan hesaplarla yapılabilir.", "Yetki", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            int oduncId = ToInt(_dgvOdunc.CurrentRow.Cells["İşlem No"].Value);
            ShowResult(_db.CallSpKitapIadeAl(oduncId, U.PersonelId.Value, _cmbIadeKondisyon.SelectedItem?.ToString() ?? "İyi"), "Kitap İade Alma");
        }

        private void BtnSpCezaTahsil_Click()
        {
            if (_dgvCezalar?.CurrentRow == null)
            {
                MessageBox.Show(this, "Lütfen alt listeden tahsil edilecek cezayı seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (U.PersonelId == null) { MessageBox.Show(this, "Bu işlem yalnızca personel kaydı olan hesaplarla yapılabilir.", "Yetki", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            int cezaId = ToInt(_dgvCezalar.CurrentRow.Cells["Ceza No"].Value);
            string tutar = _dgvCezalar.CurrentRow.Cells["Toplam Tutar"].Value?.ToString();
            if (!Confirm($"{tutar} tutarındaki ceza ödemesi alındı olarak işaretlenecek. Onaylıyor musunuz?", "Ceza Tahsilatı")) return;
            ShowResult(_db.CallSpCezaTahsilEt(cezaId, U.PersonelId.Value), "Ceza Tahsilatı");
        }

        private void BtnSureUzat_Click()
        {
            if (_dgvMyLoans?.CurrentRow == null)
            {
                MessageBox.Show(this, "Lütfen süresini uzatmak istediğiniz ödüncü listeden seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            ShowResult(_db.ExtendLoan(ToInt(_dgvMyLoans.CurrentRow.Cells["İşlem No"].Value), U.UyeId.Value), "Süre Uzatma");
        }

        private void BtnMyRezIptal_Click()
        {
            if (_dgvMyRez?.CurrentRow == null) return;
            if (_dgvMyRez.CurrentRow.Cells["Durum"].Value?.ToString() != "Beklemede")
            {
                MessageBox.Show(this, "Yalnızca beklemedeki rezervasyonlar iptal edilebilir.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!Confirm("Rezervasyonunuz iptal edilecek ve sıradaki yeriniz kaybolacak. Emin misiniz?", "Rezervasyon İptali")) return;
            ShowResult(_db.CancelReservation(ToInt(_dgvMyRez.CurrentRow.Cells["Talep No"].Value), U.UyeId.Value), "Rezervasyon İptali");
        }

        private void BtnProfilKaydet_Click()
        {
            ShowResult(_db.UpdateOwnProfile(_txtProfEposta.Text, _txtProfTel.Text, _txtProfIl.Text, _txtProfIlce.Text, _txtProfAdres.Text), "Profil");
        }

        private void DgvUyeler_SelectionChanged(object sender, EventArgs e)
        {
            if (_dgvUyeler.CurrentRow == null) return;
            if (!int.TryParse(_dgvUyeler.CurrentRow.Cells["No"].Value?.ToString(), out int uid)) return;
            _seciliUyeId = uid;

            var ur = T("uyeler").FirstOrDefault(r => ToInt(r["uye_id"]) == uid);
            if (ur == null) return;
            var kr = T("kullanicilar").FirstOrDefault(r => ToInt(r["kullanici_id"]) == ToInt(ur["kullanici_id"]));
            if (kr != null)
            {
                _txtUyeKulAdi.Text = kr["kullanici_adi"].ToString();
                _txtUyeAd.Text = kr["ad"].ToString();
                _txtUyeSoyad.Text = kr["soyad"].ToString();
                _txtUyeTc.Text = kr["tc_kimlik_no"].ToString();
                _txtUyeEposta.Text = kr["eposta"].ToString();
                _txtUyeTel.Text = kr["telefon"].ToString();
            }
            if (ur["dogum_tarihi"] != DBNull.Value) _dtpUyeDogum.Value = Convert.ToDateTime(ur["dogum_tarihi"]);
            _txtUyeIl.Text = ur["adres_il"].ToString();
            _txtUyeIlce.Text = ur["adres_ilce"].ToString();
            _txtUyeAdres.Text = ur["adres_detay"].ToString();
            _cmbUyeTipi.SelectedItem = ur["uyelik_tipi"].ToString();
            if (_cmbRezUye != null) try { _cmbRezUye.SelectedValue = uid; } catch { }
        }

        private void BtnUyeEkle_Click()
        {
            var b = new UyeKayitBilgisi
            {
                KullaniciAdi = _txtUyeKulAdi.Text,
                Ad = _txtUyeAd.Text,
                Soyad = _txtUyeSoyad.Text,
                TcKimlikNo = _txtUyeTc.Text,
                Eposta = _txtUyeEposta.Text,
                Telefon = _txtUyeTel.Text,
                DogumTarihi = _dtpUyeDogum.Value.Date,
                Il = _txtUyeIl.Text,
                Ilce = _txtUyeIlce.Text,
                Adres = _txtUyeAdres.Text,
                UyelikTipi = _cmbUyeTipi.SelectedItem?.ToString() ?? "Standart"
            };
            ShowResult(_db.AddMemberByStaff(b), "Yeni Üye Kaydı");
        }

        private void BtnUyeGuncelle_Click()
        {
            if (_seciliUyeId == 0) { MessageBox.Show(this, "Lütfen listeden bir üye seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            ShowResult(_db.UpdateMember(_seciliUyeId, _txtUyeAd.Text, _txtUyeSoyad.Text, _txtUyeTel.Text, _txtUyeEposta.Text, _txtUyeIl.Text,
                _txtUyeIlce.Text, _txtUyeAdres.Text, _cmbUyeTipi.SelectedItem?.ToString() ?? "Standart"), "Üye Güncelleme");
        }

        private void BtnUyeSil_Click()
        {
            if (_seciliUyeId == 0) { MessageBox.Show(this, "Lütfen listeden bir üye seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!Confirm($"{_txtUyeAd.Text} {_txtUyeSoyad.Text} adlı üyenin üyeliği sonlandırılacak.\n\nÖdünç geçmişi olan üyelerin kaydı silinmez, hesabı pasife alınır (geçmiş kayıtların bütünlüğü için).\nDevam edilsin mi?", "Üyeliği Sonlandır")) return;
            var res = _db.DeleteMember(_seciliUyeId);
            if (res.Success) _seciliUyeId = 0;
            ShowResult(res, "Üyeliği Sonlandır");
        }

        private void BtnUyeAktifPasif_Click()
        {
            var ur = T("uyeler").FirstOrDefault(r => ToInt(r["uye_id"]) == _seciliUyeId);
            if (ur == null) { MessageBox.Show(this, "Lütfen listeden bir üye seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            ShowResult(_db.ToggleUserActive(ToInt(ur["kullanici_id"])), "Hesap Durumu");
        }

        private void BtnRezEkle_Click()
        {
            int uyeId = SelectedId(_cmbRezUye), kitapId = SelectedId(_cmbRezKitap);
            if (uyeId == 0 || kitapId == 0) { MessageBox.Show(this, "Lütfen üye ve kitap seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            ShowResult(_db.AddReservation(uyeId, kitapId), "Rezervasyon");
        }

        private void BtnRezIptal_Click()
        {
            if (_dgvRezervasyonlar?.CurrentRow == null) return;
            if (_dgvRezervasyonlar.CurrentRow.Cells["Durum"].Value?.ToString() != "Beklemede")
            {
                MessageBox.Show(this, "Yalnızca beklemedeki rezervasyonlar iptal edilebilir.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!Confirm("Seçili rezervasyon talebi iptal edilecek. Emin misiniz?", "Rezervasyon İptali")) return;
            ShowResult(_db.CancelReservation(ToInt(_dgvRezervasyonlar.CurrentRow.Cells["Talep No"].Value)), "Rezervasyon İptali");
        }

        private void DgvPersoneller_SelectionChanged(object sender, EventArgs e)
        {
            if (_dgvPersoneller.CurrentRow == null) return;
            if (!int.TryParse(_dgvPersoneller.CurrentRow.Cells["No"].Value?.ToString(), out int pid)) return;
            _seciliPersonelId = pid;

            var pr = T("personeller").FirstOrDefault(r => ToInt(r["personel_id"]) == pid);
            if (pr == null) return;
            var kr = T("kullanicilar").FirstOrDefault(r => ToInt(r["kullanici_id"]) == ToInt(pr["kullanici_id"]));
            if (kr != null)
            {
                _txtPerKulAdi.Text = kr["kullanici_adi"].ToString();
                _txtPerAd.Text = kr["ad"].ToString();
                _txtPerSoyad.Text = kr["soyad"].ToString();
                _txtPerTc.Text = kr["tc_kimlik_no"].ToString();
                _txtPerEposta.Text = kr["eposta"].ToString();
                _txtPerTel.Text = kr["telefon"].ToString();
            }
            _txtPerSicil.Text = pr["sicil_no"].ToString();
            _txtPerUnvan.Text = pr["unvan"].ToString();
            _txtPerMaas.Text = Convert.ToDecimal(pr["maas"]).ToString("0.##");
            _dtpPerGiris.Value = Convert.ToDateTime(pr["ise_giris_tarihi"]);
            _cmbPerSube.SelectedValue = ToInt(pr["sube_id"]);
            _cmbPerYonetici.SelectedValue = pr["yonetici_id"] == DBNull.Value ? 0 : ToInt(pr["yonetici_id"]);
        }

        private int? SelectedManagerId()
        {
            int id = SelectedId(_cmbPerYonetici);
            return id == 0 ? (int?)null : id;
        }

        private void BtnPerEkle_Click()
        {
            if (!decimal.TryParse(_txtPerMaas.Text, out decimal maas))
            {
                MessageBox.Show(this, "Lütfen geçerli bir maaş tutarı girin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            ShowResult(_db.AddStaff(_txtPerKulAdi.Text, _txtPerAd.Text, _txtPerSoyad.Text, _txtPerTc.Text, _txtPerEposta.Text, _txtPerTel.Text,
                SelectedId(_cmbPerSube), SelectedManagerId(), _txtPerSicil.Text, _txtPerUnvan.Text, maas, _dtpPerGiris.Value.Date), "Personel Kaydı");
        }

        private void BtnPerGuncelle_Click()
        {
            if (_seciliPersonelId == 0) { MessageBox.Show(this, "Lütfen listeden bir personel seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!decimal.TryParse(_txtPerMaas.Text, out decimal maas))
            {
                MessageBox.Show(this, "Lütfen geçerli bir maaş tutarı girin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            ShowResult(_db.UpdateStaff(_seciliPersonelId, SelectedId(_cmbPerSube), SelectedManagerId(), _txtPerUnvan.Text, maas), "Personel Güncelleme");
        }

        private void BtnPerSil_Click()
        {
            if (_seciliPersonelId == 0) { MessageBox.Show(this, "Lütfen listeden bir personel seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (_seciliPersonelId == U.PersonelId) { MessageBox.Show(this, "Kendi personel kaydınızı silemezsiniz.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!Confirm($"{_txtPerAd.Text} {_txtPerSoyad.Text} görevden ayrılacak. Emin misiniz?", "Görevden Ayır")) return;
            var res = _db.DeleteStaff(_seciliPersonelId);
            if (res.Success) _seciliPersonelId = 0;
            ShowResult(res, "Görevden Ayır");
        }

        private void BtnSpKidemZammi_Click()
        {
            if (!Confirm("Tüm personele hizmet yılına göre yıllık kıdem zammı uygulanacak. Bu işlem yılda yalnızca bir kez yapılabilir. Devam edilsin mi?", "Kıdem Zammı")) return;
            ShowResult(_db.CallSpPersonelKidemZammi(), "Yıllık Kıdem Maaş Güncellemesi");
        }

        // =========================================================================
        // MODERN UI YARDIMCILARI (KARTLAR, TABLOLAR, FORMLAR)
        // =========================================================================
        private Panel CreateTopFilterCard()
        {
            var bar = new RoundedCardPanel
            {
                CornerRadius = 14,
                Dock = DockStyle.Top,
                Height = 54,
                BackColor = Color.White
            };
            _cards.Add(bar);
            return bar;
        }

        private Panel CreateCardPanel(string title, out Panel bodyPanel)
        {
            var card = new RoundedCardPanel
            {
                CornerRadius = 18,
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(5),
                Padding = new Padding(16, 10, 16, 16)
            };
            _cards.Add(card);

            var hdr = new Label
            {
                Text = title,
                UseMnemonic = false,
                Dock = DockStyle.Top,
                Height = 32,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                TextAlign = ContentAlignment.MiddleLeft
            };

            bodyPanel = new BufferedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(0, 4, 0, 0)
            };

            card.Controls.Add(bodyPanel);
            card.Controls.Add(hdr);
            return card;
        }

        private DataGridView CreateModernGrid()
        {
            var dgv = new BufferedDataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(241, 245, 249),
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                EnableHeadersVisualStyles = false,
                Font = new Font("Segoe UI", 9.2F, FontStyle.Regular),
                RowTemplate = { Height = 32 }
            };
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(51, 65, 85);
            dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            dgv.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            dgv.ColumnHeadersHeight = 42;
            dgv.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            dgv.DefaultCellStyle.ForeColor = Color.FromArgb(15, 23, 42);
            dgv.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 252, 255);
            dgv.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            dgv.DefaultCellStyle.SelectionForeColor = Color.FromArgb(30, 58, 138);
            dgv.ColumnAdded += (s, e) => ApplyColumnWeight(e.Column);
            _grids.Add(dgv);
            return dgv;
        }

        /// <summary>Metin ağırlıklı sütunlara (kitap adı, yorum, açıklama) daha fazla, kısa sütunlara (no, adet) daha az yer verir.</summary>
        private void ApplyAllColumnWeights()
        {
            foreach (var g in _grids)
                foreach (DataGridViewColumn c in g.Columns)
                    ApplyColumnWeight(c);
        }

        private static void ApplyColumnWeight(DataGridViewColumn c)
        {
            {
                string h = !string.IsNullOrEmpty(c.DataPropertyName) ? c.DataPropertyName : (!string.IsNullOrEmpty(c.Name) ? c.Name : c.HeaderText);
                if (h.EndsWith(" No")) c.FillWeight = 60;
                else if (h.Contains("Yorumu") || h.Contains("Açıklama") || h == "Adres") c.FillWeight = 260;
                else if (h.StartsWith("Kitap") || h == "Kitap Adı" || h.Contains("Ad Soyad") || h.Contains("Adı Soyadı") || h == "Üye" || h == "Okuyucu Üye" || h == "Yazar" || h.Contains("Şube Adı") || h == "Kalan / Gecikme" || h == "Kalan Gün" || h == "Durum")
                    c.FillWeight = 170;
                else if (h == "Yazar Durumu") c.FillWeight = 120;
                else if (h == "Nüsha" || h == "👍" || h == "👎" || h == "Uzatma" || h == "Sıra" || h == "Rafta" || h == "Toplam" || h == "Sayfa" || h == "Yorum")
                    c.FillWeight = 55;
                else c.FillWeight = 100;
            }
        }

        private void AddFormRow(Panel parent, string labelText, out TextBox textBox, ref int y, string defaultVal)
        {
            parent.Controls.Add(new Label
            {
                Text = labelText,
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(12, y + 4),
                AutoSize = true
            });
            textBox = new TextBox
            {
                Text = defaultVal,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                Location = new Point(140, y),
                Width = 228
            };
            parent.Controls.Add(textBox);
            y += 32;
        }

        private void AddComboRow(Panel parent, string labelText, out ComboBox comboBox, ref int y)
        {
            parent.Controls.Add(new Label
            {
                Text = labelText,
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(12, y + 4),
                AutoSize = true
            });
            comboBox = new ComboBox
            {
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                Location = new Point(140, y),
                Width = 228,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            parent.Controls.Add(comboBox);
            y += 32;
        }

        private Button CreateActionButton(string text, Point location, Size size, Color bgColor, Action onClick)
        {
            var btn = new RoundedButton
            {
                Text = text,
                CornerRadius = 10,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                BackColor = bgColor,
                ForeColor = Color.White,
                Location = location,
                Size = size
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }
    }
}
