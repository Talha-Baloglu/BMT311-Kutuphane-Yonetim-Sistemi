using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using KutuphaneYonetimSistemi.Database;

namespace KutuphaneYonetimSistemi.Forms
{
    public class LoginForm : Form
    {
        private readonly PgDatabaseService _db;
        private TextBox _txtUsername;
        private TextBox _txtPassword;
        private Label _lblConnectionHint;
        private Panel _rightPanel;
        private RoundedCardPanel _card;
        private Label _lblWelcome;
        private Label _lblSub;
        private Label _lblUser;
        private Label _lblPass;
        private RoundedButton _btnThemeToggle;
        private RoundedButton _btnDbSettings;
        private RoundedButton _btnRegister;

        public LoginForm(PgDatabaseService db)
        {
            _db = db;
            DoubleBuffered = true;
            InitializeCleanLoginUi();
            ApplyTheme();
        }

        private void InitializeCleanLoginUi()
        {
            Text = "Kütüphane Yönetim Sistemi — Giriş";
            ClientSize = new Size(920, 580);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);

            // Sol Kurumsal Karşılama Paneli
            var leftPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = 400,
                BackColor = Color.FromArgb(15, 23, 42)
            };
            leftPanel.Paint += (s, e) =>
            {
                using var brush = new LinearGradientBrush(leftPanel.ClientRectangle,
                    Color.FromArgb(15, 23, 42), Color.FromArgb(30, 64, 175), LinearGradientMode.ForwardDiagonal);
                e.Graphics.FillRectangle(brush, leftPanel.ClientRectangle);
            };

            var lblTitle = new Label
            {
                Text = "Kütüphane\nYönetim Sistemi",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 24F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(34, 58),
                AutoSize = true,
                BackColor = Color.Transparent
            };

            var lblDesc = new Label
            {
                Text = "Kitap kataloğu, nüsha ve raf takibi, üye işlemleri,\nödünç verme, iade alma ve raporlama süreçlerini\ntek ekrandan hızlı ve kolayca yönetin.",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                ForeColor = Color.FromArgb(203, 213, 225),
                Location = new Point(36, 156),
                Size = new Size(345, 76),
                BackColor = Color.Transparent
            };

            var lblDemoHeader = new Label
            {
                Text = "DEMO HESAPLARI  (varsayılan şifre: 123456)",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(36, 250),
                AutoSize = true,
                BackColor = Color.Transparent
            };

            // Hızlı demo hesapları veritabanından okunur: her rolün gerçek kişi adı ve kullanıcı adı gösterilir
            var demoButtons = new List<Control>();
            var renkler = new Dictionary<int, Color>
            {
                [1] = Color.FromArgb(37, 99, 235),
                [2] = Color.FromArgb(13, 148, 136),
                [3] = Color.FromArgb(109, 40, 217)
            };
            var rolKisa = new Dictionary<int, string> { [1] = "Yönetici", [2] = "Görevli", [3] = "Okuyucu Üye" };
            int qy = 278;
            foreach (var hesap in _db.GetDemoAccounts())
            {
                var h = hesap;
                demoButtons.Add(CreateQuickUserButton($"👤  {h.AdSoyad}  ·  {rolKisa[h.RolId]}  ({h.KullaniciAdi})", new Point(36, qy), renkler[h.RolId], () =>
                {
                    _txtUsername.Text = h.KullaniciAdi;
                    _txtPassword.Text = "123456";
                    _txtPassword.Focus();
                }));
                qy += 48;
            }

            var lblFooter = new Label
            {
                Text = "Kütüphane Bilgi Sistemi",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(36, 520),
                AutoSize = true,
                BackColor = Color.Transparent
            };

            leftPanel.Controls.AddRange(new Control[] { lblTitle, lblDesc, lblDemoHeader, lblFooter });
            leftPanel.Controls.AddRange(demoButtons.ToArray());

