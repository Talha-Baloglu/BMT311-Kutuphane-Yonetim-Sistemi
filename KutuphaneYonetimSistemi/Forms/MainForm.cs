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
        private Label _lblBaglanti;
        private bool _tabloYukleniyor;  // tablo programla doldurulurken seçim olayları yok sayılır
        private bool _comboYukleniyor;  // filtre kutuları yeniden kurulurken yenileme tetiklenmez
        private bool _tamYenileme;      // kayıttan sonraki yenileme: form alanları veritabanından yeniden yüklenir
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
        private ComboBox _cmbFiltreKategori, _cmbFiltreSube, _cmbKitapKategori, _cmbKitapYayinevi, _cmbKitapSube, _cmbKopyaKondisyon;
        private TextBox _txtKitapYazarlar;
        private List<int> _kitapYazarIds = new();
        private Button _btnRezervasyon;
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
        private int _raporSayfasi = -1, _aktifRapor = 1, _aktifTablo = -1;

        public MainForm(PgDatabaseService db)
        {
            _db = db;
            DoubleBuffered = true;
            InitializeModernShell();
            // Metin kutuları, veritabanı sütunlarının izin verdiğinden uzun metin kabul etmez
            foreach (var (kutu, sinir) in new[]
            {
                (_txtIsbn, 20), (_txtKitapAdi, 150), (_txtDil, 30), (_txtRafKonumu, 30),
                (_txtUyeKulAdi, 40), (_txtUyeAd, 50), (_txtUyeSoyad, 50), (_txtUyeTc, 11), (_txtUyeEposta, 100), (_txtUyeTel, 11), (_txtUyeIl, 40), (_txtUyeIlce, 40), (_txtUyeAdres, 200),
                (_txtPerKulAdi, 40), (_txtPerAd, 50), (_txtPerSoyad, 50), (_txtPerTc, 11), (_txtPerEposta, 100), (_txtPerTel, 11), (_txtPerSicil, 20), (_txtPerUnvan, 40),
                (_txtProfEposta, 100), (_txtProfTel, 11), (_txtProfIl, 40), (_txtProfIlce, 40), (_txtProfAdres, 200)
            })
                if (kutu != null) kutu.MaxLength = sinir;
            ApplyTheme(onlyActivePage: false);
            RefreshAllViews();
            SelectNavigationTab(0);
            _db.ConnectionStateChanged += UpdateConnectionLabel;
            FormClosed += (s, e) => _db.ConnectionStateChanged -= UpdateConnectionLabel;
        }

        /// <summary>Sol alttaki bağlantı etiketi: bağlantı koparsa veya geri gelirse anında güncellenir.</summary>
        private void UpdateConnectionLabel()
        {
            if (_lblBaglanti == null || _lblBaglanti.IsDisposed) return;
            (_lblBaglanti.Text, _lblBaglanti.ForeColor) = _db.IsPostgresLiveConnected ? ($"● PostgreSQL: {_db.DatabaseName}", Color.FromArgb(74, 222, 128))
                : _db.IsConnectionLost ? ("● Bağlantı kesildi — yeniden bağlan", Color.FromArgb(248, 113, 113))
                : ("● Çevrimdışı mod (yerel veri)", Color.FromArgb(251, 191, 36));
            _lblBaglanti.Cursor = _db.IsConnectionLost ? Cursors.Hand : Cursors.Default;
        }

        private void LblBaglanti_Click(object sender, EventArgs e)
        {
            if (!_db.IsConnectionLost) return;
            Cursor = Cursors.WaitCursor;
            bool ok = _db.TryReconnect();
            Cursor = Cursors.Default;
            if (ok) RefreshAllViewsCore();
            MessageBox.Show(this, ok ? "PostgreSQL bağlantısı yeniden kuruldu ve kayıtlar güncellendi." : "Sunucuya hâlâ ulaşılamıyor. PostgreSQL hizmetinin çalıştığını kontrol edin.",
                "Veritabanı Bağlantısı", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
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
                if (index == _raporSayfasi) RaporuYenile();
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
            _raporSayfasi = _pages.Count - 1;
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
            _lblBaglanti = new Label
            {
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.2F, FontStyle.Regular),
                Location = new Point(18, 58),
                AutoSize = true
            };
            _lblBaglanti.Click += LblBaglanti_Click;
            userCard.Controls.Add(_lblBaglanti);
            UpdateConnectionLabel();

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
            page.BackColor = ThemeState.PageBg;
            ThemeApplier.Apply(page);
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
            _cmbFiltreKategori = new ThemedComboBox { Location = new Point(440, 12), Width = 210, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbFiltreKategori.SelectedIndexChanged += (s, e) => { if (!_comboYukleniyor) RefreshBooksTab(); };

            filterBar.Controls.Add(new Label { Text = "Şube:", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Location = new Point(670, 15), AutoSize = true });
            _cmbFiltreSube = new ThemedComboBox { Location = new Point(718, 12), Width = 210, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbFiltreSube.SelectedIndexChanged += (s, e) => { if (!_comboYukleniyor) RefreshBooksTab(); };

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
            AddFormRow(pnlForm, "Yazar(lar):", out _txtKitapYazarlar, ref fy, "");
            _txtKitapYazarlar.ReadOnly = true;
            _txtKitapYazarlar.Width = 158;
            _txtKitapYazarlar.PlaceholderText = "Seç düğmesini kullanın";
            pnlForm.Controls.Add(CreateActionButton("Seç…", new Point(304, fy - 33), new Size(64, 27), Color.FromArgb(71, 85, 105), BtnYazarSec_Click));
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
            fy += 42;
            pnlForm.Controls.Add(CreateActionButton("🗂️  Yazar, Yayınevi ve Kategori Kayıtları", new Point(12, fy), new Size(356, 34), Color.FromArgb(71, 85, 105), () => ShowTanimlar(TanimlarForm.Bolum.Yazar)));
            fy += 48;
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
            _cmbKopyaKondisyon = new ThemedComboBox { Location = new Point(140, fy), Width = 228, DropDownStyle = ComboBoxStyle.DropDownList };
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
            _cmbKopyaDurum = new ThemedComboBox { Location = new Point(140, fy), Width = 228, DropDownStyle = ComboBoxStyle.DropDownList };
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
            _cmbOduncDurumFiltre = new ThemedComboBox { Location = new Point(538, 12), Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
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
            _dgvOdunc.SelectionChanged += (s, e) => { if (!_tabloYukleniyor) SelectReturnCondition(); };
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
            _cmbOduncKitap.SelectedIndexChanged += (s, e) => { PopulateAvailableCopiesForLoan(); UpdateLoanRuleLabel(); };
            AddComboRow(pnlAct, "Raftaki Nüsha:", out _cmbOduncKopya, ref sy);

            // Ödünç süresi ve limiti üyelik türüne göre veritabanından (uyelik_tipleri) gelir; elle girilmez.
            // İşlemi yapan görevli, oturum açmış kullanıcıdır; başkası adına işlem yapılamaz.
            _lblOduncKural = new Label
            {
                Tag = "muted",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.8F, FontStyle.Regular),
                Location = new Point(12, sy),
                Size = new Size(356, 82)
            };
            pnlAct.Controls.Add(_lblOduncKural);
            sy += 86;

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

            pnlAct.Controls.Add(new Label { Text = "Teslim Kondisyonu:", Font = new Font("Segoe UI", 8.8F, FontStyle.Bold), Location = new Point(12, sy + 4), AutoSize = true });
            _cmbIadeKondisyon = new ThemedComboBox { Location = new Point(140, sy), Width = 228, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbIadeKondisyon.Items.AddRange(new object[] { "Yeni", "İyi", "Orta", "Yıpranmış" });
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
            _dtpUyeDogum = new ThemedDatePicker { Location = new Point(140, uy), Width = 228, Format = DateTimePickerFormat.Short, Value = new DateTime(2003, 5, 10) };
            pnlForm.Controls.Add(_dtpUyeDogum);
            uy += 30;

            AddFormRow(pnlForm, "İl:", out _txtUyeIl, ref uy, "Ankara");
            AddFormRow(pnlForm, "İlçe:", out _txtUyeIlce, ref uy, "Yenimahalle");
            AddFormRow(pnlForm, "Açık Adres:", out _txtUyeAdres, ref uy, "Beşevler Mah.");

            pnlForm.Controls.Add(new Label { Text = "Üyelik Türü:", Font = new Font("Segoe UI", 8.8F, FontStyle.Bold), Location = new Point(12, uy + 4), AutoSize = true });
            _cmbUyeTipi = new ThemedComboBox { Location = new Point(140, uy), Width = 228, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbUyeTipi.Items.AddRange(new object[] { "Standart", "Öğrenci", "Akademisyen", "VIP" });
            _cmbUyeTipi.SelectedIndex = 0;
            pnlForm.Controls.Add(_cmbUyeTipi);
            uy += 36;

            var btnUyeEkle = CreateActionButton("Yeni Üye Ekle", new Point(12, uy), new Size(115, 35), Color.FromArgb(22, 163, 74), BtnUyeEkle_Click);
            var btnUyeGuncelle = CreateActionButton("Güncelle", new Point(133, uy), new Size(118, 35), Color.FromArgb(37, 99, 235), BtnUyeGuncelle_Click);
            var btnUyeSil = CreateActionButton("Üyeliği Sonlandır", new Point(257, uy), new Size(111, 35), Color.FromArgb(220, 38, 38), BtnUyeSil_Click);
            pnlForm.Controls.AddRange(new Control[] { btnUyeEkle, btnUyeGuncelle, btnUyeSil });
            uy += 42;
            pnlForm.Controls.Add(CreateActionButton("🔐  Hesabı Aktif / Pasif Yap", new Point(12, uy), new Size(196, 34), Color.FromArgb(71, 85, 105), BtnUyeAktifPasif_Click));
            pnlForm.Controls.Add(CreateActionButton("🔑  Şifreyi Sıfırla", new Point(214, uy), new Size(154, 34), Color.FromArgb(71, 85, 105), BtnUyeSifreSifirla_Click));
            uy += 40;
            pnlForm.Controls.Add(new Label
            {
                Text = "Yeni üyeye ve şifresi sıfırlanan üyeye geçici şifre üretilir. Kullanıcı adı ve TC kimlik numarası sonradan değiştirilemez.",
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
            pnlKatGrid.Controls.Add(AltDugme("🗂️  Kategorileri Düzenle", TanimlarForm.Bolum.Kategori));

            var cardYaz = CreateCardPanel("✍️  Kayıtlı Yazarlar", out var pnlYazGrid);
            _dgvYazarlar = CreateModernGrid();
            pnlYazGrid.Controls.Add(_dgvYazarlar);
            pnlYazGrid.Controls.Add(AltDugme("✍️  Yazarları Düzenle", TanimlarForm.Bolum.Yazar));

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
            _dtpPerGiris = new ThemedDatePicker { Location = new Point(140, py), Width = 228, Format = DateTimePickerFormat.Short, Value = new DateTime(2022, 6, 15) };
            pnlForm.Controls.Add(_dtpPerGiris);
            py += 38;

            var btnPerEkle = CreateActionButton("Personel Ekle", new Point(12, py), new Size(115, 36), Color.FromArgb(22, 163, 74), BtnPerEkle_Click);
            var btnPerGuncelle = CreateActionButton("Güncelle", new Point(133, py), new Size(118, 36), Color.FromArgb(37, 99, 235), BtnPerGuncelle_Click);
            var btnPerSil = CreateActionButton("Görevden Ayır", new Point(257, py), new Size(111, 36), Color.FromArgb(220, 38, 38), BtnPerSil_Click);
            pnlForm.Controls.AddRange(new Control[] { btnPerEkle, btnPerGuncelle, btnPerSil });
            py += 42;
            pnlForm.Controls.Add(CreateActionButton("🔐  Hesabı Aktif / Pasif Yap", new Point(12, py), new Size(196, 34), Color.FromArgb(71, 85, 105), BtnPerAktifPasif_Click));
            pnlForm.Controls.Add(CreateActionButton("🔑  Şifreyi Sıfırla", new Point(214, py), new Size(154, 34), Color.FromArgb(71, 85, 105), BtnPerSifreSifirla_Click));
            py += 40;
            pnlForm.Controls.Add(CreateActionButton("🏛️  Şube Kayıtlarını Düzenle", new Point(12, py), new Size(356, 34), Color.FromArgb(71, 85, 105), () => ShowTanimlar(TanimlarForm.Bolum.Sube)));
            py += 48;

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
            var btnR1 = CreateActionButton("Gecikmeler ve Cezalar", Point.Empty, new Size(152, 36), Color.FromArgb(217, 119, 6), () => ShowReport(1));
            var btnR2 = CreateActionButton("Kitap ve Yazarlar", Point.Empty, new Size(138, 36), Color.FromArgb(37, 99, 235), () => ShowReport(2));
            var btnR3 = CreateActionButton("Şube Envanteri", Point.Empty, new Size(122, 36), Color.FromArgb(13, 148, 136), () => ShowReport(3));
            var btnR4 = CreateActionButton("Personel Görevleri", Point.Empty, new Size(136, 36), Color.FromArgb(29, 78, 216), () => ShowReport(4));
            var btnR5 = CreateActionButton("Kategori ve Raflar", Point.Empty, new Size(134, 36), Color.FromArgb(109, 40, 217), () => ShowReport(5));
            var btnR6 = CreateActionButton("Popüler Kitaplar", Point.Empty, new Size(128, 36), Color.FromArgb(190, 24, 93), () => ShowReport(6));
            var btnR7 = CreateActionButton("Üye Durumları", Point.Empty, new Size(118, 36), Color.FromArgb(71, 85, 105), () => ShowReport(7));
            btnR4.Visible = IsAdmin; // Maaş bilgisi içerir: yalnızca yönetici
            foreach (var b in new[] { btnR1, btnR2, btnR3, btnR4, btnR5, btnR6, btnR7 }) b.Margin = new Padding(0, 6, 6, 6);
            flowRapor.Controls.AddRange(new Control[] { btnR1, btnR2, btnR3, btnR4, btnR5, btnR6, btnR7 });

            // Ham tablo seçimi (yalnızca yönetici): kartın sağında sabit genişlikte ayrı bir alan
            var pnlTablo = new Panel { Dock = DockStyle.Right, Width = 240, BackColor = Color.White, Visible = IsAdmin };
            var lblTablo = new Label { Text = "Tablo Seçimi:", Font = new Font("Segoe UI", 9F, FontStyle.Bold), Location = new Point(0, 16), AutoSize = true };
            _cmbTabloSecici = new ThemedComboBox { Location = new Point(92, 12), Width = 148, DropDownStyle = ComboBoxStyle.DropDownList };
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
            _cmbYorumFiltreKitap = new ThemedComboBox { Location = new Point(172, 13), Width = 290, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbYorumFiltreKitap.SelectedIndexChanged += (s, e) => { if (!_comboYukleniyor) RefreshReviewsTab(); };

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
                Text = YorumIpucu,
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
                _cmbYorumPuan = new ThemedComboBox { Font = new Font("Segoe UI", 9.5F), Location = new Point(140, ry), Width = 228, DropDownStyle = ComboBoxStyle.DropDownList };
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
                    Height = 40,
                    Padding = new Padding(0, 0, 0, 7),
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
                Text = $"Rafta nüshası olmayan kitaplar için 'Kitap Kataloğu' sayfasından sıraya girebilirsiniz (en fazla {PgDatabaseService.MaxBekleyenRezervasyon} bekleyen talep). Sıranız gelince kitap {PgDatabaseService.RezervasyonTeslimGun} gün ayrılır; süresinde alınmazsa sıradaki üyeye geçer.",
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
                Text = "Ad, soyad, doğum tarihi ve üyelik türü kimlik kontrolü gerektirdiğinden yalnızca kütüphane görevlisi tarafından değiştirilebilir. Kullanıcı adı ve TC kimlik numarası değiştirilemez.",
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
            _btnRezervasyon = CreateActionButton("📅  Bu Kitap İçin Rezervasyon Yap", new Point(12, 318), new Size(356, 40), Color.FromArgb(109, 40, 217), BtnUyeRezervasyon_Click);
            pnl.Controls.Add(_btnRezervasyon);
            pnl.Controls.Add(new Label
            {
                Text = $"Rafta nüshası olan kitaplar için rezervasyon gerekmez; kütüphaneye gelerek görevliden ödünç alabilirsiniz. Nüsha yoksa sıraya girersiniz; sıra size geldiğinde kitap {PgDatabaseService.RezervasyonTeslimGun} gün boyunca adınıza ayrılır.",
                Tag = "muted",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.5F),
                Location = new Point(12, 366),
                Size = new Size(356, 84)
            });
        }

        private void ShowChangePasswordDialog()
        {
            using var dlg = new ThemedDialog("Şifre Değiştir", 400, 236);
            TextBox Row(string label, int y)
            {
                dlg.Etiket(label, 20, y + 4, kalin: true);
                var t = new TextBox { Location = new Point(170, y), Width = 205, UseSystemPasswordChar = true };
                dlg.Controls.Add(t);
                return t;
            }
            var txtMevcut = Row("Mevcut Şifre:", 20);
            var txtYeni = Row("Yeni Şifre:", 58);
            var txtTekrar = Row("Yeni Şifre (Tekrar):", 96);
            dlg.Etiket("En az 8 karakter; en az bir harf ve bir rakam içermelidir.", 20, 134, tag: "muted");
            dlg.AcceptButton = dlg.Dugme("Şifreyi Değiştir", 170, 178, 125, Color.FromArgb(37, 99, 235), () =>
            {
                var res = _db.ChangePassword(txtMevcut.Text, txtYeni.Text, txtTekrar.Text);
                MessageBox.Show(dlg, res.Message, "Şifre Değiştir", MessageBoxButtons.OK, res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                if (res.Success) dlg.DialogResult = DialogResult.OK;
            });
            dlg.CancelButton = dlg.Dugme("Vazgeç", 301, 178, 74, null, () => dlg.DialogResult = DialogResult.Cancel);
            dlg.Goster(this);
        }

        /// <summary>Yazar, yayınevi, kategori ve şube kayıtlarının yönetim penceresini açar.</summary>
        private void ShowTanimlar(TanimlarForm.Bolum bolum)
        {
            using var dlg = new TanimlarForm(_db, bolum, () => CreateModernGrid(kayitli: false));
            dlg.Goster(this);
            if (dlg.Degisti) RefreshAllViewsCore(); // formda yarım kalan yazılar (ör. yeni kitap bilgileri) korunur
        }

        /// <summary>Kart içindeki tablonun altına yerleşen tam genişlikte düğme.</summary>
        private Panel AltDugme(string metin, TanimlarForm.Bolum bolum)
        {
            var pnl = new Panel { Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(0, 8, 0, 0) };
            var btn = CreateActionButton(metin, Point.Empty, new Size(200, 34), Color.FromArgb(71, 85, 105), () => ShowTanimlar(bolum));
            btn.Dock = DockStyle.Fill;
            pnl.Controls.Add(btn);
            return pnl;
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
            _tamYenileme = true;
            try { RefreshAllViewsCore(); }
            finally { _tamYenileme = false; }
        }

        private void RefreshAllViewsCore()
        {
            PopulateDropdowns();
            if (IsMember)
            {
                RefreshMemberDashboard();
                RefreshBooksTab();
                RefreshMemberLoans();
                RefreshReviewsTab();
                RefreshMemberProfile();
                return;
            }
            RefreshDashboardTab();
            RefreshBooksTab();
            RefreshLoansTab();
            RefreshMembersTab();
            RefreshStaffTab();
            RaporuYenile();
            RefreshAuditHistory();
            RefreshReviewsTab();
        }

        private static readonly System.Globalization.CultureInfo Turkce = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");

        /// <summary>Tabloyu yeni veriyle doldurur; seçili kaydı (ilk sütundaki numaraya göre), sıralamayı ve kaydırma konumunu korur.</summary>
        private void SetGrid(DataGridView dgv, DataTable dt, params string[] gizliSutunlar)
        {
            if (dgv == null) return;
            string ilkSutun = dgv.Columns.Count > 0 ? dgv.Columns[0].Name : null;
            object anahtar = ilkSutun != null ? dgv.CurrentRow?.Cells[0].Value : null;
            int ust = dgv.FirstDisplayedScrollingRowIndex;
            dt.Locale = Turkce;
            if (dgv.SortedColumn != null && dt.Columns.Contains(dgv.SortedColumn.Name))
                dt.DefaultView.Sort = $"[{dgv.SortedColumn.Name}] {(dgv.SortOrder == SortOrder.Descending ? "DESC" : "ASC")}";

            bool onceki = _tabloYukleniyor;
            _tabloYukleniyor = true;
            try
            {
                dgv.DataSource = dt;
                foreach (var g in gizliSutunlar) if (dgv.Columns.Contains(g)) dgv.Columns[g].Visible = false;
                AutoFitColumns(dgv);
                if (anahtar != null && dgv.Columns.Count > 0 && dgv.Columns[0].Name == ilkSutun)
                {
                    var satir = dgv.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => Equals(r.Cells[0].Value, anahtar));
                    if (satir != null)
                    {
                        dgv.CurrentCell = satir.Cells.Cast<DataGridViewCell>().First(c => c.OwningColumn.Visible);
                        if (ust > 0 && ust < dgv.Rows.Count) try { dgv.FirstDisplayedScrollingRowIndex = ust; } catch (InvalidOperationException) { }
                    }
                }
            }
            finally { _tabloYukleniyor = onceki; }
        }

        /// <summary>Seçili satırın ilk sütunundaki kayıt numarası; satır yoksa 0.</summary>
        private static int SeciliNo(DataGridView dgv) =>
            dgv?.CurrentRow != null && int.TryParse(dgv.CurrentRow.Cells[0].Value?.ToString(), out int no) ? no : 0;

        /// <summary>Filtre kutusunu yeniden kurar; seçili filtre hâlâ varsa korunur.</summary>
        private void FiltreDoldur(ComboBox cmb, string tumu, IEnumerable<string> ogeler)
        {
            if (cmb == null) return;
            string prev = cmb.SelectedItem?.ToString();
            _comboYukleniyor = true;
            cmb.BeginUpdate();
            cmb.Items.Clear();
            cmb.Items.Add(tumu);
            cmb.Items.AddRange(ogeler.ToArray<object>());
            cmb.EndUpdate();
            cmb.SelectedIndex = prev == null ? 0 : Math.Max(0, cmb.Items.IndexOf(prev));
            _comboYukleniyor = false;
        }

        private void PopulateDropdowns()
        {
            var katTable = _db.Db.Tables["kategoriler"];
            var subeTable = _db.Db.Tables["kutuphane_subeleri"];
            FiltreDoldur(_cmbFiltreKategori, "Tüm Kategoriler", T("kategoriler").Select(r => r["kategori_adi"].ToString()));
            FiltreDoldur(_cmbFiltreSube, "Tüm Şubeler", T("kutuphane_subeleri").Select(r => r["sube_adi"].ToString()));
            FiltreDoldur(_cmbYorumFiltreKitap, "Tüm Kitaplar", T("kitaplar").Select(r => r["kitap_adi"].ToString()));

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

            // Kopya bağlanır: kayıtlar sunucudan yeniden okunurken formdaki seçim ilk satıra kaymaz
            BindCombo(_cmbKitapKategori, katTable.Copy(), "kategori_adi", "kategori_id");
            BindCombo(_cmbKitapYayinevi, _db.Db.Tables["yayinevleri"].Copy(), "yayinevi_adi", "yayinevi_id");
            BindCombo(_cmbKitapSube, subeTable.Copy(), "sube_adi", "sube_id");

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
            int kitapId = SelectedId(_cmbOduncKitap);
            string engel = kitapId > 0 ? _db.CheckLoanEligibility(uyeId, kitapId) : _db.UyeOduncEngeli(uyeId);
            _lblOduncKural.Text =
                $"Üyelik: {kural.Tip} · Limit {ToInt(ur["aktif_odunc_sayisi"])}/{kural.MaxOdunc} kitap · Süre {kural.SureGun} gün" +
                (engel != null ? $"\n⚠ {engel}"
                    : kitapId > 0 && SelectedId(_cmbOduncKopya) == 0 ? "\n⚠ Rafta nüsha yok; üye için rezervasyon oluşturabilirsiniz"
                    : "\n✔ Üyenin bu kitabı almasına engel yok") +
                $"\nİşlemi yapan görevli: {U?.AdSoyad}";
        }

        private void RefreshDashboardTab()
        {
            if (_kpiKitap == null) return;
            int topKitap = T("kitaplar").Count();
            // Kayıp nüshalar envanterden düşülür; böylece kart ile şube toplamları aynı sayıyı gösterir
            int kayip = T("kitap_kopyalari").Count(r => r["kopya_durumu"].ToString() == "Kayıp");
            int topNusha = T("kitap_kopyalari").Count() - kayip;
            int raftaNusha = T("kitap_kopyalari").Count(r => r["kopya_durumu"].ToString() == "Rafta");
            var aktifKul = new HashSet<int>(T("kullanicilar").Where(r => r["aktif_mi"] == DBNull.Value || Convert.ToBoolean(r["aktif_mi"])).Select(r => ToInt(r["kullanici_id"])));
            int aktifUye = T("uyeler").Count(r => aktifKul.Contains(ToInt(r["kullanici_id"])));
            int aktifOdunc = T("odunc_islemleri").Count(r => r["odunc_durumu"].ToString() != "İade Edildi");
            int geciken = T("odunc_islemleri").Count(r => r["odunc_durumu"].ToString() == "Gecikmiş");
            decimal topCeza = T("cezalar").Where(r => !Convert.ToBoolean(r["odeme_durumu"])).Sum(r => Convert.ToDecimal(r["toplam_ceza_tutari"]));
            int bekleyenRez = T("rezervasyonlar").Count(r => r["rezervasyon_durumu"].ToString() == "Beklemede");

            _kpiKitap.Text = $"{topKitap} Kitap ({topNusha} Nüsha)";
            if (_kpiKitap.Parent?.Controls["kpiAlt"] is Label kpiKitapAlt)
                kpiKitapAlt.Text = kayip > 0 ? $"{kayip} kayıp nüsha hariç" : "Katalog ve nüsha sayısı";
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
            SetGrid(_dgvDashSubeler, dtSube);

            SetGrid(_dgvDashOdunc, BuildCleanLoanTable("", "Tümü"));
            SetGrid(_dgvDashLogs, BuildCleanAuditTable(8));
        }

        private void RefreshBooksTab()
        {
            if (_dgvKitaplar == null) return;
            string q = _txtKitapAra?.Text;
            var katFilter = _cmbFiltreKategori?.SelectedIndex > 0 ? KategoriVeAltlari(_cmbFiltreKategori.SelectedItem.ToString()) : null;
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
                var yazarAdlari = _db.GetBookAuthorIds(kid).Select(y => yazMap.GetValueOrDefault(y, "")).ToList();
                string yazarStr = yazarAdlari.Count > 0 ? string.Join(", ", yazarAdlari) : "-";

                if (katFilter != null && !katFilter.Contains(ToInt(kr["kategori_id"]))) continue;
                if (!string.IsNullOrEmpty(subeFilter) && subeAdi != subeFilter) continue;
                if (!AramaMetni.Eslesir(q, kr["kitap_adi"].ToString(), yazarStr) && !AramaMetni.IsbnEslesir(q, kr["isbn"].ToString())) continue;

                string puan = puanlar.TryGetValue(kid, out var p) ? $"⭐ {p.Ortalama:F1} ({p.Adet})" : "-";
                dt.Rows.Add(kid, kr["isbn"], kr["kitap_adi"], yazarStr, katAdi, yayAdi, subeAdi, kr["basim_yili"], kr["sayfa_sayisi"], kr["toplam_adet"], kr["mevcut_adet"], puan);
            }

            // Okuyucu için sadeleştirilmiş katalog görünümü
            SetGrid(_dgvKitaplar, dt, IsMember ? new[] { "ISBN", "Yayınevi", "Sayfa" } : Array.Empty<string>());
            LoadSelectedBook(formuYenile: _tamYenileme);
        }

        /// <summary>Kategori ve altındaki tüm alt kategoriler: "Edebiyat" seçildiğinde alt kategorilerdeki kitaplar da listelenir.</summary>
        private HashSet<int> KategoriVeAltlari(string kategoriAdi)
        {
            var sonuc = new HashSet<int>(T("kategoriler").Where(k => k["kategori_adi"].ToString() == kategoriAdi).Select(k => ToInt(k["kategori_id"])));
            int onceki;
            do
            {
                onceki = sonuc.Count;
                sonuc.UnionWith(T("kategoriler").Where(k => sonuc.Contains(ToInt(k["ust_kategori_id"]))).Select(k => ToInt(k["kategori_id"])).ToList());
            } while (sonuc.Count > onceki);
            return sonuc;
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
            SetGrid(_dgvKopyalar, dt);
        }

        private void UpdateMemberBookDetail()
        {
            if (_lblKitapDetay == null) return;
            var kr = T("kitaplar").FirstOrDefault(r => ToInt(r["kitap_id"]) == _seciliKitapId);
            if (kr == null)
            {
                _lblKitapDetay.Text = _dgvKitaplar.Rows.Count == 0 ? "Aramanıza uygun kitap bulunamadı." : "Listeden bir kitap seçin.";
                _btnRezervasyon.Enabled = false;
                return;
            }

            int uyeId = U.UyeId.Value;
            int rafta = ToInt(kr["mevcut_adet"]);
            var yazar = YazarAdlari(_db.GetBookAuthorIds(_seciliKitapId));
            var sube = T("kutuphane_subeleri").FirstOrDefault(s => ToInt(s["sube_id"]) == ToInt(kr["sube_id"]))?["sube_adi"];
            var puanlar = _db.GetBookRatings();
            string puan = puanlar.TryGetValue(_seciliKitapId, out var p) ? $"⭐ {p.Ortalama:F1} / 5  ({p.Adet} yorum)" : "Henüz yorum yok";

            var enYakinDonus = T("odunc_islemleri")
                .Where(o => ToInt(o["kitap_id"]) == _seciliKitapId && o["odunc_durumu"].ToString() != "İade Edildi")
                .Select(o => Convert.ToDateTime(o["son_iade_tarihi"])).OrderBy(d => d).FirstOrDefault();
            int bekleyen = T("rezervasyonlar").Count(r => ToInt(r["kitap_id"]) == _seciliKitapId && r["rezervasyon_durumu"].ToString() == "Beklemede");
            bool bendeMi = T("odunc_islemleri").Any(o => ToInt(o["kitap_id"]) == _seciliKitapId && ToInt(o["uye_id"]) == uyeId && o["odunc_durumu"].ToString() != "İade Edildi");
            var benimRez = T("rezervasyonlar").FirstOrDefault(r => ToInt(r["kitap_id"]) == _seciliKitapId && ToInt(r["uye_id"]) == uyeId && r["rezervasyon_durumu"].ToString() == "Beklemede");

            int serbest = rafta - _db.AyrilanNushaSayisi(_seciliKitapId);
            var nushalar = T("kitap_kopyalari").Where(r => ToInt(r["kitap_id"]) == _seciliKitapId).Select(r => r["kopya_durumu"].ToString()).ToList();
            string siraNotu = $"\nSırada bekleyen: {bekleyen} kişi — rezervasyon yapabilirsiniz.";
            string durum;
            if (bendeMi) durum = "📗 Bu kitap şu an sizde.";
            else if (benimRez != null && benimRez["gecerlilik_bitis_tarihi"] != DBNull.Value)
                durum = $"🎉 Bu kitap adınıza ayrıldı. {Tarih(benimRez["gecerlilik_bitis_tarihi"])} tarihine kadar kütüphaneden teslim alabilirsiniz.";
            else if (benimRez != null)
                durum = $"⏳ Rezervasyon sıranız: {_db.GetReservationQueuePosition(ToInt(benimRez["rezervasyon_id"]))}. sıra" +
                        (_db.UyeOduncEngeli(uyeId) != null ? "\n⚠ Ceza borcu, geciken kitap veya dolu limit nedeniyle şu anda kitap alamazsınız; bu durum giderilene kadar kitap sizden sonraki üyeye ayrılır." : "");
            else if (serbest > 0) durum = $"✅ Rafta {serbest} nüsha var — kütüphaneye gelerek ödünç alabilirsiniz.";
            else if (rafta > 0) durum = "🔖 Raftaki nüsha sıradaki üyeye ayrıldı." + siraNotu;
            else if (nushalar.Contains("Ödünçte"))
                durum = (enYakinDonus < DateTime.Today ? $"⛔ Tüm nüshalar ödünçte. Beklenen iade tarihi geçti: {enYakinDonus:dd.MM.yyyy}" : $"⛔ Tüm nüshalar ödünçte. En erken dönüş: {enYakinDonus:dd.MM.yyyy}") + siraNotu;
            else if (nushalar.Contains("Bakımda")) durum = "🔧 Kitabın nüshaları şu anda bakımda." + siraNotu;
            else durum = "🚫 Kütüphanede bu kitabın kullanılabilir nüshası yok; bu nedenle rezervasyon yapılamaz.";
            _btnRezervasyon.Enabled = !bendeMi && benimRez == null && serbest <= 0 && nushalar.Any(n => n != "Kayıp");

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

            foreach (DataRow or in T("odunc_islemleri").OrderByDescending(r => ToInt(r["odunc_id"])))
            {
                string durum = or["odunc_durumu"].ToString();
                if (!string.IsNullOrEmpty(statusFilter) && statusFilter != "Tümü" && durum != statusFilter) continue;

                string uyeStr = uyeMap.GetValueOrDefault(ToInt(or["uye_id"]), "");
                string kitStr = kitMap.GetValueOrDefault(ToInt(or["kitap_id"]), "");
                string perStr = perMap.GetValueOrDefault(ToInt(or["teslim_eden_personel_id"]), "");
                if (!AramaMetni.Eslesir(search, uyeStr, kitStr)) continue;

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
            SetGrid(_dgvOdunc, BuildCleanLoanTable(_txtOduncAra?.Text ?? "", _cmbOduncDurumFiltre?.SelectedItem?.ToString() ?? "Tümü"));
            SetGrid(_dgvCezalar, BuildFineTable(null));
            SelectReturnCondition();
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
            string q = _txtUyeAra?.Text;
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
                if (!AramaMetni.Eslesir(q, adSoyad, tc, uNo, kr["kullanici_adi"].ToString(), kr["telefon"].ToString())) continue;

                bool aktif = kr["aktif_mi"] == DBNull.Value || Convert.ToBoolean(kr["aktif_mi"]);
                var kural = _db.GetUyelikKurali(ur["uyelik_tipi"].ToString());
                dt.Rows.Add(ur["uye_id"], uNo, adSoyad, kr["kullanici_adi"], tc, kr["telefon"], kr["eposta"], ur["uyelik_tipi"],
                    $"{ToInt(ur["aktif_odunc_sayisi"])} / {kural.MaxOdunc}", $"{Convert.ToDecimal(ur["toplam_ceza_borcu"]):N2} TL",
                    aktif ? "Aktif" : "Pasif");
            }
            SetGrid(_dgvUyeler, dt);
            LoadSelectedMember(formuYenile: _tamYenileme);

            SetGrid(_dgvRezervasyonlar, BuildReservationTable(null));
        }

        private DataTable BuildReservationTable(int? sadeceUyeId)
        {
            var dtRez = new DataTable();
            dtRez.Columns.Add("Talep No", typeof(int));
            if (sadeceUyeId == null) dtRez.Columns.Add("Üye Adı Soyadı", typeof(string));
            dtRez.Columns.Add("Kitap Adı", typeof(string));
            dtRez.Columns.Add("Talep Tarihi", typeof(string));
            dtRez.Columns.Add("Teslim Alma", typeof(string));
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
                bool ayrildi = rr["gecerlilik_bitis_tarihi"] != DBNull.Value;
                row.Add(rr["rezervasyon_durumu"].ToString() == "Beklemede"
                    ? (ayrildi ? $"Ayrıldı, son gün {Tarih(rr["gecerlilik_bitis_tarihi"])}" : "Sırası bekleniyor")
                    : Tarih(rr["gecerlilik_bitis_tarihi"]));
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
            SetGrid(_dgvPersoneller, dt);
            LoadSelectedStaff(formuYenile: _tamYenileme);

            var dtKat = new DataTable();
            dtKat.Columns.Add("No", typeof(int));
            dtKat.Columns.Add("Kategori Adı", typeof(string));
            dtKat.Columns.Add("Raf Kodu", typeof(string));
            dtKat.Columns.Add("Açıklama", typeof(string));
            foreach (DataRow kr in T("kategoriler"))
                dtKat.Rows.Add(kr["kategori_id"], kr["kategori_adi"], kr["raf_kodu"], kr["aciklama"]);
            SetGrid(_dgvKategoriler, dtKat);

            var dtYaz = new DataTable();
            dtYaz.Columns.Add("No", typeof(int));
            dtYaz.Columns.Add("Yazar Adı Soyadı", typeof(string));
            dtYaz.Columns.Add("Ülke", typeof(string));
            dtYaz.Columns.Add("Doğum Yılı", typeof(string));
            foreach (DataRow yr in T("yazarlar"))
                dtYaz.Rows.Add(yr["yazar_id"], $"{yr["yazar_ad"]} {yr["yazar_soyad"]}", yr["ulke"], yr["dogum_yili"] == DBNull.Value ? "-" : yr["dogum_yili"].ToString());
            SetGrid(_dgvYazarlar, dtYaz);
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
                int kidem = Math.Max(0, PgDatabaseService.YasHesapla(giris)); // tamamlanan tam yıl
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
                dt.Rows.Add(lr["log_id"], kul, KayitMetinleri.Islem(lr["islem_tipi"]), KayitMetinleri.Bolum(lr["ilgili_tablo"]), KayitMetinleri.Aciklama(lr["aciklama"]), Tarih(lr["islem_zamani"], "dd.MM.yyyy HH:mm"));
            }
            return dt;
        }

        private void RefreshAuditHistory()
        {
            if (_dgvIslemGecmisi == null) return;
            SetGrid(_dgvIslemGecmisi, BuildCleanAuditTable(100));
        }

        private void ShowReport(int repNo)
        {
            _aktifRapor = repNo;
            _aktifTablo = -1;
            if (_cmbTabloSecici != null) _cmbTabloSecici.SelectedIndex = -1;
            RaporuYenile();
        }

        private static readonly string[] HamTablolar =
        {
            "kitaplar", "kitap_kopyalari", "kitap_yazarlari", "yazarlar", "yayinevleri",
            "kategoriler", "odunc_islemleri", "cezalar", "rezervasyonlar",
            "uyeler", "personeller", "kutuphane_subeleri", "kullanicilar", "roller", "sistem_loglari", "kitap_yorumlari",
            "yorum_oylari", "uyelik_tipleri", "yorum_engelleri"
        };

        /// <summary>Seçili raporu (veya ham tabloyu) yeniler. Rapor sorgusu yalnızca rapor sayfası açıkken çalıştırılır.</summary>
        private void RaporuYenile()
        {
            if (_dgvRaporSonuc == null || _activePageIndex != _raporSayfasi) return;
            if (_aktifTablo >= 0)
            {
                var ham = _db.GetTableForDisplay(HamTablolar[_aktifTablo]);
                _lblAktifRaporBaslik.Text = $"📊  Ham Tablo Görünümü: {HamTablolar[_aktifTablo]} ({ham.Rows.Count} kayıt)";
                SetGrid(_dgvRaporSonuc, ham);
                return;
            }
            Cursor = Cursors.WaitCursor;
            var (baslik, tablo) = _db.GetReport(_aktifRapor);
            Cursor = Cursors.Default;
            _lblAktifRaporBaslik.Text = $"📊  Rapor {_aktifRapor}: {baslik} ({tablo.Rows.Count} kayıt)";
            SetGrid(_dgvRaporSonuc, tablo);
        }

        private void CmbTabloSecici_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!IsAdmin) return;
            int idx = _cmbTabloSecici.SelectedIndex;
            if (idx < 0 || idx >= HamTablolar.Length) return;
            _aktifTablo = idx;
            RaporuYenile();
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
            SetGrid(_dgvMyActiveLoans, dt);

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
                dtTop.Rows.Add(kr["kitap_adi"], $"⭐ {kv.Value.Ortalama:F1}", kv.Value.Adet, RafDurumu(kr));
            }
            SetGrid(_dgvTopBooks, dtTop);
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
                    UzatmaDurumu(o, uyeId), o["odunc_durumu"].ToString());
            }
            SetGrid(_dgvMyLoans, dt);
            SetGrid(_dgvMyFines, BuildFineTable(uyeId));
            SetGrid(_dgvMyRez, BuildReservationTable(uyeId));
        }

        /// <summary>Ödüncün uzatılıp uzatılamayacağını, uzatılamıyorsa sebebini kısaca yazar.</summary>
        private string UzatmaDurumu(DataRow o, int uyeId)
        {
            if (ToInt(o["uzatma_sayisi"]) > 0) return "Uzatıldı";
            if (o["odunc_durumu"].ToString() == "İade Edildi") return "-";
            string engel = _db.UzatmaEngeli(ToInt(o["odunc_id"]), uyeId);
            return engel == null ? "Uzatılabilir"
                : engel.Contains("geçmiş") ? "Uzatılamaz (gecikmiş)"
                : engel.Contains("bekleyen") ? "Uzatılamaz (sırada üye var)" : "Uzatılamaz (ceza borcu)";
        }

        private string RafDurumu(DataRow kitap)
        {
            int rafta = ToInt(kitap["mevcut_adet"]), serbest = rafta - _db.AyrilanNushaSayisi(ToInt(kitap["kitap_id"]));
            return serbest > 0 ? $"Var ({serbest})" : rafta > 0 ? "Ayrıldı" : "Yok";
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
            string q = _txtYorumAra?.Text;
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
                if (!AramaMetni.Eslesir(q, kitapAdi, uyeAdi, metin)) continue;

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

            SetGrid(_dgvYorumlar, dt);
            UpdateReviewDetail();

            RefreshBannedMembersList();

            double ort = sayac > 0 ? (double)toplamPuan / sayac : 0.0;
            if (_lblYorumIstatistik != null)
                _lblYorumIstatistik.Text = sayac > 0 ? $"⭐ Ortalama Puan: {ort:F1} / 5.0  ({sayac} Yorum)" : "Henüz yorum yok";
        }

        private string YorumIpucu => IsMember
                    ? "Tablodan bir yorum seçerek tamamını okuyabilir, başka okuyucuların yorumlarını beğenebilir veya beğenmeyebilirsiniz. Aynı butona tekrar basmak oyunuzu geri alır."
                    : "Tablodan bir yorum seçerek tamamını okuyabilirsiniz. Kurallara aykırı (hakaret, reklam, spoiler vb.) yorumları kaldırabilir, yorumu yazan üyeyi yorum bölümünden geçici veya kalıcı olarak engelleyebilirsiniz.";

        private void DgvYorumlar_SelectionChanged(object sender, EventArgs e) { if (!_tabloYukleniyor) UpdateReviewDetail(); }

        private void UpdateReviewDetail()
        {
            if (_dgvYorumlar?.CurrentRow == null || !int.TryParse(_dgvYorumlar.CurrentRow.Cells["Yorum No"].Value?.ToString(), out int yid))
            {
                _seciliYorumId = 0;
                _lblSeciliYorumBaslik.Text = "Seçili Yorum:";
                _lblSeciliYorumDetay.Text = YorumIpucu;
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
            SetGrid(_dgvEngelliler, dt);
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
            using var dlg = new ThemedDialog("Yorum Bölümünden Engelle", 460, 400);
            int y = 18;
            dlg.Etiket($"Engellenecek üye: {ad}", 20, y, kalin: true).Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
            y += 32;
            if (mevcut != null)
            {
                dlg.Etiket("Bu üyenin yürürlükte bir engeli var; yeni engel eskisinin yerine geçer.\n" + mevcut, 20, y, tag: "uyari", boyut: new Size(420, 52));
                y += 58;
            }

            var rbGecici = new RadioButton { Text = "⏳  Geçici engel — süre:", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Location = new Point(20, y), AutoSize = true, Checked = true };
            var cmbSure = new ThemedComboBox { Location = new Point(230, y - 2), Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
            int[] sureler = { 1, 3, 7, 15, 30, 90, 180, 365 };
            foreach (int g in sureler) cmbSure.Items.Add($"{g} gün");
            cmbSure.SelectedIndex = 2;
            y += 34;
            var rbKalici = new RadioButton { Text = "⛔  Kalıcı engel (bir görevli kaldırana kadar)", Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), Location = new Point(20, y), AutoSize = true };
            rbGecici.CheckedChanged += (s, e) => cmbSure.Enabled = rbGecici.Checked;
            y += 38;

            dlg.Etiket("Engel sebebi (üyeye gösterilir):", 20, y, kalin: true);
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
            dlg.Etiket("Engelli üye yorumları okuyabilir; ancak yorum yazamaz, yorumunu düzenleyemez ve oy kullanamaz. Mevcut yorumları yerinde kalır.", 20, y, tag: "muted", boyut: new Size(420, 38));
            y += 46;

            dlg.Dugme("Engeli Uygula", 220, y, 140, Color.FromArgb(220, 38, 38), () =>
            {
                int? gun = rbGecici.Checked ? sureler[Math.Max(0, cmbSure.SelectedIndex)] : (int?)null;
                if (gun == null && MessageBox.Show(dlg, $"{ad} yorum bölümünden KALICI olarak engellenecek. Emin misiniz?", "Kalıcı Engel",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    return;
                var res = _db.BanFromReviews(uyeId, gun, txtSebep.Text);
                MessageBox.Show(dlg, res.Message, "Yorum Engeli", MessageBoxButtons.OK, res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                if (res.Success) dlg.DialogResult = DialogResult.OK;
            });
            dlg.CancelButton = dlg.Dugme("Vazgeç", 366, y, 74, null, () => dlg.DialogResult = DialogResult.Cancel);
            dlg.Controls.AddRange(new Control[] { rbGecici, cmbSure, rbKalici, txtSebep });
            dlg.ClientSize = new Size(460, y + 52);
            if (dlg.Goster(this) == DialogResult.OK) RefreshAllViews();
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
        private void DgvKitaplar_SelectionChanged(object sender, EventArgs e) { if (!_tabloYukleniyor) LoadSelectedBook(); }

        private string YazarAdlari(IEnumerable<int> idler)
        {
            var yazMap = T("yazarlar").ToDictionary(r => ToInt(r["yazar_id"]), r => $"{r["yazar_ad"]} {r["yazar_soyad"]}");
            return string.Join(", ", idler.Select(i => yazMap.GetValueOrDefault(i, "")).Where(a => a.Length > 0));
        }

        /// <summary>Seçili kitabın nüshalarını ve form alanlarını yükler. Arama sonucu boşsa seçim de kalkar; seçim değişmediyse
        /// (yalnızca filtre değiştiyse) formdaki kaydedilmemiş yazılar korunur.</summary>
        private void LoadSelectedBook(bool formuYenile = false)
        {
            int kid = SeciliNo(_dgvKitaplar);
            bool ayniKitap = kid == _seciliKitapId;
            _seciliKitapId = kid;
            RefreshSelectedBookCopies(kid);
            if (IsMember) { UpdateMemberBookDetail(); return; }
            if (kid == 0 || (ayniKitap && !formuYenile)) return;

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
            _kitapYazarIds = _db.GetBookAuthorIds(kid);
            _txtKitapYazarlar.Text = YazarAdlari(_kitapYazarIds);

            var ilkNusha = T("kitap_kopyalari").FirstOrDefault(r => ToInt(r["kitap_id"]) == kid);
            if (ilkNusha != null) _txtRafKonumu.Text = ilkNusha["raf_konumu"].ToString();
        }

        private void BtnYazarSec_Click()
        {
            using var dlg = new YazarSecForm(T("yazarlar").Select(r => (ToInt(r["yazar_id"]), $"{r["yazar_ad"]} {r["yazar_soyad"]}")).OrderBy(y => y.Item2, StringComparer.Create(Turkce, true)), _kitapYazarIds);
            if (dlg.Goster(this) != DialogResult.OK) return;
            _kitapYazarIds = dlg.SeciliIdler;
            _txtKitapYazarlar.Text = YazarAdlari(_kitapYazarIds);
        }

        private void BtnKitapEkle_Click()
        {
            if (!int.TryParse(_txtBasimYili.Text, out int yil) || !int.TryParse(_txtSayfaSayisi.Text, out int sayfa) || !int.TryParse(_txtKopyaAdet.Text, out int adet))
            {
                MessageBox.Show(this, "Basım yılı, sayfa sayısı ve nüsha adedi sayı olmalıdır.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            ShowResult(_db.AddBook(_txtIsbn.Text, _txtKitapAdi.Text, SelectedId(_cmbKitapKategori), SelectedId(_cmbKitapYayinevi), SelectedId(_cmbKitapSube),
                yil, sayfa, _txtDil.Text, _kitapYazarIds, adet, _txtRafKonumu.Text), "Kitap Ekleme");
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
                SelectedId(_cmbKitapSube), yil, sayfa, _txtDil.Text, _kitapYazarIds), "Kitap Güncelleme");
        }

        private void BtnKitapSil_Click()
        {
            if (_seciliKitapId == 0) return;
            if (!Confirm($"'{_txtKitapAdi.Text}' kitabı ve tüm nüshaları katalogdan silinecek. Emin misiniz?", "Kitap Silme")) return;
            ShowResult(_db.DeleteBook(_seciliKitapId), "Kitap Silme");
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
            if (!Confirm($"{_cmbOduncUye.Text} üyesine\n'{KitapAdMap().GetValueOrDefault(kitapId)}' kitabının {kopyaNo} numaralı nüshası ödünç verilecek.\n\nOnaylıyor musunuz?", "Kitap Ödünç Verme")) return;
            ShowResult(_db.CallSpKitapOduncVer(uyeId, kitapId, kopyaNo, U.PersonelId.Value), "Kitap Ödünç Verme");
        }

        /// <summary>İade kondisyonunu, seçili ödüncün nüshasında kayıtlı olan kondisyonla başlatır; görevli yalnızca değiştiyse düzeltir.</summary>
        private void SelectReturnCondition()
        {
            int oduncId = SeciliNo(_dgvOdunc);
            var o = T("odunc_islemleri").FirstOrDefault(r => ToInt(r["odunc_id"]) == oduncId);
            if (o == null) return;
            var nusha = T("kitap_kopyalari").FirstOrDefault(k => ToInt(k["kitap_id"]) == ToInt(o["kitap_id"]) && ToInt(k["kopya_no"]) == ToInt(o["kopya_no"]));
            if (nusha != null) _cmbIadeKondisyon.SelectedItem = nusha["kondisyon_durumu"].ToString();
        }

        private void BtnSpIadeAl_Click()
        {
            if (_dgvOdunc?.CurrentRow == null)
            {
                MessageBox.Show(this, "Lütfen listeden iade alınacak ödünç kaydını seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (U.PersonelId == null) { MessageBox.Show(this, "Bu işlem yalnızca personel kaydı olan hesaplarla yapılabilir.", "Yetki", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            var secili = _dgvOdunc.CurrentRow.Cells;
            int oduncId = ToInt(secili["İşlem No"].Value);
            if (secili["Durum"].Value?.ToString() == "İade Edildi")
            {
                MessageBox.Show(this, "Seçili kitap zaten iade alınmış. Lütfen ödünçte veya gecikmiş durumdaki bir kaydı seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var sonIade = Convert.ToDateTime(T("odunc_islemleri").First(r => ToInt(r["odunc_id"]) == oduncId)["son_iade_tarihi"]);
            int gecikme = Math.Max(0, (DateTime.Today - sonIade.Date).Days);
            if (!Confirm($"Üye: {secili["Üye Adı Soyadı"].Value}\nKitap: {secili["Kitap Adı"].Value} (nüsha {secili["Nüsha No"].Value})\nTeslim kondisyonu: {_cmbIadeKondisyon.SelectedItem}" +
                         (gecikme > 0 ? $"\n\n⚠ {gecikme} gün gecikmiş; {gecikme * PgDatabaseService.GunlukCezaTutari:N2} TL ceza oluşacak." : "") + "\n\nKitap iade alınsın mı?", "Kitap İade Alma")) return;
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

        private void DgvUyeler_SelectionChanged(object sender, EventArgs e) { if (!_tabloYukleniyor) LoadSelectedMember(); }

        private void LoadSelectedMember(bool formuYenile = false)
        {
            int uid = SeciliNo(_dgvUyeler);
            bool ayni = uid == _seciliUyeId;
            _seciliUyeId = uid;
            if (ayni && !formuYenile) return;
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

        /// <summary>Kullanıcı adı ve TC kimlik numarası hesabın kimliğidir, güncellemeyle değişmez. Formda değiştirildiyse
        /// kayıtlı değer geri yazılır ve görevli bilgilendirilir.</summary>
        private bool KimlikAlanlariUygun(TextBox txtKullaniciAdi, TextBox txtTc, int kullaniciId)
        {
            var k = T("kullanicilar").FirstOrDefault(r => ToInt(r["kullanici_id"]) == kullaniciId);
            if (k == null || (txtKullaniciAdi.Text.Trim() == k["kullanici_adi"].ToString() && txtTc.Text.Trim() == k["tc_kimlik_no"].ToString())) return true;
            txtKullaniciAdi.Text = k["kullanici_adi"].ToString();
            txtTc.Text = k["tc_kimlik_no"].ToString();
            MessageBox.Show(this, "Kullanıcı adı ve TC kimlik numarası kayıttan sonra değiştirilemez; bu alanlar eski değerlerine döndürüldü.\n\n" +
                "Diğer değişikliklerinizi kaydetmek için 'Güncelle' düğmesine yeniden basın. Yeni bir kişi kaydetmek istiyorsanız ekleme düğmesini kullanın.",
                "Değiştirilemeyen Alan", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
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
            if (!KimlikAlanlariUygun(_txtUyeKulAdi, _txtUyeTc, UyeKullaniciId(_seciliUyeId))) return;
            ShowResult(_db.UpdateMember(_seciliUyeId, _txtUyeAd.Text, _txtUyeSoyad.Text, _txtUyeTel.Text, _txtUyeEposta.Text, _txtUyeIl.Text,
                _txtUyeIlce.Text, _txtUyeAdres.Text, _cmbUyeTipi.SelectedItem?.ToString() ?? "Standart", _dtpUyeDogum.Value.Date), "Üye Güncelleme");
        }

        private void BtnUyeSil_Click()
        {
            if (_seciliUyeId == 0) { MessageBox.Show(this, "Lütfen listeden bir üye seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!Confirm($"{_txtUyeAd.Text} {_txtUyeSoyad.Text} adlı üyenin üyeliği sonlandırılacak.\n\nÖdünç geçmişi olan üyelerin kaydı silinmez, hesabı pasife alınır (geçmiş kayıtların bütünlüğü için).\nDevam edilsin mi?", "Üyeliği Sonlandır")) return;
            ShowResult(_db.DeleteMember(_seciliUyeId), "Üyeliği Sonlandır");
        }

        private void BtnUyeAktifPasif_Click()
        {
            var ur = T("uyeler").FirstOrDefault(r => ToInt(r["uye_id"]) == _seciliUyeId);
            if (ur == null) { MessageBox.Show(this, "Lütfen listeden bir üye seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            ToggleAccountWithConfirm(ToInt(ur["kullanici_id"]));
        }

        private int UyeKullaniciId(int uyeId) => ToInt(T("uyeler").FirstOrDefault(r => ToInt(r["uye_id"]) == uyeId)?["kullanici_id"]);
        private int PersonelKullaniciId(int personelId) => ToInt(T("personeller").FirstOrDefault(r => ToInt(r["personel_id"]) == personelId)?["kullanici_id"]);

        private void ToggleAccountWithConfirm(int kullaniciId)
        {
            var k = T("kullanicilar").First(r => ToInt(r["kullanici_id"]) == kullaniciId);
            string soru = Convert.ToBoolean(k["aktif_mi"])
                ? $"{k["ad"]} {k["soyad"]} hesabı PASİF yapılacak; bu hesapla giriş yapılamaz ve varsa bekleyen rezervasyonları iptal edilir."
                : $"{k["ad"]} {k["soyad"]} hesabı yeniden AKTİF yapılacak.";
            if (Confirm(soru + "\n\nDevam edilsin mi?", "Hesap Durumu")) ShowResult(_db.ToggleUserActive(kullaniciId), "Hesap Durumu");
        }

        private void ResetPasswordWithConfirm(int kullaniciId)
        {
            var k = T("kullanicilar").First(r => ToInt(r["kullanici_id"]) == kullaniciId);
            if (Confirm($"{k["ad"]} {k["soyad"]} ({k["kullanici_adi"]}) için geçici şifre oluşturulacak ve eski şifre geçersiz olacak.\n\nDevam edilsin mi?", "Şifre Sıfırlama"))
                ShowResult(_db.ResetPassword(kullaniciId), "Şifre Sıfırlama");
        }

        private void BtnUyeSifreSifirla_Click()
        {
            if (_seciliUyeId == 0) { MessageBox.Show(this, "Lütfen listeden bir üye seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            ResetPasswordWithConfirm(UyeKullaniciId(_seciliUyeId));
        }

        private void BtnPerSifreSifirla_Click()
        {
            if (_seciliPersonelId == 0) { MessageBox.Show(this, "Lütfen listeden bir personel seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            ResetPasswordWithConfirm(PersonelKullaniciId(_seciliPersonelId));
        }

        private void BtnPerAktifPasif_Click()
        {
            if (_seciliPersonelId == 0) { MessageBox.Show(this, "Lütfen listeden bir personel seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            ToggleAccountWithConfirm(PersonelKullaniciId(_seciliPersonelId));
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

        private void DgvPersoneller_SelectionChanged(object sender, EventArgs e) { if (!_tabloYukleniyor) LoadSelectedStaff(); }

        private void LoadSelectedStaff(bool formuYenile = false)
        {
            int pid = SeciliNo(_dgvPersoneller);
            bool ayni = pid == _seciliPersonelId;
            _seciliPersonelId = pid;
            if (ayni && !formuYenile) return;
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
            if (!KimlikAlanlariUygun(_txtPerKulAdi, _txtPerTc, PersonelKullaniciId(_seciliPersonelId))) return;
            ShowResult(_db.UpdateStaff(_seciliPersonelId, _txtPerAd.Text, _txtPerSoyad.Text, _txtPerEposta.Text, _txtPerTel.Text, SelectedId(_cmbPerSube), SelectedManagerId(),
                _txtPerSicil.Text, _txtPerUnvan.Text, maas, _dtpPerGiris.Value.Date), "Personel Güncelleme");
        }

        private void BtnPerSil_Click()
        {
            if (_seciliPersonelId == 0) { MessageBox.Show(this, "Lütfen listeden bir personel seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (_seciliPersonelId == U.PersonelId) { MessageBox.Show(this, "Kendi personel kaydınızı silemezsiniz.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!Confirm($"{_txtPerAd.Text} {_txtPerSoyad.Text} görevden ayrılacak. Emin misiniz?", "Görevden Ayır")) return;
            ShowResult(_db.DeleteStaff(_seciliPersonelId), "Görevden Ayır");
        }

        private void BtnSpKidemZammi_Click()
        {
            if (!Confirm("Aktif personele hizmet yılına göre yıllık kıdem zammı uygulanacak. Bu işlem yılda yalnızca bir kez yapılabilir. Devam edilsin mi?", "Kıdem Zammı")) return;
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

        private DataGridView CreateModernGrid(bool kayitli = true)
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
            dgv.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            dgv.ColumnHeadersHeight = 42;
            dgv.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            dgv.DefaultCellStyle.ForeColor = Color.FromArgb(15, 23, 42);
            dgv.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 252, 255);
            dgv.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            dgv.DefaultCellStyle.SelectionForeColor = Color.FromArgb(30, 58, 138);
            if (kayitli) _grids.Add(dgv);
            return dgv;
        }

        /// <summary>Sütun genişliklerini başlığa ve içeriğe göre ayarlar: tarih, numara ve tutar gibi kısa değerler her zaman tam görünür,
        /// uzun metinler (kitap adı, açıklama) kalan alanı paylaşır. Sığmıyorsa yatay kaydırma çubuğu çıkar.</summary>
        public static void AutoFitColumns(DataGridView dgv)
        {
            const int Bosluk = 18, OrnekSatir = 60, UzunMetin = 150;
            float o = dgv.DeviceDpi / 96f;
            var baslikFont = dgv.ColumnHeadersDefaultCellStyle.Font ?? dgv.Font;
            int Olc(string metin, Font f) => string.IsNullOrEmpty(metin) ? 0 : TextRenderer.MeasureText(metin, f, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
            // Genişlikler, otomatik doldurma kapalıyken ayarlanır; doldurma sonunda tek seferde yapılır
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            foreach (DataGridViewColumn c in dgv.Columns)
            {
                if (!c.Visible) continue;
                int baslik = c.HeaderText.Split(' ').Max(k => Olc(k, baslikFont)) + (int)((Bosluk + 14) * o); // sıralama oku payı
                int icerik = 0;
                bool metinDegil = false; // tarih, tutar veya "12 gün" gibi metinler alfabetik sıralanınca yanlış sıra verir
                for (int i = 0; i < Math.Min(dgv.Rows.Count, OrnekSatir); i++)
                {
                    string v = dgv.Rows[i].Cells[c.Index].FormattedValue?.ToString() ?? "";
                    icerik = Math.Max(icerik, Olc(v.Length > 60 ? v[..60] : v, dgv.Font));
                    metinDegil |= System.Text.RegularExpressions.Regex.IsMatch(v, @"^\d{2}\.\d{2}\.\d{4}|^-?[\d.,]+ (TL|gün|yıl)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                }
                icerik += (int)(Bosluk * o);
                int enAz = c.HeaderText is "Kitap Adı" or "Açıklama" ? 210 : UzunMetin; // en çok okunan sütunlara daha geniş yer
                c.MinimumWidth = Math.Max(5, Math.Max(baslik, Math.Min(icerik, (int)(enAz * o))));
                c.FillWeight = Math.Max(baslik, Math.Min(icerik, (int)(420 * o)));
                if (metinDegil && c.ValueType == typeof(string)) c.SortMode = DataGridViewColumnSortMode.NotSortable;
            }
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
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
            comboBox = new ThemedComboBox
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