            // Sağ Sade Oval Giriş Kartı
            _rightPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(245, 247, 250)
            };

            _btnThemeToggle = new RoundedButton
            {
                Text = "🌙 Karanlık Tema",
                CornerRadius = 12,
                BorderThickness = 1.2f,
                Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                Location = new Point(342, 12),
                Size = new Size(146, 32)
            };
            _btnThemeToggle.Click += (s, e) =>
            {
                ThemeState.IsDarkMode = !ThemeState.IsDarkMode;
                ApplyTheme();
            };

            _card = new RoundedCardPanel
            {
                CornerRadius = 20,
                Location = new Point(60, 52),
                Size = new Size(400, 486),
                CardFillColor = Color.White
            };

            _lblWelcome = new Label
            {
                Text = "Hoş Geldiniz",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 20F, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(36, 34),
                AutoSize = true
            };

            _lblSub = new Label
            {
                Text = "Devam etmek için kullanıcı bilgilerinizle giriş yapın.",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(38, 76),
                AutoSize = true
            };

            _lblUser = new Label
            {
                Text = "Kullanıcı Adı",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(38, 126),
                AutoSize = true
            };

            _txtUsername = new TextBox
            {
                Font = new Font("Segoe UI", 11.5F),
                Location = new Point(38, 150),
                Width = 324
            };

            _lblPass = new Label
            {
                Text = "Şifre",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(38, 200),
                AutoSize = true
            };

            _txtPassword = new TextBox
            {
                Font = new Font("Segoe UI", 11.5F),
                Location = new Point(38, 224),
                Width = 324,
                UseSystemPasswordChar = true
            };

            var btnLogin = new RoundedButton
            {
                Text = "Giriş Yap",
                CornerRadius = 12,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Location = new Point(38, 284),
                Size = new Size(324, 44)
            };
            btnLogin.Click += BtnLogin_Click;

            _btnRegister = new RoundedButton
            {
                Text = "📝  Hesabınız yok mu? Üye Olun",
                CornerRadius = 12,
                BorderThickness = 1.2f,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Location = new Point(38, 338),
                Size = new Size(324, 38)
            };
            _btnRegister.Click += BtnRegister_Click;

            _lblConnectionHint = new Label
            {
                UseMnemonic = false,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                ForeColor = Color.FromArgb(22, 163, 74),
                Location = new Point(38, 394),
                AutoSize = true
            };
            UpdateConnectionHint();

            _btnDbSettings = new RoundedButton
            {
                Text = "⚙️ Veritabanı Bağlantı Ayarları",
                CornerRadius = 10,
                BorderThickness = 1.2f,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                Location = new Point(38, 422),
                Size = new Size(324, 34)
            };
            _btnDbSettings.Click += BtnDbSettings_Click;

            _card.Controls.AddRange(new Control[]
            {
                _lblWelcome, _lblSub, _lblUser, _txtUsername,
                _lblPass, _txtPassword, btnLogin, _btnRegister, _lblConnectionHint, _btnDbSettings
            });

            _rightPanel.Controls.Add(_btnThemeToggle);
            _rightPanel.Controls.Add(_card);
            Controls.Add(_rightPanel);
            Controls.Add(leftPanel);
            AcceptButton = btnLogin;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
        }

        private void ApplyTheme()
        {
            NativeRedraw.Suspend(this);
            try
            {
                bool dark = ThemeState.IsDarkMode;
                Color pageBg = dark ? Color.FromArgb(11, 17, 32) : Color.FromArgb(245, 247, 250);
                Color cardBg = ThemeState.CardBg;

                _rightPanel.BackColor = pageBg;
                _card.BackColor = cardBg;
                _card.CardFillColor = cardBg;
                _card.CardBorderColor = ThemeState.CardBorder;
                _card.OuterBackgroundColor = pageBg;

                _lblWelcome.BackColor = cardBg;
                _lblWelcome.ForeColor = ThemeState.TextPrimary;
                _lblSub.BackColor = cardBg;
                _lblSub.ForeColor = ThemeState.TextMuted;
                _lblUser.BackColor = cardBg;
                _lblUser.ForeColor = dark ? Color.FromArgb(226, 232, 240) : Color.FromArgb(51, 65, 85);
                _lblPass.BackColor = cardBg;
                _lblPass.ForeColor = dark ? Color.FromArgb(226, 232, 240) : Color.FromArgb(51, 65, 85);

                _txtUsername.BackColor = ThemeState.InputBg;
                _txtUsername.ForeColor = ThemeState.TextPrimary;
                _txtPassword.BackColor = ThemeState.InputBg;
                _txtPassword.ForeColor = ThemeState.TextPrimary;

                _btnThemeToggle.Text = dark ? "☀️ Açık Tema" : "🌙 Karanlık Tema";
                _btnThemeToggle.BackColor = cardBg;
                _btnThemeToggle.ForeColor = ThemeState.TextPrimary;
                _btnThemeToggle.BorderColor = ThemeState.CardBorder;

                _btnDbSettings.BackColor = dark ? Color.FromArgb(15, 23, 42) : Color.FromArgb(241, 245, 249);
                _btnDbSettings.ForeColor = dark ? Color.FromArgb(203, 213, 225) : Color.FromArgb(71, 85, 105);
                _btnDbSettings.BorderColor = ThemeState.CardBorder;

                _btnRegister.BackColor = dark ? Color.FromArgb(46, 16, 101) : Color.FromArgb(245, 243, 255);
                _btnRegister.ForeColor = dark ? Color.FromArgb(221, 214, 254) : Color.FromArgb(91, 33, 182);
                _btnRegister.BorderColor = dark ? Color.FromArgb(109, 40, 217) : Color.FromArgb(196, 181, 253);

                _lblConnectionHint.BackColor = cardBg;
                UpdateConnectionHint();
            }
            finally
            {
                NativeRedraw.Resume(this);
            }
        }

        private RoundedButton CreateQuickUserButton(string text, Point location, Color bgColor, Action onClick)
        {
            var btn = new RoundedButton
            {
                Text = text,
                CornerRadius = 11,
                IsOnLoginGradient = true,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                BackColor = bgColor,
                ForeColor = Color.White,
                Location = location,
                Size = new Size(328, 38),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 0, 0)
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        private void BtnDbSettings_Click(object sender, EventArgs e)
        {
            bool dark = ThemeState.IsDarkMode;
            using var dlg = new Form
            {
                Text = "Veritabanı Bağlantı Ayarları (PostgreSQL)",
                ClientSize = new Size(420, 310),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = ThemeState.CardBg,
                ForeColor = ThemeState.TextPrimary,
                Font = new Font("Segoe UI", 9.5F),
                AutoScaleDimensions = new SizeF(96F, 96F),
                AutoScaleMode = AutoScaleMode.Dpi
            };

            var txtHost = new TextBox { Text = _db.Host, Location = new Point(150, 22), Width = 220 };
            var txtPort = new TextBox { Text = _db.Port, Location = new Point(150, 60), Width = 220 };
            var txtDb = new TextBox { Text = _db.DatabaseName, Location = new Point(150, 98), Width = 220 };
            var txtUser = new TextBox { Text = _db.Username, Location = new Point(150, 136), Width = 220 };
            var txtPass = new TextBox { Text = _db.Password, Location = new Point(150, 174), Width = 220, UseSystemPasswordChar = true };

            dlg.Controls.Add(new Label { Text = "Sunucu Adresi:", Location = new Point(24, 25), AutoSize = true });
            dlg.Controls.Add(new Label { Text = "Port:", Location = new Point(24, 63), AutoSize = true });
            dlg.Controls.Add(new Label { Text = "Veritabanı Adı:", Location = new Point(24, 101), AutoSize = true });
            dlg.Controls.Add(new Label { Text = "Kullanıcı Adı:", Location = new Point(24, 139), AutoSize = true });
            dlg.Controls.Add(new Label { Text = "Şifre:", Location = new Point(24, 177), AutoSize = true });
            dlg.Controls.AddRange(new Control[] { txtHost, txtPort, txtDb, txtUser, txtPass });

            var btnConnect = new RoundedButton
            {
                Text = "Veritabanını Kur ve Bağlantıyı Test Et",
                CornerRadius = 10,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                BackColor = Color.FromArgb(13, 148, 136),
                ForeColor = Color.White,
                Location = new Point(24, 225),
                Size = new Size(346, 40)
            };
            btnConnect.Click += (s2, e2) =>
            {
                var onay = MessageBox.Show(
                    $"'{txtDb.Text.Trim()}' veritabanı kurulum betiği (veritabani_kurulum.sql) ile SIFIRDAN kurulacak.\n\n" +
                    "Bu veritabanındaki mevcut tüm tablolar ve kayıtlar silinip başlangıç verileri yüklenecek. Devam edilsin mi?",
                    "Veritabanı Kurulum Onayı", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (onay != DialogResult.Yes) return;

                Cursor = Cursors.WaitCursor;
                var res = _db.SetupAndConnectPostgres(txtHost.Text, txtPort.Text, txtDb.Text, txtUser.Text, txtPass.Text);
                Cursor = Cursors.Default;
                UpdateConnectionHint();
                MessageBox.Show(res.Message, "Veritabanı Bağlantısı", MessageBoxButtons.OK,
                    res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                if (res.Success) dlg.Close();
            };

            dlg.Controls.Add(btnConnect);
            dlg.ShowDialog(this);
        }

        private void UpdateConnectionHint()
        {
            bool dark = ThemeState.IsDarkMode;
            if (_db.IsPostgresLiveConnected)
            {
                _lblConnectionHint.Text = $"● Veritabanı: PostgreSQL bağlı ({_db.DatabaseName})";
                _lblConnectionHint.ForeColor = dark ? Color.FromArgb(74, 222, 128) : Color.FromArgb(22, 101, 52);
            }
            else if (_db.IsPostgresSchemaOutdated)
            {
                _lblConnectionHint.Text = "● PostgreSQL eski sürüm — aşağıdan yeniden kurun";
                _lblConnectionHint.ForeColor = dark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(180, 83, 9);
            }
            else
            {
                _lblConnectionHint.Text = "● Çevrimdışı mod (yerel veri dosyası)";
                _lblConnectionHint.ForeColor = dark ? Color.FromArgb(251, 191, 36) : Color.FromArgb(180, 83, 9);
            }
        }

        private void BtnRegister_Click(object sender, EventArgs e)
        {
            using var reg = new RegisterForm(_db);
            var sonuc = reg.ShowDialog(this);
            ApplyTheme(); // kayıt ekranında tema değiştirildiyse giriş ekranı da aynı temaya geçer
            if (sonuc == DialogResult.OK && !string.IsNullOrEmpty(reg.RegisteredUsername))
            {
                _txtUsername.Text = reg.RegisteredUsername;
                _txtPassword.Text = "";
                _txtPassword.Focus();
            }
        }

        private void BtnLogin_Click(object sender, EventArgs e)
        {
            var user = _db.Authenticate(_txtUsername.Text, _txtPassword.Text, out string hata);
            if (user == null)
            {
                MessageBox.Show(hata ?? "Kullanıcı adı veya şifre hatalı.",
                    "Giriş Başarısız", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtPassword.SelectAll();
                _txtPassword.Focus();
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
